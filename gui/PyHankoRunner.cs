using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Podepisovac;

public sealed class DeviceInfo
{
    public string? Reader { get; init; }
    public string? Token { get; init; }
    public List<string> CertLabels { get; init; } = new();
}

public sealed class ParametryPodpisu
{
    public string FieldSpec { get; init; } = "";
    public string? Duvod { get; init; }
    public string? Misto { get; init; }
    public string? KonfiguraceStylu { get; init; }
    public NastaveniPlatnosti Platnost { get; init; } = new();
}

public enum RezimDuvery
{
    PostSignum,
    SeznamCr,
    SeznamyEu,
}

public sealed class RunResult
{
    public int ExitCode { get; init; }
    public string StdOut { get; init; } = "";
    public string StdErr { get; init; } = "";
    public bool Success => ExitCode == 0;
}

public static class PyHankoRunner
{
    public static string SignExePath =>
        Path.Combine(AppContext.BaseDirectory, "pyhanko-standalone.exe");

    public static string ListCertsExePath =>
        Path.Combine(AppContext.BaseDirectory, "pyhanko-list-certs.exe");

    private static async Task<RunResult> RunAsync(
        string exePath, string[] args, string? pin = null, string? qpin = null)
    {
        var vysledek = await RunJedenAsync(exePath, args, pin, qpin);

        // PDF z Wordu a některých dalších programů má smíšenou strukturu odkazů (hybrid-reference).
        // pyHanko ji ve výchozím přísném režimu odmítne, ale s přepínačem --no-strict-syntax podepíše i ověří správně.
        if (JeChybaHybridnihoPdf(vysledek) && !args.Contains("--no-strict-syntax"))
        {
            var tolerantni = VlozitTolerantniRezim(args);
            if (tolerantni != null)
            {
                DebugLog.Write("PDF má smíšenou strukturu odkazů, opakuji v tolerantním režimu (--no-strict-syntax).");
                return await RunJedenAsync(exePath, tolerantni, pin, qpin);
            }
        }
        return vysledek;
    }

    private static bool JeChybaHybridnihoPdf(RunResult r) =>
        r.StdErr.Contains("hybrid", StringComparison.OrdinalIgnoreCase)
        || r.StdOut.Contains("hybrid", StringComparison.OrdinalIgnoreCase);

    private static string[]? VlozitTolerantniRezim(string[] args)
    {
        var seznam = args.ToList();
        var i = seznam.IndexOf("addsig");
        if (i < 0) i = seznam.IndexOf("validate");
        if (i < 0) return null;
        seznam.Insert(i + 1, "--no-strict-syntax");
        return seznam.ToArray();
    }

