namespace DeskScape;

/// <summary>Position d'une icône du bureau, en pixels écran, relative à l'écran principal.</summary>
public readonly record struct IconBox(float X, float Y, float W, float H);

/// <summary>
/// Paysage rendu dans un tampon d'environ 960 px de large, puis agrandi et lissé à l'écran.
/// Un "champ" est calculé à partir des icônes : élevé près des icônes, faible loin d'elles.
/// Les thèmes transforment ce champ en terrain (clairière / bordure / nature sauvage).
/// Le décor fixe est mis en cache ; seules les animations sont recalculées à chaque image.
/// </summary>
public sealed class Scene
{
    /// <summary>Seuil bas : en dessous, zone "sauvage" (mer, forêt dense, dunes...).</summary>
    public const float G0 = 0.22f;
    /// <summary>Seuil haut : au-dessus, zone "clairière" sous les icônes.</summary>
    public const float G1 = 0.42f;

    public int W { get; }
    public int H { get; }
    /// <summary>Taille d'un pixel du tampon en pixels écran.</summary>
    public int Scale { get; }
    /// <summary>Facteur de taille des objets (1 = tampon de 640 px de large).</summary>
    public float K { get; }

    /// <summary>Image finale, 0x00RRGGBB, ligne par ligne de haut en bas.</summary>
    public readonly int[] Px;
    /// <summary>Décor fixe (terrain + objets immobiles), recalculé seulement quand il change.</summary>
    public readonly int[] Base;
    /// <summary>Champ final par pixel (icônes + relief).</summary>
    public readonly float[] G;
    /// <summary>Bruit basse fréquence [0,1].</summary>
    public readonly float[] Noise;
    /// <summary>Bruit haute fréquence [0,1] (grain).</summary>
    public readonly float[] Detail;
    /// <summary>Texture périodique 256×256 [0,1] pour les ondulations / le vent.</summary>
    public readonly float[] Wave;
    public const int TexSize = 256;
    /// <summary>Pixels proches du rivage (remplis par le thème), pour animer l'écume à moindre coût.</summary>
    public readonly List<int> Shore = new();

    readonly float[] _f, _tgt, _base, _cloud;
    bool _settling = true, _baseDirty = true;
    IconBox[] _icons = Array.Empty<IconBox>();
    Theme _theme;

    public float T;
    public float Hour = 12f;
    public bool ShowIconMarkers;

    public float LightR = 1, LightG = 1, LightB = 1;
    /// <summary>0 = plein jour, 1 = pleine nuit.</summary>
    public float Night;

    public Theme Theme
    {
        get => _theme;
        set { if (_theme != value) { _theme = value; _baseDirty = true; } }
    }

    public Scene(int screenW, int screenH, Theme theme, int seed = 7)
    {
        Scale = Math.Max(1, (int)MathF.Round(screenW / 960f));
        W = Math.Max(16, (screenW + Scale - 1) / Scale);
        H = Math.Max(16, (screenH + Scale - 1) / Scale);
        K = W / 640f;
        _theme = theme;
        int n = W * H;
        Px = new int[n];
        Base = new int[n];
        G = new float[n];
        _f = new float[n];
        _tgt = new float[n];
        _base = new float[n];
        Noise = Fbm(W, H, 52f * K, 4, seed, 0, 0);
        Detail = Fbm(W, H, 2.5f, 2, seed + 11, 0, 0);
        var islets = Fbm(W, H, 80f * K, 3, seed + 23, 0, 0);
        for (int i = 0; i < n; i++)
            _base[i] = (Noise[i] - 0.5f) * 0.26f + MathF.Max(0f, islets[i] - 0.84f) * 3.2f;
        _cloud = Fbm(TexSize, TexSize, 64f, 4, seed + 37, TexSize / 64, TexSize / 64);
        Wave = Fbm(TexSize, TexSize, 16f, 3, seed + 41, TexSize / 16, TexSize / 16);
        RebuildG();
    }

    // ------------------------------------------------------------------ icônes

