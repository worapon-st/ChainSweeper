using System;
using ChainSweep.Core.Common;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Content;
using ChainSweep.Core.Content.Dto;
using ChainSweep.Core.Items;
using ChainSweep.Core.Run.Save;

namespace ChainSweep.Core.Run;

/// <summary>
/// The between-boards shop (GAMELOGIC §9). Offers come from the <c>shop</c> RNG stream seeded per visit
/// (Hash64(runSeed, "shop", visit)), so a seed always shows the same shops for the same purchases, and rerolls
/// never touch the board streams (ARCHITECTURE §13). Buying and selling go through BoardSession (it owns the gold
/// and the slots); this class only holds and rolls the offers. Packs are not stocked yet (see CLAUDE.md).
/// </summary>
public sealed class Shop
{
    private static readonly Rarity[] FallbackOrder = { Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Legendary };

    private readonly ShopTuning _t;
    private readonly bool _allowDuplicates;
    private readonly ContentDb _content;
    private readonly ShopOffer[] _itemOffers;
    private readonly ShopOffer[] _consumableOffers;
    private readonly ItemDef[] _scratch;
    private Pcg32? _rng;
    private RunRules? _rules; // the run's prices (GAMELOGIC §11.2 Purple, Orange); null = list prices

    public Shop(Tuning tuning, ContentDb content)
    {
        _t = tuning.Shop;
        _allowDuplicates = tuning.Items.AllowDuplicateItems;
        _content = content;
        _itemOffers = new ShopOffer[Math.Max(0, _t.ItemOffers)];
        _consumableOffers = new ShopOffer[Math.Max(0, _t.ConsumableOffers)];
        _scratch = new ItemDef[content.ItemList.Count];
        Visit = -1;
    }

    public bool IsOpen { get; private set; }

    /// <summary>0-based index of the current (or last) shop visit in this run; -1 before the first.</summary>
    public int Visit { get; private set; }

    /// <summary>Rerolls made in this shop (the cost grows with each, GAMELOGIC §9).</summary>
    public int Rerolls { get; private set; }

    /// <summary>Free rerolls left in this shop (Boss Tag, GAMELOGIC §10.5). A free reroll doesn't raise the price.</summary>
    public int FreeRerolls { get; private set; }

    public int RerollCost => FreeRerolls > 0 ? 0 : _t.RerollBaseCost + _t.RerollCostStep * Rerolls + (_rules?.RerollSurcharge ?? 0);

    /// <summary>The run's prices (kits and stakes, GAMELOGIC §11.2): set at run start.</summary>
    internal void SetRules(RunRules? rules) => _rules = rules;

    /// <summary>Shop price of an item this run.</summary>
    public int PriceOf(ItemDef d) => _rules?.PriceOf(d) ?? d.Price;

    /// <summary>Shop price of a consumable this run.</summary>
    public int PriceOf(Consumables.ConsumableDef c) => _rules?.PriceOf(c) ?? c.Price;

    public ReadOnlySpan<ShopOffer> ItemOffers => _itemOffers;
    public ReadOnlySpan<ShopOffer> ConsumableOffers => _consumableOffers;

    internal void Open(ulong runSeed, int visit, ItemSlots owned)
    {
        _rng = RngStreams.Create(runSeed, RngStreams.Shop, visit);
        Visit = visit;
        Rerolls = 0;
        FreeRerolls = 0;
        IsOpen = true;
        RollItems(owned);
        RollConsumables();
    }

    internal void GrantFreeRerolls(int n) => FreeRerolls += n;

    internal void Reroll(ItemSlots owned)
    {
        if (FreeRerolls > 0) FreeRerolls--;
        else Rerolls++;
        RollItems(owned);
        if (_t.RerollIncludesConsumables) RollConsumables();
    }

    internal void MarkItemSold(int index) => _itemOffers[index] = _itemOffers[index] with { Sold = true };

    internal void MarkConsumableSold(int index) => _consumableOffers[index] = _consumableOffers[index] with { Sold = true };

    internal void Close() => IsOpen = false;

    internal void ResetRun()
    {
        IsOpen = false;
        Visit = -1;
        Rerolls = 0;
        FreeRerolls = 0;
        _rng = null;
        Array.Clear(_itemOffers);
        Array.Clear(_consumableOffers);
    }

    /// <summary>Visit counter only (a mid-board save restores it; the shop stays closed).</summary>
    internal void RestoreVisit(int visit) => Visit = visit;

    internal ShopSave Save()
    {
        var items = new OfferSave[_itemOffers.Length];
        for (int i = 0; i < items.Length; i++) items[i] = new OfferSave { Id = _itemOffers[i].Item?.Id, Sold = _itemOffers[i].Sold };
        var cons = new OfferSave[_consumableOffers.Length];
        for (int i = 0; i < cons.Length; i++) cons[i] = new OfferSave { Id = _consumableOffers[i].Consumable?.Id, Sold = _consumableOffers[i].Sold };
        return new ShopSave
        {
            Rerolls = Rerolls,
            FreeRerolls = FreeRerolls,
            RngState = _rng?.State ?? 0,
            RngIncrement = _rng?.Increment ?? 0,
            Items = items,
            Consumables = cons,
        };
    }

