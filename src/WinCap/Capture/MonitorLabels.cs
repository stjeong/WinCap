using WinCap.Controls;
using WinCap.Native;
using WinCap.Recording;

namespace WinCap.Capture;

/// <summary>Shows a large number on every monitor for a few seconds, so the user can tell them apart.</summary>
internal sealed class MonitorLabels : IDisposable
{
    private const int VisibleMs = 4000;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = VisibleMs };
    private readonly List<LabelForm> _labels = [];

    public MonitorLabels()
    {
        _timer.Tick += (_, _) => Hide();
    }

    /// <summary>Shows the numbers, or updates them and restarts the timer. Chosen monitors are highlighted.</summary>
    public void Show(IReadOnlyList<MonitorInfo> monitors, Func<MonitorInfo, bool> isChosen)
    {
        if (!_labels.Select(l => l.Monitor).SequenceEqual(monitors))
        {
            Hide();
            foreach (var monitor in monitors)
            {
                var label = new LabelForm(monitor) { Chosen = isChosen(monitor) };
                _labels.Add(label);
                label.Show();
            }
        }
        foreach (var label in _labels)
            label.Chosen = isChosen(label.Monitor);

        _timer.Stop();
        _timer.Start();
    }

    public void Hide()
    {
        _timer.Stop();
        foreach (var label in _labels) label.Dispose();
        _labels.Clear();
    }

    public void Dispose()
    {
        Hide();
        _timer.Dispose();
    }

    /// <summary>Number in the lower left corner of a monitor: click-through, never activated, not captured.</summary>
    private sealed class LabelForm : Form
    {
        private const int LogicalSize = 150;
        private const int LogicalMargin = 40;

        private readonly Rectangle _bounds;
        private readonly int _dpi;
        private bool _chosen;

        public LabelForm(MonitorInfo monitor)
        {
            Monitor = monitor;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Theme.OverlayBack;
            Opacity = 0.92; // layered, so WS_EX_TRANSPARENT makes it click-through

            _dpi = ScreenCapture.GetDpiForArea(monitor.Bounds);
            int size = Scale(LogicalSize), margin = Scale(LogicalMargin);
            _bounds = new Rectangle(monitor.Bounds.Left + margin, monitor.Bounds.Bottom - margin * 2 - size, size, size);
            Bounds = _bounds;
        }

        public MonitorInfo Monitor { get; }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Chosen
        {
            get => _chosen;
            set
            {
                if (_chosen == value) return;
                _chosen = value;
                Invalidate();
            }
        }

        private int Scale(int logical) => logical * _dpi / 96;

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
            NativeMethods.TrySetRoundedCorners(Handle);
            RecordingToolbar.ExcludeFromCapture(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                // Already sized for this monitor: ignore the suggested (rescaled) bounds.
                Bounds = _bounds;
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color color = _chosen ? Theme.OverlayAccent : Theme.OverlayMuted;
            int line = Scale(4);
            using (var pen = new Pen(color, line))
                e.Graphics.DrawRectangle(pen, line / 2, line / 2, Width - line, Height - line);
            using var font = new Font("Segoe UI Semibold", Scale(92), GraphicsUnit.Pixel);
            TextRenderer.DrawText(e.Graphics, Monitor.Number.ToString(), font, ClientRectangle, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
