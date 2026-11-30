namespace ChainSweep.Core;

/// <summary>Why the combo broke (GAMELOGIC §7).</summary>
public enum ComboBreakReason : byte
{
    None,
    Timeout,
    MineHit,
    DeadClick,
    /// <summary>A Glass charm shattered (GAMELOGIC §8.8).</summary>
    GlassShattered,
}
