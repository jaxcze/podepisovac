namespace Podepisovac;

public partial class SignForm : Form
{
    private readonly TextBox _txtVstup = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TextBox _txtVystup = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TextBox _txtDuvod = new() { Dock = DockStyle.Fill };
    private readonly TextBox _txtMisto = new() { Dock = DockStyle.Fill };
    private readonly TextBox _txtPin = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly TextBox _txtLib = new() { Dock = DockStyle.Fill, Text = Settings.CurrentPkcs11Lib };
    private readonly TextBox _txtCertLabel = new() { Dock = DockStyle.Fill, Text = Settings.CurrentCertLabel ?? "" };

    private readonly RadioButton _rbKvalifikovany = new() { Text = "&Kvalifikovaný podpis (eObčanka)", AutoSize = true, Checked = true };
    private readonly RadioButton _rbZaruceny = new() { Text = "&Zaručený podpis (.p12 soubor)", AutoSize = true };
    private readonly TextBox _txtP12Soubor = new() { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly TextBox _txtP12Heslo = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };

    private readonly ComboBox _cmbUmisteni = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly Label _lblUmisteniInfo = new()
    {
        AutoSize = true,
        MaximumSize = new Size(420, 0),
        ForeColor = FormHelpers.PopisekBarva,
        Margin = new Padding(0, 6, 0, 0),
    };
    private readonly NumericUpDown _numStrana = new() { Minimum = 1, Maximum = 9999, Value = 1, Width = 80, Anchor = AnchorStyles.Left };
    private readonly ComboBox _cmbSvisle = new() { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left, Width = 160 };
    private readonly ComboBox _cmbVodorovne = new() { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left, Width = 160 };
    private TableLayoutPanel _tblVlastniUmisteni = null!;
    private InfoOPdf? _infoOPdf;
    private bool _zjistujiPole;
    private int _poradiZjisteni;

    private GroupBox _grpAdvanced = null!;
    private GroupBox _grpCard = null!;
    private GroupBox _grpP12 = null!;
    private Button _btnPodepsat = null!;
    private Button _btnZavrit = null!;
    private bool _probihaOperace;
    private Button _btnNajitCert = null!;

    public SignForm(bool pripravaPoli = false)
    {
        Napoveda.PripojF1(this);
        Text = "Podepsat PDF";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        Padding = new Padding(12);

        var pracovniPlocha = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(LogicalToDeviceUnits(700), pracovniPlocha.Width - 40),
            Math.Min(LogicalToDeviceUnits(760), pracovniPlocha.Height - 80));
        MinimumSize = new Size(Math.Min(LogicalToDeviceUnits(520), pracovniPlocha.Width - 40), Math.Min(LogicalToDeviceUnits(420), pracovniPlocha.Height - 80));

        var zaklad = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        zaklad.Controls.Add(BuildModeGroup());
        zaklad.Controls.Add(BuildFilesGroup());
        zaklad.Controls.Add(BuildPlacementGroup());
        _grpNovePole = BuildNovePoleGroup();
        zaklad.Controls.Add(_grpNovePole);
        _grpDetails = BuildDetailsGroup();
        zaklad.Controls.Add(_grpDetails);
        _grpAdvanced = BuildAdvancedGroup();
        zaklad.Controls.Add(_grpAdvanced);
        _grpCard = BuildCardGroup();
        zaklad.Controls.Add(_grpCard);
        _grpP12 = BuildP12Group();
        zaklad.Controls.Add(_grpP12);

        var vzhled = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        var skupinaVzhledu = BuildAppearanceGroup();
        _lblVzhledInfo.Margin = new Padding(3, 3, 3, 8);
        vzhled.Controls.Add(_lblVzhledInfo);
        vzhled.Controls.Add(skupinaVzhledu);

        var platnost = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        platnost.Controls.Add(BuildValidityGroup());

        var karty = new TabControl { Dock = DockStyle.Fill, AccessibleName = "Nastavení podpisu" };
        karty.TabPages.Add(NovaKarta("Podpis", zaklad));
        karty.TabPages.Add(NovaKarta("Vzhled razítka", vzhled));
        karty.TabPages.Add(NovaKarta("Časové razítko a platnost", platnost));

        var korenovy = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        korenovy.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        korenovy.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        korenovy.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        korenovy.Controls.Add(karty, 0, 0);
        korenovy.Controls.Add(PripravitPanelStavu(), 0, 1);
        korenovy.Controls.Add(BuildButtonsPanel(), 0, 2);

