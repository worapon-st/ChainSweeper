using System;

namespace ChainSweep.Core.Consumables;

/// <summary>
/// Timed consumable state (ARCHITECTURE §3): when Freeze ends and a pending Double Down. Scan resolves immediately
/// as an action inside BoardSession. Times are absolute game time, so splitting the same span into more or fewer
/// ticks gives bit-identical results (replays merge ticks, ARCHITECTURE §14). Pure data plus rules; no allocation.
/// </summary>
internal sealed class ConsumableRunner
{
    /// <summary>Game time at which Freeze ends; the combo timer doesn't drain before it.</summary>
    public double FreezeUntilMs { get; private set; }

    /// <summary>Double Down waiting for the next scoring action (carries over to the next board), or null.</summary>
    public ConsumableDef? PendingMult { get; private set; }

    public double FreezeRemainingMs(double nowMs) => Math.Max(0, FreezeUntilMs - nowMs);

    /// <summary>Freeze from a second use stacks on the remaining time. Returns the frozen time added.</summary>
    public double Freeze(ConsumableDef def, double nowMs)
    {
        FreezeUntilMs = Math.Max(FreezeUntilMs, nowMs) + def.DurationMs;
        return def.DurationMs;
    }

    public ConsumableResult DoubleDown(ConsumableDef def)
    {
        if (PendingMult is not null) return ConsumableResult.AlreadyActive;
        PendingMult = def;
        return ConsumableResult.Used;
    }

    public void ClearPendingMult() => PendingMult = null;

    /// <summary>Save/load: restores a pending Double Down.</summary>
    public void SetPendingMult(ConsumableDef? def) => PendingMult = def;

    /// <summary>A new board: the frozen timer has nothing left to protect.</summary>
    public void ResetBoard(double nowMs) => FreezeUntilMs = nowMs;

    public void ResetRun(double nowMs)
    {
        FreezeUntilMs = nowMs;
        PendingMult = null;
    }
}
