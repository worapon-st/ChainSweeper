using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;

namespace ChainSweep.Core.Items;

/// <summary>What an <see cref="IItemBehaviour"/> may touch: implemented by BoardSession.</summary>
internal interface IItemHost
{
    BoardState Board { get; }
    /// <summary>The board's <c>loot</c> RNG stream (ARCHITECTURE §13).</summary>
    Pcg32 LootRng { get; }
    /// <summary>The board's <c>coin</c> RNG stream (Gambler's Coin, GAMELOGIC §8.6): its own, so it never shifts loot.</summary>
    Pcg32 CoinRng { get; }
    /// <summary>The slot's run state (saved; reset only when the slot changes).</summary>
    ref int SlotState(int slot);
    /// <summary>The slot's board state (reset at every board start, not saved: replays rebuild it).</summary>
    ref int SlotBoardState(int slot);
    void EmitEvent(in DomainEvent e);
    /// <summary>Gold at once (negative spends, never below $0); emits GoldChanged.</summary>
    void AddGold(int amount);
}
