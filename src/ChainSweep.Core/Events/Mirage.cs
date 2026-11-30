using System;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Mirage (boss only, The Liar): <c>liars</c> (3) revealed numbers show a value off by ±<c>offset</c> and
/// shimmer. The rules always use the true number; only <see cref="ShownNumber"/> lies. Liars are picked after actions,
/// while fewer than <c>liars</c> exist: up to <c>attemptsPerAction</c> random candidates per action (an open number ≥ 1
/// with a hidden neighbour), each kept only if the board stays solvable with every liar treated as unknown (§10.2:
/// "the solver check treats them as unknown"). The sign comes from the events stream; a lie never shows 0 or more
/// than the tile's neighbour count (the other sign is used, else the candidate is dropped).
/// </summary>
internal sealed class Mirage : IFieldEvent
{
    private readonly bool[] _liar;
    private readonly sbyte[] _shift;
    private readonly int[] _candidates;
    private int _count;

    public Mirage(EventDef def, int cellCount)
    {
        Def = def;
        _liar = new bool[cellCount];
        _shift = new sbyte[cellCount];
        _candidates = new int[cellCount];
    }

    public EventDef Def { get; }
    public int LiarCount => _count;
    public bool IsLiar(int cell) => _liar[cell];

    public void OnAction(IEventHost host, ActionContext action)
    {
        if (_count >= Def.Liars) return;
        var board = host.Board;
        var grid = board.Grid;
        int n = 0;
        for (int c = 0; c < board.Count; c++)
        {
            if (_liar[c]) continue;
            if ((board.FlagsAt(c) & (CellFlags.Revealed | CellFlags.Defused | CellFlags.Sand)) != CellFlags.Revealed) continue;
            if (board.NumberAt(c) < 1) continue;
            bool hiddenNext = false;
            foreach (int k in grid.Neighbours(c))
                if ((board.FlagsAt(k) & CellFlags.Revealed) == 0) { hiddenNext = true; break; }
            if (hiddenNext) _candidates[n++] = c;
        }
        var rng = host.EventRng;
        int tries = Math.Min(Def.AttemptsPerAction, n);
        for (int i = 0; i < tries && _count < Def.Liars; i++)
        {
            int j = i + rng.NextInt(n - i);
            (_candidates[i], _candidates[j]) = (_candidates[j], _candidates[i]);
            int c = _candidates[i];
            int number = board.NumberAt(c);
            int degree = grid.Neighbours(c).Length;
            int sign = rng.NextInt(2) == 0 ? -1 : 1;
            int shown = number + sign * Def.Offset;
            if (shown < 1 || shown > degree) { sign = -sign; shown = number + sign * Def.Offset; }
            if (shown < 1 || shown > degree) continue;
            _liar[c] = true;
            if (!host.Solver.CanClearFromState(board, _liar))
            {
                _liar[c] = false;
                continue;
            }
            _shift[c] = (sbyte)(sign * Def.Offset);
            _count++;
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.MirageNumber, Cell = c, Number = shown });
        }
    }

    public int ShownNumber(int cell, int trueNumber) => _liar[cell] ? trueNumber + _shift[cell] : trueNumber;

    public ulong Hash(ulong h)
    {
        h = Hash64.Combine(h, _count, 0);
        for (int c = 0; c < _liar.Length; c++)
            if (_liar[c]) h = Hash64.Combine(h, c, _shift[c]);
        return h;
    }
}
