using System.Diagnostics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace WinCap.Recording;

/// <summary>
/// Captures a part of one monitor with Windows.Graphics.Capture. Frames never leave GPU memory:
/// monitor texture → cropped copy → scaled and converted to NV12 by the Direct3D 11 video
/// processor → texture sample for the hardware encoder.
/// </summary>
internal sealed class GpuFrameSource : IFrameSource
{
    private const int InitialSamples = 4;
    private const int MaxSamples = 16; // frames the encoder may hold; when all are in use a frame is left out
    private const int FramePoolBuffers = 3;
    private static readonly TimeSpan FirstFrameTimeout = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan ConsentTimeout = TimeSpan.FromSeconds(15);

    private readonly Rectangle _monitorArea; // recorded area, relative to the monitor
    private readonly Size _videoSize;

    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private ID3D11VideoDevice? _videoDevice;
    private ID3D11VideoContext1? _videoContext;
    private ID3D11VideoProcessorEnumerator? _enumerator;
    private ID3D11VideoProcessor? _processor;
    private ID3D11Texture2D? _canvas; // the area as last captured; reused while the screen does not change
    private ID3D11VideoProcessorInputView? _canvasView;

    // HasChanged: the last two versions of the canvas, readable by the CPU
    private readonly ID3D11Texture2D?[] _snapshots = new ID3D11Texture2D?[2];
    private int _latestSnapshot;
    private bool _canvasUpdated;
    private bool _comparePending;

    private IMFDXGIDeviceManager? _deviceManager;
    private IMFVideoSampleAllocatorEx? _allocator;

    private IDirect3DDevice? _winrtDevice;
    private GraphicsCaptureItem? _item;
    private Direct3D11CaptureFramePool? _framePool;
    private GraphicsCaptureSession? _session;
    private Windows.Graphics.SizeInt32 _poolSize;
    private volatile bool _monitorLost;

    /// <param name="adapterIndex">DXGI adapter from <see cref="GetAdapters"/>.</param>
    /// <param name="monitor">HMONITOR that contains <paramref name="area"/>.</param>
    public GpuFrameSource(int adapterIndex, IntPtr monitor, Rectangle area, Size videoSize, bool captureCursor, int framesPerSecond)
    {
        Rectangle monitorBounds = GetMonitorBounds(monitor);
        _monitorArea = area;
        _monitorArea.Offset(-monitorBounds.X, -monitorBounds.Y);
        _videoSize = videoSize;

        using (var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>())
        {
            factory.EnumAdapters1((uint)adapterIndex, out IDXGIAdapter1 adapter).CheckError();
            using (adapter)
            {
                D3D11.D3D11CreateDevice(adapter, DriverType.Unknown,
                    DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport,
                    [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0], out ID3D11Device? device).CheckError();
                _device = device!;
            }
        }
        _context = _device.ImmediateContext;

        try
        {
            // The encoder and the capture API use the device on their own threads.
            using (var multithread = _device.QueryInterface<ID3D11Multithread>())
                multithread.SetMultithreadProtected(true);

            CreateProcessor(framesPerSecond);
            _deviceManager = MF.CreateDeviceManager(_device.NativePointer);
            CreateAllocator(framesPerSecond);
            StartCapture(monitor, captureCursor, framesPerSecond);
        }
        catch
        {
            EndCapture();
            Dispose();
            throw;
        }
    }

