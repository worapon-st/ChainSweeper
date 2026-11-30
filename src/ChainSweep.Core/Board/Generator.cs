using System;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Content;
using ChainSweep.Core.Solver;

namespace ChainSweep.Core.Board;

/// <summary>
/// No-guess board generation (GAMELOGIC §4.2, ARCHITECTURE.md §10.1). Runs on the first dig because it
/// needs the start cell. Buffers are allocated once per board size.
/// </summary>
public sealed class Generator
{
    private readonly Tuning _tuning;
    private readonly LogicSolver _solver;
    private readonly int[] _candidates;
    private readonly bool[] _safeZone;

    public Generator(int cellCount, int maxDegree, Tuning tuning)
    {
        _tuning = tuning;
        _solver = new LogicSolver(cellCount, maxDegree, tuning.Solver.MaxEnumerationCells, tuning.Solver.MaxEnumerationNodes);
        _candidates = new int[cellCount];
        _safeZone = new bool[cellCount];
    }

    public LogicSolver Solver => _solver;

    /// <param name="noGuess">The run's no-guess rule (Gambler Kit: false). Applies only when generation.noGuess is on.</param>
    public GenerationResult Generate(BoardState board, double density, int firstCell, Pcg32 rng, bool noGuess = true)
    {
        if (board.Count != _candidates.Length) throw new ArgumentException("Generator sized for a different board.", nameof(board));
        var gen = _tuning.Generation;
        var grid = board.Grid;

        // GAMELOGIC §4.2.1: the start tile and its neighbours are mine-free, so the first dig is a 0.
        Array.Clear(_safeZone);
        _safeZone[firstCell] = true;
        foreach (int n in grid.Neighbours(firstCell)) _safeZone[n] = true;
        int available = 0;
        for (int c = 0; c < board.Count; c++)
            if (!_safeZone[c]) available++;

        int attempts = 0;
        double d = density;
        while (true)
        {
            int mineCount = (int)Math.Round(board.Count * d, MidpointRounding.AwayFromZero);
            mineCount = Math.Clamp(mineCount, 0, available);
            for (int a = 0; a < gen.MaxAttempts; a++)
            {
                attempts++;
                PlaceMines(board, mineCount, rng);
                // GAMELOGIC §4.2.3; §4.2.4: the Gambler Kit turns the check off (RunRules.NoGuess).
                if (!gen.NoGuess || !noGuess || mineCount == 0 || _solver.CanClearFrom(board, firstCell))
                {
                    board.IsGenerated = true;
                    return new GenerationResult(attempts, d, mineCount);
                }
            }
            // GAMELOGIC §4.2.3: after maxAttempts, lower the density and retry.
            d = Math.Max(0, d - gen.DensityStepOnFail);
        }
    }

    /// <summary>Partial Fisher–Yates over the non-safe cells: O(mines) swaps.</summary>
    private void PlaceMines(BoardState board, int mineCount, Pcg32 rng)
    {
        board.ClearMines();
        int n = 0;
        for (int c = 0; c < board.Count; c++)
            if (!_safeZone[c]) _candidates[n++] = c;
        for (int i = 0; i < mineCount; i++)
        {
            int j = i + rng.NextInt(n - i);
            (_candidates[i], _candidates[j]) = (_candidates[j], _candidates[i]);
            board.PlaceMine(_candidates[i]);
        }
        board.ComputeNumbers();
    }
}
