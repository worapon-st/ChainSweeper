using System.Linq;
using ChainSweep.Core.Items;
using ChainSweep.Core.Scoring;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Items;

/// <summary>Items+ (GAMELOGIC §8.5–8.6): the larger inventory and the new passive items.</summary>
public sealed class ItemsPlusTests
{
    // Three isolated numbered tiles in row 0 at x = 1, 3, 5; mines everywhere else in rows 0–1.
    private static readonly string[] Strip =
    {
        "*.*.*.*",
        "*******",
    };

    private static LedgerEntry[] Rows(BoardSession s, string source) =>
        s.LastLedger.Entries.ToArray().Where(e => e.Op.Source == source).ToArray();

    [Fact]
    public void Inventory_IsTenItemsAndFourConsumables()
    {
        var s = Session(Strip);
        Assert.Equal(10, Tuning.Items.SlotCount);
        Assert.Equal(10, s.Slots.Capacity);
        Assert.Equal(4, s.Consumables.Capacity);
        for (int i = 0; i < 10; i++) s.SetItem(i, "shovel");
        s.Dig(Cell(s, 1, 0), 0);
        var rows = Rows(s, "shovel");
        Assert.Equal(10, rows.Length);
        for (int i = 0; i < 10; i++) Assert.Equal(i, rows[i].Slot); // flat order, left to right
    }

    [Fact]
    public void Mirror_CopiesTheItemToItsRight_ButNotAnotherCopier()
    {
        var s = Session(Strip);
        s.SetItem(0, "mirror");
        s.SetItem(1, "shovel");
        s.Dig(Cell(s, 1, 0), 0);
        var rows = Rows(s, "shovel");
        Assert.Equal(new[] { 0, 1 }, rows.Select(r => r.Slot).ToArray());

        var m = Session(Strip);
        m.SetItem(0, "mirror");
        m.SetItem(1, "mirror");
        m.SetItem(2, "shovel");
        m.Dig(Cell(m, 1, 0), 0);
        Assert.Equal(new[] { 1, 2 }, Rows(m, "shovel").Select(r => r.Slot).ToArray()); // slot 0 copies a Mirror: nothing

        var e = Session(Strip);
        e.SetItem(9, "mirror"); // nothing to its right
        e.Dig(Cell(e, 1, 0), 0);
        Assert.DoesNotContain(e.LastLedger.Entries.ToArray(), r => r.Slot == 9);
    }

    [Fact]
    public void TwinEngines_RunTheirNeighboursTwice_TwoTwinsThreeTimes()
    {
        var s = Session(Strip);
        s.SetItem(0, "twin_engines");
        s.SetItem(1, "shovel");
        s.SetItem(2, "twin_engines");
        s.SetItem(3, "metronome");
        s.Dig(Cell(s, 1, 0), 0);
        Assert.Equal(3, Rows(s, "shovel").Length);
        // Metronome: +1 Mult per 5 combo is +0 at combo 1, so it adds no row at all (identity ops are skipped).
        Assert.Empty(Rows(s, "metronome"));
    }

    [Fact]
    public void Leader_OnlyInSlotOne_Anchor_OnlyInTheLastSlot()
    {
        var s = Session(Strip);
        s.SetItem(0, "leader");
        s.SetItem(9, "anchor");
        s.Dig(Cell(s, 1, 0), 0);
        Assert.Single(Rows(s, "leader"));
        Assert.Single(Rows(s, "anchor"));
        s.SwapItems(0, 1);
        s.SwapItems(9, 8);
        s.Dig(Cell(s, 3, 0), 10);
        Assert.Empty(Rows(s, "leader"));
        Assert.Empty(Rows(s, "anchor"));
    }

    [Fact]
    public void Minimalist_CountsEmptySlots()
    {
        var s = Session(Strip);
        s.SetItem(0, "minimalist");
        s.Dig(Cell(s, 1, 0), 0);
        Assert.Equal(3 * 9, Rows(s, "minimalist")[0].Op.Value);
    }

