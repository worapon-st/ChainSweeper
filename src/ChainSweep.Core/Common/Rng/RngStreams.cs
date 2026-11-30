namespace ChainSweep.Core.Common.Rng;

/// <summary>
/// Named RNG streams (ARCHITECTURE.md §13). Each stream is seeded from Hash64(runSeed, name[, extra])
/// so consuming numbers from one stream never shifts another.
/// </summary>
public static class RngStreams
{
    public const string Board = "board";
    public const string Events = "events";
    public const string Shop = "shop";
    public const string Packs = "packs";
    public const string Loot = "loot";
    public const string Endless = "endless";
    public const string Cosmetic = "cosmetic";
    /// <summary>Which Boss Field each ante gets: Hash64(runSeed, "bosses", ante).</summary>
    public const string Bosses = "bosses";
    /// <summary>Whether a Small/Big Field is hex (M6): Hash64(runSeed, "shape", ante, boardIndex). Its own stream, so it never shifts board generation.</summary>
    public const string Shape = "shape";
    /// <summary>Gambler's Coin flips (GAMELOGIC §8.6): Hash64(runSeed, "coin", ante, boardIndex), so they never shift loot.</summary>
    public const string Coin = "coin";

    public static Pcg32 Create(ulong runSeed, string stream, long a = 0, long b = 0)
    {
        ulong seed = Hash64.Combine(runSeed, stream, a, b);
        ulong seq = Hash64.Combine(seed, stream, b, a);
        return new Pcg32(seed, seq);
    }

    /// <summary>Generator stream for one board: Hash64(runSeed, "board", ante, boardIndex).</summary>
    public static Pcg32 ForBoard(ulong runSeed, int ante, int boardIndex) => Create(runSeed, Board, ante, boardIndex);
}
