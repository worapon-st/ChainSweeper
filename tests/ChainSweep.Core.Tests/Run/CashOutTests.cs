using System;
using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Run;

/// <summary>Board-end payout (GAMELOGIC §5.2, §7, §9) through BoardSession.</summary>
public sealed class CashOutTests
{
    // Six isolated numbered tiles in row 0: six digs, no cascade, combo reaches 6 (NICE! at 5).
    private static readonly string[] SixDigs =
    {
        "*.*.*.*.*.*.*",
        "*************",
    };

    [Fact]
    public void FullClear_PaysTheTally_ThenOpensTheShop()
    {
        var s = Session(SixDigs);
        for (int x = 1; x < 13; x += 2) s.Dig(Cell(s, x, 0), x);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
        Assert.Equal(1, s.TierGoldThisBoard); // NICE! +$1
        Assert.True(s.CanCashOut);
        Assert.False(s.Shop.IsOpen);

        int before = s.Gold;
        var b = s.CashOut();
        Assert.Equal(Tuning.Economy.BoardRewardSmall, b.BoardReward);
        Assert.Equal(Tuning.Economy.FullClearGold, b.FullClearBonus);
        Assert.Equal(0, b.MaxComboBonus);       // max combo 6 < 10
        Assert.Equal(1, b.TierBonus);
        Assert.Equal(Economy.Interest(Tuning.Economy, before, 0), b.Interest);
        Assert.Equal(Economy.OverflowBonus(Tuning.Economy, s.BoardScore.ToDouble(), s.Target), b.OverflowBonus);
        Assert.Equal(before + b.Total, s.Gold);
        Assert.Equal(b, s.LastCashOut);
        Assert.True(s.Shop.IsOpen);
        Assert.Equal(0, s.Shop.Visit);
        Assert.False(s.CanCashOut);
        Assert.Throws<InvalidOperationException>(() => s.CashOut());
    }

    [Fact]
    public void OutOfHearts_CannotCashOut()
    {
        var s = Session(SixDigs);
        for (int i = 0; i < Tuning.Hearts.StartingHearts; i++) s.Dig(Cell(s, i, 1), i);
        Assert.Equal(BoardEndReason.OutOfHearts, s.EndReason);
        Assert.False(s.CanCashOut);
    }

    [Fact]
    public void ActiveBoard_BelowTarget_CannotCashOut()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        var (w, h, mines) = Parse(SixDigs);
        s.NewBoardWithMines(w, h, mines, target: 1_000_000);
        s.Dig(Cell(s, 1, 0), 0);
        Assert.False(s.CanCashOut);
        Assert.False(s.TargetReached);
        Assert.Throws<InvalidOperationException>(() => s.CashOut());
    }

    [Fact]
    public void EarlyCashOut_AfterReachingTarget_EndsTheBoard_WithoutFullClearGold()
    {
        // GAMELOGIC §4.3 / §5.2: Cash Out lights up at the target; pressing it ends the board.
        var s = new BoardSession(Tuning, TestUtil.Content);
        var (w, h, mines) = Parse(SixDigs);
        s.NewBoardWithMines(w, h, mines, target: 30);
        var ev = s.Dig(Cell(s, 1, 0), 0);   // a "5": (10 + 5×5) chips × 1.5 mult = 52
        Assert.Equal(1, CountKind(ev, DomainEventKind.TargetReached));
        Assert.True(s.IsBoardActive);
        Assert.True(s.CanCashOut);
        var b = s.CashOut();
        Assert.False(s.IsBoardActive);
        Assert.Equal(BoardEndReason.CashOut, s.EndReason);
        Assert.Equal(0, b.FullClearBonus);
        Assert.Equal(Tuning.Economy.BoardRewardSmall, b.BoardReward);
        Assert.True(s.Shop.IsOpen);
        Assert.Equal(0, CountKind(s.Dig(Cell(s, 3, 0), 10), DomainEventKind.CellRevealed)); // board is over
    }

    [Fact]
    public void TierGold_ResetsEachBoard_AndTargetDefaults()
    {
        var s = Session(SixDigs);
        for (int x = 1; x < 13; x += 2) s.Dig(Cell(s, x, 0), x);
        Assert.Equal(1, s.TierGoldThisBoard);
        s.NewBoard(9, 9, 0.1, 1, kind: BoardKind.Boss, target: 2500);
        Assert.Equal(0, s.TierGoldThisBoard);
        Assert.Equal(2500, s.Target);
        Assert.Equal(BoardKind.Boss, s.BoardKind);
        s.NewBoard(9, 9, 0.1, 1);
        Assert.Equal(0, s.Target); // a free board without a target
    }

    [Fact]
    public void ShopVisits_CountUpAcrossBoards()
    {
        var s = Session("*.");
        s.Dig(1, 0);
        s.CashOut();
        s.NewBoardWithMines(2, 1, new[] { 0 });
        Assert.False(s.Shop.IsOpen); // a new board closes the shop
        s.Dig(1, 0);
        s.CashOut();
        Assert.Equal(1, s.Shop.Visit);
    }
}
