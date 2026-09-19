namespace Podepisovac;

public partial class SignForm
{
    private bool OverCertifikaci(UmisteniPolozka? polozka)
    {
        var uroven = _infoOPdf?.Certifikace ?? 0;
        if (uroven <= 0) return true;

        if (uroven == 1)
        {
            MessageBox.Show(this,
                "Dokument je certifikovaný tak, že už nedovoluje žádné další změny. Přidáním dalšího podpisu by se původní "
                + "podpis stal neplatným, proto tenhle dokument podepsat nejde.",
                "Dokument nelze dál podepsat", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        if (polozka is { Viditelne: true } && polozka.Druh != DruhUmisteni.ExistujiciPole)
        {
            MessageBox.Show(this,
                "Dokument je certifikovaný. Přidání nového viditelného razítka na stránku by původní certifikační podpis "
                + "znehodnotilo. Můžeš ale podepsat neviditelným podpisem, nebo do už existujícího prázdného podpisového pole. "
                + "Vyber jednu z těchto možností v nabídce \"Kam podpis umístit\" na kartě Podpis.",
                "Dokument je certifikovaný", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        return true;
    }

    private async Task<RunResult?> ZkontrolovatPolohuAsync(RunResult box, NavrhRazitka navrh)
    {
        var podrobnosti = KontrolaPodpisu.ParseBoxPodrobne(box.StdOut);
        if (podrobnosti == null) return box;

        var prekrytePole = KontrolaPodpisu.NajitPrekryvPole(_infoOPdf, podrobnosti);

        PdfNahled? nahled = null;
        var obsazeni = 0.0;
        try
        {
            nahled = await PdfNahled.OtevritAsync(_txtVstup.Text);
            nahled.Kalibrace = DeviceDpi / 96.0;
            obsazeni = await KontrolaPodpisu.ZmerObsazeniAsync(
                nahled, podrobnosti.Strana, podrobnosti.PodilX0, podrobnosti.PodilY0, podrobnosti.PodilX1, podrobnosti.PodilY1);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"KONTROLA PŘEKRYTÍ SELHALA: {ex}");
            nahled = null;
        }

        var prekryvaText = obsazeni > KontrolaPodpisu.PrahObsazeni;
        if (prekrytePole == null && !prekryvaText) return box;

        var duvod = prekrytePole != null
            ? $"Razítko by překrylo podpisové pole „{prekrytePole.Jmeno}“ na straně {podrobnosti.Strana}."
            : $"Razítko by překrylo text nebo obrázek na straně {podrobnosti.Strana}.";

        RunResult? volne = null;
        string? popisVolneho = null;
        if (nahled != null)
        {
            (volne, popisVolneho) = await NajitVolneMistoAsync(nahled, podrobnosti, navrh);
        }

        if (volne != null)
        {
            if (prekrytePole != null)
            {
                var odpoved = MessageBox.Show(this,
                    duvod + $"\n\nNašlo se volné místo ({popisVolneho}). Ano = použít ho, Ne = zrušit podepisování.",
                    "Razítko by se překrylo", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                return odpoved == DialogResult.Yes ? volne : null;
            }

            var volba = MessageBox.Show(this,
                duvod + $"\n\nNašlo se volné místo ({popisVolneho}).\n\n"
                + "Ano = použít volné místo\nNe = podepsat na vybrané místo i tak\nStorno = zrušit podepisování",
                "Razítko by se překrylo", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1);
            return volba switch
            {
                DialogResult.Yes => volne,
                DialogResult.No => box,
                _ => null,
            };
        }

        if (prekrytePole != null)
        {
            MessageBox.Show(this,
                duvod + "\n\nNa stránce se nenašlo volné místo. Vyber jiné umístění, nebo jinou stranu.",
                "Razítko by se překrylo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        var pokracovat = MessageBox.Show(this,
            duvod + "\n\nNa stránce se nenašlo volné místo. Podepsat na vybrané místo přesto?",
            "Razítko by se překrylo", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        return pokracovat == DialogResult.Yes ? box : null;
    }

    private async Task<(RunResult? Box, string? Popis)> NajitVolneMistoAsync(
        PdfNahled nahled, PodrobnostiBoxu puvodni, NavrhRazitka navrh)
    {
        var sirka = puvodni.PodilX1 - puvodni.PodilX0;
        var vyska = puvodni.PodilY1 - puvodni.PodilY0;
        var okraj = 0.04;

        var kandidati = new List<(double X, double Y, string Popis)>();

        var stredX = (puvodni.PodilX0 + puvodni.PodilX1) / 2;
        var stredY = (puvodni.PodilY0 + puvodni.PodilY1) / 2;
        for (var k = 1; k <= 20; k++)
        {
            var y = stredY - k * 0.03;
            if (y - vyska / 2 < okraj) break;
            kandidati.Add((stredX, y, "kousek výš na stejné straně"));
        }

        foreach (var (svisle, y) in new[] { ("dole", 1 - okraj - vyska / 2), ("nahoře", okraj + vyska / 2), ("uprostřed", 0.5) })
        {
            foreach (var (vodorovne, x) in new[] { ("vpravo", 1 - okraj - sirka / 2), ("uprostřed", 0.5), ("vlevo", okraj + sirka / 2) })
                kandidati.Add((x, y, $"{svisle} {vodorovne}"));
        }

        var zkusenoDotazu = 0;
        foreach (var (x, y, popis) in kandidati)
        {
            if (x - sirka / 2 < 0 || x + sirka / 2 > 1 || y - vyska / 2 < 0 || y + vyska / 2 > 1) continue;

            double obsazeni;
            try
            {
                obsazeni = await KontrolaPodpisu.ZmerObsazeniAsync(
                    nahled, puvodni.Strana, x - sirka / 2, y - vyska / 2, x + sirka / 2, y + vyska / 2);
            }
            catch
            {
                return (null, null);
            }
            if (obsazeni > KontrolaPodpisu.PrahObsazeni) continue;

            if (zkusenoDotazu++ >= 6) break;
            var box = await PyHankoRunner.ComputeBoxFromPointAsync(
                _txtVstup.Text, puvodni.Strana, x, y, navrh.Sirka, navrh.Vyska);
            if (!box.Success) continue;

            var podrobnosti = KontrolaPodpisu.ParseBoxPodrobne(box.StdOut);
            if (podrobnosti == null || KontrolaPodpisu.NajitPrekryvPole(_infoOPdf, podrobnosti) != null) continue;

            return (box, $"strana {puvodni.Strana}, {popis}");
        }

        return (null, null);
    }
}
