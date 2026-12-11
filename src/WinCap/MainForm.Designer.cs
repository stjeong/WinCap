using WinCap.Controls;

namespace WinCap
{
    partial class MainForm
    {
        /// <summary>Required designer variable.</summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>Clean up any resources being used.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            pnlTitle = new Panel();
            lblLogo = new Label();
            lblTitle = new Label();
            lblUpdateAvailable = new Label();
            segMode = new SegmentedControl();
            btnSettings = new Button();
            btnMore = new Button();
            btnMinimize = new Button();
            btnClose = new Button();
            mnuMain = new ContextMenuStrip(components);
            mnuFileCapture = new ToolStripMenuItem();
            mnuFileOpenFolder = new ToolStripMenuItem();
            mnuEditCopyLast = new ToolStripMenuItem();
            mnuEditOpenLast = new ToolStripMenuItem();
            mnuSep1 = new ToolStripSeparator();
            mnuEditHotkey = new ToolStripMenuItem();
            mnuFileSettings = new ToolStripMenuItem();
            mnuViewAlwaysOnTop = new ToolStripMenuItem();
            mnuSep2 = new ToolStripSeparator();
            mnuHelpAbout = new ToolStripMenuItem();
            mnuHelpUpdate = new ToolStripMenuItem();
            mnuFileExit = new ToolStripMenuItem();
            pnlBody = new Panel();
            lblAreaCaption = new Label();
            segSelection = new SegmentedControl();
            chkTrimMargins = new CheckBox();
            chkMonitors = new CheckStrip();
            lblEffects = new Label();
            cmbFrameRate = new ComboBox();
            cmbQuality = new ComboBox();
            cmbCodec = new ComboBox();
            segEffects = new SegmentedControl();
            btnEffectsSettings = new Button();
            pnlSeparatorV = new Panel();
            lblOptionsCaption = new Label();
            btnReset = new Button();
            lblPreview = new Label();
            tglPreview = new ToggleSwitch();
            lblClipboard = new Label();
            tglClipboard = new ToggleSwitch();
            cmbClipboard = new ComboBox();
            lblClipboardSuffix = new Label();
            lblCursor = new Label();
            tglCursor = new ToggleSwitch();
            lblVideoCursor = new Label();
            tglVideoCursor = new ToggleSwitch();
            lblMicrophone = new Label();
            tglMicrophone = new ToggleSwitch();
            lblSystemAudio = new Label();
            tglSystemAudio = new ToggleSwitch();
            lblAutoStop = new Label();
            btnAutoStopOptions = new Button();
            tglAutoStop = new ToggleSwitch();
            lblDelay = new Label();
            btnDelayOptions = new Button();
            tglDelay = new ToggleSwitch();
            pnlSeparatorV2 = new Panel();
            btnCapture = new AccentButton();
            lnkHotkey = new LinkLabel();
            pnlStatus = new Panel();
            lblStatus = new Label();
            btnOpenFolder = new Button();
            btnOpenViewer = new Button();
            pnlStatusLine = new Panel();
            toolTip = new ToolTip(components);
            pnlTitle.SuspendLayout();
            mnuMain.SuspendLayout();
            pnlBody.SuspendLayout();
            pnlStatus.SuspendLayout();
            SuspendLayout();
            //
            // pnlTitle
            //
            pnlTitle.BackColor = Theme.Header;
            pnlTitle.Controls.Add(lblLogo);
            pnlTitle.Controls.Add(lblTitle);
            pnlTitle.Controls.Add(lblUpdateAvailable);
            pnlTitle.Controls.Add(segMode);
            pnlTitle.Controls.Add(btnSettings);
            pnlTitle.Controls.Add(btnMore);
            pnlTitle.Controls.Add(btnMinimize);
            pnlTitle.Controls.Add(btnClose);
            pnlTitle.Dock = DockStyle.Top;
            pnlTitle.Name = "pnlTitle";
            pnlTitle.Size = new Size(718, 44);
            pnlTitle.TabIndex = 0;
            pnlTitle.MouseDown += TitleBar_MouseDown;
            //
            // lblLogo
            //
            lblLogo.BackColor = Color.Transparent;
            lblLogo.ImageAlign = ContentAlignment.MiddleCenter;
            lblLogo.Location = new Point(14, 12);
            lblLogo.Name = "lblLogo";
            lblLogo.Size = new Size(20, 20);
            lblLogo.Text = "";
            lblLogo.MouseDown += TitleBar_MouseDown;
            //
            // lblTitle
            //
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Segoe UI Semibold", 10.5F);
            lblTitle.ForeColor = Theme.Text;
            lblTitle.Location = new Point(40, 12);
            lblTitle.Name = "lblTitle";
            lblTitle.Text = "WinCap";
            lblTitle.MouseDown += TitleBar_MouseDown;
            lblUpdateAvailable.AutoEllipsis = true;
            lblUpdateAvailable.ForeColor = Theme.Accent;
            lblUpdateAvailable.Location = new Point(304, 8);
            lblUpdateAvailable.Name = "lblUpdateAvailable";
            lblUpdateAvailable.Size = new Size(172, 28);
            lblUpdateAvailable.TextAlign = ContentAlignment.MiddleLeft;
            lblUpdateAvailable.Visible = false;
            lblUpdateAvailable.MouseDown += TitleBar_MouseDown;
            //
            // segMode
            //
            segMode.Font = new Font("Segoe UI", 9F);
            segMode.Glyphs = new string[] { "", "" };
            segMode.Items = new string[] { "Image", "Video" };
            segMode.Location = new Point(124, 8);
            segMode.Name = "segMode";
            segMode.Size = new Size(168, 28);
            segMode.TabIndex = 0;
            segMode.SelectedIndexChanged += segMode_SelectedIndexChanged;
            //
            // btnSettings
            //
            ConfigureTitleButton(btnSettings, "", 542);
            btnSettings.Name = "btnSettings";
            btnSettings.Click += mnuFileSettings_Click;
            //
            // btnMore
            //
            ConfigureTitleButton(btnMore, "", 586);
            btnMore.Name = "btnMore";
            btnMore.AccessibleName = "Menu";
            btnMore.Click += btnMore_Click;
            //
            // btnMinimize
            //
            ConfigureTitleButton(btnMinimize, "", 630);
            btnMinimize.Font = new Font(Theme.IconFont, 8F);
            btnMinimize.Name = "btnMinimize";
            btnMinimize.Click += btnMinimize_Click;
            //
            // btnClose
            //
            ConfigureTitleButton(btnClose, "", 674);
            btnClose.Font = new Font(Theme.IconFont, 8F);
            btnClose.FlatAppearance.MouseOverBackColor = Theme.CloseHover;
            btnClose.Name = "btnClose";
            btnClose.Click += btnClose_Click;
            //
            // mnuMain
            //
            mnuMain.Font = new Font("Segoe UI", 9.75F);
            mnuMain.Items.AddRange(new ToolStripItem[] { mnuFileCapture, mnuFileOpenFolder, mnuEditCopyLast, mnuEditOpenLast, mnuSep1, mnuEditHotkey, mnuFileSettings, mnuViewAlwaysOnTop, mnuSep2, mnuHelpAbout, mnuHelpUpdate, mnuFileExit });
            mnuMain.Name = "mnuMain";
            mnuMain.ShowImageMargin = false;
            mnuMain.ShowCheckMargin = true;
            //
            // menu items
            //
            mnuFileCapture.Name = "mnuFileCapture";
            mnuFileCapture.Text = "&Capture";
            mnuFileCapture.Click += btnCapture_Click;
            mnuFileOpenFolder.Name = "mnuFileOpenFolder";
            mnuFileOpenFolder.Text = "&Open Capture Folder";
            mnuFileOpenFolder.Click += mnuFileOpenFolder_Click;
            mnuEditCopyLast.Name = "mnuEditCopyLast";
            mnuEditCopyLast.Text = "Copy &Last Capture";
            mnuEditCopyLast.Click += mnuEditCopyLast_Click;
            mnuEditOpenLast.Name = "mnuEditOpenLast";
            mnuEditOpenLast.Text = "Open Last Capture in &Editor";
            mnuEditOpenLast.Click += mnuEditOpenLast_Click;
            mnuSep1.Name = "mnuSep1";
            mnuEditHotkey.Name = "mnuEditHotkey";
            mnuEditHotkey.Text = "&Hotkey...";
            mnuEditHotkey.Click += lnkHotkey_LinkClicked;
            mnuFileSettings.Name = "mnuFileSettings";
            mnuFileSettings.Text = "&Settings...";
            mnuFileSettings.Click += mnuFileSettings_Click;
            mnuViewAlwaysOnTop.CheckOnClick = true;
            mnuViewAlwaysOnTop.Name = "mnuViewAlwaysOnTop";
            mnuViewAlwaysOnTop.Text = "&Always on Top";
            mnuViewAlwaysOnTop.CheckedChanged += mnuViewAlwaysOnTop_CheckedChanged;
            mnuSep2.Name = "mnuSep2";
            mnuHelpAbout.Name = "mnuHelpAbout";
            mnuHelpAbout.Text = "A&bout WinCap";
            mnuHelpAbout.Click += mnuHelpAbout_Click;
            mnuHelpUpdate.Name = "mnuHelpUpdate";
            mnuHelpUpdate.Text = "Check for &Updates...";
            mnuHelpUpdate.Click += mnuHelpUpdate_Click;
            mnuFileExit.Name = "mnuFileExit";
            mnuFileExit.Text = "E&xit";
            mnuFileExit.Click += mnuFileExit_Click;
            //
            // pnlBody
            //
            pnlBody.BackColor = Theme.Surface;
            pnlBody.Controls.Add(lblAreaCaption);
            pnlBody.Controls.Add(segSelection);
            pnlBody.Controls.Add(chkTrimMargins);
            pnlBody.Controls.Add(chkMonitors);
            pnlBody.Controls.Add(lblEffects);
            pnlBody.Controls.Add(segEffects);
            pnlBody.Controls.Add(cmbFrameRate);
            pnlBody.Controls.Add(cmbQuality);
            pnlBody.Controls.Add(cmbCodec);
            pnlBody.Controls.Add(btnEffectsSettings);
            pnlBody.Controls.Add(pnlSeparatorV);
            pnlBody.Controls.Add(lblOptionsCaption);
            pnlBody.Controls.Add(btnReset);
            pnlBody.Controls.Add(lblPreview);
            pnlBody.Controls.Add(tglPreview);
            pnlBody.Controls.Add(lblClipboard);
            pnlBody.Controls.Add(tglClipboard);
            pnlBody.Controls.Add(cmbClipboard);
            pnlBody.Controls.Add(lblClipboardSuffix);
            pnlBody.Controls.Add(lblCursor);
            pnlBody.Controls.Add(tglCursor);
            pnlBody.Controls.Add(lblVideoCursor);
            pnlBody.Controls.Add(tglVideoCursor);
            pnlBody.Controls.Add(lblMicrophone);
            pnlBody.Controls.Add(tglMicrophone);
            pnlBody.Controls.Add(lblSystemAudio);
            pnlBody.Controls.Add(tglSystemAudio);
            pnlBody.Controls.Add(lblAutoStop);
            pnlBody.Controls.Add(btnAutoStopOptions);
            pnlBody.Controls.Add(tglAutoStop);
            pnlBody.Controls.Add(lblDelay);
            pnlBody.Controls.Add(btnDelayOptions);
            pnlBody.Controls.Add(tglDelay);
            pnlBody.Controls.Add(pnlSeparatorV2);
            pnlBody.Controls.Add(btnCapture);
            pnlBody.Controls.Add(btnOpenViewer);
            pnlBody.Controls.Add(lnkHotkey);
            pnlBody.Dock = DockStyle.Fill;
            pnlBody.ForeColor = Theme.Text;
            pnlBody.Name = "pnlBody";
            pnlBody.Size = new Size(718, 176);
            pnlBody.TabIndex = 1;
            //
            // lblAreaCaption
            //
            ConfigureCaption(lblAreaCaption, "CAPTURE AREA", 20);
            lblAreaCaption.Name = "lblAreaCaption";
            //
            // segSelection
            //
            segSelection.Font = new Font("Segoe UI", 9F);
            segSelection.Glyphs = new string[] { "", "", "", "" };
            segSelection.Items = new string[] { "Region", "Window", "Fullscreen", "Monitor" };
            segSelection.Location = new Point(16, 36);
            segSelection.Name = "segSelection";
            segSelection.Size = new Size(270, 64);
            segSelection.TabIndex = 1;
            segSelection.Tiles = true;
            segSelection.SelectedIndexChanged += segSelection_SelectedIndexChanged;
            segSelection.MouseUp += segSelection_MouseUp;
            //
            // chkTrimMargins
            //
            chkTrimMargins.AutoSize = true;
            chkTrimMargins.Checked = true;
            chkTrimMargins.CheckState = CheckState.Checked;
            chkTrimMargins.FlatAppearance.BorderColor = Theme.TextDim;
            chkTrimMargins.FlatAppearance.CheckedBackColor = Theme.Raised;
            chkTrimMargins.FlatAppearance.MouseOverBackColor = Theme.RaisedHover;
            chkTrimMargins.FlatStyle = FlatStyle.Flat;
            chkTrimMargins.Font = new Font("Segoe UI", 9F);
            chkTrimMargins.ForeColor = Theme.TextMuted;
            chkTrimMargins.Location = new Point(21, 108);
            chkTrimMargins.Name = "chkTrimMargins";
            chkTrimMargins.TabIndex = 2;
            chkTrimMargins.Text = "Trim transparent window margins";
            chkTrimMargins.UseVisualStyleBackColor = false;
            chkTrimMargins.CheckedChanged += chkTrimMargins_CheckedChanged;
            //
            // chkMonitors (Monitor mode, in place of chkTrimMargins; filled in MainForm.RefreshMonitors)
            //
            chkMonitors.AccessibleName = "Monitors to capture";
            chkMonitors.Font = new Font("Segoe UI", 9.75F);
            chkMonitors.Location = new Point(20, 106);
            chkMonitors.Name = "chkMonitors";
            chkMonitors.Size = new Size(262, 24);
            chkMonitors.TabIndex = 2;
            chkMonitors.Visible = false;
            chkMonitors.CheckedChanged += chkMonitors_CheckedChanged;
            chkMonitors.MouseEnter += chkMonitors_MouseEnter;
            //
            // lblEffects
            //
            lblEffects.AutoSize = true;
            lblEffects.Font = new Font("Segoe UI", 9.75F);
            lblEffects.ForeColor = Theme.TextMuted;
            lblEffects.Location = new Point(18, 141);
            lblEffects.Name = "lblEffects";
            lblEffects.Text = "Effect";
            //
            // segEffects
            //
            segEffects.Font = new Font("Segoe UI", 9F);
            segEffects.Items = new string[] { "None", "Border" };
            segEffects.Location = new Point(74, 136);
            segEffects.Name = "segEffects";
            segEffects.Size = new Size(150, 28);
            segEffects.TabIndex = 3;
            segEffects.SelectedIndexChanged += segEffects_SelectedIndexChanged;
            //
            // Video tab, in place of the effects: frame rate, quality and codec.
            // MainForm.LayoutCombos sets the widths and positions.
            //
            ConfigureCombo(cmbFrameRate, "Frame rate", new Point(20, 138), 60, 3, "30 fps", "60 fps");
            cmbFrameRate.Name = "cmbFrameRate";
            cmbFrameRate.Visible = false;
            cmbFrameRate.SelectedIndexChanged += cmbFrameRate_SelectedIndexChanged;
            ConfigureCombo(cmbQuality, "Video quality", new Point(90, 138), 100, 4, "High quality", "Standard", "Small file");
            cmbQuality.Name = "cmbQuality";
            cmbQuality.Visible = false;
            cmbQuality.SelectedIndexChanged += cmbQuality_SelectedIndexChanged;
            ConfigureCombo(cmbCodec, "Video codec", new Point(200, 138), 70, 5, "H.264", "HEVC", "AV1");
            cmbCodec.Name = "cmbCodec";
            cmbCodec.Visible = false;
            cmbCodec.SelectedIndexChanged += cmbCodec_SelectedIndexChanged;
            //
            // btnEffectsSettings
            //
            ConfigureIconButton(btnEffectsSettings, "", new Point(230, 136), new Size(28, 28), 10F);
            btnEffectsSettings.Name = "btnEffectsSettings";
            btnEffectsSettings.TabIndex = 4;
            btnEffectsSettings.Click += btnEffectsSettings_Click;
            //
            // pnlSeparatorV
            //
            pnlSeparatorV.BackColor = Theme.Divider;
            pnlSeparatorV.Location = new Point(298, 16);
            pnlSeparatorV.Name = "pnlSeparatorV";
            pnlSeparatorV.Size = new Size(1, 146);
            //
            // lblOptionsCaption
            //
            ConfigureCaption(lblOptionsCaption, "OPTIONS", 318);
            lblOptionsCaption.Name = "lblOptionsCaption";
            //
            // btnReset
            //
            ConfigureIconButton(btnReset, "", new Point(538, 10), new Size(26, 24), 9F);
            btnReset.Name = "btnReset";
            btnReset.TabIndex = 5;
            btnReset.Click += btnReset_Click;
            //
            // option rows
            //
            ConfigureOptionRow(lblPreview, tglPreview, "Preview in editor", 38, 6);
            lblPreview.Name = "lblPreview";
            tglPreview.Name = "tglPreview";
            tglPreview.CheckedChanged += tglPreview_CheckedChanged;
            // "Copy [image|file path] to clipboard": cmbClipboard and lblClipboardSuffix are
            // placed after lblClipboard at run time (LayoutClipboardRow), so the row follows the text width.
            ConfigureOptionRow(lblClipboard, tglClipboard, "Copy", 70, 8);
            lblClipboard.Name = "lblClipboard";
            tglClipboard.Name = "tglClipboard";
            tglClipboard.AccessibleName = "Copy to clipboard";
            tglClipboard.CheckedChanged += tglClipboard_CheckedChanged;
            ConfigureCombo(cmbClipboard, "Clipboard content", new Point(352, 68), 84, 7, "image", "file path");
            cmbClipboard.Name = "cmbClipboard";
            cmbClipboard.SelectedIndexChanged += cmbClipboard_SelectedIndexChanged;
            lblClipboardSuffix.AutoSize = true;
            lblClipboardSuffix.Font = new Font("Segoe UI", 9.75F);
            lblClipboardSuffix.ForeColor = Theme.Text;
            lblClipboardSuffix.Location = new Point(440, 71);
            lblClipboardSuffix.Name = "lblClipboardSuffix";
            lblClipboardSuffix.Text = "to clipboard";
            ConfigureOptionRow(lblCursor, tglCursor, "Capture cursor", 102, 8);
            lblCursor.Name = "lblCursor";
            tglCursor.Name = "tglCursor";
            tglCursor.CheckedChanged += tglCursor_CheckedChanged;
            //
            // video option rows (shown instead of the image rows on the Video tab)
            //
            ConfigureOptionRow(lblVideoCursor, tglVideoCursor, "Capture cursor", 38, 6);
            lblVideoCursor.Name = "lblVideoCursor";
            tglVideoCursor.Name = "tglVideoCursor";
            lblVideoCursor.Visible = false;
            tglVideoCursor.Visible = false;
            tglVideoCursor.CheckedChanged += tglVideoCursor_CheckedChanged;
            ConfigureOptionRow(lblMicrophone, tglMicrophone, "Record microphone", 62, 7);
            lblMicrophone.Name = "lblMicrophone";
            tglMicrophone.Name = "tglMicrophone";
            lblMicrophone.Visible = false;
            tglMicrophone.Visible = false;
            tglMicrophone.CheckedChanged += tglMicrophone_CheckedChanged;
            ConfigureOptionRow(lblSystemAudio, tglSystemAudio, "Record system audio", 86, 8);
            lblSystemAudio.Name = "lblSystemAudio";
            tglSystemAudio.Name = "tglSystemAudio";
            lblSystemAudio.Visible = false;
            tglSystemAudio.Visible = false;
            tglSystemAudio.CheckedChanged += tglSystemAudio_CheckedChanged;
            ConfigureOptionRow(lblAutoStop, tglAutoStop, "Auto stop", 110, 9);
            lblAutoStop.Name = "lblAutoStop";
            tglAutoStop.Name = "tglAutoStop";
            lblAutoStop.Visible = false;
            tglAutoStop.Visible = false;
            tglAutoStop.CheckedChanged += tglAutoStop_CheckedChanged;
            ConfigureIconButton(btnAutoStopOptions, "", new Point(496, 108), new Size(24, 24), 8.25F);
            btnAutoStopOptions.Name = "btnAutoStopOptions";
            btnAutoStopOptions.TabIndex = 8;
            btnAutoStopOptions.Visible = false;
            btnAutoStopOptions.Click += btnAutoStopOptions_Click;
            ConfigureOptionRow(lblDelay, tglDelay, "Time delay", 134, 10);
            lblDelay.Name = "lblDelay";
            tglDelay.Name = "tglDelay";
            tglDelay.CheckedChanged += tglDelay_CheckedChanged;
            //
            // btnDelayOptions
            //
            ConfigureIconButton(btnDelayOptions, "", new Point(496, 132), new Size(24, 24), 8.25F);
            btnDelayOptions.Name = "btnDelayOptions";
            btnDelayOptions.TabIndex = 9;
            btnDelayOptions.Click += btnDelayOptions_Click;
            //
            // pnlSeparatorV2
            //
            pnlSeparatorV2.BackColor = Theme.Divider;
            pnlSeparatorV2.Location = new Point(582, 16);
            pnlSeparatorV2.Name = "pnlSeparatorV2";
            pnlSeparatorV2.Size = new Size(1, 146);
            //
            // btnCapture
            //
            btnCapture.Font = new Font("Segoe UI Semibold", 10F);
            btnCapture.Glyph = "";
            btnCapture.Location = new Point(598, 16);
            btnCapture.Name = "btnCapture";
            btnCapture.Size = new Size(106, 84);
            btnCapture.TabIndex = 11;
            btnCapture.Text = "Capture";
            btnCapture.UseVisualStyleBackColor = false;
            btnCapture.Click += btnCapture_Click;
            //
            // btnOpenViewer
            //
            btnOpenViewer.AccessibleName = "Open in viewer";
            btnOpenViewer.BackColor = Theme.Raised;
            btnOpenViewer.Enabled = false;
            btnOpenViewer.FlatAppearance.BorderSize = 0;
            btnOpenViewer.FlatAppearance.MouseDownBackColor = Theme.RaisedSelected;
            btnOpenViewer.FlatAppearance.MouseOverBackColor = Theme.RaisedHover;
            btnOpenViewer.FlatStyle = FlatStyle.Flat;
            btnOpenViewer.Font = new Font("Segoe UI", 9F);
            btnOpenViewer.ForeColor = Theme.Text;
            btnOpenViewer.Location = new Point(598, 106);
            btnOpenViewer.Name = "btnOpenViewer";
            btnOpenViewer.Size = new Size(106, 28);
            btnOpenViewer.TabIndex = 12;
            btnOpenViewer.Text = ""; // glyph + caption drawn in btnOpenViewer_Paint
            btnOpenViewer.UseVisualStyleBackColor = false;
            btnOpenViewer.Click += btnOpenViewer_Click;
            btnOpenViewer.Paint += btnOpenViewer_Paint;
            //
            // lnkHotkey
            //
            lnkHotkey.ActiveLinkColor = Theme.Accent;
            lnkHotkey.AutoEllipsis = true;
            lnkHotkey.Font = new Font("Segoe UI", 8.25F);
            lnkHotkey.LinkBehavior = LinkBehavior.HoverUnderline;
            lnkHotkey.LinkColor = Theme.TextMuted;
            lnkHotkey.Location = new Point(586, 138);
            lnkHotkey.Name = "lnkHotkey";
            lnkHotkey.Size = new Size(130, 26);
            lnkHotkey.TabIndex = 13;
            lnkHotkey.TabStop = true;
            lnkHotkey.Text = "Add Hotkey";
            lnkHotkey.TextAlign = ContentAlignment.MiddleCenter;
            lnkHotkey.LinkClicked += lnkHotkey_LinkClicked;
            //
            // pnlStatus
            //
            pnlStatus.BackColor = Theme.Header;
            pnlStatus.Controls.Add(lblStatus);
            pnlStatus.Controls.Add(btnOpenFolder);
            pnlStatus.Controls.Add(pnlStatusLine);
            pnlStatus.Dock = DockStyle.Bottom;
            pnlStatus.Name = "pnlStatus";
            pnlStatus.Size = new Size(718, 30);
            pnlStatus.TabIndex = 2;
            //
            // lblStatus
            //
            lblStatus.AutoEllipsis = true;
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.Font = new Font("Segoe UI", 9F);
            lblStatus.ForeColor = Theme.TextMuted;
            lblStatus.Name = "lblStatus";
            lblStatus.Padding = new Padding(14, 0, 10, 0);
            lblStatus.Text = "Ready";
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.DoubleClick += lblStatus_DoubleClick;
            //
            // btnOpenFolder
            //
            btnOpenFolder.AccessibleName = "Open Folder";
            btnOpenFolder.Dock = DockStyle.Right;
            btnOpenFolder.FlatAppearance.BorderSize = 0;
            btnOpenFolder.FlatAppearance.MouseDownBackColor = Theme.RaisedSelected;
            btnOpenFolder.FlatAppearance.MouseOverBackColor = Theme.RaisedHover;
            btnOpenFolder.FlatStyle = FlatStyle.Flat;
            btnOpenFolder.Font = new Font("Segoe UI", 9F);
            btnOpenFolder.ForeColor = Theme.Text;
            btnOpenFolder.Name = "btnOpenFolder";
            btnOpenFolder.Size = new Size(124, 29);
            btnOpenFolder.TabIndex = 0;
            btnOpenFolder.TabStop = false;
            btnOpenFolder.Text = ""; // glyph + caption drawn in btnOpenFolder_Paint
            btnOpenFolder.UseVisualStyleBackColor = false;
            btnOpenFolder.Click += btnOpenFolder_Click;
            btnOpenFolder.Paint += btnOpenFolder_Paint;
            //
            // pnlStatusLine
            //
            pnlStatusLine.BackColor = Theme.Divider;
            pnlStatusLine.Dock = DockStyle.Top;
            pnlStatusLine.Name = "pnlStatusLine";
            pnlStatusLine.Size = new Size(718, 1);
            //
            // MainForm
            //
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Border;
            ClientSize = new Size(720, 252);
            Controls.Add(pnlBody);
            Controls.Add(pnlStatus);
            Controls.Add(pnlTitle);
            Font = new Font("Segoe UI", 9.75F);
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            Name = "MainForm";
            Padding = new Padding(1);
            StartPosition = FormStartPosition.CenterScreen;
            Text = "WinCap";
            pnlTitle.ResumeLayout(false);
            pnlTitle.PerformLayout();
            mnuMain.ResumeLayout(false);
            pnlBody.ResumeLayout(false);
            pnlBody.PerformLayout();
            pnlStatus.ResumeLayout(false);
            ResumeLayout(false);
        }

