namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §5.4.</summary>
public sealed class HeartsTuning
{
    public required int StartingHearts { get; init; }
    public required int HeartsPerMineHit { get; init; }
    /// <summary>CLAUDE.md open question: GAMELOGIC defines no heart cap. 0 = no cap (Spare Heart always adds one).</summary>
    public required int MaxHearts { get; init; }
}
