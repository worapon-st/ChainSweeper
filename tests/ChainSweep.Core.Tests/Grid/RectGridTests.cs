using System;
using ChainSweep.Core.Grid;
using Xunit;

namespace ChainSweep.Core.Tests.Grid;

public sealed class RectGridTests
{
    [Fact]
    public void NeighbourCounts_CornerEdgeInterior()
    {
        var g = new RectGrid(9, 7);
        Assert.Equal(63, g.Count);
        Assert.Equal(3, g.Neighbours(g.CellAt(0, 0)!.Value).Length);
        Assert.Equal(3, g.Neighbours(g.CellAt(8, 6)!.Value).Length);
        Assert.Equal(5, g.Neighbours(g.CellAt(4, 0)!.Value).Length);
        Assert.Equal(5, g.Neighbours(g.CellAt(0, 3)!.Value).Length);
        Assert.Equal(8, g.Neighbours(g.CellAt(4, 3)!.Value).Length);
    }

    [Fact]
    public void Neighbours_AreSymmetricAndDistinct()
    {
        var g = new RectGrid(6, 5);
        for (int c = 0; c < g.Count; c++)
        {
            var ns = g.Neighbours(c);
            for (int i = 0; i < ns.Length; i++)
            {
                Assert.NotEqual(c, ns[i]);
                Assert.Equal(1, Math.Max(Math.Abs(g.Coords(ns[i]).a - g.Coords(c).a), Math.Abs(g.Coords(ns[i]).b - g.Coords(c).b)));
                Assert.True(g.Neighbours(ns[i]).Contains(c));
                for (int j = i + 1; j < ns.Length; j++) Assert.NotEqual(ns[i], ns[j]);
            }
        }
    }

    [Fact]
    public void CoordsRoundTripAndBounds()
    {
        var g = new RectGrid(5, 4);
        for (int c = 0; c < g.Count; c++)
        {
            var (x, y) = g.Coords(c);
            Assert.Equal(c, g.CellAt(x, y));
        }
        Assert.Null(g.CellAt(-1, 0));
        Assert.Null(g.CellAt(5, 0));
        Assert.Null(g.CellAt(0, 4));
    }

    [Fact]
    public void IsEdge()
    {
        var g = new RectGrid(4, 4);
        Assert.True(g.IsEdge(g.CellAt(0, 2)!.Value));
        Assert.True(g.IsEdge(g.CellAt(3, 3)!.Value));
        Assert.False(g.IsEdge(g.CellAt(1, 1)!.Value));
        Assert.False(g.IsEdge(g.CellAt(2, 2)!.Value));
    }

    [Fact]
    public void CellId_ConvertsToIndex()
    {
        CellId id = 7;
        int i = id;
        Assert.Equal(7, i);
    }
}
