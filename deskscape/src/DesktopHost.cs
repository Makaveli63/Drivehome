using System.Runtime.InteropServices;
using System.Text;
using static DeskScape.Native;

namespace DeskScape;

/// <summary>Tout ce qui touche au bureau Windows : fenêtre derrière les icônes, position des icônes, détection plein écran.</summary>
internal static class DesktopHost
{
    /// <summary>
    /// Trouve la fenêtre qui se trouve derrière les icônes du bureau et dans laquelle on peut dessiner.
    /// Gère l'ancienne organisation (WorkerW de premier niveau) et celle de Windows 11 24H2 (WorkerW enfant de Progman).
    /// </summary>
    public static IntPtr FindWallpaperParent()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;

        // Demande à l'Explorateur de créer la fenêtre WorkerW située derrière les icônes.
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), SMTO_NORMAL, 1000, out _);
        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, SMTO_NORMAL, 1000, out _);

        // Windows 11 24H2 et suivants : WorkerW est un enfant de Progman.
        IntPtr child = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        if (child != IntPtr.Zero) return child;

        // Organisation classique : le WorkerW qui suit celui contenant SHELLDLL_DefView.
        IntPtr workerw = IntPtr.Zero;
        EnumWindows((top, _) =>
        {
            if (FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            {
                workerw = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return workerw != IntPtr.Zero ? workerw : progman;
    }

    /// <summary>La liste d'icônes du bureau (SysListView32).</summary>
    public static IntPtr FindIconList()
    {
        IntPtr progman = FindWindow("Progman", null);
        IntPtr defView = progman == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            EnumWindows((top, _) =>
            {
                var dv = FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (dv != IntPtr.Zero) { defView = dv; return false; }
                return true;
            }, IntPtr.Zero);
        }
        return defView == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
    }

    /// <summary>
    /// Lit uniquement le rectangle de chaque icône (jamais son nom ni le fichier).
    /// Renvoie null si la lecture a échoué, une liste vide si les icônes sont masquées.
    /// </summary>
    public static List<IconBox>? ReadIcons(Rectangle monitor)
    {
        IntPtr lv = FindIconList();
        if (lv == IntPtr.Zero) return null;
        var result = new List<IconBox>();
        if (!IsWindowVisible(lv)) return result;

        if (SendMessageTimeout(lv, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 300, out var countPtr) == IntPtr.Zero)
            return null;
        int count = Math.Min((int)countPtr, 2000);
        if (count <= 0) return result;

        GetWindowThreadProcessId(lv, out uint pid);
        IntPtr proc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
        if (proc == IntPtr.Zero) return null;
        var size = (UIntPtr)16;
        IntPtr remote = VirtualAllocEx(proc, IntPtr.Zero, size, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
        if (remote == IntPtr.Zero) { CloseHandle(proc); return null; }
        try
        {
            var buf = new byte[16];
            for (int i = 0; i < count; i++)
            {
                Array.Clear(buf); // rect.left = LVIR_BOUNDS (0) : icône + libellé
                if (!WriteProcessMemory(proc, remote, buf, size, out _)) return null;
                if (SendMessageTimeout(lv, LVM_GETITEMRECT, new IntPtr(i), remote, SMTO_ABORTIFHUNG, 300, out var ok) == IntPtr.Zero || ok == IntPtr.Zero)
                    continue;
                if (!ReadProcessMemory(proc, remote, buf, size, out _)) return null;
                int l = BitConverter.ToInt32(buf, 0), t = BitConverter.ToInt32(buf, 4);
                int r = BitConverter.ToInt32(buf, 8), b = BitConverter.ToInt32(buf, 12);
                var p = new POINT(l, t);
                ClientToScreen(lv, ref p);
                int w = r - l, h = b - t;
                if (w <= 0 || h <= 0) continue;
                var box = new Rectangle(p.X, p.Y, w, h);
                if (!monitor.IntersectsWith(box)) continue;
                result.Add(new IconBox(p.X - monitor.X, p.Y - monitor.Y, w, h));
            }
        }
        finally
        {
            VirtualFreeEx(proc, remote, UIntPtr.Zero, MEM_RELEASE);
            CloseHandle(proc);
        }
        result.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        return result;
    }

    static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow",
    };

    /// <summary>Vrai si une fenêtre agrandie ou plein écran recouvre l'écran principal.</summary>
    public static bool IsMonitorCovered(Rectangle monitor)
    {
        IntPtr primary = MonitorFromPoint(new POINT(monitor.X + 1, monitor.Y + 1), 1);
        uint self = (uint)Environment.ProcessId;
        bool covered = false;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            long ex = (long)GetWindowLongPtr(h, GWL_EXSTYLE);
            if ((ex & (WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT)) != 0) return true;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == self) return true;
            if (ShellClasses.Contains(ClassOf(h))) return true;
            if (MonitorFromWindow(h, 0) != primary) return true;
            if (!GetWindowRect(h, out var r)) return true;
            bool full = r.Left <= monitor.Left && r.Top <= monitor.Top && r.Right >= monitor.Right && r.Bottom >= monitor.Bottom;
            if (IsZoomed(h) || full) { covered = true; return false; }
            return true;
        }, IntPtr.Zero);
        return covered;
    }

    /// <summary>Redessine le fond d'écran Windows d'origine (à la fermeture).</summary>
    public static void RestoreWallpaper()
    {
        var sb = new StringBuilder(520);
        if (SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0))
            SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, sb, 0);
    }
}
