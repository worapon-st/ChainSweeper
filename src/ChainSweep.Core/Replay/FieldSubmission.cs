namespace ChainSweep.Core.Replay;

/// <summary>
/// One Endless Field leaderboard entry as a client sends it (ARCHITECTURE §14): what it claims (score, end hash, Core
/// build) and the replay that has to prove it. <see cref="ReplayValidator"/> re-simulates the replay and accepts the
/// entry only if every claim matches. Plain settable properties so it serialises as JSON.
/// </summary>
public sealed class FieldSubmission
{
    /// <summary><see cref="CoreInfo.BuildId"/> of the build that played the field.</summary>
    public string CoreVersion { get; set; } = "";
    public ulong Seed { get; set; }
    public string Player { get; set; } = "";
    /// <summary>Supplied by the caller (Core reads no clock); not validated.</summary>
    public string Date { get; set; } = "";
    /// <summary>Final run score, exact (<c>BigScore.ToString()</c>).</summary>
    public string Score { get; set; } = "";
    /// <summary><see cref="BoardSession.FieldEndHash"/>: the state hash when the field ended.</summary>
    public ulong StateHash { get; set; }
    public int MaxCombo { get; set; }
    public int Distance { get; set; }
    public int Tiles { get; set; }
    public int Chunks { get; set; }
    public BoardEndReason EndReason { get; set; }
    /// <summary>The command log, <see cref="ReplayCodec.ToText"/>.</summary>
    public string Replay { get; set; } = "";
}
