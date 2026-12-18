using System.Diagnostics;
using System.Runtime.InteropServices;
using WinCap.Settings;

namespace WinCap.Recording;

/// <summary>What to record and where to save it.</summary>
internal sealed record RecordingOptions(
    string Path,
    Rectangle Area,
    bool CaptureCursor,
    bool Microphone,
    bool SystemAudio,
    int FramesPerSecond = 60)
{
    /// <summary>Screen rectangles inside <see cref="Area"/> that must stay black (monitors that were not chosen).</summary>
    public IReadOnlyList<Rectangle> Hidden { get; init; } = [];

    public VideoCodec Codec { get; init; } = VideoCodec.H264;
    public VideoQuality Quality { get; init; } = VideoQuality.Standard;

    /// <summary>Initial value of <see cref="ScreenRecorder.AutoStop"/>.</summary>
    public bool AutoStop { get; init; }
    /// <summary>How long the area must stay unchanged to end the recording.</summary>
    public int AutoStopSeconds { get; init; } = 1;
    /// <summary>The recording ends after this time; null: no limit.</summary>
    public TimeSpan? MaxDuration { get; init; }
}

/// <summary>Delivers the video frames of a recording.</summary>
internal interface IFrameSource : IDisposable
{
    /// <summary>Media Foundation subtype of the samples.</summary>
    Guid InputFormat { get; }

    /// <summary>Set when the samples are Direct3D textures.</summary>
    IMFDXGIDeviceManager? DeviceManager { get; }

    /// <summary>The current screen content (capture thread), or null to leave this frame out.</summary>
    IMFSample? CaptureFrame(long time, long duration);

    /// <summary>
    /// Whether the picture changed since the last call (capture thread, after <see cref="CaptureFrame"/>).
    /// A change may be reported one call late.
    /// </summary>
    bool HasChanged();

    /// <summary>Stops capturing (capture thread). Samples still held by the encoder stay valid until Dispose.</summary>
    void EndCapture();
}

/// <summary>Outcome of a finished recording.</summary>
internal sealed record RecordingResult(string Path, TimeSpan Duration, Size VideoSize, int FramesPerSecond, VideoCodec Codec, bool HasAudio, IReadOnlyList<string> Warnings);

/// <summary>
/// Records a screen rectangle to an MP4 file (H.264, HEVC or AV1 video, AAC audio) with the Media Foundation
/// Sink Writer. Frames come from <see cref="GpuFrameSource"/> (Windows.Graphics.Capture, stays in GPU
/// memory up to the hardware encoder) or, when that is not possible, from <see cref="GdiFrameSource"/>.
/// They are taken on a timer thread; audio is the microphone and/or system audio mixed by
/// <see cref="AudioMixer"/> on a second thread. Both use the same clock, so they stay in sync.
/// </summary>
internal sealed class ScreenRecorder
{
    // Limits of the Windows H.264 encoder (landscape / portrait); used for every codec, so that H.264 can step in.
    private const int MaxLongSide = 4096;
    private const int MaxShortSide = 2304;
    private const int MinSide = 16;
    private const long TicksPerSecond = 10_000_000; // Media Foundation time unit: 100 ns
    private const int MaxGdiFramesPerSecond = 30;
    private const int KeyFrameSeconds = 4;
    private const long ChangeCheckInterval = TicksPerSecond / 10;

    /// <summary>GPU recording broke while running: use GDI for the rest of this session.</summary>
    private static volatile bool s_gpuFailed;

    /// <summary>Codecs whose encoder broke while recording: not tried again in this session.</summary>
    private static readonly HashSet<VideoCodec> s_failedCodecs = [];

    private readonly RecordingOptions _options;
    private readonly Size _videoSize;
    private readonly List<string> _warnings = [];
    private readonly object _writeLock = new();
    private readonly Stopwatch _clock = new();

    private IFrameSource? _source;
    private int _framesPerSecond;
    private VideoCodec _codec;
    private IMFSinkWriter? _writer;
    private int _videoStream;
    private int _audioStream = -1;
    private AudioMixer? _mixer;
    private Thread? _videoThread;
    private Thread? _audioThread;
    private volatile bool _stopRequested;
    private volatile Exception? _error;
    private volatile bool _autoStop;
    private volatile bool _autoStopped;
    private volatile bool _maxDurationReached;
    private long _framesWritten;
    private long _audioFramesWritten;
    private TimeSpan _duration;

