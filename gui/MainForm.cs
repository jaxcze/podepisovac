namespace Podepisovac;

public class MainForm : Form
{
    private readonly TextBox _txtCtecka = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TextBox _txtKarta = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TextBox _txtCert = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TextBox _txtLib = new() { Dock = DockStyle.Fill, Text = Settings.CurrentPkcs11Lib };
    private Button _btnZjistit = null!;

    public MainForm()
    {
        Text = "Podepisování PDF – eObčanka";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(420, 0);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(BuildAkceGroup(out var btnPodepsat), 0, 0);
        root.Controls.Add(BuildCteckaGroup(), 0, 1);

        var obsah = new Panel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(16) };
        obsah.Controls.Add(root);
        Controls.Add(obsah);
        Controls.Add(BuildMenu());
        AcceptButton = btnPodepsat;
        Napoveda.PripojF1(this);
        Shown += async (_, _) =>
        {
            await ZjistitCtecku();
            await PoStartuAsync();
        };
    }

    /// <summary>
    /// Po spuštění: výsledek aktualizace, kterou spustila předchozí instance, a případná kontrola nové verze.
    /// Běží až po zjištění čtečky, aby okno nepřebíralo fokus uprostřed práce.
    /// </summary>
    private async Task PoStartuAsync()
    {
        Aktualizace.UklidDocasnych();
        var args = Environment.GetCommandLineArgs();
        var i = Array.FindIndex(args, a => a is "--aktualizovano" or "--aktualizace-selhala");
        if (i >= 0 && i + 1 < args.Length)
        {
            if (args[i] == "--aktualizovano")
                Dialogy.Informace(this, "Aktualizace dokončena",
                    $"Podepisovač byl aktualizován na verzi {args[i + 1]}.");
            else
                Dialogy.Informace(this, "Aktualizace se nepovedla",
                    "Nové soubory se nepodařilo zkopírovat do složky s programem, spustila se proto původní verze. "
                    + $"Podrobnosti jsou v souboru {args[i + 1]}. Novou verzi lze stáhnout i ručně na stránce releasu.");
            return;
        }
        if (UzivatelskeNastaveni.KontrolovatAktualizacePriSpusteni)
            await AktualizaceUi.KontrolaAsync(this, tichy: true);
    }

    private void OtevritPodepsani(bool pripravaPoli = false)
    {
        using var f = new SignForm(pripravaPoli);
        f.ShowDialog(this);
    }

    private void OtevritOvereni()
    {
        using var f = new VerifyForm();
        f.ShowDialog(this);
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { Dock = DockStyle.Top, AccessibleName = "Hlavní nabídka" };

        ToolStripMenuItem Polozka(string text, Keys zkratka, Action akce)
        {
            var p = new ToolStripMenuItem(text) { ShortcutKeys = zkratka };
            p.Click += (_, _) => akce();
            return p;
        }

        var soubor = new ToolStripMenuItem("&Soubor");
        soubor.DropDownItems.Add(Polozka("&Podepsat PDF...", Keys.Control | Keys.P, () => OtevritPodepsani()));
        soubor.DropDownItems.Add(Polozka("Př&ipravit podpisová pole...", Keys.Control | Keys.R, () => OtevritPodepsani(true)));
        soubor.DropDownItems.Add(Polozka("&Ověřit podpis...", Keys.Control | Keys.O, OtevritOvereni));
        soubor.DropDownItems.Add(new ToolStripSeparator());
        soubor.DropDownItems.Add(new ToolStripMenuItem("&Konec", null, (_, _) => Close()) { ShortcutKeyDisplayString = "Alt+F4" });

        var nastroje = new ToolStripMenuItem("&Nástroje");
        nastroje.DropDownItems.Add(Polozka("&Zjistit čtečku a kartu znovu", Keys.F5, () => _ = ZjistitCtecku()));
        nastroje.DropDownItems.Add(Polozka("Otevřít složku s &protokolem chyb", Keys.None, Napoveda.OtevritSlozkuProtokolu));
        var kontrola = new ToolStripMenuItem("&Kontrolovat novou verzi při spuštění")
        {
            CheckOnClick = true,
            Checked = UzivatelskeNastaveni.KontrolovatAktualizacePriSpusteni,
        };
        kontrola.Click += (_, _) =>
        {
            UzivatelskeNastaveni.KontrolovatAktualizacePriSpusteni = kontrola.Checked;
            Oznameni.Oznamit(this, kontrola.Checked
                ? "Kontrola nové verze při spuštění je zapnutá."
                : "Kontrola nové verze při spuštění je vypnutá.");
        };
        nastroje.DropDownItems.Add(kontrola);

        var napoveda = new ToolStripMenuItem("N&ápověda");
        napoveda.DropDownItems.Add(Polozka("&Nápověda", Keys.F1, () => Napoveda.Otevrit(this)));
        napoveda.DropDownItems.Add(Polozka("&Zkontrolovat novou verzi...", Keys.None, () => _ = AktualizaceUi.KontrolaAsync(this, tichy: false)));
        napoveda.DropDownItems.Add(Polozka("Zkopírovat &informace pro podporu", Keys.None, () => _ = ZkopirovatInformace()));
        napoveda.DropDownItems.Add(Polozka("&Kontaktovat autora...", Keys.None, () => Napoveda.OtevritKontakt(this)));
        napoveda.DropDownItems.Add(Polozka("&O aplikaci", Keys.None, () => _ = Napoveda.OAplikaciAsync(this)));

        menu.Items.Add(soubor);
        menu.Items.Add(nastroje);
        menu.Items.Add(napoveda);
        MainMenuStrip = menu;
        return menu;
    }

    private async Task ZkopirovatInformace()
    {
        try
        {
            Clipboard.SetText(await Napoveda.SestavitInformaceAsync());
            MessageBox.Show(this, "Informace pro podporu jsou zkopírované ve schránce, stačí je vložit (Ctrl+V).",
                "Zkopírováno", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Do schránky se nepodařilo zkopírovat: " + ex.Message, "Kopírování",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private GroupBox BuildCteckaGroup()
    {
        var grp = new GroupBox
        {
            Text = "Aktivní čtečka a karta",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(8),
            Margin = new Padding(0, 0, 0, 12),
        };

        var tbl = FormHelpers.NewFieldTable();
        FormHelpers.AddRow(tbl, "Čtečka:", _txtCtecka, null, "Aktivní čtečka");
        FormHelpers.AddRow(tbl, "Karta:", _txtKarta, null, "Aktivní karta");
        FormHelpers.AddRow(tbl, "Certifikát:", _txtCert, null, "Nalezený certifikát");

        var btnVybratLib = new Button { Text = "Vybrat soubor...", AutoSize = true, AccessibleDescription = "Vybere jinou PKCS#11 knihovnu" };
        btnVybratLib.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Knihovny (*.dll)|*.dll|Všechny soubory (*.*)|*.*", Title = "Vyber PKCS#11 knihovnu" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                _txtLib.Text = dlg.FileName;
        };
        FormHelpers.AddRow(tbl, "PKCS#11 knihovna:", _txtLib, btnVybratLib, "Cesta k PKCS#11 knihovně");

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 6, 0, 0),
        };
        _btnZjistit = new Button { Text = "Zjistit znovu", AutoSize = true, AccessibleDescription = "Znovu vyhledá čtečku, kartu a certifikát" };
        _btnZjistit.Click += async (_, _) => await ZjistitCtecku();
        panel.Controls.Add(_btnZjistit);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
        root.Controls.Add(tbl);
        root.Controls.Add(panel);

        grp.Controls.Add(root);
        return grp;
    }

    private async Task ZjistitCtecku()
    {
        _btnZjistit.Enabled = false;
        var puvodniText = _btnZjistit.Text;
        _btnZjistit.Text = "Zjišťuji...";
        Oznameni.Oznamit(_btnZjistit, "Zjišťuji aktivní čtečku a kartu, chvíli to potrvá.");
        try
        {
            var vysledek = await PyHankoRunner.ListCertLabelsAsync(_txtLib.Text.Trim());
            var info = PyHankoRunner.ParseDeviceInfo(vysledek.StdOut);

            _txtCtecka.Text = string.IsNullOrEmpty(info.Reader) ? "(nenalezena)" : info.Reader;
            _txtKarta.Text = string.IsNullOrEmpty(info.Token) ? "(nenalezena)" : info.Token;

            var poznamkaProsle = info.ProslyCerts.Count == 0
                ? ""
                : $" Prošlé certifikáty ({info.ProslyCerts.Count}) se nenabízejí.";

            if (info.CertLabels.Count == 1)
            {
                _txtCert.Text = info.CertLabels[0];
                Settings.CurrentPkcs11Lib = _txtLib.Text.Trim();
                Settings.CurrentCertLabel = info.CertLabels[0];
                Oznameni.Oznamit(_txtCert, $"Nalezena čtečka, karta i certifikát: {info.CertLabels[0]}.{poznamkaProsle}");
            }
            else if (info.CertLabels.Count > 1)
            {
                _txtCert.Text = "(nalezeno víc — vyber v dialogu Podepsat)";
                Oznameni.Oznamit(_txtCert, "Na kartě je víc platných certifikátů, vyber konkrétní v dialogu Podepsat." + poznamkaProsle);
            }
            else if (info.ProslyCerts.Count > 0)
            {
                _txtCert.Text = "(na kartě jsou jen prošlé certifikáty: " + info.PopisProslych + ")";
                Oznameni.Oznamit(_txtCert, "Na kartě jsou jen prošlé certifikáty, je potřeba obnovit certifikát.");
            }
            else
            {
                _txtCert.Text = string.IsNullOrWhiteSpace(vysledek.StdErr) ? "(nenalezen)" : vysledek.StdErr;
                Oznameni.Oznamit(_txtCert, "Certifikát se nepodařilo najít.");
            }
        }
        catch (Exception ex)
        {
            _txtCtecka.Text = "(chyba)";
            _txtKarta.Text = "(chyba)";
            _txtCert.Text = ex.Message;
            Oznameni.Oznamit(_txtCert, "Zjišťování čtečky selhalo.");
        }
        finally
        {
            _btnZjistit.Text = puvodniText;
            _btnZjistit.Enabled = true;
        }
    }

    private GroupBox BuildAkceGroup(out Button btnPodepsat)
    {
        var skupina = new GroupBox
        {
            Text = "Vyber, co chceš udělat",
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8),
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        btnPodepsat = new Button
        {
            Text = "&Podepsat PDF...",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 8),
            Padding = new Padding(8),
            AccessibleDescription =
                "Otevře dialog pro podepsání PDF dokumentu kvalifikovaným podpisem přes eObčanku",
        };
        var btnPodepsatRef = btnPodepsat;
        btnPodepsatRef.Click += (_, _) => OtevritPodepsani();

        var btnPriprava = new Button
        {
            Text = "Př&ipravit podpisová pole...",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 8),
            Padding = new Padding(8),
            AccessibleDescription =
                "Otevře dialog pro přidání prázdných podpisových polí do PDF dokumentu, do kterých pak podepíšou ostatní",
        };
        btnPriprava.Click += (_, _) => OtevritPodepsani(true);

        var btnOverit = new Button
        {
            Text = "&Ověřit podpis...",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            AccessibleDescription =
                "Otevře dialog pro ověření elektronického podpisu v PDF souboru",
        };
        btnOverit.Click += (_, _) => OtevritOvereni();

        layout.Controls.Add(btnPodepsatRef, 0, 0);
        layout.Controls.Add(btnPriprava, 0, 1);
        layout.Controls.Add(btnOverit, 0, 2);

        skupina.Controls.Add(layout);
        return skupina;
    }
}
