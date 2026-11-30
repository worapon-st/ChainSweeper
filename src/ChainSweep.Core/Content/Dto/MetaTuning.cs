namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §11.2, §12, §14 (M7): kits, stakes, the Gentle seed offer and the profile.</summary>
public sealed class MetaTuning
{
    /// <summary>Kits and stakes never start a run with fewer hearts than this (Speed Kit 2 + Red −1 = 1).</summary>
    public required int MinStartingHearts { get; init; }
    /// <summary>GAMELOGIC §11.2 Gentle seed: combo window +2 s for the one offered run.</summary>
    public required double GentleComboWindowMs { get; init; }
    /// <summary>GAMELOGIC §11.2: offered after this many losses in a row ...</summary>
    public required int GentleLossStreak { get; init; }
    /// <summary>... each ending in Ante 1–2 (this is the highest ante that counts).</summary>
    public required int GentleMaxAnte { get; init; }
    /// <summary>CLAUDE.md open question: does an abandoned run count as a loss for the streak? Current: no (streak unchanged).</summary>
    public required bool GentleAbandonCountsAsLoss { get; init; }
    /// <summary>CLAUDE.md open question: can a Gentle run unlock kits and stakes? Current: yes.</summary>
    public required bool GentleRunsCountForUnlocks { get; init; }
    /// <summary>CLAUDE.md open question: stake n unlocks per kit (Balatro) or for every kit. Current: for every kit.</summary>
    public required bool StakeUnlocksPerKit { get; init; }
    /// <summary>GAMELOGIC §14 "typed seeds are unscored": they unlock nothing and don't touch the Gentle streak (⚑).</summary>
    public required bool SeededRunsCountForUnlocks { get; init; }
    /// <summary>CLAUDE.md open question: a kit's forced event also replaces a boss's own event. Current: no (only eventless bosses get it).</summary>
    public required bool KitEventReplacesBossEvent { get; init; }
    /// <summary>CLAUDE.md open question: Orange's "Re-roll Weather costs $8" is the final price (Purple's +$1 not added). Current: yes.</summary>
    public required bool StakePriceOverrideIsFinal { get; init; }
    /// <summary>CLAUDE.md open question: Purple's "shop prices +$1" also raises rerolls. Current: no.</summary>
    public required bool StakeSurchargeOnRerolls { get; init; }
    /// <summary>Run history keeps this many most recent runs.</summary>
    public required int HistoryMax { get; init; }
}
