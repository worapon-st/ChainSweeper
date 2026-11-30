namespace ChainSweep.Core.Endless;

/// <summary>
/// One generated chunk (ARCHITECTURE §11): a pure function of (run seed, chunk coordinates), so the field is the same
/// for a seed whatever order it is explored in, and on whatever thread it was generated. Immutable once built.
/// </summary>
public sealed class ChunkLayout
{
    internal ChunkLayout(ChunkCoord coord, bool[] mines, byte[] numbers, int cacheCell, uint[] cacheRolls, double density,
        int mineCount, int attempts, int sidesPassed, bool failed)
    {
        Coord = coord;
        Mines = mines;
        Numbers = numbers;
        CacheCell = cacheCell;
        CacheRolls = cacheRolls;
        Density = density;
        MineCount = mineCount;
        Attempts = attempts;
        SidesPassed = sidesPassed;
        Failed = failed;
    }

    public ChunkCoord Coord { get; }
    /// <summary>Per local cell (y × size + x).</summary>
    internal bool[] Mines { get; }
    /// <summary>Final neighbour mine counts, including the neighbouring chunks' mines (their frames are pure too).</summary>
    internal byte[] Numbers { get; }
    /// <summary>Local index of the cache tile, or −1 (GAMELOGIC §13: every 4th chunk).</summary>
    public int CacheCell { get; }
    /// <summary>Random draws for the cache's offer (two per card, from the <c>packs</c> stream of this chunk).</summary>
    internal uint[] CacheRolls { get; }
    public double Density { get; }
    public int MineCount { get; }
    /// <summary>Interior layouts tried.</summary>
    public int Attempts { get; }
    /// <summary>Sides (of 4) from which the chunk is clearable by logic given the neighbour's frontier band.</summary>
    public int SidesPassed { get; }
    /// <summary>No layout met endless.entrySidesRequired (or the start check) within maxAttempts; the best one was kept.</summary>
    public bool Failed { get; }
}
