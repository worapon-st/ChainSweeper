namespace ChainSweep.Core.Consumables;

/// <summary>GAMELOGIC §8.8 Tile Charm types.</summary>
public enum CharmKind : byte
{
    None,
    /// <summary>+gold when the tile opens.</summary>
    Gold,
    /// <summary>×mult when the tile opens; a chance to shatter and break the combo.</summary>
    Glass,
    /// <summary>The tile's chips count once more.</summary>
    Echo,
    /// <summary>A chance of +mult when the tile opens.</summary>
    Lucky,
    /// <summary>×(1 + mult per hidden steel tile) on every action while it stays hidden.</summary>
    Steel,
}
