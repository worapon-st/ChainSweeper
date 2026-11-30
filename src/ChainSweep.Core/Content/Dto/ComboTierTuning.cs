namespace ChainSweep.Core.Content.Dto;

/// <summary>One row of the combo window table (GAMELOGIC §7).</summary>
public sealed class ComboTierTuning
{
    public required int MinCombo { get; init; }
    public required double WindowMs { get; init; }
    public required string Name { get; init; }
    public required int RewardGold { get; init; }
}
