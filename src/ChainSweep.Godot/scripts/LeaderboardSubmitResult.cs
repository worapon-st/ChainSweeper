using ChainSweep.Core.Replay;

namespace ChainSweep.Godot.Scripts;

/// <summary>What a leaderboard did with a submission: the validator's verdict and, if accepted, the entry's rank (1 = best; 0 if it fell off the list).</summary>
public readonly record struct LeaderboardSubmitResult(ReplayVerdict Verdict, string Reason, int Rank)
{
    public bool Accepted => Verdict == ReplayVerdict.Accepted;
}
