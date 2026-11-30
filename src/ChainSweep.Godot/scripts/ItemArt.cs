using System.Collections.Generic;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Items;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Item and consumable cards (ARTSTYLE §7): a pre-drawn card image per item — rounded Panel card, rarity border
/// (Common Ash, Uncommon Chips blue, Rare Mult red, Legendary Gold), the type tag top-left (+C, +M, xM, UT) and the
/// item's 32×32 <see cref="IconArt"/> icon. The item jiggle (ARTSTYLE §9: rotate ±6°) uses pre-drawn rotated frames of
/// that card made once at build time (CLAUDE.md pixel rule 8: never a runtime rotation). Call from inside a <c>_Draw</c>.
/// </summary>
public static class ItemArt
{
    public const int CardPx = 72;
    /// <summary>Transparent margin around a card frame so the rotated frames fit.</summary>
    public const int FrameMargin = 5;
    /// <summary>Card frames: 0 upright, then −6°, +6°, −3°, +3° (the jiggle plays 1 → 4, then rests on 0).</summary>
    public static readonly int[] JiggleAngles = { 0, -6, 6, -3, 3 };
    private const int BorderPx = 2;

    private static readonly Dictionary<(string, bool, int, int, int), ImageTexture> Frames = new();

    /// <summary>ARTSTYLE §7: Common Ash, Uncommon Chip blue, Rare Mult red, Legendary Gold.</summary>
    public static Color RarityColor(Rarity r) => r switch
    {
        Rarity.Uncommon => Palette.Chip,
        Rarity.Rare => Palette.Mult,
        Rarity.Legendary => Palette.Gold,
        _ => Palette.Ash,
    };

    /// <summary>ARTSTYLE §7 type icon: +C chips, +M add mult, ×M multiply, utility.</summary>
    public static (string text, Color color) TypeTag(ItemCategory c) => c switch
    {
        ItemCategory.Chips => ("+C", Palette.Chip),
        ItemCategory.AddMult => ("+M", Palette.Mult),
        ItemCategory.MulMult => ("×M", Palette.Mult),
        _ => ("UT", Palette.Ash),
    };

    public static void DrawEmptySlot(CanvasItem ci, Rect2 r) =>
        UiArt.Style(new Color(Palette.Panel, 0.85f), Palette.PanelEdge, 6, BorderPx).Draw(ci.GetCanvasItem(), r);

    /// <summary>The item card at <paramref name="r"/> (72×72 in a slot or in the shop); <paramref name="frame"/> picks a jiggle frame.</summary>
    public static void DrawItem(CanvasItem ci, Rect2 r, ItemDef d, bool selected, int frame = 0)
    {
        var tex = ItemFrame(d, (int)r.Size.X, frame);
        ci.DrawTexture(tex, r.Position - new Vector2(FrameMargin, FrameMargin));
        if (selected) UiArt.Style(new Color(0, 0, 0, 0), Palette.Ivory, 4, BorderPx).Draw(ci.GetCanvasItem(), r.Grow(-4));
    }

    public static void DrawConsumable(CanvasItem ci, Rect2 r, ConsumableDef d, bool selected)
    {
        var tex = Frame(d.Id, true, (int)r.Size.X, 0, Palette.Ivory, null, Palette.Ash);
        ci.DrawTexture(tex, r.Position - new Vector2(FrameMargin, FrameMargin));
        if (selected) UiArt.Style(new Color(0, 0, 0, 0), Palette.Gold, 4, BorderPx).Draw(ci.GetCanvasItem(), r.Grow(-4));
    }

    private static ImageTexture ItemFrame(ItemDef d, int size, int frame)
    {
        var (tag, tagColor) = TypeTag(d.Category);
        return Frame(d.Id, false, size, frame, RarityColor(d.Rarity), tag, tagColor);
    }

    private static ImageTexture Frame(string id, bool consumable, int size, int frame, Color border, string? tag, Color tagColor)
    {
        var k = (id, consumable, size, frame, Palette.Version);
        if (Frames.TryGetValue(k, out var t)) return t;
        var upright = (id, consumable, size, 0, Palette.Version);
        if (!Frames.TryGetValue(upright, out var up))
        {
            up = ImageTexture.CreateFromImage(CardImage(size, border, tag, tagColor, id));
            Frames[upright] = up;
        }
        t = frame == 0 ? up : ImageTexture.CreateFromImage(Rotate(up.GetImage(), JiggleAngles[frame]));
        Frames[k] = t;
        return t;
    }