    [Fact]
    public void Fossil_CountsTheZerosOfTheRun_InTheSavedSlotState()
    {
        var s = Session(
            "...",
            "...",
            "..*");
        s.SetItem(0, "fossil");
        s.Dig(0, 0); // cascade: 5 zeros
        Assert.Equal(5, s.Slots.State(0));
        Assert.Equal(5, Rows(s, "fossil")[0].Op.Value);
    }

    [Fact]
    public void TempoLock_AFastActionCountsExtraCombo()
    {
        var s = Session(Strip);
        s.SetItem(0, "tempo_lock");
        s.Dig(Cell(s, 1, 0), 0);
        s.Dig(Cell(s, 3, 0), 100);
        Assert.Equal(3, s.ComboCount);
        s.Dig(Cell(s, 5, 0), 1000); // too slow
        Assert.Equal(4, s.ComboCount);
    }

    [Fact]
    public void Overclock_RaisesTheComboMultPerStep()
    {
        var s = Session(Strip);
        s.SetItem(0, "overclock");
        s.Dig(Cell(s, 1, 0), 0);
        Assert.Equal(Tuning.Scoring.MultPerCombo + 0.25, Rows(s, Ledger.SourceCombo)[0].Op.Value);
    }

    [Fact]
    public void CalmMind_AFlagAddsTime_OncePerTile_NeverAboveTheWindow()
    {
        var s = Session(Strip);
        s.SetItem(0, "calm_mind");
        s.Dig(Cell(s, 1, 0), 0);
        double window = s.ComboWindowMs;
        s.Tick(3000);
        double left = s.ComboRemainingMs;
        var ev = s.Flag(Cell(s, 0, 0), 3000);
        Assert.Equal(1, CountKind(ev, DomainEventKind.ComboRefilled));
        Assert.Equal(left + 500, s.ComboRemainingMs);
        s.Flag(Cell(s, 0, 0), 3000);
        s.Flag(Cell(s, 0, 0), 3000);
        Assert.Equal(left + 500, s.ComboRemainingMs); // the same tile again: no refill
        s.Flag(Cell(s, 2, 0), 3000);
        s.Flag(Cell(s, 4, 0), 3000);
        s.Flag(Cell(s, 6, 0), 3000);
        s.Flag(Cell(s, 0, 1), 3000);
        s.Flag(Cell(s, 1, 1), 3000);
        Assert.True(s.ComboRemainingMs <= window);
    }

    [Fact]
    public void Daredevil_RefusesFlags()
    {
        var s = Session(Strip);
        s.SetItem(0, "daredevil");
        var ev = s.Flag(Cell(s, 0, 0), 0);
        Assert.Equal(1, CountKind(ev, DomainEventKind.FlagRejected));
        Assert.False(s.Board.IsFlagged(Cell(s, 0, 0)));
    }

    [Fact]
    public void GlassHeart_GrowsWithTheHeartsLostThisRun()
    {
        var s = Session(Strip);
        s.SetItem(0, "glass_heart");
        s.Dig(Cell(s, 0, 0), 0); // mine
        Assert.Equal(1, s.Run.HeartsLost);
        s.Dig(Cell(s, 1, 0), 10);
        Assert.Equal(1.5, Rows(s, "glass_heart")[0].Op.Value);
    }

    [Fact]
    public void SafetyNet_TheFirstBreakKeepsHalf()
    {
        var s = Session(Strip);
        s.SetItem(0, "safety_net");
        s.Dig(Cell(s, 1, 0), 0);
        s.Dig(Cell(s, 3, 0), 10);
        Assert.Equal(2, s.ComboCount);
        var ev = s.Tick(60_000);
        Assert.Equal(1, CountKind(ev, DomainEventKind.ComboBroken));
        Assert.Equal(1, s.ComboCount);
        s.Tick(60_000);
        Assert.Equal(0, s.ComboCount); // only the first break of the board
    }

    [Fact]
    public void GamblersCoin_FlipsOnItsOwnStream_Deterministically()
    {
        double Flip(ulong seed)
        {
            var s = new BoardSession(Tuning, TestUtil.Content);
            s.NewBoard(9, 9, 0.12, seed);
            s.SetItem(0, "gamblers_coin");
            s.Dig(40, 0);
            var row = Rows(s, "gamblers_coin");
            Assert.Single(row);
            return row[0].Op.Value;
        }
        Assert.Equal(Flip(3), Flip(3));
        var seen = Enumerable.Range(1, 12).Select(i => Flip((ulong)i)).Distinct().OrderBy(v => v).ToArray();
        Assert.Equal(new[] { 0.5, 2.0 }, seen);
    }

