using System.Collections.Generic;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §4 / §13 tile sprite sets, drawn into <see cref="ImageTexture"/>s in code (no asset files): one set per
/// tile box (w × h, rect or hex) and palette version, so every board size has its own pixel-exact set and nothing is
/// ever scaled at runtime (CLAUDE.md pixel rule 8). Rect tiles are rounded squares (radius 4 on L, 3 on M/S); hex tiles
/// are the pointy-top hexagon BoardView picks with (same corner cut), rasterised at pixel centres. Overlays (mine, flag,
/// cross, sand, digits) have transparent backgrounds; <see cref="TileSprites.Mask"/> and <see cref="TileSprites.Outline"/>
/// are white so a colour modulates them (flashes, water, hint glow).
/// </summary>
public static class TileArt
{
    private static readonly Dictionary<(int, int, bool, int), TileSprites> Cache = new();

    public static TileSprites Get(int w, int h, bool hex)
    {
        var key = (w, h, hex, Palette.Version);
        if (Cache.TryGetValue(key, out var s)) return s;
        s = Build(w, h, hex);
        Cache[key] = s;
        return s;
    }

    /// <summary>ARTSTYLE §4.2 digit height: 20 px on L tiles, 16 on M, 13 on S (and smaller only on shrunk boards).</summary>
    public static int DigitHeight(int tileW) => tileW >= 40 ? 20 : tileW >= 32 ? 16 : tileW >= 24 ? 13 : Mathf.Max(7, tileW / 2);

    /// <summary>The hex tile corner cut (ARTSTYLE §4.3: ceil(h / 4)).</summary>
    public static int HexCut(int h) => (h + 3) / 4;

    private static TileSprites Build(int w, int h, bool hex)
    {
        bool hc = Palette.HighContrast;
        var shape = Shape(w, h, hex);
        var s = new TileSprites { W = w, H = h, Hex = hex, DigitHeight = DigitHeight(w) };
        s.Mask = Tex(Fill(shape, Colors.White));
        s.Outline = Tex(Border(shape, 2, Colors.White));
        if (hc)
        {
            s.Hidden = Tex(Fill(shape, Palette.ContrastHidden));
            s.HiddenHover = Tex(Fill(shape, Palette.ContrastHiddenHover));
            s.Pressed = Tex(Fill(shape, Palette.Black));
            s.Revealed = s.RevealedAlt = Tex(Fill(shape, Palette.ContrastRevealed));
        }
        else
        {
            s.Hidden = Tex(Raised(shape, Palette.Stone, Palette.StoneDark));
            s.HiddenHover = Tex(Raised(shape, Palette.StoneLight, Palette.StoneDark));
            s.Pressed = Tex(Fill(shape, Palette.StoneDark));
            s.Revealed = Tex(Fill(shape, Palette.Paper));
            s.RevealedAlt = Tex(Fill(shape, Palette.PaperAlt));
        }
        s.Fog = Tex(Fill(shape, Dim(Palette.Paper)));
        s.FogAlt = Tex(Fill(shape, Dim(Palette.PaperAlt)));
        s.Squash = Tex(Squash(shape, w, h));
        s.Flash = Tex(Fill(shape, Palette.Ivory));
        s.Sand = Tex(Sand(shape, w, h, 0));
        s.SandAlt = Tex(Sand(shape, w, h, 1));
        s.Mine = Tex(Mine(w, h, defused: false));
        s.MineDefused = Tex(Mine(w, h, defused: true));
        s.Flag = Tex(Flag(w, h));
        s.Cross = Tex(Cross(w, h, Palette.Mult));
        for (int n = 1; n <= 8; n++) s.Digits[n] = Digit((char)('0' + n), s.DigitHeight, out s.DigitOutline[n]);
        s.Digits[0] = Digit('?', s.DigitHeight, out s.DigitOutline[0]);
        return s;
    }

    private static Color Dim(Color c) => new(c.R * 0.35f, c.G * 0.35f, c.B * 0.35f); // ARTSTYLE §4.2 fogged: 35%

    private static ImageTexture Tex(Image img) => ImageTexture.CreateFromImage(img);

    private static Image Blank(int w, int h)
    {
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        return img;
    }

