using System;
using ChainSweep.Core.Content.Dto;

namespace ChainSweep.Core.Run;

/// <summary>Money rules (GAMELOGIC §5.2, §7, §8, §9). Pure functions of tuning and inputs.</summary>
public static class Economy
{
    // Not a rule value: keeps a huge Endless overflow from wrapping an int.
    private const double MaxGoldLine = int.MaxValue / 8.0;

    public static int BoardReward(EconomyTuning t, BoardKind kind) => kind switch
    {
        BoardKind.Big => t.BoardRewardBig,
        BoardKind.Boss => t.BoardRewardBoss,
        _ => t.BoardRewardSmall,
    };

    /// <summary>GAMELOGIC §5.2: +$1 per extra 25% of the target scored (0 below the target).</summary>
    public static int OverflowBonus(EconomyTuning t, double score, double target)
    {
        if (target <= 0 || score < target) return 0;
        double steps = Math.Floor((score - target) / (target * t.OverflowStepOfTarget));
        return (int)Math.Min(steps * t.GoldPerOverflowStep, MaxGoldLine);
    }

    /// <summary>GAMELOGIC §7: +$1 per 10 max combo.</summary>
    public static int MaxComboBonus(EconomyTuning t, int maxCombo) =>
        maxCombo <= 0 ? 0 : maxCombo / t.MaxComboStep * t.GoldPerMaxComboStep;

    /// <summary>GAMELOGIC §9: $1 per $5 held, capped at $5 plus item bonuses (Piggy Bank).</summary>
    /// <param name="capOverride">The run's base cap when a stake replaces it (GAMELOGIC §11.2 Gold: $3); null = economy.interestCap.</param>
    public static int Interest(EconomyTuning t, int gold, int capBonus, int? capOverride = null)
    {
        if (gold <= 0) return 0;
        int cap = Math.Max(0, (capOverride ?? t.InterestCap) + capBonus);
        return Math.Min(gold / t.InterestStep * t.GoldPerInterestStep, cap);
    }

    /// <summary>GAMELOGIC §8: sell price = floor(buy price / 2).</summary>
    public static int SellPrice(int buyPrice, int divisor) => Math.Max(0, buyPrice) / divisor;

    /// <summary>The full tally for a finished board.</summary>
    public static CashOutBreakdown CashOut(EconomyTuning t, BoardKind kind, bool fullClear, double score, double target,
        int maxCombo, int tierGold, int goldBefore, int interestCapBonus, int? interestCap = null)
    {
        int reward = BoardReward(t, kind);
        int overflow = OverflowBonus(t, score, target);
        int clear = fullClear ? t.FullClearGold : 0;
        int combo = MaxComboBonus(t, maxCombo);
        int tiers = t.TierRewardsPaidAtCashOut ? tierGold : 0;
        int interestBase = t.InterestOnGoldBeforePayout ? goldBefore : goldBefore + reward + overflow + clear + combo + tiers;
        int interest = Interest(t, interestBase, interestCapBonus, interestCap);
        return new CashOutBreakdown(reward, overflow, clear, combo, tiers, interest);
    }
}
