using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Items;
using ChainSweep.Core.Scoring;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Items;

/// <summary>ARCHITECTURE §15 "Items: each item's ops". Scores a hand-built action and reads the item's ledger row.</summary>
public sealed class ItemOpTests
{
    // Row 1 direct tiles: (1,1)=1, (4,1)=2, (7,1)=2, (10,1)=4 (the golden layout); (0,1) is an edge tile.
    private static readonly string[] Layout =
    {
        "*..*.**.**.*",
        "............",
        ".........*.*",
    };

    // (1,1) shows 7; (4,1) shows 3.
    private static readonly string[] Sevens =
    {
        "***.***.",
        "*.*.....",
        "**...*..",
    };

    private static Ledger Score(string[] layout, ActionKind kind, (int x, int y)[] direct, (int x, int y)[] cascade,
        int combo, params string[] items)
    {
        var (w, h, mines) = Parse(layout);
        var board = BoardState.FromMines(new RectGrid(w, h), mines);
        var cells = new List<int>();
        foreach (var (x, y) in direct) cells.Add(y * w + x);
        foreach (var (x, y) in cascade) cells.Add(y * w + x);
        var ctx = new ActionContext();
        ctx.Set(kind, board, cells.ToArray(), direct.Length, cascade.Length, combo);
        var slots = new ItemSlots(Tuning.Items.SlotCount);
        for (int i = 0; i < items.Length; i++) slots.Set(i, TestUtil.Content.Item(items[i]));
        var ledger = new Ledger(32);
        new ScorePipeline(Tuning.Scoring).Score(ctx, slots, ledger);
        return ledger;
    }

    private static LedgerEntry? Row(Ledger l, string source)
    {
        foreach (var e in l.Entries) if (e.Op.Source == source) return e;
        return null;
    }

    private static readonly (int, int)[] Four = { (1, 1), (4, 1), (7, 1), (10, 1) };
    private static readonly (int, int)[] None = System.Array.Empty<(int, int)>();

