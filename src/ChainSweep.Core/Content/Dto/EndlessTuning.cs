namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §13 Endless Field (M8). Flags marked ⚑ are CLAUDE.md open questions.</summary>
public sealed class EndlessTuning
{
    /// <summary>Chunk side in tiles (16): the field is made of chunkSize × chunkSize rect chunks.</summary>
    public required int ChunkSize { get; init; }
    /// <summary>density = densityBase + densityPerChunk × chunkDistance, capped at densityMax (0.13 / 0.002 / 0.22).</summary>
    public required double DensityBase { get; init; }
    public required double DensityPerChunk { get; init; }
    public required double DensityMax { get; init; }
    /// <summary>Hearts for a field run (3).</summary>
    public required int StartingHearts { get; init; }
    /// <summary>A chunk is generated once a revealed tile is in a chunk within this many chunks of it (1).</summary>
    public required int GenerateRadius { get; init; }
    /// <summary>The frontier band: tiles on each side of a chunk border that the no-guess check reasons over (2).</summary>
    public required int FrontierBand { get; init; }
    /// <summary>
    /// How many of a chunk's four sides must pass the border no-guess check (4 = clearable from any side). After
    /// maxAttempts the layout passing the most sides is kept and counted as a generation failure.
    /// </summary>
    public required int EntrySidesRequired { get; init; }
    /// <summary>Interior layouts tried per chunk before the best one is kept (20).</summary>
    public required int MaxAttempts { get; init; }
    /// <summary>A cache chunk every cacheChunkSpacing chunks on both axes (2: one chunk in 4, GAMELOGIC "every 4th chunk").</summary>
    public required int CacheChunkSpacing { get; init; }
    /// <summary>Items offered by a cache (3; pick 1).</summary>
    public required int CacheOffers { get; init; }
    /// <summary>⚑ A cache opened by a cascade counts as found (true). False: cascades stop at it, it must be dug.</summary>
    public required bool CacheOpensOnCascade { get; init; }
    /// <summary>⚑ A cache is a pack (GAMELOGIC §8: Legendaries only from packs), so Legendaries can be offered (true).</summary>
    public required bool CacheIncludesLegendary { get; init; }
    /// <summary>⚑ Items that can't do anything in the field (hex-only, event-only, shop/interest, board-edge) are never offered.</summary>
    public required string[] CacheExcludedItems { get; init; }
    /// <summary>
    /// Fully resolved chunks farther than this many chunks from the focus (the last command's chunk) are compacted to
    /// 1 byte per tile (6, ARCHITECTURE §11).
    /// </summary>
    public required int CompactDistance { get; init; }
    /// <summary>No chunk is generated beyond this chunk distance from the start (the world edge; 1000 → 16,000 tiles).</summary>
    public required int MaxChunkDistance { get; init; }
    /// <summary>Chunks this far from opened ones are generated ahead on a worker thread when a prefetcher is attached (2).</summary>
    public required int PrefetchRadius { get; init; }
}
