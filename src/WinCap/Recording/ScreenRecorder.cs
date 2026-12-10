using System.Diagnostics;
using System.Runtime.InteropServices;
using WinCap.Native;

namespace WinCap.Recording;

/// <summary>What to record and where to save it.</summary>
internal sealed record RecordingOptions(
    string Path,
    Rectangle Area,
    bool CaptureCursor,
    bool Microphone,
    bool SystemAudio,
    int FramesPerSecond = 30);

/// <summary>Outcome of a finished recording.</summary>
internal sealed record RecordingResult(string Path, TimeSpan Duration, Size VideoSize, bool HasAudio, IReadOnlyList<string> Warnings);

/// <summary>
/// Records a screen rectangle to an MP4 file (H.264 video, AAC audio) with the Media Foundation
/// Sink Writer. Frames are grabbed with GDI from the composed desktop on a timer thread; audio is
/// the microphone and/or system audio mixed by <see cref="AudioMixer"/> on a second thread.
/// Both use the same clock, so they stay in sync.
/// </summary>
internal sealed class ScreenRecorder
{
    // Limits of the Windows H.264 encoder (landscape / portrait).
    private const int MaxLongSide = 4096;
    private const int MaxShortSide = 2304;
    private const int MinSide = 16;
    private const long TicksPerSecond = 10_000_000; // Media Foundation time unit: 100 ns

    private readonly RecordingOptions _options;
    private readonly Size _videoSize;
    private readonly List<string> _warnings = [];
    private readonly object _writeLock = new();
    private readonly Stopwatch _clock = new();

    private IMFSinkWriter? _writer;
    private int _videoStream;
    private int _audioStream = -1;
    private AudioMixer? _mixer;
    private Thread? _videoThread;
    private Thread? _audioThread;
    private volatile bool _stopRequested;
    private volatile Exception? _error;
    private long _framesWritten;
    private long _audioFramesWritten;
    private TimeSpan _duration;

    private ScreenRecorder(RecordingOptions options)
    {
        _options = options;
        _videoSize = GetVideoSize(options.Area.Size);
    }

    /// <summary>Recording time so far.</summary>
    public TimeSpan Elapsed => _clock.Elapsed;

    /// <summary>Set when recording stopped working (e.g. the encoder failed); call <see cref="StopAsync"/>.</summary>
    public Exception? Error => _error;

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