    [Fact]
    public void Shovel_Adds10Chips()
    {
        var r = Row(Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 1, "shovel"), "shovel");
        Assert.Equal((OpKind.AddChips, 10.0, 0), (r!.Value.Op.Kind, r.Value.Op.Value, r.Value.Slot));
    }

    [Fact]
    public void BigNumbers_8ChipsPerDirectTileAtLeast3()
    {
        Assert.Equal(8.0, Row(Score(Layout, ActionKind.Chord, Four, None, 1, "big_numbers"), "big_numbers")!.Value.Op.Value); // only the 4
        Assert.Null(Row(Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 1, "big_numbers"), "big_numbers")); // a 1: +0, no row
        Assert.Equal(16.0, Row(Score(Sevens, ActionKind.Chord, new[] { (1, 1), (4, 1) }, None, 1, "big_numbers"), "big_numbers")!.Value.Op.Value);
    }

    [Fact]
    public void Landslide_5ChipsPerCascadeTile()
    {
        var l = Score(Layout, ActionKind.Dig, new[] { (1, 1) }, new[] { (2, 1), (3, 1), (5, 1) }, 1, "landslide");
        Assert.Equal(15.0, Row(l, "landslide")!.Value.Op.Value);
    }

    [Fact]
    public void ChordMaster_TriplesTheChordBonus_OnChordsOnly()
    {
        var chord = Score(Layout, ActionKind.Chord, Four, None, 1, "chord_master");
        Assert.Equal(2 * Tuning.Scoring.ChordBonusChips, Row(chord, "chord_master")!.Value.Op.Value);
        Assert.Equal(85 + 3 * Tuning.Scoring.ChordBonusChips, chord.Chips); // tiles 85 + 60
        Assert.Null(Row(Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 1, "chord_master"), "chord_master"));
    }

    [Fact]
    public void CornerStore_30ChipsWhenADirectTileIsOnTheEdge()
    {
        Assert.Equal(30.0, Row(Score(Layout, ActionKind.Dig, new[] { (0, 1) }, None, 1, "corner_store"), "corner_store")!.Value.Op.Value);
        Assert.Null(Row(Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 1, "corner_store"), "corner_store"));
        Assert.Equal(30.0, Row(Score(Layout, ActionKind.Chord, new[] { (1, 1), (11, 1) }, None, 1, "corner_store"), "corner_store")!.Value.Op.Value);
    }

    [Fact]
    public void Metronome_1MultPer5Combo_NoRowBelow5()
    {
        Assert.Equal(2.0, Row(Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 14, "metronome"), "metronome")!.Value.Op.Value);
        Assert.Null(Row(Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 4, "metronome"), "metronome"));
    }

    [Fact]
    public void PairUp_3MultWhenTwoDirectNumbersMatch()
    {
        Assert.Equal(3.0, Row(Score(Layout, ActionKind.Chord, Four, None, 1, "pair_up"), "pair_up")!.Value.Op.Value); // 2 and 2
        Assert.Null(Row(Score(Layout, ActionKind.Chord, new[] { (1, 1), (4, 1), (10, 1) }, None, 1, "pair_up"), "pair_up"));
    }

    [Fact]
    public void LuckySeven_7MultPerDirect7()
    {
        var l = Score(Sevens, ActionKind.Dig, new[] { (1, 1) }, None, 1, "lucky_seven");
        Assert.Equal(7.0, Row(l, "lucky_seven")!.Value.Op.Value);
        Assert.Null(Row(Score(Sevens, ActionKind.Dig, new[] { (4, 1) }, None, 1, "lucky_seven"), "lucky_seven"));
    }

    [Fact]
    public void HotStreak_MultipliesAtCombo10()
    {
        var r = Row(Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 10, "hot_streak"), "hot_streak")!.Value;
        Assert.Equal((OpKind.MulMult, 1.5), (r.Op.Kind, r.Op.Value));
    }

    [Fact]
    public void GlassCannon_TriplesMult()
    {
        var l = Score(Layout, ActionKind.Dig, new[] { (1, 1) }, None, 2, "glass_cannon");
        Assert.Equal((1 + 0.5 * 2) * 3, l.Mult);
    }

    [Fact]
    public void UtilityItems_AddNoLedgerRows()
    {
        var l = Score(Layout, ActionKind.Chord, Four, None, 12, "hourglass", "second_wind", "piggy_bank", "dowsing_rod");
        foreach (var e in l.Entries) Assert.Equal(-1, e.Slot);
    }

    [Fact]
    public void LedgerRows_FollowSlotOrder_WithSlotIndices()
    {
        var l = Score(Layout, ActionKind.Chord, Four, None, 12, "pair_up", "shovel", "hot_streak", "chord_master");
        var slots = new List<int>();
        foreach (var e in l.Entries) if (e.Slot >= 0) slots.Add(e.Slot);
        Assert.Equal(new[] { 0, 1, 2, 3 }, slots);
        // Pair Up (+3) before Hot Streak (×1.5): (1 + 6 + 3) × 1.5.
        Assert.Equal(15.0, l.Mult);
    }

    [Fact]
    public void SlotOrder_AddBeforeMultiplyScoresMore()
    {
        var a = Score(Layout, ActionKind.Chord, Four, None, 12, "pair_up", "glass_cannon");
        var b = Score(Layout, ActionKind.Chord, Four, None, 12, "glass_cannon", "pair_up");
        Assert.Equal((7 + 3) * 3.0, a.Mult);
        Assert.Equal(7 * 3.0 + 3, b.Mult);
    }

    [Fact]
    public void DefusersCalm_1MultPerCorrectFlag()
    {
        var s = Session(
            "*.*.",
            "....",
            "....");
        s.SetItem(0, "defusers_calm");
        s.Flag(Cell(s, 0, 0), 0);   // correct
        s.Flag(Cell(s, 2, 0), 1);   // correct
        s.Flag(Cell(s, 3, 0), 2);   // wrong
        Assert.Equal(2, s.Board.CorrectFlagCount);
        s.Flag(Cell(s, 0, 0), 3);   // unflag a correct one
        Assert.Equal(1, s.Board.CorrectFlagCount);
        s.Flag(Cell(s, 0, 0), 4);
        s.Dig(Cell(s, 0, 2), 5);
        Assert.Equal(2.0, Row(s.LastLedger, "defusers_calm")!.Value.Op.Value);
    }

    [Fact]
    public void CorrectFlags_PlacedBeforeTheFirstDig_AreCountedAtGeneration()
    {
        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        s.NewBoard(9, 9, 0.2, 7);
        for (int c = 0; c < 9; c++) s.Flag(c, 0); // top row, before generation
        s.Dig(4 * 9 + 4, 1);
        int expected = 0;
        for (int c = 0; c < 9; c++) if (s.Board.IsMine(c)) expected++;
        Assert.Equal(expected, s.Board.CorrectFlagCount);
    }
}
