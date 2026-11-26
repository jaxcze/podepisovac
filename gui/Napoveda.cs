using System.Diagnostics;
using System.Reflection;

namespace Podepisovac;

public static class Napoveda
{
    public const string NazevAplikace = "Podepisování PDF – eObčanka";
    public const string KontaktUrl = "https://www.janbalak.name/kontakt/";

    public static string Verze
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "neznámá" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public static void Otevrit(IWin32Window? vlastnik)
    {
        string text;
        var cesta = Path.Combine(AppContext.BaseDirectory, "README.txt");
        try
        {
            text = File.Exists(cesta)
                ? File.ReadAllText(cesta)
                : "Soubor s nápovědou (README.txt) nebyl nalezen vedle aplikace.";
        }
        catch (Exception ex)
        {
            text = "Nápovědu se nepodařilo načíst: " + ex.Message;
        }

        using var f = new TextovyDialog("Nápověda", "Text nápovědy", text.Replace("\r\n", "\n").Replace("\n", "\r\n"), kopirovat: false);
        f.ShowDialog(vlastnik);
    }

    /// <summary>Klávesa F1 otevře nápovědu z libovolného okna.</summary>
    public static void PripojF1(Form form)
    {
        form.KeyPreview = true;
        form.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.F1) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            Otevrit(form);
        };
    }

    public static async Task<string> SestavitInformaceAsync()
    {
        string pyhanko;
        try
        {
            var r = await PyHankoRunner.VersionAsync();
            pyhanko = (r.StdOut + r.StdErr).Trim();
            if (pyhanko.Length == 0) pyhanko = "neznámá";
        }
        catch (Exception ex)
        {
            pyhanko = "nezjištěna (" + ex.Message + ")";
        }

        var exe = Environment.ProcessPath;
        var sestaveno = exe != null && File.Exists(exe) ? File.GetLastWriteTime(exe).ToString("d. M. yyyy") : "neznámé";

        return string.Join("\r\n", new[]
        {
            $"{NazevAplikace}",
            $"Verze aplikace: {Verze}",
            $"Datum sestavení: {sestaveno}",
            $"Podpisový nástroj: {pyhanko}",
            $".NET: {Environment.Version}",
            $"Systém: {Environment.OSVersion}",
            $"Složka aplikace: {AppContext.BaseDirectory}",
            $"Protokol chyb: {DebugLog.LogPath}",
            $"PKCS#11 knihovna: {Settings.CurrentPkcs11Lib}",
        });
    }

    public static async Task OAplikaciAsync(IWin32Window? vlastnik)
    {
        var info = await SestavitInformaceAsync();
        var text = info + "\r\n\r\n"
            + "Aplikace umožňuje podepisovat PDF dokumenty (kvalifikovaným podpisem přes eObčanku "
            + "nebo zaručeným podpisem ze souboru .p12) a ověřovat elektronické podpisy. "
            + "Podepisování a ověřování zajišťuje knihovna pyHanko. Nápovědu otevřeš klávesou F1.\r\n\r\n"
            + $"Kontakt na autora: {KontaktUrl}";
        using var f = new TextovyDialog("O aplikaci", "Informace o aplikaci", text, kopirovat: true);
        f.ShowDialog(vlastnik);
    }

    /// <summary>Otevře kontaktní formulář autora v prohlížeči. E-mail v aplikaci ani v repozitáři není.</summary>
    public static void OtevritKontakt(IWin32Window? vlastnik)
    {
        try
        {
            Process.Start(new ProcessStartInfo(KontaktUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Dialogy.Informace(vlastnik, "Kontaktní formulář se nepodařilo otevřít",
                $"{ex.Message}\n\nAdresa formuláře je {KontaktUrl}");
        }
    }

    public static void OtevritSlozkuProtokolu()
    {
        try
        {
            var slozka = Path.GetDirectoryName(DebugLog.LogPath)!;
            Directory.CreateDirectory(slozka);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{slozka}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Složku se nepodařilo otevřít: " + ex.Message, "Složka s protokolem",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

/// <summary>Jednoduché okno s čitelným textem, který jde procházet a kopírovat.</summary>
public sealed class TextovyDialog : Form
{
    public TextovyDialog(string titulek, string popisPole, string text, bool kopirovat)
    {
        Text = titulek;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(720, 520);
        MinimumSize = new Size(420, 300);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = true;

        var pole = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            Dock = DockStyle.Fill,
            Text = text,
            AccessibleName = popisPole,
            BackColor = SystemColors.Window,
            ForeColor = SystemColors.WindowText,
            Font = new Font(SystemFonts.MessageBoxFont!.FontFamily, 11f),
            TabIndex = 0,
        };

        var tlacitka = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
        };

        var zavrit = new Button { Text = "Zavřít", AutoSize = true, DialogResult = DialogResult.Cancel, Padding = new Padding(8, 4, 8, 4), TabIndex = 2 };
        tlacitka.Controls.Add(zavrit);

        if (kopirovat)
        {
            var kopie = new Button { Text = "Zkopírovat", AutoSize = true, Padding = new Padding(8, 4, 8, 4), TabIndex = 1,
                AccessibleDescription = "Zkopíruje text tohoto okna do schránky" };
            kopie.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetText(pole.Text);
                    Oznameni.Oznamit(kopie, "Text byl zkopírován do schránky.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Do schránky se nepodařilo zkopírovat: " + ex.Message, "Kopírování", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            tlacitka.Controls.Add(kopie);
        }

        Controls.Add(pole);
        Controls.Add(tlacitka);
        CancelButton = zavrit;
        Shown += (_, _) => { pole.Select(0, 0); pole.Focus(); };
    }
}
