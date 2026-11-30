using System.Linq;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Scoring;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Consumables;

/// <summary>Items+ consumables: Survey Maps (GAMELOGIC §8.7), Tile Charms (§8.8) and Tools (§8.9).</summary>
public sealed class ConsumablesPlusTests
{
    private static readonly string[] Strip =
    {
        "*.*.*.*",
        "*******",
    };

    private static LedgerEntry[] Rows(BoardSession s, string source) =>
        s.LastLedger.Entries.ToArray().Where(e => e.Op.Source == source).ToArray();

    private static ConsumableResult Use(BoardSession s, string id, int cell, double t, int slot = 0)
    {
        s.SetConsumable(slot, id);
        var ev = s.UseConsumable(slot, cell, t);
        foreach (var e in ev)
            if (e.Kind == DomainEventKind.ConsumableRejected) return e.ConsumableResult;
        return ConsumableResult.Used;
    }

    // ---- Survey Maps ----

    [Fact]
    public void SurveyMap_LevelsANumber_UpToTheTableTop_AndAddsRows()
    {
        var s = Session(Strip);
        int cell = Cell(s, 1, 0);
        int n = s.Board.NumberAt(cell);
        string id = "map_" + n;
        Assert.Equal(1, s.MapLevel(n));
        Assert.Equal(ConsumableResult.Used, Use(s, id, -1, 0));
        Assert.Equal(2, s.MapLevel(n));
        s.Dig(cell, 10);
        var rows = Rows(s, id);
        var lv = Tuning.SurveyMaps.Levels[1];
        Assert.Equal(new[] { lv.Chips, lv.Mult }, rows.Select(r => r.Op.Value).ToArray());

        int top = Tuning.SurveyMaps.Levels.Length;
        for (int l = 2; l < top; l++) Assert.Equal(ConsumableResult.Used, Use(s, id, -1, 20));
        Assert.Equal(top, s.MapLevel(n));
        Assert.Equal(ConsumableResult.MaxLevel, Use(s, id, -1, 30));
        Assert.Equal(id, s.Consumables[0]!.Id); // kept
    }

