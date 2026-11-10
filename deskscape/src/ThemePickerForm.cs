using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace DeskScape;

/// <summary>Fenêtre principale : galerie des paysages et réglages.</summary>
internal sealed class ThemePickerForm : Form
{
    static readonly Color Bg = Color.White;
    static readonly Color Ink = Color.FromArgb(24, 24, 24);
    static readonly Color Muted = Color.FromArgb(120, 120, 116);

    readonly TrayApp _app;
    readonly FlowLayoutPanel _grid;
    readonly List<ThemeCard> _cards = new();
    readonly System.Windows.Forms.Timer _anim;

    public ThemePickerForm(TrayApp app)
    {
        _app = app;
        Text = "DeskScape";
        Icon = AppIcon.Create();
        BackColor = Bg;
        ForeColor = Ink;
        Font = new Font("Segoe UI", 9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1120, 760);
        MinimumSize = new Size(560, 480);
        DoubleBuffered = true;

        var header = new Panel { Dock = DockStyle.Top, Height = 118, BackColor = Bg, Padding = new Padding(32, 26, 32, 0) };
        header.Controls.Add(new Label
        {
            Text = "Vos icônes font partie du décor. Cliquez sur un paysage pour l'appliquer.",
            ForeColor = Muted, AutoSize = true, Font = new Font("Segoe UI", 10f), Location = new Point(34, 78),
        });
        header.Controls.Add(new Label
        {
            Text = "Choisissez votre paysage.",
            ForeColor = Ink, AutoSize = true, Font = new Font("Segoe UI Light", 26f), Location = new Point(28, 22),
        });

        _grid = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, BackColor = Bg, Padding = new Padding(26, 8, 26, 16),
        };
        foreach (var t in Theme.All)
        {
            var card = new ThemeCard(t) { Margin = new Padding(8) };
            card.Click += (_, _) => { _app.SelectTheme(t); RefreshActive(); };
            _cards.Add(card);
            _grid.Controls.Add(card);
        }

        var footer = BuildFooter();
        Controls.Add(_grid);
        Controls.Add(footer);
        Controls.Add(header);
        RefreshActive();

        _anim = new System.Windows.Forms.Timer { Interval = 50 };
        _anim.Tick += (_, _) => { foreach (var c in _cards) c.Animate(0.05f); };
        _anim.Start();
    }

    Control BuildFooter()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 64, BackColor = Color.FromArgb(248, 248, 246),
            Padding = new Padding(30, 16, 30, 0), WrapContents = false,
        };
        bar.Paint += (_, e) => e.Graphics.DrawLine(new Pen(Color.FromArgb(232, 232, 228)), 0, 0, bar.Width, 0);

        bar.Controls.Add(Toggle("Cycle jour / nuit", _app.Settings.DayNight, v => _app.SetDayNight(v)));
        bar.Controls.Add(Toggle("Lancer au démarrage", Settings.StartWithWindows, v => { try { Settings.StartWithWindows = v; } catch { } }));
        bar.Controls.Add(Toggle("Pause", _app.ManualPause, v => _app.SetPause(v)));

        bar.Controls.Add(new Label { Text = "Fluidité", AutoSize = true, ForeColor = Muted, Margin = new Padding(18, 6, 6, 0) });
        var fps = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, FlatStyle = FlatStyle.Flat };
        var values = new[] { 15, 30, 60 };
        fps.Items.AddRange(new object[] { "Économe · 15 i/s", "Normale · 30 i/s", "Maximale · 60 i/s" });
        fps.SelectedIndex = Math.Max(0, Array.IndexOf(values, _app.Settings.Fps));
        fps.SelectedIndexChanged += (_, _) => _app.SetFps(values[fps.SelectedIndex]);
        bar.Controls.Add(fps);
        return bar;
    }

    static CheckBox Toggle(string text, bool value, Action<bool> changed)
    {
        var cb = new CheckBox
        {
            Text = text, Checked = value, AutoSize = true, Margin = new Padding(0, 4, 22, 0),
            FlatStyle = FlatStyle.System, ForeColor = Ink,
        };
        cb.CheckedChanged += (_, _) => changed(cb.Checked);
        return cb;
    }

    void RefreshActive()
    {
        foreach (var c in _cards) c.Active = c.Theme.Id == _app.Settings.Theme;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _anim.Stop();
        _anim.Dispose();
        base.OnFormClosed(e);
    }
}

/// <summary>Carte d'un thème : badge, nom, description et aperçu vivant.</summary>
internal sealed class ThemeCard : Control
{
    const int CardW = 196, CardH = 268, ThumbH = 128, Radius = 16;
    public Theme Theme { get; }
    readonly Scene _scene;
    readonly Bitmap _thumb;
    bool _hover, _active;

