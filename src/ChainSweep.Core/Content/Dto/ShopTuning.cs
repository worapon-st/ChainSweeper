namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §9 shop.</summary>
public sealed class ShopTuning
{
    public required int ItemOffers { get; init; }
    public required int ConsumableOffers { get; init; }
    /// <summary>Reroll cost = base + step × rerolls already made in this shop.</summary>
    public required int RerollBaseCost { get; init; }
    public required int RerollCostStep { get; init; }
    /// <summary>CLAUDE.md open question: a reroll also replaces the consumable offers (true) or only the items.</summary>
    public required bool RerollIncludesConsumables { get; init; }
    /// <summary>GAMELOGIC §8: Legendaries come only from packs.</summary>
    public required bool LegendaryInShop { get; init; }
    public required RarityWeightsTuning RarityWeights { get; init; }
}
