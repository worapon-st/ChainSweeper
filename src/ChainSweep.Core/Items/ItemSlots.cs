using System;

namespace ChainSweep.Core.Items;

/// <summary>
/// Ordered item slots, triggered left to right (GAMELOGIC §8: 10, one row, flat order). Empty slots are null. Each slot
/// has one int of run state (saved: Second Wind's "used", the Items+ scaling counters) and one int of board state
/// (reset at every board start and not saved: a mid-board load replays the board and rebuilds it). Mutate via
/// BoardSession. The buffers hold <see cref="MaxCapacity"/> slots; a run uses <see cref="Capacity"/> of them (Hex Kit: 11).
/// </summary>
public sealed class ItemSlots
{
    private readonly ItemDef?[] _slots;
    private readonly int[] _state;
    private readonly int[] _board;

    public ItemSlots(int capacity)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        _slots = new ItemDef?[capacity];
        _state = new int[capacity];
        _board = new int[capacity];
        Capacity = capacity;
    }

    /// <summary>Slots in use this run (GAMELOGIC §8: 10; Hex Kit 11). Every loop over slots stops here.</summary>
    public int Capacity { get; private set; }

    /// <summary>The most slots any kit and stake can give (the buffers are this long).</summary>
    public int MaxCapacity => _slots.Length;

    public ItemDef? this[int index] => _slots[index];

    /// <summary>Sum of the equipped items' passive stats (recomputed when the slots change).</summary>
    public PassiveStats Passive { get; private set; }

    public int Count
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Capacity; i++) if (_slots[i] is not null) n++;
            return n;
        }
    }

    /// <summary>The slot's saved run state (scaling items show it in their tooltip).</summary>
    public int RunState(int index) => _state[index];

    /// <summary>Index of the leftmost empty slot, or -1 when full.</summary>
    public int FirstEmpty()
    {
        for (int i = 0; i < Capacity; i++) if (_slots[i] is null) return i;
        return -1;
    }

    public bool Contains(ItemDef def)
    {
        for (int i = 0; i < Capacity; i++) if (ReferenceEquals(_slots[i], def)) return true;
        return false;
    }

    internal ref int State(int index) => ref _state[index];

    internal ref int BoardState(int index) => ref _board[index];

    internal void ClearBoardStates() => Array.Clear(_board);

    /// <summary>Run start (kits): empties every slot and uses <paramref name="capacity"/> of them.</summary>
    internal void SetCapacity(int capacity)
    {
        if (capacity < 1 || capacity > _slots.Length) throw new ArgumentOutOfRangeException(nameof(capacity));
        Array.Clear(_slots);
        Array.Clear(_state);
        Array.Clear(_board);
        Capacity = capacity;
        Recompute();
    }

    internal void Set(int index, ItemDef? item)
    {
        if ((uint)index >= (uint)Capacity) throw new ArgumentOutOfRangeException(nameof(index));
        _slots[index] = item;
        _state[index] = 0;
        _board[index] = 0;
        Recompute();
    }

    internal void Swap(int a, int b)
    {
        (_slots[a], _slots[b]) = (_slots[b], _slots[a]);
        (_state[a], _state[b]) = (_state[b], _state[a]);
        (_board[a], _board[b]) = (_board[b], _board[a]);
    }

    internal void Clear()
    {
        Array.Clear(_slots);
        Array.Clear(_state);
        Array.Clear(_board);
        Recompute();
    }

    private void Recompute()
    {
        PassiveStats sum = default;
        for (int i = 0; i < Capacity; i++)
            if (_slots[i] is { } d) sum = sum.Plus(d.Passive);
        Passive = sum;
    }
}
