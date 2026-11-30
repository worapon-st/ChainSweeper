using System.Collections.Generic;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §8 chunky pixel numerals (0–9, ×, +, -, %, $, e, comma, dot, ?) for tile numbers, the big score, the
/// Chips × Mult boxes, gold, combo and score popups. Each glyph is a few strokes on a unit box, rasterised once per
/// pixel height with a square pen into its own white <see cref="ImageTexture"/> (text colour modulates it), so every
/// size is its own pre-drawn sprite set: tile digits are 20 / 16 / 13 px tall (ARTSTYLE §4.2) and the combo pop
/// (scale 1.2 → 1.0, ±3° tilt, ARTSTYLE §9) is a few extra pre-drawn heights and tilts, never a runtime scale or
/// rotation. Silhouettes are distinct per digit so colour is never the only cue (ARTSTYLE §3).
/// </summary>
public static class Numerals
{
    /// <summary>Glyph width per pixel height (the comma and dot are narrow).</summary>
    private const float WidthPerHeight = 0.66f;

    // Strokes: polylines in a unit box (x right, y down; y may go past 1 for the comma's tail).
    private static readonly Dictionary<char, float[][]> Strokes = new()
    {
        ['0'] = new[] { Box(0, 0, 1, 1) },
        ['1'] = new[] { new[] { 0.15f, 0.22f, 0.55f, 0f, 0.55f, 1f }, new[] { 0.15f, 1f, 0.95f, 1f } },
        ['2'] = new[] { new[] { 0f, 0.2f, 0.25f, 0f, 0.75f, 0f, 1f, 0.2f, 1f, 0.4f, 0f, 1f, 1f, 1f } },
        ['3'] = new[] { new[] { 0f, 0f, 1f, 0f, 0.45f, 0.42f, 0.75f, 0.42f, 1f, 0.62f, 1f, 0.82f, 0.75f, 1f, 0.25f, 1f, 0f, 0.82f } },
        ['4'] = new[] { new[] { 0.72f, 1f, 0.72f, 0f, 0f, 0.66f, 1f, 0.66f } },
        ['5'] = new[] { new[] { 1f, 0f, 0f, 0f, 0f, 0.42f, 0.75f, 0.42f, 1f, 0.6f, 1f, 0.82f, 0.75f, 1f, 0f, 1f } },
        ['6'] = new[] { new[] { 0.9f, 0f, 0.35f, 0f, 0f, 0.35f, 0f, 0.82f, 0.25f, 1f, 0.75f, 1f, 1f, 0.82f, 1f, 0.62f, 0.75f, 0.45f, 0f, 0.45f } },
        ['7'] = new[] { new[] { 0f, 0f, 1f, 0f, 1f, 0.18f, 0.42f, 1f } },
        ['8'] = new[] { Box(0.08f, 0, 0.92f, 0.46f), Box(0, 0.46f, 1, 1) },
        ['9'] = new[] { new[] { 0.1f, 1f, 0.65f, 1f, 1f, 0.65f, 1f, 0.18f, 0.75f, 0f, 0.25f, 0f, 0f, 0.18f, 0f, 0.38f, 0.25f, 0.55f, 1f, 0.55f } },
        ['x'] = new[] { new[] { 0.08f, 0.32f, 0.92f, 1f }, new[] { 0.92f, 0.32f, 0.08f, 1f } },
        ['×'] = new[] { new[] { 0.08f, 0.32f, 0.92f, 1f }, new[] { 0.92f, 0.32f, 0.08f, 1f } },
        ['+'] = new[] { new[] { 0.5f, 0.3f, 0.5f, 0.96f }, new[] { 0.05f, 0.63f, 0.95f, 0.63f } },
        ['-'] = new[] { new[] { 0.12f, 0.63f, 0.88f, 0.63f } },
        ['%'] = new[] { new[] { 1f, 0f, 0f, 1f }, Box(0, 0, 0.32f, 0.3f), Box(0.68f, 0.7f, 1, 1) },
        ['$'] = new[] { new[] { 1f, 0.14f, 0f, 0.14f, 0f, 0.5f, 1f, 0.5f, 1f, 0.86f, 0f, 0.86f }, new[] { 0.5f, 0f, 0.5f, 1f } },
        ['e'] = new[] { new[] { 0f, 0.66f, 1f, 0.66f, 1f, 0.46f, 0.8f, 0.3f, 0.2f, 0.3f, 0f, 0.46f, 0f, 0.85f, 0.2f, 1f, 1f, 1f } },
        ['?'] = new[] { new[] { 0f, 0.2f, 0.25f, 0f, 0.75f, 0f, 1f, 0.2f, 1f, 0.38f, 0.5f, 0.6f, 0.5f, 0.72f }, new[] { 0.5f, 0.97f, 0.5f, 1f } },
        [','] = new[] { new[] { 0.6f, 0.88f, 0.6f, 1.05f, 0.25f, 1.2f } },
        ['.'] = new[] { new[] { 0.5f, 0.95f, 0.5f, 1f } },
    };