    [Fact]
    public void TreasureMap_PlacesAGlintAfterTheFirstAction_AndPaysWhenOpened()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.NewBoard(9, 9, 0.12, 5);
        s.SetItem(0, "treasure_map");
        var ev = s.Dig(40, 0);
        var t = First(ev, DomainEventKind.CellTreasure);
        Assert.True(s.Board.IsHidden(t.Cell) && !s.Board.IsMine(t.Cell));
        Assert.Equal(t.Cell, s.TreasureCell);
        int gold = s.Gold;
        ev = s.Dig(t.Cell, 10);
        Assert.Equal(1, CountKind(ev, DomainEventKind.TreasureFound));
        Assert.Equal(gold + 4, s.Gold);
        Assert.Equal(-1, s.TreasureCell);
    }

    [Fact]
    public void LoanShark_PaysNow_ChargesFourCashOuts_CantBeSoldUntilPaid()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(4);
        s.SetItem(0, "loan_shark");
        Assert.Equal(Core.Run.ShopResult.CannotSell, s.SellItem(0));
        for (int i = 0; i < 4; i++)
        {
            WinTrivialBoard(s);
            var b = s.CashOut();
            Assert.True(b.ItemGold <= 0 && b.ItemGold >= -3);
            Assert.True(s.Gold >= 0);
            s.StartNextBoard();
        }
        WinTrivialBoard(s);
        Assert.Equal(0, s.CashOut().ItemGold);
        Assert.Equal(Core.Run.ShopResult.Ok, s.SellItem(0));
    }

    [Fact]
    public void Ledger_SellValueGrowsPerBoard()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(4);
        s.SetItem(0, "ledger");
        int before = s.ItemSellPrice(0);
        WinTrivialBoard(s);
        s.CashOut();
        Assert.Equal(before + 1, s.ItemSellPrice(0));
    }

    [Fact]
    public void FlagBearer_TipJar_PlantedCharges_PayAtCashOut()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(4);
        s.SetItem(0, "flag_bearer");
        s.SetItem(1, "planted_charges");
        s.NewBoardWithMines(3, 1, new[] { 0 }, target: 0, kind: s.BoardKind);
        s.Flag(0, 0);
        s.Dig(2, 1); // cascade clears the board
        var b = s.CashOut();
        Assert.Equal(1, b.ItemGold);
        Assert.Equal(System.Math.Floor(0.02 * (s.BoardScore.ToDouble() - b.BonusScore)), b.BonusScore);
    }

    [Fact]
    public void Coupon_GivesAFreeRerollInEveryShop()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(4);
        s.SetItem(0, "coupon");
        WinTrivialBoard(s);
        s.CashOut();
        Assert.Equal(0, s.Shop.RerollCost);
    }

    [Fact]
    public void Blindfold_HidesNumbersAfterAMoment()
    {
        var s = Session(Strip);
        s.SetItem(0, "blindfold");
        int c = Cell(s, 1, 0);
        s.Dig(c, 0);
        Assert.True(s.Visibility(-1)?.ShowsNumber(c) ?? true);
        s.Tick(2000);
        Assert.False(s.Visibility(c)!.ShowsNumber(c)); // hovering doesn't help
    }

    [Fact]
    public void CompletesLine_And_FirstBlood()
    {
        var s = Session(
            "..*",
            ".**");
        s.SetItem(0, "clean_sweep");
        s.SetItem(1, "first_blood");
        s.Dig(0, 0); // (0,0) shows 1; its row and column still have a hidden safe tile
        Assert.Empty(Rows(s, "clean_sweep"));
        Assert.Single(Rows(s, "first_blood"));
        s.Dig(1, 10); // the row's last safe tile
        Assert.Single(Rows(s, "clean_sweep"));
        Assert.Empty(Rows(s, "first_blood"));
    }
}
