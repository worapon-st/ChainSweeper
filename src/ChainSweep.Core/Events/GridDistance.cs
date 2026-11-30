using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Events;

/// <summary>
/// Tile distance for event radii (Fog radius, cursor safety), from the grid itself: Chebyshev on rect (radius 2 is the
/// 5×5 square), hex distance on hex (radius 2 is 19 hexes, GAMELOGIC §10.2).
/// </summary>
internal static class GridDistance
{
    /// <summary>True when <paramref name="cell"/> is within <paramref name="radius"/> of the cursor (never true without a cursor).</summary>
    public static bool NearCursor(IGrid grid, int cursor, int cell, int radius) =>
        cursor >= 0 && grid.Distance(cursor, cell) <= radius;
}
