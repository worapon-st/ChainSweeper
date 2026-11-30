namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §8.7 Survey Maps: per-level bonus for each revealed tile of the map's number.</summary>
public sealed class SurveyMapsTuning
{
    /// <summary>levels[L − 1] is level L. Every number starts at level 1 (the first row); a map at the last row is rejected.</summary>
    public required SurveyLevelTuning[] Levels { get; init; }
    /// <summary>CLAUDE.md open question: do cascade tiles count as "revealed" for maps (true) or only direct tiles?</summary>
    public required bool CountCascadeTiles { get; init; }
}
