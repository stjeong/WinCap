namespace WinCap.Capture;

/// <summary>Screen area to capture; <paramref name="Hidden"/> parts (monitors that were not chosen) are blacked out.</summary>
internal sealed record CaptureArea(Rectangle Bounds, IReadOnlyList<Rectangle> Hidden)
{
    public CaptureArea(Rectangle bounds) : this(bounds, []) { }
}

/// <summary>A connected monitor with the number WinCap shows for it.</summary>
internal sealed record MonitorInfo(int Number, string DeviceName, Rectangle Bounds)
{
    /// <summary>All monitors, numbered 1..n in the order of their Windows display numbers (\\.\DISPLAY1, ...).</summary>
    public static IReadOnlyList<MonitorInfo> GetAll() =>
        Screen.AllScreens
            .OrderBy(s => DisplayNumber(s.DeviceName))
            .ThenBy(s => s.DeviceName, StringComparer.OrdinalIgnoreCase)
            .Select((s, i) => new MonitorInfo(i + 1, s.DeviceName, s.Bounds))
            .ToList();

    /// <summary>
    /// The smallest rectangle around the <paramref name="chosen"/> monitors. Monitors in between
    /// that were not chosen are listed as hidden. Null when nothing is chosen.
    /// </summary>
    public static CaptureArea? GetArea(IReadOnlyList<MonitorInfo> all, Func<MonitorInfo, bool> chosen)
    {
        var selected = all.Where(chosen).ToList();
        if (selected.Count == 0) return null;

        Rectangle bounds = selected.Select(m => m.Bounds).Aggregate(Rectangle.Union);
        var hidden = all.Where(m => !chosen(m))
            .Select(m => Rectangle.Intersect(m.Bounds, bounds))
            .Where(r => r.Width > 0 && r.Height > 0)
            .ToList();
        return new CaptureArea(bounds, hidden);
    }

    private static int DisplayNumber(string deviceName)
    {
        string digits = new(deviceName.Reverse().TakeWhile(char.IsAsciiDigit).Reverse().ToArray());
        return int.TryParse(digits, out int n) ? n : int.MaxValue;
    }
}
