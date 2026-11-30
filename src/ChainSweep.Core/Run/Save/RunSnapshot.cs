using ChainSweep.Core.Common;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Items;

namespace ChainSweep.Core.Run.Save;

/// <summary>
/// The run state when the current board started, kept without allocating (arrays are reused) so NewBoard and the
/// dev hooks stay cheap. Turned into a <see cref="RunSave"/> only when a mid-board save is written.
/// </summary>
internal sealed class RunSnapshot
{
    public ulong RunSeed;
    public int Ante, BoardInAnte, BoardsWon, Hearts, Gold, BestCombo, ShopVisit;
    public bool HasWon;
    public BigScore TotalScore, BestAction;
    public double BestActionChips, BestActionMult, ClockMs;
    public ItemDef?[] Items;
    public int[] ItemStates;
    public ConsumableDef?[] Consumables;
    public ConsumableDef? PendingMult;
    public string? Boss;
    public string Kit = "classic", Stake = "white";
    public bool Gentle, Seeded;
    /// <summary>Item slots in use (Hex Kit: 6); only these are saved.</summary>
    public int ItemCapacity;
    public readonly int[] MapLevels = new int[Scoring.ActionContext.NumberSlots];
    public int HeartsLost;

    public RunSnapshot(int itemSlots, int consumableSlots)
    {
        Items = new ItemDef?[itemSlots];
        ItemCapacity = itemSlots;
        ItemStates = new int[itemSlots];
        Consumables = new ConsumableDef?[consumableSlots];
    }

    public RunSave ToSave()
    {
        var items = new string?[ItemCapacity];
        for (int i = 0; i < items.Length; i++) items[i] = Items[i]?.Id;
        var cons = new string?[Consumables.Length];
        for (int i = 0; i < cons.Length; i++) cons[i] = Consumables[i]?.Id;
        return new RunSave
        {
            SaveVersion = SaveCodec.CurrentVersion,
            RunSeed = RunSeed,
            Ante = Ante,
            BoardInAnte = BoardInAnte,
            Boss = Boss,
            HasWon = HasWon,
            BoardsWon = BoardsWon,
            Hearts = Hearts,
            Gold = Gold,
            TotalScore = TotalScore.ToString(),
            BestAction = BestAction.ToString(),
            BestActionChips = BestActionChips,
            BestActionMult = BestActionMult,
            BestCombo = BestCombo,
            Items = items,
            ItemStates = ItemStates[..ItemCapacity],
            Kit = Kit,
            Stake = Stake,
            Gentle = Gentle,
            Seeded = Seeded,
            Consumables = cons,
            PendingMult = PendingMult?.Id,
            ShopVisit = ShopVisit,
            ClockMs = ClockMs,
            MapLevels = (int[])MapLevels.Clone(),
            HeartsLost = HeartsLost,
        };
    }
}
