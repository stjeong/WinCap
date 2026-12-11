using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using WinCap.Controls;
using WinCap.Native;

namespace WinCap.Recording;

/// <summary>
/// Small floating bar shown while recording: blinking dot, elapsed time and a Stop button with its hotkey.
/// It is excluded from screen capture, so it never appears in the video even inside the area.
/// Drag it anywhere except the button to move it.
/// </summary>
internal sealed class RecordingToolbar : Form
{
    private const string StopText = "Stop";
    private const TextFormatFlags TextFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

    private static readonly Color RecordRed = Color.FromArgb(240, 72, 72);

    private readonly ScreenRecorder _recorder;
    private readonly string? _stopHotkey;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 200 };
    private Font _timeFont;
    private Font _buttonFont;
    private Rectangle _stopBounds;
    private bool _stopHover;
    private bool _stopRaised;

    /// <summary>Raised once, when the user clicks Stop or the recorder reports an error.</summary>
    public event EventHandler? StopRequested;

    /// <param name="stopHotkey">Text of the hotkey that stops the recording, shown on the button; null when there is none.</param>
    public RecordingToolbar(ScreenRecorder recorder, string? stopHotkey)
    {
        _recorder = recorder;
        _stopHotkey = stopHotkey;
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
            if (_recorder.Error != null) RequestStop();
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
        _stopBounds = new Rectangle(S(96), S(6), stopWidth, S(28));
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
        bool hover = _stopBounds.Contains(e.Location);
        if (hover != _stopHover)
        {
            _stopHover = hover;
            Cursor = hover ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_stopHover)
        {
            _stopHover = false;
            Invalidate();
        }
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
