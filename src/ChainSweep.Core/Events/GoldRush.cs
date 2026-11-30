using ChainSweep.Core.Board;
using ChainSweep.Core.Common;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Gold Rush (buff): <c>veins</c> hidden safe tiles hold gold veins, +$<c>goldPerVein</c> each when
/// dug, paid at once. The veins are placed right after the first action (mines exist and the start cascade is open),
/// uniformly from the hidden safe tiles with the <c>events</c> stream. They glint (CellFlags.Gold on a hidden tile).
/// A vein opened by a cascade pays too unless <c>paysOnCascade</c> is false (CLAUDE.md open question).
/// </summary>
internal sealed class GoldRush : IFieldEvent
{
    private readonly int[] _candidates;
    private bool _placed;
    private int _paid;

    public GoldRush(EventDef def, int cellCount)
    {
        Def = def;
        _candidates = new int[cellCount];
    }

    public EventDef Def { get; }
    public int VeinsPaid => _paid;

    public void OnAction(IEventHost host, ActionContext action)
    {
        if (_placed) return;
        _placed = true;
        var board = host.Board;
        int n = 0;
        for (int c = 0; c < board.Count; c++)
            if ((board.FlagsAt(c) & (CellFlags.Revealed | CellFlags.Mine)) == 0) _candidates[n++] = c;
        int take = Def.Veins < n ? Def.Veins : n;
        var rng = host.EventRng;
        for (int i = 0; i < take; i++)
        {
            int j = i + rng.NextInt(n - i);
            (_candidates[i], _candidates[j]) = (_candidates[j], _candidates[i]);
            board.SetFlag(_candidates[i], CellFlags.Gold);
        }
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.EventTriggered, Id = Def.Id, Number = take });
    }

    public void OnReveal(IEventHost host, int cell, bool cascade)
    {
        var board = host.Board;
        if ((board.FlagsAt(cell) & CellFlags.Gold) == 0) return;
        if (cascade && !Def.PaysOnCascade) return;
        board.ClearFlag(cell, CellFlags.Gold);
        _paid++;
        host.EmitEvent(new DomainEvent { Kind = DomainEventKind.GoldVeinDug, Cell = cell, Gold = Def.GoldPerVein });
        host.AddGold(Def.GoldPerVein);
    }

    public ulong Hash(ulong h) => Hash64.Combine(h, _placed ? 1 : 0, _paid);
}
