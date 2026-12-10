using WinCap.Native;

namespace WinCap.Recording;

/// <summary>
/// Thin red outline drawn just outside the recorded area: click-through, never activated and
/// excluded from capture. Its bounds are physical pixels and are kept on DPI changes.
/// </summary>
internal sealed class RecordingFrame : Form
{
    private const int Gap = 1;       // pixels between the area and the outline
    private const int Thickness = 2; // outline width in pixels

    private readonly Rectangle _bounds;

    public RecordingFrame(Rectangle area)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(240, 72, 72);
        Opacity = 0.9; // layered, so WS_EX_TRANSPARENT makes it click-through

        _bounds = Rectangle.Inflate(area, Gap + Thickness, Gap + Thickness);
        Bounds = _bounds;
        var ring = new Region(new Rectangle(Point.Empty, _bounds.Size));
        ring.Exclude(new Rectangle(Thickness, Thickness, _bounds.Width - 2 * Thickness, _bounds.Height - 2 * Thickness));
        Region = ring;
    }

    /// <summary>False when the area fills its monitor: the outline would only show on the neighbors.</summary>
    public static bool IsUseful(Rectangle area) => !area.Contains(Screen.FromRectangle(area).Bounds);

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE |
                          NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_LAYERED;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RecordingToolbar.ExcludeFromCapture(Handle);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_DPICHANGED)
        {
            // The outline is in physical pixels: ignore the suggested (rescaled) bounds.
            Bounds = _bounds;
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }
}
