using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Podepisovac;

public sealed class VyberPolohy
{
    public int Strana { get; init; }
    public double PodilX { get; init; }
    public double PodilY { get; init; }

    public string Popis =>
        $"strana {Strana}, střed podpisu {Math.Round(PodilX * 100)} % zleva a {Math.Round((1 - PodilY) * 100)} % odspodu";
}

internal sealed class PlochaNahledu : Control
{
    private Bitmap? _obraz;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double PodilX { get; set; } = 0.5;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double PodilY { get; set; } = 0.5;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double PomerSirky { get; set; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double PomerVysky { get; set; }

    public event Action<double, double>? PolohaZvolena;
    public event Func<Keys, bool>? KlavesaStisknuta;

    public PlochaNahledu()
    {
        SetStyle(
            ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        TabStop = true;
    }

    public void NastavObraz(Bitmap obraz)
    {
        _obraz = obraz;
        Size = obraz.Size;
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        switch (keyData & Keys.KeyCode)
        {
            case Keys.Left:
            case Keys.Right:
            case Keys.Up:
            case Keys.Down:
            case Keys.PageUp:
            case Keys.PageDown:
            case Keys.Add:
            case Keys.Subtract:
            case Keys.Oemplus:
            case Keys.OemMinus:
                return true;
        }
        return base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (KlavesaStisknuta?.Invoke(e.KeyData) == true)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left && Width > 0 && Height > 0)
            PolohaZvolena?.Invoke(e.X / (double)Width, e.Y / (double)Height);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.White);
        if (_obraz == null) return;

        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(_obraz, 0, 0, Width, Height);

        var sirka = (float)(PomerSirky * Width);
        var vyska = (float)(PomerVysky * Height);
        var x = (float)(PodilX * Width - sirka / 2);
        var y = (float)(PodilY * Height - vyska / 2);
        var ramecek = new RectangleF(x, y, sirka, vyska);

        using (var vypln = new SolidBrush(Color.FromArgb(70, 0, 70, 200)))
            g.FillRectangle(vypln, ramecek);
        using (var bily = new Pen(Color.White, 7))
            g.DrawRectangle(bily, ramecek.X, ramecek.Y, ramecek.Width, ramecek.Height);
        using (var tmavy = new Pen(Color.FromArgb(0, 40, 140), 3))
            g.DrawRectangle(tmavy, ramecek.X, ramecek.Y, ramecek.Width, ramecek.Height);

        var velikostPisma = Math.Max(9f, Math.Min(vyska * 0.3f, 22f));
        using var pismo = new Font(Font.FontFamily, velikostPisma, FontStyle.Bold, GraphicsUnit.Pixel);
        using var textStetec = new SolidBrush(Color.FromArgb(0, 40, 140));
        var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("Podpis", pismo, textStetec, ramecek, format);

        if (Focused)
        {
            using var zaostreni = new Pen(Color.Black, 3) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(zaostreni, 1, 1, Width - 3, Height - 3);
        }
    }
}

public sealed class NahledStranyForm : Form
{
    private const int NejvetsiSirkaPixelu = 4000;

    private static readonly double[] UrovneZoomu = { 0.5, 0.75, 1.0, 1.5, 2.0, 3.0 };

    private readonly string _pdf;
    private readonly double _sirkaPodpisu;
    private readonly double _vyskaPodpisu;
    private readonly VyberPolohy? _puvodni;

    private readonly NumericUpDown _numStrana = new() { Minimum = 1, Maximum = 1, Value = 1, Width = 70, AccessibleName = "Číslo strany" };
    private readonly Label _lblStav = new() { AutoSize = true, MaximumSize = new Size(700, 0), Margin = new Padding(0, 6, 0, 6) };
    private readonly PlochaNahledu _plocha = new();
    private readonly Panel _posuvnik = new() { Dock = DockStyle.Fill, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };
    private Button _btnPouzit = null!;
    private Button _btnZoomMin = null!;
    private Button _btnZoomMax = null!;

