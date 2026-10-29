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

    /// <summary>
    /// Výběr jedné položky ze seznamu. Šipkami se vybere položka, Enter ji potvrdí, Esc dialog zavře.
    /// Vrací vybranou položku, nebo null, když uživatel dialog zavřel bez výběru.
    /// </summary>
    public static string? VyberZeSeznamu(IWin32Window? vlastnik, string titulek, string popis, IReadOnlyList<string> polozky)
    {
        using var okno = new VyberForm(titulek, popis, polozky);
        return okno.ShowDialog(vlastnik) == DialogResult.OK ? okno.Vybrano : null;
    }

    private sealed class VyberForm : Form
    {
        private readonly ListBox _seznam;

        public string? Vybrano => _seznam.SelectedItem as string;

        public VyberForm(string titulek, string popis, IReadOnlyList<string> polozky)
        {
            Text = titulek;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(LogicalToDeviceUnits(560), LogicalToDeviceUnits(300));
            MinimumSize = new Size(LogicalToDeviceUnits(360), LogicalToDeviceUnits(220));
            Padding = new Padding(12);

            var lblPopis = new Label { Text = popis, AutoSize = true, MaximumSize = new Size(LogicalToDeviceUnits(520), 0), Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 8), TabIndex = 0 };

            _seznam = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                AccessibleName = popis,
                TabIndex = 1,
            };
            foreach (var p in polozky) _seznam.Items.Add(p);
            if (_seznam.Items.Count > 0) _seznam.SelectedIndex = 0;
            _seznam.DoubleClick += (_, _) => { if (_seznam.SelectedIndex >= 0) DialogResult = DialogResult.OK; };

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 8, 0, 0),
            };
            var zrusit = new Button { Text = "Zrušit", AutoSize = true, DialogResult = DialogResult.Cancel, Padding = new Padding(8, 4, 8, 4), TabIndex = 3 };
            var ok = new Button { Text = "Vybrat", AutoSize = true, DialogResult = DialogResult.OK, Padding = new Padding(8, 4, 8, 4), TabIndex = 2 };
            panel.Controls.Add(zrusit);
            panel.Controls.Add(ok);

            Controls.Add(_seznam);
            Controls.Add(panel);
            Controls.Add(lblPopis);
            AcceptButton = ok;
            CancelButton = zrusit;
            Shown += (_, _) => _seznam.Focus();
        }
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
