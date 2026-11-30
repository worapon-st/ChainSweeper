using System;
using ChainSweep.Core.Content.Dto;

namespace ChainSweep.Core.Combo;

/// <summary>Combo window and tier lookups from tuning (GAMELOGIC §7).</summary>
public sealed class ComboRules
{
    private readonly ComboTuning _t;

    public ComboRules(ComboTuning tuning)
    {
        _t = tuning;
    }

    public int TierCount => _t.Tiers.Length;

    public ComboTierTuning Tier(int index) => _t.Tiers[index];

    /// <summary>Index of the tier row that contains <paramref name="combo"/>.</summary>
    public int TierIndex(int combo)
    {
        var tiers = _t.Tiers;
        int idx = 0;
        for (int i = 1; i < tiers.Length; i++)
        {
            if (combo >= tiers[i].MinCombo) idx = i;
            else break;
        }
        return idx;
    }

    /// <summary>
    /// Window for a combo count, plus modifiers (Hourglass, Speed Kit, Blood Moon…), clamped to
    /// [windowMinMs, windowMaxMs] (GAMELOGIC §7).
    /// </summary>
    public double WindowMs(int combo, double modifierMs)
    {
        double w = _t.Tiers[TierIndex(combo)].WindowMs + modifierMs;
        return Math.Clamp(w, _t.WindowMinMs, _t.WindowMaxMs);
    }
}