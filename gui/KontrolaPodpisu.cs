using System.Drawing.Imaging;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Podepisovac;

public sealed class PodrobnostiBoxu
{
    public int Strana { get; init; }
    public double X1 { get; init; }
    public double Y1 { get; init; }
    public double X2 { get; init; }
    public double Y2 { get; init; }
    public double PodilX0 { get; init; }
    public double PodilY0 { get; init; }
    public double PodilX1 { get; init; }
    public double PodilY1 { get; init; }
}

public sealed class VysledekIntegrity
{
    public bool Zjisteno { get; init; }
    public List<string> Problemy { get; init; } = new();
    public bool Ok => Zjisteno && Problemy.Count == 0;
}

public static class KontrolaPodpisu
{
    public const double PrahObsazeni = 0.004;

    public static PodrobnostiBoxu? ParseBoxPodrobne(string stdout)
    {
        var ci = CultureInfo.InvariantCulture;
        foreach (var raw in stdout.Split('\n'))
        {
            var casti = raw.TrimEnd('\r').Split('\t');
            if (casti.Length < 4 || casti[0] != "BOX") continue;

            var user = casti[2].Split(',');
            var podily = casti[3].Split(',');
            if (user.Length != 4 || podily.Length != 4 || !int.TryParse(casti[1], out var strana)) return null;

            try
            {
                return new PodrobnostiBoxu
                {
                    Strana = strana,
                    X1 = double.Parse(user[0], ci),
                    Y1 = double.Parse(user[1], ci),
                    X2 = double.Parse(user[2], ci),
                    Y2 = double.Parse(user[3], ci),
                    PodilX0 = double.Parse(podily[0], ci),
                    PodilY0 = double.Parse(podily[1], ci),
                    PodilX1 = double.Parse(podily[2], ci),
                    PodilY1 = double.Parse(podily[3], ci),
                };
            }
            catch (FormatException)
            {
                return null;
            }
        }
        return null;
    }

    public static PoleVPdf? NajitPrekryvPole(InfoOPdf? info, PodrobnostiBoxu box)
    {
        if (info == null) return null;
        foreach (var pole in info.Pole)
        {
            if (!pole.Viditelne || pole.Strana != box.Strana) continue;
            var sirka = Math.Min(box.X2, pole.X2) - Math.Max(box.X1, pole.X1);
            var vyska = Math.Min(box.Y2, pole.Y2) - Math.Max(box.Y1, pole.Y1);
            if (sirka > 1 && vyska > 1) return pole;
        }
        return null;
    }

    public static async Task<double> ZmerObsazeniAsync(PdfNahled nahled, int strana, double x0, double y0, double x1, double y1)
    {
        using var obraz = await nahled.VykreslitAsync(strana, 900);
        return ZmerObsazeni(obraz, x0, y0, x1, y1);
    }

    public static double ZmerObsazeni(Bitmap obraz, double x0, double y0, double x1, double y1)
    {
        var levy = Math.Clamp((int)Math.Floor(x0 * obraz.Width), 0, obraz.Width - 1);
        var horni = Math.Clamp((int)Math.Floor(y0 * obraz.Height), 0, obraz.Height - 1);
        var pravy = Math.Clamp((int)Math.Ceiling(x1 * obraz.Width), levy + 1, obraz.Width);
        var dolni = Math.Clamp((int)Math.Ceiling(y1 * obraz.Height), horni + 1, obraz.Height);
        var oblast = new Rectangle(levy, horni, pravy - levy, dolni - horni);

        var data = obraz.LockBits(oblast, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var radek = new byte[data.Stride];
            long tmavych = 0;
            for (var y = 0; y < data.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, radek, 0, data.Stride);
                for (var x = 0; x < data.Width; x++)
                {
                    var b = radek[x * 4];
                    var g = radek[x * 4 + 1];
                    var r = radek[x * 4 + 2];
                    if (0.299 * r + 0.587 * g + 0.114 * b < 225) tmavych++;
                }
            }
            return tmavych / (double)(data.Width * data.Height);
        }
        finally
        {
            obraz.UnlockBits(data);
        }
    }

    public static VysledekIntegrity ZkontrolovatIntegritu(string vystupOvereni)
    {
        var bloky = Regex.Split(vystupOvereni, @"(?m)^(?=Field \d+:)")
            .Where(b => b.StartsWith("Field ", StringComparison.Ordinal))
            .ToList();
        if (bloky.Count == 0)
            return new VysledekIntegrity { Zjisteno = false };

        var problemy = new List<string>();
        foreach (var blok in bloky)
        {
            var nazev = blok.Split('\n')[0].Trim().TrimEnd(':');
            if (!blok.Contains("cryptographically sound", StringComparison.Ordinal))
                problemy.Add($"{nazev}: kontrolní součet podpisu nesouhlasí, podpis je poškozený.");
            if (blok.Contains("incompatible with", StringComparison.Ordinal) || blok.Contains("illegitimate", StringComparison.Ordinal))
                problemy.Add($"{nazev}: dokument byl po tomto podpisu změněn způsobem, který podpis znehodnocuje.");
        }
        return new VysledekIntegrity { Zjisteno = true, Problemy = problemy };
    }
}
