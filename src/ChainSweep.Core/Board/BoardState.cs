using System;
using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Board;

/// <summary>
/// Struct-of-arrays board state (ARCHITECTURE.md §5). Read-only to Presentation: all mutators are internal
/// (CLAUDE.md hard rule 7).
/// </summary>
public sealed class BoardState
{
    private CellFlags[] _flags;   // grows with an Endless Field (GrowTo); fixed on a normal board
    private byte[] _number;

    public BoardState(IGrid grid)
    {
        Grid = grid;
        _flags = new CellFlags[grid.Count];
        _number = new byte[grid.Count];
        SafeHiddenCount = grid.Count;
    }

    public IGrid Grid { get; }
    public int Count => Grid.Count;

    /// <summary>False until the first dig places the mines (GAMELOGIC §4.2).</summary>
    public bool IsGenerated { get; internal set; }

    public int MinesTotal { get; internal set; }

    /// <summary>Safe cells not yet revealed; Full Clear when this reaches 0.</summary>
    public int SafeHiddenCount { get; internal set; }

    public int FlagCount { get; internal set; }

    /// <summary>Flags that sit on a mine (Defuser's Calm, GAMELOGIC §8.2). Kept incrementally: O(1) to read.</summary>
    public int CorrectFlagCount { get; private set; }

    /// <summary>Incremented on every change; cache key for solver/probability/rendering.</summary>
    public int Version { get; internal set; }

    public ReadOnlySpan<CellFlags> Flags => _flags;

    public CellFlags FlagsAt(int cell) => _flags[cell];

    /// <summary>Neighbour mine count (meaningful for revealed safe cells).</summary>
    public int NumberAt(int cell) => _number[cell];

    public bool IsRevealed(int cell) => (_flags[cell] & CellFlags.Revealed) != 0;
    public bool IsFlagged(int cell) => (_flags[cell] & CellFlags.Flagged) != 0;
    public bool IsDefused(int cell) => (_flags[cell] & CellFlags.Defused) != 0;
    public bool IsHidden(int cell) => (_flags[cell] & CellFlags.Revealed) == 0;

    /// <summary>True if the cell is a mine. Presentation should only use this for revealed/defused cells or game-over views.</summary>
    public bool IsMine(int cell) => (_flags[cell] & CellFlags.Mine) != 0;

    /// <summary>Flags plus defused mines around the cell (both count as known mines for chording, GAMELOGIC §5.4).</summary>
    public int KnownMinesAround(int cell)
    {
        int k = 0;
        foreach (int n in Grid.Neighbours(cell))
        {
            if ((_flags[n] & (CellFlags.Flagged | CellFlags.Defused)) != 0) k++;
        }
        return k;
    }

    internal void SetFlag(int cell, CellFlags f)
    {
        _flags[cell] |= f;
        Version++;
    }

    internal void ClearFlag(int cell, CellFlags f)
    {
        _flags[cell] &= ~f;
        Version++;
    }

    /// <summary>Player flag on a hidden cell (keeps FlagCount and CorrectFlagCount in step).</summary>
    internal void AddFlag(int cell)
    {
        _flags[cell] |= CellFlags.Flagged;
        FlagCount++;
        if ((_flags[cell] & CellFlags.Mine) != 0) CorrectFlagCount++;
        Version++;
    }

    internal void RemoveFlag(int cell)
    {
        _flags[cell] &= ~CellFlags.Flagged;
        FlagCount--;
        if ((_flags[cell] & CellFlags.Mine) != 0) CorrectFlagCount--;
        Version++;
    }

    /// <summary>Reveals a hidden safe cell. An opened tile is never under water (GAMELOGIC §10.2 Flood: the cascade drains it).</summary>
    internal void RevealSafe(int cell)
    {
        _flags[cell] = (_flags[cell] & ~CellFlags.Flooded) | CellFlags.Revealed;
        SafeHiddenCount--;
        Version++;
    }

    /// <summary>A dug mine becomes visible and defused (GAMELOGIC §5.4).</summary>
    internal void Defuse(int cell)
    {
        if ((_flags[cell] & CellFlags.Flagged) != 0)
        {
            FlagCount--;
            CorrectFlagCount--; // a defused cell is always a mine
        }
        _flags[cell] = (_flags[cell] & ~CellFlags.Flagged) | CellFlags.Revealed | CellFlags.Defused;
        Version++;
    }

    /// <summary>GAMELOGIC §8.9 Mulligan: a defused mine goes back to a hidden, unflagged mine.</summary>
    internal void Undefuse(int cell)
    {
        _flags[cell] &= ~(CellFlags.Revealed | CellFlags.Defused);
        Version++;
    }

