using System;

namespace ChainSweep.Core.Grid;

/// <summary>
/// Hexagon-shaped board of radius R made of pointy-top hexes (GAMELOGIC §4.1): every axial (q, r) with
/// max(|q|, |r|, |q + r|) ≤ R, so <c>3R² + 3R + 1</c> cells. Cells are numbered row by row from the top
/// (r = −R … R), left to right within a row. Neighbours (6 inside, 3 or 4 on the rim) are precomputed once into a flat
/// CSR array, like <see cref="RectGrid"/>.
/// </summary>
public sealed class HexGrid : IGrid
{
    // GAMELOGIC §4.1 axial neighbour directions (dq, dr).
    private static readonly int[] DirQ = { 1, -1, 0, 0, 1, -1 };
    private static readonly int[] DirR = { 0, 0, 1, -1, -1, 1 };

    private readonly int[] _offsets;    // Count + 1 entries
    private readonly int[] _neighbours;
    private readonly int[] _q;
    private readonly int[] _r;
    private readonly int[] _rowStart;   // first cell index of row r (index r + R)

    public HexGrid(int radius)
    {
        if (radius < 0) throw new ArgumentOutOfRangeException(nameof(radius));
        Radius = radius;
        Count = 3 * radius * radius + 3 * radius + 1;
        _q = new int[Count];
        _r = new int[Count];
        _rowStart = new int[2 * radius + 1];

        int i = 0;
        for (int r = -radius; r <= radius; r++)
        {
            _rowStart[r + radius] = i;
            for (int q = QMin(r); q <= QMax(r); q++)
            {
                _q[i] = q;
                _r[i] = r;
                i++;
            }
        }

        _offsets = new int[Count + 1];
        var scratch = new int[Count * DirQ.Length];
        int n = 0;
        for (int c = 0; c < Count; c++)
        {
            _offsets[c] = n;
            for (int d = 0; d < DirQ.Length; d++)
            {
                int? nb = CellAt(_q[c] + DirQ[d], _r[c] + DirR[d]);
                if (nb is { } v) scratch[n++] = v;
            }
        }
        _offsets[Count] = n;
        _neighbours = new int[n];
        Array.Copy(scratch, _neighbours, n);
        CentreCell = CellAt(0, 0)!.Value;
    }

    public int Radius { get; }
    public GridShape Shape => GridShape.Hex;
    public int Count { get; }
    public int MaxDegree => 6;
    public int CentreCell { get; }

    /// <summary>Hexes in a hex of radius R (GAMELOGIC §4.1: R = 5 → 91).</summary>
    public static int CellCount(int radius) => 3 * radius * radius + 3 * radius + 1;

    private int QMin(int r) => Math.Max(-Radius, -r - Radius);
    private int QMax(int r) => Math.Min(Radius, -r + Radius);

    public ReadOnlySpan<int> Neighbours(int cell)
    {
        int start = _offsets[cell];
        return new ReadOnlySpan<int>(_neighbours, start, _offsets[cell + 1] - start);
    }

    public (int a, int b) Coords(int cell) => (_q[cell], _r[cell]);

    public int? CellAt(int a, int b)
    {
        int q = a, r = b;
        if (r < -Radius || r > Radius) return null;
        int lo = QMin(r);
        if (q < lo || q > QMax(r)) return null;
        return _rowStart[r + Radius] + (q - lo);
    }

    /// <summary>The outer ring: hex distance R from the centre.</summary>
    public bool IsEdge(int cell) => Ring(cell) == Radius;

    /// <summary>Hex distance from the centre (0 = centre, R = rim).</summary>
    public int Ring(int cell) => AxialDistance(_q[cell], _r[cell]);

    /// <summary>Axial hex distance (|dq| + |dr| + |dq + dr|) / 2.</summary>
    public int Distance(int a, int b) => AxialDistance(_q[a] - _q[b], _r[a] - _r[b]);

    private static int AxialDistance(int dq, int dr) => (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;

    /// <summary>Pointy-top layout: x = w × (q + r/2), so the centre sits at 2q + r half-tiles.</summary>
    public int HalfColumn(int cell) => 2 * _q[cell] + _r[cell];
}
