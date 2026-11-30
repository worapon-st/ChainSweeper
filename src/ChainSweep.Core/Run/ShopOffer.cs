using ChainSweep.Core.Consumables;
using ChainSweep.Core.Items;

namespace ChainSweep.Core.Run;

/// <summary>One shop card: exactly one of <see cref="Item"/> / <see cref="Consumable"/> is set, or neither (empty).</summary>
public readonly record struct ShopOffer(ItemDef? Item, ConsumableDef? Consumable, int Price, bool Sold)
{
    public bool IsEmpty => Item is null && Consumable is null;
    public string Id => Item?.Id ?? Consumable?.Id ?? "";
    public string Name => Item?.Name ?? Consumable?.Name ?? "";
}