    /// <summary>
    /// Aftershock (GAMELOGIC §10.2): the mine at <paramref name="from"/> moves to the hidden safe cell <paramref name="to"/>.
    /// Numbers update incrementally: only the two cells' neighbours change (ARCHITECTURE §5, ≤ 16 updates). Neither cell
    /// may be flagged or revealed (the caller checks), so the flag counts and SafeHiddenCount stay the same.
    /// </summary>
    internal void MoveMine(int from, int to)
    {
        // A flag stays where the player put it: it becomes wrong on `from` and right on `to`.
        if ((_flags[from] & CellFlags.Flagged) != 0) CorrectFlagCount--;
        if ((_flags[to] & CellFlags.Flagged) != 0) CorrectFlagCount++;
        _flags[from] &= ~CellFlags.Mine;
        _flags[to] |= CellFlags.Mine;
        foreach (int n in Grid.Neighbours(from)) _number[n]--;
        foreach (int n in Grid.Neighbours(to)) _number[n]++;
        Version++;
    }

    /// <summary>Clears all cells (keeps the grid) for regeneration.</summary>
    internal void ResetCells()
    {
        Array.Clear(_flags);
        Array.Clear(_number);
        IsGenerated = false;
        MinesTotal = 0;
        SafeHiddenCount = Count;
        FlagCount = 0;
        CorrectFlagCount = 0;
        Version++;
    }

    /// <summary>Removes mines and numbers but keeps player flags (used between generation attempts).</summary>
    internal void ClearMines()
    {
        for (int i = 0; i < _flags.Length; i++) _flags[i] &= ~CellFlags.Mine;
        Array.Clear(_number);
        MinesTotal = 0;
    }

    internal void PlaceMine(int cell)
    {
        _flags[cell] |= CellFlags.Mine;
        MinesTotal++;
    }

    /// <summary>One pass over the mines to fill the cached numbers (ARCHITECTURE.md §10.1).</summary>
    internal void ComputeNumbers()
    {
        Array.Clear(_number);
        for (int c = 0; c < _flags.Length; c++)
        {
            if ((_flags[c] & CellFlags.Mine) == 0) continue;
            foreach (int n in Grid.Neighbours(c)) _number[n]++;
        }
        SafeHiddenCount = 0;
        CorrectFlagCount = 0; // flags placed before the first dig are judged once the mines exist
        for (int c = 0; c < _flags.Length; c++)
        {
            CellFlags f = _flags[c];
            if ((f & (CellFlags.Mine | CellFlags.Revealed)) == 0) SafeHiddenCount++;
            if ((f & (CellFlags.Mine | CellFlags.Flagged)) == (CellFlags.Mine | CellFlags.Flagged)) CorrectFlagCount++;
        }
    }

    // ---- Endless Field (M8): the board is a window of chunk slots over the FieldGrid -----------------------------

    /// <summary>
    /// An empty field board: every cell is a vacant slot cell (marked Revealed so no rule ever treats it as a hidden
    /// tile; nothing links to it). Chunks are loaded into slots by the ChunkManager.
    /// </summary>
    internal static BoardState ForField(IGrid grid)
    {
        var b = new BoardState(grid);
        Array.Fill(b._flags, CellFlags.Revealed);
        b.SafeHiddenCount = 0;
        b.IsGenerated = true;
        return b;
    }

    /// <summary>The grid grew (more chunk slots): new cells start vacant. Allocates, at chunk creation only.</summary>
    internal void GrowTo(int count)
    {
        int old = _flags.Length;
        if (count <= old) return;
        Array.Resize(ref _flags, count);
        Array.Resize(ref _number, count);
        Array.Fill(_flags, CellFlags.Revealed, old, count - old);
    }

    /// <summary>
    /// Loads a chunk's tiles into vacant slot cells. A new chunk adds to the counters; a reloaded one (compacted
    /// earlier) does not, because the counters are the whole world's (flags in far chunks still count: Defuser's Calm).
    /// </summary>
    internal void LoadRange(int start, ReadOnlySpan<CellFlags> flags, ReadOnlySpan<byte> numbers, bool isNew)
    {
        for (int i = 0; i < flags.Length; i++)
        {
            CellFlags f = flags[i];
            _flags[start + i] = f;
            _number[start + i] = numbers[i];
            if (isNew) Tally(f, +1);
        }
        Version++;
    }

    /// <summary>Empties slot cells (the chunk was compacted): they become vacant again. Counters keep its tiles.</summary>
    internal void VacateRange(int start, int length)
    {
        for (int i = start; i < start + length; i++)
        {
            _flags[i] = CellFlags.Revealed;
            _number[i] = 0;
        }
        Version++;
    }

    private void Tally(CellFlags f, int d)
    {
        bool mine = (f & CellFlags.Mine) != 0;
        if (mine) MinesTotal += d;
        else if ((f & CellFlags.Revealed) == 0) SafeHiddenCount += d;
        if ((f & CellFlags.Flagged) != 0)
        {
            FlagCount += d;
            if (mine) CorrectFlagCount += d;
        }
    }

    /// <summary>Test/tool helper: a generated board with mines at the given cells.</summary>
    internal static BoardState FromMines(IGrid grid, ReadOnlySpan<int> mines)
    {
        var b = new BoardState(grid);
        b.ResetCells();
        foreach (int m in mines) b.PlaceMine(m);
        b.ComputeNumbers();
        b.IsGenerated = true;
        return b;
    }
}
