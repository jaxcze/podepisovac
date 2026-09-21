using System.Globalization;

namespace Podepisovac;

public enum DruhUmisteni
{
    Neviditelne,
    ExistujiciPole,
    Predvolba,
    NaNahledu,
    PodleTextu,
    Vlastni,
}

public sealed class NalezenyText
{
    public int Strana { get; init; }
    public double X0 { get; init; }
    public double Y0 { get; init; }
    public double X1 { get; init; }
    public double Y1 { get; init; }
    public string Predchozi { get; init; } = "";
    public string Radek { get; init; } = "";

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Predchozi)
            ? $"Strana {Strana}: {Radek}"
            : $"Strana {Strana}: {Radek} (předtím: {Predchozi})";
}

public sealed class UmisteniPolozka
{
    public DruhUmisteni Druh { get; init; }
    public string Popis { get; init; } = "";
    public string? JmenoPole { get; init; }
    public string? Strana { get; init; }
    public string? Svisle { get; init; }
    public string? Vodorovne { get; init; }
    public double? SirkaPole { get; init; }
    public double? VyskaPole { get; init; }
    public bool Viditelne { get; init; }

    public override string ToString() => Popis;
}

public sealed class PoleVPdf
{
    public string Jmeno { get; init; } = "";
    public string Popis { get; init; } = "";
    public bool Podepsane { get; init; }
    public int Strana { get; init; }
    public bool Viditelne { get; init; }
    public double Sirka { get; init; }
    public double Vyska { get; init; }
    public double X1 { get; init; }
    public double Y1 { get; init; }
    public double X2 { get; init; }
    public double Y2 { get; init; }
}

public sealed class InfoOPdf
{
    public int Certifikace { get; init; }
    public int PocetStran { get; init; }
    public List<PoleVPdf> Pole { get; init; } = new();
}

public static class UmisteniPodpisu
{
    public static readonly string[] SvisleKlice = { "nahore", "stred", "dole" };
    public static readonly string[] SvislePopisy = { "Nahoře", "Uprostřed", "Dole" };
    public static readonly string[] VodorovneKlice = { "vlevo", "stred", "vpravo" };
    public static readonly string[] VodorovnePopisy = { "Vlevo", "Uprostřed", "Vpravo" };

    private static readonly (string Popis, string Strana, string Svisle, string Vodorovne)[] Predvolby =
    {
        ("Nové pole: poslední strana, dole vpravo", "posledni", "dole", "vpravo"),
        ("Nové pole: poslední strana, dole uprostřed", "posledni", "dole", "stred"),
        ("Nové pole: poslední strana, dole vlevo", "posledni", "dole", "vlevo"),
        ("Nové pole: první strana, dole vpravo", "1", "dole", "vpravo"),
        ("Nové pole: první strana, nahoře vpravo", "1", "nahore", "vpravo"),
    };