    public void SetIcons(IReadOnlyList<IconBox> icons)
    {
        _icons = icons.Select(b => new IconBox(b.X / Scale, b.Y / Scale, b.W / Scale, b.H / Scale)).ToArray();
        Array.Clear(_tgt);
        foreach (var b in _icons)
        {
            float cx = b.X + b.W * 0.5f, cy = b.Y + b.H * 0.45f;
            float rx = MathF.Max(8f, b.W * 0.5f) * 3.4f + 4f * K;
            float ry = MathF.Max(8f, b.H * 0.5f) * 2.9f + 4f * K;
            int x0 = Math.Max(0, (int)(cx - rx)), x1 = Math.Min(W - 1, (int)(cx + rx) + 1);
            int y0 = Math.Max(0, (int)(cy - ry)), y1 = Math.Min(H - 1, (int)(cy + ry) + 1);
            for (int y = y0; y <= y1; y++)
            {
                float dy = (y + 0.5f - cy) / ry;
                int row = y * W;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx) / rx;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f) continue;
                    float k = 1f - d2;
                    _tgt[row + x] += k * k * 0.85f;
                }
            }
        }
        _settling = true;
    }

    /// <summary>Saute la transition (premier affichage).</summary>
    public void Settle()
    {
        Array.Copy(_tgt, _f, _f.Length);
        _settling = false;
        RebuildG();
        _baseDirty = true;
    }

    void RebuildG()
    {
        for (int i = 0; i < G.Length; i++) G[i] = MathF.Min(_f[i], 1.6f) + _base[i];
    }

    // ------------------------------------------------------------------ rendu

    public void Step(float dt)
    {
        T += dt;
        if (_settling)
        {
            float k = 1f - MathF.Exp(-dt * 2.2f);
            float maxDiff = 0f;
            for (int i = 0; i < _f.Length; i++)
            {
                float d = _tgt[i] - _f[i];
                _f[i] += d * k;
                float a = MathF.Abs(d);
                if (a > maxDiff) maxDiff = a;
            }
            if (maxDiff < 0.003f) { Array.Copy(_tgt, _f, _f.Length); _settling = false; }
            RebuildG();
            _baseDirty = true;
        }

        if (_baseDirty)
        {
            _theme.BuildBase(this);
            Array.Copy(Px, Base, Px.Length);
            _baseDirty = false;
        }
        else Array.Copy(Base, Px, Px.Length);

        ComputeLight();
        _theme.Frame(this);
        PostLight();
        _theme.Glow(this);
        if (ShowIconMarkers) DrawMarkers();
    }

    void ComputeLight()
    {
        ReadOnlySpan<float> hours = stackalloc float[] { 0f, 5f, 6.5f, 8f, 17.5f, 19f, 20.5f, 24f };
        ReadOnlySpan<float> rr = stackalloc float[] { .38f, .38f, 1.0f, 1f, 1f, 1.0f, .38f, .38f };
        ReadOnlySpan<float> gg = stackalloc float[] { .45f, .45f, .84f, 1f, 1f, .80f, .45f, .45f };
        ReadOnlySpan<float> bb = stackalloc float[] { .72f, .72f, .80f, 1f, 1f, .68f, .72f, .72f };
        ReadOnlySpan<float> nn = stackalloc float[] { 1f, 1f, .35f, 0f, 0f, .35f, 1f, 1f };
        float h = ((Hour % 24f) + 24f) % 24f;
        int s = 0;
        while (s < hours.Length - 2 && h > hours[s + 1]) s++;
        float u = (h - hours[s]) / (hours[s + 1] - hours[s]);
        LightR = rr[s] + (rr[s + 1] - rr[s]) * u;
        LightG = gg[s] + (gg[s + 1] - gg[s]) * u;
        LightB = bb[s] + (bb[s + 1] - bb[s]) * u;
        Night = nn[s] + (nn[s + 1] - nn[s]) * u;
    }

    void PostLight()
    {
        float ox = T * 2.2f, oy = T * 0.9f;
        float inv = 1f / (1.6f * K);
        float dayAmt = _theme.CloudShadows ? 1f - Night : 0f;
        bool neutral = LightR > 0.999f && LightG > 0.999f && LightB > 0.999f;
        for (int y = 0; y < H; y++)
        {
            int crow = ((int)(y * inv + oy) & (TexSize - 1)) * TexSize;
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float c = _cloud[crow + ((int)(x * inv + ox) & (TexSize - 1))];
                float f = 1f;
                if (c > 0.5f) { float u = MathF.Min(1f, (c - 0.5f) * 3.2f); f = 1f - u * u * (3 - 2 * u) * 0.10f * dayAmt; }
                if (f > 0.999f && neutral) continue;
                int p = Px[row + x];
                int r = (int)(((p >> 16) & 255) * LightR * f);
                int g = (int)(((p >> 8) & 255) * LightG * f);
                int b = (int)((p & 255) * LightB * f);
                Px[row + x] = (r << 16) | (g << 8) | b;
            }
        }
    }

    void DrawMarkers()
    {
        foreach (var b in _icons)
        {
            float cx = b.X + b.W * 0.5f, cy = b.Y + b.H * 0.33f, r = MathF.Min(b.W, b.H) * 0.27f;
            RoundRect(cx - r, cy - r, cx + r, cy + r, r * 0.35f, 0xF7F9FC, 0.95f);
            RoundRect(cx - r * 0.55f, cy - r * 0.55f, cx + r * 0.55f, cy + r * 0.55f, r * 0.2f, 0x3D7BE0, 0.9f);
            RoundRect(cx - r * 1.1f, b.Y + b.H * 0.72f, cx + r * 1.1f, b.Y + b.H * 0.78f, 1f, 0xFFFFFF, 0.7f);
        }
    }

    // ------------------------------------------------------------------ dessin (anticrénelé)

    public float GAt(float fx, float fy)
    {
        int x = (int)fx, y = (int)fy;
        if (x < 0) x = 0; else if (x >= W) x = W - 1;
        if (y < 0) y = 0; else if (y >= H) y = H - 1;
        return G[y * W + x];
    }

    public float NoiseAt(float fx, float fy)
    {
        int x = Math.Clamp((int)fx, 0, W - 1), y = Math.Clamp((int)fy, 0, H - 1);
        return Noise[y * W + x];
    }

    public float WaveAt(int x, int y) => Wave[(y & (TexSize - 1)) * TexSize + (x & (TexSize - 1))];

    public void Plot(int x, int y, int c)
    {
        if ((uint)x < (uint)W && (uint)y < (uint)H) Px[y * W + x] = c;
    }

    public void Blend(int x, int y, int c, float a)
    {
        if ((uint)x < (uint)W && (uint)y < (uint)H) { int i = y * W + x; Px[i] = Col.Lerp(Px[i], c, a); }
    }

    public void Darken(int x, int y, float f)
    {
        if ((uint)x < (uint)W && (uint)y < (uint)H) { int i = y * W + x; Px[i] = Col.Mul(Px[i], f); }
    }

    public void Add(int x, int y, int c, float a)
    {
        if ((uint)x < (uint)W && (uint)y < (uint)H) { int i = y * W + x; Px[i] = Col.Add(Px[i], c, a); }
    }

    /// <summary>Disque aux bords lissés.</summary>
    public void Disc(float cx, float cy, float r, int c, float alpha = 1f)
    {
        int x0 = (int)MathF.Floor(cx - r - 1), x1 = (int)MathF.Ceiling(cx + r + 1);
        int y0 = (int)MathF.Floor(cy - r - 1), y1 = (int)MathF.Ceiling(cy + r + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                float cov = Col.Clamp01(r - MathF.Sqrt(dx * dx + dy * dy) + 0.5f);
                if (cov > 0) Blend(x, y, c, cov * alpha);
            }
    }

    /// <summary>Ombre douce (ellipse qui s'estompe vers les bords).</summary>
    public void Shadow(float cx, float cy, float rx, float ry, float strength = 0.28f)
    {
        int x0 = (int)MathF.Floor(cx - rx), x1 = (int)MathF.Ceiling(cx + rx);
        int y0 = (int)MathF.Floor(cy - ry), y1 = (int)MathF.Ceiling(cy + ry);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                float d2 = dx * dx + dy * dy;
                if (d2 >= 1f) continue;
                float k = 1f - d2;
                Darken(x, y, 1f - strength * k * k * (2f - k));
            }
    }

    /// <summary>Boule ombrée et lissée (houppier, buisson, rocher...).</summary>
    public void Ball(float cx, float cy, float r, int c, float alpha = 1f)
    {
        int dark = Col.Mul(c, 0.66f), light = Col.Lerp(c, 0xFFFFE8, 0.28f);
        int x0 = (int)MathF.Floor(cx - r - 1), x1 = (int)MathF.Ceiling(cx + r + 1);
        int y0 = (int)MathF.Floor(cy - r - 1), y1 = (int)MathF.Ceiling(cy + r + 1);
        float inv = 1f / r;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                float cov = Col.Clamp01(r - d + 0.5f);
                if (cov <= 0) continue;
                float l = 0.5f - (dx * 0.55f + dy * 0.75f) * inv * 0.6f; // lumière en haut à gauche
                int col = l > 0.5f ? Col.Lerp(c, light, (l - 0.5f) * 2f) : Col.Lerp(dark, c, l * 2f);
                Blend(x, y, col, cov * alpha);
            }
    }

    /// <summary>Segment épais et effilé, aux bords lissés (tronc, feuille, branche...).</summary>
    public void Seg(float x0, float y0, float x1, float y1, float r0, float r1, int c, float alpha = 1f)
    {
        float rm = MathF.Max(r0, r1);
        int bx0 = (int)MathF.Floor(MathF.Min(x0, x1) - rm - 1), bx1 = (int)MathF.Ceiling(MathF.Max(x0, x1) + rm + 1);
        int by0 = (int)MathF.Floor(MathF.Min(y0, y1) - rm - 1), by1 = (int)MathF.Ceiling(MathF.Max(y0, y1) + rm + 1);
        float vx = x1 - x0, vy = y1 - y0;
        float len2 = vx * vx + vy * vy;
        float invLen2 = len2 > 1e-6f ? 1f / len2 : 0f;
        for (int y = by0; y <= by1; y++)
            for (int x = bx0; x <= bx1; x++)
            {
                float px = x + 0.5f - x0, py = y + 0.5f - y0;
                float t = Col.Clamp01((px * vx + py * vy) * invLen2);
                float dx = px - vx * t, dy = py - vy * t;
                float r = r0 + (r1 - r0) * t;
                float cov = Col.Clamp01(r - MathF.Sqrt(dx * dx + dy * dy) + 0.5f);
                if (cov > 0) Blend(x, y, c, cov * alpha);
            }
    }

    public void RoundRect(float x0, float y0, float x1, float y1, float rad, int c, float alpha = 1f)
    {
        float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
        float hx = (x1 - x0) * 0.5f - rad, hy = (y1 - y0) * 0.5f - rad;
        for (int y = (int)MathF.Floor(y0) - 1; y <= (int)MathF.Ceiling(y1) + 1; y++)
            for (int x = (int)MathF.Floor(x0) - 1; x <= (int)MathF.Ceiling(x1) + 1; x++)
            {
                float qx = MathF.Max(MathF.Abs(x + 0.5f - cx) - hx, 0), qy = MathF.Max(MathF.Abs(y + 0.5f - cy) - hy, 0);
                float cov = Col.Clamp01(rad - MathF.Sqrt(qx * qx + qy * qy) + 0.5f);
                if (cov > 0) Blend(x, y, c, cov * alpha);
            }
    }

    /// <summary>Triangle (pointe en haut) aux bords lissés, pour les sapins.</summary>
    public void Tri(float cx, float top, float bottom, float half, int c, int edge, float alpha = 1f)
    {
        float h = bottom - top;
        if (h <= 0) return;
        for (int y = (int)MathF.Floor(top); y <= (int)MathF.Ceiling(bottom); y++)
        {
            float u = Col.Clamp01((y + 0.5f - top) / h);
            float hw = half * u;
            float vcov = Col.Clamp01(bottom - (y + 0.5f) + 0.5f);
            for (int x = (int)MathF.Floor(cx - hw - 1); x <= (int)MathF.Ceiling(cx + hw + 1); x++)
            {
                float d = MathF.Abs(x + 0.5f - cx);
                float cov = Col.Clamp01(hw - d + 0.5f) * vcov;
                if (cov <= 0) continue;
                Blend(x, y, x + 0.5f < cx ? edge : c, cov * alpha);
            }
        }
    }

    /// <summary>
    /// Répartit des objets sur une grille irrégulière (taille de case adaptée à la résolution).
    /// Appelle fn(x, y, champ, hasard) de haut en bas, pour que les objets du bas recouvrent ceux du haut.
    /// </summary>
    public void Scatter(float cell, int seed, Action<float, float, float, float> fn)
    {
        float c = cell * K;
        int cols = (int)(W / c) + 2, rows = (int)(H / c) + 2;
        for (int cy = -1; cy < rows; cy++)
            for (int cx = -1; cx < cols; cx++)
            {
                float x = (cx + Hash(cx, cy, seed)) * c, y = (cy + Hash(cx, cy, seed + 1)) * c;
                if (x < -20 * K || y < -20 * K || x > W + 20 * K || y > H + 40 * K) continue;
                fn(x, y, GAt(x, y), Hash(cx, cy, seed + 2));
            }
    }

    // ------------------------------------------------------------------ bruit

    public static float Hash(int x, int y, int s = 0)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)s * 2246822519u + 0x9E3779B9u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    static int Mod(int a, int m) => m <= 0 ? a : ((a % m) + m) % m;

    static float VNoise(float x, float y, int px, int py, int seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        float u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
        int x0 = Mod(ix, px), x1 = Mod(ix + 1, px), y0 = Mod(iy, py), y1 = Mod(iy + 1, py);
        float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }

    /// <summary>Bruit fractal normalisé à [0,1]. Périodique si periodX/Y &gt; 0.</summary>
    static float[] Fbm(int w, int h, float cell, int octaves, int seed, int periodX, int periodY)
    {
        var r = new float[w * h];
        float min = float.MaxValue, max = float.MinValue;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0, amp = 1, freq = 1f / cell;
                int px = periodX, py = periodY;
                for (int o = 0; o < octaves; o++)
                {
                    sum += VNoise(x * freq, y * freq, px, py, seed + o * 101) * amp;
                    amp *= 0.5f; freq *= 2f; px *= 2; py *= 2;
                }
                r[y * w + x] = sum;
                if (sum < min) min = sum;
                if (sum > max) max = sum;
            }
        float inv = max > min ? 1f / (max - min) : 1f;
        for (int i = 0; i < r.Length; i++) r[i] = (r[i] - min) * inv;
        return r;
    }
}

