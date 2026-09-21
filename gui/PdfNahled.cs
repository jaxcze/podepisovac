using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Podepisovac;

public sealed class PdfNahled
{
    private readonly PdfDocument _dokument;
    private double _kalibrace = 1.0;

    public int PocetStran => (int)_dokument.PageCount;

    private PdfNahled(PdfDocument dokument)
    {
        _dokument = dokument;
    }

    public static async Task<PdfNahled> OtevritAsync(string cesta)
    {
        // soubor se načte do paměti, aby zůstal po zavření náhledu volný pro zápis (například při přidání podpisového pole)
        var bajty = await File.ReadAllBytesAsync(Path.GetFullPath(cesta));
        var stream = new InMemoryRandomAccessStream();
        using (var zapisovac = new DataWriter(stream))
        {
            zapisovac.WriteBytes(bajty);
            await zapisovac.StoreAsync();
            await zapisovac.FlushAsync();
            zapisovac.DetachStream();
        }
        stream.Seek(0);
        var dokument = await PdfDocument.LoadFromStreamAsync(stream);
        return new PdfNahled(dokument);
    }

    public double Kalibrace
    {
        get => _kalibrace;
        set => _kalibrace = value > 0 ? value : 1.0;
    }

    public async Task<Bitmap> VykreslitAsync(int strana, int sirkaPixelu)
    {
        sirkaPixelu = Math.Max(sirkaPixelu, 100);
        var vysledek = await VykreslitJednouAsync(strana, sirkaPixelu);
        if (Math.Abs(vysledek.Width - sirkaPixelu) > sirkaPixelu * 0.03)
        {
            _kalibrace *= vysledek.Width / (double)sirkaPixelu;
            vysledek.Dispose();
            vysledek = await VykreslitJednouAsync(strana, sirkaPixelu);
        }
        return vysledek;
    }

    private async Task<Bitmap> VykreslitJednouAsync(int strana, int sirkaPixelu)
    {
        using var page = _dokument.GetPage((uint)(strana - 1));
        using var stream = new InMemoryRandomAccessStream();
        var moznosti = new PdfPageRenderOptions
        {
            DestinationWidth = (uint)Math.Max(100, Math.Round(sirkaPixelu / _kalibrace)),
            BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255),
        };
        await page.RenderToStreamAsync(stream, moznosti);

        using var proud = stream.AsStreamForRead();
        using var kopie = new MemoryStream();
        await proud.CopyToAsync(kopie);
        kopie.Position = 0;
        using var puvodni = new Bitmap(kopie);
        return new Bitmap(puvodni);
    }

    public (double Sirka, double Vyska) RozmeryVBodech(int strana)
    {
        using var page = _dokument.GetPage((uint)(strana - 1));
        return (page.Size.Width * 72.0 / 96.0, page.Size.Height * 72.0 / 96.0);
    }
}
