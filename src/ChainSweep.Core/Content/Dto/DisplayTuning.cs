namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §6.4 number display, §5.1 target display.</summary>
public sealed class DisplayTuning
{
    public required double ScientificThreshold { get; init; }
    public required int ScientificDecimals { get; init; }
    /// <summary>GAMELOGIC §5.1: targets are shown rounded to 3 significant figures (26,844 → "26,800").</summary>
    public required int TargetSignificantFigures { get; init; }
}
