using Microsoft.Win32;

namespace DeskScape;

/// <summary>Application en arrière-plan avec une icône dans la zone de notification.</summary>
internal sealed class TrayApp : ApplicationContext
{
    public Settings Settings { get; } = Settings.Load();
    public bool ManualPause { get; private set; }

    readonly NotifyIcon _tray;
    readonly System.Windows.Forms.Timer _monitor;
    readonly SynchronizationContext _ui;
    Engine? _engine;
    WallpaperWindow? _window;
    ThemePickerForm? _picker;
    Rectangle _monitorRect;
    List<IconBox>? _lastIcons;
    bool _locked;
    DateTime _nextAttach = DateTime.MinValue;

    public TrayApp()
    {
        _tray = new NotifyIcon
        {
            Icon = AppIcon.Create(),
            Text = "DeskScape — fond d'écran vivant",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _tray.DoubleClick += (_, _) => ShowPicker();
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        _monitor = new System.Windows.Forms.Timer { Interval = 500 };
        _monitor.Tick += (_, _) => Tick();
        Attach();
        _monitor.Start();

        if (Settings.IsNew)
        {
            Settings.Save();
            _ui.Post(_ => ShowPicker(), null);
        }
    }

    // ------------------------------------------------------------------ réglages

    public void SelectTheme(Theme t)
    {
        Settings.Theme = t.Id;
        Settings.Save();
        _engine?.SetTheme(t);
    }

    public void SetDayNight(bool on)
    {
        Settings.DayNight = on;
        Settings.Save();
        if (_engine != null) _engine.DayNight = on;
    }

    public void SetFps(int fps)
    {
        Settings.Fps = fps;
        Settings.Save();
        if (_engine != null) _engine.Fps = fps;
    }

    public void SetPause(bool on)
    {
        ManualPause = on;
        Tick();
    }

    public void ShowPicker()
    {
        if (_picker == null || _picker.IsDisposed)
        {
            _picker = new ThemePickerForm(this);
            _picker.FormClosed += (_, _) => _picker = null;
            _picker.Show();
        }
        else
        {
            if (_picker.WindowState == FormWindowState.Minimized) _picker.WindowState = FormWindowState.Normal;
            _picker.Activate();
        }
    }

    ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };
        var open = new ToolStripMenuItem("Choisir un paysage…") { Font = new Font(menu.Font, FontStyle.Bold) };
        open.Click += (_, _) => ShowPicker();
        menu.Items.Add(open);
        menu.Items.Add(new ToolStripSeparator());

        var themes = new ToolStripMenuItem("Thème");
        foreach (var t in Theme.All)
        {
            var item = new ToolStripMenuItem(t.Name) { Tag = t };
            item.Click += (_, _) => SelectTheme(t);
            themes.DropDownItems.Add(item);
        }
        menu.Items.Add(themes);

        var pause = new ToolStripMenuItem("Pause");
        pause.Click += (_, _) => SetPause(!ManualPause);
        menu.Items.Add(pause);

        var preview = new ToolStripMenuItem("Tester dans une fenêtre…");
        preview.Click += (_, _) => new PreviewForm(Theme.ById(Settings.Theme)).Show();
        menu.Items.Add(preview);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quitter", null, (_, _) => ExitThread());

        menu.Opening += (_, _) =>
        {
            pause.Checked = ManualPause;
            foreach (ToolStripMenuItem i in themes.DropDownItems) i.Checked = ((Theme)i.Tag!).Id == Settings.Theme;
        };
        return menu;
    }

    // ------------------------------------------------------------------ bureau

    void Attach()
    {
        Detach();
        _nextAttach = DateTime.Now.AddSeconds(3);
        var screen = Screen.PrimaryScreen;
        if (screen == null) return;
        _monitorRect = screen.Bounds;
        IntPtr parent = DesktopHost.FindWallpaperParent();
        if (parent == IntPtr.Zero) return;

        _engine = new Engine(_monitorRect.Width, _monitorRect.Height, Theme.ById(Settings.Theme))
        {
            Fps = Settings.Fps,
            DayNight = Settings.DayNight,
        };
        try
        {
            _window = new WallpaperWindow(_engine, parent, _monitorRect);
        }
        catch
        {
            _engine.Dispose();
            _engine = null;
            return;
        }
        _lastIcons = null;
        var icons = DesktopHost.ReadIcons(_monitorRect);
        if (icons != null) { _engine.SetIcons(icons); _lastIcons = icons; }
        _engine.Start();
    }

    void Detach()
    {
        _engine?.Stop();
        _window?.Close();
        _window = null;
        _engine?.Dispose();
        _engine = null;
    }

    void Tick()
    {
        // L'Explorateur a redémarré, ou la fenêtre a disparu : on se raccroche.
        if (_window == null || !_window.Alive)
        {
            if (DateTime.Now >= _nextAttach) Attach();
            return;
        }
        if (_engine == null) return;

        bool pause = ManualPause || _locked || DesktopHost.IsMonitorCovered(_monitorRect);
        _engine.Paused = pause;
        if (pause) return;

        var icons = DesktopHost.ReadIcons(_monitorRect);
        if (icons != null && (_lastIcons == null || !icons.SequenceEqual(_lastIcons)))
        {
            _lastIcons = icons;
            _engine.SetIcons(icons);
        }
    }

    void OnDisplayChanged(object? sender, EventArgs e) => _ui.Post(_ => Attach(), null);

    void OnSessionSwitch(object? sender, SessionSwitchEventArgs e) =>
        _locked = e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect;

    protected override void ExitThreadCore()
    {
        _monitor.Stop();
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _picker?.Close();
        Detach();
        DesktopHost.RestoreWallpaper();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}
