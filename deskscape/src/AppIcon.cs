using System.Drawing.Drawing2D;

namespace DeskScape;

/// <summary>Petite icône dessinée à la volée : une île sur la mer.</summary>
internal static class AppIcon
{
    public static Icon Create()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var sea = new SolidBrush(Color.FromArgb(0x2C, 0x8F, 0xC4));
            g.FillEllipse(sea, 1, 1, 30, 30);
            using var sand = new SolidBrush(Color.FromArgb(0xF2, 0xDB, 0xA2));
            g.FillEllipse(sand, 7, 12, 19, 13);
            using var grass = new SolidBrush(Color.FromArgb(0x5E, 0xB0, 0x48));
            g.FillEllipse(grass, 10, 14, 13, 8);
            using var trunk = new Pen(Color.FromArgb(0x7A, 0x52, 0x30), 2);
            g.DrawLine(trunk, 16, 18, 18, 8);
            using var leaf = new Pen(Color.FromArgb(0x2F, 0x7A, 0x34), 2);
            g.DrawLine(leaf, 18, 8, 12, 9);
            g.DrawLine(leaf, 18, 8, 24, 9);
            g.DrawLine(leaf, 18, 8, 14, 13);
            g.DrawLine(leaf, 18, 8, 23, 13);
        }
        IntPtr h = bmp.GetHicon();
        return Icon.FromHandle(h);
    }
}
