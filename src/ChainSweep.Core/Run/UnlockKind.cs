namespace ChainSweep.Core.Run;

/// <summary>What unlocks a kit (kits.json "unlock.type"). A closed set; see CLAUDE.md open questions.</summary>
public enum UnlockKind : byte
{
    Always,
    /// <summary>Start a board of Ante n in some run.</summary>
    ReachAnte,
    /// <summary>Reach a combo of n in some run.</summary>
    ReachCombo,
    /// <summary>Cash out a given boss's Boss Field.</summary>
    BeatBoss,
    /// <summary>Beat the Ante-8 boss once.</summary>
    WinRun,
}
