using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Items.Behaviours;

// GAMELOGIC §8.5–8.6 (Items+). Small stateless behaviours; their numbers come from items.json "params".
// Run state (SlotState) is saved with the slot; board state (SlotBoardState) resets every board and is rebuilt by replays.

/// <summary>Fossil: the run counter grows by the 0s each action reveals (before its ops read it).</summary>
internal sealed class CountZeros : IItemBehaviour
{
    public uint Handles => ItemDef.Bit(Trigger.OnAction);
    public void BeforeScore(IItemHost host, int slot, ActionContext ctx) => host.SlotState(slot) += ctx.RevealedWithNumber(0);
}

/// <summary>Pickaxe Collection: +1 to the run counter per board Full Cleared while held.</summary>
internal sealed class CountFullClears : IItemBehaviour
{
    public uint Handles => ItemDef.Bit(Trigger.OnBoardEnd);
    public void OnBoardEnd(IItemHost host, int slot, BoardEndReason reason)
    {
        if (reason == BoardEndReason.FullClear) host.SlotState(slot)++;
    }
}

/// <summary>Bounty Hunter: the run counter adds the flags left on mines when each board ends.</summary>
internal sealed class CountCorrectFlags : IItemBehaviour
{
    public uint Handles => ItemDef.Bit(Trigger.OnBoardEnd);
    public void OnBoardEnd(IItemHost host, int slot, BoardEndReason reason) => host.SlotState(slot) += host.Board.CorrectFlagCount;
}

/// <summary>Rolling Stone: +1 per board ended without a combo break (not out of hearts); any break resets the counter.</summary>
internal sealed class RollingStone : IItemBehaviour
{
    public uint Handles => ItemDef.Bit(Trigger.OnComboBreak) | ItemDef.Bit(Trigger.OnBoardEnd);

    public void OnComboBreak(IItemHost host, int slot, ComboBreakReason reason, int lost)
    {
        host.SlotState(slot) = 0;
        host.SlotBoardState(slot) = 1;
    }

    public void OnBoardEnd(IItemHost host, int slot, BoardEndReason reason)
    {
        if (host.SlotBoardState(slot) == 0 && reason != BoardEndReason.OutOfHearts) host.SlotState(slot)++;
    }
}

/// <summary>Snowball: +1 per combo tier reached; a mine dig resets it.</summary>
internal sealed class Snowball : IItemBehaviour
{
    public uint Handles => ItemDef.Bit(Trigger.OnComboTier) | ItemDef.Bit(Trigger.OnMineHit);
    public void OnComboTier(IItemHost host, int slot) => host.SlotState(slot)++;
    public void OnMineDug(IItemHost host, int slot) => host.SlotState(slot) = 0;
}

/// <summary>Golden Shovel: +gold per <c>tiles</c> tiles revealed while held (the remainder carries over, saved).</summary>
internal sealed class GoldPerTiles : IItemBehaviour
{
    private readonly int _tiles;
    private readonly int _gold;

    public GoldPerTiles(int tiles, int gold)
    {
        _tiles = tiles;
        _gold = gold;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnAction);

    public void BeforeScore(IItemHost host, int slot, ActionContext ctx)
    {
        ref int n = ref host.SlotState(slot);
        n += ctx.RevealedCount;
        int pay = 0;
        while (n >= _tiles)
        {
            n -= _tiles;
            pay += _gold;
        }
        if (pay != 0)
        {
            host.AddGold(pay);
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.ItemTriggered, Slot = slot, Gold = pay });
        }
    }
}

/// <summary>Encore: a break at <c>minCombo</c>+ arms the item; the next scoring action reads it (×3 op), then it is spent.</summary>
internal sealed class Encore : IItemBehaviour
{
    private readonly int _minCombo;

    public Encore(int minCombo)
    {
        _minCombo = minCombo;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnComboBreak) | ItemDef.Bit(Trigger.OnAction);

    public void OnComboBreak(IItemHost host, int slot, ComboBreakReason reason, int lost)
    {
        if (lost >= _minCombo) host.SlotBoardState(slot) = 1;
    }

    public void AfterScore(IItemHost host, int slot, ActionContext ctx) => host.SlotBoardState(slot) = 0;
}

/// <summary>Safety Net: the board's first break keeps floor(combo / divisor) instead of 0.</summary>
internal sealed class SafetyNet : IItemBehaviour
{
    private readonly int _divisor;

