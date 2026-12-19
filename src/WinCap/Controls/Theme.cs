using System.Drawing.Drawing2D;

namespace WinCap.Controls;

/// <summary>
/// Colours and drawing helpers: a dark "graphite + lime" and a light palette, switched with <see cref="SetDark"/>.
/// Painting code reads the properties each time, so a repaint picks up the current palette.
/// Colours copied into control properties are switched by <see cref="Recolor"/>.
/// </summary>
internal static class Theme
{
    private sealed record Palette(
        Color Header, Color Surface, Color Raised, Color RaisedHover, Color RaisedSelected, Color Border, Color Divider,
        Color Text, Color TextMuted, Color TextDim,
        Color Accent, Color AccentHover, Color AccentPressed, Color OnAccent,
        Color Warning, Color CloseHover)
    {
        public Color[] All => [Header, Surface, Raised, RaisedHover, RaisedSelected, Border, Divider,
            Text, TextMuted, TextDim, Accent, AccentHover, AccentPressed, OnAccent, Warning, CloseHover];
    }

    // Within a palette every colour is different, so Recolor can tell which role a colour has.
    private static readonly Palette DarkPalette = new(
        Header: Color.FromArgb(18, 20, 24),
        Surface: Color.FromArgb(26, 29, 34),
        Raised: Color.FromArgb(36, 40, 47),
        RaisedHover: Color.FromArgb(48, 53, 61),
        RaisedSelected: Color.FromArgb(62, 68, 78),
        Border: Color.FromArgb(52, 57, 66),
        Divider: Color.FromArgb(38, 42, 49),
        Text: Color.FromArgb(230, 232, 235),
        TextMuted: Color.FromArgb(150, 157, 167),
        TextDim: Color.FromArgb(104, 111, 121),
        Accent: Color.FromArgb(197, 240, 90),
        AccentHover: Color.FromArgb(214, 248, 132),
        AccentPressed: Color.FromArgb(168, 210, 68),
        OnAccent: Color.FromArgb(22, 25, 18),
        Warning: Color.FromArgb(255, 176, 92),
        CloseHover: Color.FromArgb(196, 43, 28));

    private static readonly Palette LightPalette = new(
        Header: Color.FromArgb(238, 240, 243),
        Surface: Color.FromArgb(250, 250, 251),
        Raised: Color.FromArgb(232, 234, 238),
        RaisedHover: Color.FromArgb(220, 223, 229),
        RaisedSelected: Color.FromArgb(205, 210, 218),
        Border: Color.FromArgb(196, 201, 209),
        Divider: Color.FromArgb(226, 229, 234),
        Text: Color.FromArgb(28, 31, 36),
        TextMuted: Color.FromArgb(86, 93, 104),
        TextDim: Color.FromArgb(142, 148, 158),
        Accent: Color.FromArgb(78, 130, 8),
        AccentHover: Color.FromArgb(94, 150, 20),
        AccentPressed: Color.FromArgb(64, 110, 4),
        OnAccent: Color.FromArgb(255, 255, 255),
        Warning: Color.FromArgb(190, 100, 0),
        CloseHover: Color.FromArgb(196, 43, 28));

    private static Palette _p = DarkPalette;

    public static bool IsDark => _p == DarkPalette;

    public static Color Header => _p.Header;
    public static Color Surface => _p.Surface;
    public static Color Raised => _p.Raised;
    public static Color RaisedHover => _p.RaisedHover;
    public static Color RaisedSelected => _p.RaisedSelected;
    public static Color Border => _p.Border;
    public static Color Divider => _p.Divider;

    public static Color Text => _p.Text;
    public static Color TextMuted => _p.TextMuted;
    public static Color TextDim => _p.TextDim;

    public static Color Accent => _p.Accent;
    public static Color AccentHover => _p.AccentHover;
    public static Color AccentPressed => _p.AccentPressed;
    public static Color OnAccent => _p.OnAccent;

    public static Color Warning => _p.Warning;
    public static Color CloseHover => _p.CloseHover;

    // Windows drawn over the screen (region selection, countdown, monitor numbers) stay dark in both themes.
    public static Color OverlayBack => DarkPalette.Header;
    public static Color OverlayAccent => DarkPalette.Accent;
    public static Color OverlayMuted => DarkPalette.TextMuted;

    public const string IconFont = "Segoe MDL2 Assets";

    /// <summary>
    /// Chooses the palette and the colour mode of standard controls (text boxes, buttons) in windows created later.
    /// Returns false when it was already set.
    /// </summary>
    public static bool SetDark(bool dark)
    {
        Palette next = dark ? DarkPalette : LightPalette;
        if (next == _p) return false;
        _p = next;
#pragma warning disable WFO5001 // Dark mode is experimental in .NET 9.
        Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
#pragma warning restore WFO5001
        return true;
    }

    /// <summary>
    /// After <see cref="SetDark"/>: replaces colours of the <paramref name="from"/> palette in the properties
    /// of <paramref name="root"/> and its child controls with the same role in the current palette, and repaints.
    /// </summary>
    public static void Recolor(Control root, bool fromDark)
    {
        Palette from = fromDark ? DarkPalette : LightPalette;
        if (from == _p) return;
        var map = new Dictionary<int, Color>();
        Color[] a = from.All, b = _p.All;
        for (int i = 0; i < a.Length; i++) map.TryAdd(a[i].ToArgb(), b[i]);
        Color Map(Color c) => map.TryGetValue(c.ToArgb(), out Color n) ? n : c;

        void Walk(Control c)
        {
            c.BackColor = Map(c.BackColor);
            c.ForeColor = Map(c.ForeColor);
            if (c is ButtonBase { FlatStyle: FlatStyle.Flat } button)
            {
                var f = button.FlatAppearance;
                if (!f.BorderColor.IsEmpty) f.BorderColor = Map(f.BorderColor);
                if (!f.CheckedBackColor.IsEmpty) f.CheckedBackColor = Map(f.CheckedBackColor);
                if (!f.MouseOverBackColor.IsEmpty) f.MouseOverBackColor = Map(f.MouseOverBackColor);
                if (!f.MouseDownBackColor.IsEmpty) f.MouseDownBackColor = Map(f.MouseDownBackColor);
            }
            if (c is ComboBox && c.IsHandleCreated)
            {
                // WinForms gives combo boxes created in dark mode the dark drop-down button theme; switch it too.
                SetWindowTheme(c.Handle, IsDark ? "DarkMode_CFD" : null, null);
            }
            if (c is LinkLabel link)
            {
                link.LinkColor = Map(link.LinkColor);
                link.ActiveLinkColor = Map(link.ActiveLinkColor);
                link.VisitedLinkColor = Map(link.VisitedLinkColor);
            }
            foreach (Control child in c.Controls) Walk(child);
        }

        root.SuspendLayout();
        Walk(root);
        root.ResumeLayout(false);
        root.Invalidate(true);
    }

    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? subAppName, string? subIdList);

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
