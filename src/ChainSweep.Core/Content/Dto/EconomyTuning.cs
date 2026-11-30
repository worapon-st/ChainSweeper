namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §5.2, §7 and §9: money and the cash-out tally.</summary>
public sealed class EconomyTuning
{
    public required int StartingGold { get; init; }
    public required int BoardRewardSmall { get; init; }
    public required int BoardRewardBig { get; init; }
    public required int BoardRewardBoss { get; init; }
    /// <summary>+goldPerOverflowStep per extra (step × target) scored above the target.</summary>
    public required double OverflowStepOfTarget { get; init; }
    public required int GoldPerOverflowStep { get; init; }
    public required int FullClearGold { get; init; }
    /// <summary>+goldPerMaxComboStep per maxComboStep of the board's max combo.</summary>
    public required int MaxComboStep { get; init; }
    public required int GoldPerMaxComboStep { get; init; }
    /// <summary>Interest: +goldPerInterestStep per interestStep held, capped at interestCap (+ item bonuses).</summary>
    public required int InterestStep { get; init; }
    public required int GoldPerInterestStep { get; init; }
    public required int InterestCap { get; init; }
    /// <summary>CLAUDE.md open question: interest on the gold held before this board's payout (true) or after it.</summary>
    public required bool InterestOnGoldBeforePayout { get; init; }
    /// <summary>CLAUDE.md open question: combo tier gold (NICE! +$1) is tallied into the cash out (true) or paid at once.</summary>
    public required bool TierRewardsPaidAtCashOut { get; init; }
    /// <summary>CLAUDE.md open question (Items+): item costs (Loan Shark, Hot Potato) may take gold below $0 (false: they stop at $0).</summary>
    public required bool GoldCanGoNegative { get; init; }
}