    private ScreenRecorder(RecordingOptions options)
    {
        _options = options;
        _autoStop = options.AutoStop;
        _videoSize = GetVideoSize(options.Area.Size);
    }

    /// <summary>Recording time so far.</summary>
    public TimeSpan Elapsed => _clock.Elapsed;

    /// <summary>Set when recording stopped working (e.g. the encoder failed); call <see cref="StopAsync"/>.</summary>
    public Exception? Error => _error;

    /// <summary>End the recording when the area stays unchanged; can be switched while recording.</summary>
    public bool AutoStop
    {
        get => _autoStop;
        set => _autoStop = value;
    }

    /// <summary>Set when the recording ended because the area stayed unchanged; call <see cref="StopAsync"/>.</summary>
    public bool AutoStopped => _autoStopped;

    /// <summary>The recording ends after this time; null: no limit.</summary>
    public TimeSpan? MaxDuration => _options.MaxDuration;

    /// <summary>Set when the recording ended because it reached <see cref="MaxDuration"/>; call <see cref="StopAsync"/>.</summary>
    public bool MaxDurationReached => _maxDurationReached;

    /// <summary>
    /// The settings in use, e.g. "60 fps, Standard, H.264". They can differ from the chosen ones when the
    /// PC can't use those (GDI: at most 30 fps; no encoder for the codec: H.264).
    /// </summary>
    public string SettingsText => $"{_framesPerSecond} fps, {QualityName(_options.Quality)}, {CodecName(_codec)}";

    /// <summary>The sound of this input was chosen to be recorded.</summary>
    public bool IsRequested(AudioInput input) => input == AudioInput.Microphone ? _options.Microphone : _options.SystemAudio;

    /// <summary>Loudest sample (0..1) recorded from the input since the last call; null when it is not being recorded.</summary>
    public float? TakePeak(AudioInput input) => _mixer?.TakePeak(input);

    public bool HasAudio => _audioStream >= 0;

    /// <summary>Notes about sources that could not be recorded (e.g. no microphone).</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>Prepares the encoder and audio devices, then starts recording.</summary>
    public static Task<ScreenRecorder> StartAsync(RecordingOptions options) => Task.Run(() =>
    {
        var recorder = new ScreenRecorder(options);
        recorder.Begin();
        return recorder;
    });

    /// <summary>Stops recording and finishes the file.</summary>
    public Task<RecordingResult> StopAsync() => Task.Run(Stop);

    /// <summary>Video size for a capture area: even, and within the encoder limits (scaled down if needed).</summary>
    public static Size GetVideoSize(Size area)
    {
        if (area.Width < MinSide || area.Height < MinSide)
            throw new InvalidOperationException($"The area is too small to record (minimum {MinSide}×{MinSide} pixels).");

        bool landscape = area.Width >= area.Height;
        double maxW = landscape ? MaxLongSide : MaxShortSide;
        double maxH = landscape ? MaxShortSide : MaxLongSide;
        double scale = Math.Min(1.0, Math.Min(maxW / area.Width, maxH / area.Height));
        int w = (int)(area.Width * scale) & ~1;
        int h = (int)(area.Height * scale) & ~1;
        return new Size(Math.Max(w, MinSide), Math.Max(h, MinSide));
    }

    // ------------------------------------------------------------------
    //  Start
    // ------------------------------------------------------------------

    private void Begin()
    {
        MF.Startup();
        try
        {
            if (_options.Microphone || _options.SystemAudio)
            {
                _mixer = new AudioMixer(_options.Microphone, _options.SystemAudio);
                _mixer.Start();
                _warnings.AddRange(_mixer.Warnings);
                if (!_mixer.HasSources)
                {
                    _mixer.Dispose();
                    _mixer = null;
                }
            }

            if (!TryBeginGpu())
                BeginGdi();
            if (_codec != _options.Codec)
                _warnings.Add($"{CodecName(_options.Codec)} encoder not available, used {CodecName(_codec)}");

            _mixer?.ClearBuffers();
            _clock.Start();

            _videoThread = new Thread(VideoLoop) { IsBackground = true, Name = "WinCap video", Priority = ThreadPriority.AboveNormal };
            _videoThread.Start();
            if (_mixer != null)
            {
                _audioThread = new Thread(AudioLoop) { IsBackground = true, Name = "WinCap audio", Priority = ThreadPriority.AboveNormal };
                _audioThread.Start();
            }
        }
        catch
        {
            _mixer?.Dispose();
            MF.Release(_writer);
            _source?.Dispose();
            TryDelete(_options.Path);
            MF.Shutdown();
            throw;
        }
    }

