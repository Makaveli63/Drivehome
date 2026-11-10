using static DeskScape.Col;

namespace DeskScape;

/// <summary>
/// Un thème transforme le champ de la scène en paysage.
/// Les thèmes sont sans état (une même instance peut servir à plusieurs scènes en parallèle).
/// </summary>
public abstract class Theme
{
    protected const float G0 = Scene.G0, G1 = Scene.G1;

    public abstract string Id { get; }
    public abstract string Name { get; }
    /// <summary>Courte description affichée dans le sélecteur.</summary>
    public virtual string Tagline => "";
    /// <summary>Ombres de nuages qui glissent sur le paysage.</summary>
    public virtual bool CloudShadows => true;

    public static readonly Theme[] All =
    {
        new MeadowTheme(),
        WaterTheme.Beach(), WaterTheme.Lagoon(), WaterTheme.Lake(), new SkyTheme(), WaterTheme.Ocean(),
        new ForestTheme(ForestKind.Green), new ForestTheme(ForestKind.Blossom), new ForestTheme(ForestKind.Autumn),
        new WinterTheme(), new DesertTheme(), new PondTheme(), new MapTheme(),
    };

    public static Theme ById(string? id) => All.FirstOrDefault(t => t.Id == id) ?? All[1];

    /// <summary>Décor fixe : appelé seulement quand les icônes ou le thème changent.</summary>
    public void BuildBase(Scene s)
    {
        int w = s.W, h = s.H;
        s.Shore.Clear();
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                float g = s.G[i];
                s.Px[i] = Terrain(s, x, y, i, g);
                if (g > G0 - 0.06f && g < G0 + 0.02f) s.Shore.Add(i);
            }
        }
        BaseObjects(s);
    }

    /// <summary>Animation : appelée à chaque image, sur une copie du décor fixe.</summary>
    public void Frame(Scene s)
    {
        Animate(s);
        Objects(s);
        Particles(s);
    }

    protected abstract int Terrain(Scene s, int x, int y, int i, float g);
    protected virtual void BaseObjects(Scene s) { }
    protected virtual void Animate(Scene s) { }
    protected virtual void Objects(Scene s) { }
    protected virtual void Particles(Scene s) { }
    /// <summary>Éléments lumineux, dessinés après l'éclairage (lucioles...).</summary>
    public virtual void Glow(Scene s) { }

    // ================================================================= outils partagés

    protected static float Grain(Scene s, int i, float amt) => 1f - amt * 0.5f + s.Detail[i] * amt;

    protected static float SwayOf(Scene s, float h, float speed = 1.1f) => MathF.Sin(s.T * speed + h * 40f);

    /// <summary>Reflets mouvants sur l'eau (pixels sous le seuil).</summary>
    protected static void Shimmer(Scene s, float below, float strength, int highlight = 0xFFFFFF)
    {
        float inv = 1f / s.K;
        int ox = (int)(s.T * 5f), oy = (int)(s.T * 2.5f), ox2 = (int)(-s.T * 3.5f), oy2 = (int)(s.T * 4f);
        int w = s.W, h = s.H;
        for (int y = 0; y < h; y++)
        {
            int ty = (int)(y * inv);
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                if (s.G[i] >= below) continue;
                int tx = (int)(x * inv);
                float v = s.WaveAt(tx + ox, ty + oy) + s.WaveAt(tx + ox2 + 97, ty + oy2 + 41) - 1f;
                int c = Mul(s.Px[i], 1f + v * strength);
                if (v > 0.33f) c = Lerp(c, highlight, (v - 0.33f) * strength * 4f);
                s.Px[i] = c;
            }
        }
    }

    /// <summary>Écume qui va et vient sur le rivage.</summary>
    protected static void Surf(Scene s, int foam, float reach = 1f)
    {
        float t = s.T;
        foreach (int i in s.Shore)
        {
            float g = s.G[i], n = s.Noise[i];
            float ph = t * 1.05f + n * 16f;
            float surf = G0 - 0.003f - 0.017f * reach * (0.5f + 0.5f * MathF.Sin(ph));
            float a = Smooth((g - surf) / 0.004f) * Smooth((surf + 0.016f - g) / 0.007f);
            float s2 = surf - 0.016f - 0.008f * MathF.Sin(ph + 1.9f);
            float lace = MathF.Max(0f, 1f - MathF.Abs(g - s2) / 0.0035f) * (s.Detail[i] > 0.35f ? 0.5f : 0.2f);
            float m = MathF.Max(a * 0.92f, lace);
            if (m > 0.01f) s.Px[i] = Lerp(s.Px[i], foam, m);
        }
    }

    /// <summary>Petits scintillements sur l'eau.</summary>
    protected static void Sparkles(Scene s, int count, float below)
    {
        int n = (int)(count * s.K * s.K);
        for (int k = 0; k < n; k++)
        {
            float x = Scene.Hash(k, 0, 61) * s.W, y = Scene.Hash(k, 1, 61) * s.H;
            if (s.GAt(x, y) > below) continue;
            float p = MathF.Sin(s.T * (1.2f + Scene.Hash(k, 2, 61)) + k * 2.3f);
            if (p < 0.6f) continue;
            float a = (p - 0.6f) / 0.4f;
            int ix = (int)x, iy = (int)y;
            s.Blend(ix, iy, 0xFFFFFF, a * 0.9f);
            if (a > 0.7f) { s.Blend(ix + 1, iy, 0xFFFFFF, a * 0.35f); s.Blend(ix - 1, iy, 0xFFFFFF, a * 0.35f); s.Blend(ix, iy + 1, 0xFFFFFF, a * 0.35f); s.Blend(ix, iy - 1, 0xFFFFFF, a * 0.35f); }
        }
    }

    /// <summary>Palmier vu de dessus, avec ombre portée et palmes qui bougent au vent.</summary>
    protected static void Palm(Scene s, float x, float y, float size, float h)
    {
        float S = s.K * size;
        float lean = (h > 0.5f ? 1f : -1f) * (0.3f + h * 0.4f);
        float ht = 16f * S;
        float tx = x + lean * 7f * S, ty = y - ht;
        // ombre : tronc + couronne projetés vers le bas à droite
        s.Shadow(x + 9f * S, y + 4f * S, 11f * S, 4.5f * S, 0.22f);
        s.Seg(x, y, x + 8f * S, y + 3f * S, 1.2f * S, 0.7f * S, 0x000000, 0.08f);
        // tronc légèrement courbé
        float px = x, py = y;
        for (int j = 1; j <= 6; j++)
        {
            float u = j / 6f;
            float qx = x + lean * 7f * S * u * u, qy = y - ht * u;
            s.Seg(px, py, qx, qy, (1.5f - 0.5f * u) * S, (1.4f - 0.5f * u) * S, j % 2 == 0 ? 0x8B6A45 : 0x7A5B3A);
            px = qx; py = qy;
        }
        // palmes
        float sway = SwayOf(s, h) * 0.08f;
        for (int f = 0; f < 8; f++)
        {
            float ang = f * MathF.Tau / 8f + h * 3f + sway * (f % 2 == 0 ? 1 : -1);
            float L = (9f + 3f * Scene.Hash(f, (int)(h * 1000), 5)) * S;
            float dx = MathF.Cos(ang), dy = MathF.Sin(ang) * 0.75f - 0.15f;
            float lx = tx, ly = ty;
            int dark = 0x2F7335, mid = f % 2 == 0 ? 0x3E8E3F : 0x48994A;
            for (int k = 1; k <= 5; k++)
            {
                float u = k / 5f;
                float nx = tx + dx * L * u, ny = ty + dy * L * u + 3.5f * S * u * u;
                float r = (1.7f - 1.4f * u) * S;
                s.Seg(lx, ly + 0.6f * S, nx, ny + 0.6f * S, r, r * 0.8f, dark, 0.9f);
                s.Seg(lx, ly, nx, ny, r, r * 0.8f, mid);
                // folioles
                float perpX = -dy, perpY = dx;
                s.Seg(nx, ny, nx + perpX * 2.2f * S * (1 - u * 0.6f), ny + perpY * 2.2f * S + 1f * S, 0.45f * S, 0.2f * S, mid, 0.9f);
                s.Seg(nx, ny, nx - perpX * 2.2f * S * (1 - u * 0.6f), ny - perpY * 2.2f * S + 1f * S, 0.45f * S, 0.2f * S, dark, 0.9f);
                lx = nx; ly = ny;
            }
        }
        s.Disc(tx - 0.8f * S, ty + 0.6f * S, 0.9f * S, 0x6B4A22);
        s.Disc(tx + 0.9f * S, ty + 0.4f * S, 0.9f * S, 0x5E401C);
    }

    /// <summary>Arbre rond vu de dessus.</summary>
    protected static void RoundTree(Scene s, float x, float y, float r, int crown, float h, bool sway = true)
    {
        float sw = sway ? SwayOf(s, h, 0.9f) * 0.35f * s.K : 0f;
        s.Shadow(x + r * 0.7f, y + r * 0.55f, r * 1.25f, r * 0.8f, 0.3f);
        s.Ball(x + sw, y - r * 0.2f, r, crown);
        s.Ball(x + sw - r * 0.35f, y - r * 0.5f, r * 0.55f, Lerp(crown, 0xFFFFE0, 0.12f), 0.8f);
    }

    protected static void Pine(Scene s, float x, float y, float size, bool snow)
    {
        float S = s.K * size;
        s.Shadow(x + 4f * S, y + 1.5f * S, 6f * S, 2.2f * S, 0.25f);
        s.Seg(x, y, x, y - 2f * S, 0.6f * S, 0.6f * S, 0x5A3A20);
        float top = y - 15f * S;
        for (int t = 0; t < 3; t++)
        {
            float ty = top + t * 3.6f * S, by = y - 1.5f * S - (2 - t) * 2.8f * S;
            float half = (3.2f + t * 1.6f) * S;
            s.Tri(x, ty, by, half, 0x24583A, 0x2F6E45);
            if (snow) s.Tri(x - 0.4f * S, ty, ty + (by - ty) * 0.45f, half * 0.45f, 0xF4F8FC, 0xFFFFFF, 0.95f);
        }
    }

    protected static void Gulls(Scene s, int count, int color, int seed, float shadow = 0.18f)
    {
        float flap = MathF.Sin(s.T * 7f);
        for (int k = 0; k < count; k++)
        {
            float sp = (10f + Scene.Hash(k, 0, seed) * 7f) * s.K;
            float span = s.W + 80 * s.K;
            float x = (s.T * sp + Scene.Hash(k, 1, seed) * span) % span - 40 * s.K;
            float y = s.H * (0.1f + 0.8f * Scene.Hash(k, 2, seed)) + MathF.Sin(s.T * 0.4f + k) * 12f * s.K;
            float S = s.K * (0.9f + Scene.Hash(k, 3, seed) * 0.4f);
            float wy = flap * 1.2f * S;
            s.Seg(x + 10 * S - 3f * S, y + 12 * S - wy * 0.5f, x + 10 * S, y + 12 * S, 0.5f * S, 0.4f * S, 0x000000, shadow);
            s.Seg(x + 10 * S + 3f * S, y + 12 * S - wy * 0.5f, x + 10 * S, y + 12 * S, 0.5f * S, 0.4f * S, 0x000000, shadow);
            s.Seg(x - 3.4f * S, y - wy, x, y, 0.45f * S, 0.6f * S, color);
            s.Seg(x + 3.4f * S, y - wy, x, y, 0.45f * S, 0.6f * S, color);
            s.Disc(x, y + 0.3f * S, 0.7f * S, color);
        }
    }

    protected static void Fireflies(Scene s, int count, int seed)
    {
        if (s.Night < 0.3f) return;
        float a0 = (s.Night - 0.3f) / 0.7f;
        for (int k = 0; k < count; k++)
        {
            float x = Scene.Hash(k, 0, seed) * s.W + MathF.Sin(s.T * 0.4f + k * 1.7f) * 20f * s.K;
            float y = Scene.Hash(k, 1, seed) * s.H + MathF.Cos(s.T * 0.33f + k * 2.3f) * 14f * s.K;
            float a = a0 * MathF.Max(0f, MathF.Sin(s.T * 2f + k * 3.1f));
            if (a <= 0.02f) continue;
            s.Disc(x, y, 1.8f * s.K, 0x9CC84A, a * 0.25f);
            s.Disc(x, y, 0.7f * s.K, 0xF8FFB0, a);
        }
    }

    protected static void Falling(Scene s, int count, int seed, int[] colors, float speed, float size, bool flutter)
    {
        int n = (int)(count * s.K);
        for (int k = 0; k < n; k++)
        {
            float sp = (speed + Scene.Hash(k, 0, seed) * speed) * s.K;
            float y = (Scene.Hash(k, 1, seed) * s.H + s.T * sp) % s.H;
            float x = Scene.Hash(k, 2, seed) * s.W + MathF.Sin(s.T * 0.9f + k) * 6f * s.K + s.T * 3f * s.K;
            x = ((x % s.W) + s.W) % s.W;
            int c = colors[k % colors.Length];
            float r = size * s.K * (0.7f + Scene.Hash(k, 3, seed) * 0.6f);
            if (flutter)
            {
                float a = s.T * 3f + k;
                s.Seg(x - MathF.Cos(a) * r, y - MathF.Sin(a) * r * 0.5f, x + MathF.Cos(a) * r, y + MathF.Sin(a) * r * 0.5f, r * 0.6f, r * 0.4f, c, 0.95f);
            }
            else s.Disc(x, y, r, c, 0.9f);
        }
    }
}

