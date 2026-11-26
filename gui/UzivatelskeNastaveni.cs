using System.Text.Json;

namespace Podepisovac;

/// <summary>
/// Nastavení, které si aplikace pamatuje mezi spuštěními. Je v profilu uživatele, ne ve složce aplikace,
/// takže přežije aktualizaci a nevyžaduje právo zápisu do složky s programem.
/// </summary>
public static class UzivatelskeNastaveni
{
    private sealed class Data
    {
        public bool KontrolovatAktualizacePriSpusteni { get; set; }
    }

    public static string Cesta { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Podepisovac", "nastaveni.json");

    public static bool KontrolovatAktualizacePriSpusteni
    {
        get => Nacist().KontrolovatAktualizacePriSpusteni;
        set => Ulozit(new Data { KontrolovatAktualizacePriSpusteni = value });
    }

    private static Data Nacist()
    {
        try
        {
            return File.Exists(Cesta)
                ? JsonSerializer.Deserialize<Data>(File.ReadAllText(Cesta)) ?? new Data()
                : new Data();
        }
        catch
        {
            return new Data();
        }
    }

    private static void Ulozit(Data data)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Cesta)!);
            File.WriteAllText(Cesta, JsonSerializer.Serialize(data));
        }
        catch (Exception ex)
        {
            DebugLog.Write($"NASTAVENÍ SE NEPODAŘILO ULOŽIT: {ex.Message}");
        }
    }
}