    /// <summary>Sets up Windows.Graphics.Capture with a hardware encoder; false when this PC or area can't use it.</summary>
    private bool TryBeginGpu()
    {
        if (!GpuFrameSource.IsSupported) return false;
        if (s_gpuFailed)
        {
            _warnings.Add("GPU recording failed before, used GDI");
            return false;
        }
        if (_options.Hidden.Count > 0 || GpuFrameSource.FindMonitor(_options.Area) is not { } monitor)
        {
            _warnings.Add("area spans several monitors, used GDI");
            return false;
        }

        _framesPerSecond = _options.FramesPerSecond;
        Exception? error = null;
        IReadOnlyList<int> adapters = GpuFrameSource.GetAdapters(monitor);
        foreach (VideoCodec codec in GetCodecs())
        foreach (int adapter in adapters)
        {
            try
            {
                _codec = codec;
                _source = new GpuFrameSource(adapter, monitor, _options.Area, _videoSize, _options.CaptureCursor, _framesPerSecond);
                _writer = CreateWriter(hardware: true);
                return true;
            }
            catch (Exception ex)
            {
                error = ex;
                _source?.EndCapture();
                _source?.Dispose();
                _source = null;
                TryDelete(_options.Path);
            }
        }
        Debug.WriteLine($"GPU recording is not available: {error}");
        _warnings.Add("GPU recording not available, used GDI");
        return false;
    }

    private void BeginGdi()
    {
        _framesPerSecond = Math.Min(_options.FramesPerSecond, MaxGdiFramesPerSecond);
        _source = new GdiFrameSource(_options.Area, _options.Hidden, _videoSize, _options.CaptureCursor);

        // Hardware encoders are faster, but some reject the setup: fall back to the software encoder.
        Exception? error = null;
        foreach (VideoCodec codec in GetCodecs())
        foreach (bool hardware in new[] { true, false })
        {
            try
            {
                _codec = codec;
                _writer = CreateWriter(hardware);
                return;
            }
            catch (Exception ex)
            {
                error = ex;
                TryDelete(_options.Path);
            }
        }
        throw error!;
    }

    /// <summary>The chosen codec, then H.264, which every PC can encode.</summary>
    private IEnumerable<VideoCodec> GetCodecs()
    {
        if (_options.Codec != VideoCodec.H264 && !s_failedCodecs.Contains(_options.Codec))
            yield return _options.Codec;
        yield return VideoCodec.H264;
    }

    private static string QualityName(VideoQuality quality) => quality switch
    {
        VideoQuality.High => "High quality",
        VideoQuality.Small => "Small file",
        _ => "Standard",
    };

    public static string CodecName(VideoCodec codec) => codec switch
    {
        VideoCodec.Hevc => "HEVC",
        VideoCodec.Av1 => "AV1",
        _ => "H.264",
    };

    /// <summary>
    /// Target bitrate. "High" H.264 keeps small text sharp while everything moves; the newer codecs
    /// reach about the same quality with fewer bits (measured with the NVIDIA encoders).
    /// </summary>
    internal static int GetBitrate(Size size, int framesPerSecond, VideoCodec codec, VideoQuality quality)
    {
        double bitsPerPixel = 0.15;
        bitsPerPixel *= quality switch { VideoQuality.High => 1.0, VideoQuality.Small => 0.25, _ => 0.4 };
        bitsPerPixel *= codec switch { VideoCodec.Hevc => 0.75, VideoCodec.Av1 => 0.65, _ => 1.0 };
        return (int)Math.Clamp((double)size.Width * size.Height * framesPerSecond * bitsPerPixel, 1_000_000, 80_000_000);
    }

    private IMFSinkWriter CreateWriter(bool hardware)
    {
        _audioStream = -1;
        IMFAttributes attributes = MF.CreateAttributes(4);
        IMFSinkWriter? writer = null;
        try
        {
            Guid key = MF.READWRITE_ENABLE_HARDWARE_TRANSFORMS;
            attributes.SetUINT32(ref key, hardware ? 1 : 0);
            key = MF.TRANSCODE_CONTAINERTYPE;
            Guid mp4 = MF.TranscodeContainerType_MPEG4;
            attributes.SetGUID(ref key, ref mp4);

            if (_source!.DeviceManager is { } manager)
            {
                // Textures go to the encoder without a copy. Its limited sample pool holds the rate
                // back instead of a blocking WriteSample, which would also block the audio thread.
                key = MF.SINK_WRITER_DISABLE_THROTTLING;
                attributes.SetUINT32(ref key, 1);
                key = MF.SINK_WRITER_D3D_MANAGER;
                IntPtr unknown = Marshal.GetIUnknownForObject(manager);
                attributes.SetUnknown(ref key, unknown);
                Marshal.Release(unknown);
            }

            writer = MF.CreateSinkWriter(_options.Path, attributes);
            AddVideoStream(writer);
            if (_mixer != null)
                AddAudioStream(writer);
            writer.BeginWriting();
            return writer;
        }
        catch
        {
            MF.Release(writer);
            throw;
        }
        finally
        {
            MF.Release(attributes);
        }
    }