// =====================================================================  EAU : plage, lagon, lac, océan

public enum Boat { None, Kayak, Sail, Rowboat }

public sealed class WaterTheme : Theme
{
    readonly string _id, _name, _tag;
    int _sandIn, _sandOut, _wet, _foam, _sh0, _sh1, _mid, _deep;
    float _shallowW = 0.09f, _palms, _shimmer = 0.07f;
    bool _grassLand;
    Boat _boat;

    WaterTheme(string id, string name, string tag) { _id = id; _name = name; _tag = tag; }

    public override string Id => _id;
    public override string Name => _name;
    public override string Tagline => _tag;

    public static WaterTheme Beach() => new("plage", "Plage", "Sable chaud, palmiers et kayak")
    {
        _sandIn = 0xF5EAD3, _sandOut = 0xEEDDBA, _wet = 0xD9C4A0, _foam = 0xFFFFFF,
        _sh0 = 0xB8EFE4, _sh1 = 0x5CD9D9, _mid = 0x1CB4D1, _deep = 0x0B97C5, _shallowW = 0.17f, _palms = 0.55f, _boat = Boat.Kayak,
    };

    public static WaterTheme Lagoon() => new("lagon", "Lagon", "Eau translucide et sable blanc")
    {
        _sandIn = 0xFBF6EA, _sandOut = 0xF4EBD6, _wet = 0xE6D7B8, _foam = 0xFFFFFF,
        _sh0 = 0xC9F3E6, _sh1 = 0x8FE6D9, _mid = 0x4FD3D2, _deep = 0x20B4D0, _shallowW = 0.2f, _palms = 0.3f, _boat = Boat.None,
        _shimmer = 0.05f,
    };

