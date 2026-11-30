using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Items;
using ChainSweep.Core.Scoring;
using Xunit;

namespace ChainSweep.Core.Tests.Golden;

/// <summary>GAMELOGIC §6.3 worked example. These numbers never change without the rules changing first.</summary>
public sealed class GoldenScoringTests
{
    // Four isolated direct tiles at (1,1), (4,1), (7,1), (10,1) showing 1, 2, 2, 4.
    private static readonly string[] Layout =
    {
        "*..*.**.**.*",
        "............",
        ".........*.*",
    };

    private static (ActionContext ctx, BoardState board) ChordAtCombo12()
    {
        var (w, h, mines) = TestUtil.Parse(Layout);
        var grid = new RectGrid(w, h);
        var board = BoardState.FromMines(grid, mines);
        int[] cells = { 1 * w + 1, 1 * w + 4, 1 * w + 7, 1 * w + 10 };
        Assert.Equal(new[] { 1, 2, 2, 4 }, new[] { board.NumberAt(cells[0]), board.NumberAt(cells[1]), board.NumberAt(cells[2]), board.NumberAt(cells[3]) });
        var ctx = new ActionContext();
        ctx.Set(ActionKind.Chord, board, cells, 4, 0, 12);
        return (ctx, board);
    }

    private static ItemSlots Slots(params string[] ids)
    {
        var slots = new ItemSlots(TestUtil.Tuning.Items.SlotCount);
        for (int i = 0; i < ids.Length; i++) slots.Set(i, TestUtil.Content.Item(ids[i]));
        return slots;
    }

    [Fact]
    public void WorkedExample_Scores1552()
    {
        var (ctx, _) = ChordAtCombo12();
        var ledger = new Ledger(16);
        var score = new ScorePipeline(TestUtil.Tuning.Scoring).Score(ctx, Slots("shovel", "metronome", "hot_streak"), ledger);

        Assert.Equal(1552.0, score.ToDouble());
        Assert.Equal(115.0, ledger.Chips);
        Assert.Equal(13.5, ledger.Mult);

        // Step table from GAMELOGIC §6.3.
        var e = ledger.Entries;
        Assert.Equal(6, e.Length);
        Assert.Equal((Ledger.SourceDirectTiles, 85.0, 1.0), (e[0].Op.Source, e[0].ChipsAfter, e[0].MultAfter));
        Assert.Equal((Ledger.SourceChordBonus, 105.0, 1.0), (e[1].Op.Source, e[1].ChipsAfter, e[1].MultAfter));
        Assert.Equal((Ledger.SourceCombo, 6.0, 7.0), (e[2].Op.Source, e[2].Op.Value, e[2].MultAfter)); // 1 + 6
        Assert.Equal(("shovel", 115.0, 7.0), (e[3].Op.Source, e[3].ChipsAfter, e[3].MultAfter));
        Assert.Equal(("metronome", 9.0), (e[4].Op.Source, e[4].MultAfter));
        Assert.Equal(("hot_streak", 13.5), (e[5].Op.Source, e[5].MultAfter));
    }

    [Fact]
    public void SwappedSlots2And3_Scores1437()
    {
        var (ctx, _) = ChordAtCombo12();
        var slots = Slots("shovel", "metronome", "hot_streak");
        slots.Swap(1, 2);
        var ledger = new Ledger(16);
        var score = new ScorePipeline(TestUtil.Tuning.Scoring).Score(ctx, slots, ledger);

        Assert.Equal(12.5, ledger.Mult);
        Assert.Equal(1437.0, score.ToDouble());
    }

    [Fact]
    public void HotStreak_InactiveBelowCombo10()
    {
        var (w, h, mines) = TestUtil.Parse(Layout);
        var board = BoardState.FromMines(new RectGrid(w, h), mines);
        var ctx = new ActionContext();
        ctx.Set(ActionKind.Dig, board, new[] { 1 * w + 1 }, 1, 0, 9);
        var ledger = new Ledger(16);
        new ScorePipeline(TestUtil.Tuning.Scoring).Score(ctx, Slots("hot_streak"), ledger);
        Assert.Equal(1 + 0.5 * 9, ledger.Mult);
        Assert.Equal(2, ledger.Count); // tiles + combo, no hot_streak row
    }
}