    private void AddVideoStream(IMFSinkWriter writer)
    {
        int fps = _framesPerSecond;
        long frameSize = MF.Pack(_videoSize.Width, _videoSize.Height);
        int bitrate = GetBitrate(_videoSize, fps, _codec, _options.Quality);
        (Guid format, int profile) = _codec switch
        {
            VideoCodec.Hevc => (MF.VideoFormat_HEVC, MF.H265Profile_Main_420_8),
            VideoCodec.Av1 => (MF.VideoFormat_AV1, MF.AV1Profile_Main_420_8),
            _ => (MF.VideoFormat_H264, MF.H264Profile_High),
        };

        IMFMediaType output = MF.CreateMediaType();
        try
        {
            SetGuid(output, MF.MT_MAJOR_TYPE, MF.MediaType_Video);
            SetGuid(output, MF.MT_SUBTYPE, format);
            SetInt(output, MF.MT_AVG_BITRATE, bitrate);
            SetInt(output, MF.MT_INTERLACE_MODE, MF.VideoInterlace_Progressive);
            SetInt(output, MF.MT_MPEG2_PROFILE, profile);
            SetLong(output, MF.MT_FRAME_SIZE, frameSize);
            SetLong(output, MF.MT_FRAME_RATE, MF.Pack(fps, 1));
            SetLong(output, MF.MT_PIXEL_ASPECT_RATIO, MF.Pack(1, 1));
            if (_source!.DeviceManager != null) SetBt709(output);
            writer.AddStream(output, out _videoStream);
        }
        finally
        {
            MF.Release(output);
        }

        IMFMediaType input = MF.CreateMediaType();
        try
        {
            SetGuid(input, MF.MT_MAJOR_TYPE, MF.MediaType_Video);
            SetGuid(input, MF.MT_SUBTYPE, _source.InputFormat);
            SetInt(input, MF.MT_INTERLACE_MODE, MF.VideoInterlace_Progressive);
            SetLong(input, MF.MT_FRAME_SIZE, frameSize);
            SetLong(input, MF.MT_FRAME_RATE, MF.Pack(fps, 1));
            SetLong(input, MF.MT_PIXEL_ASPECT_RATIO, MF.Pack(1, 1));
            if (_source.DeviceManager != null)
                SetBt709(input);
            else
                SetInt(input, MF.MT_DEFAULT_STRIDE, _videoSize.Width * 4); // top-down rows
            SetVideoInput(writer, input, bitrate);
        }
        finally
        {
            MF.Release(input);
        }
    }

    /// <summary>
    /// Sets the input format together with the encoder settings: a variable bitrate (still or simple
    /// parts take less, busy ones up to twice the target) and a key frame every few seconds.
    /// </summary>
    private void SetVideoInput(IMFSinkWriter writer, IMFMediaType input, int bitrate)
    {
        IMFAttributes settings = MF.CreateAttributes(3);
        try
        {
            Guid key = MF.AVEncCommonRateControlMode;
            settings.SetUINT32(ref key, MF.RateControl_PeakConstrainedVBR);
            key = MF.AVEncCommonMaxBitRate;
            settings.SetUINT32(ref key, bitrate * 2);
            key = MF.AVEncMPVGOPSize;
            settings.SetUINT32(ref key, _framesPerSecond * KeyFrameSeconds);
            try
            {
                writer.SetInputMediaType(_videoStream, input, settings);
            }
            catch (Exception ex) when (ex is COMException or ArgumentException or NotImplementedException)
            {
                Debug.WriteLine($"Encoder settings rejected, using its defaults: {ex.Message}");
                writer.SetInputMediaType(_videoStream, input, null);
            }
        }
        finally
        {
            MF.Release(settings);
        }
    }