    public static WaterTheme Lake() => new("lac", "Lac", "Rives herbeuses et eau calme")
    {
        _sandIn = 0x9CCB6A, _sandOut = 0x86BA5C, _wet = 0xC9B98A, _foam = 0xEAF6F2,
        _sh0 = 0x7FCBBE, _sh1 = 0x3FB2B0, _mid = 0x1E9AA3, _deep = 0x157F92, _shallowW = 0.06f, _grassLand = true, _boat = Boat.Rowboat,
        _shimmer = 0.05f,
    };

    public static WaterTheme Ocean() => new("ocean", "Océan", "Le grand bleu et ses voiliers")
    {
        _sandIn = 0xF2E4C4, _sandOut = 0xE8D3A8, _wet = 0xCFB88C, _foam = 0xFFFFFF,
        _sh0 = 0x6FC9E8, _sh1 = 0x2E8FE0, _mid = 0x1A6FD8, _deep = 0x1455C2, _shallowW = 0.05f, _palms = 0.2f, _boat = Boat.Sail,
        _shimmer = 0.09f,
    };

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        if (g >= G0)
        {
            float u = g - G0;
            int c;
            if (_grassLand)
            {
                c = Lerp(_sandOut, _sandIn, Smooth(u / 0.3f));
                c = Lerp(c, Mul(c, 0.9f), Smooth((s.Noise[i] - 0.4f) * 3f) * 0.6f);
                if (u < 0.025f) c = Lerp(c, _wet, (1f - u / 0.025f) * 0.85f);
            }
            else
            {
                c = Lerp(_sandOut, _sandIn, Smooth(u / 0.22f));
                if (u < 0.035f) c = Lerp(c, _wet, (1f - u / 0.035f) * 0.75f);
            }
            return Mul(c, Grain(s, i, 0.05f));
        }
        float d = G0 - g;
        int w = d < _shallowW
            ? Ramp(Smooth(d / _shallowW), _sh0, _sh1, _mid)
            : Lerp(_mid, _deep, Smooth((d - _shallowW) / 0.28f));
        w = Lerp(w, Mul(w, 0.9f), Smooth((s.Noise[i] - 0.45f) * 2.5f) * 0.5f);
        return Mul(w, Grain(s, i, 0.025f));
    }

    protected override void BaseObjects(Scene s)
    {
        if (_grassLand)
            s.Scatter(16, 707, (x, y, g, h) =>
            {
                if (g > G0 + 0.06f && h > 0.72f) RoundTree(s, x, y, (3.5f + 2.5f * h) * s.K, h > 0.86f ? 0x3F8C3C : 0x4C9C42, h, false);
                else if (g > G0 && g < G0 + 0.03f && h > 0.6f)
                    for (int r = 0; r < 4; r++) s.Seg(x + r * s.K, y, x + r * s.K + 0.5f * s.K, y - 3f * s.K, 0.35f * s.K, 0.2f * s.K, 0x5E8A3A);
            });
        else
            s.Scatter(9, 708, (x, y, g, h) =>
            {
                if (g > G0 + 0.04f && h > 0.985f) { s.Disc(x, y, 0.9f * s.K, h > 0.993f ? 0xF0A89C : 0xFFF4E6); }
            });
    }

    protected override void Animate(Scene s)
    {
        Shimmer(s, G0, _shimmer);
        Surf(s, _foam, _grassLand ? 0.4f : 1f);
    }

    protected override void Objects(Scene s)
    {
        if (_palms > 0)
            s.Scatter(42, 101, (x, y, g, h) =>
            {
                if (g > G0 + 0.035f && g < G0 + 0.2f && h > 1f - _palms) Palm(s, x, y, 0.85f + h * 0.35f, h);
            });
        switch (_boat)
        {
            case Boat.Kayak: Kayak(s, 0, 0xF2C230); Kayak(s, 1, 0xE8553B); break;
            case Boat.Sail: Sailboat(s, 0); Sailboat(s, 1); Sailboat(s, 2); break;
            case Boat.Rowboat: Rowboat(s, 0); break;
        }
        Gulls(s, _grassLand ? 0 : 3, 0xFFFFFF, 3);
    }

    protected override void Particles(Scene s) => Sparkles(s, _grassLand ? 120 : 260, G0 - 0.03f);

    bool OnWater(Scene s, float x, float y, float r) =>
        s.GAt(x, y) < G0 - 0.04f && s.GAt(x - r, y) < G0 - 0.04f && s.GAt(x + r, y) < G0 - 0.04f;

    void Kayak(Scene s, int lane, int color)
    {
        float K = s.K, span = s.W + 80 * K;
        float x = (s.T * (5f + lane * 2f) * K + lane * 0.55f * span) % span - 40 * K;
        float y = s.H * (lane == 0 ? 0.3f : 0.72f) + MathF.Sin(s.T * 0.15f + lane) * 12f * K;
        if (!OnWater(s, x, y, 10 * K)) return;
        for (int j = 1; j <= 8; j++)
        {
            float a = 0.22f * (1f - j / 9f);
            s.Seg(x - 6 * K - j * 2.5f * K, y - j * 0.7f * K, x - 6 * K - (j - 1) * 2.5f * K, y - (j - 1) * 0.7f * K, 0.4f * K, 0.4f * K, 0xFFFFFF, a);
            s.Seg(x - 6 * K - j * 2.5f * K, y + j * 0.7f * K, x - 6 * K - (j - 1) * 2.5f * K, y + (j - 1) * 0.7f * K, 0.4f * K, 0.4f * K, 0xFFFFFF, a);
        }
        s.Shadow(x + 1.5f * K, y + 2f * K, 8f * K, 2.2f * K, 0.25f);
        s.Seg(x, y, x + 7.5f * K, y, 1.6f * K, 0.35f * K, color);
        s.Seg(x, y, x - 7.5f * K, y, 1.6f * K, 0.35f * K, color);
        s.Seg(x - 6f * K, y - 0.4f * K, x + 6f * K, y - 0.4f * K, 0.4f * K, 0.3f * K, Lerp(color, 0xFFFFFF, 0.4f), 0.7f);
        float a2 = MathF.Sin(s.T * 3f + lane) * 0.7f;
        float px = MathF.Sin(a2) * 4.5f * K, py = MathF.Cos(a2) * 4.5f * K;
        s.Seg(x - px, y - py, x + px, y + py, 0.35f * K, 0.35f * K, 0x2B2B2B);
        s.Disc(x - px, y - py, 0.8f * K, 0x2B2B2B); s.Disc(x + px, y + py, 0.8f * K, 0x2B2B2B);
        s.Disc(x, y, 1.2f * K, 0x2F3A4A);
        s.Disc(x - 0.2f * K, y - 0.2f * K, 0.7f * K, 0xE8B890);
    }

    void Sailboat(Scene s, int lane)
    {
        float K = s.K, span = s.W + 100 * K;
        float x = (s.T * (3.5f + lane) * K + lane * 0.37f * span) % span - 50 * K;
        float y = s.H * (0.2f + 0.3f * lane) + MathF.Sin(s.T * 0.12f + lane * 2) * 15f * K;
        if (!OnWater(s, x, y, 12 * K)) return;
        for (int j = 1; j <= 10; j++)
        {
            float a = 0.3f * (1f - j / 11f);
            s.Seg(x - 7 * K - j * 3f * K, y - j * 1.1f * K, x - 7 * K - (j - 1) * 3f * K, y - (j - 1) * 1.1f * K, 0.5f * K, 0.5f * K, 0xFFFFFF, a);
            s.Seg(x - 7 * K - j * 3f * K, y + j * 1.1f * K, x - 7 * K - (j - 1) * 3f * K, y + (j - 1) * 1.1f * K, 0.5f * K, 0.5f * K, 0xFFFFFF, a);
        }
        s.Shadow(x + 6f * K, y + 5f * K, 9f * K, 5f * K, 0.25f);
        s.Seg(x - 6f * K, y, x + 7f * K, y, 2.2f * K, 0.6f * K, 0xFFFFFF);
        s.Seg(x - 5f * K, y + 0.8f * K, x + 6f * K, y + 0.8f * K, 0.9f * K, 0.4f * K, 0x3A4A5A, 0.8f);
        // voile
        float mx = x + 1f * K, my = y;
        for (int k = 0; k <= 10; k++)
        {
            float u = k / 10f;
            s.Seg(mx, my - 12f * K * (1 - u), mx - 7f * K * u, my - 1f * K, 0.6f * K, 0.6f * K, k % 5 == 0 ? 0xDDE6F0 : 0xF7FAFC);
        }
        s.Seg(mx, my, mx, my - 12f * K, 0.35f * K, 0.3f * K, 0x5A4A3A);
        s.Seg(mx + 0.5f * K, my - 1f * K, mx + 4.5f * K, my - 8f * K, 0.4f * K, 0.2f * K, 0xE8553B, 0.9f);
    }

    void Rowboat(Scene s, int lane)
    {
        float K = s.K;
        float cx = s.W * 0.55f, cy = s.H * 0.55f;
        float a = s.T * 0.04f;
        float x = cx + MathF.Cos(a) * s.W * 0.28f, y = cy + MathF.Sin(a * 1.3f) * s.H * 0.25f;
        if (!OnWater(s, x, y, 8 * K)) return;
        s.Shadow(x + 1.5f * K, y + 2f * K, 6.5f * K, 3f * K, 0.25f);
        s.Seg(x - 5f * K, y, x + 5f * K, y, 2.6f * K, 1.4f * K, 0x8A5A32);
        s.Seg(x - 4f * K, y, x + 4f * K, y, 1.8f * K, 0.9f * K, 0xB98552);
        s.Seg(x, y - 2f * K, x, y + 2f * K, 0.4f * K, 0.4f * K, 0x6E4524);
        float o = MathF.Sin(s.T * 2.2f) * 1.5f * K;
        s.Seg(x - o, y - 2f * K, x - 2f * K - o, y - 6f * K, 0.3f * K, 0.3f * K, 0x5A3A20);
        s.Seg(x - o, y + 2f * K, x - 2f * K - o, y + 6f * K, 0.3f * K, 0.3f * K, 0x5A3A20);
        for (int j = 1; j <= 3; j++)
        {
            float r = ((s.T * 3f + j * 4f) % 12f) * K;
            s.Disc(x - 6 * K - r, y, 0.6f * K, 0xFFFFFF, 0.25f * (1 - r / (12 * K)));
        }
    }
}

