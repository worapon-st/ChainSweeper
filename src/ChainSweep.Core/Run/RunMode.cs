namespace ChainSweep.Core.Run;

/// <summary>What a save holds: a run of antes (GAMELOGIC §5) or an Endless Field run (GAMELOGIC §13, M8).</summary>
public enum RunMode : byte
{
    Run,
    Field,
}
