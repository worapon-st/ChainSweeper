namespace ChainSweep.Core.Run;

/// <summary>
/// The cash-out tally (ARTSTYLE §6 "Cash out"), in the order the lines are shown. All values are whole dollars.
/// <see cref="ItemGold"/> is the Items+ line (Flag Bearer, Tip Jar, minus Loan Shark; GAMELOGIC §8.5) and
/// <see cref="BonusScore"/> the score Planted Charges added to the board at cash out (not gold).
/// </summary>
public readonly record struct CashOutBreakdown(
    int BoardReward,
    int OverflowBonus,
    int FullClearBonus,
    int MaxComboBonus,
    int TierBonus,
    int Interest,
    int ItemGold = 0,
    double BonusScore = 0)
{
    public int Total => BoardReward + OverflowBonus + FullClearBonus + MaxComboBonus + TierBonus + Interest + ItemGold;
}
