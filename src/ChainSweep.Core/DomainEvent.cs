using ChainSweep.Core.Common;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core;

/// <summary>
/// One thing Core reports to Presentation (ARCHITECTURE.md §1: commands in, events out). A flat value type so
/// emitting events never allocates. Which fields are meaningful depends on <see cref="Kind"/>
/// (documented on <see cref="DomainEventKind"/>); the others keep their defaults.
/// </summary>
public readonly record struct DomainEvent
{
    public DomainEventKind Kind { get; init; }
    public int Cell { get; init; }
    public int Ring { get; init; }
    public int Number { get; init; }
    public bool IsCascade { get; init; }
    public int Combo { get; init; }
    public double WindowMs { get; init; }
    public int TierIndex { get; init; }
    public int Hearts { get; init; }
    public int MineCount { get; init; }
    public BigScore Score { get; init; }
    public ActionKind Action { get; init; }
    public ComboBreakReason BreakReason { get; init; }
    public BoardEndReason EndReason { get; init; }
    /// <summary>Item slot (ItemTriggered, CellHinted) or consumable slot (Consumable*).</summary>
    public int Slot { get; init; }
    public int Gold { get; init; }
    public double DurationMs { get; init; }
    /// <summary>Content id (consumable id for Consumable*); a reference to the loaded string, never allocated.</summary>
    public string? Id { get; init; }
    public ConsumableResult ConsumableResult { get; init; }
    /// <summary>EventStarted: the event replaced another one (Re-roll Weather).</summary>
    public bool Replaced { get; init; }
}