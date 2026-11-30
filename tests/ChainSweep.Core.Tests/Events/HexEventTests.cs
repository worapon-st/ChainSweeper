using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Solver;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Events;

/// <summary>
/// Every environment event on a hex board (M6): the same rules as rect, with hex distance for radii and cursor safety,
/// screen order for sand, and Flood rising row by row from the bottom (GAMELOGIC §10.2).
/// </summary>
public sealed class HexEventTests
{
    private const int Radius = 7;
    private const double Density = 0.15;

    private static BoardSession Play(string? id, ulong seed, Core.Content.Tuning? tuning = null, Core.Content.ContentDb? db = null)
    {
        var s = new BoardSession(tuning ?? Tuning, db ?? TestUtil.Content);
        s.NewHexBoard(Radius, Density, seed);
        s.SetEvent(id);
        return s;
    }

    private static int Centre(BoardSession s) => s.Grid.CentreCell;

    private static LogicSolver SolverFor(BoardSession s) =>
        new(s.Board.Count, s.Grid.MaxDegree, Tuning.Solver.MaxEnumerationCells, Tuning.Solver.MaxEnumerationNodes);

    [Theory]
    [InlineData("sandstorm")]
    [InlineData("fog")]
    [InlineData("flood")]
    [InlineData("eclipse")]
    [InlineData("gold_rush")]
    [InlineData("blood_moon")]
    [InlineData("aftershock")]
    [InlineData("mirage")]
    public void EachEvent_OnHex_TheBoardCanStillBeCleared(string id)
    {
        for (ulong seed = 0; seed < 4; seed++)
        {
            var s = Play(id, seed);
            Assert.Equal(GridShape.Hex, s.BoardShape);
            Assert.Equal(id, s.ActiveEvent!.Id);
            double t = 0;
            s.Dig(Centre(s), t);
            var b = s.Board;
            // Play with the cursor moving and game time running (gusts, shifts), re-digging sand, until cleared.
            for (int pass = 0; pass < 6 && s.IsBoardActive; pass++)
            {
                for (int c = 0; c < b.Count && s.IsBoardActive; c++)
                {
                    s.SetCursor(c, s.NowMs);
                    s.Visibility(c);
                    var f = b.FlagsAt(c);
                    if ((f & CellFlags.Sand) != 0) s.Dig(c, s.NowMs);
                    else if (b.IsHidden(c) && !b.IsMine(c)) s.Dig(c, s.NowMs);
                    s.Tick(300);
                }
            }
            Assert.Equal(BoardEndReason.FullClear, s.EndReason);
            Assert.Equal(id, s.ActiveEvent!.Id); // still the one event of the board
        }
    }

    [Fact]
    public void Sandstorm_OnHex_NeverBuriesTheCursorOrItsSixNeighbours_FillsLeftToRight()
    {
        int gusts = 0;
        for (ulong seed = 0; seed < 30; seed++)
        {
            var s = Play("sandstorm", seed);
            s.Dig(Centre(s), 0);
            var b = s.Board;
            int cursor = -1;
            for (int c = (int)(seed * 11 % (ulong)b.Count); c < b.Count; c++) if (b.IsRevealed(c)) { cursor = c; break; }
            if (cursor < 0) cursor = Centre(s);
            s.SetCursor(cursor, 1);
            int lastColumn = int.MinValue, filled = 0;
            foreach (var e in s.Tick(15_000))
            {
                if (e.Kind != DomainEventKind.SandFilled) continue;
                filled++;
                Assert.True(s.Grid.Distance(cursor, e.Cell) > 1);
                int column = s.Grid.HalfColumn(e.Cell);
                Assert.True(column >= lastColumn); // ARTSTYLE §9: the gust fills tiles left to right on screen
                lastColumn = column;
            }
            if (filled > 0) gusts++;
        }
        Assert.True(gusts > 20);
    }

    [Fact]
    public void Fog_OnHex_Radius2Is19Hexes_AndChangesNothing()
    {
        var s = Play("fog", 2);
        s.Dig(Centre(s), 0);
        ulong h = s.StateHash();
        var mask = s.Visibility(Centre(s))!;
        int shown = 0;
        for (int c = 0; c < s.Board.Count; c++)
        {
            bool near = s.Grid.Distance(Centre(s), c) <= 2;
            Assert.Equal(near, mask.ShowsNumber(c));
            if (mask.ShowsNumber(c)) shown++;
        }
        Assert.Equal(19, shown);
        Assert.Equal(h, s.StateHash());
    }

    private static BoardSession FloodAfterRise(ulong seed, Core.Content.ContentDb? db = null)
    {
        var s = Play("flood", seed, db: db);
        double t = 0;
        s.Dig(Centre(s), t);
        var b = s.Board;
        for (int c = 0; c < b.Count && s.FloodLevel == 0 && s.IsBoardActive; c++)
            if (b.IsHidden(c) && !b.IsMine(c)) s.Dig(c, t += 10);
        return s;
    }