    private static async Task<RunResult> RunJedenAsync(
        string exePath, string[] args, string? pin = null, string? qpin = null)
    {
        if (!File.Exists(exePath))
            throw new FileNotFoundException(
                $"Nástroj {Path.GetFileName(exePath)} nebyl nalezen vedle této aplikace.",
                exePath);

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        psi.Environment["PYTHONUTF8"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        if (pin != null) psi.Environment["PYHANKO_PKCS11_PIN"] = pin;
        if (qpin != null) psi.Environment["PYHANKO_PKCS11_SIGNING_PIN"] = qpin;

        DebugLog.Write(
            $"SPOUŠTÍM: {exePath}\n"
            + $"  WorkingDirectory: {psi.WorkingDirectory}\n"
            + $"  Argumenty: {string.Join(" | ", args)}\n"
            + $"  PYHANKO_PKCS11_PIN nastaven: {pin != null}\n"
            + $"  PYHANKO_PKCS11_SIGNING_PIN nastaven: {qpin != null}");

        using var proc = new Process { StartInfo = psi };
        proc.Start();
        proc.StandardInput.Close();

        var stdOutTask = proc.StandardOutput.ReadToEndAsync();
        var stdErrTask = proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();

        var result = new RunResult
        {
            ExitCode = proc.ExitCode,
            StdOut = await stdOutTask,
            StdErr = await stdErrTask,
        };

        DebugLog.Write(
            $"VÝSLEDEK: exit kód {result.ExitCode}\n"
            + $"  STDOUT:\n{Indent(result.StdOut)}\n"
            + $"  STDERR:\n{Indent(result.StdErr)}");

        return result;
    }

    private static string Indent(string text) =>
        string.Join('\n', text.Split('\n').Select(l => "    " + l));

    private static List<string> ZakladPodpisu(ParametryPodpisu p)
    {
        var args = new List<string>();
        if (p.KonfiguraceStylu != null)
        {
            args.Add("--config");
            args.Add(p.KonfiguraceStylu);
        }
        args.AddRange(new[] { "sign", "addsig", "--field", p.FieldSpec });
        if (p.KonfiguraceStylu != null)
        {
            args.Add("--style-name");
            args.Add(VzhledRazitka.NazevStylu);
        }
        if (!string.IsNullOrWhiteSpace(p.Duvod))
        {
            args.Add("--reason");
            args.Add(p.Duvod);
        }
        if (!string.IsNullOrWhiteSpace(p.Misto))
        {
            args.Add("--location");
            args.Add(p.Misto);
        }
        PlatnostPodpisu.PridatArgumenty(args, p.Platnost);
        return args;
    }

    public static Task<RunResult> SignAsync(
        string inputPdf,
        string outputPdf,
        string pkcs11Lib,
        string certLabel,
        string pin,
        ParametryPodpisu parametry)
    {
        var args = ZakladPodpisu(parametry);
        args.Add("pkcs11");
        args.Add("--lib");
        args.Add(pkcs11Lib);
        args.Add("--cert-label");
        args.Add(certLabel);
        args.Add(inputPdf);
        args.Add(outputPdf);

        return RunAsync(SignExePath, args.ToArray(), pin: pin);
    }

    public static async Task<RunResult> SignP12Async(
        string inputPdf,
        string outputPdf,
        string p12Path,
        string password,
        ParametryPodpisu parametry)
    {
        var passFile = Path.Combine(Path.GetTempPath(), $"podepisovac-p12-{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(passFile, password + "\n", new UTF8Encoding(false));

            var args = ZakladPodpisu(parametry);
            args.Add("pkcs12");
            args.Add("--passfile");
            args.Add(passFile);
            args.Add(inputPdf);
            args.Add(outputPdf);
            args.Add(p12Path);

            return await RunAsync(SignExePath, args.ToArray());
        }
        finally
        {
            try { File.Delete(passFile); } catch { /* dočasný soubor s heslem, smazat i za cenu selhání */ }
        }
    }

    public static Task<RunResult> ValidateAsync(string pdfPath, RezimDuvery rezim = RezimDuvery.PostSignum)
    {
        var args = new List<string> { "sign", "validate", "--pretty-print" };
        switch (rezim)
        {
            case RezimDuvery.PostSignum:
                args.AddRange(new[] { "--trust", Settings.PostSignumRootPem });
                break;
            case RezimDuvery.SeznamCr:
                args.AddRange(new[] { "--eutl-territories", "CZ", "--eutl-force-redownload" });
                break;
            case RezimDuvery.SeznamyEu:
                args.AddRange(new[] { "--eutl-all", "--eutl-force-redownload" });
                break;
        }
        args.AddRange(new[] { "--other-certs", Settings.PostSignumSub4Pem, "--other-certs", Settings.PostSignumSub5Pem });
        args.Add(pdfPath);
        return RunAsync(SignExePath, args.ToArray());
    }

    public static Task<RunResult> VersionAsync()
    {
        return RunAsync(SignExePath, new[] { "--version" });
    }

    public static Task<RunResult> ListFieldsAsync(string pdfPath)
    {
        return RunAsync(SignExePath, new[] { "podepisovac-pole", pdfPath });
    }

    private static string Cislo(double hodnota) => hodnota.ToString("0.####", CultureInfo.InvariantCulture);

    public static Task<RunResult> ComputeBoxAsync(
        string pdfPath, string strana, string svisle, string vodorovne, double? sirka = null, double? vyska = null)
    {
        var args = new List<string> { "podepisovac-pole", "--box", pdfPath, strana, svisle, vodorovne };
        if (sirka != null && vyska != null)
        {
            args.Add(Cislo(sirka.Value));
            args.Add(Cislo(vyska.Value));
        }
        return RunAsync(SignExePath, args.ToArray());
    }

    public static Task<RunResult> AddFieldAsync(
        string vstup, string vystup, string strana, string box, string jmeno, string popis)
    {
        return RunAsync(SignExePath, new[] { "podepisovac-pole", "--pridej-pole", vstup, vystup, strana, box, jmeno, popis });
    }

    public static Task<RunResult> FindTextAsync(string pdfPath, string hledanyText)
    {
        return RunAsync(SignExePath, new[] { "podepisovac-pole", "--najdi-text", pdfPath, hledanyText });
    }

    public static Task<RunResult> ComputeBoxFromTextAsync(
        string pdfPath, NalezenyText nalez, string smer, double? sirka = null, double? vyska = null, string? zarovnani = null)
    {
        var args = new List<string>
        {
            "podepisovac-pole", "--box-u-textu", pdfPath, nalez.Strana.ToString(CultureInfo.InvariantCulture),
            Cislo(nalez.X0), Cislo(nalez.Y0), Cislo(nalez.X1), Cislo(nalez.Y1), smer,
        };
        if (sirka != null && vyska != null)
        {
            args.Add(Cislo(sirka.Value));
            args.Add(Cislo(vyska.Value));
        }
        if (zarovnani != null) args.Add(zarovnani);
        return RunAsync(SignExePath, args.ToArray());
    }

    public static Task<RunResult> ComputeBoxFromPointAsync(
        string pdfPath, int strana, double podilX, double podilY, double? sirka = null, double? vyska = null)
    {
        var args = new List<string>
        {
            "podepisovac-pole", "--box-bod", pdfPath, strana.ToString(CultureInfo.InvariantCulture), Cislo(podilX), Cislo(podilY),
        };
        if (sirka != null && vyska != null)
        {
            args.Add(Cislo(sirka.Value));
            args.Add(Cislo(vyska.Value));
        }
        return RunAsync(SignExePath, args.ToArray());
    }

    public static Task<RunResult> ListCertLabelsAsync(string pkcs11Lib)
    {
        return RunAsync(ListCertsExePath, new[] { pkcs11Lib });
    }

    public static DeviceInfo ParseDeviceInfo(string stdout)
    {
        var info = new DeviceInfo();
        string? reader = null;
        string? token = null;
        var certs = new List<string>();

        foreach (var raw in stdout.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var tabIndex = line.IndexOf('\t');
            if (tabIndex < 0) continue;
            var key = line[..tabIndex];
            var value = line[(tabIndex + 1)..].Trim();

            switch (key)
            {
                case "CTECKA": reader = value; break;
                case "KARTA": token = value; break;
                case "CERT": if (value.Length > 0) certs.Add(value); break;
            }
        }

        return new DeviceInfo { Reader = reader, Token = token, CertLabels = certs };
    }
}
