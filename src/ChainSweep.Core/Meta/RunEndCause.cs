namespace ChainSweep.Core.Meta;

/// <summary>What ended the run (GAMELOGIC §5.3), or that the player stopped it.</summary>
public enum RunEndCause : byte
{
    OutOfHearts,
    /// <summary>A board was fully cleared below its target.</summary>
    BelowTarget,
    /// <summary>A new run replaced it before it ended.</summary>
    Abandoned,
    /// <summary>Stopped after the win (END RUN, or a new run during Endless).</summary>
    Retired,
}
