namespace Podepisovac;

public class VerifyForm : Form
{
    private readonly TextBox _txtSoubor = new() { ReadOnly = true, Dock = DockStyle.Fill, AccessibleName = "Soubor k ověření" };
    private readonly TextBox _txtVysledek = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        Height = 260,
        AccessibleName = "Podrobný výsledek ověření",
    };

    private readonly ComboBox _cmbRezim = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Dock = DockStyle.Fill,
        AccessibleName = "Komu se při ověření věří",
        AccessibleDescription = "Určuje, podle čeho se posuzuje důvěryhodnost certifikátů podpisu",
    };

    private Button _btnKopirovat = null!;
    private Button _btnZavrit = null!;
    private bool _probihaOperace;

    public VerifyForm()
    {
        Napoveda.PripojF1(this);
        Text = "Ověřit podpis";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        Padding = new Padding(16);
        ClientSize = new Size(560, 420);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var fileRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblSoubor = new Label { Text = "Soubor k ověření:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 0) };
        _txtSoubor.Margin = new Padding(0, 3, 8, 3);
        var btnVybrat = new Button { Text = "Vybrat...", AutoSize = true, AccessibleDescription = "Vybere PDF soubor, jehož podpis se má ověřit" };
        btnVybrat.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "PDF soubory (*.pdf)|*.pdf", Title = "Vyber podepsaný PDF soubor" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                _txtSoubor.Text = dlg.FileName;
        };

        fileRow.Controls.Add(lblSoubor, 0, 0);
        fileRow.Controls.Add(_txtSoubor, 1, 0);
        fileRow.Controls.Add(btnVybrat, 2, 0);

        var overitPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 12, 0, 0),
        };
        var btnOverit = new Button { Text = "&Ověřit", AutoSize = true, Padding = new Padding(8, 4, 8, 4) };
        btnOverit.Click += BtnOverit_Click;
        overitPanel.Controls.Add(btnOverit);

        var lblVysledek = new Label { Text = "Podrobný výsledek:", AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

        var spodniPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 12, 0, 0),
        };
        _btnZavrit = new Button { Text = "Zavřít", AutoSize = true, DialogResult = DialogResult.Cancel };
        _btnKopirovat = new Button { Text = "Zkopírovat výsledek", AutoSize = true, Margin = new Padding(0, 0, 8, 0) };
        _btnKopirovat.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(_txtVysledek.Text))
            {
                Oznameni.Oznamit(_btnKopirovat, "Není co kopírovat, výsledek je zatím prázdný.");
                return;
            }
            try
            {
                Clipboard.SetText(_txtVysledek.Text);
                Oznameni.Oznamit(_btnKopirovat, "Výsledek zkopírován do schránky.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Kopírování do schránky se nezdařilo: {ex.Message}",
                    "Chyba schránky", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        spodniPanel.Controls.Add(_btnKopirovat);
        spodniPanel.Controls.Add(_btnZavrit);

        _cmbRezim.Items.Add("PostSignum a certifikáty Windows (funguje bez internetu)");
        _cmbRezim.Items.Add("Důvěryhodný seznam ČR (potřebuje internet)");
        _cmbRezim.Items.Add("Důvěryhodné seznamy celé EU (potřebuje internet, pomalejší)");
        _cmbRezim.SelectedIndex = 0;
        _cmbRezim.DropDownWidth = 460;
        var lblRezim = new Label { Text = "Komu věřit:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 0) };
        var rezimRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 8, 0, 0) };
        rezimRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        rezimRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rezimRow.Controls.Add(lblRezim, 0, 0);
        rezimRow.Controls.Add(_cmbRezim, 1, 0);

        root.Controls.Add(fileRow, 0, 0);
        root.Controls.Add(rezimRow, 0, 1);
        root.Controls.Add(overitPanel, 0, 2);
        root.Controls.Add(lblVysledek, 0, 3);
        root.Controls.Add(_txtVysledek, 0, 4);
        root.Controls.Add(spodniPanel, 0, 5);

        Controls.Add(root);
        AcceptButton = btnOverit;
        CancelButton = _btnZavrit;
        FormClosing += (_, e) =>
        {
            if (!_probihaOperace) return;
            e.Cancel = true;
            Oznameni.Oznamit(_btnZavrit, "Počkej prosím, ještě to pracuje.");
        };
    }

    private async void BtnOverit_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtSoubor.Text) || !File.Exists(_txtSoubor.Text))
        {
            MessageBox.Show(this, "Vyber prosím PDF soubor, který existuje.", "Chybí soubor",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var btn = (Button)sender!;
        btn.Enabled = false;
        _probihaOperace = true;
        var puvodniText = btn.Text;
        btn.Text = "Ověřuji...";
        Oznameni.Oznamit(btn, "Ověřuji podpis, chvíli to potrvá.");
        UseWaitCursor = true;
        _txtVysledek.Text = "";
        try
        {
            await PostSignumCa.EnsureCertsAsync();

            var rezim = (RezimDuvery)Math.Max(0, _cmbRezim.SelectedIndex);
            var vysledek = await PyHankoRunner.ValidateAsync(_txtSoubor.Text, rezim);
            _txtVysledek.Text = string.IsNullOrWhiteSpace(vysledek.StdOut) ? vysledek.StdErr : vysledek.StdOut;
            if (rezim != RezimDuvery.PostSignum)
            {
                var potize = string.Join(Environment.NewLine, vysledek.StdErr
                    .Split('\n')
                    .Select(r => r.TrimEnd('\r'))
                    .Where(r => r.StartsWith("Failed to", StringComparison.Ordinal) || r.StartsWith("Cannot process", StringComparison.Ordinal)));
                if (!string.IsNullOrWhiteSpace(potize) && !string.IsNullOrWhiteSpace(vysledek.StdOut))
                    _txtVysledek.Text += Environment.NewLine + Environment.NewLine + "Poznámky k načtení seznamů:" + Environment.NewLine + potize;
            }

            var pocetPolí = System.Text.RegularExpressions.Regex.Matches(vysledek.StdOut, @"^Field \d+:", System.Text.RegularExpressions.RegexOptions.Multiline).Count;
            var kolikSlov = pocetPolí > 1 ? $" (nalezeno podpisů: {pocetPolí})" : "";

            if (vysledek.Success)
            {
                MessageBox.Show(this,
                    $"Všechny podpisy v dokumentu jsou platné (VALID){kolikSlov}. Podrobnosti najdeš v okně dole.",
                    "Podpis je platný", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this,
                    $"Aspoň jeden podpis v dokumentu NENÍ platný, nebo ověření selhalo{kolikSlov}. Podrobnosti najdeš v okně dole.",
                    "Podpis není platný", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            btn.Text = puvodniText;
            btn.Enabled = true;
            _probihaOperace = false;
            btn.Focus();
        }
    }
}