/// <summary>Petites opérations sur couleurs 0xRRGGBB.</summary>
public static class Col
{
    public static int Lerp(int a, int b, float t)
    {
        if (t <= 0) return a;
        if (t >= 1) return b;
        int ar = (a >> 16) & 255, ag = (a >> 8) & 255, ab = a & 255;
        int br = (b >> 16) & 255, bg = (b >> 8) & 255, bb = b & 255;
        return ((int)(ar + (br - ar) * t) << 16) | ((int)(ag + (bg - ag) * t) << 8) | (int)(ab + (bb - ab) * t);
    }

    public static int Mul(int c, float f)
    {
        int r = Math.Min(255, (int)(((c >> 16) & 255) * f));
        int g = Math.Min(255, (int)(((c >> 8) & 255) * f));
        int b = Math.Min(255, (int)((c & 255) * f));
        return (r << 16) | (g << 8) | b;
    }

    public static int Add(int c, int add, float a)
    {
        int r = Math.Min(255, ((c >> 16) & 255) + (int)(((add >> 16) & 255) * a));
        int g = Math.Min(255, ((c >> 8) & 255) + (int)(((add >> 8) & 255) * a));
        int b = Math.Min(255, (c & 255) + (int)((add & 255) * a));
        return (r << 16) | (g << 8) | b;
    }

    /// <summary>Dégradé à plusieurs couleurs, t dans [0,1].</summary>
    public static int Ramp(float t, params int[] stops)
    {
        t = Clamp01(t) * (stops.Length - 1);
        int i = Math.Min((int)t, stops.Length - 2);
        return Lerp(stops[i], stops[i + 1], t - i);
    }

    public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
    public static float Smooth(float v) { v = Clamp01(v); return v * v * (3 - 2 * v); }
}
