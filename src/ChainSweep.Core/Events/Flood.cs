using ChainSweep.Core.Board;
using ChainSweep.Core.Common;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Flood: every <c>cooldownActions</c> scoring actions (replaced: 1.5×) the water rises
/// <c>rowsPerRise</c> bands from the bottom. A band is a row (rect y, hex r: <see cref="IGrid.Coords"/>'s b); on hex,
/// <c>hexRisesByRow</c> false makes the bands the rings from the rim inwards instead (CLAUDE.md open question).
/// Hidden tiles under water can't be dug (dig, chord and Scan skip them); a revealed 0 next to flooded tiles drains
/// them, and a cascade drains what it opens.
/// Fairness (§10.3): if the rise would leave no dry hidden safe tile, it is skipped. Once the board's last dry safe
/// tiles are opened, the water recedes a band at a time until one is dry again (<c>recedeWhenNoDryTile</c>, CLAUDE.md
/// open question), so a board can always be finished.
/// </summary>
internal sealed class Flood : IFieldEvent
{
    private readonly int[] _band;  // per cell: 0 = the first band to flood (the bottom row)
    private readonly int _bands;
    private int _level;            // flooded bands, counted from the bottom
    private int _actionsLeft;      // scoring actions until the next rise

    public Flood(EventDef def, IGrid grid)
    {
        Def = def;
        _band = new int[grid.Count];
        bool rings = grid.Shape == GridShape.Hex && !def.HexRisesByRow;
        // Key: a larger key floods earlier (a lower row, or a ring nearer the rim).
        int maxKey = int.MinValue;
        for (int c = 0; c < grid.Count; c++)
        {
            int key = rings ? grid.Distance(c, grid.CentreCell) : grid.Coords(c).b;
            _band[c] = key;
            if (key > maxKey) maxKey = key;
        }
        int last = 0;
        for (int c = 0; c < grid.Count; c++)
        {
            _band[c] = maxKey - _band[c];
            if (_band[c] > last) last = _band[c];
        }
        _bands = last + 1;
    }

    public EventDef Def { get; }
    public int Level => _level;
    public int ActionsUntilRise => _actionsLeft;

    /// <summary>How many bands (rows, or hex rings) the board has.</summary>
    public int BandCount => _bands;

    /// <summary>The cell's band: 0 floods first.</summary>
    public int BandOf(int cell) => _band[cell];

    public void OnBoardStart(IEventHost host, double firstCooldownFactor) =>
        _actionsLeft = (int)System.Math.Ceiling(Def.CooldownActions * firstCooldownFactor);

    public bool BlocksDig(BoardState board, int cell) =>
        (board.FlagsAt(cell) & (CellFlags.Flooded | CellFlags.Revealed)) == CellFlags.Flooded;

    public void OnAction(IEventHost host, ActionContext action)
    {
        var board = host.Board;
        // A revealed 0 next to flooded tiles drains them (the cascade already drained what it opened).
        DrainAround(board, action.DirectCells);
        DrainAround(board, action.CascadeCells);
        if (--_actionsLeft <= 0)
        {
            _actionsLeft = Def.CooldownActions;
            Rise(host);
        }
        if (Def.RecedeWhenNoDryTile) RecedeIfStuck(host);
    }

    private static void DrainAround(BoardState board, System.ReadOnlySpan<int> cells)
    {
        var grid = board.Grid;
        for (int i = 0; i < cells.Length; i++)
        {
            int c = cells[i];
            if (board.NumberAt(c) != 0) continue;
            foreach (int n in grid.Neighbours(c))
                if ((board.FlagsAt(n) & CellFlags.Flooded) != 0) board.ClearFlag(n, CellFlags.Flooded);
        }
    }

    private static bool NextToOpenZero(BoardState board, int cell)
    {
        foreach (int n in board.Grid.Neighbours(cell))
        {
            var f = board.FlagsAt(n);
            if ((f & (CellFlags.Revealed | CellFlags.Defused)) == CellFlags.Revealed && board.NumberAt(n) == 0) return true;
        }
        return false;
    }

    private static bool IsHiddenSafe(CellFlags f) => (f & (CellFlags.Revealed | CellFlags.Mine)) == 0;

    private void Rise(IEventHost host)
    {
        var board = host.Board;
        int top = System.Math.Min(_bands, _level + Def.RowsPerRise); // flooded band count after the rise
        if (top == _level)
        {
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventSkipped, Id = Def.Id, Number = _level });
            return;
        }
        // Fairness check before anything changes: some hidden safe tile must stay dry.
        int dry = 0;
        for (int c = 0; c < board.Count && dry == 0; c++)
        {
            var f = board.FlagsAt(c);
            if (!IsHiddenSafe(f) || (f & CellFlags.Flooded) != 0) continue;
            if (_band[c] >= top || NextToOpenZero(board, c)) dry++;
        }
        if (board.SafeHiddenCount > 0 && dry == 0)
        {
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventSkipped, Id = Def.Id, Number = _level });
            return;
        }
        for (int c = 0; c < board.Count; c++)
        {
            int band = _band[c];
            if (band >= _level && band < top && !NextToOpenZero(board, c)) board.SetFlag(c, CellFlags.Flooded);
        }
        _level = top;
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventTriggered, Id = Def.Id, Number = _level });
    }

    private void RecedeIfStuck(IEventHost host)
    {
        var board = host.Board;
        if (board.SafeHiddenCount == 0 || _level == 0) return;
        bool changed = false;
        while (_level > 0 && !AnyDryHiddenSafe(board))
        {
            int band = _level - 1; // the top flooded band
            for (int c = 0; c < board.Count; c++)
            {
                if (_band[c] == band && (board.FlagsAt(c) & CellFlags.Flooded) != 0) board.ClearFlag(c, CellFlags.Flooded);
            }
            _level--;
            changed = true;
        }
        // Deeper flooded tiles drained earlier by a 0 can still be dry; if every hidden safe tile is in drained bands
        // the loop above ends at level 0, which drains everything.
        if (changed) host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventTriggered, Id = Def.Id, Number = _level });
    }

    /// <summary>A flooded tile is next to <paramref name="cell"/> (GAMELOGIC §8.5 Life Jacket).</summary>
    public static bool NextToWater(BoardState board, int cell)
    {
        foreach (int n in board.Grid.Neighbours(cell))
            if ((board.FlagsAt(n) & CellFlags.Flooded) != 0) return true;
        return false;
    }

    /// <summary>Life Jacket: the water recedes <paramref name="bands"/> bands at once (never below 0).</summary>
    public void Recede(IEventHost host, int bands)
    {
        var board = host.Board;
        bool changed = false;
        for (int k = 0; k < bands && _level > 0; k++)
        {
            int band = _level - 1;
            for (int c = 0; c < board.Count; c++)
                if (_band[c] == band && (board.FlagsAt(c) & CellFlags.Flooded) != 0) board.ClearFlag(c, CellFlags.Flooded);
            _level--;
            changed = true;
        }
        if (changed) host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventTriggered, Id = Def.Id, Number = _level });
    }

    private static bool AnyDryHiddenSafe(BoardState board)
    {
        var flags = board.Flags;
        for (int c = 0; c < flags.Length; c++)
            if (IsHiddenSafe(flags[c]) && (flags[c] & CellFlags.Flooded) == 0) return true;
        return false;
    }

    public ulong Hash(ulong h) => Hash64.Combine(h, _level, _actionsLeft);
}
