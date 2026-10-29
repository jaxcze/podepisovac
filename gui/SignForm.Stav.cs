using System.Runtime.InteropServices;

namespace Podepisovac;

/// <summary>
/// Stav dlouhé operace (podepisování, přidání pole). Během práce zůstává fokus na poli Stav, které se průběžně
/// aktualizuje a čtečka obrazovky změny oznamuje. Uživatel tak není přesunut na tlačítko Zavřít a pořád ví,
/// že se něco děje, a v jakém kroku. Když se otevře okno pro zadání QPIN (patří ovladači karty, ne aplikaci),
/// aplikace to oznámí a okno přenese do popředí.
/// </summary>
public partial class SignForm
{
    private const string TitulekOknaQpin = "Ověření podpisového PIN (QPIN)";
    private const int InterwalPripomenutiSekund = 15;

    private readonly TextBox _txtStav = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.None,
        Dock = DockStyle.Fill,
        Height = 52,
        AccessibleName = "Stav",
        TabStop = true,
        Text = "Připraveno.",
    };

    private System.Windows.Forms.Timer? _casovacPrace;
    private DateTime _zacatekPrace;
    private int _pocetPripomenuti;
    private string _krokPrace = "";
    private string _konecStav = "Připraveno.";
    private bool _qpinOknoOtevrene;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? trida, string? titulek);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr okno);

    private Control PripravitPanelStavu()
    {
        _txtStav.Margin = new Padding(0, 8, 0, 0);
        return _txtStav;
    }

    /// <summary>Nastaví a oznámí aktuální krok.</summary>
    private void NastavKrok(string text)
    {
        _krokPrace = text;
        _txtStav.Text = text;
        Oznameni.Oznamit(_txtStav, text);
    }

    /// <summary>
    /// Zahájí dlouhou operaci. Fokus se nejdřív přesune na pole Stav, teprve potom se vypne tlačítko,
    /// jinak by fokus skočil na další prvek v pořadí, tedy na tlačítko Zavřít.
    /// </summary>
    private void ZacitPraci(Button tlacitko, string textTlacitka, string prvniKrok)
    {
        _probihaOperace = true;
        _konecStav = "Připraveno.";
        _zacatekPrace = DateTime.Now;
        _pocetPripomenuti = 0;
        _qpinOknoOtevrene = false;

        _txtStav.Focus();
        tlacitko.Enabled = false;
        tlacitko.Text = textTlacitka;
        NastavKrok(prvniKrok);

        _casovacPrace?.Stop();
        _casovacPrace?.Dispose();
        _casovacPrace = new System.Windows.Forms.Timer { Interval = 500 };
        _casovacPrace.Tick += (_, _) => KontrolaPrace();
        _casovacPrace.Start();
    }

    /// <summary>Ukončí operaci, obnoví tlačítko a vrátí fokus tam, kam patří.</summary>
    private void KonecPrace(Button tlacitko, string puvodniTextTlacitka)
    {
        _casovacPrace?.Stop();
        _casovacPrace?.Dispose();
        _casovacPrace = null;
        if (IsDisposed) return;

        tlacitko.Text = puvodniTextTlacitka;
        tlacitko.Enabled = true;
        _probihaOperace = false;
        _txtStav.Text = _konecStav;
        // Fokus vrátíme na tlačítko jen tehdy, když ho mezitím nikam jinam nepřesunul kód ani uživatel.
        if (ActiveControl == _txtStav || ActiveControl == null || ActiveControl == _btnZavrit)
            tlacitko.Focus();
        Oznameni.Oznamit(_txtStav, _konecStav);
    }

    private void KontrolaPrace()
    {
        if (IsDisposed) return;

        var qpinOkno = FindWindow(null, TitulekOknaQpin);
        if (qpinOkno != IntPtr.Zero && !_qpinOknoOtevrene)
        {
            _qpinOknoOtevrene = true;
            NastavKrok("Otevřelo se okno pro zadání QPIN. Zadejte QPIN a potvrďte ho tlačítkem OK.");
            SetForegroundWindow(qpinOkno);
            return;
        }
        if (qpinOkno == IntPtr.Zero && _qpinOknoOtevrene)
        {
            _qpinOknoOtevrene = false;
            NastavKrok("Okno pro QPIN se zavřelo. Dokončuji podpis, počkejte prosím.");
            return;
        }

        var uplynulo = (int)(DateTime.Now - _zacatekPrace).TotalSeconds;
        var cekanoPripomenuti = uplynulo / InterwalPripomenutiSekund;
        if (cekanoPripomenuti > _pocetPripomenuti)
        {
            _pocetPripomenuti = cekanoPripomenuti;
            Oznameni.Oznamit(_txtStav, $"Stále pracuji, uplynulo {uplynulo} sekund. {_krokPrace}");
        }
    }
}
