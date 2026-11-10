using System.Diagnostics;
using System.Runtime.InteropServices;
using static DeskScape.Native;

namespace DeskScape;

/// <summary>Fait tourner la scène sur un fil d'exécution séparé et copie chaque image dans la fenêtre cible.</summary>
internal sealed class Engine : IDisposable
{
    readonly object _frameLock = new();
    readonly AutoResetEvent _wake = new(false);
    Scene _scene;
    int[] _front;
    readonly int _fw, _fh;
    Thread? _thread;
    volatile bool _run;
    volatile bool _paused;
    volatile IReadOnlyList<IconBox>? _pendingIcons;
    volatile Theme? _pendingTheme;
    bool _firstIcons = true;

    public volatile IntPtr Target;
    public int TargetW, TargetH;
    public volatile int Fps = 30;
    public volatile bool DayNight = true;
    public volatile bool ShowIconMarkers;
    /// <summary>Heure imposée (aperçu) ; négative = heure réelle.</summary>
    public volatile float HourOverride = -1f;
    /// <summary>Taille d'affichage imposée (aperçu) ; 0 = taille de l'écran.</summary>
    public volatile int DestW, DestH;

    public Engine(int width, int height, Theme theme)
    {
        _scene = new Scene(width, height, theme);
        _fw = _scene.W * _scene.Scale;
        _fh = _scene.H * _scene.Scale;
        _front = new int[_fw * _fh];
        TargetW = width; TargetH = height;
    }

    public void SetIcons(IReadOnlyList<IconBox> icons) => _pendingIcons = icons;
    public void SetTheme(Theme theme) { _pendingTheme = theme; _wake.Set(); }

    public bool Paused
    {
        get => _paused;
        set { _paused = value; if (!value) _wake.Set(); }
    }

    public void Start()
    {
        if (_run) return;
        _run = true;
        _thread = new Thread(Loop) { IsBackground = true, Name = "DeskScape render", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    public void Stop()
    {
        _run = false;
        _wake.Set();
        _thread?.Join(2000);
        _thread = null;
    }

    void Loop()
    {
        var sw = Stopwatch.StartNew();
        double last = sw.Elapsed.TotalSeconds;
        bool themeChanged = false;
        while (_run)
        {
            if (_pendingTheme is { } th) { _pendingTheme = null; _scene.Theme = th; themeChanged = true; }
            if (_paused && !themeChanged)
            {
                _wake.WaitOne(300);
                last = sw.Elapsed.TotalSeconds;
                continue;
            }
            themeChanged = false;

            double now = sw.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.1, now - last);
            last = now;

            if (_pendingIcons is { } icons)
            {
                _pendingIcons = null;
                _scene.SetIcons(icons);
                if (_firstIcons) { _scene.Settle(); _firstIcons = false; }
            }
            _scene.ShowIconMarkers = ShowIconMarkers;
            _scene.Hour = HourOverride >= 0 ? HourOverride : DayNight ? (float)DateTime.Now.TimeOfDay.TotalHours : 12f;
            _scene.Step(dt);

            lock (_frameLock) Upscaler.Bilinear(_scene.Px, _scene.W, _scene.H, _scene.Scale, _front);
            Present();

            double spent = sw.Elapsed.TotalSeconds - now;
            int sleep = (int)((1.0 / Math.Max(5, Fps) - spent) * 1000);
            if (sleep > 0) _wake.WaitOne(sleep);
        }
    }

    /// <summary>Copie la dernière image dans la fenêtre (depuis n'importe quel fil).</summary>
    public void Present(IntPtr hdc = default)
    {
        IntPtr hwnd = Target;
        bool own = hdc == IntPtr.Zero;
        if (own)
        {
            if (hwnd == IntPtr.Zero) return;
            hdc = GetDC(hwnd);
        }
        if (hdc == IntPtr.Zero) return;
        try
        {
            var bmi = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = _fw,
                biHeight = -_fh, // de haut en bas
                biPlanes = 1,
                biBitCount = 32,
            };
            lock (_frameLock)
            {
                int dw = DestW > 0 ? DestW : _fw;
                int dh = DestH > 0 ? DestH : _fh;
                if (dw != _fw || dh != _fh)
                {
                    SetStretchBltMode(hdc, 4 /* HALFTONE : réduction lissée (aperçu) */);
                    SetBrushOrgEx(hdc, 0, 0, IntPtr.Zero);
                }
                StretchDIBits(hdc, 0, 0, dw, dh,
                    0, 0, _fw, _fh, _front, ref bmi, 0, 0x00CC0020 /* SRCCOPY */);
            }
        }
        finally
        {
            if (own) ReleaseDC(hwnd, hdc);
        }
    }

    public void Dispose()
    {
        Stop();
        _wake.Dispose();
    }
}
