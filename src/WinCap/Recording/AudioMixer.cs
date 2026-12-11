using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace WinCap.Recording;

/// <summary>The two things whose sound can be recorded.</summary>
internal enum AudioInput
{
    Microphone,
    SystemAudio,
}

/// <summary>
/// Captures the default microphone and/or the system audio (WASAPI loopback of the default output
/// device) and mixes them into one 48 kHz stereo stream that is read on a fixed clock.
/// </summary>
/// <remarks>
/// Each source is buffered, converted to float, reduced/expanded to stereo and resampled to 48 kHz.
/// The reader asks for "the samples up to now"; a source without data (loopback is silent while
/// nothing plays) contributes silence, so the output always keeps pace with the video clock.
/// </remarks>
internal sealed class AudioMixer : IDisposable
{
    public const int SampleRate = 48000;
    public const int Channels = 2;

    /// <summary>Above this, a source's backlog is trimmed so the audio does not drift behind the video.</summary>
    private static readonly TimeSpan MaxBacklog = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan TargetBacklog = TimeSpan.FromMilliseconds(60);

    private readonly List<Source> _sources = [];
    private readonly MixingSampleProvider _mixer;
    private float[] _floatBuffer = [];

    public IReadOnlyList<string> Warnings => _warnings;
    private readonly List<string> _warnings = [];

    public bool HasSources => _sources.Count > 0;

