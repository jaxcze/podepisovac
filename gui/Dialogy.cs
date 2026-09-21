namespace Podepisovac;

/// <summary>
/// Dialog s delším textem, který si odečítač může projít kurzorem po řádcích.
/// Běžné okno se zprávou (MessageBox) čte celý text najednou v jednom bloku.
/// </summary>
public static class Dialogy
{
    public static DialogResult Dotaz(
        IWin32Window? vlastnik, string titulek, string text,
        (string Popisek, DialogResult Vysledek)[] tlacitka, int vychozi = 0)
    {
        using var okno = new DotazForm(titulek, text, tlacitka, vychozi);
        return okno.ShowDialog(vlastnik);
    }

    public static void Informace(IWin32Window? vlastnik, string titulek, string text)
    {
        Dotaz(vlastnik, titulek, text, new[] { ("Zavřít", DialogResult.OK) });
    }

    private sealed class DotazForm : Form
    {
        public DotazForm(string titulek, string text, (string Popisek, DialogResult Vysledek)[] tlacitka, int vychozi)
        {
            Text = titulek;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;

            var pocetRadku = text.Split('\n').Length;
            var vyska = Math.Clamp(pocetRadku * 22 + 60, 150, 380);
            ClientSize = new Size(LogicalToDeviceUnits(560), LogicalToDeviceUnits(vyska + 60));
            MinimumSize = new Size(LogicalToDeviceUnits(360), LogicalToDeviceUnits(220));

            var pole = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"),
                AccessibleName = titulek,
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.WindowText,
                Font = new Font(SystemFonts.MessageBoxFont!.FontFamily, 11f),
                TabIndex = 0,
            };

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8),
            };

            Button? vychoziTlacitko = null;
            Button? zrusitTlacitko = null;
            for (var i = tlacitka.Length - 1; i >= 0; i--)
            {
                var t = tlacitka[i];
                var tlacitko = new Button
                {
                    Text = t.Popisek,
                    AutoSize = true,
                    DialogResult = t.Vysledek,
                    Padding = new Padding(8, 4, 8, 4),
                    TabIndex = i + 1,
                };
                panel.Controls.Add(tlacitko);
                if (i == vychozi) vychoziTlacitko = tlacitko;
                if (t.Vysledek == DialogResult.Cancel || (t.Vysledek == DialogResult.No && zrusitTlacitko == null))
                    zrusitTlacitko = tlacitko;
            }

            Controls.Add(pole);
            Controls.Add(panel);
            AcceptButton = vychoziTlacitko;
            CancelButton = zrusitTlacitko ?? vychoziTlacitko;
            Shown += (_, _) =>
            {
                pole.Select(0, 0);
                pole.Focus();
            };
        }
    }
}
