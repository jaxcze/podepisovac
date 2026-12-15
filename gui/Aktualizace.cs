using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Podepisovac;

public enum StavKontroly { Aktualni, NovaVerze, Chyba }

/// <param name="StazeniUrl">Adresa balíčku, nebo null, když ho release neobsahuje a jde jen otevřít stránku.</param>
/// <param name="Sha256">Kontrolní součet, který GitHub u souboru uvádí, nebo null.</param>
/// <param name="InstalatorUrl">Adresa instalačního programu, nebo null, když ho release neobsahuje.</param>
public sealed record NovaVerze(
    Version Verze, string Tag, string Nazev, string Poznamky,
    string StrankaUrl, string? StazeniUrl, long Velikost, string? Sha256,
    string? InstalatorUrl = null, long InstalatorVelikost = 0, string? InstalatorSha256 = null);

public sealed record VysledekKontroly(StavKontroly Stav, NovaVerze? Nova, string Zprava);

/// <summary>
/// Kontrola nové verze na GitHubu (poslední release), stažení balíčku, ověření a předání instalace pomocným skriptem.
/// Kód je bez oken, aby šel zkoušet bez uživatelského rozhraní.
/// </summary>
public sealed class Aktualizace
{
    public const string Vlastnik = "jaxcze";
    public const string Repozitar = "podepisovac";
    public const string NazevSouboru = "Podepisovac.zip";
    public const string NazevInstalatoru = "Podepisovac-Setup.exe";

    public static string ApiUrl => $"https://api.github.com/repos/{Vlastnik}/{Repozitar}/releases/latest";
    public static string StrankaPosledniho => $"https://github.com/{Vlastnik}/{Repozitar}/releases/latest";
    private static string PrefixStazeni => $"https://github.com/{Vlastnik}/{Repozitar}/releases/download/";
    private static string PrefixStranky => $"https://github.com/{Vlastnik}/{Repozitar}/releases/";

    public static string PracovniSlozka => Path.Combine(Path.GetTempPath(), "Podepisovac-aktualizace");

    private readonly HttpClient _http;

    public Aktualizace(HttpMessageHandler? handler = null)
    {
        _http = handler == null ? new HttpClient() : new HttpClient(handler);
        // doba se hlídá zvlášť u kontroly a stahování, velký soubor by jinak mohl narazit na časový limit
        _http.Timeout = Timeout.InfiniteTimeSpan;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Podepisovac/" + Napoveda.Verze);
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static Version AktualniVerze() =>
        Normalizovat(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    /// <summary>Sestavení má čtyři čísla, označení releasu tři. Porovnáváme jen první tři.</summary>
    public static Version Normalizovat(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    public static bool TryParseTag(string? tag, out Version verze)
    {
        verze = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag)) return false;
        var text = tag.Trim();
        if (text[0] is 'v' or 'V') text = text[1..];
        if (!Version.TryParse(text, out var v)) return false;
        verze = Normalizovat(v);
        return true;
    }

    public async Task<VysledekKontroly> ZjistitAsync(Version aktualni, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            using var odpoved = await _http.GetAsync(ApiUrl, cts.Token);
            if (odpoved.StatusCode == HttpStatusCode.NotFound)
                return Chyba("Na GitHubu zatím není žádný zveřejněný release, nebo je repozitář soukromý.");
            if (odpoved.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                return Chyba("GitHub dočasně odmítl dotaz, protože jich přišlo příliš mnoho. Zkuste to později.");
            if (!odpoved.IsSuccessStatusCode)
                return Chyba($"GitHub vrátil chybu {(int)odpoved.StatusCode}.");
            var json = await odpoved.Content.ReadAsStringAsync(cts.Token);
            return Zpracovat(json, aktualni);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Chyba("GitHub neodpověděl včas.");
        }
        catch (HttpRequestException ex)
        {
            return Chyba("Nepodařilo se připojit ke GitHubu: " + ex.Message);
        }
    }

    public static VysledekKontroly Zpracovat(string json, Version aktualni)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var koren = doc.RootElement;
            var tag = koren.GetProperty("tag_name").GetString();
            if (!TryParseTag(tag, out var verze))
                return Chyba($"Označení verze „{tag}“ nemá očekávaný tvar, například v2026.11.26.");

            if (verze <= Normalizovat(aktualni))
                return new VysledekKontroly(StavKontroly.Aktualni, null,
                    $"Používáte nejnovější verzi {Napis(aktualni)}.");

            var nazev = Retezec(koren, "name");
            if (string.IsNullOrWhiteSpace(nazev)) nazev = tag!;
            var stranka = Retezec(koren, "html_url");
            if (stranka == null || !stranka.StartsWith(PrefixStranky, StringComparison.Ordinal))
                stranka = StrankaPosledniho;

            string? url = null, instUrl = null;
            long velikost = 0, instVelikost = 0;
            string? sha = null, instSha = null;
            if (koren.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    var jmeno = Retezec(a, "name");
                    if (jmeno != NazevSouboru && jmeno != NazevInstalatoru) continue;
                    var u = Retezec(a, "browser_download_url");
                    if (u == null || !u.StartsWith(PrefixStazeni, StringComparison.Ordinal)) continue;
                    var vel = a.TryGetProperty("size", out var s) && s.TryGetInt64(out var v) ? v : 0;
                    var kontrolni = ParseDigest(Retezec(a, "digest"));
                    if (jmeno == NazevInstalatoru) (instUrl, instVelikost, instSha) = (u, vel, kontrolni);
                    else (url, velikost, sha) = (u, vel, kontrolni);
                }
            }

