namespace ChainSweep.Core.Endless;

/// <summary>
/// One generated chunk of the Endless Field (ARCHITECTURE §11): loaded in a slot of the <see cref="FieldGrid"/>, or
/// compacted to one byte per tile once it is far from the focus. Owned by the
/// <see cref="ChunkManager"/>; read-only to Presentation.
/// </summary>
public sealed class Chunk
{
    internal Chunk(ChunkLayout layout, int order)
    {
        Coord = layout.Coord;
        Order = order;
        CacheCell = layout.CacheCell;
        CacheRolls = layout.CacheRolls;
        Density = layout.Density;
        MineCount = layout.MineCount;
        Attempts = layout.Attempts;
        SidesPassed = layout.SidesPassed;
        Failed = layout.Failed;
        Slot = -1;
    }

    public ChunkCoord Coord { get; }

    /// <summary>Creation order (0 = first chunk generated).</summary>
    public int Order { get; }

    /// <summary>The slot it is loaded in, or −1 while compacted.</summary>
    public int Slot { get; internal set; }

    public bool IsCompacted => Packed is not null;

    /// <summary>
    /// Compacted tiles, one byte each: number in bits 0–3, then Mine, Revealed, Flagged, Defused (bits 4–7).
    /// Null while loaded.
    /// </summary>
    internal byte[]? Packed { get; set; }

    /// <summary>While compacted: the cache tile is still there (the packed byte has no bit for it).</summary>
    internal bool PackedCache { get; set; }

    /// <summary>Local index of the cache tile (GAMELOGIC §13), or −1.</summary>
    public int CacheCell { get; }
    internal uint[] CacheRolls { get; }

    /// <summary>A tile of this chunk has been opened (its neighbours are then generated).</summary>
    public bool Opened { get; internal set; }

    /// <summary>Command stamp of the last command that opened a tile here (a chunk touched this command isn't compacted).</summary>
    internal int TouchStamp { get; set; }

    public double Density { get; }
    public int MineCount { get; }
    public int Attempts { get; }
    public int SidesPassed { get; }

    /// <summary>The border no-guess check was not fully met (see <see cref="ChunkGenerator"/>); counted in the stats.</summary>
    public bool Failed { get; }
}
