namespace ChainSweep.Core.Events;

/// <summary>
/// GAMELOGIC §10.2 Fog: only tiles within <c>radius</c> (2 = 5×5; The Veil: 1; Fog Lamp +1) of the cursor show their
/// numbers. Outside, revealed tiles look flat and unnumbered; flags stay visible. Never changes board state
/// (ARCHITECTURE §9): it only fills a <see cref="VisibilityMask"/>.
/// </summary>
internal sealed class Fog : IFieldEvent
{
    private readonly VisibilityMask _mask;

    public Fog(EventDef def, int cellCount)
    {
        Def = def;
        _mask = new VisibilityMask(cellCount);
    }

    public EventDef Def { get; }

    public int Radius(IEventHost host) => Def.Radius + host.Passive.FogRadius;

    public VisibilityMask? Visibility(IEventHost host, int cursorCell)
    {
        var board = host.Board;
        var grid = board.Grid;
        int r = Radius(host);
        _mask.Clear();
        for (int c = 0; c < board.Count; c++)
            if (!GridDistance.NearCursor(grid, cursorCell, c, r)) _mask.Fog(c);
        return _mask;
    }
}
