using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using WinCap.Controls;
using WinCap.Native;

namespace WinCap.Recording;

/// <summary>
/// Small floating bar shown while recording. First row: blinking dot, elapsed time (and the maximum length), the auto stop
/// check box and a Stop button with its hotkey. Second row: microphone and system audio with their
/// levels, and the video settings in use.
/// It is excluded from screen capture, so it never appears in the video even inside the area.
/// Drag it anywhere except the button and the check box to move it.
/// </summary>
internal sealed class RecordingToolbar : Form
{
    private const string StopText = "Stop";
    private const TextFormatFlags TextFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

    // Audio indicator, in 96 DPI pixels
    private const int AudioTextLeft = 19;
    private const int MeterBars = 5;
    private const int MeterWidth = MeterBars * 5 - 2;

    private static readonly Color RecordRed = Color.FromArgb(240, 72, 72);

    private readonly ScreenRecorder _recorder;
    private readonly string? _stopHotkey;
    private readonly string _autoStopText;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };
    private readonly ToolTip _toolTip = new();
    private readonly AudioIndicator[] _audio =
    [
        new(AudioInput.Microphone, "Mic", "Microphone", "\uE720", "\uEC54"),
        new(AudioInput.SystemAudio, "System", "System audio", "\uE767", "\uE74F"),
    ];
    private AudioIndicator? _toolTipShown;
    private Font _timeFont;
    private Font _buttonFont;
    private Font _iconFont;
    private Rectangle _settingsBounds;
    private int _timeWidth;
    private readonly string? _maxText;
    private Rectangle _autoStopBounds;
    private Rectangle _stopBounds;
    private bool _autoStopHover;
    private bool _stopHover;
    private bool _stopRaised;

    /// <summary>Raised once, when the user clicks Stop, or the recorder stopped by itself (auto stop, error).</summary>
    public event EventHandler? StopRequested;

    /// <summary>Raised when the user switches auto stop on or off.</summary>
    public event EventHandler? AutoStopChanged;

    /// <param name="autoStopSeconds">Shown on the auto stop check box.</param>
    /// <param name="stopHotkey">Text of the hotkey that stops the recording, shown on the button; null when there is none.</param>
    public RecordingToolbar(ScreenRecorder recorder, string? stopHotkey, int autoStopSeconds)
    {
        _recorder = recorder;
        _stopHotkey = stopHotkey;
        _autoStopText = $"Auto stop {autoStopSeconds}s";
        _maxText = recorder.MaxDuration is { } max ? " / " + ScreenRecorder.FormatDuration(max) : null;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        AutoScaleMode = AutoScaleMode.None; // sized from DeviceDpi in ApplyDpi
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Theme.Header;
        Text = "WinCap Recording";
        _timeFont = new Font("Segoe UI Semibold", 14F, GraphicsUnit.Pixel);
        _buttonFont = new Font("Segoe UI", 12F, GraphicsUnit.Pixel);
        _iconFont = new Font(Theme.IconFont, 14F, GraphicsUnit.Pixel);
        UpdateAudio();
        ApplyDpi(DeviceDpi);

        _timer.Tick += (_, _) =>
        {
            if (_recorder.Error != null || _recorder.AutoStopped || _recorder.MaxDurationReached) RequestStop();
            UpdateAudio();
            Invalidate();
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.TrySetRoundedCorners(Handle);
        ExcludeFromCapture(Handle);
        ApplyDpi(DeviceDpi);
        _timer.Start();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyDpi(e.DeviceDpiNew);
    }

    /// <summary>Places the bar above the area (or below it, or at the top of its monitor).</summary>
    public void PlaceNear(Rectangle area)
    {
        Rectangle work = Screen.FromRectangle(area).WorkingArea;
        int gap = Scale(8);
        int x = area.Left + (area.Width - Width) / 2;
        int y = area.Top - Height - gap;
        if (y < work.Top)
        {
            y = area.Bottom + gap;
            if (y + Height > work.Bottom) y = work.Top + gap; // fullscreen: inside the area (not captured)
        }
        x = Math.Clamp(x, work.Left + gap, Math.Max(work.Left + gap, work.Right - Width - gap));
        Location = new Point(x, y);
    }

    private int Scale(int logical) => (int)Math.Round(logical * DeviceDpi / 96.0);

    private void ApplyDpi(int dpi)
    {
        float factor = dpi / 96f;
        // Pixel-sized fonts scaled by hand: independent of the form's own DPI handling.
        _timeFont.Dispose();
        _buttonFont.Dispose();
        _iconFont.Dispose();
        _iconFont = new Font(Theme.IconFont, 14F * factor, GraphicsUnit.Pixel);
        _timeFont = new Font("Segoe UI Semibold", 14F * factor, GraphicsUnit.Pixel);
        _buttonFont = new Font("Segoe UI", 12F * factor, GraphicsUnit.Pixel);

        int S(int v) => (int)Math.Round(v * factor);
        // The button is as wide as its text: square, "Stop", hotkey.
        int stopWidth = S(26) + TextWidth(StopText) + S(10);
        if (_stopHotkey != null) stopWidth += S(8) + TextWidth(_stopHotkey);
        int x = S(13);
        foreach (AudioIndicator a in _audio)
        {
            int width = S(AudioTextLeft) + TextWidth(a.Label);
            if (_recorder.IsRequested(a.Input)) width += S(6 + MeterWidth);
            a.Bounds = new Rectangle(x, S(37), width, S(22));
            x = a.Bounds.Right + S(14);
        }
        _settingsBounds = new Rectangle(x, S(37), TextWidth(_recorder.SettingsText), S(22));
        // Room for the longest elapsed time, then the maximum length
        bool hours = _recorder.MaxDuration?.TotalHours >= 1;
        _timeWidth = TextRenderer.MeasureText(hours ? "0:00:00" : "00:00", _timeFont, Size.Empty, TextFlags).Width + S(2);
        if (_maxText != null) _timeWidth += TextWidth(_maxText);
        _autoStopBounds = new Rectangle(Math.Max(S(98), S(32) + _timeWidth + S(6)), S(6), S(6) + S(14) + S(6) + TextWidth(_autoStopText) + S(8), S(28));
        _stopBounds = new Rectangle(_autoStopBounds.Right + S(6), S(6), stopWidth, S(28));
        Size = new Size(Math.Max(_stopBounds.Right + S(6), _settingsBounds.Right + S(14)), S(64));
        // Right-aligned below the Stop button
        _settingsBounds.X = Width - S(14) - _settingsBounds.Width;
        Invalidate();
    }

    /// <summary>Reads the state and level of the microphone and the system audio.</summary>
    private void UpdateAudio()
    {
        foreach (AudioIndicator a in _audio)
        {
            float? peak = _recorder.TakePeak(a.Input);
            a.Recording = peak != null;
            // -50 dB .. 0 dB as 0 .. 1; rises at once and falls slowly.
            float level = peak > 0 ? Math.Clamp(1 + 20 * MathF.Log10(peak.Value) / 50, 0, 1) : 0;
            a.Level = Math.Max(level, a.Level - 0.12f);
        }
    }

    private void DrawAudio(Graphics g, AudioIndicator a, float factor)
    {
        int S(int v) => (int)Math.Round(v * factor);
        bool requested = _recorder.IsRequested(a.Input);
        Color color = a.Recording ? Theme.Accent : requested ? Theme.Warning : Theme.TextDim;
        Rectangle r = a.Bounds;
        TextRenderer.DrawText(g, a.Recording ? a.Glyph : a.OffGlyph, _iconFont, r, color, TextFlags);
        r = Rectangle.FromLTRB(r.Left + S(AudioTextLeft), r.Top, r.Right, r.Bottom);
        TextRenderer.DrawText(g, a.Label, _buttonFont, r, a.Recording ? Theme.Text : color, TextFlags);
        if (!requested) return;

        // Level: bars of rising height, lit from the left
        int lit = (int)Math.Ceiling(a.Level * MeterBars);
        int left = a.Bounds.Right - S(MeterWidth);
        int bottom = a.Bounds.Top + (a.Bounds.Height + S(14)) / 2;
        using var on = new SolidBrush(Theme.Accent);
        using var off = new SolidBrush(Theme.RaisedSelected);
        for (int i = 0; i < MeterBars; i++)
        {
            int height = S(4 + i * 10 / (MeterBars - 1));
            g.FillRectangle(a.Recording && i < lit ? on : off, left + S(i * 5), bottom - height, S(3), height);
        }
    }

    private void UpdateToolTip(Point location)
    {
        AudioIndicator? a = Array.Find(_audio, x => x.Bounds.Contains(location));
        if (a == _toolTipShown) return;
        _toolTipShown = a;
        _toolTip.SetToolTip(this, a == null ? null
            : a.Recording ? $"{a.Name} is being recorded"
            : _recorder.IsRequested(a.Input) ? $"{a.Name} can't be recorded (no device, no access or disconnected)"
            : $"{a.Name} is not recorded (off in the options)");
    }

    private int TextWidth(string text) => TextRenderer.MeasureText(text, _buttonFont, Size.Empty, TextFlags).Width;

    protected override void OnPaint(PaintEventArgs e)
    {
        float factor = DeviceDpi / 96f;
        int S(int v) => (int)Math.Round(v * factor);
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var border = new Pen(Theme.Border, Math.Max(1, S(1))))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        // Blinking record dot
        TimeSpan elapsed = _recorder.Elapsed;
        bool on = elapsed.Milliseconds < 600;
        int dot = S(10);
        using (var brush = new SolidBrush(on ? RecordRed : Color.FromArgb(110, RecordRed)))
            g.FillEllipse(brush, S(14), _stopBounds.Top + (_stopBounds.Height - dot) / 2, dot, dot);

        string time = ScreenRecorder.FormatDuration(elapsed);
        var timeRect = new Rectangle(S(32), _stopBounds.Top, _timeWidth, _stopBounds.Height);
        TextRenderer.DrawText(g, time, _timeFont, timeRect, Theme.Text, TextFlags);
        if (_maxText != null)
        {
            int left = timeRect.Left + TextRenderer.MeasureText(g, time, _timeFont, Size.Empty, TextFlags).Width;
            TextRenderer.DrawText(g, _maxText, _buttonFont, Rectangle.FromLTRB(left, timeRect.Top + S(1), timeRect.Right + S(8), timeRect.Bottom), Theme.TextMuted, TextFlags);
        }

        foreach (AudioIndicator a in _audio) DrawAudio(g, a, factor);
        TextRenderer.DrawText(g, _recorder.SettingsText, _buttonFont, _settingsBounds, Theme.TextMuted, TextFlags);

        // Auto stop check box
        bool autoStop = _recorder.AutoStop;
        if (_autoStopHover)
        {
            using var path = Theme.RoundRect(_autoStopBounds, S(6));
            using var fill = new SolidBrush(Theme.RaisedHover);
            g.FillPath(fill, path);
        }
        int boxSize = S(14);
        var box = new Rectangle(_autoStopBounds.Left + S(6), _autoStopBounds.Top + (_autoStopBounds.Height - boxSize) / 2, boxSize, boxSize);
        using (var path = Theme.RoundRect(box, S(3)))
        {
            if (autoStop)
            {
                using var fill = new SolidBrush(Theme.Accent);
                g.FillPath(fill, path);
                using var check = new Pen(Theme.OnAccent, 1.8f * factor) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLines(check,
                [
                    new PointF(box.Left + 3.2f * factor, box.Top + 7.2f * factor),
                    new PointF(box.Left + 6f * factor, box.Top + 10f * factor),
                    new PointF(box.Left + 10.8f * factor, box.Top + 4.4f * factor),
                ]);
            }
            else
            {
                using var outline = new Pen(Theme.TextMuted, Math.Max(1, S(1)));
                g.DrawPath(outline, path);
            }
        }
        TextRenderer.DrawText(g, _autoStopText, _buttonFont,
            Rectangle.FromLTRB(box.Right + S(6), _autoStopBounds.Top, _autoStopBounds.Right, _autoStopBounds.Bottom),
            autoStop ? Theme.Text : Theme.TextMuted, TextFlags);

        // Stop button
        using (var path = Theme.RoundRect(_stopBounds, S(6)))
        using (var fill = new SolidBrush(_stopHover ? Theme.RaisedHover : Theme.Raised))
            g.FillPath(fill, path);
        int square = S(10);
        var squareRect = new Rectangle(_stopBounds.Left + S(10), _stopBounds.Top + (_stopBounds.Height - square) / 2, square, square);
        using (var red = new SolidBrush(RecordRed))
            g.FillRectangle(red, squareRect);
        var textRect = Rectangle.FromLTRB(squareRect.Right + S(6), _stopBounds.Top, _stopBounds.Right - S(4), _stopBounds.Bottom);
        TextRenderer.DrawText(g, StopText, _buttonFont, textRect, Theme.Text, TextFlags);
        if (_stopHotkey != null)
        {
            textRect = Rectangle.FromLTRB(textRect.Left + TextWidth(StopText) + S(8), textRect.Top, textRect.Right, textRect.Bottom);
            TextRenderer.DrawText(g, _stopHotkey, _buttonFont, textRect, Theme.TextMuted, TextFlags);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHover(_stopBounds.Contains(e.Location), _autoStopBounds.Contains(e.Location));
        UpdateToolTip(e.Location);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(false, false);
    }

    private void SetHover(bool stop, bool autoStop)
    {
        if (stop == _stopHover && autoStop == _autoStopHover) return;
        _stopHover = stop;
        _autoStopHover = autoStop;
        Cursor = stop || autoStop ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (_stopBounds.Contains(e.Location))
        {
            RequestStop();
            return;
        }
        if (_autoStopBounds.Contains(e.Location))
        {
            _recorder.AutoStop = !_recorder.AutoStop;
            Invalidate();
            AutoStopChanged?.Invoke(this, EventArgs.Empty);
            return;
        }
        // Drag the bar
        NativeMethods.ReleaseCapture();
        NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, IntPtr.Zero);
    }

    /// <summary>One sound input on the bar.</summary>
    private sealed class AudioIndicator(AudioInput input, string label, string name, string glyph, string offGlyph)
    {
        public AudioInput Input => input;
        public string Label => label;
        public string Name => name;
        public string Glyph => glyph;
        public string OffGlyph => offGlyph;
        public Rectangle Bounds;
        public bool Recording;
        public float Level;
    }

    private void RequestStop()
    {
        if (_stopRaised) return;
        _stopRaised = true;
        _timer.Stop();
        StopRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Keeps a window out of screenshots and recordings (Windows 10 2004+; ignored before).</summary>
    internal static void ExcludeFromCapture(IntPtr hwnd)
    {
        const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        try
        {
            SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
        }
        catch
        {
            // not supported
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _toolTip.Dispose();
            _timeFont.Dispose();
            _buttonFont.Dispose();
            _iconFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
