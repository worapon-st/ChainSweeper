namespace ChainSweep.Core.Items;

/// <summary>
/// Always-on item stats (Trigger.Passive), summed over the slots whenever the slots change, never per action.
/// <see cref="FogRadius"/>: Fog Lamp (+1 Fog radius). <see cref="SandRedigAsDirect"/> &gt; 0: Sand Sifter (re-dug sand
/// scores as a direct tile, GAMELOGIC §8.1). The init-only stats below are the Items+ pack (GAMELOGIC §8.5–8.6).
/// </summary>
public readonly record struct PassiveStats(double ComboWindowMs, int InterestCap, int ExtraHeartsPerMineHit,
    int FogRadius = 0, int SandRedigAsDirect = 0)
{
    /// <summary>Overclock: added to scoring.multPerCombo.</summary>
    public double MultPerComboBonus { get; init; }
    /// <summary>Metronome+: window +ms per combo step, up to <see cref="WindowMsPerComboMax"/>.</summary>
    public double WindowMsPerCombo { get; init; }
    public double WindowMsPerComboMax { get; init; }
    /// <summary>Tempo Lock: a dig within this many ms of the last action adds <see cref="TempoExtraCombo"/> more combo.</summary>
    public double TempoWithinMs { get; init; }
    public int TempoExtraCombo { get; init; }
    /// <summary>Calm Mind: placing a flag refills the combo bar by this much (once per tile per board).</summary>
    public double FlagRefillMs { get; init; }
    /// <summary>Coupon: free rerolls in each shop.</summary>
    public int FreeRerollsPerShop { get; init; }
    /// <summary>Goggles: sand tiles may show their number faintly (a rendering permission).</summary>
    public int SeeSandNumbers { get; init; }
    /// <summary>Life Jacket: digging next to the water drains this many extra rows.</summary>
    public int FloodDrainRows { get; init; }
    /// <summary>Photographic Memory: Eclipse fades numbers this much later.</summary>
    public double EclipseFadeMs { get; init; }
    /// <summary>Moon Pact: the event's negative window modifier (Blood Moon) is ignored.</summary>
    public int IgnoreEventWindowPenalty { get; init; }
    /// <summary>Seismograph: Aftershock shows the next shift's area this long before it.</summary>
    public double SeismographMs { get; init; }
    /// <summary>Blindfold: numbers show only this long after their tile opens (0 = off).</summary>
    public double BlindfoldMs { get; init; }
    /// <summary>No Flags Allowed: placing a flag is rejected.</summary>
    public int NoFlags { get; init; }

    public PassiveStats Plus(in PassiveStats o) =>
        new(ComboWindowMs + o.ComboWindowMs, InterestCap + o.InterestCap, ExtraHeartsPerMineHit + o.ExtraHeartsPerMineHit,
            FogRadius + o.FogRadius, SandRedigAsDirect + o.SandRedigAsDirect)
        {
            MultPerComboBonus = MultPerComboBonus + o.MultPerComboBonus,
            WindowMsPerCombo = WindowMsPerCombo + o.WindowMsPerCombo,
            WindowMsPerComboMax = WindowMsPerComboMax + o.WindowMsPerComboMax,
            TempoWithinMs = System.Math.Max(TempoWithinMs, o.TempoWithinMs),
            TempoExtraCombo = TempoExtraCombo + o.TempoExtraCombo,
            FlagRefillMs = FlagRefillMs + o.FlagRefillMs,
            FreeRerollsPerShop = FreeRerollsPerShop + o.FreeRerollsPerShop,
            SeeSandNumbers = SeeSandNumbers + o.SeeSandNumbers,
            FloodDrainRows = FloodDrainRows + o.FloodDrainRows,
            EclipseFadeMs = EclipseFadeMs + o.EclipseFadeMs,
            IgnoreEventWindowPenalty = IgnoreEventWindowPenalty + o.IgnoreEventWindowPenalty,
            SeismographMs = System.Math.Max(SeismographMs, o.SeismographMs),
            BlindfoldMs = BlindfoldMs > 0 && o.BlindfoldMs > 0 ? System.Math.Min(BlindfoldMs, o.BlindfoldMs) : BlindfoldMs + o.BlindfoldMs,
            NoFlags = NoFlags + o.NoFlags,
        };
}
