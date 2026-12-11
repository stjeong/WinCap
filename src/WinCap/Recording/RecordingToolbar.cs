using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using WinCap.Controls;
using WinCap.Native;

namespace WinCap.Recording;

/// <summary>
/// Small floating bar shown while recording: blinking dot, elapsed time, the auto stop
/// check box and a Stop button with its hotkey.
/// It is excluded from screen capture, so it never appears in the video even inside the area.
/// Drag it anywhere except the button and the check box to move it.
/// </summary>
internal sealed class RecordingToolbar : Form
{
    private const string StopText = "Stop";
    private const TextFormatFlags TextFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

    private static readonly Color RecordRed = Color.FromArgb(240, 72, 72);

    private readonly ScreenRecorder _recorder;
    private readonly string? _stopHotkey;
    private readonly string _autoStopText;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 200 };
    private Font _timeFont;
    private Font _buttonFont;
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
        ApplyDpi(DeviceDpi);

        _timer.Tick += (_, _) =>
        {
            if (_recorder.Error != null || _recorder.AutoStopped) RequestStop();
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
        _timeFont = new Font("Segoe UI Semibold", 14F * factor, GraphicsUnit.Pixel);
        _buttonFont = new Font("Segoe UI", 12F * factor, GraphicsUnit.Pixel);

        int S(int v) => (int)Math.Round(v * factor);
        // The button is as wide as its text: square, "Stop", hotkey.
        int stopWidth = S(26) + TextWidth(StopText) + S(10);
        if (_stopHotkey != null) stopWidth += S(8) + TextWidth(_stopHotkey);
        _autoStopBounds = new Rectangle(S(98), S(6), S(6) + S(14) + S(6) + TextWidth(_autoStopText) + S(8), S(28));
        _stopBounds = new Rectangle(_autoStopBounds.Right + S(6), S(6), stopWidth, S(28));
        Size = new Size(_stopBounds.Right + S(6), S(40));
        Invalidate();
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
            g.FillEllipse(brush, S(14), (Height - dot) / 2, dot, dot);

        string time = elapsed.TotalHours >= 1 ? elapsed.ToString(@"h\:mm\:ss") : elapsed.ToString(@"mm\:ss");
        TextRenderer.DrawText(g, time, _timeFont, new Rectangle(S(32), 0, S(62), Height), Theme.Text, TextFlags);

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
                using var check = new Pen(Theme.Header, 1.8f * factor) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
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
            _timeFont.Dispose();
            _buttonFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
