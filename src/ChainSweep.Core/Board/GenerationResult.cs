namespace ChainSweep.Core.Board;

/// <summary>Outcome of board generation (for logging, the Sim and tests).</summary>
public readonly record struct GenerationResult(int Attempts, double FinalDensity, int MineCount);
