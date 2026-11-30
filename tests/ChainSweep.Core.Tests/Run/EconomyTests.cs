using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Run;

/// <summary>GAMELOGIC §5.2, §7, §8, §9 money rules.</summary>
public sealed class EconomyTests
{
    private static ChainSweep.Core.Content.Dto.EconomyTuning E => Tuning.Economy;

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(4, 0, 0)]
    [InlineData(5, 0, 1)]
    [InlineData(14, 0, 2)]
    [InlineData(27, 0, 5)]
    [InlineData(100, 0, 5)]   // cap $5
    [InlineData(100, 5, 10)]  // Piggy Bank: cap +$5
    [InlineData(-3, 0, 0)]
    public void Interest_1Per5Held_Capped(int gold, int capBonus, int expected) =>
        Assert.Equal(expected, Economy.Interest(E, gold, capBonus));

    [Theory]
    [InlineData(999, 1000, 0)]
    [InlineData(1000, 1000, 0)]
    [InlineData(1249, 1000, 0)]
    [InlineData(1250, 1000, 1)]
    [InlineData(1999, 1000, 3)]
    [InlineData(2000, 1000, 4)]
    [InlineData(5000, 2500, 4)]
    public void Overflow_1PerExtra25PercentOfTarget(double score, double target, int expected) =>
        Assert.Equal(expected, Economy.OverflowBonus(E, score, target));

    [Fact]
    public void Overflow_HugeScoresDontWrap() => Assert.True(Economy.OverflowBonus(E, 1e300, 1000) > 0);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(9, 0)]
    [InlineData(10, 1)]
    [InlineData(39, 3)]
    public void MaxCombo_1Per10(int maxCombo, int expected) => Assert.Equal(expected, Economy.MaxComboBonus(E, maxCombo));

    [Fact]
    public void BoardRewards_SmallBigBoss()
    {
        Assert.Equal(3, Economy.BoardReward(E, BoardKind.Small));
        Assert.Equal(4, Economy.BoardReward(E, BoardKind.Big));
        Assert.Equal(5, Economy.BoardReward(E, BoardKind.Boss));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(5, 2)]
    [InlineData(7, 3)]
    [InlineData(1, 0)]
    public void SellPrice_IsHalfRoundedDown(int price, int expected) =>
        Assert.Equal(expected, Economy.SellPrice(price, Tuning.Items.SellPriceDivisor));

    [Fact]
    public void CashOut_TalliesEveryLine()
    {
        var b = Economy.CashOut(E, BoardKind.Big, fullClear: true, score: 1600, target: 1000, maxCombo: 23, tierGold: 2,
            goldBefore: 12, interestCapBonus: 0);
        Assert.Equal(new CashOutBreakdown(4, 2, 3, 2, 2, 2), b);
        Assert.Equal(15, b.Total);
    }

    [Fact]
    public void StartingGold_Is4()
    {
        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        Assert.Equal(4, s.Gold);
        s.ResetRun(9);
        Assert.Equal(4, s.Gold);
    }
}
