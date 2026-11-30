using System.Collections.Generic;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §8 pixel fonts, built once at startup as bitmap <see cref="FontFile"/>s from <see cref="PixelGlyphs"/>:
/// <list type="bullet">
/// <item><b>Body</b> 11 px line (6×11 cell): body text, tooltips, hints.</item>
/// <item><b>Label</b> 16 px cut: labels and buttons. Its own pixel set: the body glyphs through Scale2x, which rounds
/// the diagonals, so it is never a runtime-scaled 11 px font.</item>
/// <item><b>Title</b> 32 px cut: Scale2x of the label cut, for titles and banners.</item>
/// </list>
/// Each font has a fixed size with scaling disabled, so a requested font size never resizes the pixels;
/// <see cref="For"/> picks the cut for a size. Characters that aren't authored fall back to Godot's default font.
/// shortcut: the 16/32 px cuts are Scale2x-derived, upgrade to hand-drawn cuts when art_src exists.
/// </summary>
public static class PixelFont
{
    public const int BodySize = 11, LabelSize = 16, TitleSize = 32;
    private const int AtlasWidth = 512;

    private static FontFile? _body, _label, _title;
    private static readonly Dictionary<(char, int), bool[,]> Scaled = new();

    public static Font Body => _body ??= Build(1, BodySize);
    public static Font Label => _label ??= Build(2, LabelSize);
    public static Font Title => _title ??= Build(4, TitleSize);

    /// <summary>The cut for a requested size: ≤ 13 body, ≤ 26 label, larger title.</summary>
    public static Font For(int size) => size <= 13 ? Body : size <= 26 ? Label : Title;

    /// <summary>Line ascent in px of a cut (scale 1, 2 or 4).</summary>
    public static int Ascent(int scale) => PixelGlyphs.CapHeight * scale + (scale == 2 ? 1 : 2);

    /// <summary>The glyph bitmap of <paramref name="c"/> at scale 1, 2 (Scale2x) or 4 (Scale2x twice).</summary>
    public static bool TryGlyph(char c, int scale, out bool[,] bits)
    {
        if (!PixelGlyphs.TryGet(c, out bits)) return false;
        if (scale == 1) return true;
        if (Scaled.TryGetValue((c, scale), out var s)) { bits = s; return true; }
        var half = scale == 2 ? bits : (TryGlyph(c, scale / 2, out var h) ? h : bits);
        bits = Scale2x(half);
        Scaled[(c, scale)] = bits;
        return true;
    }

    /// <summary>Width in px of <paramref name="text"/> drawn with <see cref="Blit"/>.</summary>
    public static int Measure(string text, int scale)
    {
        int w = 0;
        foreach (char c in text) w += Advance(c, scale);
        return w > 0 ? w - scale : 0;
    }

    private static int Advance(char c, int scale) =>
        TryGlyph(c, scale, out var b) ? b.GetLength(0) + scale : (PixelGlyphs.SpaceWidth + 1) * scale;

    /// <summary>Draws text into an image (pre-drawn sprites such as item cards). Top of the caps at <paramref name="y"/>.</summary>
    public static void Blit(Image img, string text, int x, int y, Color color, int scale = 1)
    {
        foreach (char c in text)
        {
            if (TryGlyph(c, scale, out var b))
            {
                for (int gy = 0; gy < b.GetLength(1); gy++)
                    for (int gx = 0; gx < b.GetLength(0); gx++)
                        if (b[gx, gy]) SetPixel(img, x + gx, y + gy, color);
            }
            x += Advance(c, scale);
        }
    }

    private static void SetPixel(Image img, int x, int y, Color c)
    {
        if (x >= 0 && y >= 0 && x < img.GetWidth() && y < img.GetHeight()) img.SetPixel(x, y, c);
    }

