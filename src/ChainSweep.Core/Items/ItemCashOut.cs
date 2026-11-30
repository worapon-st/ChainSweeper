namespace ChainSweep.Core.Items;

/// <summary>
/// GAMELOGIC §8.5 cash-out effects of an item (items.json "cashOut"), paid on the cash-out "Items" line. All zero = none.
/// <see cref="Gold"/> is paid when the board's max combo ≥ <see cref="MaxComboAtLeast"/> (Tip Jar), or, with
/// <see cref="Boards"/> &gt; 0, on each of the first <see cref="Boards"/> boards held (Loan Shark: negative).
/// </summary>
public readonly record struct ItemCashOut(int GoldPerCorrectFlag, int Gold, int MaxComboAtLeast, int Boards, double ScorePerCorrectFlag)
{
    public bool IsNone => GoldPerCorrectFlag == 0 && Gold == 0 && ScorePerCorrectFlag == 0;
}
