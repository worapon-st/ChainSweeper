using System;
using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Events;

/// <summary>Builds the per-board instance of an event (allocations happen here, at board start, never per action).</summary>
internal static class EventFactory
{
    public static IFieldEvent Create(EventDef def, IGrid grid) => def.Id switch
    {
        EventDef.SandstormId => new Sandstorm(def, grid.Count),
        EventDef.FogId => new Fog(def, grid.Count),
        EventDef.FloodId => new Flood(def, grid),
        EventDef.EclipseId => new Eclipse(def, grid.Count),
        EventDef.GoldRushId => new GoldRush(def, grid.Count),
        EventDef.BloodMoonId => new BloodMoon(def),
        EventDef.AftershockId => new Aftershock(def, grid.Count, grid.MaxDegree),
        EventDef.MirageId => new Mirage(def, grid.Count),
        _ => throw new ArgumentException($"Unknown event '{def.Id}'.", nameof(def)),
    };
}
