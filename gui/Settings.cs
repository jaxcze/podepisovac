namespace Podepisovac;

public static class Settings
{
    public const string DefaultPkcs11Lib = @"C:\Windows\System32\eop2v1czep11.dll";

    public const string FieldNamePrefix = "Podpis";

    public static string CurrentPkcs11Lib { get; set; } = DefaultPkcs11Lib;

    public static string? CurrentCertLabel { get; set; }

    public static string PostSignumCaDir =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".postsignum-ca");

    public static string PostSignumRootPem =>
        Path.Combine(PostSignumCaDir, "postsignum_qca4_root.pem");

    public static string PostSignumSub4Pem =>
        Path.Combine(PostSignumCaDir, "postsignum_qca4_sub.pem");

    public static string PostSignumSub5Pem =>
        Path.Combine(PostSignumCaDir, "postsignum_qca5_sub.pem");
}
