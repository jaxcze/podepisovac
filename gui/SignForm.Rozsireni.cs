namespace Podepisovac;

public partial class SignForm
{
    private readonly Label _lblVybranaPoloha = new()
    {
        AutoSize = true,
        MaximumSize = new Size(420, 0),
        ForeColor = FormHelpers.PopisekBarva,
        Margin = new Padding(0, 6, 0, 0),
    };
    private FlowLayoutPanel _pnlNahled = null!;
    private Button _btnNahled = null!;
    private VyberPolohy? _vyberPolohy;

    private GroupBox? _grpVzhled;
    private readonly CheckBox _chkJmeno = new() { Text = "&Jméno podepisujícího (z certifikátu)", AutoSize = true, Checked = true };
    private readonly CheckBox _chkDatum = new() { Text = "Datum a čas &podpisu", AutoSize = true, Checked = true };
    private readonly CheckBox _chkDuvod = new() { Text = "&Důvod podpisu (z pole na kartě Podpis)", AutoSize = true, Checked = true };
    private readonly CheckBox _chkMisto = new() { Text = "&Místo podpisu (z pole na kartě Podpis)", AutoSize = true, Checked = true };
    private readonly TextBox _txtVlastniText = new() { Dock = DockStyle.Fill };
    private readonly NumericUpDown _numPismo = new() { Minimum = 6, Maximum = 24, Value = 9, Width = 70, Anchor = AnchorStyles.Left };
    private readonly TextBox _txtObrazek = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TextBox _txtNahledRazitka = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        Height = 100,
        AccessibleName = "Náhled textu razítka",
    };
    private readonly Label _lblVzhledInfo = new()
    {
        AutoSize = true,
        MaximumSize = new Size(600, 0),
        ForeColor = FormHelpers.PopisekBarva,
        Margin = new Padding(0, 6, 0, 0),
    };

    private readonly ComboBox _cmbPlatnost = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox _cmbServerRazitek = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox _txtAdresaRazitka = new() { Dock = DockStyle.Fill };
    private readonly Label _lblPlatnostInfo = new()
    {
        AutoSize = true,
        MaximumSize = new Size(600, 0),
        ForeColor = FormHelpers.PopisekBarva,
        Margin = new Padding(0, 6, 0, 0),
    };
    private TableLayoutPanel _tblPlatnost = null!;

    private GroupBox BuildAppearanceGroup()
    {
        var grp = new GroupBox
        {
            Text = "Vzhled a obsah razítka na stránce",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(8),
        };
        _grpVzhled = grp;

        var tbl = FormHelpers.NewFieldTable();

        var lblCo = new Label { Text = "Co má razítko obsahovat:", AutoSize = true, Margin = new Padding(0, 6, 0, 2) };
        tbl.SetColumnSpan(lblCo, 3);
        var radekCo = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(lblCo, 0, radekCo);

        foreach (var chk in new[] { _chkJmeno, _chkDatum, _chkDuvod, _chkMisto })
        {
            chk.Margin = new Padding(12, 2, 0, 2);
            tbl.SetColumnSpan(chk, 3);
            var r = tbl.RowCount;
            tbl.RowCount++;
            tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tbl.Controls.Add(chk, 0, r);
            chk.CheckedChanged += (_, _) => AktualizovatNahledTextu();
        }

        FormHelpers.AddRow(tbl, "Vlastní text (nepovinné):", _txtVlastniText, null, "Vlastní text, který se přidá na razítko");
        _txtVlastniText.TextChanged += (_, _) => AktualizovatNahledTextu();

        FormHelpers.AddRow(tbl, "Velikost písma:", _numPismo, null, "Velikost písma na razítku v bodech");
        _numPismo.ValueChanged += (_, _) => AktualizovatNahledTextu();

        var btnObrazek = new Button { Text = "Vybrat...", AutoSize = true, AccessibleDescription = "Vybere obrázek, který se zobrazí na pozadí razítka" };
        btnObrazek.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Filter = "Obrázky (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
                Title = "Vyber obrázek na pozadí razítka",
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _txtObrazek.Text = dlg.FileName;
                Oznameni.Oznamit(_txtObrazek, $"Obrázek na pozadí: {Path.GetFileName(dlg.FileName)}");
            }
        };
        FormHelpers.AddRow(tbl, "Obrázek na pozadí:", _txtObrazek, btnObrazek, "Obrázek na pozadí razítka");

        var btnOdebrat = new Button { Text = "Odebrat obrázek", AutoSize = true, AccessibleDescription = "Odebere obrázek na pozadí razítka" };
        btnOdebrat.Click += (_, _) =>
        {
            _txtObrazek.Text = "";
            Oznameni.Oznamit(btnOdebrat, "Obrázek na pozadí odebrán.");
        };
        var radekOdebrat = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(btnOdebrat, 1, radekOdebrat);

        var lblNahled = new Label { Text = "Takhle bude vypadat text razítka:", AutoSize = true, Margin = new Padding(0, 10, 0, 2) };
        tbl.SetColumnSpan(lblNahled, 3);
        var radekNahled = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(lblNahled, 0, radekNahled);

        tbl.SetColumnSpan(_txtNahledRazitka, 3);
        var radekTextu = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(_txtNahledRazitka, 0, radekTextu);

        _txtDuvod.TextChanged += (_, _) => AktualizovatNahledTextu();
        _txtMisto.TextChanged += (_, _) => AktualizovatNahledTextu();

        grp.Controls.Add(tbl);
        AktualizovatNahledTextu();
        AktualizovatViditelnostVzhledu();
        return grp;
    }

    private NastaveniVzhledu ZiskatVzhled() => new()
    {
        Jmeno = _chkJmeno.Checked,
        Datum = _chkDatum.Checked,
        Duvod = _chkDuvod.Checked,
        Misto = _chkMisto.Checked,
        VlastniText = _txtVlastniText.Text,
        VelikostPisma = (int)_numPismo.Value,
        ObrazekPozadi = string.IsNullOrWhiteSpace(_txtObrazek.Text) ? null : _txtObrazek.Text,
    };

    private void AktualizovatNahledTextu()
    {
        var navrh = VzhledRazitka.Sestavit(ZiskatVzhled(), _txtDuvod.Text, _txtMisto.Text, null);
        _txtNahledRazitka.Text = string.Join(Environment.NewLine, navrh.Radky.Select(r =>
            r.Replace("%(signer)s", "‹jméno z certifikátu›")
             .Replace("%(ts)s", "‹datum a čas podpisu›")
             .Replace("%%", "%")));
    }

    private void AktualizovatViditelnostVzhledu()
    {
        if (_grpVzhled == null) return;

        var viditelny = (_cmbUmisteni.SelectedItem as UmisteniPolozka)?.Viditelne ?? false;
        _grpVzhled.Enabled = viditelny;

        var text = viditelny
            ? "Vzhled se použije u viditelného podpisu. Delší text se sám zalomí, velikost razítka se přizpůsobí. "
                + "Poznámka: u již existujícího pole v dokumentu je velikost daná polem."
            : "Vybrané umístění je neviditelný podpis, vzhled razítka se nepoužije. Umístění změníš na kartě Podpis.";
        if (VzhledRazitka.NajitPismo() == null)
            text += " Upozornění: v systému se nenašlo vhodné písmo, jména s háčky a čárkami se nemusí zobrazit správně.";
        _lblVzhledInfo.Text = text;
    }

    private GroupBox BuildValidityGroup()
    {
        var grp = new GroupBox
        {
            Text = "Časové razítko a dlouhodobá platnost",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(8),
        };

        var tbl = FormHelpers.NewFieldTable();

        foreach (var (_, popis) in PlatnostPodpisu.Urovne)
            _cmbPlatnost.Items.Add(popis);
        _cmbPlatnost.SelectedIndex = 0;
        FormHelpers.AddRow(tbl, "Platnost podpisu:", _cmbPlatnost, null, "Úroveň platnosti podpisu");
        tbl.SetColumnSpan(_cmbPlatnost, 2);
        _cmbPlatnost.DropDownWidth = 460;
        _cmbPlatnost.SelectedIndexChanged += (_, _) => AktualizovatPlatnost();

        _tblPlatnost = FormHelpers.NewFieldTable();
        _cmbServerRazitek.Items.Add("DigiCert (bezplatný, nekvalifikovaný)");
        _cmbServerRazitek.Items.Add("Vlastní adresa serveru...");
        _cmbServerRazitek.SelectedIndex = 0;
        _cmbServerRazitek.SelectedIndexChanged += (_, _) => AktualizovatPlatnost();
        FormHelpers.AddRow(_tblPlatnost, "Server časových razítek:", _cmbServerRazitek, null, "Server časových razítek");
        FormHelpers.AddRow(_tblPlatnost, "Adresa serveru:", _txtAdresaRazitka, null, "Adresa serveru časových razítek, například http://tsa.example.cz");

        var radekServer = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.SetColumnSpan(_tblPlatnost, 3);
        tbl.Controls.Add(_tblPlatnost, 0, radekServer);

        tbl.SetColumnSpan(_lblPlatnostInfo, 3);
        var radekInfo = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(_lblPlatnostInfo, 0, radekInfo);

        grp.Controls.Add(tbl);
        AktualizovatPlatnost();
        return grp;
    }

    private void AktualizovatPlatnost()
    {
        var uroven = PlatnostPodpisu.Urovne[Math.Max(0, _cmbPlatnost.SelectedIndex)].Uroven;
        var zapnuto = uroven != UrovenPlatnosti.Zakladni;
        _tblPlatnost.Enabled = zapnuto;
        _txtAdresaRazitka.Enabled = zapnuto && _cmbServerRazitek.SelectedIndex == 1;

        _lblPlatnostInfo.Text = uroven switch
        {
            UrovenPlatnosti.Zakladni =>
                "Podpis bez časového razítka a bez vložených informací o platnosti certifikátu. Funguje bez internetu.",
            UrovenPlatnosti.CasoveRazitko =>
                "Časové razítko dokládá, kdy byl dokument podepsán. Na server se posílá jen otisk dokumentu, ne dokument samotný. "
                + "Vyžaduje internet. Kvalifikované razítko je obvykle placená služba, bezplatné servery jsou nekvalifikované.",
            UrovenPlatnosti.DlouhodobaPlatnost =>
                "Kromě časového razítka se do podpisu vloží informace o platnosti certifikátů, takže půjde ověřit i po vypršení certifikátu. "
                + "Při podepisování se stahují data z internetu (i z PostSignum). Na server razítek se posílá jen otisk dokumentu.",
            _ =>
                "Jako dlouhodobá platnost, navíc se přidá druhé časové razítko na celý dokument, které jde časem obnovovat. "
                + "Nejlepší pro dokumenty, které se mají uchovat na dlouho. Vyžaduje internet.",
        };
    }

    private NastaveniPlatnosti? ZiskatPlatnost()
    {
        var uroven = PlatnostPodpisu.Urovne[Math.Max(0, _cmbPlatnost.SelectedIndex)].Uroven;
        if (uroven == UrovenPlatnosti.Zakladni)
            return new NastaveniPlatnosti { Uroven = uroven };

        string adresa;
        if (_cmbServerRazitek.SelectedIndex == 1)
        {
            adresa = _txtAdresaRazitka.Text.Trim();
            if (!Uri.TryCreate(adresa, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                MessageBox.Show(this,
                    "Zadej adresu serveru časových razítek ve tvaru http://... nebo https://... (karta Časové razítko a platnost).",
                    "Chybná adresa serveru", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }
        else
        {
            adresa = PlatnostPodpisu.AdresaDigiCert;
        }

        return new NastaveniPlatnosti { Uroven = uroven, AdresaRazitka = adresa };
    }

    private void BtnNahled_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtVstup.Text) || !File.Exists(_txtVstup.Text))
        {
            MessageBox.Show(this, "Nejdřív vyber vstupní PDF soubor.", "Chybí vstupní soubor",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var navrh = VzhledRazitka.Sestavit(ZiskatVzhled(), _txtDuvod.Text, _txtMisto.Text, null);
        using var okno = new NahledStranyForm(_txtVstup.Text, navrh.Sirka, navrh.Vyska, int.MaxValue, _vyberPolohy);
        if (okno.ShowDialog(this) == DialogResult.OK && okno.Vysledek != null)
        {
            _vyberPolohy = okno.Vysledek;
            var text = $"Vybráno: {_vyberPolohy.Popis}.";
            _lblVybranaPoloha.Text = text;
            Oznameni.Oznamit(_btnNahled, text);
        }
    }
}