    private PdfNahled? _nahled;
    private Bitmap? _obraz;
    private int _strana = 1;
    private int _indexZoomu = 2;
    private double _podilX = 0.5;
    private double _podilY = 0.5;
    private bool _renderuje;
    private bool _polohaVybrana;

    public VyberPolohy? Vysledek { get; private set; }

    public NahledStranyForm(string pdf, double sirkaPodpisu, double vyskaPodpisu, int pocatecniStrana, VyberPolohy? puvodni)
    {
        _pdf = pdf;
        _sirkaPodpisu = sirkaPodpisu;
        _vyskaPodpisu = vyskaPodpisu;
        _puvodni = puvodni;
        _strana = Math.Max(1, pocatecniStrana);
        if (puvodni != null)
        {
            _strana = puvodni.Strana;
            _podilX = puvodni.PodilX;
            _podilY = puvodni.PodilY;
            _polohaVybrana = true;
        }

        Text = "Vybrat umístění podpisu na náhledu stránky";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        Padding = new Padding(12);
        var pracovniPlocha = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(
            Math.Min(LogicalToDeviceUnits(820), pracovniPlocha.Width - 40),
            Math.Min(LogicalToDeviceUnits(760), pracovniPlocha.Height - 80));
        MinimumSize = new Size(
            Math.Min(LogicalToDeviceUnits(600), pracovniPlocha.Width - 40),
            Math.Min(LogicalToDeviceUnits(500), pracovniPlocha.Height - 80));

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var napoveda = new Label
        {
            Text = "Klikni myší na stránku, nebo se na náhled přepni klávesou Tab a šipkami posouvej polohu podpisu "
                + "(Shift = větší krok, Ctrl = jemnější krok). PageUp a PageDown mění stranu, plus a mínus mění přiblížení. "
                + "Enter polohu potvrdí, Esc okno zavře bez změny.",
            AutoSize = true,
            MaximumSize = new Size(760, 0),
            Margin = new Padding(0, 0, 0, 8),
        };

        var ovladani = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
        var lblStrana = new Label { Text = "&Strana:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 0) };
        _numStrana.ValueChanged += async (_, _) =>
        {
            if (_renderuje) return;
            var nova = (int)_numStrana.Value;
            if (nova != _strana) await ZmenitStranuAsync(nova);
        };
        var btnPredchozi = new Button { Text = "Předchozí strana", AutoSize = true };
        btnPredchozi.Click += async (_, _) => await ZmenitStranuAsync(_strana - 1);
        var btnDalsi = new Button { Text = "Další strana", AutoSize = true };
        btnDalsi.Click += async (_, _) => await ZmenitStranuAsync(_strana + 1);
        _btnZoomMin = new Button { Text = "Oddálit", AutoSize = true, Margin = new Padding(16, 3, 3, 3) };
        _btnZoomMin.Click += async (_, _) => await ZmenitZoomAsync(-1);
        _btnZoomMax = new Button { Text = "Přiblížit", AutoSize = true };
        _btnZoomMax.Click += async (_, _) => await ZmenitZoomAsync(+1);
        ovladani.Controls.AddRange(new Control[] { lblStrana, _numStrana, btnPredchozi, btnDalsi, _btnZoomMin, _btnZoomMax });

        _plocha.AccessibleName = "Náhled stránky s polohou podpisu";
        _plocha.AccessibleRole = AccessibleRole.Graphic;
        _plocha.PolohaZvolena += (x, y) => NastavPolohu(x, y, true);
        _plocha.KlavesaStisknuta += ZpracovatKlavesu;
        _posuvnik.Controls.Add(_plocha);

        var spodni = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 8, 0, 0) };
        _btnPouzit = new Button { Text = "&Použít tuto polohu", AutoSize = true, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(0, 0, 8, 0) };
        _btnPouzit.Click += (_, _) =>
        {
            Vysledek = new VyberPolohy { Strana = _strana, PodilX = _podilX, PodilY = _podilY };
            DialogResult = DialogResult.OK;
        };
        var btnZrusit = new Button { Text = "Zrušit", AutoSize = true, DialogResult = DialogResult.Cancel };
        spodni.Controls.Add(_btnPouzit);
        spodni.Controls.Add(btnZrusit);

