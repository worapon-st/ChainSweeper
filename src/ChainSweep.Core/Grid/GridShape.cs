namespace ChainSweep.Core.Grid;

/// <summary>Board shape (GAMELOGIC §4.1): a rectangle of squares or a big hexagon of pointy-top hexes.</summary>
public enum GridShape : byte
{
    Rect,
    Hex,
}
