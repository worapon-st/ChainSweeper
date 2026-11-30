using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Items;

/// <summary>An item definition from data/items.json (GAMELOGIC §8), compiled once at load. Immutable and shared.</summary>
public sealed class ItemDef
{
    private readonly uint _triggers;

    internal ItemDef(string id, string name, string text, Rarity rarity, int price, ItemOp[] onActionOps,
        PassiveStats passive, uint triggerMask, IItemBehaviour? behaviour, int purchaseHearts = 0, int sellPrice = -1)
    {
        PurchaseHearts = purchaseHearts;
        SellPriceOverride = sellPrice;
        Id = id;
        Name = name;
        Text = text;
        Rarity = rarity;
        Price = price;
        OnActionOps = onActionOps;
        Passive = passive;
        _triggers = triggerMask;
        Behaviour = behaviour;
        Category = onActionOps.Length == 0 ? ItemCategory.Utility : onActionOps[0].Kind switch
        {
            OpKind.AddChips => ItemCategory.Chips,
            OpKind.AddMult => ItemCategory.AddMult,
            _ => ItemCategory.MulMult,
        };
    }

    public string Id { get; }
    public string Name { get; }
    /// <summary>Tooltip text.</summary>
    public string Text { get; }
    public Rarity Rarity { get; }
    public int Price { get; }
    public ItemCategory Category { get; }
    public ItemOp[] OnActionOps { get; }
    public PassiveStats Passive { get; }
    internal IItemBehaviour? Behaviour { get; }
    /// <summary>Hearts gained when bought (Spare Heart: +1, GAMELOGIC §8.3).</summary>
    public int PurchaseHearts { get; }
    /// <summary>Fixed sell price (Spare Heart: $0), or -1 for the usual floor(price / divisor).</summary>
    public int SellPriceOverride { get; }

    /// <summary>Gold gained when bought (Loan Shark, GAMELOGIC §8.5).</summary>
    public int PurchaseGold { get; init; }
    /// <summary>Sell value added per board held (Ledger), counted in the slot's run counter.</summary>
    public int SellGrowthPerBoard { get; init; }
    /// <summary>Cash-out line effects (Flag Bearer, Tip Jar, Loan Shark, Planted Charges).</summary>
    public ItemCashOut CashOut { get; init; }
    /// <summary>Mirror / Twin Engines (GAMELOGIC §8.6).</summary>
    public ItemCopy Copy { get; init; }

    public bool Has(Trigger trigger) => (_triggers & Bit(trigger)) != 0;

    internal static uint Bit(Trigger trigger) => 1u << (int)trigger;
}
