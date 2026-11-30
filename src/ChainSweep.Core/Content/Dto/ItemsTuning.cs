namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §8.</summary>
public sealed class ItemsTuning
{
    public required int SlotCount { get; init; }
    /// <summary>Sell price = floor(buy price / divisor).</summary>
    public required int SellPriceDivisor { get; init; }
    /// <summary>CLAUDE.md open question: may the shop offer an item you own or already see in this shop?</summary>
    public required bool AllowDuplicateItems { get; init; }
}
