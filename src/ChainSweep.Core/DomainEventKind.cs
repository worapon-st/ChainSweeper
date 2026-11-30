namespace ChainSweep.Core;

/// <summary>What happened; see <see cref="DomainEvent"/> for which fields each kind fills.</summary>
public enum DomainEventKind : byte
{
    /// <summary>Mines were placed on the first dig. Fields: MineCount.</summary>
    BoardGenerated,
    /// <summary>A safe cell opened. Fields: Cell, Ring (0 = direct, 1.. = cascade BFS depth), Number, IsCascade.</summary>
    CellRevealed,
    /// <summary>Fields: Cell.</summary>
    CellFlagged,
    /// <summary>Fields: Cell.</summary>
    CellUnflagged,
    /// <summary>A mine was dug and is now shown defused. Fields: Cell.</summary>
    MineHit,
    /// <summary>Fields: Hearts (remaining).</summary>
    HeartsChanged,
    /// <summary>One scoring action resolved. Fields: Score, Combo, Action. Breakdown: BoardSession.LastLedger.</summary>
    ActionScored,
    /// <summary>Combo went up and the timer refilled. Fields: Combo, WindowMs.</summary>
    ComboChanged,
    /// <summary>Combo entered a higher tier (NICE!, GREAT!!…). Fields: Combo, TierIndex.</summary>
    ComboTierReached,
    /// <summary>Combo reset to 0. Fields: BreakReason, Combo (the count that was lost).</summary>
    ComboBroken,
    /// <summary>LMB on a number that can't chord (flash feedback). Fields: Cell.</summary>
    DeadClick,
    /// <summary>Every safe tile is revealed (emitted after scoring, GAMELOGIC §15).</summary>
    FullClear,
    /// <summary>The board is over; no more commands are accepted. Fields: EndReason.</summary>
    BoardEnded,
    /// <summary>Money changed outside a shop call (e.g. combo tier gold paid at once). Fields: Gold (new total).</summary>
    GoldChanged,
    /// <summary>A behaviour item acted outside scoring (Second Wind kept the combo). Fields: Slot.</summary>
    ItemTriggered,
    /// <summary>A safe hidden tile glows (Dowsing Rod). Fields: Cell, DurationMs, Slot (the item).</summary>
    CellHinted,
    /// <summary>A consumable was used and left its slot. Fields: Slot, Id. Scan's reveals and score follow.</summary>
    ConsumableUsed,
    /// <summary>UseConsumable did nothing; the consumable stays. Fields: Slot, ConsumableResult.</summary>
    ConsumableRejected,
    /// <summary>The board score reached the target for the first time: Cash Out lights up (GAMELOGIC §5.2). Fields: Score.</summary>
    TargetReached,
    /// <summary>
    /// The run is over (GAMELOGIC §5.3): out of hearts, or the board was fully cleared below its target. Follows
    /// BoardEnded. Fields: EndReason.
    /// </summary>
    RunOver,
    /// <summary>The board's environment event (GAMELOGIC §10). Fields: Id (event id), Replaced. Not emitted for Normal.</summary>
    EventStarted,
    /// <summary>A timed event is about to trigger (Sandstorm wind arrow). Fields: Id, DurationMs (time until it hits).</summary>
    EventWarning,
    /// <summary>The event acted (gust, rise/recede, shift, veins placed). Fields: Id, Number (tiles / water level / shift count).</summary>
    EventTriggered,
    /// <summary>A fairness check stopped the trigger (GAMELOGIC §10.3). Fields: Id.</summary>
    EventSkipped,
    /// <summary>Sandstorm buried a revealed tile. Fields: Cell, Ring (order in the gust, left to right).</summary>
    SandFilled,
    /// <summary>Aftershock changed a revealed number. Fields: Cell, Number (new), DurationMs (flash).</summary>
    NumberChanged,
    /// <summary>Gold Rush: a vein was dug and paid. Fields: Cell, Gold (amount). GoldChanged follows.</summary>
    GoldVeinDug,
    /// <summary>Mirage: an open number now lies. Fields: Cell, Number (the shown value).</summary>
    MirageNumber,
    /// <summary>Flood: the dug tile is under water; nothing happened and the combo is untouched. Fields: Cell.</summary>
    DigBlocked,
    /// <summary>
    /// Gambler Kit (GAMELOGIC §12): a forced guess (nothing could be proven safe) was dug safely; the next scoring action
    /// gets the kit's ×mult. Fields: Cell.
    /// </summary>
    GuessRewarded,
    /// <summary>Endless Field (GAMELOGIC §13): a cache tile opened. Fields: Cell. A CacheOffered follows unless one is open.</summary>
    CacheFound,
    /// <summary>A cache's items are on offer (BoardSession.CacheOffer). Fields: Number (cards), MineCount (caches still queued).</summary>
    CacheOffered,
    /// <summary>A cache card was taken. Fields: Id (item id), Slot (item slot it went to).</summary>
    CachePicked,
    /// <summary>The open cache was skipped.</summary>
    CacheSkipped,
    /// <summary>A pick did nothing; the offer stays. Fields: Number (a <see cref="Run.ShopResult"/> value).</summary>
    CacheRejected,

    // ---- Items+ (GAMELOGIC §8.5–8.8) ----

    /// <summary>Mind Reader: the flag just placed is wrong (the tile shakes). Fields: Cell, Slot.</summary>
    FlagWarned,
    /// <summary>No Flags Allowed: the flag was refused. Fields: Cell.</summary>
    FlagRejected,
    /// <summary>Treasure Map: a hidden safe tile holds gold and glints. Fields: Cell, Slot.</summary>
    CellTreasure,
    /// <summary>Treasure Map: the treasure tile opened and paid. Fields: Cell, Slot, Gold (amount). GoldChanged follows.</summary>
    TreasureFound,
    /// <summary>A Tile Charm was placed on a hidden safe tile. Fields: Cell, Id (the charm consumable's id).</summary>
    CellCharmed,
    /// <summary>A charmed tile opened and acted. Fields: Cell, Id, Gold (Gold charm), Number (1 = Glass shattered).</summary>
    CharmTriggered,
    /// <summary>Metal Detector: mines in the area. Fields: Cell (centre), Number (mines), Ring (radius).</summary>
    MinesCounted,
    /// <summary>Mulligan: the last mine hit was undone; the mine is hidden again. Fields: Cell.</summary>
    MineRestored,
    /// <summary>Calm Mind: a flag refilled the combo bar. Fields: Cell, DurationMs (ms added), Slot (the item).</summary>
    ComboRefilled,
    /// <summary>Seismograph: the next Aftershock shift will be around this tile. Fields: Cell, DurationMs (time until it).</summary>
    ShiftWarning,
}