    /// <summary>Windows 10 2004 or later (needed to choose whether the cursor is captured).</summary>
    public static bool IsSupported
    {
        get
        {
            try
            {
                return OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) && GraphicsCaptureSession.IsSupported();
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>The recorded monitor was disconnected, so capturing failed.</summary>
    public bool MonitorLost => _monitorLost;

    public Guid InputFormat => MF.VideoFormat_NV12;

    public IMFDXGIDeviceManager? DeviceManager => _deviceManager;

    /// <summary>The monitor that contains all of <paramref name="area"/>, or null when it spans several.</summary>
    public static IntPtr? FindMonitor(Rectangle area)
    {
        var rect = new RECT { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom };
        IntPtr monitor = MonitorFromRect(ref rect, MONITOR_DEFAULTTONEAREST);
        return monitor != IntPtr.Zero && GetMonitorBounds(monitor).Contains(area) ? monitor : null;
    }

    /// <summary>GPUs to try: the one that drives <paramref name="monitor"/> first, then the others.</summary>
    public static IReadOnlyList<int> GetAdapters(IntPtr monitor)
    {
        var adapters = new List<int>();
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            for (uint i = 0; factory.EnumAdapters1(i, out IDXGIAdapter1 adapter).Success; i++)
            {
                using (adapter)
                {
                    if ((adapter.Description1.Flags & AdapterFlags.Software) != 0) continue;

                    bool drivesMonitor = false;
                    for (uint o = 0; adapter.EnumOutputs(o, out IDXGIOutput output).Success; o++)
                    {
                        using (output)
                            drivesMonitor |= output.Description.Monitor == monitor;
                    }
                    if (drivesMonitor) adapters.Insert(0, (int)i);
                    else adapters.Add((int)i);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not list the GPUs: {ex.Message}");
        }
        return adapters;
    }

    // ------------------------------------------------------------------
    //  Setup
    // ------------------------------------------------------------------

    private void CreateProcessor(int framesPerSecond)
    {
        // An odd last row / column is cut off when the size is kept; otherwise the whole area is scaled.
        bool scaled = _videoSize.Width != (_monitorArea.Width & ~1) || _videoSize.Height != (_monitorArea.Height & ~1);
        Size source = scaled ? _monitorArea.Size : _videoSize;

        _videoDevice = _device.QueryInterface<ID3D11VideoDevice>();
        _videoContext = _context.QueryInterface<ID3D11VideoContext1>();
        var rate = new Rational((uint)framesPerSecond, 1);
        _enumerator = _videoDevice.CreateVideoProcessorEnumerator(new VideoProcessorContentDescription
        {
            InputFrameFormat = VideoFrameFormat.Progressive,
            InputFrameRate = rate,
            InputWidth = (uint)_monitorArea.Width,
            InputHeight = (uint)_monitorArea.Height,
            OutputFrameRate = rate,
            OutputWidth = (uint)_videoSize.Width,
            OutputHeight = (uint)_videoSize.Height,
            Usage = VideoUsage.PlaybackNormal,
        });
        _processor = _videoDevice.CreateVideoProcessor(_enumerator, 0);

        _canvas = _device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)_monitorArea.Width,
            Height = (uint)_monitorArea.Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        });
        _canvasView = _videoDevice.CreateVideoProcessorInputView(_canvas, _enumerator, new VideoProcessorInputViewDescription
        {
            ViewDimension = VideoProcessorInputViewDimension.Texture2D,
        });

        _videoContext.VideoProcessorSetStreamFrameFormat(_processor, 0, VideoFrameFormat.Progressive);
        _videoContext.VideoProcessorSetStreamAutoProcessingMode(_processor, 0, false); // no driver "enhancements"
        _videoContext.VideoProcessorSetStreamSourceRect(_processor, 0, true, new Vortice.RawRect(0, 0, source.Width, source.Height));
        _videoContext.VideoProcessorSetStreamColorSpace1(_processor, 0, ColorSpaceType.RgbFullG22NoneP709);
        _videoContext.VideoProcessorSetOutputColorSpace1(_processor, ColorSpaceType.YcbcrStudioG22LeftP709);
    }

    private void CreateAllocator(int framesPerSecond)
    {
        _allocator = MF.CreateVideoSampleAllocator();
        _allocator.SetDirectXManager(_deviceManager!);

        IMFAttributes attributes = MF.CreateAttributes(1);
        IMFMediaType type = MF.CreateMediaType();
        try
        {
            Guid key = MF.SA_D3D11_BINDFLAGS;
            attributes.SetUINT32(ref key, (int)BindFlags.RenderTarget); // written by the video processor

            Guid value = MF.MediaType_Video;
            key = MF.MT_MAJOR_TYPE;
            type.SetGUID(ref key, ref value);
            value = MF.VideoFormat_NV12;
            key = MF.MT_SUBTYPE;
            type.SetGUID(ref key, ref value);
            key = MF.MT_INTERLACE_MODE;
            type.SetUINT32(ref key, MF.VideoInterlace_Progressive);
            key = MF.MT_FRAME_SIZE;
            type.SetUINT64(ref key, MF.Pack(_videoSize.Width, _videoSize.Height));
            key = MF.MT_FRAME_RATE;
            type.SetUINT64(ref key, MF.Pack(framesPerSecond, 1));

            _allocator.InitializeSampleAllocatorEx(InitialSamples, MaxSamples, attributes, type);
        }
        finally
        {
            MF.Release(type);
            MF.Release(attributes);
        }
    }