    /// <summary>Which pixels of the tile box are tile (rounded square, or pointy-top hexagon).</summary>
    private static bool[,] Shape(int w, int h, bool hex)
    {
        var m = new bool[w, h];
        if (hex)
        {
            // BoardView.HexPoly: top (mid, 0), (w, cut), (w, h - cut), bottom (mid, h), (0, h - cut), (0, cut).
            float cut = Mathf.Min(HexCut(h), Mathf.Floor(h / 2f)), mid = Mathf.Floor(w / 2f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float dx = px <= mid ? mid - px : px - mid;
                    float half = px <= mid ? mid : w - mid;
                    // Inside the slanted top / bottom edges: |dx| / half + dy / cut ≤ 1 near each end.
                    float top = cut * (dx / half), bottom = h - cut * (dx / half);
                    m[x, y] = py >= top && py <= bottom;
                }
            return m;
        }
        int r = w >= 40 ? 4 : 3; // ARTSTYLE §4.2 corner radius 4 / 3 / 3
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int cx = x < r ? r - x : x >= w - r ? x - (w - r - 1) : 0;
                int cy = y < r ? r - y : y >= h - r ? y - (h - r - 1) : 0;
                m[x, y] = cx == 0 || cy == 0 || (cx - 0.5f) * (cx - 0.5f) + (cy - 0.5f) * (cy - 0.5f) <= r * r;
            }
        return m;
    }

    private static Image Fill(bool[,] shape, Color c)
    {
        int w = shape.GetLength(0), h = shape.GetLength(1);
        var img = Blank(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (shape[x, y]) img.SetPixel(x, y, c);
        return img;
    }

    /// <summary>ARTSTYLE §4.2 hidden: the top colour with the lowest 2 px of every column in the edge colour.</summary>
    private static Image Raised(bool[,] shape, Color top, Color edge)
    {
        int w = shape.GetLength(0), h = shape.GetLength(1);
        var img = Fill(shape, top);
        for (int x = 0; x < w; x++)
        {
            int k = 0;
            for (int y = h - 1; y >= 0 && k < 2; y--)
            {
                if (!shape[x, y]) continue;
                img.SetPixel(x, y, edge);
                k++;
            }
        }
        return img;
    }

    /// <summary>An inner border of <paramref name="px"/> pixels (shape pixels within px of the outside).</summary>
    private static Image Border(bool[,] shape, int px, Color c)
    {
        int w = shape.GetLength(0), h = shape.GetLength(1);
        var img = Blank(w, h);
        bool In(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && shape[x, y];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!shape[x, y]) continue;
                bool edge = false;
                for (int d = 1; d <= px && !edge; d++)
                    edge = !In(x - d, y) || !In(x + d, y) || !In(x, y - d) || !In(x, y + d);
                if (edge) img.SetPixel(x, y, c);
            }
        return img;
    }

    /// <summary>ARTSTYLE §9 flip frame 1: the stone squashed to half height.</summary>
    private static Image Squash(bool[,] shape, int w, int h)
    {
        var img = Fill(shape, Palette.StoneDark);
        int inset = h / 4;
        for (int y = 0; y < h; y++)
            if (y < inset || y >= h - inset)
                for (int x = 0; x < w; x++) img.SetPixel(x, y, new Color(0, 0, 0, 0));
        return img;
    }

    /// <summary>ARTSTYLE §4.2 sand: warm sand with 3 one-pixel ripple lines (a 1 px step every few px).</summary>
    private static Image Sand(bool[,] shape, int w, int h, int phase)
    {
        var img = Fill(shape, Palette.Sand);
        int step = Mathf.Max(4, h / 4);
        int top = (h - 2 * step) / 2;
        for (int k = 0; k < 3; k++)
        {
            int ly = top + k * step;
            int x0 = w / 6 + ((k + phase) & 1) * 2, x1 = w - w / 6;
            for (int x = x0; x < x1; x++)
            {
                int y = ly + (((x - x0) / 3 + k) & 1); // ripple: 1 px up/down every 3 px
                if (y >= 0 && y < h && shape[x, y]) img.SetPixel(x, y, Palette.SandDark);
            }
        }
        return img;
    }

    /// <summary>ARTSTYLE §4.2 mine: a dark round mine with spikes and a Mult-red core; defused = grey with an Ivory cross.</summary>
    private static Image Mine(int w, int h, bool defused)
    {
        var img = Blank(w, h);
        int t = Mathf.Min(w, h);
        float cx = w / 2f, cy = h / 2f;
        float r = Mathf.Floor(t * 0.27f);
        Color body = defused ? Palette.MineDefused : Palette.MineBody;
        int spike = Mathf.Max(1, t / 14);
        float reach = r + Mathf.Max(2, t * 0.12f);
        // Spikes: four axis-aligned bars and four diagonal stubs.
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
                bool bar = (ax < spike && ay <= reach) || (ay < spike && ax <= reach);
                bool diag = Mathf.Abs(ax - ay) < spike * 0.9f && ax + ay <= reach * 1.35f;
                if (dx * dx + dy * dy <= r * r || bar || diag) img.SetPixel(x, y, body);
            }
        if (defused)
        {
            var cross = Cross(w, h, Palette.Ivory);
            img.BlendRect(cross, new Rect2I(0, 0, w, h), Vector2I.Zero);
            return img;
        }
        float core = Mathf.Max(2, Mathf.Floor(t * 0.1f));
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                if (dx * dx + dy * dy <= core * core) img.SetPixel(x, y, Palette.Mult);
            }
        // 1 px glint, top-left of the body.
        int gx = Mathf.FloorToInt(cx - r * 0.5f), gy = Mathf.FloorToInt(cy - r * 0.5f);
        if (gx >= 0 && gy >= 0) img.SetPixel(gx, gy, Palette.StoneLight);
        return img;
    }

    /// <summary>ARTSTYLE §4.2 flag: a small Mult-red pennant on an Ivory pole, centred, with a base.</summary>
    private static Image Flag(int w, int h)
    {
        var img = Blank(w, h);
        int t = Mathf.Min(w, h);
        int oy = (h - t) / 2; // a square motif centred in a taller hex box
        int pole = Mathf.Max(1, t / 16);
        int poleX = Mathf.FloorToInt(w * 0.55f);
        int top = oy + Mathf.FloorToInt(t * 0.2f), bottom = oy + Mathf.FloorToInt(t * 0.74f);
        for (int y = top; y < bottom; y++)
            for (int x = poleX; x < poleX + pole; x++) img.SetPixel(x, y, Palette.Ivory);
        int baseW = Mathf.FloorToInt(t * 0.36f) | 1, baseH = Mathf.Max(1, t / 16);
        for (int y = bottom; y < bottom + baseH; y++)
            for (int x = poleX + pole / 2 - baseW / 2; x < poleX + pole / 2 - baseW / 2 + baseW; x++)
                if (x >= 0 && x < w) img.SetPixel(x, y, Palette.Ivory);
        // Pennant: a triangle pointing left from the top of the pole.
        float px0 = poleX, py0 = top, py1 = top + t * 0.3f, tipX = poleX - t * 0.34f, tipY = top + t * 0.15f;
        for (int y = top; y < (int)py1; y++)
            for (int x = (int)tipX; x < poleX; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float k = (px0 - fx) / (px0 - tipX);          // 0 at the pole, 1 at the tip
                float yTop = py0 + (tipY - py0) * k, yBot = py1 + (tipY - py1) * k;
                if (fy >= yTop && fy <= yBot) img.SetPixel(x, y, Palette.Mult);
            }
        return img;
    }

    /// <summary>A 2 px diagonal cross, square, centred (wrong flag, defused mine).</summary>
    private static Image Cross(int w, int h, Color c)
    {
        var img = Blank(w, h);
        int t = Mathf.Min(w, h);
        int m = Mathf.FloorToInt(t * 0.3f), len = t - 2 * m;
        int ox = (w - t) / 2, oy = (h - t) / 2;
        for (int i = 0; i < len; i++)
            for (int k = 0; k < 2; k++)
            {
                int a = m + i;
                Set(img, ox + a + k, oy + a);
                Set(img, ox + t - 1 - a - k, oy + a);
            }
        return img;

        void Set(Image im, int x, int y)
        {
            if (x >= 0 && y >= 0 && x < w && y < h) im.SetPixel(x, y, c);
        }
    }

    /// <summary>A white digit sprite and its 1 px black outline (high contrast: drawn under the digit).</summary>
    private static ImageTexture Digit(char c, int height, out ImageTexture outline)
    {
        var bits = Numerals.Bitmap(c, height, out _);
        int w = bits.GetLength(0), h = bits.GetLength(1);
        var img = Blank(w, h);
        var ol = Blank(w + 2, h + 2);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!bits[x, y]) continue;
                img.SetPixel(x, y, Colors.White);
                for (int oy = 0; oy <= 2; oy++)
                    for (int ox = 0; ox <= 2; ox++) ol.SetPixel(x + ox, y + oy, Palette.Black);
            }
        outline = Tex(ol);
        return Tex(img);
    }
}