    /// <summary>Reopens a saved shop exactly: same cards, sold marks, reroll count and RNG position.</summary>
    internal void Restore(ShopSave s, int visit)
    {
        Visit = visit;
        Rerolls = s.Rerolls;
        FreeRerolls = s.FreeRerolls;
        _rng = Pcg32.FromState(s.RngState, s.RngIncrement);
        Array.Clear(_itemOffers);
        Array.Clear(_consumableOffers);
        for (int i = 0; i < _itemOffers.Length && i < s.Items.Length; i++)
        {
            if (s.Items[i].Id is not { } id) continue;
            var d = _content.Item(id);
            _itemOffers[i] = new ShopOffer(d, null, PriceOf(d), s.Items[i].Sold);
        }
        for (int i = 0; i < _consumableOffers.Length && i < s.Consumables.Length; i++)
        {
            if (s.Consumables[i].Id is not { } id) continue;
            var c = _content.Consumable(id);
            _consumableOffers[i] = new ShopOffer(null, c, PriceOf(c), s.Consumables[i].Sold);
        }
        IsOpen = true;
    }

    internal ulong StableHash(ulong h)
    {
        h = Hash64.Combine(h, IsOpen ? 1 : 0, Visit);
        if (!IsOpen) return h; // a closed shop's old cards and RNG are never used again
        h = Hash64.Combine(h, Rerolls, FreeRerolls);
        h = Hash64.Combine(h, unchecked((long)(_rng?.State ?? 0)), unchecked((long)(_rng?.Increment ?? 0)));
        foreach (var o in _itemOffers) h = Hash64.Combine(h, o.Id, o.Sold ? 1 : 0, o.Price);
        foreach (var o in _consumableOffers) h = Hash64.Combine(h, o.Id, o.Sold ? 1 : 0, o.Price);
        return h;
    }

    private void RollItems(ItemSlots owned)
    {
        Array.Clear(_itemOffers);
        for (int i = 0; i < _itemOffers.Length; i++)
        {
            ItemDef? pick = Pick(RollRarity(), owned, i);
            _itemOffers[i] = pick is null ? default : new ShopOffer(pick, null, PriceOf(pick), false);
        }
    }

    private void RollConsumables()
    {
        var all = _content.ConsumableList;
        for (int i = 0; i < _consumableOffers.Length; i++)
        {
            if (all.Count == 0) { _consumableOffers[i] = default; continue; }
            // Weighted by consumables.json "weight" (default 1).
            double total = 0;
            for (int k = 0; k < all.Count; k++) total += all[k].Weight;
            double roll = _rng!.NextDouble() * total;
            var c = all[all.Count - 1];
            for (int k = 0; k < all.Count; k++)
            {
                roll -= all[k].Weight;
                if (roll < 0) { c = all[k]; break; }
            }
            _consumableOffers[i] = new ShopOffer(null, c, PriceOf(c), false);
        }
    }

    private double Weight(Rarity r)
    {
        var w = _t.RarityWeights;
        return r switch
        {
            Rarity.Common => w.Common,
            Rarity.Uncommon => w.Uncommon,
            Rarity.Rare => w.Rare,
            _ => _t.LegendaryInShop ? w.Legendary : 0,
        };
    }

    /// <summary>GAMELOGIC §8 rarity weights (Common 70 / Uncommon 25 / Rare 4.5; Legendary only from packs).</summary>
    private Rarity RollRarity()
    {
        double total = 0;
        for (int i = 0; i < FallbackOrder.Length; i++) total += Weight(FallbackOrder[i]);
        double x = _rng!.NextDouble() * total;
        for (int i = 0; i < FallbackOrder.Length; i++)
        {
            double w = Weight(FallbackOrder[i]);
            if (w <= 0) continue;
            if (x < w) return FallbackOrder[i];
            x -= w;
        }
        return Rarity.Common;
    }

    /// <summary>Uniform among eligible items of the rolled rarity; if none is left, the next rarity in fallback order.</summary>
    private ItemDef? Pick(Rarity rolled, ItemSlots owned, int filled)
    {
        int n = Candidates(rolled, owned, filled);
        if (n == 0)
        {
            for (int i = 0; i < FallbackOrder.Length && n == 0; i++)
            {
                var r = FallbackOrder[i];
                if (r == rolled || Weight(r) <= 0) continue;
                n = Candidates(r, owned, filled);
            }
        }
        return n == 0 ? null : _scratch[_rng!.NextInt(n)];
    }

    private int Candidates(Rarity rarity, ItemSlots owned, int filled)
    {
        var list = _content.ItemList;
        int n = 0;
        for (int i = 0; i < list.Count; i++)
        {
            var d = list[i];
            if (d.Rarity != rarity) continue;
            if (!_allowDuplicates && (owned.Contains(d) || Offered(d, filled))) continue;
            _scratch[n++] = d;
        }
        return n;
    }

    private bool Offered(ItemDef d, int filled)
    {
        for (int i = 0; i < filled; i++) if (ReferenceEquals(_itemOffers[i].Item, d)) return true;
        return false;
    }
}
