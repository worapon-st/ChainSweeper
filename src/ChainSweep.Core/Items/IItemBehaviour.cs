using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Items;

/// <summary>
/// Hooks for the rare items whose logic isn't expressible as ops or stats (ARCHITECTURE §8). Stateless and shared:
/// per-slot state goes through <see cref="IItemHost.SlotState"/> / <see cref="IItemHost.SlotBoardState"/>. Called
/// only for the triggers the item lists in items.json. Hooks run on the hot path: no allocation.
/// </summary>
internal interface IItemBehaviour
{
    /// <summary>Bit mask of <see cref="Trigger"/>s this behaviour implements (checked at load).</summary>
    uint Handles { get; }

    void OnBoardStart(IItemHost host, int slot) { }

    /// <summary>A mine was dug and the combo is about to break; return true to keep it (Second Wind).</summary>
    bool KeepComboOnMineHit(IItemHost host, int slot) => false;

    /// <summary>Any mine was dug (before Second Wind decides): Snowball resets.</summary>
    void OnMineDug(IItemHost host, int slot) { }

    /// <summary>The combo broke; <paramref name="lost"/> is the count it had.</summary>
    void OnComboBreak(IItemHost host, int slot, ComboBreakReason reason, int lost) { }

    /// <summary>Safety Net: the combo to keep after a break (≤ 0 = the break zeroes it as usual).</summary>
    int ComboAfterBreak(IItemHost host, int slot, int lost) => 0;

    /// <summary>OnAction, before the score pipeline runs (counters that this action's ops read).</summary>
    void BeforeScore(IItemHost host, int slot, ActionContext ctx) { }

    /// <summary>OnAction, after the action scored (one-shot bonuses are spent).</summary>
    void AfterScore(IItemHost host, int slot, ActionContext ctx) { }

    /// <summary>The combo entered a higher tier (once per tier crossed).</summary>
    void OnComboTier(IItemHost host, int slot) { }

    /// <summary>A flag was placed on <paramref name="cell"/>.</summary>
    void OnFlag(IItemHost host, int slot, int cell) { }

    /// <summary>A safe tile opened.</summary>
    void OnReveal(IItemHost host, int slot, int cell) { }

    /// <summary>The board ended (before cash out).</summary>
    void OnBoardEnd(IItemHost host, int slot, BoardEndReason reason) { }

    /// <summary>The board's event acted (EventTriggered with this id).</summary>
    void OnEventTriggered(IItemHost host, int slot, string eventId) { }
}
