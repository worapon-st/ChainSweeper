using ChainSweep.Core.Content;
using ChainSweep.Core.Board;
using ChainSweep.Core.Endless;

namespace ChainSweep.Core.Tests.Endless;

/// <summary>
/// A deterministic test player for the Endless Field: it reads the world through <see cref="ChunkManager.TryReadTile"/>
/// (slot independent, so it makes the same moves however chunks are stored), digs safe tiles and flags mines column by
/// column, takes (or skips) cache offers and ticks the clock between actions.
/// </summary>
internal static class FieldBot
{
    public static BoardSession Start(ulong seed, Tuning? tuning = null)
    {
        var s = new BoardSession(tuning ?? TestUtil.Tuning, TestUtil.Content);
        s.StartField(seed);
        var (x, y) = s.Field.Grid.StartTile;
        s.Tick(16);
        s.DigAt(x, y, s.NowMs);
        return s;
    }

    /// <summary>One action on tile (x, y) if it needs one; false if the tile was never generated.</summary>
    public static bool Act(BoardSession s, int x, int y, bool flagMines = true, bool takeCaches = true)
    {
        if (!s.Field.TryReadTile(x, y, out var f, out _)) return false;
        if ((f & CellFlags.Revealed) != 0) return true;
        bool mine = (f & CellFlags.Mine) != 0;
        if (mine && (!flagMines || (f & CellFlags.Flagged) != 0)) return true;
        s.Tick(20);
        if (mine) s.FlagAt(x, y, s.NowMs);
        else s.DigAt(x, y, s.NowMs);
        if (s.CacheOfferOpen)
        {
            s.Tick(5);
            s.PickCacheItem(takeCaches && s.CacheOffer[0] is not null ? 0 : -1, s.NowMs);
            if (s.CacheOfferOpen) s.PickCacheItem(-1, s.NowMs); // slots full: skip
        }
        return true;
    }

    /// <summary>Clears rows [y0, y0 + rows) from column x0 to x1 (inclusive), west to east.</summary>
    public static void SweepEast(BoardSession s, int x0, int x1, int y0 = 0, int rows = 16, bool flagMines = true, bool takeCaches = true)
    {
        for (int x = x0; x <= x1 && s.IsBoardActive; x++)
            for (int y = y0; y < y0 + rows && s.IsBoardActive; y++)
                Act(s, x, y, flagMines, takeCaches);
    }
}
