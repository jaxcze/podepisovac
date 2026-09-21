namespace Podepisovac;

public partial class SignForm
{
    private readonly RadioButton _rbPripravaPoli = new() { Text = "&Jen připravit podpisová pole (nepodepisovat)", AutoSize = true };
    private readonly TextBox _txtNazevPole = new() { Dock = DockStyle.Fill, Text = "Podpis1" };
    private readonly TextBox _txtPopisPole = new() { Dock = DockStyle.Fill, Text = "Podpis" };
    private GroupBox _grpNovePole = null!;
    private GroupBox _grpDetails = null!;

    private GroupBox BuildNovePoleGroup()
    {
        var grp = new GroupBox { Text = "Nové podpisové pole", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8), Visible = false };
        var tbl = FormHelpers.NewFieldTable();
        const string napovedaNazev =
            "Název, podle kterého pole poznáš v dokumentu a v seznamu polí při podepisování. "
            + "Musí být v dokumentu jedinečný a nesmí obsahovat lomítko. Doporučujeme krátký název bez mezer, například Podpis_objednatel.";
        const string napovedaPopis =
            "Věta, kterou přečte odečítač, když se v prohlížeči PDF dostane na toto pole. "
            + "Má říct, kdo se sem má podepsat, například Podpis smluvní strany A, objednatele.";

        FormHelpers.AddRow(tbl, "Název pole:", _txtNazevPole, null, "Název podpisového pole");
        _txtNazevPole.AccessibleDescription = napovedaNazev;
        PridatNapovedu(tbl, napovedaNazev);
        FormHelpers.AddRow(tbl, "Popis pole pro odečítač:", _txtPopisPole, null, "Popis podpisového pole pro odečítač");
        _txtPopisPole.AccessibleDescription = napovedaPopis;
        PridatNapovedu(tbl, napovedaPopis);

        var poznamka = new Label
        {
            Text = "Umístění pole vyber v nabídce výše. Pole se do dokumentu přidá, ale nepodepíše. "
                + "Můžeš přidat další pole se jiným názvem a popisem, tlačítko Přidat pole pracuje vždy nad naposledy uloženým souborem.",
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            ForeColor = FormHelpers.PopisekBarva,
            Margin = new Padding(0, 6, 0, 0),
        };
        tbl.SetColumnSpan(poznamka, 3);
        var radek = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.Controls.Add(poznamka, 0, radek);

        grp.Controls.Add(tbl);
        return grp;
    }

    private static void PridatNapovedu(TableLayoutPanel tbl, string text)
    {
        var popisek = new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(560, 0),
            ForeColor = FormHelpers.PopisekBarva,
            Margin = new Padding(0, 0, 0, 6),
            TabStop = false,
        };
        var radek = tbl.RowCount;
        tbl.RowCount++;
        tbl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tbl.SetColumnSpan(popisek, 3);
        tbl.Controls.Add(popisek, 0, radek);
    }

    private async Task PridatPoleAsync(Button tlacitko)
    {
        if (string.IsNullOrWhiteSpace(_txtVstup.Text) || !File.Exists(_txtVstup.Text))
        {
            MessageBox.Show(this, "Vyber prosím vstupní PDF soubor, který existuje.", "Chybí vstupní soubor",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (_zjistujiPole)
        {
            MessageBox.Show(this, "Ještě se zjišťují podpisová pole v dokumentu, počkej prosím chvilku.",
                "Chvilku strpení", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var jmeno = _txtNazevPole.Text.Trim();
        if (jmeno.Length == 0)
        {
            MessageBox.Show(this, "Zadej název pole.", "Chybí název pole", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtNazevPole.Focus();
            return;
        }
        if (jmeno.Contains('/'))
        {
            MessageBox.Show(this, "Název pole nesmí obsahovat lomítko, zvol jiný název.", "Neplatný název pole",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtNazevPole.Focus();
            return;
        }
        if (_infoOPdf != null && _infoOPdf.Pole.Any(p => string.Equals(p.Jmeno, jmeno, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, $"Pole s názvem {jmeno} už v dokumentu je, zvol jiný název.", "Název už existuje",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtNazevPole.Focus();
            return;
        }
        var popis = string.IsNullOrWhiteSpace(_txtPopisPole.Text) ? jmeno : _txtPopisPole.Text.Trim();
        if (string.IsNullOrWhiteSpace(_txtVystup.Text))
        {
            var dir = Path.GetDirectoryName(_txtVstup.Text) ?? "";
            _txtVystup.Text = Path.Combine(dir, Path.GetFileNameWithoutExtension(_txtVstup.Text) + "-pripraveno.pdf");
        }

        tlacitko.Enabled = false;
        _probihaOperace = true;
        var puvodniText = tlacitko.Text;
        tlacitko.Text = "Přidávám...";
        Oznameni.Oznamit(tlacitko, "Přidávám podpisové pole do dokumentu.");
        UseWaitCursor = true;
        try
        {
            var urceni = await UrcitPodpisAsync();
            if (urceni == null) return;
            if (!urceni.Viditelne)
            {
                Dialogy.Informace(this, "Vyber umístění nového pole",
                    "Pole se musí někam umístit. Vyber jednu z hotových poloh, výběr na náhledu, podle textu nebo vlastní umístění.");
                return;
            }

            var casti = urceni.FieldSpec.Split('/');
            if (casti.Length < 3)
            {
                Dialogy.Informace(this, "Pole se nepodařilo přidat", "Nepodařilo se určit umístění pole.");
                return;
            }

            var vystup = _txtVystup.Text;
            var vysledek = await PyHankoRunner.AddFieldAsync(_txtVstup.Text, vystup, casti[0], casti[1], jmeno, popis);
            if (!vysledek.Success)
            {
                Dialogy.Informace(this, "Pole se nepodařilo přidat",
                    string.IsNullOrWhiteSpace(vysledek.StdErr) ? "Pole se nepodařilo přidat." : vysledek.StdErr.Trim());
                return;
            }

            var bezStruktury = vysledek.StdOut.Contains("BEZ_STRUKTURY", StringComparison.Ordinal);
            var zprava = $"Pole „{jmeno}“ bylo přidáno na stranu {casti[0]}.\n\nDokument je uložený jako {vystup}."
                + (bezStruktury
                    ? "\n\nDokument nemá strukturu pro odečítač (není označkovaný), pole má proto jen název a popis."
                    : "\n\nPole je zapsané i ve struktuře dokumentu s popisem pro odečítač.")
                + "\n\nChceš-li přidat další pole, změň název, popis a umístění a znovu stiskni Přidat pole.";
            Dialogy.Informace(this, "Pole bylo přidáno", zprava);

            // další pole se přidá do už upraveného souboru
            _txtVstup.Text = vystup;
            await ZjistitPolePoVyberuAsync(vystup);
            _txtNazevPole.Text = UmisteniPodpisu.UnikatniJmenoPole(_infoOPdf);
            _txtPopisPole.Text = "Podpis";
            Oznameni.Oznamit(_txtNazevPole, $"Pole přidáno. V dokumentu je teď prázdných polí: {_infoOPdf?.Pole.Count(p => !p.Podepsane) ?? 0}.");
            _txtNazevPole.Focus();
        }
        catch (Exception ex)
        {
            DebugLog.Write($"PŘIDÁNÍ POLE SELHALO: {ex}");
            MessageBox.Show(this, ex.Message, "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            tlacitko.Text = puvodniText;
            tlacitko.Enabled = true;
            _probihaOperace = false;
        }
    }
}
