using ChainSweep.Core.Combo;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Combo;

public sealed class ComboTests
{
    // A row of isolated numbered cells: each dig reveals exactly one safe tile (one action, no cascade).
    private static BoardSession Strip() => Session(
        "*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*.*",
        ".............................................");

    private static int Safe(BoardSession s, int i) => Cell(s, 1 + 2 * i, 0);

    [Theory]
    [InlineData(0, 5000)]
    [InlineData(4, 5000)]
    [InlineData(5, 4500)]
    [InlineData(9, 4500)]
    [InlineData(10, 4000)]
    [InlineData(19, 4000)]
    [InlineData(20, 3500)]
    [InlineData(39, 3500)]
    [InlineData(40, 3000)]
    [InlineData(500, 3000)]
    public void WindowTable(int combo, double windowMs)
    {
        Assert.Equal(windowMs, new ComboRules(TestUtil.Tuning.Combo).WindowMs(combo, 0));
    }

    [Fact]
    public void WindowModifiers_AreClamped()
    {
        var r = new ComboRules(TestUtil.Tuning.Combo);
        Assert.Equal(6000, r.WindowMs(0, 1000));
        Assert.Equal(8000, r.WindowMs(0, 10_000));
        Assert.Equal(1500, r.WindowMs(40, -10_000));
    }

    [Fact]
    public void Timestamps_JudgeTheWindow_NotTheFrame()
    {
        var s = Strip();
        s.Dig(Safe(s, 0), 0);
        // No Tick in between: the click timestamp alone decides.
        s.Dig(Safe(s, 1), 4999);
        Assert.Equal(2, s.ComboCount);
        var ev = s.Dig(Safe(s, 2), 4999 + 5001);
        Assert.Equal(ComboBreakReason.Timeout, First(ev, DomainEventKind.ComboBroken).BreakReason);
        Assert.Equal(1, s.ComboCount); // broke on time, then this dig starts a new combo
    }

    [Fact]
    public void Tick_DrainsOnlyTheRemainderAfterTimestampedInput()
    {
        var s = Strip();
        s.Tick(16);                    // NowMs = 16
        s.Dig(Safe(s, 0), 16 + 10);    // click 10 ms into the next frame
        s.Tick(16);                    // NowMs = 32 → 6 ms drained since the click
        Assert.Equal(5000 - 6, s.ComboRemainingMs, 6);
    }

    [Fact]
    public void Tick_BreaksOnTimeout()
    {
        var s = Strip();
        s.Dig(Safe(s, 0), 0);
        Assert.Equal(0, s.Tick(4999).Length);
        Assert.Equal(1, s.ComboCount);
        var ev = s.Tick(2);
        Assert.Equal(ComboBreakReason.Timeout, First(ev, DomainEventKind.ComboBroken).BreakReason);
        Assert.Equal(0, s.ComboCount);
    }

    [Fact]
    public void Paused_TickZero_DoesNotDrain()
    {
        var s = Strip();
        s.Dig(Safe(s, 0), 0);
        for (int i = 0; i < 1000; i++) s.Tick(0);
        Assert.Equal(5000, s.ComboRemainingMs);
    }

    [Fact]
    public void Flags_NeitherBreakNorRefill()
    {
        var s = Strip();
        s.Dig(Safe(s, 0), 0);
        s.Flag(Cell(s, 0, 0), 3000);
        s.Flag(Cell(s, 0, 0), 3500);
        Assert.Equal(1, s.ComboCount);
        Assert.Equal(1500, s.ComboRemainingMs, 6);   // not refilled
        var ev = s.Tick(5001);
        Assert.Equal(ComboBreakReason.Timeout, First(ev, DomainEventKind.ComboBroken).BreakReason);
    }

    [Fact]
    public void DeadClick_BreaksCombo()
    {
        var s = Strip();
        s.Dig(Safe(s, 0), 0);
        s.Dig(Safe(s, 1), 100);
        var ev = s.Dig(Safe(s, 1), 200);   // revealed 2 with no flags around → cannot chord
        Assert.Equal(1, CountKind(ev, DomainEventKind.DeadClick));
        Assert.Equal(ComboBreakReason.DeadClick, First(ev, DomainEventKind.ComboBroken).BreakReason);
        Assert.Equal(0, s.ComboCount);
    }

    [Fact]
    public void ComboCountsUp_MultUsesComboAfter_TierEvents()
    {
        var s = Strip();
        for (int i = 0; i < 12; i++)
        {
            var ev = s.Dig(Safe(s, i), i * 100);
            var scored = First(ev, DomainEventKind.ActionScored);
            Assert.Equal(i + 1, scored.Combo);
            Assert.Equal(1 + 0.5 * (i + 1), s.LastLedger.Mult);
            int tiers = CountKind(ev, DomainEventKind.ComboTierReached);
            Assert.Equal(i + 1 == 5 || i + 1 == 10 ? 1 : 0, tiers);
            Assert.Equal(s.ComboRules.WindowMs(i + 1, 0), First(ev, DomainEventKind.ComboChanged).WindowMs);
        }
        Assert.Equal(12, s.MaxComboThisBoard);
        Assert.Equal(2, s.ComboTierIndex);
    }

    [Fact]
    public void NewBoard_ResetsCombo_FirstActionStartsAt1()
    {
        var s = Strip();
        s.Dig(Safe(s, 0), 0);
        s.Dig(Safe(s, 1), 10);
        s.NewBoard(9, 9, 0.12, 5);
        Assert.Equal(0, s.ComboCount);
        Assert.Equal(0, s.MaxComboThisBoard);
        s.Dig(Cell(s, 4, 4), 20);
        Assert.Equal(1, s.ComboCount);
    }
}
