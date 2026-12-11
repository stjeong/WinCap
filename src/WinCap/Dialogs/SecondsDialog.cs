namespace WinCap.Dialogs;

/// <summary>Asks for a number of seconds (time delay, auto stop).</summary>
public sealed class SecondsDialog : DialogBase
{
    private readonly NumericUpDown _numSeconds;

    public int Seconds => (int)_numSeconds.Value;

    public SecondsDialog(string title, string label, string noteText, int seconds, int minimum, int maximum)
    {
        Text = title;
        Table.ColumnCount = 3;

        _numSeconds = new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = Math.Clamp(seconds, minimum, maximum),
            Width = 70,
            Anchor = AnchorStyles.Left,
        };
        Table.Controls.Add(MakeLabel(label), 0, 0);
        Table.Controls.Add(_numSeconds, 1, 0);
        Table.Controls.Add(MakeLabel("seconds"), 2, 0);

        var note = new Label
        {
            Text = noteText,
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 6, 0, 0),
        };
        Table.Controls.Add(note, 0, 1);
        Table.SetColumnSpan(note, 3);

        Shown += (_, _) => { _numSeconds.Focus(); _numSeconds.Select(0, _numSeconds.Text.Length); };
        FinishLayout();
    }
}
