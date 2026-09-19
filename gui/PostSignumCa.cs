namespace Podepisovac;

public static class PostSignumCa
{
    private const string BaseUrl = "https://www.postsignum.cz/files/ca";
    private const int MaxStariDnu = 90;

    private static readonly (string FileName, string RemoteName)[] Files =
    {
        ("postsignum_qca4_root.pem", "postsignum_qca4_root"),
        ("postsignum_qca4_sub.pem", "postsignum_qca4_sub"),
        ("postsignum_qca5_sub.pem", "postsignum_qca5_sub"),
    };

    private static string BundledCaDir => Path.Combine(AppContext.BaseDirectory, "ca");

    public static bool AreCertsPresent() =>
        File.Exists(Settings.PostSignumRootPem)
        && File.Exists(Settings.PostSignumSub4Pem)
        && File.Exists(Settings.PostSignumSub5Pem);

    /// <summary>
    /// Zajistí, že jsou k dispozici kořenové certifikáty PostSignum. Pokud chybí, nejdřív
    /// zkusí stáhnout aktuální verzi z webu; když se to nepodaří (např. bez internetu),
    /// použije se přibalená záložní kopie. Pokud jsou už staženy, ale jsou starší než
    /// <see cref="MaxStariDnu"/> dní, na pozadí se potichu zkusí obnovit (bez ohledu na
    /// výsledek se pokračuje s tím, co je k dispozici).
    /// </summary>
    public static async Task EnsureCertsAsync()
    {
        Directory.CreateDirectory(Settings.PostSignumCaDir);

        if (AreCertsPresent())
        {
            if (JsouZastarale())
            {
                try { await StahnoutAsync(pouzeChybejici: false); }
                catch { /* obnova je jen doplňková, staré certifikáty stačí */ }
            }
            return;
        }

        try
        {
            await StahnoutAsync(pouzeChybejici: true);
        }
        catch
        {
            // bez internetu / web nedostupný — použijeme přibalenou zálohu
        }

        PouzitPribalenouZalohuProChybejici();
    }

    private static bool JsouZastarale()
    {
        try
        {
            var zapsano = File.GetLastWriteTimeUtc(Settings.PostSignumRootPem);
            return (DateTime.UtcNow - zapsano).TotalDays > MaxStariDnu;
        }
        catch
        {
            return false;
        }
    }

    private static async Task StahnoutAsync(bool pouzeChybejici)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        foreach (var (fileName, remoteName) in Files)
        {
            var dest = Path.Combine(Settings.PostSignumCaDir, fileName);
            if (pouzeChybejici && File.Exists(dest)) continue;

            var url = $"{BaseUrl}/{remoteName}.pem";
            var bytes = await http.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(dest, bytes);
        }
    }

    private static void PouzitPribalenouZalohuProChybejici()
    {
        foreach (var (fileName, _) in Files)
        {
            var dest = Path.Combine(Settings.PostSignumCaDir, fileName);
            if (File.Exists(dest)) continue;

            var zdroj = Path.Combine(BundledCaDir, fileName);
            if (File.Exists(zdroj)) File.Copy(zdroj, dest, overwrite: false);
        }
    }
}
