namespace ChainSweep.Core.Items;

/// <summary>The card's type icon (ARTSTYLE §7): +C chips, +M add mult, ×M multiply, utility.</summary>
public enum ItemCategory : byte
{
    Chips,
    AddMult,
    MulMult,
    Utility,
}
