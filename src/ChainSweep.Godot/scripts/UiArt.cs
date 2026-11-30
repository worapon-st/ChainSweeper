using System.Collections.Generic;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §7 panels and boxes drawn into a canvas: rounded rectangles (radius 6) in a fill with a 2 px border and a
/// crisp 3 px drop shadow, and the Chips / Mult boxes (radius 4, 2 px darker bottom edge). Style boxes are made once per
/// colour pair with anti-aliasing off, so corners are whole pixels at any window scale. Also the keyword text used by
/// tooltips ("+10 Chips" in blue, "x1.5 Mult" in red, "$3" in gold).
/// </summary>
public static class UiArt
{
    public const int PanelRadius = 6;
    public const int ShadowPx = 3;

    private static readonly Dictionary<(Color, Color, int, int), StyleBoxFlat> Boxes = new();

    public static StyleBoxFlat Style(Color fill, Color edge, int radius, int border)
    {
        // Fades pass a new alpha every frame: 1/32 steps keep the cache small (and look the same).
        fill.A = Mathf.Round(fill.A * 32) / 32;
        edge.A = Mathf.Round(edge.A * 32) / 32;
        var key = (fill, edge, radius, border);
        if (Boxes.TryGetValue(key, out var b)) return b;
        b = new StyleBoxFlat { BgColor = fill, BorderColor = edge, AntiAliasing = false, CornerDetail = Mathf.Max(2, radius * 2) };
        b.SetBorderWidthAll(border);
        b.SetCornerRadiusAll(radius);
        Boxes[key] = b;
        return b;
    }

    /// <summary>A panel: shadow (0, 3), fill, 2 px edge.</summary>
    public static void DrawPanel(CanvasItem ci, Rect2 r, Color fill, Color edge, bool shadow = true)
    {
        var rid = ci.GetCanvasItem();
        if (shadow) Style(Palette.PanelShadow, Palette.PanelShadow, PanelRadius, 0).Draw(rid, new Rect2(r.Position + new Vector2(0, ShadowPx), r.Size));
        Style(fill, edge, PanelRadius, 2).Draw(rid, r);
    }

    public static void DrawPanel(CanvasItem ci, Rect2 r) => DrawPanel(ci, r, Palette.Panel, Palette.PanelEdge);

    /// <summary>A flat rounded box with a 2 px darker bottom edge (Chips / Mult boxes, ARTSTYLE §7).</summary>
    public static void DrawBox(CanvasItem ci, Rect2 r, Color fill, Color edge)
    {
        var rid = ci.GetCanvasItem();
        Style(edge, edge, 4, 0).Draw(rid, r);
        Style(fill, fill, 4, 0).Draw(rid, new Rect2(r.Position, r.Size - new Vector2(0, 2)));
    }

    /// <summary>
    /// Word-wrapped body text with ARTSTYLE §7 keyword colours: "Chips" (and the number before it) in Chips blue,
    /// "Mult" in Mult red, "$n" in Gold. Returns the height used. Tooltips only (allocates the word list).
    /// </summary>
    public static float DrawKeywordText(CanvasItem ci, string text, Vector2 topLeft, float width, int lineHeight, Color color,
        int maxLines = int.MaxValue)
    {
        var font = PixelFont.Body;
        int space = (PixelGlyphs.SpaceWidth + 1);
        string[] words = text.Split(' ');
        float x = 0, y = 0;
        float ascent = PixelFont.Ascent(1);
        for (int i = 0; i < words.Length; i++)
        {
            string w = words[i];
            if (w.Length == 0) continue;
            int ww = PixelFont.Measure(w, 1);
            if (x > 0 && x + ww > width)
            {
                x = 0;
                y += lineHeight;
                if (y >= maxLines * lineHeight)
                {
                    // Out of room: a trailing ellipsis on the last line (the full text is in the tooltip / info).
                    ci.DrawString(font, topLeft + new Vector2(width - 6, y - lineHeight + ascent), "\u2026", HorizontalAlignment.Left, -1,
                        PixelFont.BodySize, color);
                    return y;
                }
            }
            Color c = KeywordColor(w, i + 1 < words.Length ? words[i + 1] : "", color);
            ci.DrawString(font, topLeft + new Vector2(x, y + ascent), w, HorizontalAlignment.Left, -1, PixelFont.BodySize, c);
            x += ww + space;
        }
        return y + lineHeight;
    }

    private static Color KeywordColor(string word, string next, Color normal)
    {
        static bool Is(string w, string k) => w.StartsWith(k, System.StringComparison.OrdinalIgnoreCase);
        if (Is(word, "chip")) return Palette.Chip;
        if (Is(word, "mult")) return Palette.Mult;
        if (word.StartsWith('$')) return Palette.Gold;
        bool number = word.Length > 1 && (word[0] is '+' or 'x' or '×') && char.IsDigit(word[1]);
        if (number && Is(next, "chip")) return Palette.Chip;
        if (number && Is(next, "mult")) return Palette.Mult;
        return normal;
    }
}
