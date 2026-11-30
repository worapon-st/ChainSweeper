using System;

namespace ChainSweep.Core.Board;

/// <summary>
/// Flood fill from revealed 0s (ARCHITECTURE.md §5): iterative multi-source BFS with a reusable queue
/// and a stamp array, so it never allocates after construction.
/// </summary>
public sealed class Cascade
{
    private readonly int[] _queue;
    private readonly int[] _ring;
    private readonly int[] _stamp;
    private int _stampValue;

    public int Capacity => _queue.Length;

    public Cascade(int cellCount)
    {
        _queue = new int[cellCount];
        _ring = new int[cellCount];
        _stamp = new int[cellCount];
    }

    /// <summary>
    /// Expands from <paramref name="seeds"/> (already revealed, ring 0). Every hidden, unflagged safe cell
    /// reached through 0s is revealed and appended to <paramref name="outCells"/>/<paramref name="outRings"/>.
    /// Returns the number of cascade cells written.
    /// </summary>
    public int Run(BoardState board, ReadOnlySpan<int> seeds, Span<int> outCells, Span<int> outRings) =>
        Run(board, seeds, outCells, outRings, null, CellFlags.None, Span<int>.Empty, out _);

    /// <summary>
    /// As above, for the Endless Field: a 0 that <paramref name="gate"/> says can't expand yet (a neighbouring chunk is
    /// not loaded) is written to <paramref name="deferred"/> instead, so the caller can load the chunks and run again
    /// from those 0s. Tiles with any of <paramref name="stopAt"/> are never opened by the flood (a cache that must be dug).
    /// </summary>
    public int Run(BoardState board, ReadOnlySpan<int> seeds, Span<int> outCells, Span<int> outRings, ICascadeGate? gate,
        CellFlags stopAt, Span<int> deferred, out int deferredCount)
    {
        deferredCount = 0;
        CellFlags blocked = CellFlags.Revealed | CellFlags.Flagged | CellFlags.Mine | stopAt;
        if (++_stampValue == int.MaxValue)
        {
            Array.Clear(_stamp);
            _stampValue = 1;
        }
        int stamp = _stampValue;
        int head = 0, tail = 0, written = 0;

        for (int i = 0; i < seeds.Length; i++)
        {
            int s = seeds[i];
            if (_stamp[s] == stamp) continue;
            _stamp[s] = stamp;
            _ring[s] = 0;
            _queue[tail++] = s;
        }

        var grid = board.Grid;
        while (head < tail)
        {
            int c = _queue[head++];
            if (board.NumberAt(c) != 0 || board.IsMine(c)) continue;
            if (gate is not null && !gate.CanExpand(c))
            {
                deferred[deferredCount++] = c;
                continue;
            }
            int nextRing = _ring[c] + 1;
            foreach (int n in grid.Neighbours(c))
            {
                if (_stamp[n] == stamp) continue;
                CellFlags f = board.FlagsAt(n);
                // GAMELOGIC §3: flags protect tiles, so the flood never opens a flagged tile.
                if ((f & blocked) != 0) continue;
                _stamp[n] = stamp;
                _ring[n] = nextRing;
                board.RevealSafe(n);
                outCells[written] = n;
                outRings[written] = nextRing;
                written++;
                _queue[tail++] = n;
            }
        }
        return written;
    }
}
