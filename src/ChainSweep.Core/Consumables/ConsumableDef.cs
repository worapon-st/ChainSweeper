namespace ChainSweep.Core.Consumables;

/// <summary>A consumable from data/consumables.json (GAMELOGIC §8.4, §8.7–8.9). Only the fields its effect uses are meaningful.</summary>
public sealed class ConsumableDef
{
    internal ConsumableDef(string id, string name, string text, int price, ConsumableEffect effect, int radius,
        double durationMs, double mult)
    {
        Id = id;
        Name = name;
        Text = text;
        Price = price;
        Effect = effect;
        Radius = radius;
        DurationMs = durationMs;
        Mult = mult;
    }

    public string Id { get; }
    public string Name { get; }
    public string Text { get; }
    public int Price { get; }
    public ConsumableEffect Effect { get; }
    /// <summary>Scan / Dynamite / Metal Detector: tile distance around the target (1 = the 3×3 / radius-1 hex).</summary>
    public int Radius { get; }
    /// <summary>Freeze / Time Stop: how long the timers stop; Compass: how long the tile glows.</summary>
    public double DurationMs { get; }
    /// <summary>Double Down: the next action's factor; Glass / Steel: ×mult; Lucky: +mult.</summary>
    public double Mult { get; }

    /// <summary>Survey Map: the number it levels up.</summary>
    public int Number { get; init; }
    /// <summary>Tile Charm: its type.</summary>
    public CharmKind Charm { get; init; }
    /// <summary>Tile Charm: how many hidden safe tiles get it.</summary>
    public int Tiles { get; init; }
    /// <summary>Gold Charm: gold paid when the tile opens.</summary>
    public int Gold { get; init; }
    /// <summary>Glass: chance to shatter; Lucky: chance of the bonus.</summary>
    public double Chance { get; init; }
    /// <summary>Shop weight (GAMELOGIC §9; default 1): each Survey Map is rarer so the nine of them don't crowd the shelf.</summary>
    public double Weight { get; init; } = 1;
}
