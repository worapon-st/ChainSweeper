using System;

namespace ChainSweep.Core.Consumables;

/// <summary>The consumable slots (GAMELOGIC §8.4: 2, keys 1/2). Empty slots are null. Mutate via BoardSession.</summary>
public sealed class ConsumableSlots
{
    private readonly ConsumableDef?[] _slots;

    public ConsumableSlots(int capacity)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        _slots = new ConsumableDef?[capacity];
    }

    public int Capacity => _slots.Length;

    public ConsumableDef? this[int index] => _slots[index];

    public int FirstEmpty()
    {
        for (int i = 0; i < _slots.Length; i++) if (_slots[i] is null) return i;
        return -1;
    }

    internal void Set(int index, ConsumableDef? def) => _slots[index] = def;

    internal void Clear() => Array.Clear(_slots);
}