    /// <summary>The upright card: panel, border, tag, icon (with a transparent margin for the rotated frames).</summary>
    private static Image CardImage(int size, Color border, string? tag, Color tagColor, string id)
    {
        int full = size + 2 * FrameMargin;
        var img = Image.CreateEmpty(full, full, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        int r = 6;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int cx = x < r ? r - x : x >= size - r ? x - (size - r - 1) : 0;
                int cy = y < r ? r - y : y >= size - r ? y - (size - r - 1) : 0;
                float d2 = (cx - 0.5f) * (cx - 0.5f) + (cy - 0.5f) * (cy - 0.5f);
                if (cx > 0 && cy > 0 && d2 > r * r) continue;
                bool edge = x < BorderPx || y < BorderPx || x >= size - BorderPx || y >= size - BorderPx ||
                            (cx > 0 && cy > 0 && d2 > (r - BorderPx) * (r - BorderPx));
                img.SetPixel(FrameMargin + x, FrameMargin + y, edge ? border : Palette.Panel);
            }
        if (tag is not null) PixelFont.Blit(img, tag, FrameMargin + 5, FrameMargin + 5, tagColor);
        // ×2 icons down to the 11-slot Hex Kit's 44 px item cards and the 40 px consumable cards (no type tag).
        int scale = size >= (tag is null ? 40 : 44) ? 2 : 1;
        var icon = IconArt.Image(id, scale);
        if (icon is not null)
        {
            int ix = FrameMargin + (size - icon.GetWidth()) / 2, iy = FrameMargin + (size - icon.GetHeight()) / 2 + (tag is null ? 0 : 3);
            img.BlendRect(icon, new Rect2I(0, 0, icon.GetWidth(), icon.GetHeight()), new Vector2I(ix, iy));
        }
        return img;
    }

    /// <summary>Nearest-neighbour rotation about the centre (build time only: these are the pre-drawn jiggle frames).</summary>
    private static Image Rotate(Image src, int degrees)
    {
        int w = src.GetWidth(), h = src.GetHeight();
        var dst = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        dst.Fill(new Color(0, 0, 0, 0));
        float a = Mathf.DegToRad(degrees), cos = Mathf.Cos(a), sin = Mathf.Sin(a);
        float cx = w / 2f, cy = h / 2f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                int sx = Mathf.FloorToInt(cx + dx * cos + dy * sin), sy = Mathf.FloorToInt(cy - dx * sin + dy * cos);
                if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue;
                dst.SetPixel(x, y, src.GetPixel(sx, sy));
            }
        return dst;
    }

    /// <summary>A tooltip panel (ARTSTYLE §7: after 300 ms hover), keywords coloured. Draws at <paramref name="at"/>.</summary>
    public static void DrawTooltip(CanvasItem ci, Vector2 at, float width, string title, Color titleColor, string body, string footer)
    {
        const int Pad = 8, Line = 12;
        // Measure by drawing off-screen first would cost a pass; estimate lines from the body width instead.
        int bodyLines = Mathf.Max(1, Mathf.CeilToInt(PixelFont.Measure(body, 1) / (width - 2 * Pad - 8)) + 1);
        float h = Pad + 20 + bodyLines * Line + (footer.Length > 0 ? Line + 4 : 0) + Pad;
        var r = new Rect2(at.Floor(), new Vector2(width, h));
        UiArt.DrawPanel(ci, r, new Color(Palette.Panel, 0.97f), Palette.PanelEdge);
        ci.DrawString(PixelFont.Label, r.Position + new Vector2(Pad, Pad + PixelFont.Ascent(2)), title, HorizontalAlignment.Left,
            width - 2 * Pad, PixelFont.LabelSize, titleColor);
        UiArt.DrawKeywordText(ci, body, r.Position + new Vector2(Pad, Pad + 22), width - 2 * Pad, Line, Palette.Ivory);
        if (footer.Length > 0)
            ci.DrawString(PixelFont.Body, new Vector2(r.Position.X + Pad, r.End.Y - Pad - 2), footer, HorizontalAlignment.Left,
                width - 2 * Pad, PixelFont.BodySize, Palette.Gold);
    }
}