// =====================================================================  PRAIRIE

public sealed class MeadowTheme : Theme
{
    public override string Id => "prairie";
    public override string Name => "Prairie";
    public override string Tagline => "Herbes folles, fleurs et papillons";

    static readonly int[] Flowers = { 0xFFFFFF, 0xFFD94A, 0xFF8FB8, 0xB9A0FF, 0xFF7A5A };

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        float n = s.Noise[i];
        int c;
        if (g < G0) c = Ramp(Smooth((n - 0.25f) * 1.6f), 0x7DB54E, 0x649F42, 0x4E8A38);
        else if (g < G1) c = Lerp(0x86BE55, 0x9BCB62, Smooth((g - G0) / (G1 - G0)));
        else c = Lerp(0xA6D46C, 0xB4DC7A, Smooth((g - G1) / 0.4f));
        if (g >= G0 && g < G0 + 0.02f) c = Lerp(c, 0x78B04C, 1f - (g - G0) / 0.02f);
        return Mul(c, Grain(s, i, 0.07f));
    }

    protected override void BaseObjects(Scene s)
    {
        s.Scatter(4, 211, (x, y, g, h) =>
        {
            float dens = g > G0 && g < G1 ? 0.55f : g <= G0 ? 0.08f : 0.03f;
            if (h > 1f - dens * 0.5f)
            {
                int c = Flowers[(int)(Scene.Hash((int)x, (int)y, 4) * Flowers.Length)];
                float r = 0.9f * s.K;
                s.Disc(x, y, r, c);
                s.Disc(x, y, r * 0.4f, c == 0xFFFFFF ? 0xFFD94A : 0xFFF3C0);
            }
        });
        s.Scatter(30, 212, (x, y, g, h) =>
        {
            if (g > G0 && h > 0.96f) { s.Shadow(x + 1.5f * s.K, y + 1f * s.K, 3f * s.K, 1.5f * s.K); s.Ball(x, y, 1.8f * s.K, 0xA8ADA4); }
        });
    }

    protected override void Animate(Scene s)
    {
        // rafales de vent sur les hautes herbes
        float inv = 1f / (2f * s.K);
        int ox = (int)(-s.T * 9f), oy = (int)(-s.T * 3f);
        for (int y = 0; y < s.H; y++)
        {
            int ty = (int)(y * inv) + oy, row = y * s.W;
            for (int x = 0; x < s.W; x++)
            {
                int i = row + x;
                if (s.G[i] >= G0) continue;
                float v = s.WaveAt((int)(x * inv) + ox, ty);
                if (v > 0.55f) s.Px[i] = Lerp(s.Px[i], 0xC8E08A, (v - 0.55f) * 0.5f);
            }
        }
    }

    protected override void Objects(Scene s)
    {
        s.Scatter(26, 202, (x, y, g, h) =>
        {
            if (g < G0 - 0.05f && h > 0.62f) RoundTree(s, x, y, (4.5f + 3f * h) * s.K * Smooth((G0 - g) / 0.1f + 0.3f), h > 0.85f ? 0x3E8A3A : 0x4F9C40, h);
            else if (g < G0 + 0.01f && g > G0 - 0.05f && h > 0.75f) RoundTree(s, x, y, 2.6f * s.K, 0x5AA544, h);
        });
        Butterflies(s);
        Gulls(s, 2, 0x3A4048, 5, 0.12f);
    }

    static void Butterflies(Scene s)
    {
        if (s.Night > 0.6f) return;
        int[] cols = { 0xFFFFFF, 0xFFC93A, 0x6AB7FF, 0xFF8BC2 };
        for (int k = 0; k < 7; k++)
        {
            float x = Scene.Hash(k, 0, 44) * s.W + MathF.Sin(s.T * 0.3f + k) * 50f * s.K;
            float y = Scene.Hash(k, 1, 44) * s.H + MathF.Cos(s.T * 0.23f + k * 1.3f) * 30f * s.K + MathF.Sin(s.T * 3f + k) * 2f * s.K;
            float open = MathF.Abs(MathF.Sin(s.T * 12f + k));
            float r = 1.3f * s.K;
            int c = cols[k % cols.Length];
            s.Disc(x - r * open, y, r * (0.4f + open * 0.6f), c);
            s.Disc(x + r * open, y, r * (0.4f + open * 0.6f), c);
            s.Disc(x, y, 0.4f * s.K, 0x333333);
        }
    }

    public override void Glow(Scene s) => Fireflies(s, 40, 71);
}