    [Fact]
    public void Flood_OnHex_RisesFromTheBottomRow()
    {
        int rises = 0;
        for (ulong seed = 0; seed < 10; seed++)
        {
            var s = FloodAfterRise(seed);
            if (s.FloodLevel == 0) continue;
            rises++;
            Assert.Equal(1, s.FloodLevel);
            var b = s.Board;
            bool any = false;
            for (int c = 0; c < b.Count; c++)
            {
                if ((b.FlagsAt(c) & CellFlags.Flooded) == 0) continue;
                any = true;
                Assert.Equal(Radius, s.Grid.Coords(c).b); // r = R is the bottom row of the hexagon
            }
            if (!any) continue;
            // A hidden flooded tile can't be dug; the click leaves the combo alone.
            for (int c = 0; c < b.Count; c++)
            {
                if ((b.FlagsAt(c) & (CellFlags.Flooded | CellFlags.Revealed)) != CellFlags.Flooded) continue;
                int combo = s.ComboCount;
                Assert.Equal(1, CountKind(s.Dig(c, s.NowMs), DomainEventKind.DigBlocked));
                Assert.Equal(combo, s.ComboCount);
                break;
            }
        }
        Assert.True(rises >= 5);
    }

    [Fact]
    public void Flood_OnHex_RingsFlag_RisesFromTheRimInstead()
    {
        // ⚑ flood.hexRisesByRow = false: the first band is the outer ring (CLAUDE.md open question).
        string events = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "events.json"))
            .Replace("\"hexRisesByRow\": true", "\"hexRisesByRow\": false");
        string dir = System.IO.Path.Combine(AppContext.BaseDirectory, "data");
        var db = Core.Content.ContentDb.Parse(
            System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "items.json")),
            System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "consumables.json")),
            System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "bosses.json")),
            events);
        Assert.False(db.Event("flood").HexRisesByRow);
        int checkedBoards = 0;
        for (ulong seed = 0; seed < 10; seed++)
        {
            var s = FloodAfterRise(seed, db);
            if (s.FloodLevel == 0) continue;
            var b = s.Board;
            var hex = Hex(s);
            for (int c = 0; c < b.Count; c++)
                if ((b.FlagsAt(c) & CellFlags.Flooded) != 0) Assert.Equal(Radius, hex.Ring(c));
            checkedBoards++;
        }
        Assert.True(checkedBoards >= 5);
    }

    [Fact]
    public void Flood_OnHex_AlwaysLeavesADryHiddenSafeTile()
    {
        for (ulong seed = 0; seed < 6; seed++)
        {
            var s = Play("flood", seed);
            double t = 0;
            s.Dig(Centre(s), t);
            var b = s.Board;
            for (int k = 0; k < 400 && s.IsBoardActive; k++)
            {
                int dry = -1;
                for (int c = 0; c < b.Count && dry < 0; c++)
                    if ((b.FlagsAt(c) & (CellFlags.Revealed | CellFlags.Mine | CellFlags.Flooded)) == 0) dry = c;
                Assert.True(dry >= 0, "no dry hidden safe tile left on an active board");
                s.Dig(dry, t += 10);
            }
            Assert.Equal(BoardEndReason.FullClear, s.EndReason);
        }
    }

    [Fact]
    public void Aftershock_OnHex_MovesToAHexNeighbour_StaysSolvable_NeverNearTheCursor()
    {
        int shifts = 0;
        for (ulong seed = 0; seed < 20; seed++)
        {
            var s = Play("aftershock", seed);
            s.Dig(Centre(s), 0);
            var b = s.Board;
            int cursor = Centre(s);
            s.SetCursor(cursor, 1);
            var before = new bool[b.Count];
            for (int c = 0; c < b.Count; c++) before[c] = b.IsMine(c);
            var ev = s.Tick(30_000).ToArray();
            if (CountKind(ev, DomainEventKind.EventTriggered) == 0) continue;
            shifts++;
            int from = -1, to = -1;
            for (int c = 0; c < b.Count; c++)
            {
                if (before[c] && !b.IsMine(c)) from = c;
                if (!before[c] && b.IsMine(c)) to = c;
            }
            Assert.Equal(1, s.Grid.Distance(from, to));
            Assert.True(s.Grid.Distance(cursor, to) > 1);
            Assert.True(SolverFor(s).CanClearFromState(b));
        }
        Assert.True(shifts > 8);
    }

    [Fact]
    public void Mirage_OnHex_LiesStayWithinOneToSix()
    {
        int boards = 0;
        for (ulong seed = 0; seed < 10; seed++)
        {
            var s = Play("mirage", seed);
            var b = s.Board;
            var liars = new List<int>();
            double t = 0;
            for (int c = -1; c < b.Count && s.IsBoardActive && liars.Count < 3; c++)
            {
                if (c >= 0 && (!b.IsHidden(c) || b.IsMine(c))) continue;
                foreach (var e in s.Dig(c < 0 ? Centre(s) : c, t += 10))
                    if (e.Kind == DomainEventKind.MirageNumber)
                    {
                        liars.Add(e.Cell);
                        Assert.InRange(e.Number, 1, s.Grid.Neighbours(e.Cell).Length);
                    }
            }
            if (liars.Count == 0) continue;
            boards++;
            var unknown = new bool[b.Count];
            foreach (int c in liars) unknown[c] = true;
            Assert.True(SolverFor(s).CanClearFromState(b, unknown));
        }
        Assert.True(boards >= 4);
    }

    [Fact]
    public void GoldRush_OnHex_VeinsOnHiddenSafeTiles()
    {
        var s = Play("gold_rush", 3);
        s.Dig(Centre(s), 0);
        var b = s.Board;
        int veins = 0;
        for (int c = 0; c < b.Count; c++)
        {
            if ((b.FlagsAt(c) & CellFlags.Gold) == 0) continue;
            veins++;
            Assert.False(b.IsMine(c));
            Assert.True(b.IsHidden(c));
        }
        Assert.Equal(TestUtil.Content.Event("gold_rush").Veins, veins);
    }
}
