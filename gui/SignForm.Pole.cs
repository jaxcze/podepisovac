namespace Podepisovac;

public partial class SignForm
{
    private readonly RadioButton _rbPripravaPoli = new() { Text = "&Jen připravit podpisová pole (nepodepisovat)", AutoSize = true };
    private readonly TextBox _txtPopisPole = new() { Dock = DockStyle.Fill, Text = "Podpis" };
    private GroupBox _grpNovePole = null!;
    private GroupBox _grpDetails = null!;

    private GroupBox BuildNovePoleGroup()
    {
        var grp = new GroupBox { Text = "Nové podpisové pole", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8), Visible = false };
        var tbl = FormHelpers.NewFieldTable();
        const string napovedaPopis =
            "Popis pole čte odečítač, když se v prohlížeči PDF dostane na toto pole, a vidí ho i ten, kdo bude podepisovat, "
            + "v seznamu polí. Má říct, kdo se sem má podepsat, například Podpis smluvní strany A, objednatele. "
            + "Každé pole potřebuje jiný popis. Z popisu se automaticky vytvoří i technický název pole.";

        FormHelpers.AddRow(tbl, "Popis pole:", _txtPopisPole, null, "Popis podpisového pole");
        _txtPopisPole.AccessibleDescription = napovedaPopis;
        PridatNapovedu(tbl, napovedaPopis);

        var poznamka = new Label
        {
            Text = "Umístění pole vyber v nabídce výše. Pole se do dokumentu přidá, ale nepodepíše. "
                + "Můžeš přidat další pole s jiným popisem, tlačítko Přidat pole pracuje vždy nad naposledy uloženým souborem.",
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
        var popis = _txtPopisPole.Text.Trim();
        if (popis.Length == 0)
        {
            MessageBox.Show(this, "Zadej popis pole, například Podpis smluvní strany A.", "Chybí popis pole",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtPopisPole.Focus();
            return;
        }
        if (_infoOPdf != null && _infoOPdf.Pole.Any(p => string.Equals(p.Popis, popis, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "Pole se stejným popisem už v dokumentu je. Zvol jiný popis, aby se pole daly rozlišit.",
                "Popis už existuje", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtPopisPole.Focus();
            return;
        }
        var jmeno = UmisteniPodpisu.NazevZPopisu(popis, _infoOPdf?.Pole.Select(p => p.Jmeno) ?? Enumerable.Empty<string>());
        if (string.IsNullOrWhiteSpace(_txtVystup.Text))
        {
            var dir = Path.GetDirectoryName(_txtVstup.Text) ?? "";
            _txtVystup.Text = Path.Combine(dir, Path.GetFileNameWithoutExtension(_txtVstup.Text) + "-pripraveno.pdf");
        }

        var puvodniText = tlacitko.Text;
        ZacitPraci(tlacitko, "Přidávám...", "Kontroluji umístění pole v dokumentu.");
        UseWaitCursor = true;
        try
        {
            var urceni = await UrcitPodpisAsync();
            if (urceni == null)
            {
                _konecStav = "Přidání pole bylo zrušeno, dokument se nezměnil.";
                return;
            }
            NastavKrok("Přidávám podpisové pole do dokumentu, počkejte prosím.");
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
            var zprava = $"Pole „{popis}“ bylo přidáno na stranu {casti[0]}. Technický název pole je {jmeno}.\n\nDokument je uložený jako {vystup}."
                + (bezStruktury
                    ? "\n\nDokument nemá strukturu pro odečítač (není označkovaný), pole má proto jen název a popis."
                    : "\n\nPole je zapsané i ve struktuře dokumentu s popisem pro odečítač.")
                + "\n\nChceš-li přidat další pole, změň popis a umístění a znovu stiskni Přidat pole.";
            _konecStav = $"Pole „{popis}“ bylo přidáno. Dokument je uložený jako {vystup}.";
            Dialogy.Informace(this, "Pole bylo přidáno", zprava);

            // další pole se přidá do už upraveného souboru
            _txtVstup.Text = vystup;
            await ZjistitPolePoVyberuAsync(vystup);
            _txtPopisPole.Text = "Podpis";
            Oznameni.Oznamit(_txtPopisPole, $"Pole přidáno. V dokumentu je teď prázdných polí: {_infoOPdf?.Pole.Count(p => !p.Podepsane) ?? 0}.");
            _txtPopisPole.Focus();
            _txtPopisPole.SelectAll();
        }
        catch (Exception ex)
        {
            DebugLog.Write($"PŘIDÁNÍ POLE SELHALO: {ex}");
            MessageBox.Show(this, ex.Message, "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            KonecPrace(tlacitko, puvodniText);
        }
    }
}
