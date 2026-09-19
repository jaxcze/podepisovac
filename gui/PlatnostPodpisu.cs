namespace Podepisovac;

public enum UrovenPlatnosti
{
    Zakladni,
    CasoveRazitko,
    DlouhodobaPlatnost,
    DlouhodobaSObnovou,
}

public sealed class NastaveniPlatnosti
{
    public UrovenPlatnosti Uroven { get; init; } = UrovenPlatnosti.Zakladni;
    public string? AdresaRazitka { get; init; }

    public bool VyzadujeInternet => Uroven != UrovenPlatnosti.Zakladni;
    public bool VkladaInfoOPlatnosti => Uroven is UrovenPlatnosti.DlouhodobaPlatnost or UrovenPlatnosti.DlouhodobaSObnovou;
}

public static class PlatnostPodpisu
{
    public const string AdresaDigiCert = "http://timestamp.digicert.com";

    public static readonly (UrovenPlatnosti Uroven, string Popis)[] Urovne =
    {
        (UrovenPlatnosti.Zakladni, "Základní podpis (bez časového razítka)"),
        (UrovenPlatnosti.CasoveRazitko, "S časovým razítkem (PAdES B-T)"),
        (UrovenPlatnosti.DlouhodobaPlatnost, "Dlouhodobá platnost (PAdES B-LT)"),
        (UrovenPlatnosti.DlouhodobaSObnovou, "Dlouhodobá platnost s obnovou razítka (PAdES B-LTA)"),
    };

    public static void PridatArgumenty(List<string> args, NastaveniPlatnosti platnost)
    {
        args.Add(platnost.Uroven == UrovenPlatnosti.DlouhodobaSObnovou ? "--use-pades-lta" : "--use-pades");

        if (platnost.Uroven == UrovenPlatnosti.Zakladni) return;

        if (string.IsNullOrWhiteSpace(platnost.AdresaRazitka))
            throw new InvalidOperationException("Chybí adresa serveru časových razítek.");
        args.Add("--timestamp-url");
        args.Add(platnost.AdresaRazitka.Trim());

        if (platnost.Uroven == UrovenPlatnosti.DlouhodobaPlatnost)
            args.Add("--with-validation-info");

        if (platnost.VkladaInfoOPlatnosti)
        {
            if (File.Exists(Settings.PostSignumRootPem))
            {
                args.Add("--trust");
                args.Add(Settings.PostSignumRootPem);
            }
            foreach (var pem in new[] { Settings.PostSignumSub4Pem, Settings.PostSignumSub5Pem })
            {
                if (!File.Exists(pem)) continue;
                args.Add("--other-certs");
                args.Add(pem);
            }
        }
    }
}