    private void StartCapture(IntPtr monitor, bool captureCursor, int framesPerSecond)
    {
        using (var dxgiDevice = _device.QueryInterface<IDXGIDevice>())
        {
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice.NativePointer, out IntPtr inspectable));
            _winrtDevice = MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
            Marshal.Release(inspectable);
        }

        var interop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
        Guid iid = new("79c3f95b-31f7-4ec2-a464-632ef5d30760"); // IGraphicsCaptureItem
        IntPtr item = interop.CreateForMonitor(monitor, ref iid);
        _item = GraphicsCaptureItem.FromAbi(item);
        Marshal.Release(item);
        _item.Closed += (_, _) => _monitorLost = true;

        _poolSize = _item.Size;
        _framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(_winrtDevice,
            DirectXPixelFormat.B8G8R8A8UIntNormalized, FramePoolBuffers, _poolSize);
        _session = _framePool.CreateCaptureSession(_item);
        _session.IsCursorCaptureEnabled = captureCursor;

        // Windows 11: no yellow border around the monitor.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348))
        {
            try
            {
                // The MSIX version needs the user's consent for this (asked once by Windows).
                GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless).AsTask().Wait(ConsentTimeout);
                _session.IsBorderRequired = false;
            }
            catch (Exception ex) { Debug.WriteLine($"Capture border stays: {ex.Message}"); }
        }
        // Windows 11 24H2: at least two updates per video frame, so its 60 Hz default does not limit the rate.
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 26100))
        {
            try { _session.MinUpdateInterval = TimeSpan.FromSeconds(0.5 / framesPerSecond); }
            catch (Exception ex) { Debug.WriteLine($"Capture interval stays: {ex.Message}"); }
        }
        _session.StartCapture();

        // The first frame always arrives, even when nothing on the screen changes.
        var wait = Stopwatch.StartNew();
        while (!UpdateCanvas())
        {
            if (wait.Elapsed > FirstFrameTimeout)
                throw new TimeoutException("Windows.Graphics.Capture did not deliver a frame.");
            Thread.Sleep(5);
        }
    }

    // ------------------------------------------------------------------
    //  Frames
    // ------------------------------------------------------------------

    public IMFSample? CaptureFrame(long time, long duration)
    {
        if (_monitorLost)
            throw new InvalidOperationException("The recorded monitor was disconnected.");
        UpdateCanvas();

        int hr = _allocator!.AllocateSample(out IMFSample? sample);
        if (hr == MF.E_SAMPLEALLOCATOR_EMPTY) return null;
        Marshal.ThrowExceptionForHR(hr);

        IMFMediaBuffer? buffer = null;
        try
        {
            sample!.GetBufferByIndex(0, out buffer);
            var dxgiBuffer = (IMFDXGIBuffer)buffer;
            Guid iid = typeof(ID3D11Texture2D).GUID;
            dxgiBuffer.GetResource(ref iid, out IntPtr resource);
            dxgiBuffer.GetSubresourceIndex(out int slice);
            using (var texture = new ID3D11Texture2D(resource))
                Convert(texture, slice);

            buffer.SetCurrentLength(_videoSize.Width * _videoSize.Height * 3 / 2);
            sample.SetSampleTime(time);
            sample.SetSampleDuration(duration);
            return sample;
        }
        catch
        {
            MF.Release(sample);
            throw;
        }
        finally
        {
            MF.Release(buffer);
        }
    }

    /// <summary>Copies the area from the newest captured frame, if there is a new one.</summary>
    private bool UpdateCanvas()
    {
        Direct3D11CaptureFrame? frame = null;
        while (_framePool!.TryGetNextFrame() is { } next)
        {
            frame?.Dispose();
            frame = next;
        }
        if (frame == null) return false;

        using (frame)
        {
            Windows.Graphics.SizeInt32 size = frame.ContentSize;
            using (IDirect3DSurface surface = frame.Surface)
            {
                Guid iid = typeof(ID3D11Texture2D).GUID;
                using var texture = new ID3D11Texture2D(surface.As<IDirect3DDxgiInterfaceAccess>().GetInterface(ref iid));

                // Stay inside the texture: the resolution can change while recording.
                int right = Math.Min(_monitorArea.Right, Math.Min(size.Width, _poolSize.Width));
                int bottom = Math.Min(_monitorArea.Bottom, Math.Min(size.Height, _poolSize.Height));
                if (right > _monitorArea.Left && bottom > _monitorArea.Top)
                {
                    _context.CopySubresourceRegion(_canvas!, 0, 0, 0, 0, texture, 0,
                        new Vortice.Mathematics.Box(_monitorArea.Left, _monitorArea.Top, 0, right, bottom, 1));
                }
            }

            if (size.Width != _poolSize.Width || size.Height != _poolSize.Height)
            {
                _poolSize = size;
                _framePool.Recreate(_winrtDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, FramePoolBuffers, size);
            }
        }
        _canvasUpdated = true;
        return true;
    }

    /// <summary>
    /// Compares the canvas with the one of the previous call. New frames alone don't tell: they also
    /// arrive for changes outside the area. The copy made in one call is read in the next, when the
    /// GPU has long finished it, so nothing waits.
    /// </summary>
    public bool HasChanged()
    {
        bool changed = _comparePending && !SnapshotsEqual();
        _comparePending = false;

        if (_canvasUpdated)
        {
            _canvasUpdated = false;
            _comparePending = _snapshots[_latestSnapshot] != null;
            _latestSnapshot ^= 1;
            ID3D11Texture2D snapshot = _snapshots[_latestSnapshot] ??= _device.CreateTexture2D(new Texture2DDescription
            {
                Width = (uint)_monitorArea.Width,
                Height = (uint)_monitorArea.Height,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Staging,
                CPUAccessFlags = CpuAccessFlags.Read,
            });
            _context.CopyResource(snapshot, _canvas!);
        }
        return changed;
    }

    private unsafe bool SnapshotsEqual()
    {
        MappedSubresource a = _context.Map(_snapshots[0]!, 0, MapMode.Read);
        try
        {
            MappedSubresource b = _context.Map(_snapshots[1]!, 0, MapMode.Read);
            try
            {
                int rowBytes = _monitorArea.Width * 4;
                for (int y = 0; y < _monitorArea.Height; y++)
                {
                    var rowA = new ReadOnlySpan<byte>((byte*)a.DataPointer + (long)y * a.RowPitch, rowBytes);
                    var rowB = new ReadOnlySpan<byte>((byte*)b.DataPointer + (long)y * b.RowPitch, rowBytes);
                    if (!rowA.SequenceEqual(rowB)) return false;
                }
                return true;
            }
            finally
            {
                _context.Unmap(_snapshots[1]!, 0);
            }
        }
        finally
        {
            _context.Unmap(_snapshots[0]!, 0);
        }
    }

    /// <summary>Scales the canvas to the video size and converts it to NV12.</summary>
    private void Convert(ID3D11Texture2D target, int slice)
    {
        bool isArray = target.Description.ArraySize > 1;
        var description = new VideoProcessorOutputViewDescription
        {
            ViewDimension = isArray ? VideoProcessorOutputViewDimension.Texture2DArray : VideoProcessorOutputViewDimension.Texture2D,
        };
        if (isArray)
        {
            description.Texture2DArray.FirstArraySlice = (uint)slice;
            description.Texture2DArray.ArraySize = 1;
        }
        using ID3D11VideoProcessorOutputView view = _videoDevice!.CreateVideoProcessorOutputView(target, _enumerator!, description);
        var stream = new VideoProcessorStream { Enable = true, InputSurface = _canvasView };
        _videoContext!.VideoProcessorBlt(_processor!, view, 0, 1, [stream]).CheckError();
    }

    // ------------------------------------------------------------------
    //  Cleanup
    // ------------------------------------------------------------------

    public void EndCapture()
    {
        _session?.Dispose();
        _session = null;
        _framePool?.Dispose();
        _framePool = null;
        _item = null;
    }

    public void Dispose()
    {
        MF.Release(_allocator);
        _allocator = null;
        MF.Release(_deviceManager);
        _deviceManager = null;
        _canvasView?.Dispose();
        _canvas?.Dispose();
        foreach (ID3D11Texture2D? snapshot in _snapshots) snapshot?.Dispose();
        _processor?.Dispose();
        _enumerator?.Dispose();
        _videoContext?.Dispose();
        _videoDevice?.Dispose();
        _winrtDevice?.Dispose();
        _context.Dispose();
        _device.Dispose();
    }

    // ------------------------------------------------------------------
    //  Interop
    // ------------------------------------------------------------------

    private static Rectangle GetMonitorBounds(IntPtr monitor)
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        return GetMonitorInfo(monitor, ref info)
            ? Rectangle.FromLTRB(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom)
            : Rectangle.Empty;
    }

    [ComImport, Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(IntPtr window, [In] ref Guid iid);
        IntPtr CreateForMonitor(IntPtr monitor, [In] ref Guid iid);
    }

    [ComImport, Guid("a9b3d012-3df2-4ee3-b8d1-8695f457d3c1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDirect3DDxgiInterfaceAccess
    {
        IntPtr GetInterface([In] ref Guid iid);
    }

    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref RECT rect, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);
}