            var nova = new NovaVerze(verze, tag!, nazev, Retezec(koren, "body") ?? "", stranka, url, velikost, sha,
                instUrl, instVelikost, instSha);
            return new VysledekKontroly(StavKontroly.NovaVerze, nova, $"Je dostupná nová verze {Napis(verze)}.");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return Chyba("Odpověď GitHubu se nepodařilo přečíst.");
        }
    }

    public static string Napis(Version v) => $"{v.Major}.{v.Minor}.{Math.Max(v.Build, 0)}";

    private static VysledekKontroly Chyba(string zprava) => new(StavKontroly.Chyba, null, zprava);

    private static string? Retezec(JsonElement e, string nazev) =>
        e.TryGetProperty(nazev, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static string? ParseDigest(string? digest)
    {
        if (digest == null || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return null;
        var hex = digest[7..].Trim().ToLowerInvariant();
        return hex.Length == 64 && hex.All(Ates) ? hex : null;

        static bool Ates(char c) => c is >= '0' and <= '9' or >= 'a' and <= 'f';
    }

    /// <summary>Stáhne zip s programem do složky a ověří velikost a kontrolní součet.</summary>
    public Task<string> StahnoutAsync(NovaVerze nova, string slozka, IProgress<long>? prubeh, CancellationToken ct)
    {
        if (nova.StazeniUrl == null) throw new InvalidOperationException("Release neobsahuje balíček ke stažení.");
        return StahnoutSouborAsync(nova.StazeniUrl, NazevSouboru, nova.Velikost, nova.Sha256, slozka, prubeh, ct);
    }

    /// <summary>Stáhne instalační program do složky a ověří velikost a kontrolní součet.</summary>
    public Task<string> StahnoutInstalatorAsync(NovaVerze nova, string slozka, IProgress<long>? prubeh, CancellationToken ct)
    {
        if (nova.InstalatorUrl == null) throw new InvalidOperationException("Release neobsahuje instalační program.");
        return StahnoutSouborAsync(nova.InstalatorUrl, NazevInstalatoru, nova.InstalatorVelikost, nova.InstalatorSha256, slozka, prubeh, ct);
    }

    /// <summary>Stáhne soubor a ověří velikost a kontrolní součet. Při chybě stažený soubor smaže.</summary>
    private async Task<string> StahnoutSouborAsync(string url, string nazev, long ocekavanaVelikost, string? ocekavanySha,
        string slozka, IProgress<long>? prubeh, CancellationToken ct)
    {
        Directory.CreateDirectory(slozka);
        var cesta = Path.Combine(slozka, nazev);
        try
        {
            using var odpoved = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            odpoved.EnsureSuccessStatusCode();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long celkem = 0;
            await using (var vstup = await odpoved.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var vystup = new FileStream(cesta, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int n;
                while ((n = await vstup.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await vystup.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                    hash.AppendData(buffer, 0, n);
                    celkem += n;
                    prubeh?.Report(celkem);
                }
            }

            if (ocekavanaVelikost > 0 && celkem != ocekavanaVelikost)
                throw new InvalidDataException(
                    $"Stažený soubor má {celkem} bajtů, GitHub uvádí {ocekavanaVelikost}. Stažení se nepovedlo celé.");
            if (ocekavanySha != null)
            {
                var spocteno = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                if (spocteno != ocekavanySha)
                    throw new InvalidDataException("Kontrolní součet staženého souboru nesouhlasí s údajem GitHubu.");
            }
            return cesta;
        }
        catch
        {
            try { File.Delete(cesta); } catch { /* nic dalšího se s tím dělat nedá */ }
            throw;
        }
    }

    /// <summary>Rozbalí balíček a vrátí složku, ve které leží Podepisovac.exe (v kořeni, nebo v jediné podsložce).</summary>
    public static string Rozbalit(string zip, string cil)
    {
        if (Directory.Exists(cil)) Directory.Delete(cil, true);
        ZipFile.ExtractToDirectory(zip, cil);
        if (File.Exists(Path.Combine(cil, "Podepisovac.exe"))) return cil;
        foreach (var d in Directory.GetDirectories(cil))
            if (File.Exists(Path.Combine(d, "Podepisovac.exe"))) return d;
        throw new InvalidDataException("Balíček neobsahuje Podepisovac.exe.");
    }

    /// <summary>Instalační program ukládá do složky s programem odinstalátor, podle něj se instalace pozná.</summary>
    public static bool JeInstalovana(string slozka) => File.Exists(Path.Combine(slozka, "unins000.exe"));

    /// <summary>Parametry tichého spuštění instalátoru. Okno se nezobrazí, program se po instalaci spustí sám.</summary>
    public const string ParametryInstalatoru = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS";

    /// <summary>Spustí stažený instalační program. U instalace pro všechny uživatele se Windows zeptají na souhlas správce.</summary>
    public static void SpustitInstalator(string cesta)
    {
        Process.Start(new ProcessStartInfo(cesta)
        {
            UseShellExecute = true,
            Arguments = ParametryInstalatoru,
            WorkingDirectory = Path.GetDirectoryName(cesta) ?? "",
        });
    }

    public static bool JeZapisovatelna(string slozka)
    {
        try
        {
            var zkouska = Path.Combine(slozka, ".zapis-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(zkouska, "");
            File.Delete(zkouska);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void UklidDocasnych()
    {
        try
        {
            if (Directory.Exists(PracovniSlozka)) Directory.Delete(PracovniSlozka, true);
        }
        catch
        {
            // úklid je jen doplňkový
        }
    }

    // Skript počká, až se aplikace zavře, přepíše soubory a spustí novou verzi. Přepisuje se bez mazání,
    // takže ve složce zůstane vše ostatní. Kód robocopy 8 a vyšší znamená chybu.
    private const string Skript = """
        param([int]$PidAplikace, [string]$Zdroj, [string]$Cil, [string]$Exe, [string]$Verze, [string]$Log)
        try { Wait-Process -Id $PidAplikace -Timeout 60 -ErrorAction Stop } catch { }
        Start-Sleep -Milliseconds 500
        $vystup = & robocopy.exe $Zdroj $Cil /E /R:10 /W:1 /NFL /NDL /NP
        $kod = $LASTEXITCODE
        $vystup | Out-File -LiteralPath $Log -Encoding utf8
        if ($kod -lt 8) {
            Start-Process -FilePath $Exe -ArgumentList @('--aktualizovano', $Verze)
        } else {
            Start-Process -FilePath $Exe -ArgumentList @('--aktualizace-selhala', ('"' + $Log + '"'))
        }
        """;

    /// <summary>Spustí skript, který po ukončení aplikace nahradí soubory. Volající pak aplikaci zavře.</summary>
    public static void SpustitInstalaci(string zdroj, string cil, string exe, Version verze, string pracovni, int pid)
    {
        Directory.CreateDirectory(pracovni);
        var skript = Path.Combine(pracovni, "aktualizace.ps1");
        File.WriteAllText(skript, Skript);
        var log = Path.Combine(pracovni, "aktualizace.log");

        var info = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in new[]
        {
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", skript,
            "-PidAplikace", pid.ToString(), "-Zdroj", zdroj, "-Cil", cil.TrimEnd('\\'),
            "-Exe", exe, "-Verze", Napis(verze), "-Log", log,
        })
            info.ArgumentList.Add(a);
        Process.Start(info);
    }
}
