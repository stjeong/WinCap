using System.Diagnostics;
using System.Drawing.Imaging;
using WinCap.Capture;
using WinCap.Controls;
using WinCap.Dialogs;
using WinCap.Hotkeys;
using WinCap.Native;
using WinCap.Recording;
using WinCap.Settings;
using WinCap.Updates;

namespace WinCap;

public partial class MainForm : Form
{
    private const int HotkeyId = 0x0001;

    private readonly AppSettings _settings;
    private bool _busy;
    /// <summary>Set while a video is being recorded: completing it stops the recording.</summary>
    private TaskCompletionSource? _stopRecording;
    private bool _loadingUi;
    private bool _hotkeyRegistered;
    private string? _lastFilePath;
    private readonly MonitorLabels _monitorLabels = new();
    private IReadOnlyList<MonitorInfo> _monitors = [];

    public MainForm(bool afterUpdate = false)
    {
        // The theme first: InitializeComponent copies its colours into the controls.
        _settings = AppSettings.Load();
        Theme.SetDark(_settings.UseDarkTheme);
        InitializeComponent();

        mnuMain.Renderer = new DarkMenuRenderer();
        AddViewMenu();
        Icon = AppIcon.Create();
        UpdateLogoImage();
        lblLogo.SizeChanged += (_, _) => UpdateLogoImage(); // re-render after DPI scaling

        toolTip.SetToolTip(btnSettings, "Settings (save folder, image format, editor)");
        toolTip.SetToolTip(btnMore, "Menu");
        toolTip.SetToolTip(btnEffectsSettings, "Border color and thickness");
        toolTip.SetToolTip(btnDelayOptions, "Set delay time");
        toolTip.SetToolTip(chkTrimMargins,
            "Window mode: exclude the invisible shadow margin that some windows\n" +
            "(e.g. WPF/Electron apps with custom title bars) have around their content.");
        toolTip.SetToolTip(chkMonitors, "Monitors to capture. Their numbers are shown on the screens for a few seconds.");
        toolTip.SetToolTip(cmbClipboard, "After a capture, copy the image itself or the path of the saved file");
        toolTip.SetToolTip(tglVideoCursor, "Show the mouse pointer in the video");
        toolTip.SetToolTip(tglMicrophone, "Record the default microphone");
        toolTip.SetToolTip(tglSystemAudio, "Record what the computer plays (default output device)");
        toolTip.SetToolTip(cmbFrameRate, "Video frames per second (60 needs GPU recording, otherwise 30 is used)");
        toolTip.SetToolTip(cmbQuality, "Video quality and file size\nStandard: about 40 % of the High quality size, Small file: about 25 %");
        toolTip.SetToolTip(cmbCodec, "Video codec\nH.264 plays everywhere. HEVC and AV1 files are about 25-35 % smaller,\nbut need a newer PC or player. H.264 is used when this PC can't encode the chosen one.");
        toolTip.SetToolTip(tglAutoStop, "End the recording when nothing in the area changes for this time.\nCounting starts with the first change.");
        toolTip.SetToolTip(btnAutoStopOptions, "Set auto stop time");
        toolTip.SetToolTip(btnReset, "Reset capture options to defaults");
        toolTip.SetToolTip(btnMinimize, "Minimize");
        toolTip.SetToolTip(btnClose, "Close");
        UpdateStatusTooltip();

        ApplySettingsToUi();
        if (afterUpdate) SetStatus($"Updated to WinCap {AppVersion.Current}.");
    }

