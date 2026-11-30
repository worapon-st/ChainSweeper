using System;
using System.Globalization;
using ChainSweep.Core;
using ChainSweep.Core.Run;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §6 "Shop": items row (2 cards), consumables (2), Reroll, Sell (the item or consumable selected in the
/// bars above) and "Next board"; the item slots stay at the top. Buttons only raise events: Main calls the
/// BoardSession shop methods and then <see cref="Refresh"/>. Packs aren't stocked yet (CLAUDE.md open questions).
/// </summary>
public sealed partial class ShopScreen : Control
{
    private const int CardW = 120, CardH = 168; // ARTSTYLE §7: 120×168 in the shop
    private static readonly Rect2 Area = new(200, 112, 560, 416);

    public event Action<int>? BuyItemPressed;
    public event Action<int>? BuyConsumablePressed;
    public event Action? RerollPressed;
    public event Action? SellPressed;
    public event Action? NextPressed;

    private readonly ShopCardView[] _cards = new ShopCardView[4];
    private readonly Button[] _buy = new Button[4];
    private Button _reroll = null!, _sell = null!, _next = null!;
    private Label _status = null!;
    private Label _gold = null!;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        MouseFilter = MouseFilterEnum.Ignore;
        var panel = new PanelContainer { Position = Area.Position, CustomMinimumSize = Area.Size };
        AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        panel.AddChild(box);

        var head = new HBoxContainer();
        head.AddChild(new Label { Text = "SHOP", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _gold = new Label();
        _gold.AddThemeColorOverride("font_color", Palette.Gold);
        head.AddChild(_gold);
        box.AddChild(head);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        box.AddChild(row);
        for (int i = 0; i < _cards.Length; i++)
        {
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 6);
            row.AddChild(col);
            _cards[i] = new ShopCardView { CustomMinimumSize = new Vector2(ShopCardView.CardW, ShopCardView.CardH) };
            col.AddChild(_cards[i]);
            var b = UiTheme.MakeButton("BUY");
            b.CustomMinimumSize = new Vector2(ShopCardView.CardW, 0);
            int index = i;
            if (i < 2)
            {
                b.Name = "BuyItem" + i.ToString(CultureInfo.InvariantCulture);
                b.Pressed += () => BuyItemPressed?.Invoke(index);
            }
            else
            {
                b.Name = "BuyConsumable" + (i - 2).ToString(CultureInfo.InvariantCulture);
                b.Pressed += () => BuyConsumablePressed?.Invoke(index - 2);
            }
            _buy[i] = b;
            col.AddChild(b);
        }

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 10);
        box.AddChild(bottom);
        _reroll = UiTheme.MakeButton("REROLL");
        _reroll.Name = "Reroll";
        _reroll.CustomMinimumSize = new Vector2(160, 0);
        _reroll.Pressed += () => RerollPressed?.Invoke();
        bottom.AddChild(_reroll);
        _sell = UiTheme.MakeButton("SELL");
        _sell.Name = "Sell";
        _sell.CustomMinimumSize = new Vector2(160, 0);
        _sell.Pressed += () => SellPressed?.Invoke();
        bottom.AddChild(_sell);
        _next = UiTheme.MakeButton("NEXT BOARD", primary: true);
        _next.Name = "NextBoard";
        _next.CustomMinimumSize = new Vector2(160, 0);
        _next.Pressed += () => NextPressed?.Invoke();
        bottom.AddChild(_next);

        _status = new Label { ThemeTypeVariation = UiTheme.DimLabel };
        UiTheme.SetFontSize(_status, 12);
        box.AddChild(_status);
        var hint = new Label
        {
            ThemeTypeVariation = UiTheme.DimLabel,
            Text = "Drag or click two items above to reorder. Click an item or consumable to sell it.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(Area.Size.X - 40, 0),
        };
        UiTheme.SetFontSize(hint, 11);
        box.AddChild(hint);
    }

    public void Open()
    {
        _status.Text = "";
        Show();
        _next.GrabFocus();
    }

    public void SetStatus(string text) => _status.Text = text;

    /// <summary>The next board's preview on the NEXT button ("NEXT: BIG 1,500"), or disabled when the run can't go on.</summary>
    public void SetNext(string text, bool enabled)
    {
        _next.Text = text;
        _next.Disabled = !enabled;
    }

    /// <summary>Re-reads the offers and gold. <paramref name="sellLabel"/> names the selected thing to sell, or null.</summary>
    public void Refresh(BoardSession s, string? sellLabel)
    {
        var ci = CultureInfo.InvariantCulture;
        var shop = s.Shop;
        _gold.Text = "$" + s.Gold.ToString(ci);
        var items = shop.ItemOffers;
        var cons = shop.ConsumableOffers;
        for (int i = 0; i < _cards.Length; i++)
        {
            ShopOffer o = i < 2 ? (i < items.Length ? items[i] : default) : (i - 2 < cons.Length ? cons[i - 2] : default);
            _cards[i].Offer = o;
            _cards[i].QueueRedraw();
            var b = _buy[i];
            if (o.IsEmpty) { b.Text = "-"; b.Disabled = true; }
            else if (o.Sold) { b.Text = "SOLD"; b.Disabled = true; }
            else
            {
                b.Text = "BUY $" + o.Price.ToString(ci);
                b.Disabled = s.Gold < o.Price;
            }
        }
        _reroll.Text = "REROLL $" + shop.RerollCost.ToString(ci);
        _reroll.Disabled = s.Gold < shop.RerollCost;
        _sell.Text = sellLabel ?? "SELL";
        _sell.Disabled = sellLabel is null;
    }
}
