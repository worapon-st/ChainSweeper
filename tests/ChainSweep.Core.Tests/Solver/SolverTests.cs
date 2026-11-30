using System.IO;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Content;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Solver;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Solver;

public sealed class SolverTests
{
    private static LogicSolver SolverFor(IGrid g) =>
        new(g.Count, g.MaxDegree, TestUtil.Tuning.Solver.MaxEnumerationCells, TestUtil.Tuning.Solver.MaxEnumerationNodes);

    private static bool Solve(int startX, int startY, params string[] rows)
    {
        var (w, h, mines) = Parse(rows);
        var g = new RectGrid(w, h);
        var b = BoardState.FromMines(g, mines);
        var solver = SolverFor(g);
        bool ok = solver.CanClearFrom(b, startY * w + startX);
        Assert.Equal(0, solver.SoundnessViolations);
        return ok;
    }

    [Fact]
    public void ForcedFiftyFifty_IsNotClearable()
    {
        Assert.False(Solve(0, 0,
            "..",
            "..",
            "..",
            "*."));
    }

    [Fact]
    public void SingleCellRules_Clear()
    {
        Assert.True(Solve(2, 0,
            ".....",
            ".....",
            "*****"));
        Assert.True(Solve(3, 0,
            "....",
            "....",
            "*..."));
    }

    [Fact]
    public void OneTwoOnePattern_NeedsSubsetOrEnumeration()
    {
        // Classic 1-2-1 against a wall: the mines sit under the 1s.
        Assert.True(Solve(2, 0,
            ".....",
            ".....",
            ".*.*.",
            "....."));
    }

    [Fact]
    public void GlobalMineCount_ResolvesInterior()
    {
        // Every hidden cell is enclosed; only the total mine count tells the isolated pocket is safe.
        Assert.True(Solve(0, 0,
            "...*.",
            "...**",
            "....."));
    }

    [Fact]
    public void Solver_IsSoundOnRandomBoards()
    {
        string json = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "data", "tuning.json"))
            .Replace("\"noGuess\": true", "\"noGuess\": false");
        var tuning = ChainSweep.Core.Content.Tuning.Parse(json);
        Assert.False(tuning.Generation.NoGuess);

        int solvable = 0, total = 0;
        foreach (var (w, h, d) in new[] { (9, 9, 0.12), (12, 12, 0.15), (16, 16, 0.20), (16, 16, 0.25) })
        {
            var g = new RectGrid(w, h);
            var gen = new Generator(g.Count, g.MaxDegree, tuning);
            var check = SolverFor(g);
            for (int seed = 0; seed < 150; seed++)
            {
                var b = new BoardState(g);
                b.ResetCells();
                var rng = RngStreams.ForBoard((ulong)seed, w, (int)(d * 100));
                int start = rng.NextInt(g.Count);
                gen.Generate(b, d, start, rng);
                if (check.CanClearFrom(b, start)) solvable++;
                total++;
            }
            Assert.Equal(0, check.SoundnessViolations);
        }
        // Sanity: the solver isn't trivially pessimistic.
        Assert.True(solvable > total / 4, $"only {solvable}/{total} random boards judged clearable");
    }

    [Theory]
    [InlineData(9, 9, 0.12, 200)]
    [InlineData(12, 12, 0.15, 100)]
    [InlineData(16, 16, 0.20, 100)]
    public void GeneratedBoards_AreNoGuess(int w, int h, double density, int seeds)
    {
        var g = new RectGrid(w, h);
        var gen = new Generator(g.Count, g.MaxDegree, TestUtil.Tuning);
        var check = SolverFor(g);
        int expectedMines = (int)System.Math.Round(g.Count * density, System.MidpointRounding.AwayFromZero);
        for (int seed = 1; seed <= seeds; seed++)
        {
            var b = new BoardState(g);
            b.ResetCells();
            int start = g.CellAt(w / 2, h / 2)!.Value;
            var result = gen.Generate(b, density, start, RngStreams.ForBoard((ulong)seed, 1, 0));
            Assert.Equal(expectedMines, result.MineCount); // 300 attempts are plenty at these densities
            Assert.True(check.CanClearFrom(b, start));
            Assert.Equal(0, b.NumberAt(start));
        }
        Assert.Equal(0, check.SoundnessViolations);
    }
}
