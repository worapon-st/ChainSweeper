namespace ChainSweep.Core.Run.Save;

/// <summary>An open shop: its offers, reroll count and the shop RNG's exact state (so later rerolls match).</summary>
public sealed class ShopSave
{
    public int Rerolls { get; set; }
    public int FreeRerolls { get; set; }
    public ulong RngState { get; set; }
    public ulong RngIncrement { get; set; }
    public OfferSave[] Items { get; set; } = System.Array.Empty<OfferSave>();
    public OfferSave[] Consumables { get; set; } = System.Array.Empty<OfferSave>();
}
