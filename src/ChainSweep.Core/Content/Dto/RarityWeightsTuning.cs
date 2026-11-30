namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §8 shop weights (percent; only ratios matter).</summary>
public sealed class RarityWeightsTuning
{
    public required double Common { get; init; }
    public required double Uncommon { get; init; }
    public required double Rare { get; init; }
    public required double Legendary { get; init; }
}