    public static InfoOPdf ParseInfo(string stdout)
    {
        var pocetStran = 0;
        var certifikace = 0;
        var pole = new List<PoleVPdf>();

        foreach (var raw in stdout.Split('\n'))
        {
            var casti = raw.TrimEnd('\r').Split('\t');
            if (casti.Length < 2) continue;

            if (casti[0] == "STRANKY" && int.TryParse(casti[1], out var n))
            {
                pocetStran = n;
            }
            else if (casti[0] == "CERTIFIKACE" && int.TryParse(casti[1], out var uroven))
            {
                certifikace = uroven;
            }
            else if (casti[0] == "POLE" && casti.Length >= 5)
            {
                int.TryParse(casti[3], out var strana);
                double sirka = 0, vyska = 0, rx1 = 0, ry1 = 0, rx2 = 0, ry2 = 0;
                if (casti.Length >= 6)
                {
                    var rect = casti[5].Split(',');
                    if (rect.Length == 4
                        && double.TryParse(rect[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x1)
                        && double.TryParse(rect[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y1)
                        && double.TryParse(rect[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x2)
                        && double.TryParse(rect[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y2))
                    {
                        sirka = Math.Abs(x2 - x1);
                        vyska = Math.Abs(y2 - y1);
                        rx1 = Math.Min(x1, x2);
                        ry1 = Math.Min(y1, y2);
                        rx2 = Math.Max(x1, x2);
                        ry2 = Math.Max(y1, y2);
                    }
                }
                pole.Add(new PoleVPdf
                {
                    Jmeno = casti[1],
                    Popis = casti.Length >= 7 ? casti[6] : "",
                    Podepsane = casti[2] == "PODEPSANE",
                    Strana = strana,
                    Viditelne = casti[4] == "ANO",
                    Sirka = sirka,
                    Vyska = vyska,
                    X1 = rx1,
                    Y1 = ry1,
                    X2 = rx2,
                    Y2 = ry2,
                });
            }
        }

        return new InfoOPdf { PocetStran = pocetStran, Certifikace = certifikace, Pole = pole };
    }

    public static readonly string[] SmerKlice = { "pod", "nad", "vpravo", "vlevo" };
    public static readonly string[] SmerPopisy =
    {
        "Pod nalezený text", "Nad nalezený text", "Vpravo od nalezeného textu", "Vlevo od nalezeného textu",
    };

    public static (List<NalezenyText> Nalezy, int Celkem) ParseNalezy(string stdout)
    {
        var ci = CultureInfo.InvariantCulture;
        var nalezy = new List<NalezenyText>();
        var celkem = 0;
        foreach (var raw in stdout.Split('\n'))
        {
            var casti = raw.TrimEnd('\r').Split('\t');
            if (casti.Length >= 2 && casti[0] == "NALEZ_CELKEM")
            {
                int.TryParse(casti[1], out celkem);
                continue;
            }
            if (casti.Length < 5 || casti[0] != "NALEZ") continue;

            var s = casti[2].Split(',');
            if (s.Length != 4 || !int.TryParse(casti[1], out var strana)) continue;
            try
            {
                nalezy.Add(new NalezenyText
                {
                    Strana = strana,
                    X0 = double.Parse(s[0], ci),
                    Y0 = double.Parse(s[1], ci),
                    X1 = double.Parse(s[2], ci),
                    Y1 = double.Parse(s[3], ci),
                    Predchozi = casti[3],
                    Radek = casti[4],
                });
            }
            catch (FormatException)
            {
                // řádek s neplatnou souřadnicí přeskočit
            }
        }
        return (nalezy, celkem);
    }

    public static string? ParseBox(string stdout)
    {
        foreach (var raw in stdout.Split('\n'))
        {
            var casti = raw.TrimEnd('\r').Split('\t');
            if (casti.Length >= 3 && casti[0] == "BOX")
                return $"{casti[1]}/{casti[2]}";
        }
        return null;
    }

    private static string Nazev(PoleVPdf p) => string.IsNullOrWhiteSpace(p.Popis) ? p.Jmeno : p.Popis;

    /// <summary>Technický název pole odvozený z popisu: bez diakritiky, mezery a interpunkce nahrazené podtržítkem.</summary>
    public static string NazevZPopisu(string popis, IEnumerable<string> pouzita)
    {
        var rozlozeny = popis.Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder();
        foreach (var ch in rozlozeny)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(ch) && ch < 128 ? ch : '_');
        }
        var zaklad = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
        if (zaklad.Length == 0) zaklad = "Podpis";
        if (zaklad.Length > 60) zaklad = zaklad[..60].TrimEnd('_');

        var obsazena = new HashSet<string>(pouzita, StringComparer.OrdinalIgnoreCase);
        var nazev = zaklad;
        for (var i = 2; obsazena.Contains(nazev); i++) nazev = $"{zaklad}_{i}";
        return nazev;
    }

    public static List<UmisteniPolozka> Sestavit(InfoOPdf? info)
    {
        var polozky = new List<UmisteniPolozka>();
        var certifikace = info?.Certifikace ?? 0;

        // Certifikace bez dalších změn: nejde podepsat vůbec, nenabídne se nic.
        if (certifikace == 1) return polozky;

        if (info != null)
        {
            foreach (var p in info.Pole.Where(p => !p.Podepsane))
            {
                var popis = p.Viditelne && p.Strana > 0
                    ? $"Existující pole „{Nazev(p)}“ na straně {p.Strana}"
                    : p.Viditelne
                        ? $"Existující pole „{Nazev(p)}“"
                        : $"Existující neviditelné pole „{p.Jmeno}“";
                polozky.Add(new UmisteniPolozka
                {
                    Druh = DruhUmisteni.ExistujiciPole,
                    Popis = popis,
                    JmenoPole = p.Jmeno,
                    Viditelne = p.Viditelne,
                    SirkaPole = p.Sirka > 0 ? p.Sirka : null,
                    VyskaPole = p.Vyska > 0 ? p.Vyska : null,
                });
            }
        }

        polozky.Add(new UmisteniPolozka
        {
            Druh = DruhUmisteni.Neviditelne,
            Popis = "Neviditelný podpis (bez zobrazení)",
            Viditelne = false,
        });

        // Certifikovaný dokument: nové viditelné pole by certifikaci znehodnotilo, nenabídne se.
        if (certifikace > 1) return polozky;

        foreach (var (popis, strana, svisle, vodorovne) in Predvolby)
        {
            polozky.Add(new UmisteniPolozka
            {
                Druh = DruhUmisteni.Predvolba,
                Viditelne = true,
                Popis = popis,
                Strana = strana,
                Svisle = svisle,
                Vodorovne = vodorovne,
            });
        }

        polozky.Add(new UmisteniPolozka
        {
            Druh = DruhUmisteni.NaNahledu,
            Viditelne = true,
            Popis = "Vybrat na náhledu stránky (klikáním nebo šipkami)",
        });

        polozky.Add(new UmisteniPolozka
        {
            Druh = DruhUmisteni.PodleTextu,
            Viditelne = true,
            Popis = "Podle textu v dokumentu (najít text a vybrat směr)",
        });

        polozky.Add(new UmisteniPolozka
        {
            Druh = DruhUmisteni.Vlastni,
            Viditelne = true,
            Popis = "Vlastní umístění (strana a poloha)",
        });

        return polozky;
    }

    public static string PopisNalezu(InfoOPdf info)
    {
        var prazdna = info.Pole.Count(p => !p.Podepsane);
        var podepsana = info.Pole.Count(p => p.Podepsane);

        if (info.Certifikace == 1)
            return "Dokument je certifikovaný tak, že nedovoluje žádné další změny, proto ho podepsat nejde. "
                + "Nabídka umístění je prázdná.";

        if (info.Certifikace > 1)
        {
            var moznosti = prazdna > 0
                ? $"Nabízí se {(prazdna == 1 ? "jediné prázdné podpisové pole" : "prázdná podpisová pole")} a neviditelný podpis."
                : "Nabízí se jen neviditelný podpis, protože dokument nemá žádné prázdné podpisové pole.";
            return "Dokument je certifikovaný autorem. Nové viditelné razítko na stránce by jeho certifikaci zneplatnilo, "
                + "proto se nenabízí. " + moznosti;
        }

        var text = prazdna switch
        {
            0 => "Dokument nemá žádné prázdné podpisové pole. Vyber některou z nabízených poloh, nebo podepiš neviditelně.",
            1 => "Dokument obsahuje 1 prázdné podpisové pole, je předvybrané.",
            <= 4 => $"Dokument obsahuje {prazdna} prázdná podpisová pole, první je předvybrané.",
            _ => $"Dokument obsahuje {prazdna} prázdných podpisových polí, první je předvybrané.",
        };

        if (podepsana > 0)
            text += podepsana == 1
                ? " Jedno pole je už podepsané, to se nenabízí."
                : $" {podepsana} polí je už podepsaných, ta se nenabízejí.";

        return text;
    }

    public static string UnikatniJmenoPole(InfoOPdf? info)
    {
        if (info == null)
            return Settings.FieldNamePrefix + Guid.NewGuid().ToString("N")[..4];

        var pouzita = new HashSet<string>(info.Pole.Select(p => p.Jmeno), StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++)
        {
            var jmeno = Settings.FieldNamePrefix + i;
            if (!pouzita.Contains(jmeno)) return jmeno;
        }
    }
}