    private void AddAudioStream(IMFSinkWriter writer)
    {
        IMFMediaType output = MF.CreateMediaType();
        try
        {
            SetGuid(output, MF.MT_MAJOR_TYPE, MF.MediaType_Audio);
            SetGuid(output, MF.MT_SUBTYPE, MF.AudioFormat_AAC);
            SetInt(output, MF.MT_AUDIO_BITS_PER_SAMPLE, 16);
            SetInt(output, MF.MT_AUDIO_SAMPLES_PER_SECOND, AudioMixer.SampleRate);
            SetInt(output, MF.MT_AUDIO_NUM_CHANNELS, AudioMixer.Channels);
            SetInt(output, MF.MT_AUDIO_AVG_BYTES_PER_SECOND, 24000); // 192 kbps
            writer.AddStream(output, out _audioStream);
        }
        finally
        {
            MF.Release(output);
        }

        IMFMediaType input = MF.CreateMediaType();
        try
        {
            int blockAlign = AudioMixer.Channels * 2;
            SetGuid(input, MF.MT_MAJOR_TYPE, MF.MediaType_Audio);
            SetGuid(input, MF.MT_SUBTYPE, MF.AudioFormat_PCM);
            SetInt(input, MF.MT_AUDIO_BITS_PER_SAMPLE, 16);
            SetInt(input, MF.MT_AUDIO_SAMPLES_PER_SECOND, AudioMixer.SampleRate);
            SetInt(input, MF.MT_AUDIO_NUM_CHANNELS, AudioMixer.Channels);
            SetInt(input, MF.MT_AUDIO_BLOCK_ALIGNMENT, blockAlign);
            SetInt(input, MF.MT_AUDIO_AVG_BYTES_PER_SECOND, blockAlign * AudioMixer.SampleRate);
            writer.SetInputMediaType(_audioStream, input, null);
        }
        catch
        {
            _audioStream = -1;
            throw;
        }
        finally
        {
            MF.Release(input);
        }
    }

    /// <summary>Marks the color space <see cref="GpuFrameSource"/> converts to, so players decode the right colors.</summary>
    private static void SetBt709(IMFMediaType type)
    {
        SetInt(type, MF.MT_YUV_MATRIX, MF.VideoTransferMatrix_BT709);
        SetInt(type, MF.MT_VIDEO_PRIMARIES, MF.VideoPrimaries_BT709);
        SetInt(type, MF.MT_TRANSFER_FUNCTION, MF.VideoTransFunc_709);
        SetInt(type, MF.MT_VIDEO_NOMINAL_RANGE, MF.NominalRange_16_235);
    }

    private static void SetGuid(IMFMediaType type, Guid key, Guid value) => type.SetGUID(ref key, ref value);
    private static void SetInt(IMFMediaType type, Guid key, int value) => type.SetUINT32(ref key, value);
    private static void SetLong(IMFMediaType type, Guid key, long value) => type.SetUINT64(ref key, value);

    private long Now => _clock.ElapsedTicks * TicksPerSecond / Stopwatch.Frequency;

    // ------------------------------------------------------------------
    //  Video
    // ------------------------------------------------------------------

    private void VideoLoop()
    {
        int fps = _framesPerSecond;
        long interval = TicksPerSecond / fps;
        long lastSlot = -1;
        // Auto stop: time of the last change. It starts with the first change, so there is time to start
        // the content. When switched on while recording, it starts right away.
        long? lastChange = null;
        long nextCheck = 0;
        bool autoStopWasOff = false;

        timeBeginPeriod(1); // 1 ms sleep resolution for an even frame rate
        try
        {
            while (!_stopRequested)
            {
                // Frames sit on a fixed time grid. A slot that is missed is skipped, not queued.
                long slot = Math.Max(Now * fps / TicksPerSecond, lastSlot + 1);
                int waitMs = (int)((slot * TicksPerSecond / fps - Now) / 10_000);
                if (waitMs > 0) Thread.Sleep(waitMs);
                lastSlot = slot;

                IMFSample? sample = _source!.CaptureFrame(slot * TicksPerSecond / fps, interval);

                long now = Now;
                if (_options.MaxDuration is { } max && now >= max.Ticks) // TimeSpan ticks are 100 ns as well
                {
                    _clock.Stop();
                    _maxDurationReached = true;
                    _stopRequested = true;
                }
                else if (!_autoStop)
                {
                    autoStopWasOff = true;
                }
                else if (autoStopWasOff || now >= nextCheck)
                {
                    nextCheck = now + ChangeCheckInterval;
                    if (_source.HasChanged() || autoStopWasOff) lastChange = now;
                    autoStopWasOff = false;
                    if (now - lastChange >= _options.AutoStopSeconds * TicksPerSecond)
                    {
                        _clock.Stop(); // the recording ends here, not when StopAsync is called
                        _autoStopped = true;
                        _stopRequested = true;
                    }
                }

                if (sample == null) continue; // the encoder is behind: leave this frame out
                try
                {
                    lock (_writeLock) _writer!.WriteSample(_videoStream, sample);
                }
                finally
                {
                    MF.Release(sample);
                }
                _framesWritten++;
            }
        }
        catch (Exception ex)
        {
            _error = ex;
            _stopRequested = true;
            if (_source is GpuFrameSource { MonitorLost: false })
            {
                // The next recording uses H.264, and GDI when that fails too.
                if (_codec != VideoCodec.H264) s_failedCodecs.Add(_codec);
                else s_gpuFailed = true;
            }
        }
        finally
        {
            _source!.EndCapture();
            timeEndPeriod(1);
        }
    }

