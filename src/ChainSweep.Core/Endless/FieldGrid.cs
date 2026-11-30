using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Endless;

/// <summary>
/// The Endless Field as one <see cref="IGrid"/> (ARCHITECTURE §11): loaded chunks live in slots, cell index =
/// slot × chunkSize² + local index, and neighbour lists are stitched across chunk borders, so the ordinary cascade,
/// chord, scoring and solver code runs over the whole field unchanged. Coordinates are world tiles (x right, y down);
/// the start tile is (chunkSize / 2, chunkSize / 2). Cell indices stay valid while their chunk stays loaded; a
/// compacted chunk's slot is reused, so the replay log stores world tiles (<see cref="Pack"/>), never indices.
/// </summary>
public sealed class FieldGrid : IGrid, ICascadeGate
{
    /// <summary>World tiles are stored in 15 bits per axis in commands: [−16384, 16383].</summary>
    private const int PackOffset = 16384;
    private const int PackBits = 15;
    private const int Degree = 8;

    private readonly int _size;
    private readonly int _cellsPerChunk;
    private readonly Dictionary<ChunkCoord, int> _active = new();
    private int _slots;
    private int[] _neighbours = Array.Empty<int>();   // cell × 8
    private byte[] _degree = Array.Empty<byte>();
    private ChunkCoord[] _slotCoord = Array.Empty<ChunkCoord>();
    private bool[] _slotUsed = Array.Empty<bool>();
    private int[] _slotNeighbour = Array.Empty<int>(); // slot × 8 → neighbouring chunk's slot, or −1
    private int[] _rimDirs = Array.Empty<int>();       // per local cell: directions (0..7) that leave the chunk (bit mask)

    internal FieldGrid(int chunkSize, int initialSlots)
    {
        _size = chunkSize;
        _cellsPerChunk = chunkSize * chunkSize;
        _rimDirs = new int[_cellsPerChunk];
        for (int y = 0; y < _size; y++)
        {
            for (int x = 0; x < _size; x++)
            {
                int mask = 0;
                for (int d = 0; d < Degree; d++)
                {
                    int nx = x + Dx(d), ny = y + Dy(d);
                    if (nx < 0 || ny < 0 || nx >= _size || ny >= _size) mask |= 1 << d;
                }
                _rimDirs[y * _size + x] = mask;
            }
        }
        Grow(Math.Max(1, initialSlots));
    }

    public GridShape Shape => GridShape.Rect;

    /// <summary>All slot cells (loaded or vacant). Grows when more chunks are loaded at once.</summary>
    public int Count => _slots * _cellsPerChunk;

    public int MaxDegree => Degree;
    public int ChunkSize => _size;
    public int CellsPerChunk => _cellsPerChunk;
    public int SlotCapacity => _slots;

    /// <summary>World tile of the start (GAMELOGIC §4.2: it and its neighbours are mine-free).</summary>
    public (int x, int y) StartTile => (_size / 2, _size / 2);

    public ReadOnlySpan<int> Neighbours(int cell) => new(_neighbours, cell * Degree, _degree[cell]);

    /// <summary>World tile (x, y) of a loaded cell.</summary>
    public (int a, int b) Coords(int cell)
    {
        int slot = cell / _cellsPerChunk, local = cell - slot * _cellsPerChunk;
        var c = _slotCoord[slot];
        return (c.X * _size + local % _size, c.Y * _size + local / _size);
    }

    /// <summary>The loaded cell at world tile (x, y), or null when its chunk isn't loaded (not generated, or compacted).</summary>
    public int? CellAt(int a, int b)
    {
        var cc = ChunkCoord.OfTile(a, b, _size);
        if (!_active.TryGetValue(cc, out int slot)) return null;
        return slot * _cellsPerChunk + (b - cc.Y * _size) * _size + (a - cc.X * _size);
    }

    /// <summary>The field has no edge (Corner Store never applies).</summary>
    public bool IsEdge(int cell) => false;

