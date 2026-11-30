using ChainSweep.Core.Board;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Events;

/// <summary>
/// One environment event on one board (ARCHITECTURE §9). An instance belongs to one board and is created when the
/// board starts (allocations happen there); every hook below runs on the hot path and must not allocate
/// (CLAUDE.md hard rule 6). Fairness checks run inside the event before it emits changes. Fog and Eclipse never change
/// board state: they only return a <see cref="VisibilityMask"/>. Timers are absolute game times, so splitting the same
/// span into more or fewer ticks gives the same result (replays merge ticks, ARCHITECTURE §14).
/// </summary>
internal interface IFieldEvent
{
    EventDef Def { get; }

    /// <summary>Sandstorm / Aftershock read the cursor: BoardSession then logs cursor moves so replays see them.</summary>
    bool UsesCursor => false;

    /// <summary>
    /// The board started (or this event replaced another one). <paramref name="firstCooldownFactor"/> is 1, or
    /// tuning.events.replacedFirstCooldownFactor (1.5) for a debuff that arrived by replacement (GAMELOGIC §10.1.3).
    /// </summary>
    void OnBoardStart(IEventHost host, double firstCooldownFactor) { }

    /// <summary>The first dig of the board: time cooldowns start now (GAMELOGIC §10.1.5).</summary>
    void OnFirstDig(IEventHost host) { }

    /// <summary>Game time of the next timed trigger (+∞ when none). BoardSession runs <see cref="OnDue"/> at exactly that time.</summary>
    double NextDueMs => double.PositiveInfinity;

    /// <summary>Runs the trigger due at <see cref="NextDueMs"/> and moves NextDueMs strictly later.</summary>
    void OnDue(IEventHost host) { }

    /// <summary>After a scoring action resolved (Flood counts actions, Mirage picks liars, Gold Rush places veins).</summary>
    void OnAction(IEventHost host, ActionContext action) { }

    /// <summary>A safe tile just opened (Gold Rush pays, Eclipse starts its fade).</summary>
    void OnReveal(IEventHost host, int cell, bool cascade) { }

    /// <summary>Flood: a hidden tile under water can't be dug.</summary>
    bool BlocksDig(BoardState board, int cell) => false;

    /// <summary>Added to the combo window (Blood Moon −1 s).</summary>
    double ComboWindowModifierMs => 0;

    /// <summary>Final mult after every other op (Blood Moon ×2); 1 = none.</summary>
    double FinalMult => 1;

    /// <summary>Fog / Eclipse rendering hint; null when the event hides nothing. Never changes state.</summary>
    VisibilityMask? Visibility(IEventHost host, int cursorCell) => null;

    /// <summary>The number the player sees (Mirage lies by ±offset); the rules always use the true number.</summary>
    int ShownNumber(int cell, int trueNumber) => trueNumber;

    /// <summary>Time Stop (GAMELOGIC §8.9): pushes every pending timed trigger <paramref name="ms"/> later.</summary>
    void Postpone(double ms) { }

    /// <summary>Folds the event's own state into the session's state hash (ARCHITECTURE §14).</summary>
    ulong Hash(ulong h) => h;
}