    public bool Active
    {
        get => _active;
        set { if (_active != value) { _active = value; Invalidate(); } }
    }

    public ThemeCard(Theme theme)
    {
        Theme = theme;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Size = new Size(CardW, CardH);
        Cursor = Cursors.Hand;
        BackColor = Color.White;

        // Mini bureau : quelques icônes en haut à gauche et une à droite.
        int tw = CardW * 2, th = ThumbH * 2;
        _scene = new Scene(tw, th, theme, seed: 7 + theme.Id.Length) { ShowIconMarkers = true };
        var icons = new List<IconBox>();
        for (int c = 0; c < 2; c++) for (int r = 0; r < 3; r++) icons.Add(new IconBox(6 + c * 30, 6 + r * 30, 28, 26));
        icons.Add(new IconBox(tw * 0.62f, th * 0.45f, 28, 26));
        icons.Add(new IconBox(tw * 0.62f + 30, th * 0.45f, 28, 26));
        _scene.SetIcons(icons);
        _scene.Settle();
        _scene.Hour = 13f;
        _scene.T = theme.Id.Length * 3.1f;
        _thumb = new Bitmap(_scene.W, _scene.H, PixelFormat.Format32bppRgb);
        _scene.Step(0.01f);
        CopyThumb();
    }

    void CopyThumb()
    {
        var data = _thumb.LockBits(new Rectangle(0, 0, _thumb.Width, _thumb.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try
        {
            for (int y = 0; y < _scene.H; y++)
                System.Runtime.InteropServices.Marshal.Copy(_scene.Px, y * _scene.W, data.Scan0 + y * data.Stride, _scene.W);
        }
        finally { _thumb.UnlockBits(data); }
    }

    public void Animate(float dt)
    {
        if (!_hover && !_active) return;
        _scene.Step(dt);
        CopyThumb();
        Invalidate(ThumbRect);
    }

    Rectangle ThumbRect => new(8, CardH - ThumbH - 8, CardW - 16, ThumbH);

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? Color.White);

        var card = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
        using (var path = Rounded(card, Radius))
        {
            if (_hover || _active)
            {
                using var sh = Rounded(new RectangleF(card.X + 1, card.Y + 3, card.Width - 2, card.Height - 2), Radius);
                using var shb = new SolidBrush(Color.FromArgb(18, 0, 0, 0));
                g.FillPath(shb, sh);
            }
            using var bg = new SolidBrush(Color.FromArgb(244, 244, 241));
            g.FillPath(bg, path);
            if (_active)
            {
                using var pen = new Pen(Color.FromArgb(190, 190, 186), 1.5f);
                g.DrawPath(pen, path);
            }
        }

        // badge
        string badge = _active ? "Actif" : "Paysage";
        using var badgeFont = new Font("Segoe UI", 7.5f);
        var bs = g.MeasureString(badge, badgeFont);
        float bx = 12, by = 12, bw = bs.Width + (_active ? 20 : 12), bh = 20;
        using (var bp = Rounded(new RectangleF(bx, by, bw, bh), bh / 2))
        {
            using var bb = new SolidBrush(_active ? Color.FromArgb(22, 22, 22) : Color.FromArgb(230, 230, 226));
            g.FillPath(bb, bp);
        }
        using (var tb = new SolidBrush(_active ? Color.White : Color.FromArgb(110, 110, 106)))
        {
            if (_active) g.FillEllipse(tb, bx + 8, by + 8, 4, 4);
            g.DrawString(badge, badgeFont, tb, bx + (_active ? 15 : 6), by + 3);
        }
        // flèche
        using (var ap = new Pen(Color.FromArgb(120, 120, 116), 1.4f))
        {
            float ax = Width - 24, ay = 16;
            g.DrawLine(ap, ax, ay + 9, ax + 9, ay);
            g.DrawLine(ap, ax + 3, ay, ax + 9, ay);
            g.DrawLine(ap, ax + 9, ay, ax + 9, ay + 6);
        }

        using (var nameFont = new Font("Segoe UI", 15f))
        using (var nb = new SolidBrush(Color.FromArgb(24, 24, 24)))
            g.DrawString(Theme.Name, nameFont, nb, 10, 42);
        using (var tagFont = new Font("Segoe UI", 8.5f))
        using (var mb = new SolidBrush(Color.FromArgb(120, 120, 116)))
            g.DrawString(Theme.Tagline, tagFont, mb, new RectangleF(12, 74, Width - 24, 48));

        var tr = ThumbRect;
        using (var clip = Rounded(tr, 12))
        {
            g.SetClip(clip);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(_thumb, tr);
            g.ResetClip();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _thumb.Dispose();
        base.Dispose(disposing);
    }
}
