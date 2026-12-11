using System.Runtime.InteropServices;

namespace WinCap.Recording;

// Minimal Media Foundation interop for the Sink Writer (MP4: H.264 video + AAC audio) and for
// handing it Direct3D 11 textures.
// IMFAttributes methods that are not used are declared without parameters: they only keep
// the vtable slots in order and are never called.

[ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFAttributes
{
    void GetItem(); // not used: keeps the vtable layout
    void GetItemType(); // not used: keeps the vtable layout
    void CompareItem(); // not used: keeps the vtable layout
    void Compare(); // not used: keeps the vtable layout
    void GetUINT32(); // not used: keeps the vtable layout
    void GetUINT64(); // not used: keeps the vtable layout
    void GetDouble(); // not used: keeps the vtable layout
    void GetGUID(); // not used: keeps the vtable layout
    void GetStringLength(); // not used: keeps the vtable layout
    void GetString(); // not used: keeps the vtable layout
    void GetAllocatedString(); // not used: keeps the vtable layout
    void GetBlobSize(); // not used: keeps the vtable layout
    void GetBlob(); // not used: keeps the vtable layout
    void GetAllocatedBlob(); // not used: keeps the vtable layout
    void GetUnknown(); // not used: keeps the vtable layout
    void SetItem(); // not used: keeps the vtable layout
    void DeleteItem(); // not used: keeps the vtable layout
    void DeleteAllItems(); // not used: keeps the vtable layout
    void SetUINT32([In] ref Guid key, int value);
    void SetUINT64([In] ref Guid key, long value);
    void SetDouble(); // not used: keeps the vtable layout
    void SetGUID([In] ref Guid key, [In] ref Guid value);
    void SetString(); // not used: keeps the vtable layout
    void SetBlob(); // not used: keeps the vtable layout
    void SetUnknown([In] ref Guid key, IntPtr value);
    void LockStore(); // not used: keeps the vtable layout
    void UnlockStore(); // not used: keeps the vtable layout
    void GetCount(); // not used: keeps the vtable layout
    void GetItemByIndex(); // not used: keeps the vtable layout
    void CopyAllItems(); // not used: keeps the vtable layout
}

[ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFMediaType
{
    void GetItem(); // not used: keeps the vtable layout
    void GetItemType(); // not used: keeps the vtable layout
    void CompareItem(); // not used: keeps the vtable layout
    void Compare(); // not used: keeps the vtable layout
    void GetUINT32(); // not used: keeps the vtable layout
    void GetUINT64(); // not used: keeps the vtable layout
    void GetDouble(); // not used: keeps the vtable layout
    void GetGUID(); // not used: keeps the vtable layout
    void GetStringLength(); // not used: keeps the vtable layout
    void GetString(); // not used: keeps the vtable layout
    void GetAllocatedString(); // not used: keeps the vtable layout
    void GetBlobSize(); // not used: keeps the vtable layout
    void GetBlob(); // not used: keeps the vtable layout
    void GetAllocatedBlob(); // not used: keeps the vtable layout
    void GetUnknown(); // not used: keeps the vtable layout
    void SetItem(); // not used: keeps the vtable layout
    void DeleteItem(); // not used: keeps the vtable layout
    void DeleteAllItems(); // not used: keeps the vtable layout
    void SetUINT32([In] ref Guid key, int value);
    void SetUINT64([In] ref Guid key, long value);
    void SetDouble(); // not used: keeps the vtable layout
    void SetGUID([In] ref Guid key, [In] ref Guid value);
    void SetString(); // not used: keeps the vtable layout
    void SetBlob(); // not used: keeps the vtable layout
    void SetUnknown([In] ref Guid key, IntPtr value);
    void LockStore(); // not used: keeps the vtable layout
    void UnlockStore(); // not used: keeps the vtable layout
    void GetCount(); // not used: keeps the vtable layout
    void GetItemByIndex(); // not used: keeps the vtable layout
    void CopyAllItems(); // not used: keeps the vtable layout
    // IMFMediaType methods (GetMajorType, ...) are not used.
}

[ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFSample
{
    void GetItem(); // not used: keeps the vtable layout
    void GetItemType(); // not used: keeps the vtable layout
    void CompareItem(); // not used: keeps the vtable layout
    void Compare(); // not used: keeps the vtable layout
    void GetUINT32(); // not used: keeps the vtable layout
    void GetUINT64(); // not used: keeps the vtable layout
    void GetDouble(); // not used: keeps the vtable layout
    void GetGUID(); // not used: keeps the vtable layout
    void GetStringLength(); // not used: keeps the vtable layout
    void GetString(); // not used: keeps the vtable layout
    void GetAllocatedString(); // not used: keeps the vtable layout
    void GetBlobSize(); // not used: keeps the vtable layout
    void GetBlob(); // not used: keeps the vtable layout
    void GetAllocatedBlob(); // not used: keeps the vtable layout
    void GetUnknown(); // not used: keeps the vtable layout
    void SetItem(); // not used: keeps the vtable layout
    void DeleteItem(); // not used: keeps the vtable layout
    void DeleteAllItems(); // not used: keeps the vtable layout
    void SetUINT32([In] ref Guid key, int value);
    void SetUINT64([In] ref Guid key, long value);
    void SetDouble(); // not used: keeps the vtable layout
    void SetGUID([In] ref Guid key, [In] ref Guid value);
    void SetString(); // not used: keeps the vtable layout
    void SetBlob(); // not used: keeps the vtable layout
    void SetUnknown([In] ref Guid key, IntPtr value);
    void LockStore(); // not used: keeps the vtable layout
    void UnlockStore(); // not used: keeps the vtable layout
    void GetCount(); // not used: keeps the vtable layout
    void GetItemByIndex(); // not used: keeps the vtable layout
    void CopyAllItems(); // not used: keeps the vtable layout
    void GetSampleFlags(); // not used
    void SetSampleFlags(); // not used
    void GetSampleTime();  // not used
    void SetSampleTime(long time);
    void GetSampleDuration(); // not used
    void SetSampleDuration(long duration);
    void GetBufferCount(); // not used
    void GetBufferByIndex(int index, out IMFMediaBuffer buffer);
    void ConvertToContiguousBuffer(); // not used
    void AddBuffer(IMFMediaBuffer buffer);
}

[ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFMediaBuffer
{
    void Lock(out IntPtr buffer, out int maxLength, out int currentLength);
    void Unlock();
    void GetCurrentLength(out int length);
    void SetCurrentLength(int length);
    void GetMaxLength(out int length);
}

[ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFSinkWriter
{
    void AddStream(IMFMediaType targetMediaType, out int streamIndex);
    void SetInputMediaType(int streamIndex, IMFMediaType inputMediaType, IMFAttributes? encodingParameters);
    void BeginWriting();
    void WriteSample(int streamIndex, IMFSample sample);
    void SendStreamTick(int streamIndex, long timestamp);
    void PlaceMarker(); // not used
    void NotifyEndOfSegment(); // not used
    void Flush(int streamIndex);
    void DoFinalize(); // IMFSinkWriter::Finalize
}

[ComImport, Guid("e7174cfa-1c9e-48b1-8866-626226bfc258"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFDXGIBuffer
{
    void GetResource([In] ref Guid riid, out IntPtr resource);
    void GetSubresourceIndex(out int index);
}

[ComImport, Guid("eb533d5d-2db6-40f8-97a9-494692014f07"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFDXGIDeviceManager
{
    void CloseDeviceHandle(); // not used
    void GetVideoService(); // not used
    void LockDevice(); // not used
    void OpenDeviceHandle(); // not used
    void ResetDevice(IntPtr device, int resetToken);
}

[ComImport, Guid("545b3a48-3283-4f62-866f-a62d8f598f9f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFVideoSampleAllocatorEx
{
    void SetDirectXManager(IMFDXGIDeviceManager manager);
    void UninitializeSampleAllocator();
    void InitializeSampleAllocator(); // not used
    [PreserveSig] int AllocateSample(out IMFSample? sample);
    void InitializeSampleAllocatorEx(int initialSamples, int maximumSamples, IMFAttributes attributes, IMFMediaType mediaType);
}

internal static class MF
{
    private const int MF_VERSION = 0x00020070;

    // Attribute keys
    public static readonly Guid MT_MAJOR_TYPE = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    public static readonly Guid MT_SUBTYPE = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    public static readonly Guid MT_AVG_BITRATE = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
    public static readonly Guid MT_INTERLACE_MODE = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    public static readonly Guid MT_FRAME_SIZE = new("1652c33d-d6b2-4012-b834-72030849a37d");
    public static readonly Guid MT_FRAME_RATE = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    public static readonly Guid MT_PIXEL_ASPECT_RATIO = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    public static readonly Guid MT_DEFAULT_STRIDE = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    public static readonly Guid MT_ALL_SAMPLES_INDEPENDENT = new("c9173739-5e56-461c-b713-46fb995cb95f");
    public static readonly Guid MT_MPEG2_PROFILE = new("ad76a80b-2d5c-4e0b-b375-64e520137036");
    public static readonly Guid MT_AUDIO_NUM_CHANNELS = new("37e48bf5-645e-4c5b-89de-ada9e29b696a");
    public static readonly Guid MT_AUDIO_SAMPLES_PER_SECOND = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
    public static readonly Guid MT_AUDIO_BITS_PER_SAMPLE = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
    public static readonly Guid MT_AUDIO_AVG_BYTES_PER_SECOND = new("1aab75c8-cfef-451c-ab95-ac034b8e1731");
    public static readonly Guid MT_AUDIO_BLOCK_ALIGNMENT = new("322de230-9eeb-43bd-ab7a-ff412251541d");
    public static readonly Guid READWRITE_ENABLE_HARDWARE_TRANSFORMS = new("a634a91c-822b-41b9-a494-4de4643612b0");
    public static readonly Guid SINK_WRITER_D3D_MANAGER = new("ec822da2-e1e9-4b29-a0d8-563c719f5269");
    public static readonly Guid SINK_WRITER_DISABLE_THROTTLING = new("08b845d8-2b74-4afe-9d53-be16d2d5ae4f");
    public static readonly Guid SA_D3D11_BINDFLAGS = new("eacf97ad-065c-4408-bee3-fdcbfd128be2");
    public static readonly Guid MT_YUV_MATRIX = new("3e23d450-2c75-4d25-a00e-b91670d12327");
    public static readonly Guid MT_VIDEO_PRIMARIES = new("dbfbe4d7-0740-4ee0-8192-850ab0e21935");
    public static readonly Guid MT_TRANSFER_FUNCTION = new("5fb0fce9-be5c-4935-a811-ec838f8eed93");
    public static readonly Guid MT_VIDEO_NOMINAL_RANGE = new("c21b8ee5-b956-4071-8daf-325edf5cab11");
    public static readonly Guid TRANSCODE_CONTAINERTYPE = new("150ff23f-4abc-478b-ac4f-e1916fba1cca");

    // Encoder settings (ICodecAPI)
    public static readonly Guid AVEncCommonRateControlMode = new("1c0608e9-370c-4710-8a58-cb6181c42423");
    public static readonly Guid AVEncCommonMaxBitRate = new("9651eae4-39b9-4ebf-85ef-d7f444ec7465");
    public static readonly Guid AVEncMPVGOPSize = new("95f31b26-95a4-41aa-9303-246a7fc6eef1");

    // Values
    public static readonly Guid MediaType_Video = new("73646976-0000-0010-8000-00aa00389b71");
    public static readonly Guid MediaType_Audio = new("73647561-0000-0010-8000-00aa00389b71");
    public static readonly Guid VideoFormat_RGB32 = new("00000016-0000-0010-8000-00aa00389b71");
    public static readonly Guid VideoFormat_NV12 = new("3231564e-0000-0010-8000-00aa00389b71");
    public static readonly Guid VideoFormat_H264 = new("34363248-0000-0010-8000-00aa00389b71");
    public static readonly Guid VideoFormat_HEVC = new("43564548-0000-0010-8000-00aa00389b71");
    public static readonly Guid VideoFormat_AV1 = new("31305641-0000-0010-8000-00aa00389b71");
    public static readonly Guid AudioFormat_PCM = new("00000001-0000-0010-8000-00aa00389b71");
    public static readonly Guid AudioFormat_AAC = new("00001610-0000-0010-8000-00aa00389b71");
    public static readonly Guid TranscodeContainerType_MPEG4 = new("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a");

    public const int VideoInterlace_Progressive = 2;
    public const int RateControl_PeakConstrainedVBR = 1;
    public const int H264Profile_High = 100;
    public const int H265Profile_Main_420_8 = 1;
    public const int AV1Profile_Main_420_8 = 1;
    public const int VideoTransferMatrix_BT709 = 1;
    public const int VideoPrimaries_BT709 = 2;
    public const int VideoTransFunc_709 = 5;
    public const int NominalRange_16_235 = 2;
    public const int E_SAMPLEALLOCATOR_EMPTY = unchecked((int)0xC00D4A3E);

    public static void Startup() => MFStartup(MF_VERSION, 0);
    public static void Shutdown() => MFShutdown();

    public static IMFMediaType CreateMediaType()
    {
        MFCreateMediaType(out var type);
        return type;
    }

    public static IMFAttributes CreateAttributes(int initialSize)
    {
        MFCreateAttributes(out var attributes, initialSize);
        return attributes;
    }

    public static IMFSinkWriter CreateSinkWriter(string path, IMFAttributes? attributes)
    {
        MFCreateSinkWriterFromURL(path, IntPtr.Zero, attributes, out var writer);
        return writer;
    }

    /// <summary>A device manager that shares <paramref name="device"/> (ID3D11Device) with the encoder.</summary>
    public static IMFDXGIDeviceManager CreateDeviceManager(IntPtr device)
    {
        MFCreateDXGIDeviceManager(out int token, out var manager);
        manager.ResetDevice(device, token);
        return manager;
    }

    /// <summary>A pool of texture-backed samples; a sample returns to the pool when its last reference is released.</summary>
    public static IMFVideoSampleAllocatorEx CreateVideoSampleAllocator()
    {
        Guid iid = typeof(IMFVideoSampleAllocatorEx).GUID;
        MFCreateVideoSampleAllocatorEx(ref iid, out var allocator);
        return allocator;
    }

    /// <summary>Creates a sample holding a copy of <paramref name="length"/> bytes at <paramref name="data"/>.</summary>
    public static unsafe IMFSample CreateSample(void* data, int length, long time, long duration)
    {
        MFCreateMemoryBuffer(length, out var buffer);
        try
        {
            buffer.Lock(out IntPtr dest, out _, out _);
            try
            {
                Buffer.MemoryCopy(data, (void*)dest, length, length);
            }
            finally
            {
                buffer.Unlock();
            }
            buffer.SetCurrentLength(length);

            MFCreateSample(out var sample);
            sample.AddBuffer(buffer);
            sample.SetSampleTime(time);
            sample.SetSampleDuration(duration);
            return sample;
        }
        finally
        {
            Marshal.ReleaseComObject(buffer); // the sample holds its own reference
        }
    }

    public static long Pack(int high, int low) => ((long)high << 32) | (uint)low;

    public static void Release(object? comObject)
    {
        if (comObject != null && Marshal.IsComObject(comObject))
            Marshal.ReleaseComObject(comObject);
    }

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFStartup(int version, int flags);

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFShutdown();

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFCreateAttributes(out IMFAttributes attributes, int initialSize);

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFCreateMediaType(out IMFMediaType mediaType);

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFCreateSample(out IMFSample sample);

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFCreateMemoryBuffer(int maxLength, out IMFMediaBuffer buffer);

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFCreateDXGIDeviceManager(out int resetToken, out IMFDXGIDeviceManager manager);

    [DllImport("mfplat.dll", PreserveSig = false)]
    private static extern void MFCreateVideoSampleAllocatorEx([In] ref Guid riid, out IMFVideoSampleAllocatorEx allocator);

    [DllImport("mfreadwrite.dll", PreserveSig = false)]
    private static extern void MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url,
        IntPtr byteStream, IMFAttributes? attributes, out IMFSinkWriter sinkWriter);
}
