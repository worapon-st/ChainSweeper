namespace ChainSweep.Core.Scoring;

/// <summary>
/// A ledger row: the op plus running chips/mult after it (drives the Tab breakdown and item jiggle order).
/// <see cref="Slot"/> is the item slot that produced the row, or -1 for base rows (tiles, chord, combo, consumables).
/// </summary>
public readonly record struct LedgerEntry(ScoreOp Op, double ChipsAfter, double MultAfter, int Slot = -1);
