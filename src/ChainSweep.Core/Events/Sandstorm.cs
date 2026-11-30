using ChainSweep.Core.Common;

namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Sandstorm: every <c>cooldownMs</c> (The Dune: 10 s) a gust buries tilesMin–tilesMax random revealed
/// tiles in sand; a wind warning comes <c>warningMs</c> before. Sand tiles stay revealed (known safe) but hide their
/// number until dug again (BoardSession scores that as <see cref="Scoring.ActionKind.SandRedig"/>).
/// Fairness (§10.3): never the tile under the cursor or its neighbours (<c>cursorSafeRadius</c>), checked before any
/// tile changes. The cooldown starts at the first dig and only runs while the board is active and unpaused.
/// </summary>
internal sealed class Sandstorm : IFieldEvent
{
    private readonly int[] _candidates;
    private double _gustAt = double.PositiveInfinity;
    private bool _warned;
    private double _firstFactor = 1;

    public Sandstorm(EventDef def, int cellCount)
    {
        Def = def;
        _candidates = new int[cellCount];
    }

    public EventDef Def { get; }
    public bool UsesCursor => true;

    /// <summary>Game time of the next gust (+∞ before the first dig).</summary>
    public double GustAtMs => _gustAt;

    public double NextDueMs => _warned ? _gustAt : _gustAt - Def.WarningMs;

    public void OnBoardStart(IEventHost host, double firstCooldownFactor) => _firstFactor = firstCooldownFactor;

    public void OnFirstDig(IEventHost host)
    {
        _gustAt = host.NowMs + Def.CooldownMs * _firstFactor;
        _warned = false;
    }

    public void OnDue(IEventHost host)
    {
        if (!_warned)
        {
            // ARTSTYLE §9: the wind arrow sweeps across the board edge before the gust (wind blows left to right).
            _warned = true;
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventWarning, Id = Def.Id, DurationMs = _gustAt - host.NowMs });
            return;
        }
        Gust(host);
        _gustAt += Def.CooldownMs;
        _warned = false;
    }

    private void Gust(IEventHost host)
    {
        var board = host.Board;
        var grid = board.Grid;
        int cursor = host.CursorCell;
        // Fairness first: only revealed, numbered-or-zero safe tiles away from the cursor can get sand.
        int n = 0;
        for (int c = 0; c < board.Count; c++)
        {
            var f = board.FlagsAt(c);
            if ((f & Board.CellFlags.Revealed) == 0 || (f & (Board.CellFlags.Defused | Board.CellFlags.Sand)) != 0) continue;
            if (GridDistance.NearCursor(grid, cursor, c, Def.CursorSafeRadius)) continue;
            _candidates[n++] = c;
        }
        var rng = host.EventRng;
        int want = Def.TilesMin + rng.NextInt(Def.TilesMax - Def.TilesMin + 1);
        int take = want < n ? want : n;
        // Partial Fisher–Yates: the first `take` candidates are the gust's tiles.
        for (int i = 0; i < take; i++)
        {
            int j = i + rng.NextInt(n - i);
            (_candidates[i], _candidates[j]) = (_candidates[j], _candidates[i]);
        }
        // ARTSTYLE §9: tiles fill left to right, so emit them in column order (insertion sort: take ≤ tilesMax).
        for (int i = 1; i < take; i++)
        {
            // Screen column order: rect x, hex 2q + r (IGrid.HalfColumn).
            int v = _candidates[i], x = grid.HalfColumn(v), k = i - 1;
            while (k >= 0 && grid.HalfColumn(_candidates[k]) > x) { _candidates[k + 1] = _candidates[k]; k--; }
            _candidates[k + 1] = v;
        }
        for (int i = 0; i < take; i++)
        {
            board.SetFlag(_candidates[i], Board.CellFlags.Sand);
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.SandFilled, Cell = _candidates[i], Ring = i });
        }
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventTriggered, Id = Def.Id, Number = take });
    }

    public void Postpone(double ms)
    {
        if (!double.IsPositiveInfinity(_gustAt)) _gustAt += ms;
    }

    public ulong Hash(ulong h) => Hash64.Combine(h, System.BitConverter.DoubleToInt64Bits(_gustAt), _warned ? 1 : 0);
}
