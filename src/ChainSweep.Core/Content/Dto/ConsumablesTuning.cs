namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §8.4.</summary>
public sealed class ConsumablesTuning
{
    public required int SlotCount { get; init; }
    /// <summary>CLAUDE.md open question: GAMELOGIC only prices selling items; consumables sell the same way when true.</summary>
    public required bool CanSell { get; init; }
    public required int SellPriceDivisor { get; init; }
    /// <summary>CLAUDE.md open question: does Scan flag the mines in its area (true) or leave them hidden (false)?</summary>
    public required bool ScanFlagsMines { get; init; }
    /// <summary>CLAUDE.md open question (Items+): Survey Maps can be used in the shop / between boards (true).</summary>
    public required bool SurveyMapsUsableOffBoard { get; init; }
    /// <summary>CLAUDE.md open question (Items+): Mulligan only undoes a hit with no scoring action since (true).</summary>
    public required bool MulliganOnlyBeforeNextAction { get; init; }
}
