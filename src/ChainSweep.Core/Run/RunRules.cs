using System;
using System.Collections.Generic;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Content;
using ChainSweep.Core.Events;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Items;

namespace ChainSweep.Core.Run;

/// <summary>
/// The rule values of one run: the kit (GAMELOGIC §12), the chosen stake with every stake below it (§11.2 "stakes
/// stack downward") and the Gentle seed (§11.2), folded once at run start. The rules read these values (starting
/// hearts, combo window, target, prices, interest cap, slots, shape, event, no-guess); nothing else checks which
/// kit or stake is active. Built between boards, so it may allocate.
/// </summary>
public sealed class RunRules
{
    private readonly Dictionary<string, int> _consumablePrices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _extraEventWeights = new(StringComparer.Ordinal);
    private readonly List<ItemDef> _startingItems = new();
    private readonly bool _overrideIsFinal;
    private readonly bool _surchargeOnRerolls;

    private RunRules(Tuning t, KitDef kit, StakeDef stake, bool gentle)
    {
        Kit = kit;
        Stake = stake;
        Gentle = gentle;
        _overrideIsFinal = t.Meta.StakePriceOverrideIsFinal;
        _surchargeOnRerolls = t.Meta.StakeSurchargeOnRerolls;
    }

    public KitDef Kit { get; }
    public StakeDef Stake { get; }
    /// <summary>The offered Gentle run (combo window +2 s; a leaf in run history).</summary>
    public bool Gentle { get; }

    public int StartingHearts { get; private set; }
    /// <summary>Added to every board's combo window (kit + stakes + Gentle); the window is still clamped (§7).</summary>
    public double ComboWindowMs { get; private set; }
    public double TargetMult { get; private set; } = 1;
    public int ShopPriceDelta { get; private set; }
    /// <summary>The interest cap before item bonuses (Piggy Bank still adds to it).</summary>
    public int InterestCap { get; private set; }
    public int ItemSlotCount { get; private set; }
    /// <summary>Forced board shape, or null when the ante rules roll it.</summary>
    public GridShape? BoardShape { get; private set; }
    /// <summary>The event that replaces the rolled one on every board, or null.</summary>
    public EventDef? ForcedEvent { get; private set; }
    public bool NoGuess { get; private set; } = true;
    public double GuessRewardMult { get; private set; } = 1;
    public IReadOnlyList<ItemDef> StartingItems => _startingItems;
    /// <summary>Event roll weights that replace events.json's for Small/Big Fields (Black: Mirage); empty = none.</summary>
    public IReadOnlyDictionary<string, double> ExtraEventWeights => _extraEventWeights;

    public static RunRules Create(Tuning tuning, ContentDb content, KitDef kit, StakeDef stake, bool gentle)
    {
        if (tuning is null) throw new ArgumentNullException(nameof(tuning));
        if (content is null) throw new ArgumentNullException(nameof(content));
        var r = new RunRules(tuning, kit, stake, gentle);
        int? hearts = null;
        int heartsDelta = 0;
        int? interestCap = null;
        int slots = 0;
        var stakes = content.StakeList;
        for (int i = 0; i < stakes.Count && stakes[i].Level <= stake.Level; i++)
            r.Fold(stakes[i].Rules, content, ref hearts, ref heartsDelta, ref interestCap, ref slots);
        r.Fold(kit.Rules, content, ref hearts, ref heartsDelta, ref interestCap, ref slots);
        if (gentle) r.ComboWindowMs += tuning.Meta.GentleComboWindowMs;
        r.StartingHearts = Math.Max(tuning.Meta.MinStartingHearts, (hearts ?? tuning.Hearts.StartingHearts) + heartsDelta);
        r.InterestCap = interestCap ?? tuning.Economy.InterestCap;
        r.ItemSlotCount = Math.Max(1, tuning.Items.SlotCount + slots);
        return r;
    }

    private void Fold(RuleModifiers m, ContentDb content, ref int? hearts, ref int heartsDelta, ref int? interestCap, ref int slots)
    {
        if (m.StartingHearts is { } h) hearts = h;
        heartsDelta += m.HeartsDelta;
        ComboWindowMs += m.ComboWindowMs;
        TargetMult *= m.TargetMult;
        ShopPriceDelta += m.ShopPriceDelta;
        foreach (var kv in m.ConsumablePrices) _consumablePrices[kv.Key] = kv.Value;
        if (m.InterestCap is { } cap) interestCap = cap;
        slots += m.ItemSlots;
        if (m.BoardShape is { } shape) BoardShape = shape;
        if (m.ForcedEvent is { } ev) ForcedEvent = content.Event(ev);
        NoGuess &= m.NoGuess;
        GuessRewardMult *= m.GuessRewardMult;
        foreach (string id in m.StartingItems) _startingItems.Add(content.Item(id));
        foreach (var kv in m.ExtraEventWeights) _extraEventWeights[kv.Key] = kv.Value;
    }

    /// <summary>Shop price of an item (GAMELOGIC §11.2 Purple: +$1). Sell prices stay based on the list price.</summary>
    public int PriceOf(ItemDef item) => Math.Max(0, item.Price + ShopPriceDelta);

    /// <summary>Shop price of a consumable: an Orange-style override, else the list price, plus Purple's surcharge.</summary>
    public int PriceOf(ConsumableDef c)
    {
        if (_consumablePrices.TryGetValue(c.Id, out int p)) return Math.Max(0, _overrideIsFinal ? p : p + ShopPriceDelta);
        return Math.Max(0, c.Price + ShopPriceDelta);
    }

    /// <summary>Extra reroll cost (⚑ meta.stakeSurchargeOnRerolls).</summary>
    public int RerollSurcharge => _surchargeOnRerolls ? ShopPriceDelta : 0;
}
