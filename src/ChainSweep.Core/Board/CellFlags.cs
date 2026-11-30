using System;

namespace ChainSweep.Core.Board;

/// <summary>Per-cell state bits (ARCHITECTURE.md §5). Stale is reserved for later milestones.</summary>
[Flags]
public enum CellFlags : byte
{
    None = 0,
    Mine = 1,
    Revealed = 2,
    Flagged = 4,
    /// <summary>Sandstorm: a revealed (known safe) tile whose number is hidden until it is dug again.</summary>
    Sand = 8,
    /// <summary>Flood: under water. A hidden flooded tile can't be dug; a cascade drains it.</summary>
    Flooded = 16,
    /// <summary>A dug mine (GAMELOGIC §5.4): shown, and counts as a known mine for chording.</summary>
    Defused = 32,
    /// <summary>Gold Rush: a hidden safe tile with a gold vein (paid when it opens).</summary>
    Gold = 64,
    Stale = 128,
}
