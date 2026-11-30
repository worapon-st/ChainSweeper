namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §7.</summary>
public sealed class ComboTuning
{
    public required int ComboPerAction { get; init; }
    public required double WindowMinMs { get; init; }
    public required double WindowMaxMs { get; init; }
    /// <summary>CLAUDE.md open question: dead click breaks the combo (true) or only flashes (false).</summary>
    public required bool DeadClickBreaksCombo { get; init; }
    /// <summary>CLAUDE.md open question: clicking a satisfied number with nothing left to open counts as a dead click.</summary>
    public required bool SatisfiedNumberWithNothingToOpenIsDeadClick { get; init; }
    /// <summary>Ascending by MinCombo; the first tier must start at 0.</summary>
    public required ComboTierTuning[] Tiers { get; init; }
}