    /// <summary>Scale2x / EPX on a 1-bit bitmap: doubles it and rounds the diagonals.</summary>
    private static bool[,] Scale2x(bool[,] src)
    {
        int w = src.GetLength(0), h = src.GetLength(1);
        var dst = new bool[w * 2, h * 2];
        bool At(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && src[x, y];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool p = src[x, y], a = At(x, y - 1), b = At(x + 1, y), c = At(x - 1, y), d = At(x, y + 1);
                dst[2 * x, 2 * y] = c == a && c != d && a != b ? a : p;
                dst[2 * x + 1, 2 * y] = a == b && a != c && b != d ? b : p;
                dst[2 * x, 2 * y + 1] = d == c && d != b && c != a ? c : p;
                dst[2 * x + 1, 2 * y + 1] = b == d && b != a && d != c ? d : p;
            }
        }
        return dst;
    }

    private static FontFile Build(int scale, int size)
    {
        var f = new FontFile
        {
            FontName = "Chain Sweep Pixel " + size.ToString(System.Globalization.CultureInfo.InvariantCulture),
            FixedSize = size,
            FixedSizeScaleMode = TextServer.FixedSizeScaleMode.Disable, // the pixels never scale
            Antialiasing = TextServer.FontAntialiasing.None,
            GenerateMipmaps = false,
            SubpixelPositioning = TextServer.SubpixelPositioning.Disabled,
            Hinting = TextServer.Hinting.None,
            Fallbacks = new global::Godot.Collections.Array<Font> { ThemeDB.FallbackFont },
        };
        var key = new Vector2I(size, 0);
        int ascent = Ascent(scale), descent = PixelGlyphs.Descender * scale;
        f.SetCacheAscent(0, size, ascent);
        f.SetCacheDescent(0, size, descent);
        f.SetCacheUnderlinePosition(0, size, scale);
        f.SetCacheUnderlineThickness(0, size, scale);

        // Shelf-pack every glyph into one white atlas (text colour modulates it).
        var glyphs = new List<(char c, bool[,] b, int x, int y)>();
        int cx = 1, cy = 1, rowH = 0;
        foreach (char c in PixelGlyphs.Chars)
        {
            TryGlyph(c, scale, out var b);
            int w = b.GetLength(0), h = b.GetLength(1);
            if (cx + w + 1 > AtlasWidth) { cx = 1; cy += rowH + 1; rowH = 0; }
            glyphs.Add((c, b, cx, cy));
            cx += w + 1;
            if (h > rowH) rowH = h;
        }
        int atlasH = 1;
        while (atlasH < cy + rowH + 1) atlasH *= 2;
        var img = Image.CreateEmpty(AtlasWidth, atlasH, false, Image.Format.Rgba8);
        img.Fill(new Color(1, 1, 1, 0));
        foreach (var (c, b, gx0, gy0) in glyphs)
        {
            int w = b.GetLength(0), h = b.GetLength(1);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (b[x, y]) img.SetPixel(gx0 + x, gy0 + y, Colors.White);
            int g = c;
            f.SetGlyphAdvance(0, size, g, new Vector2(w + scale, 0));
            f.SetGlyphOffset(0, key, g, new Vector2(0, -PixelGlyphs.CapHeight * scale));
            f.SetGlyphSize(0, key, g, new Vector2(w, h));
            f.SetGlyphUVRect(0, key, g, new Rect2(gx0, gy0, w, h));
            f.SetGlyphTextureIdx(0, key, g, 0);
        }
        f.SetTextureImage(0, key, 0, img);
        foreach (char space in "  ")
        {
            int g = space;
            f.SetGlyphAdvance(0, size, g, new Vector2((PixelGlyphs.SpaceWidth + 1) * scale, 0));
            f.SetGlyphOffset(0, key, g, Vector2.Zero);
            f.SetGlyphSize(0, key, g, Vector2.Zero);
            f.SetGlyphUVRect(0, key, g, new Rect2(0, 0, 0, 0));
            f.SetGlyphTextureIdx(0, key, g, 0);
        }
        return f;
    }
}
