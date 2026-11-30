using ChainSweep.Core.Common;
using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Events;

/// <summary>
/// The board's one event slot (GAMELOGIC §10.1.1: one event per board, never more). There is a single field, so two
/// events can never be active: <see cref="Activate"/> replaces whatever was there (Re-roll Weather, a Kit's forced
/// event). Tracks whether time cooldowns have started (the first dig, §10.1.5).
/// </summary>
public sealed class EventScheduler
{
    private IFieldEvent? _active;

    /// <summary>The active event, or null on a Normal board.</summary>
    public EventDef? Active => _active?.Def;

    /// <summary>The event arrived by replacement (its first trigger waits 1.5× its cooldown when it is a debuff).</summary>
    public bool Replaced { get; private set; }

    /// <summary>The first dig happened: time cooldowns are running.</summary>
    public bool Started { get; private set; }

    internal IFieldEvent? Instance => _active;

    internal void Clear()
    {
        _active = null;
        Replaced = false;
        Started = false;
    }

    /// <summary>Sets the board's event (null = Normal), replacing any other. Call before the first dig.</summary>
    internal void Activate(EventDef? def, IGrid grid, IEventHost host, bool replaced, double replacedFactor)
    {
        _active = def is null ? null : EventFactory.Create(def, grid);
        Replaced = replaced && def is not null;
        Started = false;
        // §10.1.3: only a debuff that arrived by replacement starts slow.
        _active?.OnBoardStart(host, Replaced && def!.IsDebuff ? replacedFactor : 1);
    }

    internal void Start(IEventHost host)
    {
        if (Started) return;
        Started = true;
        _active?.OnFirstDig(host);
    }

    internal ulong Hash(ulong h)
    {
        h = Hash64.Combine(h, _active?.Def.Id ?? "", (Replaced ? 1 : 0) | (Started ? 2 : 0), 0);
        return _active is null ? h : _active.Hash(h);
    }
}
