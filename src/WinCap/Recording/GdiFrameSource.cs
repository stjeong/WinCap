using System.Runtime.InteropServices;
using WinCap.Native;

namespace WinCap.Recording;

/// <summary>
/// Grabs frames with GDI from the composed desktop into system memory. Works everywhere (any
/// monitor layout, no GPU needed) but is too slow for large areas at 60 fps.
/// </summary>
internal sealed class GdiFrameSource : IFrameSource
{
    private readonly Rectangle _area;
    private readonly Rectangle[] _hidden; // in frame pixels
    private readonly Size _size;
    private readonly bool _captureCursor;
    private readonly bool _scaled;
    private readonly CursorPainter _cursor = new();

    private IntPtr _screenDc;
    private IntPtr _memDc;
    private IntPtr _dib;
    private IntPtr _bits;
    private IntPtr _oldBitmap;
    private int[]? _previous; // HasChanged: pixels at its last call

    public GdiFrameSource(Rectangle area, IReadOnlyList<Rectangle> hidden, Size videoSize, bool captureCursor)
    {
        _area = area;
        _size = videoSize;
        _captureCursor = captureCursor;
        _scaled = videoSize != area.Size;

        double sx = (double)videoSize.Width / area.Width, sy = (double)videoSize.Height / area.Height;
        _hidden = hidden.Select(r => Rectangle.Intersect(new Rectangle(Point.Empty, videoSize), Rectangle.FromLTRB(
            (int)Math.Floor((r.Left - area.Left) * sx), (int)Math.Floor((r.Top - area.Top) * sy),
            (int)Math.Ceiling((r.Right - area.Left) * sx), (int)Math.Ceiling((r.Bottom - area.Top) * sy)))).ToArray();
    }

    public Guid InputFormat => MF.VideoFormat_RGB32;

    public IMFDXGIDeviceManager? DeviceManager => null;

    public unsafe IMFSample? CaptureFrame(long time, long duration)
    {
        if (_screenDc == IntPtr.Zero) Open(); // on the capture thread: DCs belong to a thread

        if (_scaled)
            StretchBlt(_memDc, 0, 0, _size.Width, _size.Height, _screenDc, _area.X, _area.Y, _area.Width, _area.Height, SRCCOPY);
        else
            BitBlt(_memDc, 0, 0, _size.Width, _size.Height, _screenDc, _area.X, _area.Y, SRCCOPY);
        GdiFlush();
        if (_captureCursor)
        {
            _cursor.Draw(_memDc, _area.Location, (double)_size.Width / _area.Width);
            GdiFlush(); // the cursor must be drawn before the pixels are used
        }
        foreach (Rectangle r in _hidden)
        {
            for (int y = r.Top; y < r.Bottom; y++)
                new Span<int>((int*)_bits + (long)y * _size.Width + r.Left, r.Width).Clear();
        }

        return MF.CreateSample((void*)_bits, _size.Width * _size.Height * 4, time, duration);
    }

    public unsafe bool HasChanged()
    {
        var pixels = new ReadOnlySpan<int>((void*)_bits, _size.Width * _size.Height);
        bool first = _previous == null;
        _previous ??= new int[pixels.Length];
        if (!first && pixels.SequenceEqual(_previous)) return false;
        pixels.CopyTo(_previous);
        return !first;
    }

    private void Open()
    {
        _screenDc = GetDC(IntPtr.Zero);
        _memDc = CreateCompatibleDC(_screenDc);
        var bmi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = _size.Width,
            biHeight = -_size.Height, // top-down
            biPlanes = 1,
            biBitCount = 32,
        };
        _dib = CreateDIBSection(_screenDc, ref bmi, 0, out _bits, IntPtr.Zero, 0);
        if (_dib == IntPtr.Zero || _bits == IntPtr.Zero)
            throw new InvalidOperationException("Could not allocate the frame buffer.");
        _oldBitmap = SelectObject(_memDc, _dib);
        if (_scaled) SetStretchBltMode(_memDc, HALFTONE);
    }

    public void EndCapture()
    {
        if (_screenDc == IntPtr.Zero) return;
        if (_oldBitmap != IntPtr.Zero) SelectObject(_memDc, _oldBitmap);
        if (_dib != IntPtr.Zero) NativeMethods.DeleteObject(_dib);
        DeleteDC(_memDc);
        ReleaseDC(IntPtr.Zero, _screenDc);
        _screenDc = _memDc = _dib = _bits = _oldBitmap = IntPtr.Zero;
    }

    public void Dispose()
    {
        // everything is freed by EndCapture on the capture thread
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
    //  GDI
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
}
