namespace ChainSweep.Core.Content.Dto;

/// <summary>One Survey Map level (GAMELOGIC §8.7): +chips and +mult per revealed tile of the map's number.</summary>
public sealed class SurveyLevelTuning
{
    public required double Chips { get; init; }
    public required double Mult { get; init; }
}