    // ------------------------------------------------------------------
    //  Audio
    // ------------------------------------------------------------------

    private void AudioLoop()
    {
        byte[] pcm = new byte[AudioMixer.SampleRate / 5 * AudioMixer.Channels * 2]; // up to 200 ms per sample
        try
        {
            while (!_stopRequested)
            {
                Thread.Sleep(10);
                WriteAudioUpTo(Now, pcm);
            }
            WriteAudioUpTo(Now, pcm); // the tail up to the stop time
        }
        catch (Exception ex)
        {
            _error = ex;
            _stopRequested = true;
        }
    }

    private unsafe void WriteAudioUpTo(long time, byte[] pcm)
    {
        long target = time * AudioMixer.SampleRate / TicksPerSecond;
        int maxFrames = pcm.Length / (AudioMixer.Channels * 2);
        while (_audioFramesWritten < target)
        {
            int frames = (int)Math.Min(target - _audioFramesWritten, maxFrames);
            _mixer!.Read(frames, pcm);

            long sampleTime = _audioFramesWritten * TicksPerSecond / AudioMixer.SampleRate;
            long duration = (long)frames * TicksPerSecond / AudioMixer.SampleRate;
            fixed (byte* p = pcm)
            {
                IMFSample sample = MF.CreateSample(p, frames * AudioMixer.Channels * 2, sampleTime, duration);
                try
                {
                    lock (_writeLock) _writer!.WriteSample(_audioStream, sample);
                }
                finally
                {
                    MF.Release(sample);
                }
            }
            _audioFramesWritten += frames;
        }
    }

    // ------------------------------------------------------------------
    //  Stop
    // ------------------------------------------------------------------

    private RecordingResult Stop()
    {
        _stopRequested = true;
        _videoThread?.Join();
        _audioThread?.Join();
        _duration = _clock.Elapsed;
        _clock.Stop();
        _mixer?.Dispose();

        bool saved = false;
        try
        {
            if (_framesWritten == 0)
                throw _error ?? new InvalidOperationException("No video frames were recorded.");
            _writer!.DoFinalize(); // writes the MP4 index; can take a moment
            saved = true;
        }
        finally
        {
            MF.Release(_writer);
            _writer = null;
            _source?.Dispose();
            _source = null;
            MF.Shutdown();
            if (!saved) TryDelete(_options.Path);
        }

        if (_maxDurationReached)
            _warnings.Add($"stopped at the maximum length ({FormatDuration(_options.MaxDuration!.Value)})");
        if (_autoStopped)
            _warnings.Add($"stopped automatically: no change for {_options.AutoStopSeconds} s");
        if (_error != null)
            _warnings.Add($"recording stopped early ({_error.Message.TrimEnd('.')})");
        double actualFps = _framesWritten / Math.Max(_duration.TotalSeconds, 0.001);
        if (_duration.TotalSeconds >= 1 && actualFps < _framesPerSecond * 0.9)
            _warnings.Add($"only {actualFps:0} of {_framesPerSecond} fps reached");
        return new RecordingResult(_options.Path, _duration, _videoSize, _framesPerSecond, _codec, HasAudio, _warnings);
    }

    /// <summary>"10:00", or "1:30:00" from an hour on.</summary>
    public static string FormatDuration(TimeSpan time) =>
        time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"mm\:ss");

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // keep the partial file
        }
    }

    // ------------------------------------------------------------------
    //  winmm
    // ------------------------------------------------------------------

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint period);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint period);
}
