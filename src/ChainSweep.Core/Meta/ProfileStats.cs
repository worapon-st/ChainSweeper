namespace ChainSweep.Core.Meta;

/// <summary>Totals and bests across runs. Ante and combo bests drive kit unlocks (typed-seed runs don't count).</summary>
public sealed class ProfileStats
{
    public int Runs { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Abandons { get; set; }
    public int GentleRuns { get; set; }
    /// <summary>Highest ante whose board was started.</summary>
    public int BestAnte { get; set; }
    public int BestCombo { get; set; }
    /// <summary>Best run total (BigScore text).</summary>
    public string BestScore { get; set; } = "0";
}