    // ------------------------------------------------------------------
    //  Window chrome (borderless form with custom title bar)
    // ------------------------------------------------------------------

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= NativeMethods.WS_MINIMIZEBOX | NativeMethods.WS_SYSMENU; // taskbar minimize/restore
            cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.TrySetRoundedCorners(Handle);
        RegisterHotkey(showError: false);
        // Ask DeskInfo for its theme; it answers with WM_USER_SET_CURRENT_THEME (see WndProc).
        if (NativeMethods.WM_USER_GET_CURRENT_THEME != 0)
            NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, NativeMethods.WM_USER_GET_CURRENT_THEME, Handle, IntPtr.Zero);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterHotkey();
        base.OnHandleDestroyed(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _settings.Save();
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
        {
            if (_stopRecording != null)
                _stopRecording.TrySetResult(); // the hotkey also stops a recording
            else
                _ = RunCaptureAsync(repeatLast: true);
            return;
        }
        if (m.Msg == NativeMethods.WM_DISPLAYCHANGE && IsHandleCreated)
        {
            // After Screen.AllScreens has noticed the change.
            BeginInvoke(() =>
            {
                _monitorLabels.Hide();
                RefreshMonitors();
            });
        }
        if (m.Msg == NativeMethods.WM_WINCAP_SHOW && NativeMethods.WM_WINCAP_SHOW != 0)
        {
            BringToForeground();
            return;
        }
        if (m.Msg == NativeMethods.WM_USER_SET_CURRENT_THEME && NativeMethods.WM_USER_SET_CURRENT_THEME != 0)
        {
            // DeskInfo's answer, or its broadcast after the setting changed. Used by the "기본" theme.
            _settings.DeskInfoDark = m.WParam != IntPtr.Zero;
            ApplyTheme();
            // lParam is the DeskInfo window: list WinCap in its "Programs" (WM_COPYDATA).
            if (m.LParam != IntPtr.Zero)
            {
                _deskInfoWindow = m.LParam;
                DeskInfoRegistration.Add(_deskInfoWindow, Handle);
            }
            return;
        }
        base.WndProc(ref m);
    }

    // ------------------------------------------------------------------
    //  Theme: 보기 > 테마 > Light / Dark / 기본 (follows DeskInfo)
    // ------------------------------------------------------------------

    private readonly Dictionary<ThemeMode, ToolStripMenuItem> _themeItems = [];

    /// <summary>DeskInfo's window, from the lParam of its last WM_USER_SET_CURRENT_THEME; zero until then.</summary>
    private IntPtr _deskInfoWindow;

    private void AddViewMenu()
    {
        var theme = new ToolStripMenuItem("테마");
        foreach (var (mode, text) in new[] { (ThemeMode.Light, "Light"), (ThemeMode.Dark, "Dark"), (ThemeMode.Default, "기본") })
        {
            var item = new ToolStripMenuItem(text) { Checked = _settings.ThemeMode == mode };
            item.Click += (_, _) => SetThemeMode(mode);
            _themeItems[mode] = item;
            theme.DropDownItems.Add(item);
        }
        var view = new ToolStripMenuItem("보기");
        view.DropDownItems.Add(theme);
        // Sub menus get the same renderer as the main menu.
        view.DropDown.Renderer = theme.DropDown.Renderer = mnuMain.Renderer;
        mnuMain.Items.Insert(mnuMain.Items.IndexOf(mnuViewAlwaysOnTop), view);
    }

    private void SetThemeMode(ThemeMode mode)
    {
        _settings.ThemeMode = mode;
        foreach (var (m, item) in _themeItems) item.Checked = m == mode;
        _settings.Save();
        ApplyTheme();
    }

    /// <summary>Switches the palette if the settings ask for the other one, and recolours the open windows.</summary>
    private void ApplyTheme()
    {
        bool wasDark = Theme.IsDark;
        if (!Theme.SetDark(_settings.UseDarkTheme)) return;
        foreach (Form form in Application.OpenForms.Cast<Form>().ToList())
        {
            // Overlays drawn over the screen keep their dark colours.
            if (form is MainForm or DialogBase or RecordingToolbar) Theme.Recolor(form, wasDark);
        }
    }

    /// <summary>WinCap was started again: show this instance instead.</summary>
    private void BringToForeground()
    {
        if (_busy) return; // hidden on purpose while capturing
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;

        // With a modal dialog open (Settings, Hotkey, ...), activate the dialog rather than the form.
        IntPtr target = NativeMethods.GetLastActivePopup(Handle);
        NativeMethods.SetForegroundWindow(target != IntPtr.Zero ? target : Handle);
    }

    private void TitleBar_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        NativeMethods.ReleaseCapture();
        NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, IntPtr.Zero);
    }

    private void btnMore_Click(object? sender, EventArgs e) =>
        mnuMain.Show(btnMore, new Point(btnMore.Width, btnMore.Height), ToolStripDropDownDirection.BelowLeft);

    private void btnMinimize_Click(object? sender, EventArgs e) => WindowState = FormWindowState.Minimized;

    private void btnClose_Click(object? sender, EventArgs e) => Close();

    // ------------------------------------------------------------------
    //  Settings <-> UI
    // ------------------------------------------------------------------

    private void ApplySettingsToUi()
    {
        _loadingUi = true;
        try
        {
            segMode.SelectedIndex = _settings.VideoMode ? 1 : 0;
            segSelection.SelectedIndex = (int)_settings.Mode;
            chkTrimMargins.Checked = _settings.TrimWindowMargins;
            RefreshMonitors();
            ApplySelectionUi();
            segEffects.SelectedIndex = _settings.BorderEnabled ? 1 : 0;
            tglPreview.Checked = _settings.PreviewInEditor;
            tglClipboard.Checked = _settings.CopyToClipboard;
            cmbClipboard.SelectedIndex = (int)_settings.ClipboardContent;
            tglCursor.Checked = _settings.CaptureCursor;
            tglDelay.Checked = _settings.TimeDelayEnabled;
            tglVideoCursor.Checked = _settings.VideoCaptureCursor;
            tglMicrophone.Checked = _settings.RecordMicrophone;
            tglSystemAudio.Checked = _settings.RecordSystemAudio;
            cmbFrameRate.SelectedIndex = _settings.VideoFramesPerSecond == 30 ? 0 : 1;
            cmbQuality.SelectedIndex = (int)_settings.VideoQuality;
            cmbCodec.SelectedIndex = (int)_settings.VideoCodec;
            tglAutoStop.Checked = _settings.AutoStopEnabled;
            lblAutoStop.Text = $"Auto stop · {_settings.AutoStopSeconds}s";
            ApplyModeUi();
            mnuViewAlwaysOnTop.Checked = _settings.AlwaysOnTop;
            TopMost = _settings.AlwaysOnTop;
            UpdateDelayLabel();
            UpdateHotkeyLabel();
            UpdateOpenFolderTooltip();
        }
        finally
        {
            _loadingUi = false;
        }
    }

    private void UpdateLogoImage()
    {
        int size = Math.Min(lblLogo.Width, lblLogo.Height);
        if (size <= 0 || Icon == null) return;
        var old = lblLogo.Image;
        lblLogo.Image = AppIcon.CreateBitmap(Icon, size);
        old?.Dispose();
    }

    private void UpdateOpenFolderTooltip() =>
        toolTip.SetToolTip(btnOpenFolder, $"Open capture folder in Explorer\n{_settings.SaveFolder}");

    private void UpdateDelayLabel() => lblDelay.Text = $"Time delay · {_settings.DelaySeconds}s";

    private void UpdateHotkeyLabel()
    {
        bool has = _settings.HotkeyKey != Keys.None;
        string text = has ? HotkeyHelper.Format(_settings.HotkeyModifiers, _settings.HotkeyKey) : string.Empty;
        // Registration happens once the window handle exists; before that the state is unknown.
        bool inUse = has && IsHandleCreated && !_hotkeyRegistered;

        lnkHotkey.Text = !has ? "Add Hotkey" : inUse ? $"{text} (in use)" : text;
        lnkHotkey.LinkColor = inUse ? Theme.Warning : Theme.TextMuted;
        toolTip.SetToolTip(lnkHotkey,
            !has ? "Assign a global hotkey that re-captures the last captured area."
            : inUse ? $"{text} is used by another program, so WinCap cannot receive it. Click to choose another combination."
            : $"Global hotkey {text}: re-captures the last captured area. Click to change.");
    }

    private void SetStatus(string text) => lblStatus.Text = text;

    private void segSelection_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingUi || segSelection.SelectedIndex < 0) return;
        _settings.Mode = (CaptureMode)segSelection.SelectedIndex;
        ApplySelectionUi();
        if (_settings.Mode == CaptureMode.Monitor)
        {
            RefreshMonitors();
            ShowMonitorNumbers();
        }
        else
        {
            _monitorLabels.Hide();
        }
        _settings.Save();
    }

    /// <summary>Second row of the capture area: the monitors in Monitor mode, otherwise the Window option.</summary>
    private void ApplySelectionUi()
    {
        bool monitor = _settings.Mode == CaptureMode.Monitor;
        chkMonitors.Visible = monitor;
        chkTrimMargins.Visible = !monitor;
        chkTrimMargins.Enabled = _settings.Mode == CaptureMode.Window;
    }

    // ------------------------------------------------------------------
    //  Monitors
    // ------------------------------------------------------------------

    /// <summary>Clicking "Monitor" again shows the numbers again.</summary>
    private void segSelection_MouseUp(object? sender, MouseEventArgs e)
    {
        if (_settings.Mode == CaptureMode.Monitor) ShowMonitorNumbers();
    }

    private void chkMonitors_MouseEnter(object? sender, EventArgs e) => ShowMonitorNumbers();

    private void chkMonitors_CheckedChanged(object? sender, EventArgs e)
    {
        _settings.SelectedMonitors = _monitors.Where((_, i) => chkMonitors.IsChecked(i)).Select(m => m.DeviceName).ToList();
        _settings.Save();
        ShowMonitorNumbers();
    }

    /// <summary>Reads the connected monitors again. When none of the chosen ones is connected, the primary is chosen.</summary>
    private void RefreshMonitors()
    {
        _monitors = MonitorInfo.GetAll();
        if (!_monitors.Any(IsMonitorChosen) && Screen.PrimaryScreen is { } primary)
            _settings.SelectedMonitors = [primary.DeviceName];
        chkMonitors.SetItems(_monitors.Select(m => m.Number.ToString()).ToArray(), _monitors.Select(IsMonitorChosen).ToArray());
    }

    private bool IsMonitorChosen(MonitorInfo monitor) =>
        _settings.SelectedMonitors.Contains(monitor.DeviceName, StringComparer.OrdinalIgnoreCase);

    private void ShowMonitorNumbers()
    {
        if (!_busy && Visible) _monitorLabels.Show(_monitors, IsMonitorChosen);
    }

    /// <summary>The checked monitors; tells the user when there is none.</summary>
    private CaptureArea GetMonitorArea() =>
        MonitorInfo.GetArea(_monitors, IsMonitorChosen)
        ?? throw new InvalidOperationException("No monitor is selected. Check at least one monitor number below \"Monitor\".");

    /// <summary>The area of the last capture, as far as it is still on the screen.</summary>
    private CaptureArea? GetLastArea()
    {
        if (_settings.LastCapture is not { } last) return null;
        Rectangle r = Rectangle.Intersect(last.ToRectangle(), ScreenCapture.VirtualScreen);
        if (r.Width <= 0 || r.Height <= 0) return null;
        var hidden = (last.Hidden ?? []).Select(h => Rectangle.Intersect(h.ToRectangle(), r))
            .Where(h => h.Width > 0 && h.Height > 0).ToList();
        return new CaptureArea(r, hidden);
    }

    private void SetLastArea(CaptureArea area) =>
        _settings.LastCapture = CaptureRect.From(area.Bounds) with
        {
            Hidden = area.Hidden.Count > 0 ? area.Hidden.Select(CaptureRect.From).ToList() : null,
        };

    private void chkTrimMargins_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.TrimWindowMargins = chkTrimMargins.Checked;
        _settings.Save();
    }

    private void segEffects_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.BorderEnabled = segEffects.SelectedIndex == 1;
        _settings.Save();
    }

    private void tglPreview_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.PreviewInEditor = tglPreview.Checked;
        _settings.Save();
    }

    private void tglClipboard_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.CopyToClipboard = tglClipboard.Checked;
        _settings.Save();
    }

    private void cmbClipboard_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingUi || cmbClipboard.SelectedIndex < 0) return;
        _settings.ClipboardContent = (ClipboardContent)cmbClipboard.SelectedIndex;
        UpdateStatusTooltip();
        _settings.Save();
    }

    private void combo_DrawItem(object? sender, DrawItemEventArgs e)
    {
        var combo = (ComboBox)sender!;
        bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var back = new SolidBrush(selected ? Theme.RaisedSelected : Theme.Raised))
            e.Graphics.FillRectangle(back, e.Bounds);
        if (e.Index >= 0)
        {
            TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), combo.Font,
                e.Bounds, combo.Enabled ? Theme.Text : Theme.TextDim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
        e.DrawFocusRectangle();
    }

    /// <summary>Makes a combo as wide as its longest item, at the current DPI.</summary>
    private void FitCombo(ComboBox combo)
    {
        int textWidth = 0;
        foreach (var item in combo.Items)
            textWidth = Math.Max(textWidth, TextRenderer.MeasureText(combo.GetItemText(item), combo.Font).Width);
        int arrow = SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi);
        combo.Width = textWidth + arrow + LogicalToDeviceUnits(10);
    }

    /// <summary>
    /// Lays out the combos from their text widths: "Copy [combo] to clipboard", centered on its
    /// toggle, and the video combos side by side.
    /// </summary>
    private void LayoutCombos()
    {
        int x = cmbFrameRate.Left;
        foreach (ComboBox combo in new[] { cmbFrameRate, cmbQuality, cmbCodec })
        {
            FitCombo(combo);
            combo.Location = new Point(x, cmbFrameRate.Top);
            x = combo.Right + LogicalToDeviceUnits(6);
        }

        int gap = LogicalToDeviceUnits(4);
        FitCombo(cmbClipboard);

        int centerY = tglClipboard.Top + tglClipboard.Height / 2;
        cmbClipboard.Location = new Point(lblClipboard.Right + gap, centerY - cmbClipboard.Height / 2);
        lblClipboardSuffix.Location = new Point(cmbClipboard.Right + gap, lblClipboard.Top);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        LayoutCombos();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        LayoutCombos(); // fonts and the toggle were rescaled
    }

    private void tglCursor_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.CaptureCursor = tglCursor.Checked;
        _settings.Save();
    }

    private void tglDelay_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.TimeDelayEnabled = tglDelay.Checked;
        _settings.Save();
    }

    private void btnDelayOptions_Click(object? sender, EventArgs e)
    {
        using var dlg = new SecondsDialog("Time Delay", "Delay before capture:",
            "A countdown is shown at the top-left of the desktop while waiting.",
            _settings.DelaySeconds, AppSettings.MinDelay, AppSettings.MaxDelay);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.DelaySeconds = dlg.Seconds;
        _settings.TimeDelayEnabled = true;
        _settings.Save();
        ApplySettingsToUi();
    }

    private void btnEffectsSettings_Click(object? sender, EventArgs e)
    {
        using var dlg = new BorderDialog(_settings.BorderColorValue, _settings.BorderThickness);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.BorderColorValue = dlg.BorderColor;
        _settings.BorderThickness = dlg.BorderThickness;
        _settings.BorderEnabled = true;
        _settings.Save();
        ApplySettingsToUi();
    }

    private void btnReset_Click(object? sender, EventArgs e)
    {
        _settings.ResetCaptureOptions();
        _settings.Save();
        ApplySettingsToUi();
        SetStatus("Capture options were reset to defaults.");
    }

    private void segMode_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingUi || segMode.SelectedIndex < 0) return;
        _settings.VideoMode = segMode.SelectedIndex == 1;
        ApplyModeUi();
        _settings.Save();
    }

    /// <summary>Image tab: image options and effects. Video tab: cursor and audio options.</summary>
    private void ApplyModeUi()
    {
        bool video = _settings.VideoMode;
        pnlBody.SuspendLayout();
        foreach (Control c in new Control[]
                 {
                     lblPreview, tglPreview, lblClipboard, cmbClipboard, lblClipboardSuffix, tglClipboard,
                     lblCursor, tglCursor, lblEffects, segEffects, btnEffectsSettings,
                 })
        {
            c.Visible = !video;
        }
        foreach (Control c in new Control[] { lblVideoCursor, tglVideoCursor, lblMicrophone, tglMicrophone, lblSystemAudio, tglSystemAudio, lblAutoStop, btnAutoStopOptions, tglAutoStop, cmbFrameRate, cmbQuality, cmbCodec })
        {
            c.Visible = video;
        }
        pnlBody.ResumeLayout();

        btnCapture.Text = video ? "Record" : "Capture";
        btnCapture.Glyph = video ? "\uE7C8" : "\uE722"; // Record / Camera
        btnCapture.Invalidate();
        toolTip.SetToolTip(btnCapture, video
            ? "Select an area and record it as an MP4 video"
            : "Select an area and capture it as an image");
    }

    private void cmbFrameRate_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingUi || cmbFrameRate.SelectedIndex < 0) return;
        _settings.VideoFramesPerSecond = cmbFrameRate.SelectedIndex == 0 ? 30 : 60;
        _settings.Save();
    }

    private void cmbQuality_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingUi || cmbQuality.SelectedIndex < 0) return;
        _settings.VideoQuality = (VideoQuality)cmbQuality.SelectedIndex;
        _settings.Save();
    }

    private void cmbCodec_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_loadingUi || cmbCodec.SelectedIndex < 0) return;
        _settings.VideoCodec = (VideoCodec)cmbCodec.SelectedIndex;
        _settings.Save();
    }

    private void tglVideoCursor_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.VideoCaptureCursor = tglVideoCursor.Checked;
        _settings.Save();
    }

    private void tglMicrophone_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.RecordMicrophone = tglMicrophone.Checked;
        _settings.Save();
    }

    private void tglSystemAudio_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.RecordSystemAudio = tglSystemAudio.Checked;
        _settings.Save();
    }

    private void tglAutoStop_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.AutoStopEnabled = tglAutoStop.Checked;
        _settings.Save();
    }

    private void btnAutoStopOptions_Click(object? sender, EventArgs e)
    {
        using var dlg = new SecondsDialog("Auto Stop", "Stop recording after no change for:",
            "Counting starts with the first change in the recorded area.",
            _settings.AutoStopSeconds, AppSettings.MinAutoStop, AppSettings.MaxAutoStop);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.AutoStopSeconds = dlg.Seconds;
        _settings.AutoStopEnabled = true;
        _settings.Save();
        ApplySettingsToUi();
    }

    // ------------------------------------------------------------------
    //  Hotkey
    // ------------------------------------------------------------------

    private bool RegisterHotkey(bool showError)
    {
        UnregisterHotkey();
        if (_settings.HotkeyKey == Keys.None || !IsHandleCreated) return true;

        _hotkeyRegistered = NativeMethods.RegisterHotKey(Handle, HotkeyId,
            _settings.HotkeyModifiers | NativeMethods.MOD_NOREPEAT, (uint)_settings.HotkeyKey);

        if (!_hotkeyRegistered)
        {
            string text = HotkeyHelper.Format(_settings.HotkeyModifiers, _settings.HotkeyKey);
            SetStatus($"Hotkey {text} could not be registered (in use by another program).");
            if (showError)
            {
                MessageBox.Show(this, $"The hotkey {text} is already in use by another program.\nPlease choose a different combination.",
                    "Hotkey", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        UpdateHotkeyLabel();
        return _hotkeyRegistered;
    }

    private void UnregisterHotkey()
    {
        if (_hotkeyRegistered)
        {
            NativeMethods.UnregisterHotKey(Handle, HotkeyId);
            _hotkeyRegistered = false;
        }
    }

    private void lnkHotkey_LinkClicked(object? sender, EventArgs e)
    {
        // Release the current hotkey so that the same combination can be typed into the dialog.
        UnregisterHotkey();
        try
        {
            using var dlg = new HotkeyDialog(_settings.HotkeyModifiers, _settings.HotkeyKey);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _settings.HotkeyModifiers = dlg.Modifiers;
                _settings.HotkeyKey = dlg.Key;
                _settings.Save();
                UpdateHotkeyLabel();
                if (RegisterHotkey(showError: true))
                {
                    SetStatus(dlg.Key == Keys.None
                        ? "Hotkey removed."
                        : $"Hotkey set: {HotkeyHelper.Format(dlg.Modifiers, dlg.Key)}");
                }
                return;
            }
        }
        finally
        {
            if (!_hotkeyRegistered) RegisterHotkey(showError: false);
        }
    }

    // ------------------------------------------------------------------
    //  Capture
    // ------------------------------------------------------------------

    private async void btnCapture_Click(object? sender, EventArgs e) => await RunCaptureAsync(repeatLast: false);

    /// <param name="repeatLast">true when triggered by the hotkey: capture the last captured area again.</param>
    private async Task RunCaptureAsync(bool repeatLast)
    {
        if (_settings.VideoMode)
        {
            await RunRecordingAsync(repeatLast);
            return;
        }
        if (_busy) return;
        _busy = true;

        bool wasVisible = Visible && WindowState != FormWindowState.Minimized;
        Bitmap? image = null;
        try
        {
            _monitorLabels.Hide();
            if (wasVisible)
            {
                Hide();
                await Task.Delay(250); // let DWM finish hiding the window
            }

            if (_settings.TimeDelayEnabled && _settings.DelaySeconds > 0)
            {
                if (!await CountdownForm.RunAsync(_settings.DelaySeconds))
                {
                    SetStatus("Capture canceled (Esc during time delay).");
                    return; // finally{} restores the main window
                }
            }

            (image, CaptureArea captured) = AcquireImage(repeatLast);
            if (image == null)
            {
                SetStatus("Capture canceled.");
                return;
            }

            SetLastArea(captured);

            // File: optionally shrink to 100 % scale (monitor DPI), then apply the border so its
            // thickness is exact in the saved file. Clipboard: original screen pixels.
            int dpi = ScreenCapture.GetDpiForArea(captured.Bounds);
            using Bitmap? scaled = _settings.ScaleToDpi ? ImageEffects.ScaleToStandardDpi(image, dpi) : null;
            using Bitmap fileImage = WithBorder(scaled ?? image);

            string path = SaveImage(fileImage);
            SetLastFile(path);

            var notes = new List<string>();
            if (scaled != null)
            {
                notes.Add($"scaled {dpi * 100 / 96}% → 100% from {image.Width}×{image.Height}");
            }
            if (_settings.CopyToClipboard)
            {
                if (_settings.ClipboardContent == ClipboardContent.FilePath)
                {
                    notes.Add(TryCopyTextToClipboard(path) ? "path copied to clipboard" : "clipboard copy failed");
                }
                else
                {
                    using Bitmap clipImage = WithBorder(image);
                    notes.Add(TryCopyToClipboard(clipImage) ? "copied to clipboard" : "clipboard copy failed");
                }
            }
            if (_settings.PreviewInEditor)
            {
                OpenInEditor(path);
            }

            SetStatus($"Saved {fileImage.Width}×{fileImage.Height}: {path}" + (notes.Count > 0 ? $" ({string.Join(", ", notes)})" : string.Empty));
            _settings.Save();
        }
        catch (Exception ex)
        {
            SetStatus("Capture failed.");
            MessageBox.Show(this, $"Capture failed:\n{ex.Message}", "WinCap", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            image?.Dispose();
            if (wasVisible)
            {
                Show();
                if (!_settings.PreviewInEditor) Activate();
            }
            _busy = false;
        }
    }

    // ------------------------------------------------------------------
    //  Video recording
    // ------------------------------------------------------------------

    /// <summary>
    /// Video tab: select the area, optional time delay, then record until Stop (toolbar), the hotkey or auto stop.
    /// </summary>
    /// <param name="repeatLast">true when triggered by the hotkey: record the last captured area again.</param>
    private async Task RunRecordingAsync(bool repeatLast)
    {
        if (_busy) return;
        _busy = true;

        bool wasVisible = Visible && WindowState != FormWindowState.Minimized;
        try
        {
            _monitorLabels.Hide();
            if (wasVisible)
            {
                Hide();
                await Task.Delay(250); // let DWM finish hiding the window
            }

            if (SelectRecordingArea(repeatLast) is not { } selected)
            {
                SetStatus("Recording canceled.");
                return;
            }
            Rectangle area = selected.Bounds;
            Size videoSize = ScreenRecorder.GetVideoSize(area.Size); // throws when the area is too small

            if (_settings.TimeDelayEnabled && _settings.DelaySeconds > 0)
            {
                if (!await CountdownForm.RunAsync(_settings.DelaySeconds))
                {
                    SetStatus("Recording canceled (Esc during time delay).");
                    return;
                }
            }

            SetLastArea(selected);
            string path = NewCapturePath(".mp4");
            var options = new RecordingOptions(path, area, _settings.VideoCaptureCursor,
                _settings.RecordMicrophone, _settings.RecordSystemAudio, _settings.VideoFramesPerSecond)
            {
                Hidden = selected.Hidden,
                Codec = _settings.VideoCodec,
                Quality = _settings.VideoQuality,
                AutoStop = _settings.AutoStopEnabled,
                AutoStopSeconds = _settings.AutoStopSeconds,
                MaxDuration = _settings.MaxRecordingEnabled ? TimeSpan.FromMinutes(_settings.MaxRecordingMinutes) : null,
            };

            ScreenRecorder recorder = await ScreenRecorder.StartAsync(options);
            _stopRecording = new TaskCompletionSource();
            // The capture hotkey also stops a recording.
            string? stopHotkey = _hotkeyRegistered ? HotkeyHelper.Format(_settings.HotkeyModifiers, _settings.HotkeyKey) : null;
            using (var frame = RecordingFrame.IsUseful(area) ? new RecordingFrame(area) : null)
            using (var toolbar = new RecordingToolbar(recorder, stopHotkey, options.AutoStopSeconds))
            {
                toolbar.AutoStopChanged += (_, _) => tglAutoStop.Checked = recorder.AutoStop; // saved by its handler
                toolbar.StopRequested += (_, _) => _stopRecording?.TrySetResult();
                frame?.Show();
                toolbar.Show();
                toolbar.PlaceNear(area);
                SetStatus("Recording...");

                await _stopRecording.Task;
                toolbar.Hide();
                frame?.Hide();
            }

            SetStatus("Saving video...");
            RecordingResult result = await recorder.StopAsync();
            SetLastFile(result.Path);

            var notes = new List<string>();
            if (videoSize != area.Size && (videoSize.Width < area.Width - 1 || videoSize.Height < area.Height - 1))
                notes.Add($"scaled down from {area.Width}×{area.Height}");
            notes.Add(result.HasAudio ? "with audio" : "no audio");
            notes.AddRange(result.Warnings);
            string duration = result.Duration.TotalHours >= 1 ? result.Duration.ToString(@"h\:mm\:ss") : result.Duration.ToString(@"m\:ss");
            SetStatus($"Saved video {result.VideoSize.Width}×{result.VideoSize.Height}, {result.FramesPerSecond} fps, {ScreenRecorder.CodecName(result.Codec)}, {duration}, {FormatSize(result.Path)}: {result.Path} ({string.Join(", ", notes)})");
            _settings.Save();
        }
        catch (Exception ex)
        {
            SetStatus("Recording failed.");
            MessageBox.Show(this, $"Recording failed:\n{ex.Message}", "WinCap", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _stopRecording = null;
            if (wasVisible)
            {
                Show();
                Activate();
            }
            _busy = false;
        }
    }

    private static string FormatSize(string path)
    {
        double mb = new FileInfo(path).Length / (1024.0 * 1024.0);
        return mb >= 1024 ? $"{mb / 1024:0.0} GB" : $"{mb:0.0} MB";
    }

    /// <summary>The screen area to record, or null when the selection was canceled.</summary>
    private CaptureArea? SelectRecordingArea(bool repeatLast)
    {
        Rectangle virtualScreen = ScreenCapture.VirtualScreen;
        if (repeatLast && GetLastArea() is { } last)
            return last;

        if (_settings.Mode == CaptureMode.Fullscreen)
            return new CaptureArea(Screen.FromPoint(Cursor.Position).Bounds); // one monitor: the one with the mouse
        if (_settings.Mode == CaptureMode.Monitor)
            return GetMonitorArea();

        using var snapshot = ScreenCapture.Capture(virtualScreen, includeCursor: false);
        if (SelectArea(snapshot, virtualScreen) is not { } selected)
            return null;
        selected.Intersect(virtualScreen);
        return selected.Width > 0 && selected.Height > 0 ? new CaptureArea(selected) : null;
    }

    /// <summary>Returns a new bitmap with the Border effect applied (or an unchanged copy).</summary>
    private Bitmap WithBorder(Bitmap source) =>
        _settings.BorderEnabled
            ? ImageEffects.AddBorder(source, _settings.BorderColorValue, _settings.BorderThickness)
            : new Bitmap(source);

    /// <summary>Captures according to the current Selection mode. Returns (null, _) when canceled.</summary>
    private (Bitmap? Image, CaptureArea Area) AcquireImage(bool repeatLast)
    {
        Rectangle virtualScreen = ScreenCapture.VirtualScreen;
        bool cursor = _settings.CaptureCursor;

        if (repeatLast && GetLastArea() is { } last)
            return (ScreenCapture.Capture(last, cursor), last);

        switch (_settings.Mode)
        {
            case CaptureMode.Fullscreen:
                return (ScreenCapture.Capture(virtualScreen, cursor), new CaptureArea(virtualScreen));

            case CaptureMode.Monitor:
            {
                CaptureArea monitors = GetMonitorArea();
                return (ScreenCapture.Capture(monitors, cursor), monitors);
            }

            case CaptureMode.Window:
            case CaptureMode.Region:
            default:
            {
                using var snapshot = ScreenCapture.Capture(virtualScreen, cursor);
                if (SelectArea(snapshot, virtualScreen) is not { } selected)
                    return (null, new CaptureArea(Rectangle.Empty));

                Rectangle relative = selected;
                relative.Offset(-virtualScreen.X, -virtualScreen.Y);
                relative.Intersect(new Rectangle(Point.Empty, snapshot.Size));
                if (relative.Width <= 0 || relative.Height <= 0)
                    return (null, new CaptureArea(Rectangle.Empty));

                return (ScreenCapture.Crop(snapshot, relative), new CaptureArea(selected));
            }
        }
    }

    /// <summary>
    /// Shows the Region / Window selection over a frozen <paramref name="snapshot"/> of the virtual screen.
    /// Returns the selected screen rectangle, or null when canceled.
    /// </summary>
    private Rectangle? SelectArea(Bitmap snapshot, Rectangle virtualScreen)
    {
        var kind = _settings.Mode == CaptureMode.Window ? SelectionKind.Window : SelectionKind.Region;
        var windows = kind == SelectionKind.Window ? WindowFinder.GetVisibleWindows() : [];
        Func<WindowInfo, Rectangle>? resolveBounds = _settings.TrimWindowMargins
            ? w => w.MayHaveTransparentMargin ? WindowMarginTrimmer.Trim(w.Handle, w.Bounds) : w.Bounds
            : null;
        using var overlay = new SelectionOverlayForm(snapshot, virtualScreen, kind, windows, resolveBounds);
        return overlay.ShowDialog() == DialogResult.OK ? overlay.SelectedBounds : null;
    }

    /// <summary>A new file path in the save folder: Capture_yyyyMMdd_HHmmss_fff + <paramref name="extension"/>.</summary>
    private string NewCapturePath(string extension)
    {
        string folder = string.IsNullOrWhiteSpace(_settings.SaveFolder) ? AppSettings.DefaultSaveFolder : _settings.SaveFolder;
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"Capture_{DateTime.Now:yyyyMMdd_HHmmss_fff}{extension}");
    }

    private string SaveImage(Bitmap image)
    {

        (string ext, ImageFormat format) = _settings.ImageFormat.ToUpperInvariant() switch
        {
            "JPG" or "JPEG" => (".jpg", ImageFormat.Jpeg),
            "BMP" => (".bmp", ImageFormat.Bmp),
            _ => (".png", ImageFormat.Png),
        };

        string path = NewCapturePath(ext);

        if (format.Guid == ImageFormat.Jpeg.Guid)
        {
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
            image.Save(path, codec, parameters);
        }
        else
        {
            image.Save(path, format);
        }
        return path;
    }

    private static bool TryCopyToClipboard(Image image)
    {
        try
        {
            // copy: true -> data stays on the clipboard after the image is disposed / app exits.
            Clipboard.SetDataObject(new DataObject(DataFormats.Bitmap, image), true, 5, 100);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryCopyTextToClipboard(string text)
    {
        try
        {
            Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text), true, 5, 100);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void OpenInEditor(string path)
    {
        string editor = string.IsNullOrWhiteSpace(_settings.EditorPath) ? AppSettings.DefaultEditor : _settings.EditorPath;
        try
        {
            Process.Start(new ProcessStartInfo(editor)
            {
                Arguments = $"\"{path}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not start the editor \"{editor}\":\n{ex.Message}\n\nCheck Settings (gear icon in the title bar).",
                "Preview in Editor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ------------------------------------------------------------------
    //  Menus
    // ------------------------------------------------------------------

    private void mnuFileSettings_Click(object? sender, EventArgs e)
    {
        using var dlg = new SettingsDialog(_settings);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.SaveFolder = dlg.SaveFolder;
        _settings.ImageFormat = dlg.ImageFormat;
        _settings.ScaleToDpi = dlg.ScaleToDpi;
        _settings.EditorPath = dlg.EditorPath;
        _settings.MaxRecordingEnabled = dlg.MaxRecordingEnabled;
        _settings.MaxRecordingMinutes = dlg.MaxRecordingMinutes;
        _settings.Save();

        if (dlg.RunAtStartup != StartupRegistration.IsEnabled)
        {
            try
            {
                StartupRegistration.SetEnabled(dlg.RunAtStartup);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Cannot update the Windows startup entry:\n{ex.Message}", "Settings",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        UpdateOpenFolderTooltip();
        SetStatus($"Settings saved. Captures go to {_settings.SaveFolder}");
    }

    private void mnuFileOpenFolder_Click(object? sender, EventArgs e) => OpenCaptureFolder();

    /// <summary>Before the first capture: open the capture folder. After it: copy the last capture to the clipboard.</summary>
    private void lblStatus_DoubleClick(object? sender, EventArgs e)
    {
        if (_lastFilePath != null && File.Exists(_lastFilePath))
            CopyLastToClipboard(_lastFilePath);
        else
            OpenCaptureFolder();
    }

    private void UpdateStatusTooltip() =>
        toolTip.SetToolTip(lblStatus, _lastFilePath == null
            ? "Double-click to open the capture folder"
            : $"Double-click to copy {(CopiesImage(_lastFilePath) ? "image" : "file path")} to clipboard");

    /// <summary>
    /// Whether the last capture goes to the clipboard as an image (as chosen in "Copy [image / file path]
    /// to clipboard"); videos always as their path.
    /// </summary>
    private bool CopiesImage(string path) =>
        _settings.ClipboardContent == ClipboardContent.Image && !IsVideo(path);

    private static bool IsVideo(string path) => path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);

    private void CopyLastToClipboard(string path)
    {
        bool copied;
        if (CopiesImage(path))
        {
            using var bmp = LoadBitmap(path);
            copied = TryCopyToClipboard(bmp);
        }
        else
        {
            copied = TryCopyTextToClipboard(path);
        }
        SetStatus(!copied ? "Clipboard copy failed."
            : CopiesImage(path) ? $"Image copied to clipboard: {path}"
            : $"File path copied to clipboard: {path}");
    }

    private void btnOpenFolder_Click(object? sender, EventArgs e) => OpenCaptureFolder();

    /// <summary>Draws an accent folder glyph followed by the caption, centered in the button.</summary>
    private void btnOpenFolder_Paint(object? sender, PaintEventArgs e)
    {
        const string glyph = ""; // OpenFolderHorizontal (Segoe MDL2 Assets)
        const string caption = "Open Folder";
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

        // Glyph font follows the button font, so it tracks DPI scaling with it.
        using (var glyphFont = new Font(Theme.IconFont, btnOpenFolder.Font.Size * 1.1f))
        {
            Size gs = TextRenderer.MeasureText(e.Graphics, glyph, glyphFont, Size.Empty, flags);
            Size cs = TextRenderer.MeasureText(e.Graphics, caption, btnOpenFolder.Font, Size.Empty, flags);
            int gap = LogicalToDeviceUnits(5);
            int x = (btnOpenFolder.Width - (gs.Width + gap + cs.Width)) / 2;
            var r = btnOpenFolder.ClientRectangle;
            TextRenderer.DrawText(e.Graphics, glyph, glyphFont, new Rectangle(x, r.Y, gs.Width, r.Height), Theme.Accent, flags);
            TextRenderer.DrawText(e.Graphics, caption, btnOpenFolder.Font, new Rectangle(x + gs.Width + gap, r.Y, cs.Width, r.Height), btnOpenFolder.ForeColor, flags);
        }
    }

    /// <summary>Remembers the newest capture and enables "Open in viewer" for it.</summary>
    private void SetLastFile(string path)
    {
        _lastFilePath = path;
        btnOpenViewer.Enabled = true;
        UpdateStatusTooltip();
        toolTip.SetToolTip(btnOpenViewer, $"Open the last capture in {ViewerOpener.ViewerName(path)}\n{path}");
    }

    private void btnOpenViewer_Click(object? sender, EventArgs e)
    {
        if (!TryGetLastFile(out string path)) return;
        try
        {
            ViewerOpener.Open(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not open the capture:\n{ex.Message}", "Open in viewer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>Draws a glyph followed by the caption, centered; dimmed until there is a capture.</summary>
    private void btnOpenViewer_Paint(object? sender, PaintEventArgs e)
    {
        const string glyph = ""; // OpenInNewWindow (Segoe MDL2 Assets)
        const string caption = "Open in viewer";
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

        bool enabled = btnOpenViewer.Enabled;
        if (!enabled)
        {
            using var bg = new SolidBrush(Theme.Raised);
            e.Graphics.FillRectangle(bg, btnOpenViewer.ClientRectangle);
        }
        using var glyphFont = new Font(Theme.IconFont, btnOpenViewer.Font.Size);
        Size gs = TextRenderer.MeasureText(e.Graphics, glyph, glyphFont, Size.Empty, flags);
        Size cs = TextRenderer.MeasureText(e.Graphics, caption, btnOpenViewer.Font, Size.Empty, flags);
        int gap = LogicalToDeviceUnits(5);
        int x = Math.Max(0, (btnOpenViewer.Width - (gs.Width + gap + cs.Width)) / 2);
        var r = btnOpenViewer.ClientRectangle;
        TextRenderer.DrawText(e.Graphics, glyph, glyphFont, new Rectangle(x, r.Y, gs.Width, r.Height), enabled ? Theme.Accent : Theme.TextDim, flags);
        TextRenderer.DrawText(e.Graphics, caption, btnOpenViewer.Font, new Rectangle(x + gs.Width + gap, r.Y, cs.Width, r.Height), enabled ? btnOpenViewer.ForeColor : Theme.TextDim, flags);
    }

    private void OpenCaptureFolder()
    {
        try
        {
            Directory.CreateDirectory(_settings.SaveFolder);
            if (_lastFilePath != null && File.Exists(_lastFilePath))
                FolderOpener.ShowFile(_lastFilePath);
            else
                FolderOpener.OpenFolder(_settings.SaveFolder);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "WinCap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void mnuFileExit_Click(object? sender, EventArgs e) => Close();

    private void mnuEditCopyLast_Click(object? sender, EventArgs e)
    {
        if (TryGetLastFile(out string path)) CopyLastToClipboard(path);
    }

    private void mnuEditOpenLast_Click(object? sender, EventArgs e)
    {
        if (TryGetLastFile(out string path)) OpenInEditor(path);
    }

    private bool TryGetLastFile(out string path)
    {
        path = _lastFilePath ?? string.Empty;
        if (path.Length > 0 && File.Exists(path)) return true;
        MessageBox.Show(this, "There is no capture yet.", "WinCap", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }

    /// <summary>Loads an image without keeping the file locked.</summary>
    private static Bitmap LoadBitmap(string path)
    {
        using var stream = new MemoryStream(File.ReadAllBytes(path));
        using var img = Image.FromStream(stream);
        return new Bitmap(img);
    }

    private void mnuViewAlwaysOnTop_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.AlwaysOnTop = mnuViewAlwaysOnTop.Checked;
        TopMost = _settings.AlwaysOnTop;
        _settings.Save();
    }

    private void mnuHelpAbout_Click(object? sender, EventArgs e)
    {
        Version version = AppVersion.Current;
        MessageBox.Show(this,
            $"WinCap {version}\n\nScreen capture tool (.NET 9 / Windows Forms).\n\n" +
            $"Settings: {AppSettings.SettingsFile}",
            "About WinCap", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ------------------------------------------------------------------
    //  Update from GitHub Releases
    // ------------------------------------------------------------------

    private bool _checkingUpdate;
    private readonly CancellationTokenSource _updateLifetime = new();
    private Task<ReleaseInfo>? _updateRequest;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ = CheckForUpdatesPeriodicallyAsync(_updateLifetime.Token);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _updateLifetime.Cancel();
        _updateLifetime.Dispose();
        _monitorLabels.Dispose();
        DeskInfoRegistration.Remove(Handle); // CMD_DEL_PROGRAM to the DeskInfo window it was added to
        base.OnFormClosed(e);
    }

    private async Task<ReleaseInfo> CheckLatestReleaseAsync(CancellationToken cancellationToken)
    {
        if (_updateRequest is not { IsCompleted: false })
            _updateRequest = GitHubReleases.GetLatestAsync(cancellationToken);

        ReleaseInfo latest = await _updateRequest;
        cancellationToken.ThrowIfCancellationRequested();
        bool available = latest.Version > AppVersion.Current;
        lblUpdateAvailable.Text = available ? $"새 버전 {latest.Version} 사용 가능" : string.Empty;
        lblUpdateAvailable.Visible = available;
        return latest;
    }

    private async Task CheckForUpdatesPeriodicallyAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        try
        {
            do
            {
                try
                {
                    await CheckLatestReleaseAsync(cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Debug.WriteLine($"Background update check failed: {ex.Message}");
                }
            } while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async void mnuHelpUpdate_Click(object? sender, EventArgs e)
    {
        if (_checkingUpdate) return;
        CancellationToken cancellationToken = _updateLifetime.Token;
        _checkingUpdate = true;
        mnuHelpUpdate.Enabled = false;
        SetStatus("Checking for updates...");
        try
        {
            ReleaseInfo latest;
            try
            {
                latest = await CheckLatestReleaseAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                SetStatus("Update check failed.");
                MessageBox.Show(this, $"Could not check for updates:\n{ex.Message}", "Check for Updates",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (latest.Version <= AppVersion.Current)
            {
                SetStatus($"WinCap {AppVersion.Current} is up to date.");
                MessageBox.Show(this, $"You have the latest version (WinCap {AppVersion.Current}).", "Check for Updates",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SetStatus($"WinCap {latest.Version} is available.");
            InstallKind kind = UpdateInstaller.DetectInstallKind();
            using var dlg = new UpdateDialog(latest, kind);
            if (dlg.ShowDialog(this) != DialogResult.OK || dlg.PackagePath == null) return;

            if (InstallUpdate(kind, latest, dlg.PackagePath, dlg.CertificatePath))
                Close(); // the new version takes over (App Installer, or the restarted exe)
        }
        finally
        {
            _checkingUpdate = false;
            if (!cancellationToken.IsCancellationRequested)
                mnuHelpUpdate.Enabled = true;
        }
    }

    /// <summary>Starts installing the downloaded update. Returns true when WinCap should exit now.</summary>
    private bool InstallUpdate(InstallKind kind, ReleaseInfo release, string packagePath, string? certificatePath)
    {
        try
        {
            if (kind == InstallKind.Portable)
            {
                UpdateInstaller.ApplyPortable(packagePath);
                return true;
            }

            // MSIX: a self-signed release can only be installed once its certificate is trusted.
            if (certificatePath != null && !UpdateInstaller.IsCertificateTrusted(certificatePath))
            {
                var answer = MessageBox.Show(this,
                    $"WinCap {release.Version} is signed with a self-signed certificate that Windows does not trust yet.\n\n" +
                    "Add it to the trusted certificates of this computer (Local Machine › Trusted People)?\n" +
                    "Windows will ask for administrator permission.\n\n" +
                    "Choose No to open the installer anyway (installation fails if the certificate is not trusted).",
                    "Update WinCap", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return false;
                if (answer == DialogResult.Yes && !UpdateInstaller.TrustCertificate(certificatePath))
                {
                    SetStatus("Update canceled: the certificate was not installed.");
                    return false;
                }
            }
            UpdateInstaller.LaunchMsix(packagePath);
            return true;
        }
        catch (Exception ex)
        {
            SetStatus("Update failed.");
            MessageBox.Show(this,
                $"The update could not be installed:\n{ex.Message}\n\nThe downloaded file is here:\n{packagePath}",
                "Update WinCap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            try
            {
                FolderOpener.ShowFile(packagePath);
            }
            catch
            {
                // ignore
            }
            return false;
        }
    }
}
