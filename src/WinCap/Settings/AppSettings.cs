using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinCap.Settings;

/// <summary>Area to capture.</summary>
public enum CaptureMode
{
    Region,
    Window,
    Fullscreen,
    /// <summary>The monitors in <see cref="AppSettings.SelectedMonitors"/>.</summary>
    Monitor,
}

/// <summary>What "Copy ... to clipboard" puts on the clipboard after a capture.</summary>
public enum ClipboardContent
{
    Image,
    FilePath,
}

/// <summary>Video compression of recordings. The newer ones need less space but are not playable everywhere.</summary>
public enum VideoCodec
{
    H264,
    Hevc,
    Av1,
}

/// <summary>Bitrate of recordings.</summary>
public enum VideoQuality
{
    High,
    Standard,
    Small,
}

/// <summary>Colour theme of WinCap's windows.</summary>
public enum ThemeMode
{
    /// <summary>Follow DeskInfo's "다크 테마" setting (dark until DeskInfo has answered once).</summary>
    Default,
    Light,
    Dark,
}

/// <summary>Screen rectangle (virtual-screen pixel coordinates) of the last capture.</summary>
public sealed record CaptureRect(int X, int Y, int Width, int Height)
{
    /// <summary>Parts that are blacked out: monitors inside the rectangle that were not chosen.</summary>
    public List<CaptureRect>? Hidden { get; init; }

    public Rectangle ToRectangle() => new(X, Y, Width, Height);

    public static CaptureRect From(Rectangle r) => new(r.X, r.Y, r.Width, r.Height);
}

/// <summary>User settings, persisted as JSON in %APPDATA%\WinCap\settings.json.</summary>
public sealed class AppSettings
{
    public const string DefaultEditor = "mspaint.exe";
    public const int MinDelay = 1;
    public const int MaxDelay = 60;
    public const int MinAutoStop = 1;
    public const int MaxAutoStop = 600;
    public const int MinMaxRecording = 1;
    public const int MaxMaxRecording = 1440;
    public const int MinBorder = 1;
    public const int MaxBorder = 50;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string SettingsDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinCap");

    public static string SettingsFile => Path.Combine(SettingsDirectory, "settings.json");