// =====================================================================  CIEL

public sealed class SkyTheme : Theme
{
    public override string Id => "ciel";
    public override string Name => "Ciel";
    public override string Tagline => "Vos icônes sur un tapis de nuages";
    public override bool CloudShadows => false;

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        float n = s.Noise[i];
        int sky = Lerp(0x6CB4EC, 0x3F8FDB, (float)y / s.H * 0.7f + n * 0.3f);
        float edge = Smooth((g - (G0 - 0.02f)) / 0.04f);
        if (edge <= 0f) return sky;
        // nuage : bourrelets ombrés selon le relief du champ
        float puff = Smooth((g - G0) / 0.25f);
        float bump = s.Detail[i] * 0.15f + n * 0.25f;
        int cloud = Lerp(0xC9D9EC, 0xFFFFFF, Clamp01(puff * 0.8f + bump));
        int under = Lerp(sky, 0x9FBEDD, 0.6f);
        int c = edge < 0.5f ? Lerp(sky, under, edge * 2f) : Lerp(under, cloud, (edge - 0.5f) * 2f);
        return c;
    }

    protected override void Objects(Scene s)
    {
        Plane(s);
        Gulls(s, 3, 0xFFFFFF, 17, 0f);
    }

    static void Plane(Scene s)
    {
        float K = s.K, span = s.W + 160 * K;
        float t = s.T * 14f * K;
        float x = t % span - 80 * K;
        float y = s.H * 0.62f - x * 0.18f;
        for (int j = 0; j < 12; j++)
        {
            float a = 0.35f * (1 - j / 12f);
            float bx = x - 8 * K - j * 9 * K, by = y + (8 * K + j * 9 * K) * 0.18f;
            s.Seg(bx, by - 1.2f * K, bx - 9 * K, by - 1.2f * K + 1.6f * K, 0.9f * K, 1.1f * K, 0xFFFFFF, a);
            s.Seg(bx, by + 1.2f * K, bx - 9 * K, by + 1.2f * K + 1.6f * K, 0.9f * K, 1.1f * K, 0xFFFFFF, a);
        }
        float dx = 1f, dy = -0.18f;
        s.Seg(x - 8 * K * dx, y - 8 * K * dy, x + 8 * K * dx, y + 8 * K * dy, 1.3f * K, 1f * K, 0xF4F6F8);
        s.Seg(x - 2 * K, y - 7 * K, x + 1 * K, y + 7 * K, 1.1f * K, 1.1f * K, 0xE3E8EE);
        s.Seg(x - 7 * K, y - 1.5f * K, x - 6 * K, y + 3.5f * K, 0.7f * K, 0.7f * K, 0xD8363A);
        s.Seg(x + 4 * K, y - 0.7f * K, x + 7 * K, y - 1.3f * K, 0.5f * K, 0.4f * K, 0x5A7FA8);
    }
}

// =====================================================================  FORÊTS

public enum ForestKind { Green, Blossom, Autumn }

public sealed class ForestTheme : Theme
{
    readonly ForestKind _kind;
    public ForestTheme(ForestKind kind) => _kind = kind;

    public override string Id => _kind switch { ForestKind.Blossom => "foret-rose", ForestKind.Autumn => "automne", _ => "foret" };
    public override string Name => _kind switch { ForestKind.Blossom => "Forêt rose", ForestKind.Autumn => "Automne", _ => "Forêt" };
    public override string Tagline => _kind switch
    {
        ForestKind.Blossom => "Cerisiers en fleurs et pluie de pétales",
        ForestKind.Autumn => "Feuillages roux et feuilles qui tombent",
        _ => "Une canopée dense autour de clairières",
    };

    int[] Crowns => _kind switch
    {
        ForestKind.Blossom => new[] { 0xF6B3C8, 0xF29BB6, 0xFAD3DF, 0xEC8CAC, 0xFDE6EC, 0x7DAE5A },
        ForestKind.Autumn => new[] { 0xE0662E, 0xEDA53A, 0xC4432C, 0xD08B30, 0x9A7A30, 0xF2C24A },
        _ => new[] { 0x2F7A34, 0x3C8C3A, 0x2A6E31, 0x4A9A40, 0x23612D, 0x58A848 },
    };

