using System;
using ChainSweep.Core.Content.Dto;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Items;

/// <summary>Tile-number parity filter for per-tile values and tile-count conditions (Items+ Odd One / Even Keel).</summary>
public enum NumberParity : byte
{
    Any,
    Odd,
    /// <summary>2, 4, 6, 8: 0 is not counted (GAMELOGIC §8.5 Even Keel).</summary>
    EvenNonZero,
}

/// <summary>Which tiles a tile-count condition looks at.</summary>
public enum TileSet : byte
{
    Revealed,
    Direct,
}

/// <summary>The slot an op is evaluated for: where its row lands, and the item state it reads (Mirror reads its source's).</summary>
public readonly record struct OpSlot(int Slot, int Counter, int BoardCounter, int EmptySlots, bool IsLast = false);

/// <summary>
/// One compiled item op (ARCHITECTURE.md §8): parsed once at load, evaluated with a switch per action
/// (no reflection, delegates, allocation or string parsing in the hot path).
/// </summary>
public readonly record struct ItemOp
{
    public OpKind Kind { get; init; }
    public OpValueKind ValueKind { get; init; }
    public double Amount { get; init; }
    /// <summary>Added to a per-expression (value = Base + floor(min(count, Cap) / Every) × Amount; 0 for most items).</summary>
    public double Base { get; init; }
    /// <summary>Divisor for per-expressions (≥ 1).</summary>
    public int Every { get; init; }
    /// <summary>Largest count a per-expression uses (0 = no cap).</summary>
    public int Cap { get; init; }
    /// <summary>Tile-number filter for the per-tile values (inclusive).</summary>
    public int MinNumber { get; init; }
    public int MaxNumber { get; init; }
    public NumberParity Parity { get; init; }
    public OpConditions Conditions { get; init; }
    public int ComboAtLeast { get; init; }
    public ActionKind Action { get; init; }
    /// <summary>Event id for <see cref="OpConditions.EventIs"/> (Fog Lamp: "fog"); a loaded string, compared ordinally.</summary>
    public string? EventId { get; init; }
    public int CascadeAtLeast { get; init; }
    public int FlagsAtLeast { get; init; }
    public int SameNumberMinTiles { get; init; }
    public int CentreRadius { get; init; }
    /// <summary>0-based slot for <see cref="OpConditions.SlotIs"/>; −1 = the last slot.</summary>
    public int SlotIs { get; init; }
    public TileSet TileSet { get; init; }
    public int TileMinNumber { get; init; }
    public int TileMaxNumber { get; init; }
    public int TileCountMin { get; init; }
    public int TileCountMax { get; init; }

    /// <summary>Evaluates with no slot context (slot 0, no counters).</summary>
    public bool TryEvaluate(ActionContext ctx, ScoringTuning tuning, out double value) =>
        TryEvaluate(ctx, tuning, default, out value);

    /// <summary>Returns false when a condition is not met (the op is skipped, no ledger row).</summary>
    public bool TryEvaluate(ActionContext ctx, ScoringTuning tuning, in OpSlot slot, out double value)
    {
        value = 0;
        if (Conditions != OpConditions.None && !ConditionsMet(ctx, slot)) return false;
        if (ValueKind == OpValueKind.Constant)
        {
            value = Amount;
            return true;
        }
        double count = ValueKind switch
        {
            OpValueKind.PerCombo => ctx.ComboAfter,
            OpValueKind.PerDirectTile => CountInRange(ctx, ctx.DirectCells),
            OpValueKind.PerCascadeTile => CountInRange(ctx, ctx.CascadeCells),
            OpValueKind.PerRevealedTile => CountInRange(ctx, ctx.DirectCells) + CountInRange(ctx, ctx.CascadeCells),
            OpValueKind.PerCorrectFlag => ctx.Board.CorrectFlagCount,
            OpValueKind.PerChordBonus => ctx.Kind == ActionKind.Chord ? tuning.ChordBonusChips : 0,
            OpValueKind.PerClickDistance => ctx.ClickDistance,
            OpValueKind.PerFlagAroundTarget => ctx.FlagsAroundTarget,
            OpValueKind.PerFlag => ctx.Board.FlagCount,
            OpValueKind.PerComboMsLeft => ctx.ComboMsLeft,
            OpValueKind.PerHeartLost => ctx.HeartsLost,
            OpValueKind.PerEmptySlot => slot.EmptySlots,
            OpValueKind.PerSlotCounter => slot.Counter,
            OpValueKind.PerBoardCounter => slot.BoardCounter,
            OpValueKind.PerFogEdgeChips => FogEdgeChips(ctx, tuning),
            _ => 0,
        };
        if (Cap > 0 && count > Cap) count = Cap;
        value = Base + Math.Floor(count / Every) * Amount;
        return true;
    }

    private bool Passes(int num) =>
        num >= MinNumber && num <= MaxNumber && Parity switch
        {
            NumberParity.Odd => (num & 1) == 1,
            NumberParity.EvenNonZero => num != 0 && (num & 1) == 0,
            _ => true,
        };

    private int CountInRange(ActionContext ctx, ReadOnlySpan<int> cells)
    {
        var board = ctx.Board;
        int n = 0;
        for (int i = 0; i < cells.Length; i++)
            if (Passes(board.NumberAt(cells[i]))) n++;
        return n;
    }

    /// <summary>GAMELOGIC §8.5 Night Vision: tiles exactly at the Fog radius from the action's tile count their base chips again.</summary>
    private static double FogEdgeChips(ActionContext ctx, ScoringTuning t)
    {
        if (ctx.FogRadius <= 0 || ctx.TargetCell < 0) return 0;
        var board = ctx.Board;
        var grid = board.Grid;
        double sum = 0;
        var direct = ctx.DirectCells;
        for (int i = 0; i < direct.Length; i++)
            if (grid.Distance(direct[i], ctx.TargetCell) == ctx.FogRadius)
                sum += t.DirectChipsBase + t.DirectChipsPerNumber * board.NumberAt(direct[i]);
        var cascade = ctx.CascadeCells;
        for (int i = 0; i < cascade.Length; i++)
            if (grid.Distance(cascade[i], ctx.TargetCell) == ctx.FogRadius)
                sum += t.CascadeChipsBase + t.CascadeChipsPerNumber * board.NumberAt(cascade[i]);
        return sum;
    }

    private bool ConditionsMet(ActionContext ctx, in OpSlot slot)
    {
        var c = Conditions;
        var board = ctx.Board;
        if ((c & OpConditions.ComboAtLeast) != 0 && ctx.ComboAfter < ComboAtLeast) return false;
        if ((c & OpConditions.ActionIs) != 0 && ctx.Kind != Action) return false;
        if ((c & OpConditions.EventIs) != 0 && !string.Equals(ctx.EventId, EventId, StringComparison.Ordinal)) return false;
        bool rect = board.Grid.Shape == GridShape.Rect;
        if ((c & OpConditions.BoardShapeRect) != 0 && !rect) return false;
        if ((c & OpConditions.BoardShapeHex) != 0 && rect) return false;
        if ((c & OpConditions.CascadeAtLeast) != 0 && ctx.CascadeCells.Length < CascadeAtLeast) return false;
        if ((c & OpConditions.FirstAction) != 0 && !ctx.IsFirstAction) return false;
        if ((c & OpConditions.FlagsAtLeast) != 0 && board.FlagCount < FlagsAtLeast) return false;
        if ((c & OpConditions.FlagsAllCorrect) != 0 && board.CorrectFlagCount != board.FlagCount) return false;
        // SlotIs −1 = the last slot (Anchor); the last slot moves with the slot count (Hex Kit: 11).
        if ((c & OpConditions.SlotIs) != 0 && (SlotIs < 0 ? !slot.IsLast : slot.Slot != SlotIs)) return false;
        if ((c & OpConditions.Armed) != 0 && slot.BoardCounter <= 0) return false;
        if ((c & OpConditions.NotArmed) != 0 && slot.BoardCounter > 0) return false;
        var direct = ctx.DirectCells;
        if ((c & OpConditions.DirectOnEdge) != 0)
        {
            var grid = board.Grid;
            bool any = false;
            for (int i = 0; i < direct.Length && !any; i++) any = grid.IsEdge(direct[i]);
            if (!any) return false;
        }
        if ((c & OpConditions.DirectNearCentre) != 0)
        {
            var grid = board.Grid;
            int centre = grid.CentreCell;
            bool any = false;
            for (int i = 0; i < direct.Length && !any; i++) any = grid.Distance(direct[i], centre) <= CentreRadius;
            if (!any) return false;
        }
        if ((c & OpConditions.DirectHasPair) != 0)
        {
            bool pair = false;
            for (int n = 0; n < ActionContext.NumberSlots && !pair; n++) pair = ctx.DirectWithNumber(n) >= 2;
            if (!pair) return false;
        }
        if ((c & OpConditions.DirectFullHouse) != 0 && !FullHouse(ctx)) return false;
        if ((c & OpConditions.RevealedSameNumber) != 0)
        {
            if (ctx.RevealedCount < SameNumberMinTiles) return false;
            bool one = false;
            for (int n = 0; n < ActionContext.NumberSlots && !one; n++) one = ctx.RevealedWithNumber(n) == ctx.RevealedCount;
            if (!one) return false;
        }
        if ((c & OpConditions.TileCount) != 0)
        {
            int k = 0;
            for (int n = TileMinNumber; n <= TileMaxNumber && n < ActionContext.NumberSlots; n++)
                k += TileSet == TileSet.Direct ? ctx.DirectWithNumber(n) : ctx.RevealedWithNumber(n);
            if (k < TileCountMin || k > TileCountMax) return false;
        }
        if ((c & OpConditions.CompletesLine) != 0 && !CompletesLine(ctx)) return false;
        return true;
    }

    /// <summary>GAMELOGIC §8.5 number hands: a Three of a kind (3+ equal direct numbers) and a different Pair (2+).</summary>
    private static bool FullHouse(ActionContext ctx)
    {
        int three = -1;
        for (int n = 0; n < ActionContext.NumberSlots; n++)
            if (ctx.DirectWithNumber(n) >= 3) { three = n; break; }
        if (three < 0) return false;
        for (int n = 0; n < ActionContext.NumberSlots; n++)
            if (n != three && ctx.DirectWithNumber(n) >= 2) return true;
        return false;
    }

    /// <summary>
    /// GAMELOGIC §8.5 Clean Sweep: some tile this action opened was the last hidden safe tile of its line (rect: row or
    /// column; hex: any of the three axial lines q, r, q + r).
    /// </summary>
    private static bool CompletesLine(ActionContext ctx)
    {
        var board = ctx.Board;
        var grid = board.Grid;
        var all = ctx.RevealedCount;
        var direct = ctx.DirectCells;
        var cascade = ctx.CascadeCells;
        for (int i = 0; i < all; i++)
        {
            int cell = i < direct.Length ? direct[i] : cascade[i - direct.Length];
            var (a, b) = grid.Coords(cell);
            if (grid is RectGrid rg)
            {
                if (LineClear(board, rg, a, b, 1, 0, rg.Width) || LineClear(board, rg, a, b, 0, 1, rg.Height)) return true;
            }
            else if (grid is HexGrid hg)
            {
                int span = 2 * hg.Radius + 1;
                if (LineClear(board, hg, a, b, 1, 0, span) || LineClear(board, hg, a, b, 0, 1, span) ||
                    LineClear(board, hg, a, b, 1, -1, span)) return true;
            }
        }
        return false;
    }

    /// <summary>True when the line through (a, b) along (da, db) has no hidden safe tile.</summary>
    private static bool LineClear(Board.BoardState board, IGrid grid, int a, int b, int da, int db, int span)
    {
        for (int k = -span; k <= span; k++)
        {
            if (grid.CellAt(a + k * da, b + k * db) is not { } c) continue;
            if (board.IsHidden(c) && !board.IsMine(c)) return false;
        }
        return true;
    }
}
