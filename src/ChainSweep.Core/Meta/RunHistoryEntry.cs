namespace ChainSweep.Core.Meta;

/// <summary>One finished run (GAMELOGIC §14 run history: seed, kit, stake, final ante, best action with its breakdown, max combo).</summary>
public sealed class RunHistoryEntry
{
    /// <summary>When the run ended, as text the caller supplied (Core never reads the clock), e.g. ISO 8601.</summary>
    public string Date { get; set; } = "";
    public ulong Seed { get; set; }
    /// <summary>The seed was typed in: an unscored run (GAMELOGIC §14).</summary>
    public bool Seeded { get; set; }
    public string Kit { get; set; } = "";
    public string Stake { get; set; } = "";
    /// <summary>The offered Gentle run: shown with a leaf icon (GAMELOGIC §11.2).</summary>
    public bool Gentle { get; set; }
    public RunResult Result { get; set; }
    public RunEndCause Cause { get; set; }
    public int Ante { get; set; }
    /// <summary>0 Small, 1 Big, 2 Boss: the board the run ended on.</summary>
    public int BoardInAnte { get; set; }
    public int BoardsWon { get; set; }
    /// <summary>Run total (BigScore text).</summary>
    public string Score { get; set; } = "0";
    public string BestAction { get; set; } = "0";
    public double BestActionChips { get; set; }
    public double BestActionMult { get; set; }
    public int MaxCombo { get; set; }
}
