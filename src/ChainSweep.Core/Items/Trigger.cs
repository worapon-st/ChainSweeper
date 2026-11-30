namespace ChainSweep.Core.Items;

/// <summary>
/// When an item acts (GAMELOGIC §8, ARCHITECTURE §8). The loader accepts ops on <see cref="OnAction"/>, stats on
/// <see cref="Passive"/>, and a named <c>IItemBehaviour</c> on the triggers that behaviour handles; anything else
/// fails at load until an item needs it.
/// </summary>
public enum Trigger : byte
{
    OnAction,
    OnReveal,
    OnFlag,
    OnComboTier,
    OnComboBreak,
    OnMineHit,
    OnBoardStart,
    OnBoardEnd,
    Passive,
    /// <summary>Items+: the board's environment event acted (a Sandstorm gust: Dune Rider).</summary>
    OnEvent,
}
