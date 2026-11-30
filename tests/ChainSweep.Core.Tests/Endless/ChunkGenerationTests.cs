using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Endless;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Solver;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Endless;

/// <summary>ARCHITECTURE §15 (M8): the field is a pure function of the seed, and chunks are no-guess across borders.</summary>
public sealed class ChunkGenerationTests
{
    private static int Size => Tuning.Endless.ChunkSize;

    private static void AssertSameLayout(ChunkLayout a, ChunkLayout b)
    {
        Assert.Equal(a.Coord, b.Coord);
        Assert.Equal(a.Mines, b.Mines);
        Assert.Equal(a.Numbers, b.Numbers);
        Assert.Equal(a.CacheCell, b.CacheCell);
        Assert.Equal(a.CacheRolls, b.CacheRolls);
        Assert.Equal(a.Failed, b.Failed);
    }

    private static int Local(int wx, int wy)
    {
        var c = ChunkCoord.OfTile(wx, wy, Size);
        return (wy - c.Y * Size) * Size + (wx - c.X * Size);
    }

    [Fact]
    public void Generator_IsPure_WhateverOrderOrInstance()
    {
        var coords = new List<ChunkCoord>();
        for (int y = -3; y <= 3; y++) for (int x = -3; x <= 3; x++) coords.Add(new ChunkCoord(x, y));
        var g1 = new ChunkGenerator(Tuning);
        var first = new Dictionary<ChunkCoord, ChunkLayout>();
        foreach (var c in coords) first[c] = g1.Generate(77, c);
        var g2 = new ChunkGenerator(Tuning);
        for (int i = coords.Count - 1; i >= 0; i--) AssertSameLayout(first[coords[i]], g2.Generate(77, coords[i]));
        // Shuffled and interleaved with another seed on the same instance: its buffers carry no state.
        var order = coords.ToArray();
        new Random(5).Shuffle(order);
        foreach (var c in order)
        {
            g2.Generate(78, c);
            AssertSameLayout(first[c], g2.Generate(77, c));
        }
    }

    [Fact]
    public void Generator_DifferentSeedsOrCoords_Differ()
    {
        var g = new ChunkGenerator(Tuning);
        Assert.NotEqual(g.Generate(1, new ChunkCoord(2, 0)).Mines, g.Generate(2, new ChunkCoord(2, 0)).Mines);
        Assert.NotEqual(g.Generate(1, new ChunkCoord(2, 0)).Mines, g.Generate(1, new ChunkCoord(0, 2)).Mines);
    }

