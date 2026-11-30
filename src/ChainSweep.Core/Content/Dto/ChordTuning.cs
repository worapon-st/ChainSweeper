namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §15 wrong-flag chord.</summary>
public sealed class ChordTuning
{
    /// <summary>
    /// CLAUDE.md open question: true = the detonation breaks the combo first, so the chord's safe tiles
    /// score at combo 1; false = they score with the old combo + 1, then the combo breaks.
    /// </summary>
    public required bool WrongFlagBreaksComboBeforeScoring { get; init; }
}
