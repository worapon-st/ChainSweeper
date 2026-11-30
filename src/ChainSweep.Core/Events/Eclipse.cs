using System;

namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Eclipse: a number fades <c>fadeMs</c> (2.5 s) after its tile opens; hovering a tile shows its number
/// again. Never changes board state (ARCHITECTURE §9): it remembers when each tile opened and fills a
/// <see cref="VisibilityMask"/>. Replaced (§10.1.3): the tiles of the first action keep their numbers 1.5× as long.
/// </summary>
internal sealed class Eclipse : IFieldEvent
{
    private readonly VisibilityMask _mask;
    private readonly double[] _fadeAt;
    private double _firstFactor = 1;
    private bool _firstActionDone;

    public Eclipse(EventDef def, int cellCount)
    {
        Def = def;
        _mask = new VisibilityMask(cellCount);
        _fadeAt = new double[cellCount];
        Array.Fill(_fadeAt, double.PositiveInfinity);
    }

    public EventDef Def { get; }

    public void OnBoardStart(IEventHost host, double firstCooldownFactor) => _firstFactor = firstCooldownFactor;

    public void OnReveal(IEventHost host, int cell, bool cascade) =>
        // GAMELOGIC §8.5 Photographic Memory: numbers stay longer.
        _fadeAt[cell] = host.NowMs + (Def.FadeMs + host.Passive.EclipseFadeMs) * (_firstActionDone ? 1 : _firstFactor);

    public void OnAction(IEventHost host, Scoring.ActionContext action) => _firstActionDone = true;

    public VisibilityMask? Visibility(IEventHost host, int cursorCell)
    {
        double now = host.NowMs;
        _mask.Clear();
        for (int c = 0; c < _fadeAt.Length; c++)
            if (c != cursorCell && now >= _fadeAt[c]) _mask.HideNumber(c);
        return _mask;
    }
}