    private static readonly Dictionary<long, Glyph> Cache = new();

    private readonly struct Glyph
    {
        public readonly ImageTexture? Texture;
        public readonly int Advance;
        public readonly int OffsetY; // also the x offset: a tilted frame has the same margin on every side
        public Glyph(ImageTexture? t, int advance, int offsetY) { Texture = t; Advance = advance; OffsetY = offsetY; }
    }

    /// <summary>Pen width for a glyph height: 2 px at 13, 3 px at 16–20, 4–5 px for the big score.</summary>
    public static int Pen(int height) => Mathf.Max(2, Mathf.RoundToInt(height / 6.2f));

    public static bool Has(char c) => Strokes.ContainsKey(c) || c == ' ';

    /// <summary>Width in px of <paramref name="text"/> at <paramref name="height"/>.</summary>
    public static int Measure(string text, int height)
    {
        int w = 0;
        foreach (char c in text) w += Get(c, height, 0).Advance;
        return w > 0 ? w - Gap(height) : 0;
    }

    private static int Gap(int height) => Mathf.Max(1, height / 8);

    /// <summary>
    /// Draws <paramref name="text"/> with the top of the digits at <paramref name="topLeft"/> (whole pixels).
    /// <paramref name="tiltDeg"/> picks a pre-drawn tilted frame (0, ±3). Characters without a numeral sprite are skipped.
    /// </summary>
    public static void Draw(CanvasItem ci, string text, Vector2 topLeft, int height, Color color, int tiltDeg = 0)
    {
        float x = Mathf.Floor(topLeft.X), y = Mathf.Floor(topLeft.Y);
        foreach (char c in text)
        {
            var g = Get(c, height, tiltDeg);
            if (g.Texture is not null) ci.DrawTexture(g.Texture, new Vector2(x + g.OffsetY, y + g.OffsetY), color);
            x += g.Advance;
        }
    }

    /// <summary>Draws centred in a box (horizontally and vertically on the digit height).</summary>
    public static void DrawCentered(CanvasItem ci, string text, Rect2 box, int height, Color color, int tiltDeg = 0)
    {
        int w = Measure(text, height);
        Draw(ci, text, new Vector2(box.Position.X + Mathf.Floor((box.Size.X - w) / 2), box.Position.Y + Mathf.Floor((box.Size.Y - height) / 2)),
            height, color, tiltDeg);
    }

    /// <summary>Draws with a 1 px outline (popups over the board): the outline is the same sprite offset by whole pixels.</summary>
    public static void DrawOutlined(CanvasItem ci, string text, Vector2 topLeft, int height, Color color, Color outline)
    {
        for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
                if (ox != 0 || oy != 0) Draw(ci, text, topLeft + new Vector2(ox, oy), height, outline);
        Draw(ci, text, topLeft, height, color);
    }

    /// <summary>The white sprite for one tile digit (BoardView / FieldView); null for unknown characters.</summary>
    public static ImageTexture? Sprite(char c, int height) => Get(c, height, 0).Texture;

