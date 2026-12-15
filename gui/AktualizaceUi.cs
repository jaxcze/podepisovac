using System.Diagnostics;

namespace Podepisovac;

/// <summary>
/// Okna kolem aktualizace. Při ruční kontrole se vždy ozve výsledek, při kontrole po spuštění jen nová verze,
/// aby odečítač nehlásil nic, když není co hlásit.
/// </summary>
public static class AktualizaceUi
{
    public static async Task KontrolaAsync(Form vlastnik, bool tichy, Aktualizace? sluzba = null)
    {
        sluzba ??= new Aktualizace();
        var aktualni = Aktualizace.AktualniVerze();
        if (!tichy)
            Oznameni.Oznamit(vlastnik, "Zjišťuji, jestli je dostupná nová verze.");

        var vysledek = await sluzba.ZjistitAsync(aktualni);
        if (vlastnik.IsDisposed) return;

        switch (vysledek.Stav)
        {
            case StavKontroly.Chyba:
                DebugLog.Write($"KONTROLA NOVÉ VERZE: {vysledek.Zprava}");
                if (!tichy)
                    Dialogy.Informace(vlastnik, "Kontrola nové verze se nezdařila", vysledek.Zprava);
                break;
            case StavKontroly.Aktualni:
                if (!tichy)
                    Dialogy.Informace(vlastnik, "Žádná novější verze", vysledek.Zprava);
                break;
            default:
                await NabidnoutAsync(vlastnik, vysledek.Nova!, aktualni, sluzba);
                break;
        }
    }

    private static async Task NabidnoutAsync(Form vlastnik, NovaVerze nova, Version aktualni, Aktualizace sluzba)
    {
        var poznamky = nova.Poznamky.Trim();
        if (poznamky.Length > 1500) poznamky = poznamky[..1500].TrimEnd() + "…";

        // Podle instalační složky se pozná, jestli jde o program z instalátoru, nebo o rozbalený zip.
        var instalovana = Aktualizace.JeInstalovana(AppContext.BaseDirectory);
        var url = instalovana ? nova.InstalatorUrl : nova.StazeniUrl;
        var velikost = instalovana ? nova.InstalatorVelikost : nova.Velikost;

        var text = $"Je dostupná nová verze {Aktualizace.Napis(nova.Verze)}, máte verzi {Aktualizace.Napis(aktualni)}.\n"
            + $"{nova.Nazev}\n";
        if (poznamky.Length > 0) text += $"\nCo je nového:\n{poznamky}\n";
        if (url != null)
        {
            var mb = velikost > 0 ? $"Stahování má asi {Math.Ceiling(velikost / 1048576.0):0} MB. " : "";
            text += instalovana
                ? $"\n{mb}Tlačítko Stáhnout a nainstalovat stáhne instalační program z GitHubu, zkontroluje ho, "
                  + "zavře Podepisovač, program aktualizuje a spustí novou verzi."
                : $"\n{mb}Tlačítko Stáhnout a nainstalovat stáhne balíček z GitHubu, zkontroluje ho, "
                  + "zavře Podepisovač, nahradí soubory ve složce s programem a spustí novou verzi.";
        }
        else
        {
            text += "\nRelease neobsahuje soubor ke stažení, novou verzi je potřeba stáhnout ručně na stránce releasu.";
        }

        var tlacitka = new List<(string, DialogResult)>();
        if (url != null) tlacitka.Add(("Stáhnout a nainstalovat", DialogResult.Yes));
        tlacitka.Add(("Otevřít stránku s novinkami", DialogResult.Retry));
        tlacitka.Add(("Později", DialogResult.Cancel));

        var volba = Dialogy.Dotaz(vlastnik, "Je dostupná nová verze", text, tlacitka.ToArray());
        if (volba == DialogResult.Retry)
            OtevritStranku(vlastnik, nova.StrankaUrl);
        else if (volba == DialogResult.Yes)
            await StahnoutAInstalovatAsync(vlastnik, nova, sluzba);
    }

