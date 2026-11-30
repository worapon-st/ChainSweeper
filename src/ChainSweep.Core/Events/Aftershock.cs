using System;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common;

namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Aftershock (boss only, The Quake): every <c>cooldownMs</c> (30 s, from the first dig) one hidden mine
/// moves to a neighbouring hidden tile. Revealed numbers that changed flash for <c>flashMs</c> (NumberChanged).
/// Fairness (§10.3), all checked before the move is kept: the target is not flagged and not within
/// <c>cursorSafeRadius</c> of the cursor; flagged mines don't move unless <c>canMoveFlaggedMines</c>; and the board must
/// stay solvable from what the player can see (<see cref="Solver.LogicSolver.CanClearFromState"/>). Up to
/// <c>attempts</c> random (mine, target) pairs are tried; if none passes, the shift is skipped (EventSkipped).
/// </summary>
internal sealed class Aftershock : IFieldEvent
{
    private readonly int[] _pairFrom;
    private readonly int[] _pairTo;
    private readonly int[] _around;    // revealed cells next to the moved mine's old or new tile
    private readonly int[] _before;    // their numbers before the move
    private double _shiftAt = double.PositiveInfinity;
    private double _firstFactor = 1;
    private int _shifts;

    public Aftershock(EventDef def, int cellCount, int maxDegree)
    {
        Def = def;
        _pairFrom = new int[cellCount * maxDegree];
        _pairTo = new int[cellCount * maxDegree];
        _around = new int[maxDegree * 2];
        _before = new int[maxDegree * 2];
    }

    public EventDef Def { get; }
    public bool UsesCursor => true;
    public int Shifts => _shifts;
    // GAMELOGIC §8.5 Seismograph: the shift is planned (and its mine's area shown) this long before it happens.
    private double _seismoMs;
    private bool _warned;
    private int _planFrom = -1, _planTo = -1;

    public double NextDueMs => _seismoMs > 0 && !_warned ? _shiftAt - _seismoMs : _shiftAt;

    public void OnBoardStart(IEventHost host, double firstCooldownFactor) => _firstFactor = firstCooldownFactor;

    public void OnFirstDig(IEventHost host)
    {
        _shiftAt = host.NowMs + Def.CooldownMs * _firstFactor;
        // Read at the first dig, not at board start: a mid-board load restores the slots after the board is rebuilt.
        _seismoMs = host.Passive.SeismographMs;
    }

    public void Postpone(double ms)
    {
        if (!double.IsPositiveInfinity(_shiftAt)) _shiftAt += ms;
    }

    public void OnDue(IEventHost host)
    {
        if (_seismoMs > 0 && !_warned)
        {
            _warned = true;
            int pairs = CollectPairs(host);
            if (pairs > 0)
            {
                int j = host.EventRng.NextInt(pairs);
                _planFrom = _pairFrom[j];
                _planTo = _pairTo[j];
                host.EmitEvent(new DomainEvent { Kind = DomainEventKind.ShiftWarning, Cell = _planFrom, DurationMs = _shiftAt - host.NowMs });
            }
            return;
        }
        _warned = false;
        _shiftAt += Def.CooldownMs;
        Shift(host);
    }

    private int CollectPairs(IEventHost host)
    {
        var board = host.Board;
        var grid = board.Grid;
        int cursor = host.CursorCell;
        int pairs = 0;
        for (int m = 0; m < board.Count; m++)
        {
            CellFlags f = board.FlagsAt(m);
            if ((f & (CellFlags.Mine | CellFlags.Revealed)) != CellFlags.Mine) continue;
            if (!Def.CanMoveFlaggedMines && (f & CellFlags.Flagged) != 0) continue;
            foreach (int t in grid.Neighbours(m))
            {
                if ((board.FlagsAt(t) & (CellFlags.Mine | CellFlags.Revealed | CellFlags.Flagged)) != 0) continue;
                if (GridDistance.NearCursor(grid, cursor, t, Def.CursorSafeRadius)) continue;
                _pairFrom[pairs] = m;
                _pairTo[pairs] = t;
                pairs++;
            }
        }
        return pairs;
    }

    private void Shift(IEventHost host)
    {
        var board = host.Board;
        int pairs = CollectPairs(host);
        // Seismograph: the planned pair goes first when it is still allowed (the fairness checks still apply).
        if (_planFrom >= 0)
        {
            for (int i = 0; i < pairs; i++)
            {
                if (_pairFrom[i] != _planFrom || _pairTo[i] != _planTo) continue;
                (_pairFrom[0], _pairFrom[i]) = (_pairFrom[i], _pairFrom[0]);
                (_pairTo[0], _pairTo[i]) = (_pairTo[i], _pairTo[0]);
                int around = CollectAround(board, _planFrom, _planTo);
                board.MoveMine(_planFrom, _planTo);
                _planFrom = _planTo = -1;
                if (host.Solver.CanClearFromState(board))
                {
                    Report(host, board, around);
                    return;
                }
                board.MoveMine(_pairTo[0], _pairFrom[0]);
                break;
            }
            _planFrom = _planTo = -1;
        }
        ShiftRandom(host, pairs);
    }

    private void Report(IEventHost host, BoardState board, int around)
    {
        _shifts++;
        for (int k = 0; k < around; k++)
        {
            int c = _around[k];
            int now = board.NumberAt(c);
            if (now != _before[k])
                host.EmitEvent(new DomainEvent { Kind = DomainEventKind.NumberChanged, Cell = c, Number = now, DurationMs = Def.FlashMs });
        }
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventTriggered, Id = Def.Id, Number = _shifts });
    }

    private void ShiftRandom(IEventHost host, int pairs)
    {
        var board = host.Board;
        var rng = host.EventRng;
        var solver = host.Solver;
        int tries = Math.Min(Def.Attempts, pairs);
        for (int i = 0; i < tries; i++)
        {
            // Draw without repeats: swap the pick to the front of the remaining range.
            int j = i + rng.NextInt(pairs - i);
            (_pairFrom[i], _pairFrom[j]) = (_pairFrom[j], _pairFrom[i]);
            (_pairTo[i], _pairTo[j]) = (_pairTo[j], _pairTo[i]);
            int from = _pairFrom[i], to = _pairTo[i];
            int around = CollectAround(board, from, to);
            board.MoveMine(from, to);
            if (!solver.CanClearFromState(board))
            {
                board.MoveMine(to, from);
                continue;
            }
            // Only the numbers the player can see are reported: never where the mine went (ARTSTYLE §9).
            Report(host, board, around);
            return;
        }
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventSkipped, Id = Def.Id, Number = _shifts });
    }

    private int CollectAround(BoardState board, int from, int to)
    {
        int n = 0;
        foreach (int c in board.Grid.Neighbours(from)) n = Add(board, c, n);
        foreach (int c in board.Grid.Neighbours(to)) n = Add(board, c, n);
        return n;
    }

    private int Add(BoardState board, int c, int n)
    {
        if ((board.FlagsAt(c) & (CellFlags.Revealed | CellFlags.Defused)) != CellFlags.Revealed) return n;
        for (int k = 0; k < n; k++) if (_around[k] == c) return n;
        _around[n] = c;
        _before[n] = board.NumberAt(c);
        return n + 1;
    }

    public ulong Hash(ulong h)
    {
        h = Hash64.Combine(h, BitConverter.DoubleToInt64Bits(_shiftAt), _shifts);
        return _seismoMs > 0 ? Hash64.Combine(h, _planFrom, (_planTo << 1) | (_warned ? 1 : 0)) : h;
    }
}
