using System.Collections.Generic;
using System.Threading.Tasks;
using ChainSweep.Core.Replay;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Endless Field leaderboard (ARCHITECTURE §14, M8). Async so a server client can take its place later; the only
/// implementation now is <see cref="LocalLeaderboardClient"/> (a file, no network). Every implementation must run the
/// entry through Core's <see cref="ReplayValidator"/> before accepting it.
/// </summary>
public interface ILeaderboardClient
{
    Task<LeaderboardSubmitResult> SubmitAsync(FieldSubmission entry);

    /// <summary>The best <paramref name="count"/> accepted entries, best first.</summary>
    Task<IReadOnlyList<FieldSubmission>> TopAsync(int count);
}
