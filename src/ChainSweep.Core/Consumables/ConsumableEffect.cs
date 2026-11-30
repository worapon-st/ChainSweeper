namespace ChainSweep.Core.Consumables;

/// <summary>Closed set of consumable effects (GAMELOGIC §8.4, §8.7–8.9).</summary>
public enum ConsumableEffect : byte
{
    Scan,
    Freeze,
    DoubleDown,
    /// <summary>Re-roll Weather: replace this board's event, only before the first dig (GAMELOGIC §8.4, §10.1).</summary>
    RerollWeather,
    /// <summary>Survey Map: level up one number for the run (§8.7).</summary>
    SurveyMap,
    /// <summary>Tile Charm: mark hidden safe tiles of this board (§8.8).</summary>
    Charm,
    /// <summary>Metal Detector: mines in an area (§8.9).</summary>
    MetalDetector,
    /// <summary>Dynamite: clear an area; mines are defused at no cost and score nothing (§8.9).</summary>
    Dynamite,
    /// <summary>Compass: highlight the safest hidden tile (§8.9).</summary>
    Compass,
    /// <summary>Time Stop: freeze the combo bar and the event's timers (§8.9).</summary>
    TimeStop,
    /// <summary>Mulligan: undo the last mine hit (§8.9).</summary>
    Mulligan,
}
