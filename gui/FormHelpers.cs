namespace Podepisovac;

public static class FormHelpers
{
    public static readonly Color PopisekBarva = Color.FromArgb(64, 64, 64);

    public static TableLayoutPanel NewFieldTable()
    {
        var tbl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        return tbl;
    }

    public static void AddRow(TableLayoutPanel tbl, string labelText, Control input, Control? extraButton, string accessibleName)
    {
        var row = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lbl = new Label
        {
            Text = labelText,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 8, 0),
        };
        input.AccessibleName = accessibleName;
        input.Margin = new Padding(0, 3, 8, 3);

        tbl.Controls.Add(lbl, 0, row);
        tbl.Controls.Add(input, 1, row);
        if (extraButton != null)
        {
            extraButton.Margin = new Padding(0, 3, 0, 3);
            tbl.Controls.Add(extraButton, 2, row);
        }
    }
}