    int Floor => _kind switch { ForestKind.Blossom => 0x8F7A62, ForestKind.Autumn => 0x6E4A2A, _ => 0x2F5A2A };
    int Clear => _kind switch { ForestKind.Blossom => 0xC2DC9E, ForestKind.Autumn => 0xCDB86A, _ => 0x96C45E };

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        int c;
        if (g < G0) c = Lerp(Floor, Mul(Floor, 0.8f), s.Noise[i]);
        else c = Lerp(Lerp(Floor, Clear, 0.6f), Clear, Smooth((g - G0) / 0.12f));
        c = Lerp(c, Mul(c, 0.92f), Smooth((s.Noise[i] - 0.5f) * 3f) * 0.5f);
        if (_kind != ForestKind.Green && g >= G0 && Scene.Hash(x, y, 14) > 0.985f)
            c = Crowns[(int)(Scene.Hash(x, y, 15) * 4)];
        return Mul(c, Grain(s, i, 0.06f));
    }

    protected override void BaseObjects(Scene s)
    {
        var crowns = Crowns;
        s.Scatter(7.5f, 303, (x, y, g, h) =>
        {
            if (g < G0 + 0.015f)
            {
                float k = Smooth((G0 + 0.015f - g) / 0.1f);
                if (k < 0.12f || h < 0.06f) return;
                float r = (3.6f + 3.6f * k * (0.6f + h * 0.4f)) * s.K;
                int c = crowns[(int)(h * 997) % crowns.Length];
                if (_kind == ForestKind.Green && h > 0.86f) { Pine(s, x, y + 3 * s.K, 0.9f * k + 0.2f, false); return; }
                s.Shadow(x + r * 0.6f, y + r * 0.5f, r * 1.2f, r * 0.8f, 0.32f);
                s.Ball(x, y, r, c);
                if (_kind == ForestKind.Blossom)
                    for (int p = 0; p < 4; p++)
                        s.Disc(x + (Scene.Hash(p, (int)(h * 5000), 3) - 0.5f) * r * 1.3f, y + (Scene.Hash(p, (int)(h * 5000), 4) - 0.5f) * r * 1.3f, 0.6f * s.K, 0xFFFFFF, 0.8f);
            }
            else if (g < G0 + 0.08f && h > 0.8f)
            {
                s.Shadow(x + 1.5f * s.K, y + 1.2f * s.K, 3f * s.K, 1.6f * s.K, 0.25f);
                s.Ball(x, y, 2.2f * s.K, _kind == ForestKind.Green ? 0x4C9440 : crowns[(int)(h * 31) % crowns.Length]);
            }
            else if (g > G0 + 0.06f && h > 0.975f) Mushroom(s, x, y, h);
        });
    }

    static void Mushroom(Scene s, float x, float y, float h)
    {
        float K = s.K;
        s.Shadow(x + 0.8f * K, y + 0.8f * K, 1.8f * K, 1f * K);
        s.Disc(x, y + 0.6f * K, 0.6f * K, 0xF0E6D0);
        int cap = h > 0.988f ? 0xC9A270 : 0xD8342C;
        s.Disc(x, y, 1.3f * K, cap);
        if (cap == 0xD8342C) { s.Disc(x - 0.4f * K, y - 0.3f * K, 0.3f * K, 0xFFFFFF); s.Disc(x + 0.5f * K, y + 0.2f * K, 0.25f * K, 0xFFFFFF); }
    }

    protected override void Animate(Scene s)
    {
        // le vent fait onduler la lumière sur la canopée
        float inv = 1f / (2.5f * s.K);
        int ox = (int)(-s.T * 7f), oy = (int)(-s.T * 2f);
        for (int y = 0; y < s.H; y++)
        {
            int ty = (int)(y * inv) + oy, row = y * s.W;
            for (int x = 0; x < s.W; x++)
            {
                int i = row + x;
                if (s.G[i] >= G0 + 0.01f) continue;
                float v = s.WaveAt((int)(x * inv) + ox, ty);
                s.Px[i] = Mul(s.Px[i], 0.96f + v * 0.09f);
            }
        }
    }

    protected override void Particles(Scene s)
    {
        if (_kind == ForestKind.Autumn) Falling(s, 45, 88, Crowns, 5f, 1.1f, true);
        else if (_kind == ForestKind.Blossom) Falling(s, 60, 89, new[] { 0xFAD3DF, 0xF6B3C8, 0xFFFFFF }, 4f, 0.9f, true);
        Gulls(s, 2, 0x2E2E2E, 9, 0.1f);
    }

    public override void Glow(Scene s) => Fireflies(s, 50, 31);
}

// =====================================================================  HIVER

public sealed class WinterTheme : Theme
{
    public override string Id => "hiver";
    public override string Name => "Hiver";
    public override string Tagline => "Neige fraîche, lac gelé et sapins";

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        float n = s.Noise[i], d = s.Detail[i];
        if (g < G0 - 0.03f && n < 0.55f)
        {
            float depth = Smooth((G0 - 0.03f - g) / 0.3f);
            int c = Lerp(0xCFEAF6, 0x92C9E4, depth);
            if (MathF.Abs(d - 0.5f) < 0.01f) c = Lerp(c, 0xF2FAFF, 0.8f);
            return c;
        }
        if (g < G0 - 0.01f && n < 0.55f) return Lerp(0xB4C8D6, 0xDCE8F2, (g - (G0 - 0.03f)) / 0.02f);
        int sc = Lerp(0xFFFFFF, 0xDDE8F3, Smooth((n - 0.35f) * 2f) * 0.8f);
        return Mul(sc, Grain(s, i, 0.03f));
    }

    protected override void BaseObjects(Scene s)
    {
        s.Scatter(11, 404, (x, y, g, h) =>
        {
            float n = s.NoiseAt(x, y);
            bool forest = g < G0 + 0.03f && (n >= 0.55f || g >= G0 - 0.01f);
            if (forest && h > 0.25f) Pine(s, x, y, 0.55f + 0.5f * h * Smooth((G0 + 0.03f - g) / 0.08f + 0.4f), true);
            else if (g > G1 + 0.05f && h > 0.985f) Snowman(s, x, y);
            else if (g > G0 && h > 0.95f) { s.Shadow(x + s.K, y + s.K, 2.5f * s.K, 1.2f * s.K); s.Ball(x, y, 1.6f * s.K, 0x8F99A2); s.Disc(x - 0.3f * s.K, y - 0.6f * s.K, 1.1f * s.K, 0xFFFFFF, 0.9f); }
        });
    }

    static void Snowman(Scene s, float x, float y)
    {
        float K = s.K;
        s.Shadow(x + 2.5f * K, y + 1.5f * K, 4f * K, 2f * K);
        s.Ball(x, y, 2.6f * K, 0xF4F8FC);
        s.Ball(x - 0.4f * K, y - 3.2f * K, 1.8f * K, 0xF8FBFF);
        s.Seg(x - 0.4f * K, y - 3.2f * K, x + 1.6f * K, y - 2.8f * K, 0.4f * K, 0.15f * K, 0xFF8A2A);
        s.Seg(x - 2f * K, y - 1.8f * K, x + 1.2f * K, y - 1.8f * K, 0.5f * K, 0.5f * K, 0xD8423A);
    }

    protected override void Animate(Scene s) => Shimmer(s, G0 - 0.03f, 0.04f);

    protected override void Particles(Scene s) => Falling(s, 160, 55, new[] { 0xFFFFFF }, 9f, 0.6f, false);
}

// =====================================================================  DÉSERT

