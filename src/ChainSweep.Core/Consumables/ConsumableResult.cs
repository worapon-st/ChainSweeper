namespace ChainSweep.Core.Consumables;

/// <summary>Outcome of UseConsumable. Anything but <see cref="Used"/> leaves the consumable in its slot.</summary>
public enum ConsumableResult : byte
{
    Used,
    EmptySlot,
    BoardNotActive,
    /// <summary>Scan needs a target cell on the board.</summary>
    NoTarget,
    /// <summary>Scan: no hidden, unflagged safe tile in the area.</summary>
    NothingToReveal,
    /// <summary>Double Down is already waiting for the next action.</summary>
    AlreadyActive,
    /// <summary>Re-roll Weather: the board has no event to replace (tuning.events.rerollWeatherOnNormal).</summary>
    NoEvent,
    /// <summary>Re-roll Weather: only before the first dig. Mulligan: an action came after the hit.</summary>
    TooLate,
    /// <summary>Re-roll Weather: a boss's event can't be replaced (tuning.events.rerollWeatherOnBoss).</summary>
    BossEvent,
    /// <summary>Items+: needs the board's mines (after the first dig): Charms, Metal Detector, Compass.</summary>
    TooEarly,
    /// <summary>Survey Map: the number is at its last level.</summary>
    MaxLevel,
    /// <summary>Mulligan: no mine hit to undo.</summary>
    NothingToUndo,
}
