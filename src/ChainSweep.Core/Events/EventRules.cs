using System.Collections.Generic;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Content.Dto;

namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.4: which event a Small or Big Field gets. Rolls on the board's <c>events</c> stream
/// (Hash64(runSeed, "events", ante, boardIndex)): first whether there is an event at all, then which one by weight.
/// Boss Fields don't roll: the boss brings its event (§10.5). A stake may add weights (§11.2 Black: Mirage can appear
/// on any board): <c>extraWeights</c> replaces an event's weight, also for a boss-only event.
/// </summary>
public static class EventRules
{
    /// <summary>§10.4 chance of a non-Normal event: the table for Antes 1–4, then 60% +10% per ante, capped.</summary>
    public static double Chance(EventsTuning t, int ante)
    {
        if (ante < 1) return 0;
        var table = t.ChanceByAnte;
        double c = ante <= table.Length
            ? table[ante - 1]
            : t.ChanceFirstAfterTable + t.ChanceStepAfterTable * (ante - table.Length - 1);
        return c < t.ChanceMax ? c : t.ChanceMax;
    }

    /// <summary>The rolled event, or null for Normal. Consumes one draw for the chance and one for the pick.</summary>
    public static EventDef? Roll(EventsTuning t, IReadOnlyList<EventDef> events, int ante, Pcg32 rng,
        IReadOnlyDictionary<string, double>? extraWeights = null)
    {
        double chance = Chance(t, ante);
        if (chance <= 0) return null;
        if (rng.NextDouble() >= chance) return null;
        return Pick(events, null, rng, extraWeights);
    }

    /// <summary>
    /// Weighted pick among the events a normal board can get (weight &gt; 0, not boss-only unless a stake weights it),
    /// never <paramref name="exclude"/> (Re-roll Weather swaps the event for a different one). Null if none is left.
    /// </summary>
    public static EventDef? Pick(IReadOnlyList<EventDef> events, EventDef? exclude, Pcg32 rng,
        IReadOnlyDictionary<string, double>? extraWeights = null)
    {
        double total = 0;
        for (int i = 0; i < events.Count; i++)
            if (Eligible(events[i], exclude)) total += Weight(events[i], extraWeights);
        if (total <= 0) return null;
        double r = rng.NextDouble() * total;
        EventDef? last = null;
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i];
            double w = Weight(e, extraWeights);
            if (!Eligible(e, exclude) || w <= 0) continue;
            last = e;
            if (r < w) return e;
            r -= w;
        }
        return last; // rounding at the very end of the range
    }

    /// <summary>True when <see cref="Pick"/> can return an event other than <paramref name="exclude"/>.</summary>
    public static bool HasAlternative(IReadOnlyList<EventDef> events, EventDef? exclude,
        IReadOnlyDictionary<string, double>? extraWeights = null)
    {
        for (int i = 0; i < events.Count; i++)
            if (Eligible(events[i], exclude) && Weight(events[i], extraWeights) > 0) return true;
        return false;
    }

    /// <summary>The roll weight: a stake's weight if it names the event, else events.json's (0 for boss-only events).</summary>
    public static double Weight(EventDef e, IReadOnlyDictionary<string, double>? extraWeights)
    {
        if (extraWeights is not null && extraWeights.Count > 0 && extraWeights.TryGetValue(e.Id, out double w)) return w;
        return e.BossOnly ? 0 : e.Weight;
    }

    private static bool Eligible(EventDef e, EventDef? exclude) => exclude is null || e.Id != exclude.Id;
}