public sealed class DesertTheme : Theme
{
    public override string Id => "desert";
    public override string Name => "Désert";
    public override string Tagline => "Dunes dorées et oasis";

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        float n = s.Noise[i];
        if (g < G0)
        {
            float v = MathF.Sin(n * 10f + x * 0.03f / s.K + y * 0.012f / s.K);
            float ridge = v > 0.6f ? 1f - (v - 0.6f) * 2.5f : (v + 1f) / 1.6f;
            int c = Lerp(0xD69A58, 0xF2CB86, Smooth(ridge));
            return Mul(c, Grain(s, i, 0.04f));
        }
        float u = (g - G0) / (G1 - G0);
        int oc = u < 0.12f ? Lerp(0xE9C88E, 0x8DB65C, u / 0.12f) : Lerp(0x8DB65C, 0x7AA851, s.Detail[i]);
        if (g > G1) oc = Lerp(0x84B058, 0xF4DDAA, Smooth((g - G1) / 0.06f));
        return Mul(oc, Grain(s, i, 0.05f));
    }

    protected override void BaseObjects(Scene s)
    {
        s.Scatter(18, 505, (x, y, g, h) =>
        {
            if (g < G0 - 0.04f && h > 0.9f) Cactus(s, x, y, h);
            else if (g < G0 - 0.04f && h > 0.86f) { s.Shadow(x + s.K, y + s.K, 2.5f * s.K, 1.2f * s.K); s.Ball(x, y, 1.6f * s.K, 0xB08A60); }
        });
    }

    static void Cactus(Scene s, float x, float y, float h)
    {
        float K = s.K;
        s.Shadow(x + 3f * K, y + 1f * K, 4.5f * K, 1.6f * K);
        int c = 0x4E8C4A, cl = 0x6AAA58;
        s.Seg(x, y, x, y - 8f * K, 1.3f * K, 1.1f * K, c);
        s.Seg(x - 0.4f * K, y, x - 0.4f * K, y - 8f * K, 0.5f * K, 0.4f * K, cl);
        s.Seg(x, y - 4f * K, x - 3f * K, y - 4f * K, 0.8f * K, 0.8f * K, c);
        s.Seg(x - 3f * K, y - 4f * K, x - 3f * K, y - 7f * K, 0.8f * K, 0.7f * K, c);
        if (h > 0.95f) { s.Seg(x, y - 5.5f * K, x + 2.6f * K, y - 5.5f * K, 0.7f * K, 0.7f * K, c); s.Seg(x + 2.6f * K, y - 5.5f * K, x + 2.6f * K, y - 8f * K, 0.7f * K, 0.6f * K, c); }
    }

    protected override void Objects(Scene s)
    {
        s.Scatter(30, 506, (x, y, g, h) =>
        {
            if (g > G0 + 0.03f && g < G1 && h > 0.45f) Palm(s, x, y, 0.75f + h * 0.3f, h);
        });
        Tumbleweeds(s);
        Gulls(s, 2, 0x3A2A1A, 13, 0.12f);
    }

    static void Tumbleweeds(Scene s)
    {
        for (int k = 0; k < 3; k++)
        {
            float span = s.W + 40 * s.K;
            float x = (s.T * (16f + k * 6f) * s.K + k * 211f) % span - 20 * s.K;
            float baseY = s.H * (0.25f + 0.28f * k);
            float y = baseY - MathF.Abs(MathF.Sin(s.T * 3f + k)) * 5f * s.K;
            if (s.GAt(x, baseY) > G0) continue;
            s.Shadow(x, baseY + 2f * s.K, 2.5f * s.K, 1f * s.K);
            s.Ball(x, y, 2f * s.K, 0xA88050);
        }
    }
}

// =====================================================================  ÉTANG

public sealed class PondTheme : Theme
{
    public override string Id => "etang";
    public override string Name => "Étang";
    public override string Tagline => "Nénuphars, fleurs de lotus et carpes";

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        float n = s.Noise[i];
        if (g < G0)
        {
            int c = Lerp(0x3E9A86, 0x23705F, Smooth((G0 - g) / 0.25f));
            return Lerp(c, Mul(c, 0.88f), n * 0.6f);
        }
        int bank = g < G0 + 0.02f ? Lerp(0x6E8E5A, 0x8CBB6A, (g - G0) / 0.02f) : Lerp(0x8CBB6A, 0xA4CF78, Smooth((g - G0) / 0.3f));
        return Mul(bank, Grain(s, i, 0.06f));
    }

    protected override void BaseObjects(Scene s)
    {
        s.Scatter(16, 606, (x, y, g, h) =>
        {
            if (g >= G0 - 0.03f || h < 0.35f) return;
            float r = (3.5f + 6f * Scene.Hash((int)x, (int)y, 8)) * s.K;
            float notch = h * MathF.Tau;
            s.Shadow(x + 1.2f * s.K, y + 1.5f * s.K, r, r * 0.9f, 0.25f);
            int pad = h > 0.7f ? 0x5DB560 : 0x4CA454;
            s.Ball(x, y, r, pad);
            // encoche du nénuphar
            s.Seg(x, y, x + MathF.Cos(notch) * r * 1.1f, y + MathF.Sin(notch) * r * 1.1f, 0.2f * s.K, r * 0.25f, s.Px[Math.Clamp((int)(y + r * 1.4f), 0, s.H - 1) * s.W + Math.Clamp((int)x, 0, s.W - 1)]);
            for (int v = 0; v < 5; v++)
            {
                float a = notch + 0.9f + v * 1.05f;
                s.Seg(x, y, x + MathF.Cos(a) * r * 0.85f, y + MathF.Sin(a) * r * 0.85f, 0.2f * s.K, 0.1f * s.K, Mul(pad, 0.85f), 0.6f);
            }
            if (h > 0.88f) Lotus(s, x - r * 0.3f, y - r * 0.2f, s.K * (0.9f + h * 0.4f));
        });
        s.Scatter(10, 607, (x, y, g, h) =>
        {
            if (g >= G0 && g < G0 + 0.04f && h > 0.55f)
                for (int r = 0; r < 4; r++) s.Seg(x + r * 0.8f * s.K, y, x + (r - 1.5f) * 1.2f * s.K, y - 4f * s.K, 0.35f * s.K, 0.15f * s.K, 0x4F7A38);
        });
    }

    static void Lotus(Scene s, float x, float y, float S)
    {
        for (int p = 0; p < 8; p++)
        {
            float a = p * MathF.Tau / 8f;
            s.Seg(x, y, x + MathF.Cos(a) * 2.4f * S, y + MathF.Sin(a) * 2.4f * S, 0.4f * S, 1.1f * S, p % 2 == 0 ? 0xF7A8C4 : 0xFBD0DF);
        }
        s.Disc(x, y, 0.9f * S, 0xFFE07A);
    }

    protected override void Animate(Scene s) => Shimmer(s, G0 - 0.02f, 0.05f, 0xCFF2E4);

    protected override void Objects(Scene s)
    {
        for (int k = 0; k < 5; k++)
        {
            float a = s.T * (0.08f + k * 0.015f) + k * 1.3f;
            float cx = s.W * Scene.Hash(k, 0, 66), cy = s.H * Scene.Hash(k, 1, 66);
            float x = cx + MathF.Cos(a) * 60f * s.K, y = cy + MathF.Sin(a * 1.4f) * 40f * s.K;
            float dx = -MathF.Sin(a) * 60f, dy = MathF.Cos(a * 1.4f) * 56f;
            float l = MathF.Sqrt(dx * dx + dy * dy) + 1e-3f; dx /= l; dy /= l;
            if (s.GAt(x, y) > G0 - 0.05f) continue;
            float S = s.K * (0.9f + Scene.Hash(k, 2, 66) * 0.5f);
            int col = k % 3 == 0 ? 0xFFFFFF : 0xF07A2A;
            float wig = MathF.Sin(s.T * 6f + k) * 0.4f;
            s.Seg(x + dx * 3f * S, y + dy * 3f * S, x - dx * 3f * S, y - dy * 3f * S, 1.3f * S, 0.6f * S, col, 0.85f);
            s.Seg(x - dx * 3f * S, y - dy * 3f * S, x - (dx + dy * wig) * 5.5f * S, y - (dy - dx * wig) * 5.5f * S, 0.5f * S, 1.1f * S, col, 0.7f);
            if (k % 3 != 0) s.Disc(x + dx * 0.5f * S, y + dy * 0.5f * S, 0.6f * S, 0xFFFFFF, 0.8f);
        }
    }

    protected override void Particles(Scene s) => Sparkles(s, 80, G0 - 0.04f);
    public override void Glow(Scene s) => Fireflies(s, 35, 97);
}

