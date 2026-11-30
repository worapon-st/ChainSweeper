using System;

namespace ChainSweep.Core.Endless;

/// <summary>A chunk's position in the Endless Field (GAMELOGIC §13). Chunk (0, 0) holds the start tile.</summary>
public readonly record struct ChunkCoord(int X, int Y)
{
    /// <summary>Chebyshev distance from the start chunk: the "chunkDistance" of the density rule.</summary>
    public int Distance => Math.Max(Math.Abs(X), Math.Abs(Y));

    public int DistanceTo(ChunkCoord o) => Math.Max(Math.Abs(X - o.X), Math.Abs(Y - o.Y));

    /// <summary>The chunk holding world tile (wx, wy) (floor division, so negative tiles work).</summary>
    public static ChunkCoord OfTile(int wx, int wy, int chunkSize) => new(FloorDiv(wx, chunkSize), FloorDiv(wy, chunkSize));

    internal static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

    public override string ToString() => "(" + X + ", " + Y + ")";
}
