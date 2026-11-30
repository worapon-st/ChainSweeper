namespace ChainSweep.Core.Content.Dto;

/// <summary>ARCHITECTURE.md §10.2 enumeration limits.</summary>
public sealed class SolverTuning
{
    public required int MaxEnumerationCells { get; init; }
    public required int MaxEnumerationNodes { get; init; }
}