    public int Distance(int a, int b)
    {
        var (ax, ay) = Coords(a);
        var (bx, by) = Coords(b);
        return Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));
    }

    public int HalfColumn(int cell) => 2 * Coords(cell).a;

    public int CentreCell
    {
        get
        {
            var (x, y) = StartTile;
            return CellAt(x, y) ?? 0;
        }
    }

    /// <summary>The cell belongs to a loaded chunk.</summary>
    public bool IsLoaded(int cell) => (uint)cell < (uint)Count && _slotUsed[cell / _cellsPerChunk];

    public bool IsLoaded(ChunkCoord c) => _active.ContainsKey(c);

    /// <summary>Slot of a loaded chunk, or −1.</summary>
    public int SlotOf(ChunkCoord c) => _active.TryGetValue(c, out int s) ? s : -1;

    public int SlotOfCell(int cell) => cell / _cellsPerChunk;

    public ChunkCoord ChunkOfCell(int cell) => _slotCoord[cell / _cellsPerChunk];

    public ChunkCoord ChunkOfSlot(int slot) => _slotCoord[slot];

    public bool SlotUsed(int slot) => _slotUsed[slot];

    /// <summary>All eight neighbouring chunks are loaded and stitched.</summary>
    public bool IsComplete(int slot)
    {
        for (int d = 0; d < Degree; d++)
            if (_slotNeighbour[slot * Degree + d] < 0) return false;
        return true;
    }

    /// <summary>Cascade gate: a rim 0 expands only once every chunk around its own is loaded.</summary>
    public bool CanExpand(int cell)
    {
        int slot = cell / _cellsPerChunk;
        int rim = _rimDirs[cell - slot * _cellsPerChunk];
        if (rim == 0) return true;
        for (int d = 0; d < Degree; d++)
            if ((rim & (1 << d)) != 0 && _slotNeighbour[slot * Degree + d] < 0) return false;
        return true;
    }

    /// <summary>A world tile as stored in commands (15 bits per axis, never −1).</summary>
    public static int Pack(int wx, int wy) => ((wy + PackOffset) << PackBits) | (wx + PackOffset);

    public static (int x, int y) Unpack(int packed) =>
        ((packed & ((1 << PackBits) - 1)) - PackOffset, (packed >> PackBits) - PackOffset);

    // ---- Slots (ChunkManager) --------------------------------------------------------------------------

    /// <summary>Takes a free slot for <paramref name="c"/> (growing when none is free) and records it.</summary>
    internal int Assign(ChunkCoord c, int slot)
    {
        if (slot >= _slots) Grow(Math.Max(_slots * 2, slot + 1));
        _slotUsed[slot] = true;
        _slotCoord[slot] = c;
        _active[c] = slot;
        return slot;
    }

    /// <summary>Stitches a newly loaded slot to its loaded neighbours (both sides of every border).</summary>
    internal void Link(int slot)
    {
        var c = _slotCoord[slot];
        for (int d = 0; d < Degree; d++)
        {
            int n = SlotOf(new ChunkCoord(c.X + Dx(d), c.Y + Dy(d)));
            _slotNeighbour[slot * Degree + d] = n;
            if (n >= 0) _slotNeighbour[n * Degree + Opposite(d)] = slot;
        }
        int baseCell = slot * _cellsPerChunk;
        for (int i = 0; i < _cellsPerChunk; i++) Rebuild(baseCell + i, slot, i);
        RebuildNeighbourRims(slot);
    }

    /// <summary>Unstitches a slot (its chunk was compacted) and frees it.</summary>
    internal void Release(int slot)
    {
        var c = _slotCoord[slot];
        _active.Remove(c);
        _slotUsed[slot] = false;
        for (int d = 0; d < Degree; d++)
        {
            int n = _slotNeighbour[slot * Degree + d];
            _slotNeighbour[slot * Degree + d] = -1;
            if (n >= 0) _slotNeighbour[n * Degree + Opposite(d)] = -1;
        }
        RebuildNeighbourRims(slot, c);
        int baseCell = slot * _cellsPerChunk;
        Array.Clear(_degree, baseCell, _cellsPerChunk);
    }

    private void RebuildNeighbourRims(int slot) => RebuildNeighbourRims(slot, _slotCoord[slot]);

    private void RebuildNeighbourRims(int slot, ChunkCoord c)
    {
        for (int d = 0; d < Degree; d++)
        {
            int n = SlotOf(new ChunkCoord(c.X + Dx(d), c.Y + Dy(d)));
            if (n < 0 || n == slot) continue;
            int baseCell = n * _cellsPerChunk;
            for (int i = 0; i < _cellsPerChunk; i++)
                if (_rimDirs[i] != 0) Rebuild(baseCell + i, n, i);
        }
    }

    private void Rebuild(int cell, int slot, int local)
    {
        int lx = local % _size, ly = local / _size;
        int k = 0;
        int o = cell * Degree;
        // Same order as RectGrid (dy outer, dx inner) so the field and a rect board walk neighbours alike.
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = lx + dx, ny = ly + dy;
                int s = slot;
                int cx = 0, cy = 0;
                if (nx < 0) { cx = -1; nx += _size; }
                else if (nx >= _size) { cx = 1; nx -= _size; }
                if (ny < 0) { cy = -1; ny += _size; }
                else if (ny >= _size) { cy = 1; ny -= _size; }
                if (cx != 0 || cy != 0)
                {
                    s = _slotNeighbour[slot * Degree + Dir(cx, cy)];
                    if (s < 0) continue;
                }
                _neighbours[o + k++] = s * _cellsPerChunk + ny * _size + nx;
            }
        }
        _degree[cell] = (byte)k;
    }

    private void Grow(int slots)
    {
        int cells = slots * _cellsPerChunk;
        Array.Resize(ref _neighbours, cells * Degree);
        Array.Resize(ref _degree, cells);
        Array.Resize(ref _slotCoord, slots);
        Array.Resize(ref _slotUsed, slots);
        int old = _slotNeighbour.Length;
        Array.Resize(ref _slotNeighbour, slots * Degree);
        Array.Fill(_slotNeighbour, -1, old, slots * Degree - old);
        _slots = slots;
    }

    // Directions 0..7: (−1,−1) (0,−1) (1,−1) (−1,0) (1,0) (−1,1) (0,1) (1,1).
    private static int Dx(int d) => d switch { 0 or 3 or 5 => -1, 1 or 6 => 0, _ => 1 };
    private static int Dy(int d) => d switch { 0 or 1 or 2 => -1, 3 or 4 => 0, _ => 1 };
    private static int Dir(int dx, int dy) => dy switch { -1 => dx + 1, 0 => dx < 0 ? 3 : 4, _ => dx + 6 };
    private static int Opposite(int d) => 7 - d;
}