    /// <summary>Raw bitmap of one glyph (TileArt bakes the high-contrast outline from it).</summary>
    public static bool[,] Bitmap(char c, int height, out int offsetY) => Rasterise(c, height, 0, out offsetY);

    private static Glyph Get(char c, int height, int tilt)
    {
        long key = ((long)c << 32) | ((long)(height & 0xFFFF) << 8) | (byte)(sbyte)tilt;
        if (Cache.TryGetValue(key, out var g)) return g;
        if (c == ' ' || !Strokes.ContainsKey(c))
        {
            g = new Glyph(null, Mathf.RoundToInt(height * 0.4f) + Gap(height), 0);
        }
        else
        {
            var bits = Rasterise(c, height, tilt, out int offsetY);
            int w = bits.GetLength(0), h = bits.GetLength(1);
            var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
            img.Fill(new Color(1, 1, 1, 0));
            for (int yy = 0; yy < h; yy++)
                for (int xx = 0; xx < w; xx++)
                    if (bits[xx, yy]) img.SetPixel(xx, yy, Colors.White);
            g = new Glyph(ImageTexture.CreateFromImage(img), GlyphWidth(c, height) + Gap(height), offsetY);
        }
        Cache[key] = g;
        return g;
    }

    private static int GlyphWidth(char c, int height)
    {
        int pen = Pen(height);
        return c is ',' or '.' ? pen + 1 : Mathf.Max(pen * 2 + 1, Mathf.RoundToInt(height * WidthPerHeight));
    }

    /// <summary>Stamps a pen square along each stroke (¼ px steps). Tilt rotates the strokes about the glyph centre.</summary>
    private static bool[,] Rasterise(char c, int height, int tiltDeg, out int offsetY)
    {
        int pen = Pen(height);
        int w = GlyphWidth(c, height);
        int margin = tiltDeg != 0 ? Mathf.CeilToInt(height * 0.06f) + 1 : 0;
        int below = c == ',' ? Mathf.CeilToInt(height * 0.2f) : 0;
        int bw = w + 2 * margin, bh = height + below + 2 * margin;
        var bits = new bool[bw, bh];
        float sx = w - pen, sy = height - pen, half = pen / 2f;
        float rad = Mathf.DegToRad(tiltDeg), cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
        float cx = bw / 2f, cy = bh / 2f;
        foreach (var line in Strokes[c])
        {
            for (int i = 0; i + 3 < line.Length; i += 2)
            {
                var a = new Vector2(margin + half + line[i] * sx, margin + half + line[i + 1] * sy);
                var b = new Vector2(margin + half + line[i + 2] * sx, margin + half + line[i + 3] * sy);
                int steps = Mathf.Max(1, Mathf.CeilToInt(a.DistanceTo(b) * 4));
                for (int s = 0; s <= steps; s++)
                {
                    var p = a.Lerp(b, (float)s / steps);
                    if (tiltDeg != 0)
                    {
                        float dx = p.X - cx, dy = p.Y - cy;
                        p = new Vector2(cx + dx * cos - dy * sin, cy + dx * sin + dy * cos);
                    }
                    int x0 = Mathf.FloorToInt(p.X - half + 0.001f), y0 = Mathf.FloorToInt(p.Y - half + 0.001f);
                    for (int yy = y0; yy < y0 + pen; yy++)
                        for (int xx = x0; xx < x0 + pen; xx++)
                            if (xx >= 0 && yy >= 0 && xx < bw && yy < bh) bits[xx, yy] = true;
                }
            }
        }
        offsetY = -margin;
        return bits;
    }

    /// <summary>A closed box with chamfered corners (0, 8).</summary>
    private static float[] Box(float x0, float y0, float x1, float y1)
    {
        float cx = (x1 - x0) * 0.25f, cy = (y1 - y0) * 0.18f;
        return new[]
        {
            x0 + cx, y0, x1 - cx, y0, x1, y0 + cy, x1, y1 - cy, x1 - cx, y1, x0 + cx, y1, x0, y1 - cy, x0, y0 + cy, x0 + cx, y0,
        };
    }
}
