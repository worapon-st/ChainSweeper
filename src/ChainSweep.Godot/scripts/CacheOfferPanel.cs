using System;
using System.Globalization;
using ChainSweep.Core;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M8 cache (GAMELOGIC §13: 1 of 3 items): a small panel over the bottom of the board area while an offer is open.
/// It never blocks the field: the player can keep digging and pick later. Buttons only raise events.
/// </summary>
public sealed partial class CacheOfferPanel : Control
{
    private const int Cards = 3;
    private static readonly Rect2 Area = new(220, 436, 520, 84);

    public event Action<int>? Picked; // offer index, -1 = skip

    private readonly Button[] _cards = new Button[Cards];
    private Label _title = null!;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Position = Area.Position;
        Size = Area.Size;
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(new ColorRect { Color = new Color(Palette.Panel, 0.95f), Size = Area.Size, MouseFilter = MouseFilterEnum.Ignore });
        _title = new Label { Text = "CACHE: TAKE ONE", Position = new Vector2(8, 2), Size = new Vector2(Area.Size.X - 16, 18) };
        UiTheme.SetFontSize(_title, 12);
        _title.AddThemeColorOverride("font_color", Palette.Gold);
        AddChild(_title);
        for (int i = 0; i < Cards; i++)
        {
            int index = i;
            var b = new Button { Name = "CacheCard" + i.ToString(CultureInfo.InvariantCulture), Position = new Vector2(8 + i * 132, 24), Size = new Vector2(126, 52), FocusMode = FocusModeEnum.None, ClipText = true };
            UiTheme.SetFontSize(b, 11);
            b.Pressed += () => Picked?.Invoke(index);
            AddChild(b);
            _cards[i] = b;
        }
        var skip = new Button { Name = "CacheSkip", Text = "SKIP", Position = new Vector2(408, 24), Size = new Vector2(104, 52), FocusMode = FocusModeEnum.None };
        skip.Pressed += () => Picked?.Invoke(-1);
        AddChild(skip);
        Visible = false;
    }

    /// <summary>Shows the session's open offer (hides when there is none).</summary>
    public void Sync(BoardSession s)
    {
        bool open = s.IsField && s.CacheOfferOpen && s.IsBoardActive;
        Visible = open;
        if (!open) return;
        var offer = s.CacheOffer;
        _title.Text = s.CachesQueued > 0 ? "CACHE: TAKE ONE  (+" + s.CachesQueued.ToString(CultureInfo.InvariantCulture) + " more)" : "CACHE: TAKE ONE";
        for (int i = 0; i < Cards; i++)
        {
            var d = i < offer.Length ? offer[i] : null;
            _cards[i].Visible = d is not null;
            if (d is not null) _cards[i].Text = d.Name.ToUpperInvariant() + "\n" + d.Rarity.ToString().ToUpperInvariant();
        }
    }
}