        private static void ConfigureTitleButton(Button b, string glyph, int x)
        {
            b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.RaisedHover;
            b.FlatAppearance.MouseDownBackColor = Theme.RaisedSelected;
            b.FlatStyle = FlatStyle.Flat;
            b.Font = new Font(Theme.IconFont, 10F);
            b.ForeColor = Theme.TextMuted;
            b.Location = new Point(x, 0);
            b.Size = new Size(44, 44);
            b.TabStop = false;
            b.Text = glyph;
            b.UseVisualStyleBackColor = false;
        }

        private static void ConfigureIconButton(Button b, string glyph, Point location, Size size, float fontSize)
        {
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.RaisedHover;
            b.FlatAppearance.MouseDownBackColor = Theme.RaisedSelected;
            b.FlatStyle = FlatStyle.Flat;
            b.Font = new Font(Theme.IconFont, fontSize);
            b.ForeColor = Theme.TextMuted;
            b.Location = location;
            b.Size = size;
            b.Text = glyph;
            b.UseVisualStyleBackColor = false;
        }

        private void ConfigureCombo(ComboBox c, string accessibleName, Point location, int width, int tabIndex, params string[] items)
        {
            c.AccessibleName = accessibleName;
            c.BackColor = Theme.Raised;
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.Font = new Font("Segoe UI", 9F);
            c.ForeColor = Theme.Text;
            c.Items.AddRange(items);
            c.Location = location;
            c.Size = new Size(width, 23);
            c.TabIndex = tabIndex;
            c.DrawItem += combo_DrawItem;
        }