    public SafetyNet(int divisor)
    {
        _divisor = divisor;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnComboBreak);

    public int ComboAfterBreak(IItemHost host, int slot, int lost)
    {
        ref int used = ref host.SlotBoardState(slot);
        int keep = lost / _divisor;
        if (used != 0 || keep < 1) return 0;
        used = 1;
        return keep;
    }
}

/// <summary>Mind Reader: the board's first wrong flag (on a safe tile, once mines exist) shakes (FlagWarned).</summary>
internal sealed class MindReader : IItemBehaviour
{
    public uint Handles => ItemDef.Bit(Trigger.OnFlag);

    public void OnFlag(IItemHost host, int slot, int cell)
    {
        ref int used = ref host.SlotBoardState(slot);
        var board = host.Board;
        if (used != 0 || !board.IsGenerated || board.IsMine(cell)) return;
        used = 1;
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.FlagWarned, Cell = cell, Slot = slot });
    }
}

/// <summary>
/// Treasure Map: after the board's first action, one hidden safe tile (uniform, loot stream) holds gold and glints
/// (CellTreasure). Opening it pays (TreasureFound). Board state: 0 = not placed, cell + 1 = waiting, −1 = found / none.
/// </summary>
internal sealed class TreasureMap : IItemBehaviour
{
    private readonly int _gold;

    public TreasureMap(int gold)
    {
        _gold = gold;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnAction) | ItemDef.Bit(Trigger.OnReveal);

    public void AfterScore(IItemHost host, int slot, ActionContext ctx)
    {
        ref int st = ref host.SlotBoardState(slot);
        var board = host.Board;
        if (st != 0 || !board.IsGenerated) return;
        if (board.SafeHiddenCount <= 0) { st = -1; return; }
        int k = host.LootRng.NextInt(board.SafeHiddenCount);
        for (int c = 0; c < board.Count; c++)
        {
            if (board.IsRevealed(c) || board.IsMine(c)) continue;
            if (k-- > 0) continue;
            st = c + 1;
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.CellTreasure, Cell = c, Slot = slot });
            return;
        }
        st = -1;
    }

    public void OnReveal(IItemHost host, int slot, int cell)
    {
        ref int st = ref host.SlotBoardState(slot);
        if (st != cell + 1) return;
        st = -1;
        host.AddGold(_gold);
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.TreasureFound, Cell = cell, Slot = slot, Gold = _gold });
    }

    /// <summary>The waiting treasure cell, or −1.</summary>
    public static int CellOf(int boardState) => boardState > 0 ? boardState - 1 : -1;
}

/// <summary>Dune Rider: each EventTriggered of <c>event</c> arms the item for the next <c>actions</c> scoring actions.</summary>
internal sealed class DuneRider : IItemBehaviour
{
    private readonly string _eventId;
    private readonly int _actions;

    public DuneRider(string eventId, int actions)
    {
        _eventId = eventId;
        _actions = actions;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnEvent) | ItemDef.Bit(Trigger.OnAction);

    public void OnEventTriggered(IItemHost host, int slot, string eventId)
    {
        if (string.Equals(eventId, _eventId, System.StringComparison.Ordinal)) host.SlotBoardState(slot) = _actions;
    }

    public void AfterScore(IItemHost host, int slot, ActionContext ctx)
    {
        ref int n = ref host.SlotBoardState(slot);
        if (n > 0) n--;
    }
}

/// <summary>Hot Potato: the board counter grows by 1 per action (its op reads it); an action at combo 0 costs gold.</summary>
internal sealed class HotPotato : IItemBehaviour
{
    private readonly int _goldCost;

    public HotPotato(int goldCost)
    {
        _goldCost = goldCost;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnAction);

    public void BeforeScore(IItemHost host, int slot, ActionContext ctx)
    {
        host.SlotBoardState(slot)++;
        if (ctx.ComboBefore == 0 && _goldCost > 0) host.AddGold(-_goldCost);
    }
}

/// <summary>Gambler's Coin: each action flips the coin stream; the board counter is 1 on a win (×2 op), 0 on a loss (×0.5 op).</summary>
internal sealed class CoinFlip : IItemBehaviour
{
    private readonly double _winChance;

    public CoinFlip(double winChance)
    {
        _winChance = winChance;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnAction);

    public void BeforeScore(IItemHost host, int slot, ActionContext ctx) =>
        host.SlotBoardState(slot) = host.CoinRng.NextDouble() < _winChance ? 1 : 0;
}
