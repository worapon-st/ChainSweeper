using System.Collections.Generic;
using ChainSweep.Core;
using ChainSweep.Core.Content;

namespace ChainSweep.Core.Tests;

internal static class TestUtil
{
    public static readonly Tuning Tuning = Tuning.LoadDefault();
    public static readonly ContentDb Content = ContentDb.LoadDefault();

    /// <summary>The shipped tuning.json with text replacements (e.g. a flag turned off).</summary>
    public static Tuning TuningWith(params (string from, string to)[] edits)
    {
        string json = System.IO.File.ReadAllText(System.IO.Path.Combine(System.AppContext.BaseDirectory, "data", "tuning.json"));
        foreach (var (from, to) in edits)
        {
            if (!json.Contains(from)) throw new System.ArgumentException("tuning.json has no  + from + ");
            json = json.Replace(from, to);
        }
        return Tuning.Parse(json);
    }

    /// <summary>Tuning with event bosses off (only The Hourglass is drawn, as before M5) for boss-board tests.</summary>
    public static readonly Tuning NoEventBosses = TuningWith(("\"eventBossesEnabled\": true", "\"eventBossesEnabled\": false"));
    /// <summary>Rows of '*' (mine) and '.' (safe). Returns width, height and mine cell indices.</summary>
    public static (int w, int h, int[] mines) Parse(params string[] rows)
    {
        var mines = new List<int>();
        int w = rows[0].Length;
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < w; x++)
                if (rows[y][x] == '*') mines.Add(y * w + x);
        return (w, rows.Length, mines.ToArray());
    }

    public static BoardSession Session(params string[] rows)
    {
        var s = new BoardSession(Tuning, Content);
        var (w, h, mines) = Parse(rows);
        s.NewBoardWithMines(w, h, mines);
        return s;
    }

    public static int Cell(BoardSession s, int x, int y) => y * Rect(s).Width + x;

    /// <summary>The session's board as a rect grid (tests of rect-only layouts).</summary>
    public static Core.Grid.RectGrid Rect(BoardSession s) => (Core.Grid.RectGrid)s.Grid;

    /// <summary>The session's board as a hex grid.</summary>
    public static Core.Grid.HexGrid Hex(BoardSession s) => (Core.Grid.HexGrid)s.Grid;

    /// <summary>
    /// A hex board of radius <paramref name="radius"/> with mines at the given axial (q, r) coordinates.
    /// </summary>
    public static BoardSession HexSession(int radius, params (int q, int r)[] mines)
    {
        var s = new BoardSession(Tuning, Content);
        var g = new Core.Grid.HexGrid(radius);
        var cells = new int[mines.Length];
        for (int i = 0; i < mines.Length; i++) cells[i] = g.CellAt(mines[i].q, mines[i].r)!.Value;
        s.NewHexBoardWithMines(radius, cells);
        return s;
    }

    /// <summary>Cell index of axial (q, r) on the session's hex board.</summary>
    public static int Hx(BoardSession s, int q, int r) => Hex(s).CellAt(q, r)!.Value;

    /// <summary>Digs the centre (if nothing is placed yet), then every hidden safe tile, <paramref name="stepMs"/> apart.</summary>
    public static double ClearBoard(BoardSession s, double t, double stepMs = 10)
    {
        var b = s.Board;
        if (!b.IsGenerated) s.Dig(s.Grid.CentreCell, t += stepMs);
        // Passes until nothing opens: Aftershock can move a mine off a tile already passed, Flood blocks some digs.
        for (bool progress = true; progress && s.IsBoardActive;)
        {
            progress = false;
            for (int c = 0; c < b.Count && s.IsBoardActive; c++)
            {
                if (!b.IsHidden(c) || b.IsMine(c)) continue;
                if (b.IsFlagged(c)) s.Flag(c, t += stepMs);
                s.Dig(c, t += stepMs);
                if (!b.IsHidden(c)) progress = true;
            }
        }
        return t;
    }

    /// <summary>Swaps the current run board for a 2×1 board (one mine) of the same kind with no target, cleared at once.</summary>
    public static void WinTrivialBoard(BoardSession s)
    {
        s.NewBoardWithMines(2, 1, new[] { 0 }, target: 0, kind: s.BoardKind);
        s.Dig(1, s.NowMs);
    }

    public static int CountKind(System.ReadOnlySpan<DomainEvent> events, DomainEventKind kind)
    {
        int n = 0;
        foreach (var e in events) if (e.Kind == kind) n++;
        return n;
    }

    public static DomainEvent First(System.ReadOnlySpan<DomainEvent> events, DomainEventKind kind)
    {
        foreach (var e in events) if (e.Kind == kind) return e;
        throw new Xunit.Sdk.XunitException("No event of kind " + kind);
    }

    public static List<DomainEvent> ToList(System.ReadOnlySpan<DomainEvent> events)
    {
        var l = new List<DomainEvent>(events.Length);
        foreach (var e in events) l.Add(e);
        return l;
    }
}