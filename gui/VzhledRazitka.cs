using System.Globalization;
using System.Text;

namespace Podepisovac;

public sealed class NastaveniVzhledu
{
    public bool Jmeno { get; init; } = true;
    public bool Datum { get; init; } = true;
    public bool Duvod { get; init; } = true;
    public bool Misto { get; init; } = true;
    public string VlastniText { get; init; } = "";
    public int VelikostPisma { get; init; } = 9;
    public string? ObrazekPozadi { get; init; }
}

public sealed class NavrhRazitka
{
    public string Yaml { get; init; } = "";
    public double Sirka { get; init; }
    public double Vyska { get; init; }
    public bool ChybiPismo { get; init; }
    public List<string> Radky { get; init; } = new();
}

public static class VzhledRazitka
{
    public const string NazevStylu = "podepisovac";

    private const double PrumernaSirkaZnaku = 0.52;
    private const int OdhadDelkyJmena = 32;
    private const int OdhadDelkyData = 22;
    private const double VodorovnyOkraj = 24;
    private const double SvislyOkraj = 18;

    private static readonly string[] KandidatiPisma = { "arial.ttf", "segoeui.ttf", "tahoma.ttf", "calibri.ttf", "verdana.ttf" };

    public static string? NajitPismo()
    {
        var slozka = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        foreach (var kandidat in KandidatiPisma)
        {
            var cesta = Path.Combine(slozka, kandidat);
            if (File.Exists(cesta)) return cesta;
        }
        return null;
    }

    public static NavrhRazitka Sestavit(NastaveniVzhledu n, string? duvod, string? misto, double? pevnaSirka)
    {
        var pismo = NajitPismo();
        var velikost = Math.Clamp(n.VelikostPisma, 6, 24);

        var sirka = pevnaSirka ?? Math.Clamp(PrumernaSirkaZnaku * velikost * 46 + VodorovnyOkraj, 220, 340);
        var znakuNaRadek = Math.Max(24, (int)((sirka - VodorovnyOkraj) / (PrumernaSirkaZnaku * velikost)));

        var radky = new List<string>();
        if (n.Jmeno) radky.Add("Podepsal(a): %(signer)s");
        if (n.Datum) radky.Add("Datum: %(ts)s");
        if (n.Duvod && !string.IsNullOrWhiteSpace(duvod))
            radky.AddRange(Zalomit("Důvod: ", duvod.Trim(), znakuNaRadek));
        if (n.Misto && !string.IsNullOrWhiteSpace(misto))
            radky.AddRange(Zalomit("Místo: ", misto.Trim(), znakuNaRadek));
        if (!string.IsNullOrWhiteSpace(n.VlastniText))
        {
            foreach (var radek in n.VlastniText.Replace("\r", "").Split('\n'))
                if (!string.IsNullOrWhiteSpace(radek))
                    radky.AddRange(Zalomit("", radek.Trim(), znakuNaRadek));
        }
        if (radky.Count == 0) radky.Add("Elektronicky podepsáno");

        var odstup = velikost + 2;
        var vyska = radky.Count * odstup + SvislyOkraj;

        return new NavrhRazitka
        {
            Yaml = VytvorYaml(radky, velikost, odstup, pismo, n.ObrazekPozadi),
            Sirka = Math.Ceiling(sirka),
            Vyska = Math.Ceiling(vyska),
            ChybiPismo = pismo == null,
            Radky = radky,
        };
    }

    public static IEnumerable<string> Zalomit(string popisek, string hodnota, int znakuNaRadek)
    {
        var vysledek = new List<string>();
        var aktualni = new StringBuilder(popisek);
        var maSlovo = false;

        foreach (var slovo in hodnota.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var zbytek = slovo;
            while (true)
            {
                var potrebne = aktualni.Length + (maSlovo ? 1 : 0) + zbytek.Length;
                if (potrebne <= znakuNaRadek)
                {
                    if (maSlovo) aktualni.Append(' ');
                    aktualni.Append(zbytek);
                    maSlovo = true;
                    break;
                }
                if (maSlovo)
                {
                    vysledek.Add(EscapujProcenta(aktualni.ToString()));
                    aktualni.Clear();
                    maSlovo = false;
                    continue;
                }
                var misto = Math.Max(1, znakuNaRadek - aktualni.Length);
                aktualni.Append(zbytek.AsSpan(0, Math.Min(misto, zbytek.Length)));
                vysledek.Add(EscapujProcenta(aktualni.ToString()));
                aktualni.Clear();
                zbytek = zbytek.Length > misto ? zbytek[misto..] : "";
                if (zbytek.Length == 0) break;
            }
        }

        if (aktualni.Length > 0) vysledek.Add(EscapujProcenta(aktualni.ToString()));
        return vysledek;
    }

    private static string EscapujProcenta(string text) => text.Replace("%", "%%");

    private static string VytvorYaml(List<string> radky, int velikost, int odstup, string? pismo, string? obrazek)
    {
        var sb = new StringBuilder();
        sb.AppendLine("stamp-styles:");
        sb.AppendLine($"  {NazevStylu}:");
        sb.AppendLine("    type: text");
        sb.AppendLine("    border-width: 1");
        sb.AppendLine($"    stamp-text: {YamlText(string.Join("\n", radky))}");
        sb.AppendLine($"    timestamp-format: {YamlText("%d. %m. %Y %H:%M:%S")}");
        sb.AppendLine("    text-box-style:");
        if (pismo != null) sb.AppendLine($"      font: {YamlText(pismo.Replace('\\', '/'))}");
        sb.AppendLine($"      font-size: {velikost.ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine($"      leading: {odstup.ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine("    inner-content-layout:");
        sb.AppendLine("      x-align: left");
        sb.AppendLine("      y-align: mid");
        sb.AppendLine("      margins:");
        sb.AppendLine("        left: 6");
        sb.AppendLine("        right: 6");
        sb.AppendLine("        top: 4");
        sb.AppendLine("        bottom: 4");
        if (!string.IsNullOrWhiteSpace(obrazek))
        {
            sb.AppendLine($"    background: {YamlText(obrazek.Replace('\\', '/'))}");
            sb.AppendLine("    background-opacity: 0.35");
        }
        return sb.ToString();
    }

    private static string YamlText(string text)
    {
        var sb = new StringBuilder("\"");
        foreach (var znak in text)
        {
            switch (znak)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (znak < ' ') break;
                    sb.Append(znak);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    public static double OdhadDelkyRadku(int znaku, int velikost) => znaku * PrumernaSirkaZnaku * velikost;

    public static int OdhadZnakuJmena => OdhadDelkyJmena;
    public static int OdhadZnakuData => OdhadDelkyData;
}