    public AudioMixer(bool microphone, bool systemAudio)
    {
        _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels)) { ReadFully = true };

        using var devices = new MMDeviceEnumerator();
        if (systemAudio)
            TryAdd(devices, AudioInput.SystemAudio, DataFlow.Render, b => b.WithLoopbackCapture());
        if (microphone)
            TryAdd(devices, AudioInput.Microphone, DataFlow.Capture, b => b);
    }

    private void TryAdd(MMDeviceEnumerator devices, AudioInput input, DataFlow flow, Func<WasapiRecorderBuilder, WasapiRecorderBuilder> configure)
    {
        WasapiRecorder? recorder = null;
        try
        {
            if (!devices.TryGetDefaultAudioEndpoint(flow, Role.Console, out MMDevice? device) || device == null)
            {
                _warnings.Add(flow == DataFlow.Capture ? "no microphone found" : "no audio output device found");
                return;
            }
            recorder = configure(new WasapiRecorderBuilder().WithDevice(device).WithSharedMode()).Build();
            var source = new Source(input, recorder);
            _mixer.AddMixerInput(source.Output);
            _sources.Add(source);
        }
        catch (Exception ex)
        {
            recorder?.Dispose();
            _warnings.Add($"{DisplayName(input)} not recorded ({ex.Message.TrimEnd('.')})");
        }
    }

    private static string DisplayName(AudioInput input) => input == AudioInput.Microphone ? "microphone" : "system audio";

    /// <summary>
    /// The loudest sample (0..1) recorded from <paramref name="input"/> since the last call, or null when
    /// it is not being captured (not chosen, could not be opened, or its device was removed).
    /// </summary>
    public float? TakePeak(AudioInput input)
    {
        Source? source = _sources.Find(s => s.Input == input);
        return source is { IsCapturing: true } ? source.Meter.TakePeak() : null;
    }

    public void Start()
    {
        for (int i = _sources.Count - 1; i >= 0; i--)
        {
            try
            {
                _sources[i].Start();
            }
            catch (Exception ex)
            {
                // e.g. microphone access denied in Windows privacy settings
                _warnings.Add($"{DisplayName(_sources[i].Input)} not recorded ({ex.Message.TrimEnd('.')})");
                _mixer.RemoveMixerInput(_sources[i].Output);
                _sources[i].Dispose();
                _sources.RemoveAt(i);
            }
        }
    }

    /// <summary>Discards what was captured so far (call right before the recording clock starts).</summary>
    public void ClearBuffers()
    {
        foreach (var s in _sources) s.Buffer.ClearBuffer();
    }

    /// <summary>Mixes <paramref name="frames"/> stereo frames into 16-bit PCM (<paramref name="frames"/> × 4 bytes).</summary>
    public void Read(int frames, Span<byte> pcm16)
    {
        foreach (var s in _sources) s.TrimBacklog(MaxBacklog, TargetBacklog);

        int count = frames * Channels;
        if (_floatBuffer.Length < count) _floatBuffer = new float[count];
        Span<float> samples = _floatBuffer.AsSpan(0, count);
        int read = _mixer.Read(samples);
        samples[read..].Clear();

        for (int i = 0; i < count; i++)
        {
            float v = samples[i];
            short s = v >= 1f ? short.MaxValue : v <= -1f ? short.MinValue : (short)(v * 32767f);
            pcm16[i * 2] = (byte)s;
            pcm16[i * 2 + 1] = (byte)(s >> 8);
        }
    }

    public void Dispose()
    {
        foreach (var s in _sources) s.Dispose();
        _sources.Clear();
    }

    private sealed class Source : IDisposable
    {
        private readonly WasapiRecorder _capture;
        private byte[] _silence = [];

        public AudioInput Input { get; }
        public BufferedWaveProvider Buffer { get; }
        public PeakMeter Meter { get; }
        public ISampleProvider Output => Meter;
        public bool IsCapturing => _capture.CaptureState is CaptureState.Starting or CaptureState.Capturing;

        public Source(AudioInput input, WasapiRecorder capture)
        {
            _capture = capture;
            Input = input;

            WaveFormat format = Normalize(capture.WaveFormat);
            Buffer = new BufferedWaveProvider(format, TimeSpan.FromSeconds(2))
            {
                DiscardOnBufferOverflow = true,
                ReadFully = true, // silence when empty: the mixer drops inputs that return less
            };
            capture.DataAvailable += OnDataAvailable;

            ISampleProvider samples = Buffer.ToSampleProvider();
            samples = format.Channels switch
            {
                1 => samples.ToStereo(),
                2 => samples,
                _ => new FirstTwoChannels(samples),
            };
            if (format.SampleRate != SampleRate)
                samples = new WdlResamplingSampleProvider(samples, SampleRate);
            Meter = new PeakMeter(samples);
        }

        public void Start() => _capture.StartRecording();

        private void OnDataAvailable(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
        {
            if ((flags & AudioClientBufferFlags.Silent) == 0)
            {
                Buffer.AddSamples(buffer);
                return;
            }
            // The device says "treat as silence": the buffer contents are undefined.
            if (_silence.Length < buffer.Length) _silence = new byte[buffer.Length];
            Buffer.AddSamples(_silence.AsSpan(0, buffer.Length));
        }

        public void TrimBacklog(TimeSpan max, TimeSpan target)
        {
            TimeSpan backlog = Buffer.BufferedDuration;
            if (backlog <= max) return;
            int bytes = (int)((backlog - target).TotalSeconds * Buffer.WaveFormat.AverageBytesPerSecond);
            bytes -= bytes % Buffer.WaveFormat.BlockAlign;
            if (bytes > 0)
            {
                Buffer.Read(new byte[bytes]);
            }
        }

        private static readonly Guid IeeeFloatSubFormat = new("00000003-0000-0010-8000-00aa00389b71"); // KSDATAFORMAT_SUBTYPE_IEEE_FLOAT

        /// <summary>WAVE_FORMAT_EXTENSIBLE mix formats as the plain float / PCM format with the same bytes.</summary>
        private static WaveFormat Normalize(WaveFormat format)
        {
            if (format is WaveFormatExtensible ext)
            {
                return ext.SubFormat == IeeeFloatSubFormat
                    ? WaveFormat.CreateIeeeFloatWaveFormat(format.SampleRate, format.Channels)
                    : new WaveFormat(format.SampleRate, format.BitsPerSample, format.Channels);
            }
            return format;
        }

        public void Dispose()
        {
            try
            {
                if (_capture.CaptureState != CaptureState.Stopped) _capture.StopRecording();
            }
            catch
            {
                // already stopped / device removed
            }
            _capture.Dispose();
        }
    }

    /// <summary>Passes the samples on and remembers the loudest one.</summary>
    private sealed class PeakMeter(ISampleProvider source) : ISampleProvider
    {
        private readonly object _lock = new();
        private float _peak;

        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(Span<float> buffer)
        {
            int read = source.Read(buffer);
            float peak = 0;
            foreach (float v in buffer[..read]) peak = Math.Max(peak, Math.Abs(v));
            lock (_lock) _peak = Math.Max(_peak, peak);
            return read;
        }

        public float TakePeak()
        {
            lock (_lock)
            {
                float peak = _peak;
                _peak = 0;
                return peak;
            }
        }
    }

    /// <summary>Keeps the front-left / front-right channels of a multi-channel stream.</summary>
    private sealed class FirstTwoChannels(ISampleProvider source) : ISampleProvider
    {
        private readonly int _channels = source.WaveFormat.Channels;
        private float[] _buffer = [];

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2);

        public int Read(Span<float> buffer)
        {
            int frames = buffer.Length / 2;
            int needed = frames * _channels;
            if (_buffer.Length < needed) _buffer = new float[needed];
            int read = source.Read(_buffer.AsSpan(0, needed)) / _channels;
            for (int f = 0; f < read; f++)
            {
                buffer[f * 2] = _buffer[f * _channels];
                buffer[f * 2 + 1] = _buffer[f * _channels + 1];
            }
            return read * 2;
        }
    }
}
