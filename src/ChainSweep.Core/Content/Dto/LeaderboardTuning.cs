namespace ChainSweep.Core.Content.Dto;

/// <summary>ARCHITECTURE §14 leaderboard limits (M8): how big a submitted replay may be, and how many entries a board keeps.</summary>
public sealed class LeaderboardTuning
{
    /// <summary>Entries kept per leaderboard, best score first (100).</summary>
    public required int MaxEntries { get; init; }
    /// <summary>A replay with more commands than this is rejected unread (2,000,000).</summary>
    public required int MaxReplayCommands { get; init; }
    /// <summary>A replay that inflates to more bytes than this is rejected (64 MB).</summary>
    public required int MaxReplayBytes { get; init; }
}
