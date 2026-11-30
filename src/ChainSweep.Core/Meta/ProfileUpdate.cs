using System.Collections.Generic;

namespace ChainSweep.Core.Meta;

/// <summary>What a <see cref="ProfileRules"/> call changed, for the "NEW" toasts and the run-end screen.</summary>
public sealed class ProfileUpdate
{
    public List<Discovery> Discovered { get; } = new();
    public List<string> UnlockedKits { get; } = new();
    public List<StakeUnlock> UnlockedStakes { get; } = new();
    /// <summary>RecordRunEnd: the entry added to the history.</summary>
    public RunHistoryEntry? Entry { get; internal set; }
    /// <summary>RecordRunEnd: the Gentle seed is now offered for the next run (GAMELOGIC §11.2).</summary>
    public bool GentleOffered { get; internal set; }

    public bool HasNews => Discovered.Count > 0 || UnlockedKits.Count > 0 || UnlockedStakes.Count > 0;
}
