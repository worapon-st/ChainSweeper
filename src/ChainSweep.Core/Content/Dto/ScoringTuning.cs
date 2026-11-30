namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §6.1–6.2.</summary>
public sealed class ScoringTuning
{
    public required double DirectChipsBase { get; init; }
    public required double DirectChipsPerNumber { get; init; }
    public required double CascadeChipsBase { get; init; }
    public required double CascadeChipsPerNumber { get; init; }
    public required double ChordBonusChips { get; init; }
    public required double MultBase { get; init; }
    public required double MultPerCombo { get; init; }
    /// <summary>
    /// CLAUDE.md open question: an item op that changes nothing (+0, x1, e.g. Metronome below combo 5) adds no
    /// ledger row and no jiggle when true.
    /// </summary>
    public required bool SkipIdentityItemOps { get; init; }
}
