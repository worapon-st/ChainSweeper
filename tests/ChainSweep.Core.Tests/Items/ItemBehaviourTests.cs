using ChainSweep.Core.Items;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Items;

/// <summary>Passive stats and IItemBehaviour items (GAMELOGIC §8.2–8.3).</summary>
public sealed class ItemBehaviourTests
{
    // Three isolated numbered tiles in row 0 at x = 1, 3, 5; mines everywhere else in rows 0–1.
    private static readonly string[] Strip =
    {
        "*.*.*.*",
        "*******",
    };

    [Fact]
    public void Hourglass_AddsOneSecondToTheWindow()
    {
        var s = Session(Strip);
        double before = s.ComboWindowMs;
        s.SetItem(0, "hourglass");
        Assert.Equal(before + 1000, s.ComboWindowMs);
        s.Dig(Cell(s, 1, 0), 0);
        Assert.Equal(Tuning.Combo.Tiers[0].WindowMs + 1000, s.ComboRemainingMs);
        s.SetItem(0, null);
        Assert.Equal(0, s.Slots.Passive.ComboWindowMs);
    }

    [Fact]
    public void PiggyBank_RaisesTheInterestCap()
    {
        var s = Session(Strip);
        s.SetItem(2, "piggy_bank");
        Assert.Equal(5, s.Slots.Passive.InterestCap);
    }

    [Fact]
    public void GlassCannon_MineDigCostsTwoHearts()
    {
        var s = Session(Strip);
        s.SetItem(0, "glass_cannon");
        s.Dig(Cell(s, 0, 0), 0);
        Assert.Equal(Tuning.Hearts.StartingHearts - 2, s.Hearts);
    }

    [Fact]
    public void SecondWind_FirstMineDigKeepsTheCombo_SecondBreaks_ResetsNextBoard()
    {
        var s = Session(Strip);
        s.SetItem(3, "second_wind");
        s.Dig(Cell(s, 1, 0), 0);
        s.Dig(Cell(s, 3, 0), 10);
        Assert.Equal(2, s.ComboCount);

        var ev = s.Dig(Cell(s, 0, 1), 20);   // mine
        Assert.Equal(2, s.ComboCount);
        Assert.Equal(3, First(ev, DomainEventKind.ItemTriggered).Slot);
        Assert.Equal(0, CountKind(ev, DomainEventKind.ComboBroken));

        ev = s.Dig(Cell(s, 1, 1), 30);       // second mine
        Assert.Equal(0, s.ComboCount);
        Assert.Equal(1, CountKind(ev, DomainEventKind.ComboBroken));

        s.NewBoardWithMines(7, 2, Parse(Strip).mines);
        s.Dig(Cell(s, 1, 0), 40);
        s.Dig(Cell(s, 0, 1), 50);
        Assert.Equal(1, s.ComboCount);       // fresh board: saved again
    }

    [Fact]
    public void SecondWind_KeepsTheComboOnAWrongFlagChord()
    {
        var s = Session(
            ".*.",
            "...",
            "...");
        s.SetItem(0, "second_wind");
        s.Dig(Cell(s, 0, 2), 0);          // cascade opens everything but the top row's neighbours
        Assert.Equal(1, s.ComboCount);
        s.Flag(Cell(s, 0, 0), 5);         // wrong flag next to (1,1)...
        var ev = s.Dig(Cell(s, 1, 1), 10); // (1,1) shows 1 with one (wrong) flag: chord detonates the real mine
        Assert.Equal(1, CountKind(ev, DomainEventKind.MineHit));
        Assert.Equal(0, CountKind(ev, DomainEventKind.ComboBroken));
        Assert.True(s.ComboCount >= 1);
    }

    [Fact]
    public void DowsingRod_HintsASafeHiddenTileOnComboBreak_Deterministically()
    {
        int Hint(ulong seed)
        {
            var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
            s.SetItem(1, "dowsing_rod");
            s.NewBoard(9, 9, 0.15, seed);
            s.Dig(40, 0);
            var ev = s.Tick(60_000); // timeout break
            var hint = First(ev, DomainEventKind.CellHinted);
            Assert.Equal(1, hint.Slot);
            Assert.Equal(2000, hint.DurationMs);
            Assert.True(s.Board.IsHidden(hint.Cell));
            Assert.False(s.Board.IsMine(hint.Cell));
            return hint.Cell;
        }

        Assert.Equal(Hint(11), Hint(11));
        bool differs = false;
        for (ulong seed = 12; seed < 20 && !differs; seed++) differs = Hint(seed) != Hint(11);
        Assert.True(differs);
    }

    [Fact]
    public void DowsingRod_NoHintWithoutSafeHiddenTiles()
    {
        var s = Session("*.");
        s.SetItem(0, "dowsing_rod");
        var ev = s.Dig(1, 0); // full clear; nothing left to hint
        Assert.Equal(0, CountKind(ev, DomainEventKind.CellHinted));
    }

    [Fact]
    public void BehaviourItems_ListTheirTriggers()
    {
        var sw = TestUtil.Content.Item("second_wind");
        Assert.True(sw.Has(Trigger.OnMineHit));
        Assert.True(sw.Has(Trigger.OnBoardStart));
        Assert.False(sw.Has(Trigger.OnAction));
        Assert.Equal(ItemCategory.Utility, sw.Category);
        Assert.Equal(ItemCategory.MulMult, TestUtil.Content.Item("glass_cannon").Category);
        Assert.Equal(ItemCategory.Chips, TestUtil.Content.Item("shovel").Category);
        Assert.Equal(ItemCategory.AddMult, TestUtil.Content.Item("metronome").Category);
    }
}