    private static void OtevritStranku(IWin32Window vlastnik, string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Dialogy.Informace(vlastnik, "Stránku se nepodařilo otevřít", $"{ex.Message}\n\nAdresa: {url}");
        }
    }

    private static async Task StahnoutAInstalovatAsync(Form vlastnik, NovaVerze nova, Aktualizace sluzba)
    {
        var cil = AppContext.BaseDirectory.TrimEnd('\\', '/');
        if (Aktualizace.JeInstalovana(cil))
        {
            await StahnoutAInstalovatInstalatoremAsync(vlastnik, nova, sluzba);
            return;
        }

        var exe = Environment.ProcessPath;
        if (exe == null || !string.Equals(Path.GetFileName(exe), "Podepisovac.exe", StringComparison.OrdinalIgnoreCase))
        {
            Dialogy.Informace(vlastnik, "Instalace není možná",
                "Aplikace neběží jako Podepisovac.exe, takže ji nelze nahradit. Novou verzi stáhněte ručně na stránce releasu.");
            return;
        }
        if (!Aktualizace.JeZapisovatelna(cil))
        {
            Dialogy.Informace(vlastnik, "Instalace není možná",
                $"Do složky {cil} nejde zapisovat. Novou verzi stáhněte ručně na stránce releasu "
                + "a rozbalte ji do složky, kam smíte zapisovat.");
            return;
        }

        var pracovni = Aktualizace.PracovniSlozka;
        var rozbaleno = Path.Combine(pracovni, "nova");
        string? zdroj = null;
        Exception? chyba = null;

        using (var okno = new StahovaniForm(async (bajty, stav, ct) =>
        {
            Aktualizace.UklidDocasnych();
            var zip = await sluzba.StahnoutAsync(nova, pracovni, new Progress<long>(bajty), ct);
            stav("Kontroluji a rozbaluji stažený balíček.");
            zdroj = await Task.Run(() => Aktualizace.Rozbalit(zip, rozbaleno), ct);
        }, nova.Velikost))
        {
            var vysledek = okno.ShowDialog(vlastnik);
            chyba = okno.Chyba;
            if (vysledek == DialogResult.Cancel)
            {
                Aktualizace.UklidDocasnych();
                Oznameni.Oznamit(vlastnik, "Stahování bylo zrušeno, nic se nezměnilo.");
                return;
            }
        }

        if (chyba != null || zdroj == null)
        {
            DebugLog.Write($"STAŽENÍ AKTUALIZACE SELHALO: {chyba}");
            Aktualizace.UklidDocasnych();
            Dialogy.Informace(vlastnik, "Stažení se nezdařilo",
                $"{chyba?.Message ?? "Neznámá chyba."}\n\nNic se nezměnilo, můžete pokračovat ve staré verzi. "
                + "Novou verzi lze stáhnout i ručně na stránce releasu.");
            return;
        }

        try
        {
            Aktualizace.SpustitInstalaci(zdroj, cil, exe, nova.Verze, pracovni, Environment.ProcessId);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"SPUŠTĚNÍ INSTALACE SELHALO: {ex}");
            Dialogy.Informace(vlastnik, "Instalaci se nepodařilo spustit",
                $"{ex.Message}\n\nBalíček je rozbalený ve složce {zdroj}, soubory z ní lze zkopírovat do složky s programem ručně.");
            return;
        }

        // Skript počká na konec procesu, přepíše soubory a novou verzi spustí. Toto okno se proto zavře hned.
        vlastnik.Close();
    }

    /// <summary>Aktualizace programu nainstalovaného instalátorem: stáhne se nový instalátor a spustí se potichu.</summary>
    private static async Task StahnoutAInstalovatInstalatoremAsync(Form vlastnik, NovaVerze nova, Aktualizace sluzba)
    {
        var pracovni = Aktualizace.PracovniSlozka;
        string? instalator = null;
        Exception? chyba = null;

        using (var okno = new StahovaniForm(async (bajty, stav, ct) =>
        {
            Aktualizace.UklidDocasnych();
            instalator = await sluzba.StahnoutInstalatorAsync(nova, pracovni, new Progress<long>(bajty), ct);
        }, nova.InstalatorVelikost))
        {
            var vysledek = okno.ShowDialog(vlastnik);
            chyba = okno.Chyba;
            if (vysledek == DialogResult.Cancel)
            {
                Aktualizace.UklidDocasnych();
                Oznameni.Oznamit(vlastnik, "Stahování bylo zrušeno, nic se nezměnilo.");
                return;
            }
        }

        if (chyba != null || instalator == null)
        {
            DebugLog.Write($"STAŽENÍ INSTALÁTORU SELHALO: {chyba}");
            Aktualizace.UklidDocasnych();
            Dialogy.Informace(vlastnik, "Stažení se nezdařilo",
                $"{chyba?.Message ?? "Neznámá chyba."}\n\nNic se nezměnilo, můžete pokračovat ve staré verzi. "
                + "Novou verzi lze stáhnout i ručně na stránce releasu.");
            return;
        }

        try
        {
            Aktualizace.SpustitInstalator(instalator);
        }
        catch (Exception ex)
        {
            // Nejčastěji uživatel v okně Windows odmítl souhlas správce, nic se pak nezměnilo.
            DebugLog.Write($"SPUŠTĚNÍ INSTALÁTORU SELHALO: {ex}");
            Dialogy.Informace(vlastnik, "Instalaci se nepodařilo spustit",
                $"{ex.Message}\n\nNic se nezměnilo, můžete pokračovat ve staré verzi. Instalační program je uložený "
                + $"ve složce {pracovni} a půjde spustit ručně.");
            return;
        }

        // Instalační program potichu program aktualizuje a spustí novou verzi. Toto okno se proto zavře hned.
        vlastnik.Close();
    }

    /// <summary>
    /// Okno se stavem stahování. Stav je v poli, které čte odečítač. Změny se oznamují po deseti procentech,
    /// aby odečítač nemluvil při každém kousku dat.
    /// </summary>
    private sealed class StahovaniForm : Form
    {
        private readonly TextBox _stav = new()
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.None,
            Dock = DockStyle.Top,
            Height = 60,
            AccessibleName = "Stav stahování",
            Text = "Připravuji stahování.",
        };

        private readonly Button _zrusit = new() { Text = "Zrušit", AutoSize = true, Padding = new Padding(8, 4, 8, 4) };
        private readonly CancellationTokenSource _zruseni = new();
        private readonly Func<Action<long>, Action<string>, CancellationToken, Task> _prace;
        private readonly long _velikost;
        private bool _hotovo;
        private int _posledniOznameni = -1;

        public Exception? Chyba { get; private set; }

        public StahovaniForm(Func<Action<long>, Action<string>, CancellationToken, Task> prace, long velikost)
        {
            _velikost = velikost;
            _prace = prace;
            Text = "Stahuji novou verzi";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(LogicalToDeviceUnits(480), LogicalToDeviceUnits(150));
            Padding = new Padding(12);

            var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            panel.Controls.Add(_zrusit);
            Controls.Add(panel);
            Controls.Add(_stav);
            CancelButton = _zrusit;
            _zrusit.Click += (_, _) => Zrusit();

            // dokud práce běží, okno nejde zavřít jinak než přes Zrušit
            FormClosing += (_, e) =>
            {
                if (_hotovo) return;
                e.Cancel = true;
                Zrusit();
            };
            Shown += async (_, _) => await SpustitAsync();
        }

        private void Zrusit()
        {
            if (_hotovo || _zruseni.IsCancellationRequested) return;
            _zruseni.Cancel();
            _zrusit.Enabled = false;
            NastavStav("Ruším stahování, chvilku strpení.", true);
        }

        private async Task SpustitAsync()
        {
            _stav.Focus();
            try
            {
                var ui = SynchronizationContext.Current;
                await _prace(
                    bajty => ui?.Post(_ => AktualizujPrubeh(bajty), null),
                    text => ui?.Post(_ => NastavStav(text, true), null),
                    _zruseni.Token);
                _hotovo = true;
                DialogResult = DialogResult.OK;
            }
            catch (OperationCanceledException)
            {
                _hotovo = true;
                DialogResult = DialogResult.Cancel;
            }
            catch (Exception ex)
            {
                Chyba = ex;
                _hotovo = true;
                DialogResult = DialogResult.Abort;
            }
        }

        private void AktualizujPrubeh(long bajty)
        {
            if (_hotovo) return;
            var mb = bajty / 1048576.0;
            if (_velikost <= 0)
            {
                NastavStav($"Staženo {mb:0} MB.", false);
                return;
            }
            var procent = (int)Math.Min(100, bajty * 100 / _velikost);
            var text = $"Staženo {procent} procent, {mb:0} z {_velikost / 1048576.0:0} MB.";
            // oznamujeme jen po deseti procentech, pole se ale aktualizuje průběžně
            var hlasit = procent / 10 != _posledniOznameni && procent / 10 > 0;
            if (hlasit) _posledniOznameni = procent / 10;
            NastavStav(text, hlasit);
        }

        private void NastavStav(string text, bool hlasit)
        {
            _stav.Text = text;
            if (hlasit) Oznameni.Oznamit(_stav, text);
        }
    }
}