        Controls.Add(korenovy);
        AcceptButton = _btnPodepsat;
        if (pripravaPoli) _rbPripravaPoli.Checked = true;
        Shown += async (_, _) =>
        {
            // Certifikát se hledá sám, když ho ještě nemáme. Tlačítko Najít certifikát zůstává pro případ, že se nenajde.
            if (_rbKvalifikovany.Checked && string.IsNullOrWhiteSpace(_txtCertLabel.Text))
                await NajitCertifikatAsync(automaticky: true);
        };
        FormClosing += (_, e) =>
        {
            if (!_probihaOperace) return;
            e.Cancel = true;
            _txtStav.Focus();
            Oznameni.Oznamit(_txtStav, "Okno nejde zavřít, ještě pracuji. " + _krokPrace);
        };
    }

    private static TabPage NovaKarta(string nazev, Control obsah)
    {
        var karta = new TabPage(nazev) { AutoScroll = true, Padding = new Padding(8) };
        karta.Controls.Add(obsah);
        return karta;
    }

    private GroupBox BuildFilesGroup()
    {
        var grp = new GroupBox { Text = "Soubory", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        var tbl = FormHelpers.NewFieldTable();

        var btnVstup = new Button { Text = "Vybrat...", AutoSize = true, AccessibleDescription = "Vybere vstupní PDF soubor k podepsání" };
        btnVstup.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "PDF soubory (*.pdf)|*.pdf", Title = "Vyber PDF k podepsání" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _txtVstup.Text = dlg.FileName;
                if (string.IsNullOrWhiteSpace(_txtVystup.Text))
                {
                    var dir = Path.GetDirectoryName(dlg.FileName) ?? "";
                    var name = Path.GetFileNameWithoutExtension(dlg.FileName);
                    _txtVystup.Text = Path.Combine(dir, $"{name}{(_rbPripravaPoli.Checked ? "-pripraveno" : "-podepsano")}.pdf");
                }
                _ = ZjistitPolePoVyberuAsync(dlg.FileName);
            }
        };
        FormHelpers.AddRow(tbl, "Vstupní PDF soubor:", _txtVstup, btnVstup, "Vstupní PDF soubor");

        var btnVystup = new Button { Text = "Vybrat...", AutoSize = true, AccessibleDescription = "Vybere umístění pro podepsaný PDF soubor" };
        btnVystup.Click += (_, _) =>
        {
            using var dlg = new SaveFileDialog { Filter = "PDF soubory (*.pdf)|*.pdf", Title = "Kam uložit podepsaný PDF" };
            if (!string.IsNullOrWhiteSpace(_txtVystup.Text))
            {
                dlg.InitialDirectory = Path.GetDirectoryName(_txtVystup.Text);
                dlg.FileName = Path.GetFileName(_txtVystup.Text);
            }
            if (dlg.ShowDialog(this) == DialogResult.OK)
                _txtVystup.Text = dlg.FileName;
        };
        FormHelpers.AddRow(tbl, "Výstupní PDF soubor:", _txtVystup, btnVystup, "Výstupní PDF soubor");

        grp.Controls.Add(tbl);
        return grp;
    }

    private GroupBox BuildPlacementGroup()
    {
        var grp = new GroupBox { Text = "Umístění podpisu v dokumentu", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        var tbl = FormHelpers.NewFieldTable();

        FormHelpers.AddRow(tbl, "Kam podpis umístit:", _cmbUmisteni, null, "Kam podpis umístit");
        tbl.SetColumnSpan(_cmbUmisteni, 2);
        _cmbUmisteni.DropDownWidth = 420;
        PripojitChovaniVyberuUmisteni();

        var infoRow = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.SetColumnSpan(_lblUmisteniInfo, 3);
        tbl.Controls.Add(_lblUmisteniInfo, 0, infoRow);

        _tblVlastniUmisteni = FormHelpers.NewFieldTable();
        _tblVlastniUmisteni.Visible = false;
        _cmbSvisle.Items.AddRange(UmisteniPodpisu.SvislePopisy);
        _cmbSvisle.SelectedIndex = 2;
        _cmbVodorovne.Items.AddRange(UmisteniPodpisu.VodorovnePopisy);
        _cmbVodorovne.SelectedIndex = 2;
        FormHelpers.AddRow(_tblVlastniUmisteni, "Číslo strany:", _numStrana, null, "Číslo strany, na kterou se podpis umístí");
        FormHelpers.AddRow(_tblVlastniUmisteni, "Svislá poloha:", _cmbSvisle, null, "Svislá poloha podpisu na straně");
        FormHelpers.AddRow(_tblVlastniUmisteni, "Vodorovná poloha:", _cmbVodorovne, null, "Vodorovná poloha podpisu na straně");

        var vlastniRow = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.SetColumnSpan(_tblVlastniUmisteni, 3);
        tbl.Controls.Add(_tblVlastniUmisteni, 0, vlastniRow);

        _pnlNahled = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Visible = false,
            Margin = new Padding(0, 6, 0, 0),
        };
        _btnNahled = new Button
        {
            Text = "Otevřít náhled stránky...",
            AutoSize = true,
            AccessibleDescription = "Otevře okno s náhledem stránky, na kterém klikáním nebo šipkami vybereš polohu podpisu",
        };
        _btnNahled.Click += BtnNahled_Click;
        _lblVybranaPoloha.Text = "Poloha zatím není vybraná.";
        _pnlNahled.Controls.Add(_btnNahled);
        _pnlNahled.Controls.Add(_lblVybranaPoloha);

        var nahledRow = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.SetColumnSpan(_pnlNahled, 3);
        tbl.Controls.Add(_pnlNahled, 0, nahledRow);

        var textRow = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var panelText = VytvoritPanelPodleTextu();
        tbl.SetColumnSpan(panelText, 3);
        tbl.Controls.Add(panelText, 0, textRow);

        NaplnitUmisteni(null, "Po výběru PDF se zjistí, jestli obsahuje podpisová pole.");

        grp.Controls.Add(tbl);
        return grp;
    }

    private void NaplnitUmisteni(InfoOPdf? info, string infoText)
    {
        _infoOPdf = info;

        _cmbUmisteni.BeginUpdate();
        _cmbUmisteni.Items.Clear();
        foreach (var polozka in UmisteniPodpisu.Sestavit(info))
        {
            // při přípravě polí dává smysl jen umístit nové pole, ne podepsat existující nebo neviditelně
            if (_rbPripravaPoli.Checked && polozka.Druh is DruhUmisteni.Neviditelne or DruhUmisteni.ExistujiciPole)
                continue;
            _cmbUmisteni.Items.Add(polozka);
        }
        if (_cmbUmisteni.Items.Count > 0) _cmbUmisteni.SelectedIndex = 0;
        _cmbUmisteni.EndUpdate();

        _lblUmisteniInfo.Text = infoText;
        _cmbUmisteni.AccessibleDescription = infoText;
        _numStrana.Maximum = info is { PocetStran: > 0 } ? info.PocetStran : 9999;
        AktualizovatVlastniUmisteni();
    }

    private bool _umisteniBylRozbalene;
    private bool _umisteniPotvrzeno;

    /// <summary>
    /// Chování výběru umístění z klávesnice. Zavřený seznam: šipky mění položku a nabídka pod ním se hned přizpůsobí,
    /// fokus zůstává na seznamu, takže jde procházet dál. Rozbalený seznam: šipky jen vybírají, nic se nemění
    /// a seznam se nesmí zavřít. Až po potvrzení Enterem (sbalení) se nabídka přizpůsobí, fokus se přesune
    /// na první prvek nabídky a čtečka to oznámí.
    /// </summary>
    private void PripojitChovaniVyberuUmisteni()
    {
        _cmbUmisteni.DropDown += (_, _) =>
        {
            _umisteniBylRozbalene = true;
            _umisteniPotvrzeno = false;
        };
        _cmbUmisteni.SelectionChangeCommitted += (_, _) => _umisteniPotvrzeno = true;
        _cmbUmisteni.SelectedIndexChanged += (_, _) =>
        {
            // rozbalený seznam: jen se prochází, nabídku pod ním neměníme
            if (_cmbUmisteni.DroppedDown) return;
            AktualizovatVlastniUmisteni();
        };
        _cmbUmisteni.DropDownClosed += (_, _) =>
        {
            var potvrzeno = _umisteniBylRozbalene && _umisteniPotvrzeno;
            _umisteniBylRozbalene = false;
            _umisteniPotvrzeno = false;
            AktualizovatVlastniUmisteni();
            if (potvrzeno) BeginInvoke(PrejitDoNabidkyUmisteni);
        };
    }

    /// <summary>Po potvrzení volby umístění přesune fokus na první prvek nabídky, která se zobrazila, a oznámí ji.</summary>
    private void PrejitDoNabidkyUmisteni()
    {
        var druh = (_cmbUmisteni.SelectedItem as UmisteniPolozka)?.Druh;
        Control? cil;
        string oznameni;
        switch (druh)
        {
            case DruhUmisteni.Vlastni:
                cil = _numStrana;
                oznameni = "Vlastní umístění. Zvol číslo strany a polohu podpisu.";
                break;
            case DruhUmisteni.NaNahledu:
                cil = _btnNahled;
                oznameni = "Výběr na náhledu stránky. Stiskni tlačítko Otevřít náhled stránky.";
                break;
            case DruhUmisteni.PodleTextu:
                cil = _txtHledany;
                oznameni = "Umístění podle textu. Zadej hledaný text a stiskni Enter.";
                break;
            default:
                return;
        }
        if (!cil.Visible || !cil.Enabled) return;
        cil.Focus();
        Oznameni.Oznamit(cil, oznameni);
    }

    private void AktualizovatVlastniUmisteni()
    {
        var druh = (_cmbUmisteni.SelectedItem as UmisteniPolozka)?.Druh;
        _tblVlastniUmisteni.Visible = druh == DruhUmisteni.Vlastni;
        _pnlNahled.Visible = druh == DruhUmisteni.NaNahledu;
        _tblText.Visible = druh == DruhUmisteni.PodleTextu;
        AktualizovatViditelnostVzhledu();
    }

    private async Task ZjistitPolePoVyberuAsync(string pdfPath)
    {
        var poradi = ++_poradiZjisteni;
        _vyberPolohy = null;
        _lblVybranaPoloha.Text = "Poloha zatím není vybraná.";
        ResetNalezu();
        _zjistujiPole = true;
        _cmbUmisteni.Enabled = false;
        Oznameni.Oznamit(_cmbUmisteni, "Zjišťuji podpisová pole v dokumentu.");

        try
        {
            var vysledek = await PyHankoRunner.ListFieldsAsync(pdfPath);
            if (poradi != _poradiZjisteni) return;

            if (vysledek.Success)
            {
                var info = UmisteniPodpisu.ParseInfo(vysledek.StdOut);
                NaplnitUmisteni(info, UmisteniPodpisu.PopisNalezu(info));
            }
            else
            {
                NaplnitUmisteni(null,
                    "Podpisová pole v dokumentu se nepodařilo zjistit. Můžeš podepsat neviditelně, nebo vybrat polohu.");
            }
        }
        catch (Exception ex)
        {
            if (poradi != _poradiZjisteni) return;
            DebugLog.Write($"ZJIŠTĚNÍ POLÍ SELHALO: {ex}");
            NaplnitUmisteni(null,
                "Podpisová pole v dokumentu se nepodařilo zjistit. Můžeš podepsat neviditelně, nebo vybrat polohu.");
        }
        finally
        {
            if (poradi == _poradiZjisteni)
            {
                _zjistujiPole = false;
                _cmbUmisteni.Enabled = true;
                Oznameni.Oznamit(_cmbUmisteni, _lblUmisteniInfo.Text);
            }
        }
    }

    private sealed class UrceniPodpisu
    {
        public string FieldSpec { get; init; } = "";
        public bool Viditelne { get; init; }
        public NavrhRazitka? Navrh { get; init; }
        public string Popis { get; init; } = "";
    }

    private async Task<UrceniPodpisu?> UrcitPodpisAsync()
    {
        var polozka = _cmbUmisteni.SelectedItem as UmisteniPolozka;
        var popis = polozka?.Popis ?? "";

        if (!OverCertifikaci(polozka)) return null;

        if (polozka == null || polozka.Druh == DruhUmisteni.Neviditelne)
        {
            return new UrceniPodpisu
            {
                FieldSpec = UmisteniPodpisu.UnikatniJmenoPole(_infoOPdf),
                Viditelne = false,
                Popis = popis,
            };
        }

        var vzhled = ZiskatVzhled();

        if (polozka.Druh == DruhUmisteni.ExistujiciPole)
        {
            if (!polozka.Viditelne)
                return new UrceniPodpisu { FieldSpec = polozka.JmenoPole!, Viditelne = false, Popis = popis };

            var navrhPole = VzhledRazitka.Sestavit(vzhled, _txtDuvod.Text, _txtMisto.Text, polozka.SirkaPole);
            if (polozka.VyskaPole is { } vyskaPole && navrhPole.Vyska > vyskaPole * 1.05)
            {
                var odpoved = Dialogy.Dotaz(this, "Text se nemusí vejít",
                    $"Text razítka se do vybraného pole zřejmě nevejde. Pole má výšku asi {vyskaPole:0} bodů, text potřebuje asi {navrhPole.Vyska:0}.\n\n"
                    + "Část textu může být oříznutá. Zkus na kartě Vzhled razítka zmenšit písmo nebo ubrat řádky.",
                    new[] { ("Pokračovat i přesto", DialogResult.Yes), ("Zrušit", DialogResult.No) }, vychozi: 1);
                if (odpoved != DialogResult.Yes) return null;
            }
            return new UrceniPodpisu { FieldSpec = polozka.JmenoPole!, Viditelne = true, Navrh = navrhPole, Popis = popis };
        }

        var navrh = VzhledRazitka.Sestavit(vzhled, _txtDuvod.Text, _txtMisto.Text, null);
        RunResult box;

        if (polozka.Druh == DruhUmisteni.NaNahledu)
        {
            if (_vyberPolohy == null)
            {
                MessageBox.Show(this,
                    "Nejdřív otevři náhled stránky tlačítkem \"Otevřít náhled stránky\" a vyber polohu podpisu.",
                    "Poloha není vybraná", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _btnNahled.Focus();
                return null;
            }
            box = await PyHankoRunner.ComputeBoxFromPointAsync(
                _txtVstup.Text, _vyberPolohy.Strana, _vyberPolohy.PodilX, _vyberPolohy.PodilY, navrh.Sirka, navrh.Vyska);
            popis = $"Výběr na náhledu: {_vyberPolohy.Popis}";
        }
        else if (polozka.Druh == DruhUmisteni.PodleTextu)
        {
            if (_lstNalezy.SelectedItem is not NalezenyText nalez)
            {
                MessageBox.Show(this,
                    "Nejdřív zadej hledaný text, stiskni Najít a vyber jeden z nalezených výskytů.",
                    "Text není vybraný", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtHledany.Focus();
                return null;
            }
            var smerIndex = Math.Max(0, _cmbSmer.SelectedIndex);
            box = await NajitPolohuUTextuAsync(nalez, UmisteniPodpisu.SmerKlice[smerIndex], navrh);
            popis = $"Podle textu: {UmisteniPodpisu.SmerPopisy[smerIndex].ToLowerInvariant()}, strana {nalez.Strana}, {nalez.Radek}";
        }
        else
        {
            string strana, svisle, vodorovne;
            if (polozka.Druh == DruhUmisteni.Vlastni)
            {
                strana = ((int)_numStrana.Value).ToString();
                svisle = UmisteniPodpisu.SvisleKlice[_cmbSvisle.SelectedIndex];
                vodorovne = UmisteniPodpisu.VodorovneKlice[_cmbVodorovne.SelectedIndex];
            }
            else
            {
                strana = polozka.Strana!;
                svisle = polozka.Svisle!;
                vodorovne = polozka.Vodorovne!;
            }
            box = await PyHankoRunner.ComputeBoxAsync(_txtVstup.Text, strana, svisle, vodorovne, navrh.Sirka, navrh.Vyska);
        }

        if (box.Success)
        {
            var upravene = await ZkontrolovatPolohuAsync(box, navrh);
            if (upravene == null) return null;
            if (!ReferenceEquals(upravene, box))
            {
                box = upravene;
                popis += " (posunuto na volné místo)";
            }
        }

        var souradnice = box.Success ? UmisteniPodpisu.ParseBox(box.StdOut) : null;
        if (souradnice == null)
        {
            MessageBox.Show(this,
                string.IsNullOrWhiteSpace(box.StdErr) ? "Nepodařilo se určit umístění podpisu." : box.StdErr,
                "Umístění podpisu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        return new UrceniPodpisu
        {
            FieldSpec = $"{souradnice}/{UmisteniPodpisu.UnikatniJmenoPole(_infoOPdf)}",
            Viditelne = true,
            Navrh = navrh,
            Popis = popis,
        };
    }

    private GroupBox BuildModeGroup()
    {
        var grp = new GroupBox { Text = "Co chceš udělat", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
        };
        _rbKvalifikovany.CheckedChanged += (_, _) => AktualizovatViditelnostPodleTypu();
        _rbZaruceny.CheckedChanged += (_, _) => AktualizovatViditelnostPodleTypu();
        _rbPripravaPoli.CheckedChanged += (_, _) => AktualizovatViditelnostPodleTypu();
        _rbZaruceny.Margin = new Padding(0, 4, 0, 0);
        _rbPripravaPoli.Margin = new Padding(0, 4, 0, 0);
        panel.Controls.Add(_rbKvalifikovany);
        panel.Controls.Add(_rbZaruceny);
        panel.Controls.Add(_rbPripravaPoli);
        grp.Controls.Add(panel);
        return grp;
    }

    private void AktualizovatViditelnostPodleTypu()
    {
        var priprava = _rbPripravaPoli.Checked;
        var kvalifikovany = _rbKvalifikovany.Checked;
        _grpAdvanced.Visible = kvalifikovany && !priprava;
        _grpCard.Visible = kvalifikovany && !priprava;
        _grpP12.Visible = !kvalifikovany && !priprava;
        _grpNovePole.Visible = priprava;
        _grpDetails.Visible = !priprava;
        _btnPodepsat.Text = priprava ? "&Přidat pole" : "&Podepsat";

        var vystup = _txtVystup.Text;
        if (priprava && vystup.EndsWith("-podepsano.pdf", StringComparison.OrdinalIgnoreCase))
            _txtVystup.Text = vystup[..^"-podepsano.pdf".Length] + "-pripraveno.pdf";
        else if (!priprava && vystup.EndsWith("-pripraveno.pdf", StringComparison.OrdinalIgnoreCase))
            _txtVystup.Text = vystup[..^"-pripraveno.pdf".Length] + "-podepsano.pdf";
        else if (!priprava && !string.IsNullOrWhiteSpace(vystup)
                 && string.Equals(Path.GetFullPath(vystup), Path.GetFullPath(_txtVstup.Text.Length > 0 ? _txtVstup.Text : "x"), StringComparison.OrdinalIgnoreCase))
            _txtVystup.Text = Path.Combine(Path.GetDirectoryName(vystup) ?? "",
                Path.GetFileNameWithoutExtension(vystup) + "-podepsano.pdf");

        NaplnitUmisteni(_infoOPdf, _lblUmisteniInfo.Text);
    }

    private GroupBox BuildP12Group()
    {
        var grp = new GroupBox { Text = "Soubor .p12", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8), Visible = false };
        var tbl = FormHelpers.NewFieldTable();

        var btnVybrat = new Button { Text = "Vybrat...", AutoSize = true, AccessibleDescription = "Vybere soubor .p12 s certifikátem" };
        btnVybrat.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Soubory PKCS#12 (*.p12;*.pfx)|*.p12;*.pfx|Všechny soubory (*.*)|*.*", Title = "Vyber soubor .p12" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                _txtP12Soubor.Text = dlg.FileName;
        };
        FormHelpers.AddRow(tbl, "Soubor .p12:", _txtP12Soubor, btnVybrat, "Soubor .p12 s certifikátem");
        FormHelpers.AddRow(tbl, "Heslo k .p12:", _txtP12Heslo, null, "Heslo k souboru .p12");

        var lblPoznamka = new Label
        {
            Text = "Tohle je zaručený podpis (klíč je jen v souboru, ne na čipové kartě) — právně slabší "
                + "než kvalifikovaný podpis přes eObčanku.",
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            ForeColor = FormHelpers.PopisekBarva,
            Margin = new Padding(0, 6, 0, 0),
        };
        tbl.SetColumnSpan(lblPoznamka, 3);
        var poznamkaRow = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(lblPoznamka, 0, poznamkaRow);

        grp.Controls.Add(tbl);
        return grp;
    }

    private GroupBox BuildDetailsGroup()
    {
        var grp = new GroupBox { Text = "Podrobnosti podpisu (nepovinné)", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        var tbl = FormHelpers.NewFieldTable();
        FormHelpers.AddRow(tbl, "Důvod podpisu:", _txtDuvod, null, "Důvod podpisu");
        FormHelpers.AddRow(tbl, "Místo podpisu:", _txtMisto, null, "Místo podpisu");
        grp.Controls.Add(tbl);
        return grp;
    }

    private GroupBox BuildCardGroup()
    {
        var grp = new GroupBox { Text = "Přístup ke kartě", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        var tbl = FormHelpers.NewFieldTable();
        FormHelpers.AddRow(tbl, "PIN karty:", _txtPin, null, "PIN karty");

        var lblPoznamka = new Label
        {
            Text = "Pokud si aplikace bude potřebovat zvlášť vyžádat i podpisový PIN, na chvíli se objeví "
                + "samostatné okno s dotazem — zadej ho tam.",
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            ForeColor = FormHelpers.PopisekBarva,
            Margin = new Padding(0, 6, 0, 0),
        };
        tbl.SetColumnSpan(lblPoznamka, 3);
        var poznamkaRow = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(lblPoznamka, 0, poznamkaRow);

        grp.Controls.Add(tbl);
        return grp;
    }

    private GroupBox BuildAdvancedGroup()
    {
        var grp = new GroupBox { Text = "Pokročilé", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        var tbl = FormHelpers.NewFieldTable();
        FormHelpers.AddRow(tbl, "Cesta k PKCS#11 knihovně:", _txtLib, null, "Cesta k PKCS#11 knihovně");

        _btnNajitCert = new Button { Text = "Najít certifikát", AutoSize = true, AccessibleDescription = "Vyhledá dostupné certifikáty na kartě a doplní označení" };
        _btnNajitCert.Click += BtnNajitCertifikat_Click;
        FormHelpers.AddRow(tbl, "Označení certifikátu:", _txtCertLabel, _btnNajitCert, "Označení certifikátu na kartě");

        grp.Controls.Add(tbl);
        return grp;
    }

    private async void BtnNajitCertifikat_Click(object? sender, EventArgs e)
    {
        await NajitCertifikatAsync(automaticky: false);
    }

    /// <summary>
    /// Najde certifikát na kartě a doplní jeho označení. Při automatickém hledání (po otevření okna nebo před podpisem)
    /// se nic nezobrazuje v oknech a fokus se nepřesouvá, výsledek se jen oznámí čtečce.
    /// </summary>
    private async Task NajitCertifikatAsync(bool automaticky)
    {
        var btn = _btnNajitCert;
        btn.Enabled = false;
        if (!automaticky) _probihaOperace = true;
        var puvodniText = btn.Text;
        btn.Text = "Hledám...";
        Oznameni.Oznamit(btn, automaticky
            ? "Hledám certifikát na kartě."
            : "Hledám certifikát na kartě, chvíli to potrvá.");
        try
        {
            var vysledek = await PyHankoRunner.ListCertLabelsAsync(_txtLib.Text.Trim());
            if (IsDisposed) return;
            if (!vysledek.Success)
            {
                if (automaticky)
                    Oznameni.Oznamit(btn, "Certifikát se nepodařilo najít sám. Zkontroluj kartu a stiskni Najít certifikát.");
                else
                    MessageBox.Show(this,
                        string.IsNullOrWhiteSpace(vysledek.StdErr) ? "Nepodařilo se najít žádný certifikát." : vysledek.StdErr,
                        "Certifikát nenalezen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var info = PyHankoRunner.ParseDeviceInfo(vysledek.StdOut);

            var poznamkaProsle = info.ProslyCerts.Count == 0
                ? ""
                : "\n\nProšlé certifikáty se nenabízejí: " + info.PopisProslych + ".";

            if (info.CertLabels.Count == 1)
            {
                _txtCertLabel.Text = info.CertLabels[0];
                Settings.CurrentPkcs11Lib = _txtLib.Text.Trim();
                Settings.CurrentCertLabel = info.CertLabels[0];
                var oznameni = (automaticky ? "Certifikát se doplnil sám: " : "Nalezen certifikát: ") + info.CertLabels[0];
                if (info.ProslyCerts.Count > 0)
                    oznameni += $". Prošlé certifikáty ({info.ProslyCerts.Count}) se nenabízejí.";
                Oznameni.Oznamit(_txtCertLabel, oznameni);
                if (!automaticky && info.ProslyCerts.Count > 0)
                    MessageBox.Show(this,
                        $"Nalezen platný certifikát: {info.CertLabels[0]}{poznamkaProsle}",
                        "Nalezen certifikát", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (info.CertLabels.Count > 1)
            {
                if (automaticky)
                {
                    Oznameni.Oznamit(btn, "Na kartě je víc platných certifikátů. Stiskni Najít certifikát a vyber jeden.");
                    return;
                }
                var popis = "Na kartě je víc platných certifikátů, vyber jeden. Šipkami vyber a potvrď klávesou Enter."
                    + (info.ProslyCerts.Count == 0 ? "" : " Prošlé certifikáty se nenabízejí: " + info.PopisProslych + ".");
                var vybrany = Dialogy.VyberZeSeznamu(this, "Nalezeno víc certifikátů", popis, info.CertLabels);
                if (vybrany != null)
                {
                    _txtCertLabel.Text = vybrany;
                    Settings.CurrentPkcs11Lib = _txtLib.Text.Trim();
                    Settings.CurrentCertLabel = vybrany;
                    Oznameni.Oznamit(_txtCertLabel, $"Vybrán certifikát: {vybrany}");
                }
            }
            else if (info.ProslyCerts.Count > 0)
            {
                if (automaticky)
                    Oznameni.Oznamit(btn, "Na kartě jsou jen prošlé certifikáty, podepsat jimi nejde.");
                else
                    MessageBox.Show(this,
                        "Na kartě jsou jen prošlé certifikáty, podepsat jimi nejde. Je potřeba certifikát obnovit nebo zřídit nový."
                        + poznamkaProsle,
                        "Jen prošlé certifikáty", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            if (automaticky)
                Oznameni.Oznamit(btn, "Certifikát se nepodařilo najít sám. Stiskni Najít certifikát.");
            else
                MessageBox.Show(this, ex.Message, "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                btn.Text = puvodniText;
                btn.Enabled = true;
                if (!automaticky)
                {
                    _probihaOperace = false;
                    btn.Focus();
                }
            }
        }
    }

    private FlowLayoutPanel BuildButtonsPanel()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 12, 0, 0),
        };

        _btnPodepsat = new Button { Text = "&Podepsat", AutoSize = true, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(0, 0, 8, 0) };
        _btnPodepsat.Click += BtnPodepsat_Click;

        _btnZavrit = new Button { Text = "Zavřít", AutoSize = true, DialogResult = DialogResult.Cancel };

        panel.Controls.Add(_btnPodepsat);
        panel.Controls.Add(_btnZavrit);
        CancelButton = _btnZavrit;
        return panel;
    }

    private async void BtnPodepsat_Click(object? sender, EventArgs e)
    {
        if (_rbPripravaPoli.Checked)
        {
            await PridatPoleAsync((Button)sender!);
            return;
        }

        if (string.IsNullOrWhiteSpace(_txtVstup.Text) || !File.Exists(_txtVstup.Text))
        {
            MessageBox.Show(this, "Vyber prosím vstupní PDF soubor, který existuje.", "Chybí vstupní soubor",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(_txtVystup.Text))
        {
            MessageBox.Show(this, "Vyber prosím, kam se má uložit podepsaný soubor.", "Chybí výstupní soubor",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (_zjistujiPole)
        {
            MessageBox.Show(this, "Ještě se zjišťují podpisová pole v dokumentu, počkej prosím chvilku.",
                "Chvilku strpení", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var kvalifikovany = _rbKvalifikovany.Checked;

        if (kvalifikovany)
        {
            if (string.IsNullOrWhiteSpace(_txtCertLabel.Text))
                await NajitCertifikatAsync(automaticky: true);
            if (string.IsNullOrWhiteSpace(_txtCertLabel.Text))
            {
                MessageBox.Show(this, "Vyplň označení certifikátu (nebo použij tlačítko \"Najít certifikát\").",
                    "Chybí označení certifikátu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrEmpty(_txtPin.Text))
            {
                MessageBox.Show(this, "Zadej PIN karty.", "Chybí PIN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(_txtP12Soubor.Text) || !File.Exists(_txtP12Soubor.Text))
            {
                MessageBox.Show(this, "Vyber prosím soubor .p12, který existuje.", "Chybí soubor .p12",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrEmpty(_txtP12Heslo.Text))
            {
                MessageBox.Show(this, "Zadej heslo k souboru .p12.", "Chybí heslo",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        var platnost = ZiskatPlatnost();
        if (platnost == null) return;

        var btn = (Button)sender!;
        var puvodniText = btn.Text;
        ZacitPraci(btn, "Podepisuji...", "Kontroluji umístění podpisu v dokumentu.");
        UseWaitCursor = true;
        string? konfiguraceStylu = null;
        string? docasnyVystup = null;
        try
        {
            var urceni = await UrcitPodpisAsync();
            if (urceni == null)
            {
                _konecStav = "Podepisování bylo zrušeno, dokument se nezměnil.";
                return;
            }

            if (platnost.VkladaInfoOPlatnosti)
            {
                NastavKrok("Stahuji informace o certifikátech z internetu.");
                await PostSignumCa.EnsureCertsAsync();
            }

            if (urceni.Viditelne && urceni.Navrh != null)
            {
                konfiguraceStylu = Path.Combine(Path.GetTempPath(), $"podepisovac-styl-{Guid.NewGuid():N}.yml");
                await File.WriteAllTextAsync(konfiguraceStylu, urceni.Navrh.Yaml, new System.Text.UTF8Encoding(false));
            }

            docasnyVystup = Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(_txtVystup.Text)) ?? Path.GetTempPath(),
                $".podepisovac-{Guid.NewGuid():N}.tmp.pdf");

            var parametry = new ParametryPodpisu
            {
                FieldSpec = urceni.FieldSpec,
                Duvod = _txtDuvod.Text,
                Misto = _txtMisto.Text,
                KonfiguraceStylu = konfiguraceStylu,
                Platnost = platnost,
            };

            RunResult vysledek;
            NastavKrok(kvalifikovany
                ? "Podepisuji dokument. Za chvíli se otevře okno pro zadání QPIN. Až se otevře, zadejte QPIN do něj."
                : "Podepisuji dokument.");
            if (kvalifikovany)
            {
                vysledek = await PyHankoRunner.SignAsync(
                    _txtVstup.Text,
                    docasnyVystup,
                    _txtLib.Text.Trim(),
                    _txtCertLabel.Text.Trim(),
                    _txtPin.Text,
                    parametry);

                if (vysledek.Success)
                {
                    Settings.CurrentPkcs11Lib = _txtLib.Text.Trim();
                    Settings.CurrentCertLabel = _txtCertLabel.Text.Trim();
                }
            }
            else
            {
                vysledek = await PyHankoRunner.SignP12Async(
                    _txtVstup.Text,
                    docasnyVystup,
                    _txtP12Soubor.Text,
                    _txtP12Heslo.Text,
                    parametry);
            }

            if (vysledek.Success)
            {
                NastavKrok("Ověřuji hotový podpis, počkejte prosím.");
                var kontrola = KontrolaPodpisu.ZkontrolovatIntegritu(
                    (await PyHankoRunner.ValidateAsync(docasnyVystup)).StdOut);

                if (kontrola.Zjisteno && !kontrola.Ok)
                {
                    try { File.Delete(docasnyVystup); } catch { /* dočasný soubor */ }
                    _konecStav = "Podepsaný soubor se neuložil, protože by nebyl v pořádku. Dokument se nezměnil.";
                    MessageBox.Show(this,
                        "Podepsaný soubor jsem NEULOŽIL, protože by nebyl v pořádku:\n\n"
                        + string.Join("\n", kontrola.Problemy)
                        + "\n\nPůvodní dokument zůstal beze změny. Zkus jiné umístění podpisu nebo podpis do už existujícího pole.",
                        "Podepsaný dokument by byl neplatný", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                File.Move(docasnyVystup, _txtVystup.Text, true);
                docasnyVystup = null;
                _konecStav = $"Dokument je podepsaný. Uložený je jako {_txtVystup.Text}.";

                var upozorneni = kontrola.Zjisteno
                    ? ""
                    : "\n\nUpozornění: kontrolu platnosti hotového souboru se nepodařilo provést, ověř ho v okně Ověřit podpis.";
                var dodatek = platnost.Uroven == UrovenPlatnosti.Zakladni
                    ? ""
                    : $"\nPlatnost podpisu: {PlatnostPodpisu.Urovne.First(u => u.Uroven == platnost.Uroven).Popis}";
                MessageBox.Show(this,
                    $"Dokument byl úspěšně podepsán.\n\nUmístění podpisu: {urceni.Popis}{dodatek}\nVýstup: {_txtVystup.Text}{upozorneni}",
                    "Hotovo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                _konecStav = "Podepisování se nezdařilo. Dokument se nezměnil.";
                var tip = platnost.VkladaInfoOPlatnosti
                    ? "\n\nTip: dlouhodobá platnost při podepisování stahuje informace o certifikátech z internetu. "
                        + "Zkontroluj připojení, nebo na kartě Časové razítko a platnost zvol nižší úroveň."
                    : platnost.VyzadujeInternet
                        ? "\n\nTip: časové razítko vyžaduje připojení k internetu a dostupný server časových razítek."
                        : "";
                MessageBox.Show(this,
                    (string.IsNullOrWhiteSpace(vysledek.StdErr) ? "Podepsání se nezdařilo." : vysledek.StdErr) + tip,
                    "Podepsání selhalo", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            _konecStav = "Podepisování skončilo chybou. Dokument se nezměnil.";
            MessageBox.Show(this, ex.Message, "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (konfiguraceStylu != null)
            {
                try { File.Delete(konfiguraceStylu); } catch { /* dočasný soubor, nevadí když zůstane */ }
            }
            if (docasnyVystup != null)
            {
                try { File.Delete(docasnyVystup); } catch { /* dočasný soubor, nevadí když zůstane */ }
            }
            UseWaitCursor = false;
            KonecPrace(btn, puvodniText);
        }
    }

}
