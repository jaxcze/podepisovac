namespace Podepisovac;

public partial class SignForm
{
    private readonly TextBox _txtHledany = new() { Dock = DockStyle.Fill };
    private readonly Button _btnNajit = new() { Text = "Najít", AutoSize = true, AccessibleDescription = "Najde hledaný text v dokumentu a vypíše nalezené výskyty" };
    private readonly ListBox _lstNalezy = new() { Dock = DockStyle.Fill, Height = 110, IntegralHeight = false };
    private readonly ComboBox _cmbSmer = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly Label _lblNalezeno = new()
    {
        AutoSize = true,
        MaximumSize = new Size(420, 0),
        ForeColor = FormHelpers.PopisekBarva,
        Margin = new Padding(0, 4, 0, 0),
    };
    private TableLayoutPanel _tblText = null!;

    private Control VytvoritPanelPodleTextu()
    {
        _tblText = FormHelpers.NewFieldTable();
        _tblText.Visible = false;
        _tblText.Margin = new Padding(0, 6, 0, 0);

        _cmbSmer.Items.AddRange(UmisteniPodpisu.SmerPopisy);
        _cmbSmer.SelectedIndex = 0;

        FormHelpers.AddRow(_tblText, "Hledaný text:", _txtHledany, _btnNajit, "Hledaný text, ke kterému se podpis umístí");
        FormHelpers.AddRow(_tblText, "Nalezené výskyty:", _lstNalezy, null, "Nalezené výskyty hledaného textu");
        FormHelpers.AddRow(_tblText, "Kam vzhledem k textu:", _cmbSmer, null, "Umístění podpisu vzhledem k nalezenému textu");

        var radek = _tblText.RowCount;
        _tblText.RowCount++;
        _tblText.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _tblText.SetColumnSpan(_lblNalezeno, 3);
        _tblText.Controls.Add(_lblNalezeno, 0, radek);

        _lblNalezeno.Text = "Zadej text, například Podpis, a stiskni Enter nebo tlačítko Najít.";
        _btnNajit.Click += async (_, _) => await HledatTextAsync();
        _txtHledany.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            await HledatTextAsync();
        };

        return _tblText;
    }

    /// <summary>
    /// Zkusí několik zarovnání razítka vedle nalezeného textu a vybere první, které nekoliduje s textem ani s jiným polem.
    /// Když žádné nevyhovuje, vrátí první, a rozhodnutí nechá na běžné kontrole konfliktů.
    /// </summary>
    private async Task<RunResult> NajitPolohuUTextuAsync(NalezenyText nalez, string smer, NavrhRazitka navrh)
    {
        var zarovnani = smer is "pod" or "nad"
            ? new[] { "vlevo", "stred", "vpravo" }
            : new[] { "stred", "nahore", "dole" };

        PdfNahled? nahled = null;
        try
        {
            nahled = await PdfNahled.OtevritAsync(_txtVstup.Text);
            nahled.Kalibrace = DeviceDpi / 96.0;
        }
        catch (Exception ex)
        {
            DebugLog.Write($"NÁHLED PRO KONTROLU UMÍSTĚNÍ U TEXTU SELHAL: {ex}");
        }

        RunResult? prvni = null;
        foreach (var z in zarovnani)
        {
            var box = await PyHankoRunner.ComputeBoxFromTextAsync(_txtVstup.Text, nalez, smer, navrh.Sirka, navrh.Vyska, z);
            if (!box.Success) continue;
            prvni ??= box;
            if (nahled == null) return box;

            var pod = KontrolaPodpisu.ParseBoxPodrobne(box.StdOut);
            if (pod == null) return box;
            if (KontrolaPodpisu.NajitPrekryvPole(_infoOPdf, pod) != null) continue;
            try
            {
                var obsazeni = await KontrolaPodpisu.ZmerObsazeniAsync(
                    nahled, pod.Strana, pod.PodilX0, pod.PodilY0, pod.PodilX1, pod.PodilY1);
                if (obsazeni <= KontrolaPodpisu.PrahObsazeni) return box;
            }
            catch (Exception ex)
            {
                DebugLog.Write($"MĚŘENÍ OBSAZENÍ U TEXTU SELHALO: {ex}");
                return box;
            }
        }
        return prvni ?? await PyHankoRunner.ComputeBoxFromTextAsync(_txtVstup.Text, nalez, smer, navrh.Sirka, navrh.Vyska);
    }

    private void ResetNalezu()
    {
        _lstNalezy.Items.Clear();
        _lblNalezeno.Text = "Zadej text, například Podpis, a stiskni Enter nebo tlačítko Najít.";
    }

    private async Task HledatTextAsync()
    {
        var hledany = _txtHledany.Text.Trim();
        if (string.IsNullOrWhiteSpace(_txtVstup.Text) || !File.Exists(_txtVstup.Text))
        {
            MessageBox.Show(this, "Nejdřív vyber vstupní PDF soubor.", "Není vybraný soubor",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (hledany.Length == 0)
        {
            _lblNalezeno.Text = "Zadej hledaný text.";
            Oznameni.Oznamit(_txtHledany, "Zadej hledaný text.");
            _txtHledany.Focus();
            return;
        }

        _btnNajit.Enabled = false;
        Oznameni.Oznamit(_btnNajit, "Hledám text v dokumentu.");
        try
        {
            var vysledek = await PyHankoRunner.FindTextAsync(_txtVstup.Text, hledany);
            _lstNalezy.Items.Clear();

            if (!vysledek.Success)
            {
                var chyba = string.IsNullOrWhiteSpace(vysledek.StdErr) ? "Hledání se nepodařilo." : vysledek.StdErr.Trim();
                _lblNalezeno.Text = chyba;
                Oznameni.Oznamit(_lblNalezeno, chyba);
                return;
            }

            var (nalezy, celkem) = UmisteniPodpisu.ParseNalezy(vysledek.StdOut);
            foreach (var n in nalezy) _lstNalezy.Items.Add(n);

            string text;
            if (nalezy.Count == 0)
            {
                text = "Text nebyl nalezen. U naskenovaných dokumentů PDF žádný text neobsahuje, zkus jinou volbu umístění.";
            }
            else
            {
                text = celkem <= nalezy.Count
                    ? $"Nalezeno výskytů: {nalezy.Count}. Vyber šipkami ten správný."
                    : $"Nalezeno výskytů: {celkem}, zobrazeno prvních {nalezy.Count}. Upřesni hledaný text.";
                _lstNalezy.SelectedIndex = 0;
            }
            _lblNalezeno.Text = text;
            Oznameni.Oznamit(_lblNalezeno, text);
            if (nalezy.Count > 0) _lstNalezy.Focus();
        }
        catch (Exception ex)
        {
            DebugLog.Write($"HLEDÁNÍ TEXTU SELHALO: {ex}");
            _lblNalezeno.Text = "Hledání textu se nepodařilo. Podrobnosti jsou v protokolu chyb.";
        }
        finally
        {
            _btnNajit.Enabled = true;
        }
    }
}
