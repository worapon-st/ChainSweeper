using System;
using System.Collections.Generic;
using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Run;

/// <summary>
/// The rule changes one kit (GAMELOGIC §12) or one stake (§11.2) makes, as data from kits.json / stakes.json.
/// <see cref="RunRules"/> folds a kit, every stake up to the chosen one and the Gentle seed into the values the
/// rules read. Defaults change nothing.
/// </summary>
public sealed class RuleModifiers
{
    private static readonly Dictionary<string, int> NoPrices = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, double> NoWeights = new(StringComparer.Ordinal);

    /// <summary>Changes nothing (Classic, White).</summary>
    public static readonly RuleModifiers None = new();

    /// <summary>Replaces tuning.hearts.startingHearts (Speed Kit: 2).</summary>
    public int? StartingHearts { get; init; }
    /// <summary>Added to the starting hearts (Red: −1).</summary>
    public int HeartsDelta { get; init; }
    /// <summary>Added to the combo window on every board (Speed Kit +1000, Blue −500).</summary>
    public double ComboWindowMs { get; init; }
    /// <summary>Every target is multiplied by this (Green 1.2, Gold 1.5).</summary>
    public double TargetMult { get; init; } = 1;
    /// <summary>Added to every shop item and consumable price (Purple +1).</summary>
    public int ShopPriceDelta { get; init; }
    /// <summary>Consumable id → shop price (Orange: Re-roll Weather $8).</summary>
    public IReadOnlyDictionary<string, int> ConsumablePrices { get; init; } = NoPrices;
    /// <summary>Replaces economy.interestCap (Gold: $3).</summary>
    public int? InterestCap { get; init; }
    /// <summary>Extra item slots (Hex Kit +1).</summary>
    public int ItemSlots { get; init; }
    /// <summary>Every board of the run has this shape (Hex Kit: hex).</summary>
    public GridShape? BoardShape { get; init; }
    /// <summary>This event replaces the rolled one on every board (Desert Kit: Sandstorm, Lantern Kit: Fog).</summary>
    public string? ForcedEvent { get; init; }
    /// <summary>False turns no-guess generation off (Gambler Kit, GAMELOGIC §4.2.4).</summary>
    public bool NoGuess { get; init; } = true;
    /// <summary>Gambler Kit: a forced guess dug safely makes the next action's mult × this (1 = off).</summary>
    public double GuessRewardMult { get; init; } = 1;
    /// <summary>Item ids put in the first slots at run start (Desert Kit: Sand Sifter).</summary>
    public IReadOnlyList<string> StartingItems { get; init; } = Array.Empty<string>();
    /// <summary>Event id → roll weight on Small/Big Fields, also for boss-only events (Black: Mirage).</summary>
    public IReadOnlyDictionary<string, double> ExtraEventWeights { get; init; } = NoWeights;
}
