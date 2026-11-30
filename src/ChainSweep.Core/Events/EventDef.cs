namespace ChainSweep.Core.Events;

/// <summary>
/// An environment event from data/events.json (GAMELOGIC §10.2), immutable and shared. Only the parameters its id
/// uses are meaningful (the loader requires exactly those). A boss twist makes a copy with
/// <see cref="WithOverrides"/> (The Dune: cooldown 10 s; The Veil: radius 1).
/// </summary>
public sealed class EventDef
{
    /// <summary>Not an event: saves and dev hooks use it for "no event" (GAMELOGIC §10.2 Normal).</summary>
    public const string NormalId = "normal";
    public const string SandstormId = "sandstorm";
    public const string FogId = "fog";
    public const string FloodId = "flood";
    public const string EclipseId = "eclipse";
    public const string GoldRushId = "gold_rush";
    public const string BloodMoonId = "blood_moon";
    public const string AftershockId = "aftershock";
    public const string MirageId = "mirage";

    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Text { get; init; } = "";
    public EventType Type { get; init; }
    /// <summary>§10.4 roll weight among the events a Small/Big Field can get (0 = never rolled).</summary>
    public double Weight { get; init; }
    /// <summary>Only a Boss Field brings it (Aftershock, Mirage).</summary>
    public bool BossOnly { get; init; }

    public bool IsDebuff => Type == EventType.Debuff;

    /// <summary>
    /// ARCHITECTURE §9: Fog and Eclipse only hide information (a VisibilityMask); pausing hides the board while one
    /// is active so the pause can't be used to peek (GAMELOGIC §15).
    /// </summary>
    public bool HidesBoardOnPause => Id is FogId or EclipseId;

    // ---- Parameters (events.json; which ones exist depends on the id) ----
    /// <summary>Sandstorm gust / Aftershock shift period (game time).</summary>
    public double CooldownMs { get; init; }
    /// <summary>Flood: actions between rises.</summary>
    public int CooldownActions { get; init; }
    /// <summary>Sandstorm: the wind arrow shows this long before the gust.</summary>
    public double WarningMs { get; init; }
    public int TilesMin { get; init; }
    public int TilesMax { get; init; }
    /// <summary>Sandstorm / Aftershock: tiles within this grid distance of the cursor are never touched (1 = cursor + neighbours).</summary>
    public int CursorSafeRadius { get; init; }
    /// <summary>Fog: visible radius around the cursor (2 = 5×5).</summary>
    public int Radius { get; init; }
    public int RowsPerRise { get; init; }
    public bool RecedeWhenNoDryTile { get; init; }
    /// <summary>Flood on hex: the water rises by rows from the bottom (true) or by rings from the rim inwards (false).</summary>
    public bool HexRisesByRow { get; init; }
    /// <summary>Eclipse: numbers hide this long after they open.</summary>
    public double FadeMs { get; init; }
    public int Veins { get; init; }
    public int GoldPerVein { get; init; }
    /// <summary>Gold Rush: a vein opened by a cascade pays too (not only a direct dig).</summary>
    public bool PaysOnCascade { get; init; }
    /// <summary>Blood Moon: added to the combo window.</summary>
    public double ComboWindowMs { get; init; }
    /// <summary>Blood Moon: applied to the mult after everything else (GAMELOGIC §6.2).</summary>
    public double FinalMult { get; init; } = 1;
    /// <summary>Aftershock: how long changed numbers flash (presentation hint carried on the event).</summary>
    public double FlashMs { get; init; }
    /// <summary>Aftershock: (mine, tile) moves tried per shift before it is skipped; each try runs the solver.</summary>
    public int Attempts { get; init; }
    public bool CanMoveFlaggedMines { get; init; }
    /// <summary>Mirage: how many open numbers lie.</summary>
    public int Liars { get; init; }
    /// <summary>Mirage: how far a lying number is off (±).</summary>
    public int Offset { get; init; }
    /// <summary>Mirage: solver checks per action while liars are still being placed.</summary>
    public int AttemptsPerAction { get; init; }

    /// <summary>A boss twist on this event (GAMELOGIC §10.5). Negative values keep the original.</summary>
    public EventDef WithOverrides(double cooldownMs, int radius)
    {
        if (cooldownMs <= 0 && radius < 0) return this;
        return new EventDef
        {
            Id = Id, Name = Name, Text = Text, Type = Type, Weight = Weight, BossOnly = BossOnly,
            CooldownMs = cooldownMs > 0 ? cooldownMs : CooldownMs,
            CooldownActions = CooldownActions, WarningMs = WarningMs, TilesMin = TilesMin, TilesMax = TilesMax,
            CursorSafeRadius = CursorSafeRadius, Radius = radius >= 0 ? radius : Radius, RowsPerRise = RowsPerRise,
            RecedeWhenNoDryTile = RecedeWhenNoDryTile, HexRisesByRow = HexRisesByRow, FadeMs = FadeMs, Veins = Veins, GoldPerVein = GoldPerVein,
            PaysOnCascade = PaysOnCascade, ComboWindowMs = ComboWindowMs, FinalMult = FinalMult, FlashMs = FlashMs,
            Attempts = Attempts, CanMoveFlaggedMines = CanMoveFlaggedMines, Liars = Liars, Offset = Offset,
            AttemptsPerAction = AttemptsPerAction,
        };
    }
}
