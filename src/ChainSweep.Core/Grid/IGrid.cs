using System;

namespace ChainSweep.Core.Grid;

/// <summary>
/// Board topology over dense cell indices 0..Count-1 (ARCHITECTURE.md §4). All board logic works on indices so rect and
/// hex share every algorithm; geometry questions (distance, rows, left-to-right order) are answered here, so no system
/// outside Grid/ needs to know which shape it is on.
/// </summary>
public interface IGrid
{
    GridShape Shape { get; }

    int Count { get; }

    /// <summary>Largest neighbour count of any cell (8 rect, 6 hex).</summary>
    int MaxDegree { get; }

    /// <summary>Precomputed neighbours (CSR layout); no allocation per call.</summary>
    ReadOnlySpan<int> Neighbours(int cell);

    /// <summary>
    /// (x, y) for rect, axial (q, r) for hex — for rendering, picking and geometry. For both shapes <c>b</c> is the row,
    /// growing downwards (rect y, hex r), so "rows from the bottom" mean the same thing on either board.
    /// </summary>
    (int a, int b) Coords(int cell);

    /// <summary>Cell at the given coordinates, or null when outside the board.</summary>
    int? CellAt(int a, int b);

    bool IsEdge(int cell);

    /// <summary>Tile distance: Chebyshev on rect (radius 2 = 5×5), hex distance on hex (radius 2 = 19 hexes).</summary>
    int Distance(int a, int b);

    /// <summary>
    /// Horizontal position of the cell's centre in half-tile units (rect 2x, hex 2q + r), for left-to-right order
    /// (Sandstorm fills tiles in wind order, ARTSTYLE §9).
    /// </summary>
    int HalfColumn(int cell);

    /// <summary>The middle cell (rect (W/2, H/2), hex (0, 0)): the usual first dig for tools and tests.</summary>
    int CentreCell { get; }
}
