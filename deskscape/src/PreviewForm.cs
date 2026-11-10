namespace DeskScape;

/// <summary>
/// Fenêtre d'aperçu : montre le paysage avec de fausses icônes que l'on peut déplacer à la souris.
/// Touches 1 à 9 : changer de thème. N : basculer jour/nuit. Clic droit : ajouter une icône.
/// </summary>
internal sealed class PreviewForm : Form
{
    readonly Engine _engine;
    readonly List<IconBox> _icons = new();
    readonly int _sw, _sh;
    int _drag = -1;
    float _dx, _dy;
    bool _night;

    public PreviewForm(Theme theme)
    {
        Text = "DeskScape — aperçu (glisser les icônes · clic droit : ajouter · 1-9 : thème · N : nuit)";
        var area = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        _sw = area.Width; _sh = area.Height;
        ClientSize = new Size(_sw / 2, _sh / 2);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIcon.Create();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
        KeyPreview = true;

        for (int i = 0; i < 7; i++) _icons.Add(new IconBox(8, 8 + i * 100, 76, 90));
        for (int i = 0; i < 3; i++) _icons.Add(new IconBox(92, 8 + i * 100, 76, 90));
        _icons.Add(new IconBox(_sw * 0.6f, _sh * 0.4f, 76, 90));

        // La scène est calculée à la taille de l'écran puis affichée réduite de moitié.
        _engine = new Engine(_sw, _sh, theme) { ShowIconMarkers = true, DayNight = false, DestW = _sw / 2, DestH = _sh / 2 };
        _engine.SetIcons(_icons.ToList());
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _engine.Target = Handle;
        _engine.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        IntPtr hdc = e.Graphics.GetHdc();
        try { _engine.Present(hdc); } finally { e.Graphics.ReleaseHdc(hdc); }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_engine == null) return;
        _engine.DestW = ClientSize.Width;
        _engine.DestH = ClientSize.Height;
        Invalidate();
    }

    (float x, float y) ToScreen(Point p) =>
        (p.X * (float)_sw / Math.Max(1, ClientSize.Width), p.Y * (float)_sh / Math.Max(1, ClientSize.Height));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        var (x, y) = ToScreen(e.Location);
        if (e.Button == MouseButtons.Right)
        {
            _icons.Add(new IconBox(x - 38, y - 45, 76, 90));
            _engine.SetIcons(_icons.ToList());
            return;
        }
        for (int i = _icons.Count - 1; i >= 0; i--)
        {
            var b = _icons[i];
            if (x >= b.X && x <= b.X + b.W && y >= b.Y && y <= b.Y + b.H) { _drag = i; _dx = x - b.X; _dy = y - b.Y; return; }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_drag < 0) return;
        var (x, y) = ToScreen(e.Location);
        var b = _icons[_drag];
        _icons[_drag] = b with { X = x - _dx, Y = y - _dy };
        _engine.SetIcons(_icons.ToList());
    }

    protected override void OnMouseUp(MouseEventArgs e) => _drag = -1;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int n = e.KeyCode - Keys.D1;
        if (n < 0 || n >= Theme.All.Length) n = e.KeyCode - Keys.NumPad1;
        if (n >= 0 && n < Theme.All.Length) _engine.SetTheme(Theme.All[n]);
        if (e.KeyCode == Keys.N) { _night = !_night; _engine.HourOverride = _night ? 23f : -1f; }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _engine.Dispose();
        base.OnFormClosed(e);
    }
}
