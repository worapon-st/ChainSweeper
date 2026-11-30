namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §4.3.</summary>
public sealed class BoardTuning
{
    /// <summary>CLAUDE.md open question: Full Clear ends the board automatically.</summary>
    public required bool FullClearEndsBoard { get; init; }
}