    [Fact]
    public void SurveyMap_WorksInTheShop_AndIsSaved()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(9);
        WinTrivialBoard(s);
        s.CashOut();
        Assert.Equal(ConsumableResult.Used, Use(s, "map_3", -1, s.NowMs));
        Assert.Equal(2, s.MapLevel(3));
        var json = Core.Run.Save.SaveCodec.ToJson(s.CreateSave());
        var t = new BoardSession(Tuning, TestUtil.Content);
        t.LoadSave(Core.Run.Save.SaveCodec.FromJson(json));
        Assert.Equal(2, t.MapLevel(3));
        Assert.Equal(s.StateHash(), t.StateHash());
    }

    // ---- Tools ----

    [Fact]
    public void MetalDetector_CountsMinesInItsRadius_AfterTheFirstDig()
    {
        var f = new BoardSession(Tuning, TestUtil.Content);
        f.NewBoard(9, 9, 0.15, 1);
        Assert.Equal(ConsumableResult.TooEarly, Use(f, "metal_detector", 40, 0)); // no mines yet: nothing to count
        var s = Session(Strip);
        s.Dig(Cell(s, 1, 0), 0);
        s.SetConsumable(0, "metal_detector");
        var ev = s.UseConsumable(0, Cell(s, 3, 0), 10);
        var count = First(ev, DomainEventKind.MinesCounted);
        int expected = 0;
        for (int c = 0; c < s.Board.Count; c++)
            if (s.Board.IsMine(c) && s.Grid.Distance(c, Cell(s, 3, 0)) <= 2) expected++;
        Assert.Equal(expected, count.Number);
    }

    [Fact]
    public void Dynamite_DefusesMinesForFree_AndScoresTheSafeTiles()
    {
        var s = Session(Strip);
        s.Dig(Cell(s, 1, 0), 0);
        int hearts = s.Hearts;
        s.SetConsumable(0, "dynamite");
        var ev = s.UseConsumable(0, Cell(s, 3, 0), 10);
        Assert.Equal(hearts, s.Hearts);
        Assert.Equal(2, s.ComboCount);
        Assert.Equal(ActionKind.Dynamite, First(ev, DomainEventKind.ActionScored).Action);
        Assert.True(s.Board.IsRevealed(Cell(s, 3, 0)));
        Assert.True(s.Board.IsDefused(Cell(s, 2, 0)) && s.Board.IsDefused(Cell(s, 4, 1)));
        Assert.Equal(0, CountKind(ev, DomainEventKind.ComboBroken));
    }

    [Fact]
    public void Compass_GlowsOnAHiddenSafeTile()
    {
        for (ulong seed = 1; seed < 6; seed++)
        {
            var s = new BoardSession(Tuning, TestUtil.Content);
            s.NewBoard(9, 9, 0.15, seed);
            s.Dig(40, 0);
            if (!s.IsBoardActive) continue;
            s.SetConsumable(0, "compass");
            var hint = First(s.UseConsumable(0, -1, 10), DomainEventKind.CellHinted);
            Assert.True(s.Board.IsHidden(hint.Cell));
            Assert.False(s.Board.IsMine(hint.Cell));
        }
    }

    [Fact]
    public void TimeStop_StopsTheComboBar()
    {
        var s = Session(Strip);
        s.Dig(Cell(s, 1, 0), 0);
        double window = s.ComboRemainingMs;
        Assert.Equal(ConsumableResult.Used, Use(s, "time_stop", -1, 1000));
        s.Tick(6000);
        Assert.Equal(window - 1000, s.ComboRemainingMs);
        Assert.Equal(1, s.ComboCount);
    }

    [Fact]
    public void Mulligan_UndoesTheLastMineDig_OnlyBeforeTheNextAction()
    {
        var s = Session(
            "*.*.*.*.",
            "********");
        s.Dig(Cell(s, 1, 0), 0);
        s.Dig(Cell(s, 3, 0), 10);
        int hearts = s.Hearts;
        int mine = Cell(s, 0, 1);
        s.Dig(mine, 20);
        Assert.Equal(0, s.ComboCount);
        Assert.True(s.CanMulligan);
        Assert.Equal(ConsumableResult.Used, Use(s, "mulligan", -1, 30));
        Assert.Equal(hearts, s.Hearts);
        Assert.Equal(2, s.ComboCount);
        Assert.True(s.Board.IsHidden(mine) && !s.Board.IsDefused(mine));
        Assert.Equal(0, s.Run.HeartsLost);

        s.Dig(mine, 40);
        s.Dig(Cell(s, 5, 0), 50); // an action after the hit
        Assert.Equal(ConsumableResult.NothingToUndo, Use(s, "mulligan", -1, 60));
    }

    // ---- Tile Charms ----

    private static (BoardSession s, int[] charmed) Charmed(string id, ulong seed = 7)
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.NewBoard(12, 12, 0.12, seed);
        Assert.Equal(ConsumableResult.TooEarly, Use(s, id, -1, 0));
        s.Dig(s.Grid.CentreCell, 0);
        s.SetConsumable(0, id);
        var ev = s.UseConsumable(0, -1, 10);
        var cells = ev.ToArray().Where(e => e.Kind == DomainEventKind.CellCharmed).Select(e => e.Cell).ToArray();
        foreach (int c in cells)
        {
            Assert.True(s.Board.IsHidden(c) && !s.Board.IsMine(c));
            Assert.Equal(id, s.CharmAt(c)!.Id);
        }
        return (s, cells);
    }

    [Fact]
    public void GoldCharm_PaysWhenItsTileOpens()
    {
        var (s, cells) = Charmed("charm_gold");
        Assert.Equal(3, cells.Length);
        int gold = s.Gold;
        var ev = s.Dig(cells[0], 20);
        Assert.True(CountKind(ev, DomainEventKind.CharmTriggered) >= 1);
        Assert.True(s.Gold >= gold + 2);
        Assert.Null(s.CharmAt(cells[0]));
    }

    [Fact]
    public void EchoAndGlassCharms_AddRowsToTheActionThatOpensThem()
    {
        var (e, echo) = Charmed("charm_echo");
        e.Dig(echo[0], 20);
        Assert.Single(Rows(e, "charm_echo"));

        var (g, glass) = Charmed("charm_glass");
        g.Dig(glass[0], 20);
        Assert.Equal(2, Rows(g, "charm_glass")[0].Op.Value);
    }

    [Fact]
    public void SteelCharm_MultipliesEveryActionWhileHidden()
    {
        var (s, steel) = Charmed("charm_steel");
        Assert.Equal(2, steel.Length);
        int other = -1;
        for (int c = 0; c < s.Board.Count && other < 0; c++)
            if (s.Board.IsHidden(c) && !s.Board.IsMine(c) && s.CharmAt(c) is null && s.Board.NumberAt(c) > 0) other = c;
        s.Dig(other, 20);
        var row = Rows(s, "charm_steel");
        Assert.Single(row);
        Assert.True(row[0].Op.Value > 1);
    }

    [Fact]
    public void Charms_AreDeterministic()
    {
        var (a, ca) = Charmed("charm_lucky", 11);
        var (b, cb) = Charmed("charm_lucky", 11);
        Assert.Equal(ca, cb);
        Assert.Equal(a.StateHash(), b.StateHash());
    }
}
