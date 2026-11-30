namespace ChainSweep.Core;

/// <summary>Why a board ended (GAMELOGIC §4.3).</summary>
public enum BoardEndReason : byte
{
    None,
    FullClear,
    OutOfHearts,
    /// <summary>The player cashed out after reaching the target (GAMELOGIC §5.2).</summary>
    CashOut,
    /// <summary>Endless Field (M8): the player ended the field.</summary>
    Retired,
}
