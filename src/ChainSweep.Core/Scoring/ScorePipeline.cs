using System;
using ChainSweep.Core.Common;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Content.Dto;
using ChainSweep.Core.Items;

namespace ChainSweep.Core.Scoring;

/// <summary>
/// Chips × Mult per action (GAMELOGIC §6.1–6.2): base chips, combo mult, board bonuses (Survey Maps, Tile Charms),
/// items left to right, then active consumable effects (Double Down), then the event's final mult (Blood Moon).
/// </summary>
public sealed class ScorePipeline
{
    private readonly ScoringTuning _t;

    public ScorePipeline(ScoringTuning tuning)
    {
        _t = tuning;
    }

    /// <summary>
    /// Fills <paramref name="ledger"/> and returns floor(chips × mult). <paramref name="pendingMult"/> is a waiting
    /// Double Down (or null); the caller consumes it.
    /// </summary>
    /// <param name="rewardMult">A kit's pending ×mult (Gambler Kit after a forced guess, GAMELOGIC §12); 1 = none.</param>
    /// <param name="rewardSource">Ledger source of that row (the kit id).</param>
    /// <param name="extras">Board bonus rows (Survey Maps, Tile Charms, GAMELOGIC §8.7–8.8), after the combo row.</param>
    public BigScore Score(ActionContext ctx, ItemSlots slots, Ledger ledger, ConsumableDef? pendingMult = null,
        double rewardMult = 1, string? rewardSource = null, ReadOnlySpan<ScoreOp> extras = default)
    {
        ledger.Clear();
        var board = ctx.Board;
        double chips = 0;
        // GAMELOGIC §6.2: mult starts at the base (1) before any op; chip rows show it so the ledger reads
        // "85 x 1 → +6 mult (combo) → 105 x 7" instead of a mult of 0 that jumps on the combo row.
        double mult = _t.MultBase;

        var direct = ctx.DirectCells;
        if (direct.Length > 0)
        {
            double sum = 0;
            for (int i = 0; i < direct.Length; i++)
                sum += _t.DirectChipsBase + _t.DirectChipsPerNumber * board.NumberAt(direct[i]);
            chips += sum;
            ledger.Add(new ScoreOp(OpKind.AddChips, sum, Ledger.SourceDirectTiles), chips, mult);
        }

        var cascade = ctx.CascadeCells;
        if (cascade.Length > 0)
        {
            double sum = 0;
            for (int i = 0; i < cascade.Length; i++)
                sum += _t.CascadeChipsBase + _t.CascadeChipsPerNumber * board.NumberAt(cascade[i]);
            chips += sum;
            ledger.Add(new ScoreOp(OpKind.AddChips, sum, Ledger.SourceCascadeTiles), chips, mult);
        }

        if (ctx.Kind == ActionKind.Chord)
        {
            chips += _t.ChordBonusChips;
            ledger.Add(new ScoreOp(OpKind.AddChips, _t.ChordBonusChips, Ledger.SourceChordBonus), chips, mult);
        }

        // GAMELOGIC §6.2: mult = 1 + 0.5 × combo, combo AFTER this action is counted. The combo row adds only
        // the 0.5 × combo part, so every row satisfies previous MultAfter (+/×) Value = MultAfter.
        // §8.5 Overclock adds to the per-step mult.
        double comboMult = (_t.MultPerCombo + slots.Passive.MultPerComboBonus) * ctx.ComboAfter;
        mult += comboMult;
        ledger.Add(new ScoreOp(OpKind.AddMult, comboMult, Ledger.SourceCombo), chips, mult);

        // §8.7–8.8: board bonuses (map levels, charms) before the items.
        for (int i = 0; i < extras.Length; i++)
        {
            Apply(extras[i].Kind, extras[i].Value, ref chips, ref mult);
            ledger.Add(extras[i], chips, mult);
        }

        // Items, left to right (slot order matters). §8.6: Mirror runs the next slot's ops as its own; each Twin
        // Engines next to an item runs that item's ops once more.
        int cap = slots.Capacity;
        int empty = 0;
        for (int s = 0; s < cap; s++) if (slots[s] is null) empty++;
        for (int s = 0; s < cap; s++)
        {
            ItemDef? item = slots[s];
            if (item is null) continue;
            int source = s;
            if (item.Copy == ItemCopy.Right)
            {
                source = s + 1;
                if (source >= cap || slots[source] is not { Copy: ItemCopy.None } copied) continue;
                item = copied;
            }
            else if (item.Copy != ItemCopy.None) continue;
            int times = 1 + (s > 0 && slots[s - 1] is { Copy: ItemCopy.Neighbours } ? 1 : 0) +
                        (s + 1 < cap && slots[s + 1] is { Copy: ItemCopy.Neighbours } ? 1 : 0);
            var slot = new OpSlot(s, slots.State(source), slots.BoardState(source), empty, s == cap - 1);
            var ops = item.OnActionOps;
            for (int o = 0; o < ops.Length; o++)
            {
                if (!ops[o].TryEvaluate(ctx, _t, slot, out double value)) continue;
                OpKind kind = ops[o].Kind;
                // An op that changes nothing (+0, ×1) adds no row, so the item doesn't jiggle for nothing.
                if (_t.SkipIdentityItemOps && (kind == OpKind.MulMult ? value == 1 : value == 0)) continue;
                for (int k = 0; k < times; k++)
                {
                    Apply(kind, value, ref chips, ref mult);
                    ledger.Add(new ScoreOp(kind, value, item.Id), chips, mult, s);
                }
            }
        }

        // GAMELOGIC §6.2: consumable effects after the items.
        if (pendingMult is not null)
        {
            mult *= pendingMult.Mult;
            ledger.Add(new ScoreOp(OpKind.MulMult, pendingMult.Mult, pendingMult.Id), chips, mult);
        }
        // Kit rewards are effects like a consumable's: after the items, before the event.
        if (rewardMult != 1)
        {
            mult *= rewardMult;
            ledger.Add(new ScoreOp(OpKind.MulMult, rewardMult, rewardSource ?? ""), chips, mult);
        }

        // GAMELOGIC §6.2: event modifiers last (Blood Moon ×2). The row's source is the event id.
        if (ctx.EventMult != 1)
        {
            mult *= ctx.EventMult;
            ledger.Add(new ScoreOp(OpKind.MulMult, ctx.EventMult, ctx.EventId ?? ""), chips, mult);
        }

        var score = BigScore.MultiplyFloor(chips, mult);
        ledger.Chips = chips;
        ledger.Mult = mult;
        ledger.Score = score;
        return score;
    }

    private static void Apply(OpKind kind, double value, ref double chips, ref double mult)
    {
        switch (kind)
        {
            case OpKind.AddChips: chips += value; break;
            case OpKind.AddMult: mult += value; break;
            case OpKind.MulMult: mult *= value; break;
        }
    }
}
