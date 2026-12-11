using System.ComponentModel;

namespace WinCap.Controls;

/// <summary>A row of check boxes drawn in one control (any number may be checked).</summary>
[ToolboxItem(true)]
[DefaultEvent(nameof(CheckedChanged))]
public class CheckStrip : Control
{
    private string[] _items = [];
    private bool[] _checked = [];
    private int _hoverIndex = -1;
    private int _focusIndex;

    /// <summary>The user checked or unchecked an item.</summary>
    public event EventHandler? CheckedChanged;

    public CheckStrip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        ForeColor = Theme.Text;
        AccessibleRole = AccessibleRole.Grouping;
        Size = new Size(200, 24);
    }

    /// <summary>Replaces the items; does not raise <see cref="CheckedChanged"/>.</summary>
    public void SetItems(string[] items, bool[] isChecked)
    {
        _items = items;
        _checked = isChecked;
        _focusIndex = Math.Clamp(_focusIndex, 0, Math.Max(0, items.Length - 1));
        _hoverIndex = -1;
        ItemsChanged();
    }

    public bool IsChecked(int index) => index >= 0 && index < _checked.Length && _checked[index];

    private void ItemsChanged()
    {
        AccessibleDescription = string.Join(", ", _items.Select((t, i) => $"{t}: {(_checked[i] ? "checked" : "not checked")}"));
        Invalidate();
    }

    private void Toggle(int index)
    {
        if (index < 0 || index >= _items.Length) return;
        _checked[index] = !_checked[index];
        _focusIndex = index;
        ItemsChanged();
        CheckedChanged?.Invoke(this, EventArgs.Empty);
    }

    private Rectangle ItemBounds(int i)
    {
        int width = Math.Min(LogicalToDeviceUnits(48), ClientSize.Width / Math.Max(1, _items.Length));
        return new Rectangle(i * width, 0, width, ClientSize.Height);
    }

    private int HitTest(Point p)
    {
        for (int i = 0; i < _items.Length; i++)
            if (ItemBounds(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hit = HitTest(e.Location);
        if (hit != _hoverIndex) { _hoverIndex = hit; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            Toggle(HitTest(e.Location));
        }
        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left && _focusIndex > 0) { _focusIndex--; Invalidate(); }
        else if (e.KeyCode == Keys.Right && _focusIndex < _items.Length - 1) { _focusIndex++; Invalidate(); }
        else if (e.KeyCode == Keys.Space) Toggle(_focusIndex);
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnFontChanged(EventArgs e) { Invalidate(); base.OnFontChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        int box = LogicalToDeviceUnits(14);
        int gap = LogicalToDeviceUnits(5);
        using var checkFont = new Font(Theme.IconFont, box * 0.72f, GraphicsUnit.Pixel);

        for (int i = 0; i < _items.Length; i++)
        {
            Rectangle r = ItemBounds(i);
            var boxRect = new Rectangle(r.X + 1, r.Y + (r.Height - box) / 2, box, box);
            using (var fill = new SolidBrush(_checked[i] ? Theme.Accent : i == _hoverIndex ? Theme.RaisedHover : Theme.Raised))
                g.FillRectangle(fill, boxRect);
            if (_checked[i])
            {
                TextRenderer.DrawText(g, "", checkFont, boxRect, Theme.OnAccent, // CheckMark
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else
            {
                using var pen = new Pen(Theme.TextDim);
                g.DrawRectangle(pen, boxRect.X, boxRect.Y, boxRect.Width - 1, boxRect.Height - 1);
            }

            var textRect = new Rectangle(boxRect.Right + gap, r.Y, r.Right - boxRect.Right - gap, r.Height);
            TextRenderer.DrawText(g, _items[i], Font, textRect, _checked[i] ? Theme.Text : Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            if (Focused && ShowFocusCues && i == _focusIndex)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(r.X, r.Y, r.Width - gap, r.Height), Theme.TextMuted, Theme.Surface);
        }
    }
}
