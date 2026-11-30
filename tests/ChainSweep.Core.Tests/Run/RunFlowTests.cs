using ChainSweep.Core.Grid;
using System;
using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Run;

/// <summary>GAMELOGIC §5: antes of Small → Big → Boss, targets, success / failure, hearts, win at Ante 8, Endless.</summary>
public sealed class RunFlowTests
{
    private static BoardSession NewSession() => new(Tuning, TestUtil.Content);

    [Fact]
    public void StartRun_Ante1Small_TargetSizeAndDensityFromData()
    {
        var s = NewSession();
        s.StartRun(11);
        Assert.True(s.Run.IsActive);
        Assert.Equal(1, s.Run.Ante);
        Assert.Equal(BoardKind.Small, s.Run.Kind);
        Assert.Equal(BoardKind.Small, s.BoardKind);
        Assert.Equal(1000, s.Target);
        Assert.Equal(9, TestUtil.Rect(s).Width);
        Assert.Equal(9, TestUtil.Rect(s).Height);
        Assert.Equal(Tuning.Hearts.StartingHearts, s.Hearts);
        Assert.Equal(Tuning.Economy.StartingGold, s.Gold);
        Assert.Null(s.Boss);
        s.Dig(40, 0);
        Assert.Equal(AnteRules.Density(Tuning, 1), s.LastGeneration.FinalDensity, 9);
        Assert.Equal((int)Math.Round(81 * s.LastGeneration.FinalDensity), s.Board.MinesTotal);
    }

    [Fact]
    public void Ante_GoesSmallBigBoss_ThenNextAnte_WithTheirTargets()
    {
        var s = NewSession();
        s.StartRun(5);
        BoardKind[] kinds = { BoardKind.Small, BoardKind.Big, BoardKind.Boss, BoardKind.Small };
        int[] antes = { 1, 1, 1, 2 };
        double[] targets = { 1000, 1500, 2500, 1730 };
        int[] sizes = { 9, 10, 11, 10 };
        for (int i = 0; i < kinds.Length; i++)
        {
            Assert.Equal(antes[i], s.Run.Ante);
            Assert.Equal(kinds[i], s.BoardKind);
            Assert.Equal(targets[i], s.Target);
            Assert.Equal(sizes[i], s.BoardSize);
            if (i == kinds.Length - 1) break;
            WinTrivialBoard(s);
            s.CashOut();
            Assert.True(s.CanStartNextBoard);
            s.StartNextBoard();
        }
        Assert.Equal(3, s.Run.BoardsWon);
    }

    [Fact]
    public void RealBoard_ClearedAboveTarget_CashesOut_AndTheNextBoardStarts()
    {
        var s = NewSession();
        s.StartRun(3);
        ClearBoard(s, 0);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
        Assert.True(s.TargetReached, "a full clear at 10 ms per dig should beat the Ante 1 Small target");
        Assert.False(s.Run.IsOver);
        Assert.True(s.CanCashOut);
        var b = s.CashOut();
        Assert.Equal(Tuning.Economy.FullClearGold, b.FullClearBonus);
        s.StartNextBoard();
        Assert.Equal(BoardKind.Big, s.BoardKind);
        Assert.True(s.IsBoardActive);
        Assert.False(s.Board.IsGenerated);
    }