            // Hardware encoders are faster, but some reject the setup: fall back to the software encoder.
            try
            {
                _writer = CreateWriter(hardware: true);
            }
            catch
            {
                TryDelete(_options.Path);
                _writer = CreateWriter(hardware: false);
            }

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
            TryDelete(_options.Path);
            MF.Shutdown();
            throw;
        }
    }

    private IMFSinkWriter CreateWriter(bool hardware)
    {
        IMFAttributes attributes = MF.CreateAttributes(2);
        IMFSinkWriter? writer = null;
        try
        {
            Guid key = MF.READWRITE_ENABLE_HARDWARE_TRANSFORMS;
            attributes.SetUINT32(ref key, hardware ? 1 : 0);
            key = MF.TRANSCODE_CONTAINERTYPE;
            Guid mp4 = MF.TranscodeContainerType_MPEG4;
            attributes.SetGUID(ref key, ref mp4);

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
        int fps = _options.FramesPerSecond;
        long frameSize = MF.Pack(_videoSize.Width, _videoSize.Height);
        // Screen content (text, sharp edges) needs a generous bitrate.
        int bitrate = (int)Math.Clamp((long)_videoSize.Width * _videoSize.Height * fps * 15 / 100, 2_000_000, 40_000_000);

        IMFMediaType output = MF.CreateMediaType();
        try
        {
            SetGuid(output, MF.MT_MAJOR_TYPE, MF.MediaType_Video);
            SetGuid(output, MF.MT_SUBTYPE, MF.VideoFormat_H264);
            SetInt(output, MF.MT_AVG_BITRATE, bitrate);
            SetInt(output, MF.MT_INTERLACE_MODE, MF.VideoInterlace_Progressive);
            SetInt(output, MF.MT_MPEG2_PROFILE, MF.H264Profile_High);
            SetLong(output, MF.MT_FRAME_SIZE, frameSize);
            SetLong(output, MF.MT_FRAME_RATE, MF.Pack(fps, 1));
            SetLong(output, MF.MT_PIXEL_ASPECT_RATIO, MF.Pack(1, 1));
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
            SetGuid(input, MF.MT_SUBTYPE, MF.VideoFormat_RGB32);
            SetInt(input, MF.MT_INTERLACE_MODE, MF.VideoInterlace_Progressive);
            SetLong(input, MF.MT_FRAME_SIZE, frameSize);
            SetLong(input, MF.MT_FRAME_RATE, MF.Pack(fps, 1));
            SetLong(input, MF.MT_PIXEL_ASPECT_RATIO, MF.Pack(1, 1));
            SetInt(input, MF.MT_DEFAULT_STRIDE, _videoSize.Width * 4); // top-down rows
            writer.SetInputMediaType(_videoStream, input, null);
        }
        finally
        {
            MF.Release(input);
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

    private static void SetGuid(IMFMediaType type, Guid key, Guid value) => type.SetGUID(ref key, ref value);
    private static void SetInt(IMFMediaType type, Guid key, int value) => type.SetUINT32(ref key, value);
    private static void SetLong(IMFMediaType type, Guid key, long value) => type.SetUINT64(ref key, value);

    private long Now => _clock.ElapsedTicks * TicksPerSecond / Stopwatch.Frequency;

    // ------------------------------------------------------------------
    //  Video
    // ------------------------------------------------------------------

    private unsafe void VideoLoop()
    {
        long interval = TicksPerSecond / _options.FramesPerSecond;
        Rectangle area = _options.Area;
        int width = _videoSize.Width, height = _videoSize.Height;
        int length = width * height * 4;
        bool scaled = width != area.Width || height != area.Height;
        double scale = (double)width / area.Width;

        timeBeginPeriod(1); // 1 ms sleep resolution for an even frame rate
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        var bmi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = width,
            biHeight = -height, // top-down
            biPlanes = 1,
            biBitCount = 32,
        };
        IntPtr dib = CreateDIBSection(screenDc, ref bmi, 0, out IntPtr bits, IntPtr.Zero, 0);
        IntPtr oldBitmap = SelectObject(memDc, dib);
        if (scaled) SetStretchBltMode(memDc, HALFTONE);
        var cursor = new CursorPainter();
        long last = -1;
        try
        {
            if (dib == IntPtr.Zero || bits == IntPtr.Zero)
                throw new InvalidOperationException("Could not allocate the frame buffer.");

            while (!_stopRequested)
            {
                long time = Now;
                if (time <= last) time = last + 1;

                if (scaled)
                    StretchBlt(memDc, 0, 0, width, height, screenDc, area.X, area.Y, area.Width, area.Height, SRCCOPY);
                else
                    BitBlt(memDc, 0, 0, width, height, screenDc, area.X, area.Y, SRCCOPY);
                GdiFlush();
                if (_options.CaptureCursor)
                    cursor.Draw(memDc, area.Location, scale);

                IMFSample sample = MF.CreateSample((void*)bits, length, time, interval);
                try
                {
                    lock (_writeLock) _writer!.WriteSample(_videoStream, sample);
                }
                finally
                {
                    MF.Release(sample);
                }
                _framesWritten++;
                last = time;

                // Wait for the next frame slot (frames that are late are skipped, not queued).
                long next = (Now / interval + 1) * interval;
                int waitMs = (int)((next - Now) / 10_000);
                if (waitMs > 0) Thread.Sleep(waitMs);
            }
        }
        catch (Exception ex)
        {
            _error = ex;
            _stopRequested = true;
        }
        finally
        {
            SelectObject(memDc, oldBitmap);
            if (dib != IntPtr.Zero) NativeMethods.DeleteObject(dib);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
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
            MF.Shutdown();
            if (!saved) TryDelete(_options.Path);
        }

        if (_error != null)
            _warnings.Add($"recording stopped early ({_error.Message.TrimEnd('.')})");
        return new RecordingResult(_options.Path, _duration, _videoSize, HasAudio, _warnings);
    }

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
    //  Cursor
    // ------------------------------------------------------------------

    /// <summary>Draws the mouse cursor into a frame; caches the hotspot of the current cursor shape.</summary>
    private sealed class CursorPainter
    {
        private IntPtr _cursor;
        private Point _hotspot;

        public void Draw(IntPtr hdc, Point origin, double scale)
        {
            var ci = new NativeMethods.CURSORINFO { cbSize = Marshal.SizeOf<NativeMethods.CURSORINFO>() };
            if (!NativeMethods.GetCursorInfo(ref ci) || (ci.flags & NativeMethods.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero)
                return;

            if (ci.hCursor != _cursor)
            {
                _cursor = ci.hCursor;
                _hotspot = Point.Empty;
                if (NativeMethods.GetIconInfo(ci.hCursor, out var ii))
                {
                    _hotspot = new Point(ii.xHotspot, ii.yHotspot);
                    if (ii.hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(ii.hbmMask);
                    if (ii.hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(ii.hbmColor);
                }
            }

            int x = (int)Math.Round((ci.ptScreenPos.X - origin.X) * scale) - _hotspot.X;
            int y = (int)Math.Round((ci.ptScreenPos.Y - origin.Y) * scale) - _hotspot.Y;
            NativeMethods.DrawIconEx(hdc, x, y, ci.hCursor, 0, 0, 0, IntPtr.Zero, NativeMethods.DI_NORMAL);
        }
    }

    // ------------------------------------------------------------------
    //  GDI / winmm
    // ------------------------------------------------------------------

    private const int SRCCOPY = 0x00CC0020;
    private const int HALFTONE = 4;

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr bits, IntPtr hSection, uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, int rop);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StretchBlt(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
        IntPtr hdcSrc, int xSrc, int ySrc, int wSrc, int hSrc, int rop);

    [DllImport("gdi32.dll")]
    private static extern int SetStretchBltMode(IntPtr hdc, int mode);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GdiFlush();

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint period);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint period);
}
