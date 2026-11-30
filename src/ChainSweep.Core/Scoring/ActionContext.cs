using System;
using ChainSweep.Core.Board;

namespace ChainSweep.Core.Scoring;

/// <summary>
/// Everything the score pipeline and items may read about one action (ARCHITECTURE.md §7).
/// Backed by the session's reusable buffers: no allocation per action.
/// </summary>
public sealed class ActionContext
{
    /// <summary>Numbers are 0..8 (rect) / 0..6 (hex).</summary>
    public const int NumberSlots = 9;

    private int[] _cells = Array.Empty<int>();
    private int _directCount;
    private int _cascadeCount;
    private readonly int[] _directByNumber = new int[NumberSlots];
    private readonly int[] _revealedByNumber = new int[NumberSlots];

    public ActionKind Kind { get; private set; }
    public BoardState Board { get; private set; } = null!;

    /// <summary>Combo count after this action is counted (GAMELOGIC §6.2).</summary>
    public int ComboAfter { get; private set; }

    public ReadOnlySpan<int> DirectCells => new(_cells, 0, _directCount);
    public ReadOnlySpan<int> CascadeCells => new(_cells, _directCount, _cascadeCount);

    /// <summary>This board's event id (null on a Normal board): item conditions such as Fog Lamp's "during Fog".</summary>
    public string? EventId { get; private set; }

    /// <summary>The event's final mult (Blood Moon ×2), applied last (GAMELOGIC §6.2); 1 = none.</summary>
    public double EventMult { get; private set; } = 1;

    // ---- Items+ (GAMELOGIC §8.5): filled by BoardSession before scoring; defaults for a bare context (tests) ----

    /// <summary>The action's tile (dig target, chord number, Scan centre); −1 when unknown.</summary>
    public int TargetCell { get; private set; } = -1;
    /// <summary>Tile distance from the previous scoring action's tile (0 on the board's first action).</summary>
    public int ClickDistance { get; private set; }
    /// <summary>The board's first scoring action.</summary>
    public bool IsFirstAction { get; private set; }
    /// <summary>Combo before this action counted (0 = this action starts a new chain).</summary>
    public int ComboBefore { get; private set; }
    /// <summary>ms that were left on the combo bar when the action came (0 at combo 0).</summary>
    public double ComboMsLeft { get; private set; }
    public int FlagsAroundTarget { get; private set; }
    /// <summary>Hearts lost this run (Glass Heart).</summary>
    public int HeartsLost { get; private set; }
    /// <summary>The Fog radius when Fog is the board's event, else 0 (Night Vision).</summary>
    public int FogRadius { get; private set; }

    /// <summary>Direct tiles showing <paramref name="number"/>.</summary>
    public int DirectWithNumber(int number) => (uint)number < NumberSlots ? _directByNumber[number] : 0;

    /// <summary>Direct + cascade tiles showing <paramref name="number"/>.</summary>
    public int RevealedWithNumber(int number) => (uint)number < NumberSlots ? _revealedByNumber[number] : 0;

    public int RevealedCount => _directCount + _cascadeCount;

    /// <summary>
    /// <paramref name="cells"/> holds the direct cells first, then the cascade cells.
    /// </summary>
    public void Set(ActionKind kind, BoardState board, int[] cells, int directCount, int cascadeCount, int comboAfter)
    {
        if (directCount + cascadeCount > cells.Length) throw new ArgumentException("Counts exceed buffer.", nameof(cells));
        Kind = kind;
        Board = board;
        _cells = cells;
        _directCount = directCount;
        _cascadeCount = cascadeCount;
        ComboAfter = comboAfter;
        TargetCell = directCount > 0 ? cells[0] : -1;
        ClickDistance = 0;
        IsFirstAction = false;
        ComboBefore = 0;
        ComboMsLeft = 0;
        FlagsAroundTarget = 0;
        HeartsLost = 0;
        FogRadius = 0;
        Array.Clear(_directByNumber);
        Array.Clear(_revealedByNumber);
        for (int i = 0; i < directCount + cascadeCount; i++)
        {
            int n = board.NumberAt(cells[i]);
            if ((uint)n >= NumberSlots) continue;
            _revealedByNumber[n]++;
            if (i < directCount) _directByNumber[n]++;
        }
    }

    /// <summary>The board's event for this action (null / 1 on a Normal board).</summary>
    public void SetEvent(string? eventId, double eventMult)
    {
        EventId = eventId;
        EventMult = eventMult;
    }

    /// <summary>Items+ context from the session (call after <see cref="Set"/>).</summary>
    public void SetPlay(int targetCell, int clickDistance, bool firstAction, int comboBefore, double comboMsLeft,
        int flagsAroundTarget, int heartsLost, int fogRadius)
    {
        TargetCell = targetCell;
        ClickDistance = clickDistance;
        IsFirstAction = firstAction;
        ComboBefore = comboBefore;
        ComboMsLeft = comboMsLeft;
        FlagsAroundTarget = flagsAroundTarget;
        HeartsLost = heartsLost;
        FogRadius = fogRadius;
    }
}
