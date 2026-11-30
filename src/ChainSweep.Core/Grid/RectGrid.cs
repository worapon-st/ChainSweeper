using System;

namespace ChainSweep.Core.Grid;

/// <summary>
/// Rectangular grid, 8-neighbourhood (GAMELOGIC §4.1). Cell index = y * Width + x.
/// Neighbours are precomputed once into a flat CSR array.
/// </summary>
public sealed class RectGrid : IGrid
{
    private readonly int[] _offsets;   // Count + 1 entries
    private readonly int[] _neighbours;

    public RectGrid(int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        Width = width;
        Height = height;
        Count = width * height;

        _offsets = new int[Count + 1];
        var scratch = new int[Count * 8];
        int n = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                _offsets[y * width + x] = n;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                        scratch[n++] = ny * width + nx;
                    }
                }
            }
        }
        _offsets[Count] = n;
        _neighbours = new int[n];
        Array.Copy(scratch, _neighbours, n);
    }

    public int Width { get; }
    public int Height { get; }
    public int Count { get; }
    public int MaxDegree => 8;

    public ReadOnlySpan<int> Neighbours(int cell)
    {
        int start = _offsets[cell];
        return new ReadOnlySpan<int>(_neighbours, start, _offsets[cell + 1] - start);
    }

    public (int a, int b) Coords(int cell) => (cell % Width, cell / Width);

    public int? CellAt(int a, int b)
    {
        if (a < 0 || b < 0 || a >= Width || b >= Height) return null;
        return b * Width + a;
    }

    public bool IsEdge(int cell)
    {
        int x = cell % Width, y = cell / Width;
        return x == 0 || y == 0 || x == Width - 1 || y == Height - 1;
    }

    public GridShape Shape => GridShape.Rect;

    /// <summary>Chebyshev distance (GAMELOGIC §10.2: Fog radius 2 is the 5×5 square).</summary>
    public int Distance(int a, int b)
    {
        int dx = a % Width - b % Width, dy = a / Width - b / Width;
        return Math.Max(Math.Abs(dx), Math.Abs(dy));
    }

    public int HalfColumn(int cell) => 2 * (cell % Width);

    public int CentreCell => (Height / 2) * Width + Width / 2;
}
