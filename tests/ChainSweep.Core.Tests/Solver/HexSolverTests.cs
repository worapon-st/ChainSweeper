using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Solver;
using Xunit;

namespace ChainSweep.Core.Tests.Solver;

/// <summary>The no-guess solver and generator on hex boards (GAMELOGIC §4.2: same algorithms over IGrid neighbours).</summary>
public sealed class HexSolverTests
{
    private static LogicSolver SolverFor(IGrid g) =>
        new(g.Count, g.MaxDegree, TestUtil.Tuning.Solver.MaxEnumerationCells, TestUtil.Tuning.Solver.MaxEnumerationNodes);

    private static bool Solve(int radius, (int q, int r) start, params (int q, int r)[] mines)
    {
        var g = new HexGrid(radius);
        var cells = new int[mines.Length];
        for (int i = 0; i < mines.Length; i++) cells[i] = g.CellAt(mines[i].q, mines[i].r)!.Value;
        var b = BoardState.FromMines(g, cells);
        var solver = SolverFor(g);
        bool ok = solver.CanClearFrom(b, g.CellAt(start.q, start.r)!.Value);
        Assert.Equal(0, solver.SoundnessViolations);
        return ok;
    }

    [Fact]
    public void OneMineAroundTheStart_IsAGuess()
    {
        // Radius 1, start in the middle: a 1 with six equal unknowns.
        Assert.False(Solve(1, (0, 0), (1, 0)));
    }

    [Fact]
    public void ACascadeFromACorner_Clears()
    {
        Assert.True(Solve(2, (-2, 2), (2, -2)));
    }

    [Fact]
    public void SingleCellAndSubsetRules_FindAnInnerMine()
    {
        // The mine next to the centre is boxed in by numbers once the far side has cascaded.
        Assert.True(Solve(3, (-3, 3), (1, -1)));
        Assert.True(Solve(3, (-3, 3), (2, -2), (0, -2)));
    }

    [Fact]
    public void TwoMinesOnARadius1Rim_AreAGuess_ButAFullRimIsNot()
    {
        // Radius 1 from the centre: a 2 over six rim cells can't be placed; a 6 means every rim cell is a mine
        // (the solver then has nothing left to open and the board is clear).
        Assert.False(Solve(1, (0, 0), (1, 0), (-1, 0)));
        Assert.True(Solve(1, (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1)));
    }

    [Fact]
    public void Solver_IsSoundOnRandomHexBoards()
    {
        var tuning = TestUtil.TuningWith(("\"noGuess\": true", "\"noGuess\": false"));
        int solvable = 0, total = 0;
        foreach (var (radius, d) in new[] { (5, 0.15), (8, 0.21), (8, 0.25) })
        {
            var g = new HexGrid(radius);
            var gen = new Generator(g.Count, g.MaxDegree, tuning);
            var check = SolverFor(g);
            for (int seed = 0; seed < 100; seed++)
            {
                var b = new BoardState(g);
                b.ResetCells();
                var rng = RngStreams.ForBoard((ulong)seed, radius, (int)(d * 100));
                int start = rng.NextInt(g.Count);
                gen.Generate(b, d, start, rng);
                if (check.CanClearFrom(b, start)) solvable++;
                total++;
            }
            Assert.Equal(0, check.SoundnessViolations);
        }
        Assert.True(solvable > total / 10, $"only {solvable}/{total} random hex boards judged clearable");
    }

    /// <summary>
    /// GAMELOGIC §11.1 sizes and densities: Ante 2 Small (R5, 15%), R6 at 18%, the largest run board (R8 at the 23% hex
    /// cap, The Hive). 400 boards in all, each checked again by a separate solver from the start tile.
    /// </summary>
    [Theory]
    [InlineData(5, 0.15, 150)]
    [InlineData(6, 0.18, 100)]
    [InlineData(8, 0.21, 100)]
    [InlineData(8, 0.23, 50)]
    public void GeneratedHexBoards_AreNoGuess(int radius, double density, int seeds)
    {
        var g = new HexGrid(radius);
        var gen = new Generator(g.Count, g.MaxDegree, TestUtil.Tuning);
        var check = SolverFor(g);
        int expectedMines = (int)System.Math.Round(g.Count * density, System.MidpointRounding.AwayFromZero);
        for (int seed = 1; seed <= seeds; seed++)
        {
            var b = new BoardState(g);
            b.ResetCells();
            int start = g.CentreCell;
            var result = gen.Generate(b, density, start, RngStreams.ForBoard((ulong)seed, 2, 0));
            Assert.Equal(expectedMines, result.MineCount); // no density fallback needed at these sizes
            Assert.True(check.CanClearFrom(b, start));
            Assert.Equal(0, b.NumberAt(start));
            foreach (int n in g.Neighbours(start)) Assert.False(b.IsMine(n));
        }
        Assert.Equal(0, check.SoundnessViolations);
    }
}