        private static void ConfigureCaption(Label l, string text, int x)
        {
            l.AutoSize = true;
            l.Font = new Font("Segoe UI Semibold", 7.5F);
            l.ForeColor = Theme.TextDim;
            l.Location = new Point(x - 2, 14);
            l.Text = text;
        }

        private static void ConfigureOptionRow(Label label, ToggleSwitch toggle, string text, int y, int tabIndex)
        {
            label.AutoSize = true;
            label.Font = new Font("Segoe UI", 9.75F);
            label.ForeColor = Theme.Text;
            label.Location = new Point(316, y + 1);
            label.Text = text;
            toggle.Location = new Point(528, y);
            toggle.Size = new Size(36, 20);
            toggle.TabIndex = tabIndex;
        }

        #endregion

        private Panel pnlTitle;
        private Label lblLogo;
        private Label lblTitle;
        private Label lblUpdateAvailable;
        private SegmentedControl segMode;
        private Button btnSettings;
        private Button btnMore;
        private Button btnMinimize;
        private Button btnClose;
        private ContextMenuStrip mnuMain;
        private ToolStripMenuItem mnuFileCapture;
        private ToolStripMenuItem mnuFileOpenFolder;
        private ToolStripMenuItem mnuEditCopyLast;
        private ToolStripMenuItem mnuEditOpenLast;
        private ToolStripSeparator mnuSep1;
        private ToolStripMenuItem mnuEditHotkey;
        private ToolStripMenuItem mnuFileSettings;
        private ToolStripMenuItem mnuViewAlwaysOnTop;
        private ToolStripSeparator mnuSep2;
        private ToolStripMenuItem mnuHelpAbout;
        private ToolStripMenuItem mnuHelpUpdate;
        private ToolStripMenuItem mnuFileExit;
        private Panel pnlBody;
        private Label lblAreaCaption;
        private SegmentedControl segSelection;
        private CheckBox chkTrimMargins;
        private CheckStrip chkMonitors;
        private Label lblEffects;
        private SegmentedControl segEffects;
        private ComboBox cmbFrameRate;
        private ComboBox cmbQuality;
        private ComboBox cmbCodec;
        private Button btnEffectsSettings;
        private Panel pnlSeparatorV;
        private Label lblOptionsCaption;
        private Button btnReset;
        private Label lblPreview;
        private ToggleSwitch tglPreview;
        private Label lblClipboard;
        private ToggleSwitch tglClipboard;
        private ComboBox cmbClipboard;
        private Label lblClipboardSuffix;
        private Label lblCursor;
        private ToggleSwitch tglCursor;
        private Label lblVideoCursor;
        private ToggleSwitch tglVideoCursor;
        private Label lblMicrophone;
        private ToggleSwitch tglMicrophone;
        private Label lblSystemAudio;
        private ToggleSwitch tglSystemAudio;
        private Label lblAutoStop;
        private Button btnAutoStopOptions;
        private ToggleSwitch tglAutoStop;
        private Label lblDelay;
        private Button btnDelayOptions;
        private ToggleSwitch tglDelay;
        private Panel pnlSeparatorV2;
        private AccentButton btnCapture;
        private LinkLabel lnkHotkey;
        private Panel pnlStatus;
        private Label lblStatus;
        private Button btnOpenFolder;
        private Button btnOpenViewer;
        private Panel pnlStatusLine;
        private ToolTip toolTip;
    }
}
