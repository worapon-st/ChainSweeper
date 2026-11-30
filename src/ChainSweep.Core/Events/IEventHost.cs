using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Items;
using ChainSweep.Core.Solver;

namespace ChainSweep.Core.Events;

/// <summary>What an <see cref="IFieldEvent"/> may touch: implemented by BoardSession. No allocation on any member.</summary>
internal interface IEventHost
{
    BoardState Board { get; }
    /// <summary>The board's <c>events</c> RNG stream: Hash64(runSeed, "events", ante, boardIndex) (ARCHITECTURE §13).</summary>
    Pcg32 EventRng { get; }
    /// <summary>The tile under the player's cursor (−1 when off the board). Logged as a command while it matters.</summary>
    int CursorCell { get; }
    /// <summary>Game time the board has been judged up to (the time of the trigger being run).</summary>
    double NowMs { get; }
    /// <summary>The generator's solver (sized for this board), for fairness checks (Aftershock, Mirage).</summary>
    LogicSolver Solver { get; }
    /// <summary>Equipped items' passive stats (Fog Lamp's radius).</summary>
    PassiveStats Passive { get; }
    void EmitEvent(in DomainEvent e);
    /// <summary>Gold Rush veins pay at once; emits GoldChanged.</summary>
    void AddGold(int amount);
}