    public static string DefaultSaveFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "WinCap");

    // ---- File / Settings dialog ----
    public string SaveFolder { get; set; } = DefaultSaveFolder;
    public string ImageFormat { get; set; } = "PNG";
    /// <summary>Save files at 100 % scale: divide the pixel size by the monitor's DPI scale (e.g. 175 % -> x 1/1.75).</summary>
    public bool ScaleToDpi { get; set; } = true;
    public string EditorPath { get; set; } = DefaultEditor;
    /// <summary>End a recording after <see cref="MaxRecordingMinutes"/>.</summary>
    public bool MaxRecordingEnabled { get; set; } = true;
    public int MaxRecordingMinutes { get; set; } = 10;

    // ---- Capture options (main window) ----
    public CaptureMode Mode { get; set; } = CaptureMode.Region;
    /// <summary>Monitor mode: device names (\\.\DISPLAY1, ...) of the monitors to capture.</summary>
    public List<string> SelectedMonitors { get; set; } = [];
    /// <summary>Window mode: cut off the transparent (shadow) margin of layered windows.</summary>
    public bool TrimWindowMargins { get; set; } = true;
    public bool BorderEnabled { get; set; } = true;
    public string BorderColor { get; set; } = "#404040";
    public int BorderThickness { get; set; } = 2;
    public bool PreviewInEditor { get; set; } = true;
    public bool CopyToClipboard { get; set; } = true;
    public ClipboardContent ClipboardContent { get; set; } = ClipboardContent.Image;
    public bool CaptureCursor { get; set; }
    public bool TimeDelayEnabled { get; set; }
    public int DelaySeconds { get; set; } = 3;

    // ---- Video (main window, Video tab) ----
    /// <summary>The Video tab is selected: Capture records a video.</summary>
    public bool VideoMode { get; set; }
    public bool VideoCaptureCursor { get; set; } = true;
    public bool RecordMicrophone { get; set; }
    public bool RecordSystemAudio { get; set; } = true;
    /// <summary>30 or 60. GDI recording (no GPU capture) is limited to 30.</summary>
    public int VideoFramesPerSecond { get; set; } = 60;
    public VideoQuality VideoQuality { get; set; } = VideoQuality.Standard;
    /// <summary>H.264 is used instead when the PC has no encoder for the chosen codec.</summary>
    public VideoCodec VideoCodec { get; set; } = VideoCodec.H264;
    /// <summary>End a recording when its area has not changed for <see cref="AutoStopSeconds"/>.</summary>
    public bool AutoStopEnabled { get; set; } = true;
    public int AutoStopSeconds { get; set; } = 1;

    // ---- Hotkey (RegisterHotKey MOD_* flags + virtual key) ----
    public uint HotkeyModifiers { get; set; }
    public Keys HotkeyKey { get; set; } = Keys.None;

    // ---- Misc ----
    public bool AlwaysOnTop { get; set; }
    public CaptureRect? LastCapture { get; set; }
    public ThemeMode ThemeMode { get; set; } = ThemeMode.Default;
    /// <summary>The theme DeskInfo last reported, so <see cref="ThemeMode.Default"/> starts with it.</summary>
    public bool DeskInfoDark { get; set; } = true;

    /// <summary>Whether WinCap's windows are dark with the current settings.</summary>
    [JsonIgnore]
    public bool UseDarkTheme => ThemeMode switch
    {
        ThemeMode.Light => false,
        ThemeMode.Dark => true,
        _ => DeskInfoDark,
    };

    [JsonIgnore]
    public Color BorderColorValue
    {
        get
        {
            try { return ColorTranslator.FromHtml(BorderColor); }
            catch { return Color.FromArgb(64, 64, 64); }
        }
        set => BorderColor = $"#{value.R:X2}{value.G:X2}{value.B:X2}";
    }

    /// <summary>Restores the capture options shown on the main window to their defaults.</summary>
    public void ResetCaptureOptions()
    {
        var d = new AppSettings();
        Mode = d.Mode;
        SelectedMonitors = d.SelectedMonitors;
        TrimWindowMargins = d.TrimWindowMargins;
        BorderEnabled = d.BorderEnabled;
        BorderColor = d.BorderColor;
        BorderThickness = d.BorderThickness;
        PreviewInEditor = d.PreviewInEditor;
        CopyToClipboard = d.CopyToClipboard;
        ClipboardContent = d.ClipboardContent;
        CaptureCursor = d.CaptureCursor;
        TimeDelayEnabled = d.TimeDelayEnabled;
        DelaySeconds = d.DelaySeconds;
        VideoCaptureCursor = d.VideoCaptureCursor;
        RecordMicrophone = d.RecordMicrophone;
        RecordSystemAudio = d.RecordSystemAudio;
        VideoFramesPerSecond = d.VideoFramesPerSecond;
        VideoQuality = d.VideoQuality;
        VideoCodec = d.VideoCodec;
        AutoStopEnabled = d.AutoStopEnabled;
        AutoStopSeconds = d.AutoStopSeconds;
    }

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile), JsonOptions);
                if (settings != null)
                {
                    settings.Normalize();
                    return settings;
                }
            }
        }
        catch
        {
            // Corrupted settings file: fall back to defaults.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Settings are not critical; ignore write failures.
        }
    }

    private void Normalize()
    {
        if (string.IsNullOrWhiteSpace(SaveFolder)) SaveFolder = DefaultSaveFolder;
        if (string.IsNullOrWhiteSpace(EditorPath)) EditorPath = DefaultEditor;
        if (string.IsNullOrWhiteSpace(ImageFormat)) ImageFormat = "PNG";
        SelectedMonitors ??= [];
        if (!Enum.IsDefined(Mode)) Mode = CaptureMode.Region;
        if (!Enum.IsDefined(ClipboardContent)) ClipboardContent = ClipboardContent.Image;
        if (!Enum.IsDefined(VideoQuality)) VideoQuality = VideoQuality.Standard;
        if (!Enum.IsDefined(VideoCodec)) VideoCodec = VideoCodec.H264;
        if (!Enum.IsDefined(ThemeMode)) ThemeMode = ThemeMode.Default;
        if (VideoFramesPerSecond is not (30 or 60)) VideoFramesPerSecond = 60;
        DelaySeconds = Math.Clamp(DelaySeconds, MinDelay, MaxDelay);
        MaxRecordingMinutes = Math.Clamp(MaxRecordingMinutes, MinMaxRecording, MaxMaxRecording);
        AutoStopSeconds = Math.Clamp(AutoStopSeconds, MinAutoStop, MaxAutoStop);
        BorderThickness = Math.Clamp(BorderThickness, MinBorder, MaxBorder);
    }
}
