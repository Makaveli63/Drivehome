namespace DeskScape;

/// <summary>Agrandissement bilinéaire (facteur entier) réparti sur tous les cœurs : rendu lisse, sans gros pixels.</summary>
public static class Upscaler
{
    public static void Bilinear(int[] src, int w, int h, int scale, int[] dst)
    {
        if (scale <= 1) { Array.Copy(src, dst, Math.Min(src.Length, dst.Length)); return; }
        int dw = w * scale, dh = h * scale;
        // Pour chaque colonne/ligne de sortie : pixel source de gauche/haut et poids (0..256) du voisin.
        var x0 = new int[dw]; var wx = new int[dw];
        for (int x = 0; x < dw; x++)
        {
            float fx = (x + 0.5f) / scale - 0.5f;
            int ix = (int)MathF.Floor(fx);
            int f = (int)((fx - ix) * 256f);
            if (ix < 0) { ix = 0; f = 0; }
            if (ix >= w - 1) { ix = w - 2; f = 256; }
            x0[x] = ix; wx[x] = f;
        }
        Parallel.For(0, dh, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, y =>
        {
            float fy = (y + 0.5f) / scale - 0.5f;
            int iy = (int)MathF.Floor(fy);
            int fyw = (int)((fy - iy) * 256f);
            if (iy < 0) { iy = 0; fyw = 0; }
            if (iy >= h - 1) { iy = h - 2; fyw = 256; }
            int r0 = iy * w, r1 = r0 + w, o = y * dw;
            for (int x = 0; x < dw; x++)
            {
                int a = x0[x], fxw = wx[x];
                int top = Mix(src[r0 + a], src[r0 + a + 1], fxw);
                int bot = Mix(src[r1 + a], src[r1 + a + 1], fxw);
                dst[o + x] = Mix(top, bot, fyw);
            }
        });
    }

    static int Mix(int a, int b, int t)
    {
        // rouge et bleu traités ensemble, puis vert
        uint it = (uint)(256 - t), ut = (uint)t;
        uint rb = ((((uint)a & 0xFF00FFu) * it + ((uint)b & 0xFF00FFu) * ut) >> 8) & 0xFF00FFu;
        uint g = ((((uint)a & 0x00FF00u) * it + ((uint)b & 0x00FF00u) * ut) >> 8) & 0x00FF00u;
        return (int)(rb | g);
    }
}
