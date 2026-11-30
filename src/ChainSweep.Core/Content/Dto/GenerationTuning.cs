namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §4.2.</summary>
public sealed class GenerationTuning
{
    /// <summary>Run the solver check (Gambler Kit sets this false).</summary>
    public required bool NoGuess { get; init; }
    public required int MaxAttempts { get; init; }
    public required double DensityStepOnFail { get; init; }
}