// =====================================================================  CARTE ANCIENNE

public sealed class MapTheme : Theme
{
    public override string Id => "carte";
    public override string Name => "Carte ancienne";
    public override string Tagline => "Parchemin, côtes à l'encre et rose des vents";
    public override bool CloudShadows => false;

    const int Ink = 0x5A4128;

    protected override int Terrain(Scene s, int x, int y, int i, float g)
    {
        float n = s.Noise[i];
        int paper = Lerp(0xEEDDB6, 0xD9C08E, Smooth((n - 0.45f) * 2.5f) * 0.8f);
        float vx = (x / (float)s.W - 0.5f) * 2f, vy = (y / (float)s.H - 0.5f) * 2f;
        paper = Mul(paper, 1f - 0.18f * Smooth(vx * vx * 0.6f + vy * vy * 0.6f - 0.3f));
        float lw = 0.0045f;
        float coast = MathF.Abs(g - G0);
        if (coast < lw) return Lerp(paper, Ink, 0.9f * (1f - coast / lw));
        if (g < G0)
        {
            for (int k = 1; k <= 3; k++)
            {
                float d = MathF.Abs(g - (G0 - k * 0.025f));
                if (d < 0.002f) return Lerp(paper, Ink, 0.45f / k);
            }
            int sea = Lerp(paper, 0xA9BDB4, 0.45f);
            if ((y % (int)MathF.Max(3, 4 * s.K)) == 0 && s.Detail[i] > 0.4f) sea = Lerp(sea, Ink, 0.08f);
            return Mul(sea, Grain(s, i, 0.05f));
        }
        int land = Lerp(paper, 0xE4D49E, 0.5f);
        if (g < G0 + 0.03f) land = Lerp(land, 0xC9B27A, (1f - (g - G0) / 0.03f) * 0.5f);
        return Mul(land, Grain(s, i, 0.06f));
    }

    protected override void BaseObjects(Scene s)
    {
        float K = s.K;
        s.Scatter(22, 808, (x, y, g, h) =>
        {
            if (g > G0 + 0.08f && h > 0.8f)
            {
                // petite montagne
                s.Seg(x - 4 * K, y, x, y - 5 * K, 0.35f * K, 0.35f * K, Ink, 0.8f);
                s.Seg(x, y - 5 * K, x + 4 * K, y, 0.35f * K, 0.35f * K, Ink, 0.8f);
                s.Seg(x + 0.5f * K, y - 4 * K, x + 2.5f * K, y - 0.5f * K, 0.25f * K, 0.25f * K, Ink, 0.35f);
            }
            else if (g > G0 + 0.04f && h > 0.6f)
            {
                s.Seg(x, y, x, y - 2 * K, 0.25f * K, 0.25f * K, Ink, 0.7f);
                s.Disc(x, y - 3 * K, 1.4f * K, Ink, 0.55f);
                s.Disc(x - 0.3f * K, y - 3.3f * K, 0.8f * K, 0xE4D49E, 0.8f);
            }
            else if (g < G0 - 0.15f && h > 0.985f)
            {
                // vaguelettes
                s.Seg(x - 3 * K, y, x - 1 * K, y - 1 * K, 0.25f * K, 0.25f * K, Ink, 0.4f);
                s.Seg(x - 1 * K, y - 1 * K, x + 1 * K, y, 0.25f * K, 0.25f * K, Ink, 0.4f);
                s.Seg(x + 1 * K, y, x + 3 * K, y - 1 * K, 0.25f * K, 0.25f * K, Ink, 0.4f);
            }
        });
        Compass(s, s.W - 50 * K, s.H - 50 * K, 26 * K);
    }

    static void Compass(Scene s, float x, float y, float r)
    {
        for (int k = 0; k < 64; k++)
        {
            float a = k * MathF.Tau / 64f, b = (k + 1) * MathF.Tau / 64f;
            s.Seg(x + MathF.Cos(a) * r, y + MathF.Sin(a) * r, x + MathF.Cos(b) * r, y + MathF.Sin(b) * r, 0.35f * s.K, 0.35f * s.K, Ink, 0.7f);
        }
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.Tau / 8f - MathF.PI / 2f;
            float L = k % 2 == 0 ? r * 1.15f : r * 0.65f;
            float ex = x + MathF.Cos(a) * L, ey = y + MathF.Sin(a) * L;
            s.Seg(x, y, ex, ey, (k % 2 == 0 ? 2.2f : 1.4f) * s.K, 0.2f * s.K, k % 2 == 0 ? 0x8A3A2A : Ink, 0.75f);
        }
        s.Disc(x, y, 1.4f * s.K, 0xEEDDB6);
        s.Disc(x, y, 0.8f * s.K, Ink);
    }

    protected override void Objects(Scene s)
    {
        float K = s.K, span = s.W + 80 * K;
        float x = (s.T * 3f * K) % span - 40 * K, y = s.H * 0.5f + MathF.Sin(s.T * 0.05f) * s.H * 0.2f;
        if (s.GAt(x, y) > G0 - 0.05f) return;
        s.Seg(x - 4 * K, y, x + 4 * K, y, 1.4f * K, 0.6f * K, Ink, 0.75f);
        s.Seg(x, y, x, y - 7 * K, 0.3f * K, 0.3f * K, Ink, 0.8f);
        s.Seg(x - 2.5f * K, y - 2 * K, x + 2.5f * K, y - 2 * K, 0.3f * K, 0.3f * K, Ink, 0.7f);
        s.Seg(x - 2.5f * K, y - 5 * K, x + 2.5f * K, y - 5 * K, 0.3f * K, 0.3f * K, Ink, 0.7f);
        for (int j = 1; j <= 4; j++) s.Seg(x - 5 * K - j * 3 * K, y + 0.5f * K, x - 5 * K - (j - 1) * 3 * K, y + 0.5f * K, 0.25f * K, 0.25f * K, Ink, 0.3f * (1 - j / 5f));
    }
}
