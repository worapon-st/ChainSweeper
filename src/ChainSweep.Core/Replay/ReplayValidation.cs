namespace ChainSweep.Core.Replay;

/// <summary>A <see cref="ReplayValidator"/> result: the verdict, a reason for people, and what the replay really scored.</summary>
public readonly record struct ReplayValidation(ReplayVerdict Verdict, string Reason, string ReplayedScore, ulong ReplayedHash)
{
    public bool IsAccepted => Verdict == ReplayVerdict.Accepted;
}