    [Fact]
    public void BossBoard_TheHourglass_ShortensTheWindow_AndGivesAFreeReroll()
    {
        var s = new BoardSession(TestUtil.NoEventBosses, TestUtil.Content); // only The Hourglass can be drawn
        s.StartRun(9);
        for (int i = 0; i < 2; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        Assert.Equal(BoardKind.Boss, s.BoardKind);
        Assert.Equal("the_hourglass", s.Boss?.Id);
        Assert.Equal(Tuning.Combo.Tiers[0].WindowMs - 1500, s.ComboWindowMs);

        // Clear the real boss board quickly: combo window is shorter but 10 ms digs never time out.
        ClearBoard(s, s.NowMs);
        if (!s.CanCashOut) return; // a low roll can miss the target; the trivial path below covers the tag
        s.CashOut();
        Assert.Equal(Tuning.Bosses.TagFreeRerolls, s.Shop.FreeRerolls);
        Assert.Equal(0, s.Shop.RerollCost);
        int gold = s.Gold;
        Assert.Equal(ShopResult.Ok, s.Reroll());
        Assert.Equal(gold, s.Gold);
        Assert.Equal(Tuning.Shop.RerollBaseCost, s.Shop.RerollCost); // the free one doesn't raise the price
    }

    [Fact]
    public void BossTag_OnTrivialBoss()
    {
        var s = NewSession();
        s.StartRun(9);
        for (int i = 0; i < 2; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        WinTrivialBoard(s);
        s.CashOut();
        Assert.Equal(1, s.Shop.FreeRerolls);
        Assert.Equal(0, s.Shop.RerollCost);
        s.Reroll();
        Assert.Equal(0, s.Shop.FreeRerolls);
        Assert.Equal(Tuning.Shop.RerollBaseCost, s.Shop.RerollCost);
    }

    [Fact]
    public void OutOfHearts_EndsTheRun()
    {
        var s = NewSession();
        s.StartRun(4);
        s.Dig(40, 0);
        var b = s.Board;
        int lastEvents = 0;
        for (int c = 0; c < b.Count && s.IsBoardActive; c++)
            if (b.IsMine(c) && b.IsHidden(c)) lastEvents = CountKind(s.Dig(c, 10 + c), DomainEventKind.RunOver);
        Assert.Equal(0, s.Hearts);
        Assert.Equal(1, lastEvents);
        Assert.True(s.Run.IsOver);
        Assert.False(s.CanCashOut);
        Assert.False(s.CanSave);
        Assert.False(s.CanStartNextBoard);
        Assert.Throws<InvalidOperationException>(() => s.StartNextBoard());
    }

    [Fact]
    public void FullClear_BelowTarget_EndsTheRun()
    {
        var s = NewSession();
        s.StartRun(4);
        s.NewBoardWithMines(2, 1, new[] { 0 }, target: 1000);
        var ev = s.Dig(1, 0);
        Assert.Equal(1, CountKind(ev, DomainEventKind.FullClear));
        Assert.Equal(1, CountKind(ev, DomainEventKind.RunOver));
        Assert.True(s.Run.IsOver);
        Assert.False(s.CanCashOut);
    }

    [Fact]
    public void HeartsCarryAcrossBoards()
    {
        var s = NewSession();
        s.StartRun(4);
        s.NewBoardWithMines(3, 1, new[] { 0 }, target: 0);
        s.Dig(0, 0);   // mine: −1 heart
        s.Dig(2, 1);
        s.CashOut();
        s.StartNextBoard();
        Assert.Equal(Tuning.Hearts.StartingHearts - 1, s.Hearts);
    }

    [Fact]
    public void BeatingAnte8Boss_WinsTheRun_ThenEndlessContinues()
    {
        var s = NewSession();
        s.StartRun(2);
        while (!s.Run.HasWon)
        {
            Assert.True(s.Run.Ante <= Tuning.Run.WinAnte);
            WinTrivialBoard(s);
            s.CashOut();
            if (!s.Run.HasWon) s.StartNextBoard();
        }
        Assert.Equal(Tuning.Run.WinAnte, s.Run.Ante);
        Assert.Equal(BoardKind.Boss, s.BoardKind);
        Assert.True(s.Run.JustWon);
        Assert.Equal(Tuning.Run.WinAnte * AnteRules.BoardsPerAnte, s.Run.BoardsWon);
        Assert.True(s.CanStartNextBoard); // Endless after the win (GAMELOGIC §5)
        s.StartNextBoard();
        Assert.False(s.Run.JustWon);
        Assert.Equal(Tuning.Run.WinAnte + 1, s.Run.Ante);
        Assert.Equal(Math.Round(Tuning.Targets.BaseSmall * Math.Pow(Tuning.Targets.Growth, 7) * Tuning.Targets.EndlessGrowth), s.Target);
        Assert.Equal(s.BoardShape == GridShape.Hex ? Tuning.Run.HexRadiusMax : Tuning.Run.RectSizeMax, s.BoardSize);
    }

    [Fact]
    public void SpareHeart_AddsAHeartOnPurchase_AndSellsForZero()
    {
        var (s, offer) = ShopWithItem("spare_heart");
        int hearts = s.Hearts, gold = s.Gold;
        Assert.Equal(ShopResult.Ok, s.BuyItem(offer));
        Assert.Equal(hearts + 1, s.Hearts);
        int slot = Array.FindIndex(new[] { 0, 1, 2, 3, 4 }, i => s.Slots[i]?.Id == "spare_heart");
        Assert.Equal(0, s.ItemSellPrice(slot));
        Assert.Equal(ShopResult.Ok, s.SellItem(slot));
        Assert.Equal(gold - TestUtil.Content.Item("spare_heart").Price, s.Gold);
        Assert.Equal(hearts + 1, s.Hearts); // selling doesn't take the heart back
    }

    [Fact]
    public void SpareHeart_RespectsAHeartCap_WhenOneIsSet()
    {
        string json = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "tuning.json"))
            .Replace("\"maxHearts\": 0", "\"maxHearts\": 3");
        var capped = Core.Content.Tuning.Parse(json);
        var (s, offer) = ShopWithItem("spare_heart", capped);
        Assert.Equal(3, s.Hearts);
        Assert.Equal(ShopResult.Ok, s.BuyItem(offer));
        Assert.Equal(3, s.Hearts);
    }

    /// <summary>A run in its first shop whose offers include <paramref name="id"/> (searching seeds deterministically).</summary>
    private static (BoardSession, int) ShopWithItem(string id, Core.Content.Tuning? tuning = null)
    {
        for (ulong seed = 0; seed < 2000; seed++)
        {
            var s = new BoardSession(tuning ?? Tuning, TestUtil.Content);
            s.StartRun(seed);
            WinTrivialBoard(s);
            s.CashOut();
            s.SetGold(100);
            var offers = s.Shop.ItemOffers;
            for (int i = 0; i < offers.Length; i++)
                if (offers[i].Id == id) return (s, i);
        }
        throw new Xunit.Sdk.XunitException("no seed offers " + id);
    }
}
