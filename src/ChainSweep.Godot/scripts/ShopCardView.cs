using System.Globalization;
using ChainSweep.Core.Run;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>One shop card (ARTSTYLE §7, 120×168): the item card, name, rarity, keyword-coloured text and price.</summary>
public sealed partial class ShopCardView : Control
{
    public const int CardW = 120, CardH = 168; // ARTSTYLE §7: 120×168 in the shop

    public ShopOffer Offer;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, new Vector2(CardW, CardH));
        if (Offer.IsEmpty)
        {
            ItemArt.DrawEmptySlot(this, r);
            return;
        }
        var ci = CultureInfo.InvariantCulture;
        UiArt.DrawPanel(this, r, Palette.Panel, Palette.PanelEdge, shadow: false);
        var icon = new Rect2(new Vector2((CardW - 72) / 2, 8), new Vector2(72, 72));
        Color title;
        string kind;
        string text;
        if (Offer.Item is { } item)
        {
            title = ItemArt.RarityColor(item.Rarity);
            UiArt.Style(new Color(0, 0, 0, 0), title, UiArt.PanelRadius, 2).Draw(GetCanvasItem(), r);
            ItemArt.DrawItem(this, icon, item, false);
            kind = item.Rarity.ToString().ToUpperInvariant();
            text = item.Text;
        }
        else
        {
            var c = Offer.Consumable!;
            title = Palette.Ivory;
            UiArt.Style(new Color(0, 0, 0, 0), title, UiArt.PanelRadius, 2).Draw(GetCanvasItem(), r);
            ItemArt.DrawConsumable(this, icon, c, false);
            kind = "CONSUMABLE";
            text = c.Text;
        }
        DrawString(PixelFont.Body, new Vector2(6, 93), Offer.Name, HorizontalAlignment.Left, CardW - 12, PixelFont.BodySize, title);
        DrawString(PixelFont.Body, new Vector2(6, 104), kind, HorizontalAlignment.Left, CardW - 12, PixelFont.BodySize, Palette.Ash);
        UiArt.DrawKeywordText(this, text, new Vector2(6, 108), CardW - 12, 10, Palette.Ivory, maxLines: 4);
        if (Offer.Sold) DrawRect(r, new Color(Palette.Panel, 0.7f));
        Numerals.Draw(this, "$" + Offer.Price.ToString(ci), new Vector2(6, CardH - 17), 13, Palette.Gold);
    }
}
