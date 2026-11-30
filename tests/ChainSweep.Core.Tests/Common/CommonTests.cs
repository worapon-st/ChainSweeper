using ChainSweep.Core.Common;
using ChainSweep.Core.Common.Rng;
using Xunit;

namespace ChainSweep.Core.Tests.Common;

public sealed class CommonTests
{
    [Fact]
    public void Pcg32_IsDeterministicAndInRange()
    {
        var a = RngStreams.Create(42, RngStreams.Board);
        var b = RngStreams.Create(42, RngStreams.Board);
        for (int i = 0; i < 1000; i++)
        {
            int x = a.NextInt(17);
            Assert.Equal(x, b.NextInt(17));
            Assert.InRange(x, 0, 16);
            double d = a.NextDouble();
            b.NextDouble();
            Assert.InRange(d, 0.0, 0.9999999999);
        }
    }

    [Fact]
    public void Streams_AreIndependent()
    {
        Assert.NotEqual(Hash64.Combine(1, RngStreams.Board), Hash64.Combine(1, RngStreams.Shop));
        Assert.NotEqual(Hash64.Combine(1, RngStreams.Board, 1, 0), Hash64.Combine(1, RngStreams.Board, 0, 1));
        Assert.NotEqual(RngStreams.ForBoard(7, 1, 0).NextUInt(), RngStreams.ForBoard(7, 1, 1).NextUInt());
    }

    [Fact]
    public void BigScore_ExactArithmetic()
    {
        var s = BigScore.FromLong(1000) + BigScore.MultiplyFloor(115, 13.5);
        Assert.True(s.IsExact);
        Assert.Equal(2552.0, s.ToDouble());
        Assert.Equal(BigScore.FromLong(1552), BigScore.MultiplyFloor(115, 13.5));
        Assert.True(BigScore.FromLong(5) < BigScore.FromLong(6));
    }

    [Fact]
    public void BigScore_DoesNotOverflow()
    {
        var huge = BigScore.MultiplyFloor(1e200, 1e200);
        Assert.False(huge.IsExact);
        Assert.Equal("1.00e400", huge.ToDisplayString(1e9, 2));
        var sum = huge + huge;
        Assert.Equal("2.00e400", sum.ToDisplayString(1e9, 2));
        Assert.True(sum > huge);
        Assert.True(huge > BigScore.FromLong(long.MaxValue / 2));
    }

    [Fact]
    public void BigScore_DisplayFormat()
    {
        var t = TestUtil.Tuning.Display;
        Assert.Equal("1,552", BigScore.FromLong(1552).ToDisplayString(t.ScientificThreshold, t.ScientificDecimals));
        Assert.Equal("999,999,999", BigScore.FromLong(999_999_999).ToDisplayString(t.ScientificThreshold, t.ScientificDecimals));
        Assert.Equal("1.23e12", BigScore.FromLong(1_234_000_000_000).ToDisplayString(t.ScientificThreshold, t.ScientificDecimals));
        Assert.Equal("1.00e10", BigScore.FromLong(9_999_999_999).ToDisplayString(t.ScientificThreshold, t.ScientificDecimals));
    }
}
