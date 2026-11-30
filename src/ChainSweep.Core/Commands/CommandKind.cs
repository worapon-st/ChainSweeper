namespace ChainSweep.Core.Commands;

/// <summary>
/// Player/engine inputs (ARCHITECTURE.md §1). Everything that changes a board while it is active is a command, so the
/// board's command log replays it exactly (ARCHITECTURE §14). Cash out is a between-boards call, not a command.
/// </summary>
public enum CommandKind : byte
{
    Dig,
    Flag,
    Chord,
    /// <summary>Ms = frame delta.</summary>
    Tick,
    UseConsumable,
    /// <summary>Replay: game time jumps to Ms (absolute). The log stores ticks this way, merged between commands.</summary>
    AdvanceClock,
    /// <summary>Reorder items: Cell = slot A, Slot = slot B.</summary>
    SwapItems,
    /// <summary>Sell the item in Slot.</summary>
    SellItem,
    /// <summary>Sell the consumable in Slot.</summary>
    SellConsumable,
    /// <summary>The cursor moved to Cell (−1 = off the board). Logged only while the event reads it (Sandstorm, Aftershock).</summary>
    Cursor,
    /// <summary>Endless Field (M8): take cache offer Slot (−1 = skip it), GAMELOGIC §13.</summary>
    PickCache,
    /// <summary>Endless Field (M8): the player ends the field (the score goes to the leaderboard).</summary>
    EndField,
}
