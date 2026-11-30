using System;
using ChainSweep.Core.Grid;
using Xunit;

namespace ChainSweep.Core.Tests.Grid;

/// <summary>ARCHITECTURE §15 Grid row: hex neighbour counts, edges, tile count 3R² + 3R + 1 (GAMELOGIC §4.1).</summary>
public sealed class HexGridTests
{
    [Theory]
    [InlineData(1, 7)]
    [InlineData(2, 19)]
    [InlineData(5, 91)]
    [InlineData(6, 127)]
    [InlineData(8, 217)]
    public void TileCount_Is3R2Plus3RPlus1(int radius, int count)
    {
        var g = new HexGrid(radius);
        Assert.Equal(count, g.Count);
        Assert.Equal(3 * radius * radius + 3 * radius + 1, g.Count);
        Assert.Equal(count, HexGrid.CellCount(radius));
        Assert.Equal(GridShape.Hex, g.Shape);
        Assert.Equal(6, g.MaxDegree);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(8)]
    public void NeighbourCounts_SixInside_ThreeAtCorners_FourOnSides(int radius)
    {
        var g = new HexGrid(radius);
        int corners = 0, sides = 0, inside = 0;
        for (int c = 0; c < g.Count; c++)
        {
            int n = g.Neighbours(c).Length;
            if (!g.IsEdge(c)) { Assert.Equal(6, n); inside++; }
            else if (n == 3) corners++;
            else { Assert.Equal(4, n); sides++; }
        }
        Assert.Equal(6, corners);
        Assert.Equal(6 * (radius - 1), sides);
        Assert.Equal(HexGrid.CellCount(radius - 1), inside);
        Assert.Equal(6, g.Neighbours(g.CentreCell).Length);
    }

    [Fact]
    public void Neighbours_AreTheSixAxialDirections_SymmetricAndDistinct()
    {
        var g = new HexGrid(4);
        for (int c = 0; c < g.Count; c++)
        {
            var ns = g.Neighbours(c);
            var (q, r) = g.Coords(c);
            for (int i = 0; i < ns.Length; i++)
            {
                Assert.NotEqual(c, ns[i]);
                var (nq, nr) = g.Coords(ns[i]);
                int dq = nq - q, dr = nr - r;
                // GAMELOGIC §4.1: (+1,0) (−1,0) (0,+1) (0,−1) (+1,−1) (−1,+1).
                Assert.True((dq, dr) is (1, 0) or (-1, 0) or (0, 1) or (0, -1) or (1, -1) or (-1, 1), $"({dq},{dr})");
                Assert.Equal(1, g.Distance(c, ns[i]));
                Assert.True(g.Neighbours(ns[i]).Contains(c));
                for (int j = i + 1; j < ns.Length; j++) Assert.NotEqual(ns[i], ns[j]);
            }
            // Every in-bounds axial neighbour is listed.
            int expected = 0;
            foreach (var (dq, dr) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1) })
                if (g.CellAt(q + dq, r + dr) is not null) expected++;
            Assert.Equal(expected, ns.Length);
        }
    }

    [Fact]
    public void CoordsRoundTrip_AndBounds()
    {
        const int radius = 5;
        var g = new HexGrid(radius);
        for (int c = 0; c < g.Count; c++)
        {
            var (q, r) = g.Coords(c);
            Assert.True(Math.Max(Math.Abs(q), Math.Max(Math.Abs(r), Math.Abs(q + r))) <= radius);
            Assert.Equal(c, g.CellAt(q, r));
        }
        Assert.Equal(0, g.Coords(g.CentreCell).a);
        Assert.Equal(0, g.Coords(g.CentreCell).b);
        Assert.Null(g.CellAt(radius + 1, 0));
        Assert.Null(g.CellAt(0, -radius - 1));
        Assert.Null(g.CellAt(radius, radius));      // |q + r| = 2R
        Assert.Null(g.CellAt(-radius, -1));         // |q + r| = R + 1
        Assert.NotNull(g.CellAt(radius, -radius));
        Assert.NotNull(g.CellAt(-radius, radius));
        // Rows go top to bottom (IGrid.Coords: b is the row for both shapes).
        Assert.Equal(-radius, g.Coords(0).b);
        Assert.Equal(radius, g.Coords(g.Count - 1).b);
    }

    [Fact]
    public void IsEdge_IsTheOuterRing()
    {
        var g = new HexGrid(3);
        int edges = 0;
        for (int c = 0; c < g.Count; c++)
        {
            Assert.Equal(g.Ring(c) == 3, g.IsEdge(c));
            Assert.Equal(g.Ring(c), g.Distance(c, g.CentreCell));
            if (g.IsEdge(c)) edges++;
        }
        Assert.Equal(18, edges); // 6R
        Assert.False(g.IsEdge(g.CentreCell));
        Assert.True(g.IsEdge(g.CellAt(3, -3)!.Value));
        Assert.True(g.IsEdge(g.CellAt(0, 3)!.Value));
        Assert.False(g.IsEdge(g.CellAt(1, 1)!.Value));
    }

    [Fact]
    public void Distance_Radius2_Is19Hexes_AndHalfColumnsOrderTheRow()
    {
        // GAMELOGIC §10.2 Fog: radius 2 is 19 hexes.
        var g = new HexGrid(4);
        int within = 0;
        for (int c = 0; c < g.Count; c++) if (g.Distance(g.CentreCell, c) <= 2) within++;
        Assert.Equal(19, within);
        // HalfColumn: 2q + r, so a row reads left to right and the row below is offset by half a tile.
        Assert.Equal(0, g.HalfColumn(g.CentreCell));
        Assert.Equal(2, g.HalfColumn(g.CellAt(1, 0)!.Value));
        Assert.Equal(1, g.HalfColumn(g.CellAt(0, 1)!.Value));
        Assert.Equal(-1, g.HalfColumn(g.CellAt(0, -1)!.Value));
    }

    [Fact]
    public void RectGrid_AnswersTheSameGeometryQuestions()
    {
        var g = new RectGrid(5, 4);
        Assert.Equal(GridShape.Rect, g.Shape);
        Assert.Equal(g.CellAt(2, 2), g.CentreCell);
        Assert.Equal(2, g.Distance(g.CellAt(0, 0)!.Value, g.CellAt(2, 1)!.Value)); // Chebyshev
        Assert.Equal(6, g.HalfColumn(g.CellAt(3, 1)!.Value));
    }
}
