using static DeskScape.Native;

namespace DeskScape;

/// <summary>Fenêtre enfant placée derrière les icônes du bureau, sur l'écran principal.</summary>
internal sealed class WallpaperWindow : NativeWindow
{
    readonly Engine _engine;
    public IntPtr ParentHandle { get; }

    public WallpaperWindow(Engine engine, IntPtr parent, Rectangle monitor)
    {
        _engine = engine;
        ParentHandle = parent;

        // Position de l'écran principal dans le repère de la fenêtre parente (qui couvre tous les écrans).
        var origin = new POINT(monitor.X, monitor.Y);
        ScreenToClient(parent, ref origin);

        CreateHandle(new CreateParams
        {
            Caption = "DeskScape",
            Parent = parent,
            Style = WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS,
            ExStyle = WS_EX_NOACTIVATE,
            X = origin.X,
            Y = origin.Y,
            Width = monitor.Width,
            Height = monitor.Height,
        });

        // Si on a dû se rabattre sur Progman, on se place juste derrière les icônes.
        if (ClassOf(parent) == "Progman")
        {
            IntPtr defView = FindWindowEx(parent, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
                SetWindowPos(Handle, defView, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
        _engine.Target = Handle;
    }

    public bool Alive => Handle != IntPtr.Zero && IsWindow(Handle) && IsWindow(ParentHandle);

    protected override void WndProc(ref Message m)
    {
        switch ((uint)m.Msg)
        {
            case WM_ERASEBKGND:
                m.Result = new IntPtr(1);
                return;
            case WM_PAINT:
                BeginPaint(m.HWnd, out var ps);
                _engine.Present(ps.hdc);
                EndPaint(m.HWnd, ref ps);
                m.Result = IntPtr.Zero;
                return;
            case WM_NCHITTEST:
                m.Result = new IntPtr(-1); // HTTRANSPARENT
                return;
        }
        base.WndProc(ref m);
    }

    protected override void OnHandleChange()
    {
        base.OnHandleChange();
        if (Handle == IntPtr.Zero) _engine.Target = IntPtr.Zero;
    }

    public void Close()
    {
        _engine.Target = IntPtr.Zero;
        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}
