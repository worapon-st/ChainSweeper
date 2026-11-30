namespace ChainSweep.Core.Items;

/// <summary>
/// Closed set of op value expressions (ARCHITECTURE.md §8). Every per-expression evaluates
/// Base + floor(min(count, Cap) / Every) × Amount; tile counts can be filtered by number (MinNumber..MaxNumber, parity).
/// </summary>
public enum OpValueKind : byte
{
    Constant,
    /// <summary>count = combo after this action.</summary>
    PerCombo,
    /// <summary>count = direct tiles whose number passes the filter.</summary>
    PerDirectTile,
    /// <summary>count = cascade tiles whose number passes the filter.</summary>
    PerCascadeTile,
    /// <summary>count = flags currently on mines.</summary>
    PerCorrectFlag,
    /// <summary>count = the chord bonus chips this action got (0 unless it is a chord).</summary>
    PerChordBonus,
    /// <summary>count = direct + cascade tiles whose number passes the filter.</summary>
    PerRevealedTile,
    /// <summary>count = tile distance from the previous scoring action's tile (0 on the first).</summary>
    PerClickDistance,
    /// <summary>count = flags next to the action's tile.</summary>
    PerFlagAroundTarget,
    /// <summary>count = flags on the board.</summary>
    PerFlag,
    /// <summary>count = ms that were left on the combo bar when the action came.</summary>
    PerComboMsLeft,
    /// <summary>count = hearts lost this run.</summary>
    PerHeartLost,
    /// <summary>count = empty item slots.</summary>
    PerEmptySlot,
    /// <summary>count = the item's run counter (saved with the slot: Fossil, Pickaxe Collection…).</summary>
    PerSlotCounter,
    /// <summary>count = the item's per-board counter (Hot Potato).</summary>
    PerBoardCounter,
    /// <summary>count = base chips of the revealed tiles exactly at the Fog radius from the action's tile (Night Vision).</summary>
    PerFogEdgeChips,
}