    [Fact]
    public void Numbers_MatchTheStitchedWorld()
    {
        var g = new ChunkGenerator(Tuning);
        var w = new Dictionary<ChunkCoord, ChunkLayout>();
        for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) w[new(x, y)] = g.Generate(9, new(x, y));
        bool Mine(int wx, int wy) => w[ChunkCoord.OfTile(wx, wy, Size)].Mines[Local(wx, wy)];
        for (int wy = -Size; wy < 2 * Size; wy++)
        {
            for (int wx = -Size; wx < 2 * Size; wx++)
            {
                int n = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if ((dx | dy) != 0 && Mine(wx + dx, wy + dy)) n++;
                Assert.Equal(n, w[ChunkCoord.OfTile(wx, wy, Size)].Numbers[Local(wx, wy)]);
            }
        }
    }

    [Fact]
    public void Manager_SameWorld_InAnyExplorationOrder()
    {
        var a = new ChunkManager(Tuning, 123);
        var b = new ChunkManager(Tuning, 123);
        var coords = new List<ChunkCoord>();
        for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++) coords.Add(new(x, y));
        foreach (var c in coords) a.EnsureLoaded(c);
        var shuffled = coords.ToArray();
        new Random(3).Shuffle(shuffled);
        foreach (var c in shuffled) b.EnsureLoaded(c);
        for (int wy = -4 * Size; wy < 5 * Size; wy++)
        {
            for (int wx = -4 * Size; wx < 5 * Size; wx++)
            {
                Assert.True(a.TryReadTile(wx, wy, out var fa, out int na));
                Assert.True(b.TryReadTile(wx, wy, out var fb, out int nb));
                Assert.Equal(fa, fb);
                Assert.Equal(na, nb);
            }
        }
    }

    [Fact]
    public void Prefetcher_GivesTheSameLayouts_AsBuildingOnTheSpot()
    {
        using var p = new ChunkPrefetcher(Tuning, 55, threads: 2);
        for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) p.Request(new(x, y));
        p.WaitIdle();
        Assert.Equal(25, p.ReadyCount);
        var g = new ChunkGenerator(Tuning);
        for (int y = -2; y <= 2; y++)
        {
            for (int x = -2; x <= 2; x++)
            {
                Assert.True(p.TryTake(new(x, y), out var l));
                AssertSameLayout(g.Generate(55, new(x, y)), l);
            }
        }
    }

    [Fact]
    public void OriginStart_IsMineFreeZero_AndCachesSitOnEvenChunks()
    {
        var g = new ChunkGenerator(Tuning);
        int s = ChunkGenerator.StartLocal(Size);
        for (ulong seed = 0; seed < 20; seed++)
        {
            var o = g.Generate(seed, new(0, 0));
            Assert.Equal(0, o.Numbers[s]);
            Assert.False(o.Mines[s]);
        }
        Assert.True(g.Generate(1, new(2, -4)).CacheCell >= 0);
        Assert.Equal(-1, g.Generate(1, new(1, 0)).CacheCell);
        var c = g.Generate(1, new(0, 2));
        Assert.False(c.Mines[c.CacheCell]);
    }

    [Fact]
    public void Density_FollowsGamelogic13()
    {
        var t = Tuning.Endless;
        Assert.Equal(t.DensityBase, ChunkGenerator.Density(t, new(0, 0)), 9);
        Assert.Equal(t.DensityBase + 10 * t.DensityPerChunk, ChunkGenerator.Density(t, new(-10, 3)), 9);
        Assert.Equal(t.DensityMax, ChunkGenerator.Density(t, new(500, 0)), 9);
    }

    /// <summary>
    /// Independent of the generator's own window: stitch 5 × 5 chunks into one big rect board, open a neighbour's
    /// frontier band (or the start tile), and ask the solver to clear the chunk. Every chunk the generator accepted
    /// must pass from every side; the origin must also pass from the start tile.
    /// </summary>
    [Fact]
    public void AcceptedChunks_AreNoGuess_FromEverySide_ManySeeds()
    {
        int n = 5 * Size, band = Tuning.Endless.FrontierBand;
        var grid = new RectGrid(n, n);
        var solver = new LogicSolver(grid.Count, grid.MaxDegree, Tuning.Solver.MaxEnumerationCells, Tuning.Solver.MaxEnumerationNodes);
        var rim = new bool[grid.Count];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) rim[y * n + x] = x == 0 || y == 0 || x == n - 1 || y == n - 1;
        var target = new bool[grid.Count];
        int accepted = 0, failedChunks = 0;
        var gen = new ChunkGenerator(Tuning);
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var w = new Dictionary<ChunkCoord, ChunkLayout>();
            for (int cy = -2; cy <= 2; cy++) for (int cx = -2; cx <= 2; cx++) w[new(cx, cy)] = gen.Generate(seed, new(cx, cy));
            var mines = new List<int>();
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int wx = x - 2 * Size, wy = y - 2 * Size;
                    if (w[ChunkCoord.OfTile(wx, wy, Size)].Mines[Local(wx, wy)]) mines.Add(y * n + x);
                }
            }
            var board = BoardState.FromMines(grid, mines.ToArray());
            for (int cy = -1; cy <= 1; cy++)
            {
                for (int cx = -1; cx <= 1; cx++)
                {
                    if (w[new(cx, cy)].Failed) { failedChunks++; continue; }
                    accepted++;
                    int ox = (cx + 2) * Size, oy = (cy + 2) * Size;
                    Array.Clear(target);
                    for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) target[(oy + y) * n + ox + x] = true;
                    for (int side = 0; side < 4; side++)
                    {
                        var opened = new List<int>();
                        for (int i = 0; i < Size; i++)
                        {
                            for (int d = 0; d < band; d++)
                            {
                                int x, y;
                                switch (side)
                                {
                                    case 0: x = ox - band + d; y = oy + i; break;
                                    case 1: x = ox + Size + d; y = oy + i; break;
                                    case 2: x = ox + i; y = oy - band + d; break;
                                    default: x = ox + i; y = oy + Size + d; break;
                                }
                                opened.Add(y * n + x);
                            }
                        }
                        Assert.True(Clears(solver, board, target, rim, opened), $"seed {seed} chunk ({cx},{cy}) side {side}");
                    }
                    if (cx == 0 && cy == 0)
                    {
                        int s = ChunkGenerator.StartLocal(Size);
                        Assert.True(Clears(solver, board, target, rim, new List<int> { (oy + s / Size) * n + ox + s % Size }), $"seed {seed} start");
                    }
                }
            }
        }
        Assert.True(accepted > 70, $"accepted {accepted}, failed {failedChunks}");
    }

    private static bool Clears(LogicSolver solver, BoardState board, bool[] target, bool[] rim, List<int> opened)
    {
        foreach (int c in opened) board.SetFlag(c, board.IsMine(c) ? CellFlags.Revealed | CellFlags.Defused : CellFlags.Revealed);
        bool ok = solver.CanClearRegion(board, target, rim);
        foreach (int c in opened) board.ClearFlag(c, CellFlags.Revealed | CellFlags.Defused);
        return ok;
    }

    /// <summary>Generation failures (kept and counted) stay rare near the start, where every run begins.</summary>
    [Fact]
    public void FailureRate_NearTheStart_IsLow()
    {
        var g = new ChunkGenerator(Tuning);
        int failed = 0, total = 0;
        for (ulong seed = 0; seed < 10; seed++)
            for (int cy = -2; cy <= 2; cy++)
                for (int cx = -2; cx <= 2; cx++, total++)
                    if (g.Generate(seed, new(cx, cy)).Failed) failed++;
        Assert.True(failed * 4 < total, $"{failed}/{total} failed");
    }
}