        var horni = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        horni.Controls.Add(napoveda);
        horni.Controls.Add(ovladani);

        root.Controls.Add(horni, 0, 0);
        root.Controls.Add(_lblStav, 0, 1);
        root.Controls.Add(_posuvnik, 0, 2);
        root.Controls.Add(spodni, 0, 3);
        Controls.Add(root);

        AcceptButton = _btnPouzit;
        CancelButton = btnZrusit;
        Shown += async (_, _) => await NacistAsync();
        FormClosed += (_, _) =>
        {
            _obraz?.Dispose();
            _obraz = null;
        };
    }

    private async Task NacistAsync()
    {
        try
        {
            UseWaitCursor = true;
            _nahled = await PdfNahled.OtevritAsync(_pdf);
            _nahled.Kalibrace = DeviceDpi / 96.0;
            _numStrana.Maximum = Math.Max(1, _nahled.PocetStran);
            _strana = Math.Min(Math.Max(1, _strana), _nahled.PocetStran);
            _numStrana.Value = _strana;
            await VykreslitAsync();
            _plocha.Focus();
        }
        catch (Exception ex)
        {
            DebugLog.Write($"NÁHLED SELHAL: {ex}");
            MessageBox.Show(this,
                "Náhled stránky se nepodařilo vytvořit. Dokument je možná chráněný heslem nebo poškozený.\n\n" + ex.Message,
                "Náhled není k dispozici", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.Cancel;
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async Task VykreslitAsync()
    {
        if (_nahled == null) return;
        _renderuje = true;
        UseWaitCursor = true;
        try
        {
            var (sirkaBodu, vyskaBodu) = _nahled.RozmeryVBodech(_strana);
            var dostupnaSirka = Math.Max(200, _posuvnik.ClientSize.Width - 24);
            var dostupnaVyska = Math.Max(200, _posuvnik.ClientSize.Height - 12);
            var pripasovana = Math.Min(dostupnaSirka, dostupnaVyska * (sirkaBodu / vyskaBodu));
            var sirka = (int)Math.Min(pripasovana * UrovneZoomu[_indexZoomu], NejvetsiSirkaPixelu);
            var novy = await _nahled.VykreslitAsync(_strana, sirka);

            _plocha.PomerSirky = Math.Min(1.0, _sirkaPodpisu / sirkaBodu);
            _plocha.PomerVysky = Math.Min(1.0, _vyskaPodpisu / vyskaBodu);
            if (!_polohaVybrana)
            {
                _podilX = 1.0 - (36.0 + _sirkaPodpisu / 2) / sirkaBodu;
                _podilY = 1.0 - (36.0 + _vyskaPodpisu / 2) / vyskaBodu;
            }
            UpravitDoStranky();

            var stary = _obraz;
            _obraz = novy;
            _plocha.NastavObraz(novy);
            stary?.Dispose();

            _btnZoomMin.Enabled = _indexZoomu > 0;
            _btnZoomMax.Enabled = _indexZoomu < UrovneZoomu.Length - 1;
            AktualizovatStav(false);
            ZajistitViditelnostZnacky();
        }
        finally
        {
            UseWaitCursor = false;
            _renderuje = false;
        }
    }

    private async Task ZmenitStranuAsync(int nova)
    {
        if (_nahled == null || _renderuje) return;
        nova = Math.Min(Math.Max(1, nova), _nahled.PocetStran);
        if (nova == _strana) return;
        _strana = nova;
        _numStrana.Value = nova;
        await VykreslitAsync();
        Oznameni.Oznamit(_plocha, PopisStavu());
    }

    private async Task ZmenitZoomAsync(int posun)
    {
        if (_renderuje) return;
        var novy = Math.Min(Math.Max(0, _indexZoomu + posun), UrovneZoomu.Length - 1);
        if (novy == _indexZoomu) return;
        _indexZoomu = novy;
        await VykreslitAsync();
        Oznameni.Oznamit(_plocha, $"Přiblížení {UrovneZoomu[_indexZoomu] * 100:0} procent.");
    }

    private void UpravitDoStranky()
    {
        var polovinaSirky = _plocha.PomerSirky / 2;
        var polovinaVysky = _plocha.PomerVysky / 2;
        _podilX = Math.Min(Math.Max(_podilX, polovinaSirky), 1.0 - polovinaSirky);
        _podilY = Math.Min(Math.Max(_podilY, polovinaVysky), 1.0 - polovinaVysky);
    }

    private void NastavPolohu(double x, double y, bool oznamit)
    {
        _podilX = x;
        _podilY = y;
        _polohaVybrana = true;
        UpravitDoStranky();
        AktualizovatStav(oznamit);
    }

    private string PopisStavu()
    {
        var pocet = _nahled?.PocetStran ?? 1;
        var poloha = _polohaVybrana
            ? $"Podpis: střed {Math.Round(_podilX * 100)} % zleva a {Math.Round((1 - _podilY) * 100)} % odspodu."
            : "Poloha zatím není vybraná, nabízí se pravý dolní roh.";
        return $"Strana {_strana} z {pocet}. {poloha}";
    }

    private void AktualizovatStav(bool oznamit)
    {
        _plocha.PodilX = _podilX;
        _plocha.PodilY = _podilY;
        _plocha.Invalidate();
        var popis = PopisStavu();
        _lblStav.Text = popis;
        _plocha.AccessibleDescription = popis;
        if (oznamit) Oznameni.Oznamit(_plocha, popis);
        ZajistitViditelnostZnacky();
    }

    private void ZajistitViditelnostZnacky()
    {
        if (_plocha.Width <= 0 || _plocha.Height <= 0) return;

        var sirka = (int)(_plocha.PomerSirky * _plocha.Width);
        var vyska = (int)(_plocha.PomerVysky * _plocha.Height);
        var x = (int)(_podilX * _plocha.Width) - sirka / 2;
        var y = (int)(_podilY * _plocha.Height) - vyska / 2;

        var okno = _posuvnik.ClientSize;
        var posun = _posuvnik.AutoScrollPosition;
        var noveX = -posun.X;
        var noveY = -posun.Y;

        if (x + posun.X < 0) noveX = x - 12;
        else if (x + sirka + posun.X > okno.Width) noveX = x + sirka - okno.Width + 12;
        if (y + posun.Y < 0) noveY = y - 12;
        else if (y + vyska + posun.Y > okno.Height) noveY = y + vyska - okno.Height + 12;

        if (noveX != -posun.X || noveY != -posun.Y)
            _posuvnik.AutoScrollPosition = new Point(Math.Max(0, noveX), Math.Max(0, noveY));
    }

    private bool ZpracovatKlavesu(Keys klavesy)
    {
        var kod = klavesy & Keys.KeyCode;
        var krok = (klavesy & Keys.Shift) != 0 ? 0.05 : (klavesy & Keys.Control) != 0 ? 0.0025 : 0.01;

        switch (kod)
        {
            case Keys.Left: NastavPolohu(_podilX - krok, _podilY, true); return true;
            case Keys.Right: NastavPolohu(_podilX + krok, _podilY, true); return true;
            case Keys.Up: NastavPolohu(_podilX, _podilY - krok, true); return true;
            case Keys.Down: NastavPolohu(_podilX, _podilY + krok, true); return true;
            case Keys.PageUp: _ = ZmenitStranuAsync(_strana - 1); return true;
            case Keys.PageDown: _ = ZmenitStranuAsync(_strana + 1); return true;
            case Keys.Add:
            case Keys.Oemplus: _ = ZmenitZoomAsync(+1); return true;
            case Keys.Subtract:
            case Keys.OemMinus: _ = ZmenitZoomAsync(-1); return true;
        }
        return false;
    }
}
