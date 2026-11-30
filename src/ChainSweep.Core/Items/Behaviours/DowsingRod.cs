namespace ChainSweep.Core.Items.Behaviours;

/// <summary>GAMELOGIC §8.3: on combo break, one safe hidden tile (uniform, <c>loot</c> stream) glows for a while.</summary>
internal sealed class DowsingRod : IItemBehaviour
{
    private readonly double _glowMs;

    public DowsingRod(double glowMs)
    {
        _glowMs = glowMs;
    }

    public uint Handles => ItemDef.Bit(Trigger.OnComboBreak);

    public void OnComboBreak(IItemHost host, int slot, ComboBreakReason reason, int lost)
    {
        var board = host.Board;
        if (!board.IsGenerated || board.SafeHiddenCount <= 0) return;
        int k = host.LootRng.NextInt(board.SafeHiddenCount);
        for (int c = 0; c < board.Count; c++)
        {
            if (board.IsRevealed(c) || board.IsMine(c)) continue;
            if (k-- > 0) continue;
            host.EmitEvent(new DomainEvent { Kind = DomainEventKind.CellHinted, Cell = c, Slot = slot, DurationMs = _glowMs });
            return;
        }
    }
}
