using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Combo;
using ChainSweep.Core.Commands;
using ChainSweep.Core.Common;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Content;
using ChainSweep.Core.Events;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Items;
using ChainSweep.Core.Run;
using ChainSweep.Core.Run.Save;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Core;

/// <summary>
/// The entry point a presentation layer drives: one board at a time plus the run around it (antes, targets, hearts,
/// gold, item and consumable slots, cash out, shop, saves). Commands in, events out.
/// <para>
/// Run flow (GAMELOGIC §5): <see cref="StartRun"/> → play the board → <see cref="CashOut"/> (after reaching the
/// target; a Full Clear also ends the board) → shop → <see cref="StartNextBoard"/> → … Out of hearts, or a Full Clear
/// below the target, ends the run (<see cref="RunState.IsOver"/>). Beating the Ante-8 boss wins; play may continue into
/// Endless. <see cref="NewBoard"/> alone plays a free board outside any run (tests, tools).
/// </para>
/// <para>
/// Time: Core has no clock. Game time advances only through <see cref="Tick"/>. Command timestamps are in the
/// same game-time base: <c>tMs = NowMs + (ms since the last Tick)</c>. Send a frame's inputs first (by
/// timestamp), then <see cref="Tick"/> with the frame delta (ARCHITECTURE.md §6). While paused, Tick(0).
/// Timers are absolute deadlines, so the board's command log can merge ticks and still replay bit for bit.
/// </para>
/// <para>
/// Returned spans point into a reused buffer: valid until the next call on this session.
/// After the first <see cref="NewBoard"/> of a size, board commands (dig, flag, chord, consumables, tick) allocate
/// nothing (CLAUDE.md hard rule 6). Shop, cash-out and save calls happen between boards and are not hot paths.
/// </para>
/// </summary>
public sealed partial class BoardSession : IItemHost, IEventHost
{
    // Implementation sizing, not a rule: room for this many log entries per cell before the log grows
    // (cursor moves are logged while Sandstorm / Aftershock read the cursor).
    private const int LogEntriesPerCell = 16;

    private readonly ComboRules _comboRules;
    private readonly ScorePipeline _pipeline;
    private readonly ActionContext _ctx = new();
    private readonly Ledger _ledger;
    private readonly ItemSlots _slots;
    private readonly ConsumableSlots _consumables;
    private readonly ConsumableRunner _runner = new();
    private readonly Shop _shop;
    private readonly RunState _run = new();
    private List<Command> _log = new();

    private IGrid? _grid;
    private int _sizedDegree;   // neighbour count the per-size buffers were built for
    private int _boardSize;     // rect side or hex radius of a run board (saved; 0 on a non-square free board)
    private BoardState? _board;
    private Generator? _generator;
    private Cascade? _cascade;
    private Pcg32? _rng;
    private Pcg32? _lootRng;
    private Pcg32? _eventRng;
    private double _density;
    private readonly EventScheduler _scheduler = new();
    private int _cursorCell = -1;
    private EventDef? _startEvent;      // the event when the board's first command came (mid-board saves)
    private bool _startEventReplaced;

    private int[] _cells = Array.Empty<int>();
    private int[] _rings = Array.Empty<int>();
    private int[] _chordTargets = Array.Empty<int>();
    private DomainEvent[] _events = new DomainEvent[64];
    private int _eventCount;

    private ComboState _combo;
    private double _clockMs;   // sum of Tick deltas
    private double _cursorMs;  // time up to which timers have been judged (≥ clock: a click can be ahead of the frame)
    private double _endedCursorMs; // cursor when the board ended: timers read as frozen afterwards
    private double _loggedClockMs; // clock value the command log has caught up to
    private int _tierGold;     // combo-tier gold earned this board, paid at cash out
    private bool _cashedOut;
    private bool _targetReached;
    private bool _guessPending; // Gambler Kit: the next scoring action gets the kit's ×mult (GAMELOGIC §12)
    private readonly RunSnapshot _boardStart; // run state when this board started (mid-board saves)
    private readonly RunSnapshot _scratch;

    // ---- Items+ (GAMELOGIC §8.5–8.9) ----
    private Pcg32? _coinRng;
    // Survey Map rows (chips + mult per number) and Tile Charm rows (Echo, Lucky, Glass, Steel) of one action.
    private readonly ScoreOp[] _extraOps = new ScoreOp[ActionContext.NumberSlots * 2 + 4];
    private readonly string[] _mapIds = new string[ActionContext.NumberSlots]; // ledger source per number
    private readonly ConsumableDef[] _charmDefs;              // index 1.. in _charm; [0] unused
    private double _steelMult;        // Steel charms: sum of their mult over the hidden steel tiles
    private byte[] _charm = Array.Empty<byte>();              // per cell: Tile Charm index (0 = none)
    private byte[] _refilled = Array.Empty<byte>();           // per cell: Calm Mind already refilled here
    private double[] _revealedAt = Array.Empty<double>();     // per cell: game time it opened (Blindfold)
    private VisibilityMask? _blindMask;
    private int _prevActionCell;      // the previous scoring action's tile (Long Shot), -1 = none
    private double _lastActionMs;     // game time of the previous scoring action (Tempo Lock)
    private int _actionsThisBoard;    // First Blood
    private bool _glassShattered;     // a Glass charm broke during this action: the combo breaks after scoring
    private int _hitCell = -1;        // Mulligan: the last mine hit that can be undone
    private int _hitHeartsCost, _hitCombo;

    public BoardSession(Tuning tuning, ContentDb? content = null)
    {
        Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        Content = content ?? ContentDb.LoadDefault();
        _comboRules = new ComboRules(tuning.Combo);
        _pipeline = new ScorePipeline(tuning.Scoring);
        // Kits may add slots (Hex Kit: 6): the buffers are sized once for the most any kit and stake can give.
        _slots = new ItemSlots(tuning.Items.SlotCount + Content.MaxExtraItemSlots);
        _consumables = new ConsumableSlots(tuning.Consumables.SlotCount);
        _shop = new Shop(tuning, Content);
        // Room for every row of the largest loadout (Twin Engines run ops up to 3 times, plus board bonus rows):
        // the ledger never grows on the hot path.
        _ledger = new Ledger(16 + _extraOps.Length + _slots.MaxCapacity * 12);
        int charms = 0;
        foreach (var c in Content.ConsumableList) if (c.Effect == ConsumableEffect.Charm) charms++;
        if (charms > byte.MaxValue - 1) throw new InvalidOperationException("Too many charm consumables.");
        _charmDefs = new ConsumableDef[charms + 1];
        charms = 0;
        foreach (var c in Content.ConsumableList) if (c.Effect == ConsumableEffect.Charm) _charmDefs[++charms] = c;
        Array.Fill(_mapIds, "survey_map");
        foreach (var c in Content.ConsumableList) if (c.Effect == ConsumableEffect.SurveyMap) _mapIds[c.Number] = c.Id;
        _boardStart = new RunSnapshot(_slots.MaxCapacity, tuning.Consumables.SlotCount);
        _scratch = new RunSnapshot(_slots.MaxCapacity, tuning.Consumables.SlotCount);
        Rules = null!;
        ResetRun();
    }

    /// <summary>
    /// The run's kit, stake and Gentle rules folded into values (GAMELOGIC §11.2, §12). Classic on White outside a run.
    /// </summary>
    public RunRules Rules { get; private set; }

    /// <summary>Gambler Kit: a forced guess was dug safely and the next scoring action gets the ×mult.</summary>
    public bool GuessRewardPending => _guessPending;

    /// <summary>Session using the tuning and content embedded in Core.</summary>
    public static BoardSession CreateDefault() => new(Tuning.LoadDefault(), ContentDb.LoadDefault());

    public Tuning Tuning { get; }
    public ContentDb Content { get; }
    public ComboRules ComboRules => _comboRules;

    // ---- Read-only state ------------------------------------------------------------------------------

    public BoardState Board => _board ?? throw new InvalidOperationException("Call NewBoard first.");
    public IGrid Grid => _grid ?? throw new InvalidOperationException("Call NewBoard first.");

    /// <summary>Rect or hex (GAMELOGIC §4.1). Items read it (Hex Key, Lucky Seven); Presentation picks its renderer by it.</summary>
    public GridShape BoardShape => Grid.Shape;

    /// <summary>The board's size parameter: rect side (square boards) or hex radius; 0 for a non-square free board.</summary>
    public int BoardSize => _boardSize;
    public bool HasBoard => _board is not null;

    /// <summary>False once the board ended (Full Clear, out of hearts, cash out). Board commands are then ignored.</summary>
    public bool IsBoardActive { get; private set; }
    public BoardEndReason EndReason { get; private set; }
    public GenerationResult LastGeneration { get; private set; }

    /// <summary>Ante, board of the ante, boss, win / game over (GAMELOGIC §5).</summary>
    public RunState Run => _run;

    /// <summary>Hearts are per run (GAMELOGIC §5.4): they carry across boards until the run resets.</summary>
    public int Hearts { get; private set; }

    /// <summary>Money (GAMELOGIC §9). Starts at economy.startingGold each run.</summary>
    public int Gold { get; private set; }

    /// <summary>Seed for every run stream (boards, shop, bosses, loot). Set by <see cref="StartRun"/> / <see cref="ResetRun"/>.</summary>
    public ulong RunSeed { get; private set; }

    /// <summary>This board's target score (GAMELOGIC §5.1). 0 on a free board without a target.</summary>
    public double Target { get; private set; }
    public BoardKind BoardKind { get; private set; }

    /// <summary>The boss of this board (Boss Fields only), or null.</summary>
    public BossDef? Boss => BoardKind == BoardKind.Boss && _run.IsActive ? _run.Boss : null;

    /// <summary>Board score ≥ target (GAMELOGIC §5.2: Cash Out lights up).</summary>
    public bool TargetReached => _targetReached;

    public int ComboCount => _combo.Count;
    /// <summary>Time left on the combo timer (stands still while frozen or after the board ended).</summary>
    public double ComboRemainingMs => _combo.Count == 0 ? 0 : _combo.DeadlineMs - Math.Max(TimerNowMs, _runner.FreezeUntilMs);
    /// <summary>The full window for the current combo count (for drawing the combo bar's fill ratio).</summary>
    public double ComboWindowMs => _comboRules.WindowMs(_combo.Count, ComboWindowModifierMs);
    public int ComboTierIndex => _comboRules.TierIndex(_combo.Count);
    public int MaxComboThisBoard => _combo.MaxThisBoard;
    public ComboState Combo => _combo;

    /// <summary>Sum of window modifiers: item passives (Hourglass), the boss twist (The Hourglass) and the event (Blood Moon).</summary>
    public double ComboWindowModifierMs => WindowModifierFor(_combo.Count);

    /// <summary>
    /// The window modifier at a combo count: item passives, boss, kit, stake, Gentle and the event (Blood Moon; Moon
    /// Pact drops its penalty), plus Metronome+ (§8.5: +ms per combo step, capped).
    /// </summary>
    private double WindowModifierFor(int combo)
    {
        var p = _slots.Passive;
        double ev = _scheduler.Instance?.ComboWindowModifierMs ?? 0;
        if (ev < 0 && p.IgnoreEventWindowPenalty > 0) ev = 0;
        double perCombo = Math.Min(p.WindowMsPerComboMax, p.WindowMsPerCombo * combo);
        return p.ComboWindowMs + ExtraComboWindowMs + ev + perCombo;
    }

    // ---- Items+ read-only state (GAMELOGIC §8.5–8.9) ----------------------------------------------------

    /// <summary>Goggles: sand tiles may show their number faintly.</summary>
    public bool SandShowsNumbers => _slots.Passive.SeeSandNumbers > 0;

    /// <summary>The Tile Charm on a hidden tile (null = none).</summary>
    public ConsumableDef? CharmAt(int cell) => (uint)cell < (uint)_charm.Length && _charm[cell] != 0 ? _charmDefs[_charm[cell]] : null;

    /// <summary>Treasure Map: the hidden tile that holds the treasure (−1 = none).</summary>
    public int TreasureCell
    {
        get
        {
            for (int s = 0; s < _slots.Capacity; s++)
                if (_slots[s] is { Behaviour: Items.Behaviours.TreasureMap }) return Items.Behaviours.TreasureMap.CellOf(_slots.BoardState(s));
            return -1;
        }
    }

    /// <summary>Survey Map level of a number (1 = base, GAMELOGIC §8.7).</summary>
    public int MapLevel(int number) => _run.MapLevel(number);

    /// <summary>Mulligan has a mine hit to undo.</summary>
    public bool CanMulligan => _hitCell >= 0 && IsBoardActive;

    // ---- Environment event (GAMELOGIC §10) --------------------------------------------------------------

    /// <summary>This board's event, or null on a Normal board (one per board, GAMELOGIC §10.1.1).</summary>
    public EventDef? ActiveEvent => HasBoard ? _scheduler.Active : null;

    /// <summary>The board's event slot (active event, replaced, cooldowns started).</summary>
    public EventScheduler EventSlot => _scheduler;

    /// <summary>The tile under the cursor as Core knows it (−1 = none). See <see cref="SetCursor"/>.</summary>
    public int CursorCell => _cursorCell;

    /// <summary>Game time of the event's next timed trigger (Sandstorm warning/gust, Aftershock shift); +∞ when none.</summary>
    public double EventNextDueMs => _scheduler.Instance?.NextDueMs ?? double.PositiveInfinity;

    /// <summary>Flood: scoring actions until the water rises, and the flooded row count (−1 / 0 without Flood).</summary>
    public int FloodActionsUntilRise => _scheduler.Instance is Flood f ? f.ActionsUntilRise : -1;
    public int FloodLevel => _scheduler.Instance is Flood f ? f.Level : 0;

    /// <summary>
    /// Fog / Eclipse: what the player can see with the cursor on <paramref name="cursorCell"/> (−1 = off the board);
    /// null when the event hides nothing. A rendering hint only (ARCHITECTURE §9); the buffer is reused per call.
    /// </summary>
    public VisibilityMask? Visibility(int cursorCell)
    {
        if (!HasBoard) return null;
        var mask = _scheduler.Instance is { } e ? e.Visibility(this, cursorCell) : null;
        double blind = _slots.Passive.BlindfoldMs;
        if (blind <= 0 || _revealedAt.Length != _board!.Count) return mask;
        // GAMELOGIC §8.5 Blindfold: a number shows only for a moment after its tile opens (hovering doesn't help).
        if (mask is null)
        {
            _blindMask ??= new VisibilityMask(_board.Count);
            if (_blindMask.Count != _board.Count) _blindMask = new VisibilityMask(_board.Count);
            mask = _blindMask;
            mask.Clear();
        }
        double now = TimerNowMs;
        for (int c = 0; c < _revealedAt.Length; c++)
            if (_board.IsRevealed(c) && now >= _revealedAt[c] + blind) mask.HideNumber(c);
        return mask;
    }

    /// <summary>The number drawn on a revealed tile (Mirage lies by ±1; the rules always use the true number).</summary>
    public int ShownNumber(int cell)
    {
        int n = Board.NumberAt(cell);
        return _scheduler.Instance is { } e ? e.ShownNumber(cell, n) : n;
    }

    /// <summary>Mirage: the tile's number is one of the liars (it shimmers).</summary>
    public bool IsMirageLiar(int cell) => _scheduler.Instance is Mirage m && m.IsLiar(cell);

    /// <summary>Non-item window modifiers of this board (boss twist; kits, events, Gentle seed: M5/M7). Reset by NewBoard.</summary>
    internal double ExtraComboWindowMs { get; set; }

    /// <summary>Game time left on a Freeze; the combo timer stands still while positive.</summary>
    public double FreezeRemainingMs => _runner.FreezeRemainingMs(TimerNowMs);

    /// <summary>A Double Down waiting for the next scoring action, or null.</summary>
    public ConsumableDef? PendingMult => _runner.PendingMult;

    /// <summary>Combo-tier gold earned on this board so far (paid at cash out when economy.tierRewardsPaidAtCashOut).</summary>
    public int TierGoldThisBoard => _tierGold;

    public BigScore BoardScore { get; private set; }
    public BigScore TotalScore { get; private set; }

    /// <summary>Breakdown of the most recent scoring action; overwritten by the next one.</summary>
    public Ledger LastLedger => _ledger;

    public ItemSlots Slots => _slots;
    public ConsumableSlots Consumables => _consumables;
    public Shop Shop => _shop;

    /// <summary>
    /// GAMELOGIC §4.3 / §5.2: the board score reached the target and the board wasn't cashed out yet — either still
    /// in play (early cash out) or ended by a Full Clear.
    /// </summary>
    public bool CanCashOut => HasBoard && _field is null && !_cashedOut && _targetReached &&
                              (IsBoardActive || EndReason == BoardEndReason.FullClear);
    public CashOutBreakdown LastCashOut { get; private set; }

    /// <summary>In the shop of a run, ready for <see cref="StartNextBoard"/> (false after the win when Endless is off).</summary>
    public bool CanStartNextBoard => _run.IsActive && !_run.IsOver && _shop.IsOpen &&
                                     (!_run.HasWon || Tuning.Run.EndlessAfterWin);

    /// <summary>Game time in ms (sum of Tick deltas).</summary>
    public double NowMs => _clockMs;

    /// <summary>This board's command log so far (ticks merged into AdvanceClock entries). Valid until the next call.</summary>
    public ReadOnlySpan<Command> CommandLog => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_log);

    private double TimerNowMs => IsBoardActive ? _cursorMs : _endedCursorMs;

    // ---- Run flow -------------------------------------------------------------------------------------

    /// <summary>A new run (GAMELOGIC §5): Ante 1, Small Field, starting hearts and gold. Starts the first board.</summary>
    public void StartRun(ulong runSeed) => StartRun(runSeed, RunSetup.Default);

    /// <summary>
    /// A new run with a kit and stake (GAMELOGIC §11.2, §12; ids from kits.json / stakes.json, null = the first), the
    /// Gentle seed and the typed-seed mark. Unknown ids throw <see cref="ArgumentException"/>.
    /// </summary>
    public void StartRun(ulong runSeed, RunSetup setup)
    {
        ResetRun(runSeed);
        ApplySetup(setup);
        _run.IsActive = true;
        _run.Boss = AnteRules.PickBoss(Tuning, Content, runSeed, _run.Ante);
        StartRunBoard();
    }

    /// <summary>From the shop: the next board of the run (Small → Big → Boss → next ante; Endless after the win).</summary>
    public void StartNextBoard()
    {
        if (!CanStartNextBoard) throw new InvalidOperationException("The next board needs a run in the shop.");
        _run.JustWon = false;
        if (++_run.BoardInAnte >= AnteRules.BoardsPerAnte)
        {
            _run.BoardInAnte = 0;
            _run.Ante++;
            _run.Boss = AnteRules.PickBoss(Tuning, Content, RunSeed, _run.Ante);
        }
        StartRunBoard();
    }

    /// <summary>Target of any board of this run (HUD previews: "next: Ante 2 Small 1,600").</summary>
    public double TargetFor(int ante, BoardKind kind) => AnteRules.Target(Tuning, ante, kind, Rules.TargetMult);

    private void StartRunBoard(GridShape? shape = null, int size = 0)
    {
        int ante = _run.Ante;
        var kind = _run.Kind;
        BossDef? boss = kind == BoardKind.Boss ? _run.Boss : null;
        // M6: the shape is rolled on its own stream (or forced: a dev hook, a save), so a seed always gives the same board.
        // M7: a kit can force every board's shape (Hex Kit).
        GridShape s = shape ?? Rules.BoardShape ?? AnteRules.BoardShape(Tuning, RunSeed, ante, _run.BoardInAnte, boss);
        int n = size > 0 ? size : AnteRules.BoardSize(Tuning, ante, kind, s);
        double density = AnteRules.BoardDensity(Tuning, ante, boss, s);
        double target = AnteRules.Target(Tuning, ante, kind, Rules.TargetMult);
        if (s == GridShape.Hex) NewHexBoard(n, density, RunSeed, ante, _run.BoardInAnte, kind, target);
        else NewBoard(n, n, density, RunSeed, ante, _run.BoardInAnte, kind, target);
        EventDef? ev;
        if (boss is not null)
        {
            ExtraComboWindowMs = boss.ComboWindowMs; // The Hourglass: combo window −1.5 s (GAMELOGIC §10.5)
            // §10.5: a boss brings its event (with its twist); a boss without one (The Hourglass) plays Normal.
            ev = Tuning.Bosses.EventBossesEnabled ? boss.Event : null;
        }
        else
        {
            // §10.4: Small and Big Fields roll on the board's events stream.
            // §11.2 Black: a stake can let more events be rolled (Mirage).
            ev = EventRules.Roll(Tuning.Events, Content.EventList, ante, _eventRng!, Rules.ExtraEventWeights);
        }
        // Kit, stakes and Gentle seed change every board's window (§7: the sum is still clamped).
        ExtraComboWindowMs += Rules.ComboWindowMs;
        bool replaced = false;
        // §12 Desert / Lantern Kit: the kit's event replaces the rolled one (§10.1.1: still one event), and counts as
        // replaced (§10.1.3: its first trigger waits 1.5x). A boss keeps its own event unless meta.kitEventReplacesBossEvent.
        if (Rules.ForcedEvent is { } forced && (boss is null || ev is null || Tuning.Meta.KitEventReplacesBossEvent))
        {
            ev = forced;
            replaced = true;
        }
        ActivateEvent(ev, replaced);
    }

    /// <summary>
    /// Puts <paramref name="def"/> (null = Normal) in the board's one event slot, replacing any other
    /// (GAMELOGIC §10.1.1). Before the board's first command this is part of its start state (saved with it).
    /// </summary>
    private void ActivateEvent(EventDef? def, bool replaced)
    {
        _scheduler.Activate(def, _grid!, this, replaced, Tuning.Events.ReplacedFirstCooldownFactor);
        if (_log.Count == 0)
        {
            _startEvent = def;
            _startEventReplaced = replaced;
            // The start state has no cursor (a load replays from here); the next move is logged if the event reads it.
            _cursorCell = -1;
        }
        if (def is not null) Emit(new DomainEvent { Kind = DomainEventKind.EventStarted, Id = def.Id, Replaced = replaced });
    }

    /// <summary>
    /// Dev/test hook: this board's event by id (null = Normal), as if rolled (or replaced). Only before the board's
    /// first command, so it becomes part of the board's start state and mid-board saves still replay.
    /// </summary>
    public void SetEvent(string? eventId, bool replaced = false)
    {
        if (!HasBoard || !IsBoardActive || _log.Count != 0)
            throw new InvalidOperationException("SetEvent needs a fresh board (before its first command).");
        _eventCount = 0;
        ActivateEvent(ResolveEvent(eventId), replaced);
    }

    /// <summary>
    /// The tile under the player's cursor (−1 = off the board). Sandstorm and Aftershock never touch tiles near it
    /// (GAMELOGIC §10.3), so while one of them is active the move is a logged command (it also runs the timers up to
    /// <paramref name="tMs"/> first, so a trigger due before the move still sees the old cursor). Otherwise it only
    /// updates the value. Dig, flag, chord and Scan also move it to their tile.
    /// </summary>
    public ReadOnlySpan<DomainEvent> SetCursor(int cell, double tMs)
    {
        _eventCount = 0;
        if (!HasBoard || (uint)cell >= (uint)_board!.Count) cell = -1;
        if (cell == _cursorCell) return Events;
        if (IsBoardActive && _scheduler.Instance is { UsesCursor: true })
        {
            Log(Command.Cursor(cell, tMs));
            AdvanceTo(tMs);
        }
        _cursorCell = cell;
        return Events;
    }

    // ---- Setup ----------------------------------------------------------------------------------------

    /// <summary>
    /// Dev/test hook: rebuilds this run board with <paramref name="shape"/> (its size, density and event from the ante
    /// rules, as if rolled). Only before the board's first command; the shape is saved, so mid-board saves replay.
    /// </summary>
    public void SetBoardShape(GridShape shape)
    {
        if (!_run.IsActive || !HasBoard || !IsBoardActive || _log.Count != 0)
            throw new InvalidOperationException("SetBoardShape needs a fresh run board (before its first command).");
        StartRunBoard(shape);
    }

    /// <summary>
    /// Starts a new hex board of <paramref name="radius"/> (GAMELOGIC §4.1: 3R² + 3R + 1 tiles). Everything else is as
    /// <see cref="NewBoard"/>.
    /// </summary>
    public void NewHexBoard(int radius, double density, ulong seed, int ante = 0, int boardIndex = 0,
        BoardKind kind = BoardKind.Small, double target = 0)
    {
        if (radius < 1) throw new ArgumentOutOfRangeException(nameof(radius));
        NewBoardOn(new HexGrid(radius), radius, density, seed, ante, boardIndex, kind, target);
    }

    /// <summary>
    /// Starts a new rect board. Mines are placed on the first dig (GAMELOGIC §4.2). The generator RNG is
    /// Hash64(seed, "board", ante, boardIndex), the loot stream Hash64(seed, "loot", ante, boardIndex). Combo and
    /// board score reset; hearts, gold, items and total score carry over. Closes the shop.
    /// Called directly it plays a free board (no run flow); <paramref name="target"/> 0 means any score reaches it.
    /// </summary>
    public void NewBoard(int width, int height, double density, ulong seed, int ante = 0, int boardIndex = 0,
        BoardKind kind = BoardKind.Small, double target = 0)
    {
        NewBoardOn(new RectGrid(width, height), width == height ? width : 0, density, seed, ante, boardIndex, kind, target);
    }

    private void NewBoardOn(IGrid grid, int size, double density, ulong seed, int ante, int boardIndex, BoardKind kind,
        double target)
    {
        if (density < 0 || density >= 1) throw new ArgumentOutOfRangeException(nameof(density));
        _field = null;
        int count = grid.Count;
        // Per-size buffers (generator, solver, cascade): rebuilt when the cell count or the neighbour count grows.
        if (_generator is null || _cells.Length != count || _sizedDegree < grid.MaxDegree)
        {
            _sizedDegree = grid.MaxDegree;
            _generator = new Generator(count, grid.MaxDegree, Tuning);
            _cascade = new Cascade(count);
            _cells = new int[count];
            _rings = new int[count];
            _chordTargets = new int[grid.MaxDegree];
            _charm = new byte[count];
            _refilled = new byte[count];
            _revealedAt = new double[count];
            // Worst case per command: every cell revealed plus a handful of status events.
            if (_events.Length < count + 64) _events = new DomainEvent[count + 64];
        }
        if (_log.Capacity < count * LogEntriesPerCell) _log = new List<Command>(count * LogEntriesPerCell);
        _log.Clear();
        _grid = grid;
        _boardSize = size;
        _board = new BoardState(grid);
        _board.ResetCells();
        ResetBoardCommon(seed, ante, boardIndex, kind, target, density);
    }

    /// <summary>Everything a new board resets (streams, event slot, combo, score, timers), for any grid.</summary>
    private void ResetBoardCommon(ulong seed, int ante, int boardIndex, BoardKind kind, double target, double density)
    {
        _rng = RngStreams.ForBoard(seed, ante, boardIndex);
        _lootRng = RngStreams.Create(seed, RngStreams.Loot, ante, boardIndex);
        _eventRng = RngStreams.Create(seed, RngStreams.Events, ante, boardIndex);
        _coinRng = RngStreams.Create(seed, RngStreams.Coin, ante, boardIndex);
        Array.Clear(_charm);
        Array.Clear(_refilled);
        Array.Clear(_revealedAt);
        _prevActionCell = -1;
        _lastActionMs = double.NegativeInfinity;
        _actionsThisBoard = 0;
        _glassShattered = false;
        _hitCell = -1;
        _steelMult = 0;
        _slots.ClearBoardStates();
        _scheduler.Clear();
        _startEvent = null;
        _startEventReplaced = false;
        _cursorCell = -1;
        _density = density;
        _combo = default;
        _cursorMs = _endedCursorMs = _loggedClockMs = _clockMs;
        BoardScore = BigScore.Zero;
        IsBoardActive = true;
        EndReason = BoardEndReason.None;
        LastGeneration = default;
        BoardKind = kind;
        Target = Math.Max(0, target);
        _targetReached = BoardScore.ToDouble() >= Target;
        ExtraComboWindowMs = 0;
        _tierGold = 0;
        _cashedOut = false;
        _guessPending = false;
        _runner.ResetBoard(_clockMs);
        _shop.Close();
        _ledger.Clear();
        for (int s = 0; s < _slots.Capacity; s++)
        {
            if (_slots[s] is { Behaviour: { } b } d && d.Has(Trigger.OnBoardStart)) b.OnBoardStart(this, s);
        }
        _eventCount = 0;
        Snapshot(_boardStart);
    }

    /// <summary>Test/tool hook: a new board with a fixed mine layout (no generation on the first dig).</summary>
    internal void NewBoardWithMines(int width, int height, ReadOnlySpan<int> mines, double target = 0,
        BoardKind kind = BoardKind.Small)
    {
        NewBoard(width, height, 0, 0, kind: kind, target: target);
        _board = BoardState.FromMines(_grid!, mines);
    }

    /// <summary>Test/tool hook: a hex board with a fixed mine layout.</summary>
    internal void NewHexBoardWithMines(int radius, ReadOnlySpan<int> mines, double target = 0, BoardKind kind = BoardKind.Small)
    {
        NewHexBoard(radius, 0, 0, kind: kind, target: target);
        _board = BoardState.FromMines(_grid!, mines);
    }

    /// <summary>
    /// Clears the run: hearts and gold back to their starting values, total score 0, item and consumable slots
    /// emptied, shop closed, no run in progress. <paramref name="runSeed"/> seeds the run streams.
    /// </summary>
    public void ResetRun(ulong runSeed = 0)
    {
        RunSeed = runSeed;
        Gold = Tuning.Economy.StartingGold;
        TotalScore = BigScore.Zero;
        _consumables.Clear();
        _runner.ResetRun(_clockMs);
        _shop.ResetRun();
        _run.Reset();
        ApplySetup(RunSetup.Default); // Classic on White: hearts, slots and prices from tuning
    }

    /// <summary>
    /// GAMELOGIC §11.2 / §12: folds kit + stakes + Gentle into <see cref="Rules"/> and applies the run-start parts:
    /// starting hearts, slot count, starting items and shop prices. The rest is read by the rules during play.
    /// </summary>
    private void ApplySetup(RunSetup setup)
    {
        KitDef kit;
        StakeDef stake;
        if (setup.KitId is null) kit = Content.KitList[0];
        else if (!Content.TryGetKit(setup.KitId, out kit)) throw new ArgumentException("Unknown kit: " + setup.KitId, nameof(setup));
        if (setup.StakeId is null) stake = Content.StakeList[0];
        else if (!Content.TryGetStake(setup.StakeId, out stake)) throw new ArgumentException("Unknown stake: " + setup.StakeId, nameof(setup));
        Rules = RunRules.Create(Tuning, Content, kit, stake, setup.Gentle);
        _run.Kit = kit;
        _run.Stake = stake;
        _run.Gentle = setup.Gentle;
        _run.Seeded = setup.Seeded;
        Hearts = Rules.StartingHearts;
        _slots.SetCapacity(Math.Min(Rules.ItemSlotCount, _slots.MaxCapacity));
        var start = Rules.StartingItems;
        for (int i = 0; i < start.Count && i < _slots.Capacity; i++) _slots.Set(i, start[i]);
        _shop.SetRules(Rules);
    }

    /// <summary>Puts an item (by id, or null to empty) into a slot. Setup/dev hook; play uses the shop.</summary>
    public void SetItem(int slot, string? itemId)
    {
        _slots.Set(slot, itemId is null ? null : Content.Item(itemId));
        DevHookChanged();
    }

    /// <summary>Puts a consumable (by id, or null) into a slot. Setup/dev hook; play uses the shop.</summary>
    public void SetConsumable(int slot, string? id)
    {
        _consumables.Set(slot, id is null ? null : Content.Consumable(id));
        DevHookChanged();
    }

    /// <summary>Test/tool hook.</summary>
    internal void SetGold(int gold)
    {
        Gold = gold;
        DevHookChanged();
    }

    /// <summary>Test/tool hook.</summary>
    internal void SetHearts(int hearts)
    {
        Hearts = hearts;
        DevHookChanged();
    }

    /// <summary>
    /// Dev hooks aren't commands: before the board's first command they become part of its start state (so a
    /// mid-board save still replays); after it they are not replayable.
    /// </summary>
    private void DevHookChanged()
    {
        if (HasBoard && IsBoardActive && _log.Count == 0) Snapshot(_boardStart);
    }

    /// <summary>Reorders items (GAMELOGIC §8: any time except mid-action; there is no "mid-action" between calls).</summary>
    public void SwapItems(int slotA, int slotB)
    {
        if (IsBoardActive) Log(Command.SwapItems(slotA, slotB));
        _slots.Swap(slotA, slotB);
    }

    // ---- Commands -------------------------------------------------------------------------------------

    public ReadOnlySpan<DomainEvent> Execute(in Command command)
    {
        // Endless Field: logged cells are world tiles (FieldGrid.Pack), because chunk slots are reused.
        if (_field is not null) return ExecuteField(command);
        switch (command.Kind)
        {
            case CommandKind.Dig: return Dig(command.Cell, command.Ms);
            case CommandKind.Flag: return Flag(command.Cell, command.Ms);
            case CommandKind.Chord: return Chord(command.Cell, command.Ms);
            case CommandKind.Tick: return Tick(command.Ms);
            case CommandKind.UseConsumable: return UseConsumable(command.Slot, command.Cell, command.Ms);
            case CommandKind.AdvanceClock: return AdvanceClock(command.Ms);
            case CommandKind.Cursor: return SetCursor(command.Cell, command.Ms);
            case CommandKind.SwapItems:
                _eventCount = 0;
                SwapItems(command.Cell, command.Slot);
                return Events;
            case CommandKind.SellItem:
                _eventCount = 0;
                SellItem(command.Slot);
                return Events;
            case CommandKind.SellConsumable:
                _eventCount = 0;
                SellConsumable(command.Slot);
                return Events;
            case CommandKind.PickCache:
            case CommandKind.EndField:
                _eventCount = 0;
                return Events; // field-only commands do nothing on a board
            default: throw new ArgumentOutOfRangeException(nameof(command));
        }
    }

    /// <summary>
    /// LMB semantics (GAMELOGIC §3): hidden → dig; flagged → nothing; revealed number → chord attempt
    /// (dead click if it can't chord).
    /// </summary>
    public ReadOnlySpan<DomainEvent> Dig(int cell, double tMs)
    {
        DigCore(cell, tMs);
        if (_field is not null) FieldFinish();
        return Events;
    }

    private ReadOnlySpan<DomainEvent> DigCore(int cell, double tMs)
    {
        var board = BeginCommand(Command.Dig(cell, tMs));
        if (!IsBoardActive) return Events;
        if (_field is not null) FieldPrepare(cell);

        CellFlags f = board.FlagsAt(cell);
        if ((f & CellFlags.Revealed) != 0) return ResolveRevealedClick(board, cell);
        if ((f & CellFlags.Flagged) != 0) return Events; // flags protect against misclicks; combo untouched
        if (_scheduler.Instance is { } ev && ev.BlocksDig(board, cell))
        {
            // GAMELOGIC §10.2 Flood: hidden tiles under water can't be dug; like a flag, the click is simply refused.
            Emit(new DomainEvent { Kind = DomainEventKind.DigBlocked, Cell = cell });
            return Events;
        }

        bool wasGenerated = board.IsGenerated;
        if (!wasGenerated) Generate(board, cell);
        _scheduler.Start(this); // §10.1.5: time cooldowns start at the first dig
        // GAMELOGIC §12 Gambler Kit: a dig when nothing could be proven safe is a forced guess.
        bool forcedGuess = wasGenerated && Rules.GuessRewardMult != 1 && !_generator!.Solver.HasSafeDeduction(board);

        if (board.IsMine(cell))
        {
            HitMine(board, cell);
            MineHitBreak();
            if (Hearts <= 0) EndBoard(BoardEndReason.OutOfHearts);
            return Events;
        }

        // GAMELOGIC §8.5 Life Jacket: a dig next to the water makes it recede (before the dig opens, so a cascade
        // can run into the drained rows).
        if (_slots.Passive.FloodDrainRows > 0 && _scheduler.Instance is Flood flood && Flood.NextToWater(board, cell))
            flood.Recede(this, _slots.Passive.FloodDrainRows);
        board.RevealSafe(cell);
        _cells[0] = cell;
        _rings[0] = 0;
        EmitReveal(board, cell, 0, false);
        int cascade = RunCascade(board, 1);
        ScoreAction(board, ActionKind.Dig, 1, cascade);
        if (forcedGuess && IsBoardActive)
        {
            _guessPending = true; // the NEXT action gets the x mult; this one scored as usual
            Emit(new DomainEvent { Kind = DomainEventKind.GuessRewarded, Cell = cell });
        }
        return Events;
    }

    /// <summary>Toggle a flag on a hidden tile. Free: never breaks or refills the combo (GAMELOGIC §7).</summary>
    public ReadOnlySpan<DomainEvent> Flag(int cell, double tMs)
    {
        var board = BeginCommand(Command.Flag(cell, tMs));
        if (_field is not null && IsBoardActive) FieldPrepare(cell);
        FlagCore(board, cell);
        if (_field is not null) FieldFinish();
        return Events;
    }

    private void FlagCore(BoardState board, int cell)
    {
        if (!IsBoardActive || board.IsRevealed(cell)) return;
        if (board.IsFlagged(cell))
        {
            board.RemoveFlag(cell);
            Emit(new DomainEvent { Kind = DomainEventKind.CellUnflagged, Cell = cell });
        }
        else
        {
            // GAMELOGIC §8.5 Daredevil: no flags at all (the click is refused; the combo is untouched).
            if (_slots.Passive.NoFlags > 0)
            {
                Emit(new DomainEvent { Kind = DomainEventKind.FlagRejected, Cell = cell });
                return;
            }
            board.AddFlag(cell);
            Emit(new DomainEvent { Kind = DomainEventKind.CellFlagged, Cell = cell });
            // §8.5 Calm Mind: a new flag adds time to the combo bar (never above the full window), once per tile and
            // board. Any flag counts, right or wrong, so the refill never tells where the mines are.
            double refill = _slots.Passive.FlagRefillMs;
            if (refill > 0 && _combo.Count > 0 && (uint)cell < (uint)_refilled.Length && _refilled[cell] == 0)
            {
                _refilled[cell] = 1;
                double window = _comboRules.WindowMs(_combo.Count, ComboWindowModifierMs);
                double full = Math.Max(_cursorMs, _runner.FreezeUntilMs) + window;
                _combo.DeadlineMs = Math.Min(full, _combo.DeadlineMs + refill);
                Emit(new DomainEvent { Kind = DomainEventKind.ComboRefilled, Cell = cell, Combo = _combo.Count, WindowMs = window });
            }
            for (int s = 0; s < _slots.Capacity; s++)
                if (_slots[s] is { Behaviour: { } b } d && d.Has(Trigger.OnFlag)) b.OnFlag(this, s, cell);
        }
    }

    /// <summary>Explicit chord (e.g. LMB+RMB setting). Only acts on revealed numbers; hidden/flagged cells are ignored.</summary>
    public ReadOnlySpan<DomainEvent> Chord(int cell, double tMs)
    {
        var board = BeginCommand(Command.Chord(cell, tMs));
        if (!IsBoardActive || !board.IsRevealed(cell)) return Events;
        if (_field is null) return ResolveRevealedClick(board, cell);
        FieldPrepare(cell);
        ResolveRevealedClick(board, cell);
        FieldFinish();
        return Events;
    }

    /// <summary>
    /// Uses consumable <paramref name="slot"/> (keys 1/2, GAMELOGIC §3). <paramref name="cell"/> is Scan's target
    /// (the tile under the cursor) or -1. On success emits ConsumableUsed (then, for Scan, the reveal and score);
    /// otherwise ConsumableRejected and the consumable stays.
    /// </summary>
    public ReadOnlySpan<DomainEvent> UseConsumable(int slot, int cell, double tMs)
    {
        if ((uint)slot >= (uint)_consumables.Capacity) throw new ArgumentOutOfRangeException(nameof(slot));
        _eventCount = 0;
        if (_field is not null && !_field.Grid.IsLoaded(cell)) cell = -1;
        if (HasBoard && IsBoardActive) Log(Command.UseConsumable(slot, cell, tMs));
        var def = _consumables[slot];
        if (def is null) return Reject(slot, ConsumableResult.EmptySlot);
        bool active = HasBoard && IsBoardActive;
        // GAMELOGIC §8.7: a Survey Map changes only run state, so it also works in the shop (⚑ surveyMapsUsableOffBoard).
        if (def.Effect == ConsumableEffect.SurveyMap && (active || Tuning.Consumables.SurveyMapsUsableOffBoard))
        {
            if (active) AdvanceTo(tMs);
            if (!CanLevelMap(def.Number)) return Reject(slot, ConsumableResult.MaxLevel);
            _consumables.Set(slot, null);
            Emit(new DomainEvent { Kind = DomainEventKind.ConsumableUsed, Slot = slot, Id = def.Id, Cell = cell });
            _run.MapLevels[def.Number]++;
            return Events;
        }
        if (!active) return Reject(slot, ConsumableResult.BoardNotActive);
        AdvanceTo(tMs);

        var board = _board!;
        ConsumableResult check = def.Effect switch
        {
            ConsumableEffect.Scan => CheckScan(board, cell),
            ConsumableEffect.DoubleDown => _runner.PendingMult is null ? ConsumableResult.Used : ConsumableResult.AlreadyActive,
            ConsumableEffect.RerollWeather => CheckRerollWeather(board),
            ConsumableEffect.Charm => !board.IsGenerated ? ConsumableResult.TooEarly
                : CharmCandidates(board) == 0 ? ConsumableResult.NothingToReveal : ConsumableResult.Used,
            ConsumableEffect.MetalDetector => !board.IsGenerated ? ConsumableResult.TooEarly
                : (uint)cell >= (uint)board.Count ? ConsumableResult.NoTarget : ConsumableResult.Used,
            ConsumableEffect.Dynamite => CheckDynamite(board, cell, def.Radius),
            ConsumableEffect.Compass => !board.IsGenerated ? ConsumableResult.TooEarly
                : board.SafeHiddenCount <= 0 ? ConsumableResult.NothingToReveal : ConsumableResult.Used,
            ConsumableEffect.Mulligan => _hitCell < 0 ? ConsumableResult.NothingToUndo : ConsumableResult.Used,
            _ => ConsumableResult.Used,
        };
        if (check != ConsumableResult.Used) return Reject(slot, check);

        _consumables.Set(slot, null);
        Emit(new DomainEvent { Kind = DomainEventKind.ConsumableUsed, Slot = slot, Id = def.Id, Cell = cell });
        switch (def.Effect)
        {
            case ConsumableEffect.Charm: PlaceCharms(board, def); break;
            case ConsumableEffect.MetalDetector:
            {
                int mines = 0;
                for (int c = 0; c < board.Count; c++)
                    if (board.IsMine(c) && board.Grid.Distance(c, cell) <= def.Radius) mines++;
                Emit(new DomainEvent { Kind = DomainEventKind.MinesCounted, Cell = cell, Number = mines, Ring = def.Radius });
                break;
            }
            case ConsumableEffect.Dynamite:
                if (_field is not null) FieldPrepare(cell);
                RunDynamite(board, cell, def.Radius);
                if (_field is not null) FieldFinish();
                break;
            case ConsumableEffect.Compass:
                Emit(new DomainEvent { Kind = DomainEventKind.CellHinted, Cell = SafestCell(board), Slot = -1, Id = def.Id, DurationMs = def.DurationMs });
                break;
            case ConsumableEffect.TimeStop:
            {
                // GAMELOGIC §8.9: the combo bar stops like Freeze, and the event's timers wait as long.
                double stopped = _runner.Freeze(def, _cursorMs);
                if (_combo.Count > 0) _combo.DeadlineMs += stopped;
                _scheduler.Instance?.Postpone(stopped);
                break;
            }
            case ConsumableEffect.Mulligan: UndoMineHit(board); break;
            case ConsumableEffect.Scan:
                if (_field is not null) FieldPrepare(cell);
                RunScan(board, cell);
                if (_field is not null) FieldFinish();
                break;
            case ConsumableEffect.Freeze:
                // GAMELOGIC §8.4: the combo timer stands still for the freeze, so its deadline moves by the same amount.
                double frozen = _runner.Freeze(def, _cursorMs);
                if (_combo.Count > 0) _combo.DeadlineMs += frozen;
                break;
            case ConsumableEffect.DoubleDown: _runner.DoubleDown(def); break;
            case ConsumableEffect.RerollWeather:
                // §10.1.1 / §10.1.3: a different event (weighted, events stream) replaces this one; a replaced
                // debuff's first trigger waits 1.5× its cooldown.
                ActivateEvent(EventRules.Pick(Content.EventList, _scheduler.Active, _eventRng!, Rules.ExtraEventWeights), true);
                break;
        }
        return Events;
    }

    /// <summary>
    /// GAMELOGIC §8.4 Re-roll Weather: only before the first dig. A boss's event can't be swapped and a Normal board
    /// has nothing to replace (⚑ events.rerollWeatherOnBoss / rerollWeatherOnNormal, CLAUDE.md open questions).
    /// </summary>
    private ConsumableResult CheckRerollWeather(BoardState board)
    {
        if (board.IsGenerated || _scheduler.Started) return ConsumableResult.TooLate;
        var active = _scheduler.Active;
        if (BoardKind == BoardKind.Boss && active is not null && !Tuning.Events.RerollWeatherOnBoss) return ConsumableResult.BossEvent;
        if (active is null && !Tuning.Events.RerollWeatherOnNormal) return ConsumableResult.NoEvent;
        if (!EventRules.HasAlternative(Content.EventList, active, Rules.ExtraEventWeights)) return ConsumableResult.NoEvent;
        return ConsumableResult.Used;
    }

    /// <summary>Advance game time by <paramref name="dtMs"/> (0 while paused, the shop is open, etc.).</summary>
    public ReadOnlySpan<DomainEvent> Tick(double dtMs)
    {
        _eventCount = 0;
        if (dtMs > 0) _clockMs += dtMs;
        CatchUpToClock();
        return Events;
    }

    /// <summary>Replay: set game time to <paramref name="nowMs"/> (never backwards) and run the timers up to it.</summary>
    public ReadOnlySpan<DomainEvent> AdvanceClock(double nowMs)
    {
        _eventCount = 0;
        if (nowMs > _clockMs) _clockMs = nowMs;
        CatchUpToClock();
        return Events;
    }

    private void CatchUpToClock() => AdvanceTo(_clockMs);

    // ---- Cash out and shop (between boards) ------------------------------------------------------------

    /// <summary>
    /// GAMELOGIC §5.2: once the board score reached the target, ends the board (if still in play) and pays the tally
    /// (§5.2, §7, §9), then opens the shop with fresh offers from the <c>shop</c> stream. A beaten boss adds the
    /// Boss Tag's free rerolls (§10.5); the Ante-8 boss wins the run. Call once per board (<see cref="CanCashOut"/>).
    /// </summary>
    public CashOutBreakdown CashOut()
    {
        if (!CanCashOut) throw new InvalidOperationException("Cash out needs a board that reached its target and wasn't cashed out yet.");
        if (IsBoardActive) EndBoard(BoardEndReason.CashOut);
        var t = Tuning.Economy;
        var b = Economy.CashOut(t, BoardKind, EndReason == BoardEndReason.FullClear, BoardScore.ToDouble(), Target,
            _combo.MaxThisBoard, _tierGold, Gold, _slots.Passive.InterestCap, Rules.InterestCap);
        b = ItemCashOut(b);
        Gold += b.Total;
        if (b.BonusScore > 0)
        {
            var bonus = BigScore.FromFloor(b.BonusScore);
            BoardScore += bonus;
            TotalScore += bonus;
        }
        _cashedOut = true;
        LastCashOut = b;
        if (_run.IsActive)
        {
            _run.BoardsWon++;
            if (BoardKind == BoardKind.Boss && _run.Ante == Tuning.Run.WinAnte && !_run.HasWon)
                _run.HasWon = _run.JustWon = true;
        }
        _shop.Open(RunSeed, _shop.Visit + 1, _slots);
        if (BoardKind == BoardKind.Boss) _shop.GrantFreeRerolls(Tuning.Bosses.TagFreeRerolls);
        _shop.GrantFreeRerolls(_slots.Passive.FreeRerollsPerShop); // Coupon (§8.5)
        return b;
    }

    /// <summary>
    /// GAMELOGIC §8.5 cash-out items: Flag Bearer (+$ per correct flag), Tip Jar (+$ at a max combo), Loan Shark
    /// (−$ per board for its first boards; the slot counts them) and Planted Charges (+% of the board score per
    /// correct flag). Gold never drops below $0 unless economy.goldCanGoNegative.
    /// </summary>
    private CashOutBreakdown ItemCashOut(CashOutBreakdown b)
    {
        int gold = 0;
        double score = 0;
        int flags = _board?.CorrectFlagCount ?? 0;
        for (int s = 0; s < _slots.Capacity; s++)
        {
            if (_slots[s] is not { } d || d.CashOut.IsNone) continue;
            var c = d.CashOut;
            gold += c.GoldPerCorrectFlag * flags;
            if (c.Boards > 0)
            {
                ref int paid = ref _slots.State(s);
                if (paid < c.Boards)
                {
                    paid++;
                    gold += c.Gold;
                }
            }
            else if (c.Gold != 0 && _combo.MaxThisBoard >= c.MaxComboAtLeast) gold += c.Gold;
            score += Math.Floor(BoardScore.ToDouble() * c.ScorePerCorrectFlag * flags);
        }
        if (!Tuning.Economy.GoldCanGoNegative && Gold + b.Total + gold < 0) gold = -(Gold + b.Total);
        return b with { ItemGold = gold, BonusScore = score };
    }

    public ShopResult BuyItem(int offerIndex)
    {
        if (!_shop.IsOpen) return ShopResult.ShopClosed;
        var offers = _shop.ItemOffers;
        if ((uint)offerIndex >= (uint)offers.Length) return ShopResult.InvalidIndex;
        var o = offers[offerIndex];
        if (o.Item is null) return ShopResult.EmptyOffer;
        if (o.Sold) return ShopResult.SoldOut;
        int slot = _slots.FirstEmpty();
        if (slot < 0) return ShopResult.NoFreeSlot;
        if (Gold < o.Price) return ShopResult.NotEnoughGold;
        Gold -= o.Price;
        _slots.Set(slot, o.Item);
        _shop.MarkItemSold(offerIndex);
        if (o.Item.PurchaseHearts > 0) AddHearts(o.Item.PurchaseHearts); // Spare Heart (GAMELOGIC §8.3)
        Gold += o.Item.PurchaseGold; // Loan Shark (§8.5)
        return ShopResult.Ok;
    }

    /// <summary>+hearts, capped at hearts.maxHearts when it is set (0 = no cap; see CLAUDE.md open questions).</summary>
    private void AddHearts(int n)
    {
        int max = Tuning.Hearts.MaxHearts;
        Hearts = max > 0 ? Math.Min(max, Hearts + n) : Hearts + n;
    }

    public ShopResult BuyConsumable(int offerIndex)
    {
        if (!_shop.IsOpen) return ShopResult.ShopClosed;
        var offers = _shop.ConsumableOffers;
        if ((uint)offerIndex >= (uint)offers.Length) return ShopResult.InvalidIndex;
        var o = offers[offerIndex];
        if (o.Consumable is null) return ShopResult.EmptyOffer;
        if (o.Sold) return ShopResult.SoldOut;
        int slot = _consumables.FirstEmpty();
        if (slot < 0) return ShopResult.NoFreeSlot;
        if (Gold < o.Price) return ShopResult.NotEnoughGold;
        Gold -= o.Price;
        _consumables.Set(slot, o.Consumable);
        _shop.MarkConsumableSold(offerIndex);
        return ShopResult.Ok;
    }

    /// <summary>GAMELOGIC §9: $5, +$1 per reroll in the same shop (free while a Boss Tag reroll is left). Replaces the offers.</summary>
    public ShopResult Reroll()
    {
        if (!_shop.IsOpen) return ShopResult.ShopClosed;
        int cost = _shop.RerollCost;
        if (Gold < cost) return ShopResult.NotEnoughGold;
        Gold -= cost;
        _shop.Reroll(_slots);
        return ShopResult.Ok;
    }

    /// <summary>Sell an item for floor(price / 2) (GAMELOGIC §8). Allowed any time between commands.</summary>
    public ShopResult SellItem(int slot)
    {
        if (IsBoardActive) Log(Command.SellItem(slot));
        if ((uint)slot >= (uint)_slots.Capacity) return ShopResult.InvalidIndex;
        if (_slots[slot] is not { } item) return ShopResult.EmptySlot;
        // GAMELOGIC §8.5 Loan Shark: it can't be sold while payments are left.
        if (item.CashOut.Boards > 0 && _slots.State(slot) < item.CashOut.Boards) return ShopResult.CannotSell;
        Gold += ItemSellPrice(slot);
        _slots.Set(slot, null);
        return ShopResult.Ok;
    }

    public ShopResult SellConsumable(int slot)
    {
        if (IsBoardActive) Log(Command.SellConsumable(slot));
        if ((uint)slot >= (uint)_consumables.Capacity) return ShopResult.InvalidIndex;
        var d = _consumables[slot];
        if (d is null) return ShopResult.EmptySlot;
        if (!Tuning.Consumables.CanSell) return ShopResult.CannotSell;
        Gold += Economy.SellPrice(d.Price, Tuning.Consumables.SellPriceDivisor);
        _consumables.Set(slot, null);
        return ShopResult.Ok;
    }

    public int ItemSellPrice(int slot) => _slots[slot] is { } d
        ? (d.SellPriceOverride >= 0 ? d.SellPriceOverride : Economy.SellPrice(d.Price, Tuning.Items.SellPriceDivisor)) +
          d.SellGrowthPerBoard * _slots.State(slot) // Ledger (§8.5): +$1 per board held
        : 0;

    public int ConsumableSellPrice(int slot) =>
        _consumables[slot] is { } d && Tuning.Consumables.CanSell ? Economy.SellPrice(d.Price, Tuning.Consumables.SellPriceDivisor) : 0;

    /// <summary>Leaves the shop (NewBoard also closes it).</summary>
    public void CloseShop() => _shop.Close();

    // ---- Save, load, replay (ARCHITECTURE §14) -----------------------------------------------------------

    /// <summary>True when <see cref="CreateSave"/> has something to save: a run in the shop or on a board, not over.</summary>
    public bool CanSave => _run.IsActive && !_run.IsOver && (_shop.IsOpen || HasBoard);

    /// <summary>
    /// Snapshot of the run. In the shop: the current state plus the open shop. Mid-board: the state at board start plus
    /// the board's command log (replayed on load).
    /// </summary>
    public RunSave CreateSave()
    {
        if (!CanSave) throw new InvalidOperationException("Nothing to save: no run in progress.");
        if (_shop.IsOpen)
        {
            Snapshot(_scratch);
            var s = _scratch.ToSave();
            s.Shop = _shop.Save();
            return s;
        }
        FlushClock();
        if (_field is not null) return CreateFieldSave();
        var b = _boardStart.ToSave();
        b.Board = new BoardSave
        {
            Event = _startEvent?.Id ?? EventDef.NormalId,
            EventReplaced = _startEventReplaced,
            Shape = _grid!.Shape,
            Size = _boardSize,
            Commands = _log.ToArray(),
        };
        return b;
    }

    /// <summary>
    /// Restores a run from <see cref="CreateSave"/>. A mid-board save rebuilds the board from the run seed and replays
    /// its commands, so the board, combo, score and RNG positions come back exactly (events from the replay are dropped).
    /// </summary>
    public void LoadSave(RunSave save)
    {
        if (save is null) throw new ArgumentNullException(nameof(save));
        if ((save.Shop is null) == (save.Board is null)) throw new ArgumentException("A save needs exactly one of shop / board.", nameof(save));
        if (save.Mode == RunMode.Field)
        {
            LoadFieldSave(save);
            return;
        }
        // Game time goes back to the saved value: command timestamps in the log are relative to it.
        _clockMs = _cursorMs = _endedCursorMs = _loggedClockMs = save.ClockMs;
        ResetRun(save.RunSeed);
        ApplySetup(new RunSetup(save.Kit, save.Stake, save.Gentle, save.Seeded));
        _run.IsActive = true;
        _run.Ante = Math.Max(1, save.Ante);
        _run.BoardInAnte = Math.Clamp(save.BoardInAnte, 0, AnteRules.BoardsPerAnte - 1);
        // v2 saves name the boss (a later tuning or content change can't swap it); otherwise draw it again.
        _run.Boss = save.Boss is { } bossId && FindBoss(bossId) is { } saved
            ? saved
            : AnteRules.PickBoss(Tuning, Content, save.RunSeed, _run.Ante);

        if (save.Board is { } board)
        {
            StartRunBoard(board.Shape, board.Size);
            // The start event (rolled again identically, or set by a dev hook); later swaps replay from the log.
            var start = ResolveEvent(board.Event);
            if (!ReferenceEquals(start, _startEvent) || board.EventReplaced != _startEventReplaced)
                ActivateEvent(start, board.EventReplaced);
            ApplyRun(save);
            Snapshot(_boardStart);
            foreach (var c in board.Commands) Execute(c);
            _eventCount = 0;
        }
        else
        {
            ApplyRun(save);
            _board = null;
            _grid = null;
            IsBoardActive = false;
            BoardKind = _run.Kind;
            Target = AnteRules.Target(Tuning, _run.Ante, _run.Kind, Rules.TargetMult);
            _shop.Restore(save.Shop!, save.ShopVisit);
        }
    }

    /// <summary>
    /// Deterministic hash of everything that decides future play (board, timers, combo, score, run, slots, shop and RNG
    /// positions). Equal hashes after record → replay (ARCHITECTURE §14 replay tests, later leaderboard checks).
    /// </summary>
    public ulong StateHash()
    {
        // Run level: decides every later board.
        ulong h = Hash64.Combine(RunSeed, "state");
        h = Hash64.Combine(h, BitConverter.DoubleToInt64Bits(_clockMs), 0);
        h = Hash64.Combine(h, Hearts, Gold);
        h = TotalScore.StableHash(h);
        h = Hash64.Combine(h, _runner.PendingMult?.Id ?? "", 0, 0);
        h = Hash64.Combine(h, _run.Ante, _run.BoardInAnte);
        h = Hash64.Combine(h, (_run.IsOver ? 1 : 0) | (_run.HasWon ? 2 : 0) | (_run.IsActive ? 4 : 0), _run.BoardsWon);
        h = _run.BestAction.StableHash(h);
        h = Hash64.Combine(h, _run.BestCombo, _run.HeartsLost);
        for (int n = 0; n < _run.MapLevels.Length; n++) h = Hash64.Combine(h, _run.MapLevels[n], n);
        // M7: the kit, stake and Gentle / seeded marks decide later boards (hearts, window, targets, prices, events).
        h = Hash64.Combine(h, Rules.Kit.Id, Rules.Stake.Level, (Rules.Gentle ? 1 : 0) | (_run.Seeded ? 2 : 0));
        h = Hash64.Combine(h, _slots.Capacity, 0);
        for (int i = 0; i < _slots.Capacity; i++) h = Hash64.Combine(h, _slots[i]?.Id ?? "", i, _slots.State(i));
        for (int i = 0; i < _consumables.Capacity; i++) h = Hash64.Combine(h, _consumables[i]?.Id ?? "", i, 0);
        h = _shop.StableHash(h);
        // In the shop the finished board no longer matters (a shop save doesn't keep it).
        if (_shop.IsOpen || _board is not { } b) return h;
        h = Hash64.Combine(h, BitConverter.DoubleToInt64Bits(_cursorMs), BitConverter.DoubleToInt64Bits(TimerNowMs));
        h = Hash64.Combine(h, BitConverter.DoubleToInt64Bits(_runner.FreezeUntilMs), BitConverter.DoubleToInt64Bits(_combo.DeadlineMs));
        h = Hash64.Combine(h, _combo.Count, _combo.MaxThisBoard);
        h = BoardScore.StableHash(h);
        h = Hash64.Combine(h, (IsBoardActive ? 1 : 0) | (_cashedOut ? 2 : 0) | (_targetReached ? 4 : 0), (int)EndReason);
        h = Hash64.Combine(h, _tierGold, BitConverter.DoubleToInt64Bits(Target));
        h = Hash64.Combine(h, BitConverter.DoubleToInt64Bits(_ledger.Chips), BitConverter.DoubleToInt64Bits(_ledger.Mult));
        h = Hash64.Combine(h, (int)BoardKind, BitConverter.DoubleToInt64Bits(ExtraComboWindowMs));
        // A field's slot count and board version follow chunk storage (compaction), not the game.
        if (_field is null) h = Hash64.Combine(h, b.Count, b.Version);
        h = Hash64.Combine(h, (int)b.Grid.Shape, _boardSize);
        h = Hash64.Combine(h, b.MinesTotal, b.SafeHiddenCount);
        h = Hash64.Combine(h, b.FlagCount, (b.IsGenerated ? 1 : 0) | (_guessPending ? 2 : 0));
        if (_field is not null) h = FieldHash(h); // the world in chunk order, independent of slots
        else
        {
            var flags = b.Flags;
            for (int c = 0; c < flags.Length; c++) h = Hash64.Combine(h, (long)flags[c], b.NumberAt(c));
        }
        h = Hash64.Combine(h, unchecked((long)_rng!.State), unchecked((long)_rng.Increment));
        h = Hash64.Combine(h, unchecked((long)_lootRng!.State), unchecked((long)_lootRng.Increment));
        // Items+: the coin stream, per-board item states, charms and the Mulligan mark.
        h = Hash64.Combine(h, unchecked((long)_coinRng!.State), unchecked((long)_coinRng.Increment));
        for (int i = 0; i < _slots.Capacity; i++) h = Hash64.Combine(h, _slots.BoardState(i), i);
        h = Hash64.Combine(h, _field is null ? _hitCell : _hitCell >= 0 ? 1 : 0, _actionsThisBoard);
        // A field's cells are chunk slots that compaction moves: only the board's tile indices are hashed.
        h = Hash64.Combine(h, _field is null ? _prevActionCell : 0, BitConverter.DoubleToInt64Bits(_lastActionMs));
        if (_field is null)
            for (int c = 0; c < _charm.Length; c++)
                if (_charm[c] != 0 || _refilled[c] != 0) h = Hash64.Combine(h, c, _charm[c] | (_refilled[c] << 8));
        // The environment event: which one, its own timers/state, its stream, and the cursor while it reads it.
        h = _scheduler.Hash(h);
        h = Hash64.Combine(h, unchecked((long)_eventRng!.State), unchecked((long)_eventRng.Increment));
        if (_scheduler.Instance is { UsesCursor: true }) h = Hash64.Combine(h, _cursorCell, 1);
        return h;
    }

    /// <summary>Copies the run state into <paramref name="t"/> (no allocation).</summary>
    private void Snapshot(RunSnapshot t)
    {
        t.RunSeed = RunSeed;
        t.Ante = _run.Ante;
        t.BoardInAnte = _run.BoardInAnte;
        t.Boss = _run.Boss?.Id;
        t.HasWon = _run.HasWon;
        t.BoardsWon = _run.BoardsWon;
        t.Hearts = Hearts;
        t.Gold = Gold;
        t.TotalScore = TotalScore;
        t.BestAction = _run.BestAction;
        t.BestActionChips = _run.BestActionChips;
        t.BestActionMult = _run.BestActionMult;
        t.BestCombo = _run.BestCombo;
        t.Kit = Rules.Kit.Id;
        t.Stake = Rules.Stake.Id;
        t.Gentle = Rules.Gentle;
        t.Seeded = _run.Seeded;
        t.ItemCapacity = _slots.Capacity;
        for (int i = 0; i < t.Items.Length; i++)
        {
            t.Items[i] = _slots[i];
            t.ItemStates[i] = _slots.State(i);
        }
        for (int i = 0; i < t.Consumables.Length; i++) t.Consumables[i] = _consumables[i];
        t.PendingMult = _runner.PendingMult;
        t.ShopVisit = _shop.Visit;
        t.ClockMs = _clockMs;
        Array.Copy(_run.MapLevels, t.MapLevels, t.MapLevels.Length);
        t.HeartsLost = _run.HeartsLost;
    }

    /// <summary>
    /// An event id (or "normal" / null) → its definition. On a Boss Field the boss's own event resolves to the boss's
    /// copy with its twist (The Dune's 10 s gusts), so saves and dev hooks that name it by id get the same thing.
    /// </summary>
    private EventDef? ResolveEvent(string? id)
    {
        if (id is null || id == EventDef.NormalId) return null;
        if (Boss is { Event: { } be } && be.Id == id) return be;
        return Content.Event(id);
    }

    private BossDef? FindBoss(string id)
    {
        var list = Content.BossList;
        for (int i = 0; i < list.Count; i++) if (list[i].Id == id) return list[i];
        return null;
    }

    private void ApplyRun(RunSave s)
    {
        _run.HasWon = s.HasWon;
        _run.BoardsWon = s.BoardsWon;
        _run.BestAction = BigScore.Parse(s.BestAction);
        _run.BestActionChips = s.BestActionChips;
        _run.BestActionMult = s.BestActionMult;
        _run.BestCombo = s.BestCombo;
        Hearts = s.Hearts;
        Gold = s.Gold;
        TotalScore = BigScore.Parse(s.TotalScore);
        for (int i = 0; i < _slots.Capacity; i++)
        {
            string? id = i < s.Items.Length ? s.Items[i] : null;
            _slots.Set(i, id is null ? null : Content.Item(id));
            _slots.State(i) = i < s.ItemStates.Length ? s.ItemStates[i] : 0;
        }
        for (int i = 0; i < _consumables.Capacity; i++)
        {
            string? id = i < s.Consumables.Length ? s.Consumables[i] : null;
            _consumables.Set(i, id is null ? null : Content.Consumable(id));
        }
        _runner.SetPendingMult(s.PendingMult is null ? null : Content.Consumable(s.PendingMult));
        _shop.RestoreVisit(s.ShopVisit);
        // v6: Survey Map levels (clamped to the levels table) and hearts lost.
        int top = Tuning.SurveyMaps.Levels.Length;
        for (int n = 0; n < _run.MapLevels.Length; n++)
            _run.MapLevels[n] = n < s.MapLevels.Length ? Math.Clamp(s.MapLevels[n], 1, top) : 1;
        _run.HeartsLost = Math.Max(0, s.HeartsLost);
    }

    // ---- Internals ------------------------------------------------------------------------------------

    private ReadOnlySpan<DomainEvent> Events => new(_events, 0, _eventCount);

    /// <summary>Appends to the board's log; game time that passed since the last entry goes in first as one AdvanceClock.</summary>
    private void Log(in Command c)
    {
        FlushClock();
        _log.Add(_field is null ? c : ToWorldCommand(c));
    }

    private void FlushClock()
    {
        if (_clockMs == _loggedClockMs) return;
        _log.Add(Command.AdvanceClock(_clockMs));
        _loggedClockMs = _clockMs;
    }

    private BoardState BeginCommand(in Command c)
    {
        var board = Board;
        if ((uint)c.Cell >= (uint)board.Count || (_field is not null && !_field.Grid.IsLoaded(c.Cell)))
            throw new ArgumentOutOfRangeException(nameof(c));
        _eventCount = 0;
        if (IsBoardActive) Log(c);
        AdvanceTo(c.Ms);
        _cursorCell = c.Cell; // a click is on the tile under the cursor
        return board;
    }

    private void AdvanceTo(double tMs)
    {
        // Judge the combo window on when the player clicked, not when the frame ran (ARCHITECTURE.md §6).
        if (tMs <= _cursorMs) return;
        // Timed event triggers run at their exact due time, in order with combo timeouts, so splitting the same span
        // into more or fewer ticks gives the same result (replays merge ticks, ARCHITECTURE §14). Timers only move
        // while the board is active, and the game sends Tick(0) while paused (GAMELOGIC §10.1.5).
        var ev = _scheduler.Instance;
        while (ev is not null && IsBoardActive)
        {
            double due = ev.NextDueMs;
            if (due > tMs) break;
            if (due > _cursorMs)
            {
                _cursorMs = due;
                Drain();
            }
            ev.OnDue(this);
        }
        _cursorMs = tMs;
        Drain();
    }

    /// <summary>GAMELOGIC §7: the combo breaks when its timer runs out (Freeze has already moved the deadline).</summary>
    private void Drain()
    {
        if (!IsBoardActive || _combo.Count == 0) return;
        if (_cursorMs >= _combo.DeadlineMs) BreakCombo(ComboBreakReason.Timeout);
    }

    private void Generate(BoardState board, int firstCell)
    {
        LastGeneration = _generator!.Generate(board, _density, firstCell, _rng!, Rules.NoGuess);
        Emit(new DomainEvent { Kind = DomainEventKind.BoardGenerated, MineCount = board.MinesTotal });
    }

    private ReadOnlySpan<DomainEvent> ResolveRevealedClick(BoardState board, int cell)
    {
        if (board.IsDefused(cell)) return Events;
        if ((board.FlagsAt(cell) & CellFlags.Sand) != 0) return RedigSand(board, cell);
        int number = board.NumberAt(cell);
        // A revealed 0 is not a number: clicking it does nothing (see CLAUDE.md open questions).
        if (number == 0) return Events;

        var grid = board.Grid;
        var ev = _scheduler.Instance;
        int targets = 0;
        foreach (int n in grid.Neighbours(cell))
        {
            if ((board.FlagsAt(n) & (CellFlags.Revealed | CellFlags.Flagged)) != 0) continue;
            if (ev is not null && ev.BlocksDig(board, n)) continue; // Flood: a chord skips tiles under water
            _chordTargets[targets++] = n;
        }

        if (board.KnownMinesAround(cell) != number)
        {
            DeadClick(cell);
            return Events;
        }
        if (targets == 0)
        {
            if (Tuning.Combo.SatisfiedNumberWithNothingToOpenIsDeadClick) DeadClick(cell);
            return Events;
        }

        // Chord: dig all hidden unflagged neighbours as one action (GAMELOGIC §3).
        int direct = 0, mineHits = 0;
        for (int i = 0; i < targets; i++)
        {
            int t = _chordTargets[i];
            if (board.IsMine(t))
            {
                // GAMELOGIC §15: a wrong flag makes the chord detonate a mine.
                HitMine(board, t);
                mineHits++;
            }
            else
            {
                board.RevealSafe(t);
                _cells[direct] = t;
                _rings[direct] = 0;
                direct++;
                EmitReveal(board, t, 0, false);
            }
        }

        if (mineHits > 0) _hitCell = -1; // §8.9: a wrong-flag chord can't be undone by Mulligan
        bool outOfHearts = Hearts <= 0;
        bool breakFirst = Tuning.Chord.WrongFlagBreaksComboBeforeScoring;
        if (mineHits > 0 && (breakFirst || outOfHearts)) MineHitBreak();
        if (outOfHearts)
        {
            EndBoard(BoardEndReason.OutOfHearts);
            return Events;
        }
        if (direct > 0)
        {
            int cascade = RunCascade(board, direct);
            ScoreAction(board, ActionKind.Chord, direct, cascade);
        }
        if (mineHits > 0 && !breakFirst && IsBoardActive) MineHitBreak();
        return Events;
    }

    /// <summary>
    /// GAMELOGIC §10.2 Sandstorm: digging a sand tile again clears the sand and is a valid action (combo +1) that
    /// scores as one cascade tile; Sand Sifter (§8.1) scores it as a direct tile instead.
    /// </summary>
    private ReadOnlySpan<DomainEvent> RedigSand(BoardState board, int cell)
    {
        board.ClearFlag(cell, CellFlags.Sand);
        _cells[0] = cell;
        _rings[0] = 0;
        bool direct = _slots.Passive.SandRedigAsDirect > 0;
        Emit(new DomainEvent { Kind = DomainEventKind.CellRevealed, Cell = cell, Ring = 0, Number = ShownNumber(cell), IsCascade = !direct });
        ScoreAction(board, ActionKind.SandRedig, direct ? 1 : 0, direct ? 0 : 1);
        return Events;
    }

    private bool ScanRevealable(BoardState board, int c) =>
        (board.FlagsAt(c) & (CellFlags.Revealed | CellFlags.Flagged)) == 0 && (!board.IsGenerated || !board.IsMine(c)) &&
        !(_scheduler.Instance is { } ev && ev.BlocksDig(board, c));

    /// <summary>Scan needs a target with at least one hidden, unflagged safe tile in its area (else it isn't spent).</summary>
    private ConsumableResult CheckScan(BoardState board, int cell)
    {
        if ((uint)cell >= (uint)board.Count) return ConsumableResult.NoTarget;
        if (ScanRevealable(board, cell)) return ConsumableResult.Used;
        foreach (int n in board.Grid.Neighbours(cell))
            if (ScanRevealable(board, n)) return ConsumableResult.Used;
        return ConsumableResult.NothingToReveal;
    }

    /// <summary>
    /// GAMELOGIC §8.4 Scan: reveal the safe tiles of the target's 3×3 (radius 1) as direct tiles, cascade from 0s,
    /// and score it as one action. Before the first dig the target becomes the start tile, so its area is mine-free.
    /// Mines stay hidden unless consumables.scanFlagsMines.
    /// </summary>
    private void RunScan(BoardState board, int cell)
    {
        if (!board.IsGenerated) Generate(board, cell);
        _scheduler.Start(this); // a Scan before the first dig opens the board like one
        _cursorCell = cell;
        int direct = 0;
        ScanCell(board, cell, ref direct);
        foreach (int n in board.Grid.Neighbours(cell)) ScanCell(board, n, ref direct);
        int cascade = RunCascade(board, direct);
        ScoreAction(board, ActionKind.Scan, direct, cascade);
    }

    private void ScanCell(BoardState board, int c, ref int direct)
    {
        CellFlags f = board.FlagsAt(c);
        if ((f & (CellFlags.Revealed | CellFlags.Flagged)) != 0) return;
        if (_scheduler.Instance is { } ev && ev.BlocksDig(board, c)) return; // Flood: Scan skips tiles under water
        if ((f & CellFlags.Mine) != 0)
        {
            if (!Tuning.Consumables.ScanFlagsMines) return;
            board.AddFlag(c);
            Emit(new DomainEvent { Kind = DomainEventKind.CellFlagged, Cell = c });
            return;
        }
        board.RevealSafe(c);
        _cells[direct] = c;
        _rings[direct] = 0;
        direct++;
        EmitReveal(board, c, 0, false);
    }

    private int RunCascade(BoardState board, int directCount)
    {
        if (_field is not null) return RunFieldCascade(board, directCount);
        int n = _cascade!.Run(board,
            new ReadOnlySpan<int>(_cells, 0, directCount),
            new Span<int>(_cells, directCount, _cells.Length - directCount),
            new Span<int>(_rings, directCount, _rings.Length - directCount));
        for (int i = 0; i < n; i++)
        {
            int c = _cells[directCount + i];
            EmitReveal(board, c, _rings[directCount + i], true);
        }
        return n;
    }

    private void ScoreAction(BoardState board, ActionKind kind, int direct, int cascade)
    {
        // GAMELOGIC §7: a dig/chord that reveals at least one safe tile: combo +1, timer refilled.
        int before = _combo.Count;
        var passive = _slots.Passive;
        double msLeft = before > 0 ? Math.Max(0, _combo.DeadlineMs - Math.Max(_cursorMs, _runner.FreezeUntilMs)) : 0;
        int step = Tuning.Combo.ComboPerAction;
        // §8.5 Tempo Lock: an action soon after the previous one (same chain) counts extra combo.
        if (passive.TempoExtraCombo > 0 && before > 0 && _cursorMs - _lastActionMs <= passive.TempoWithinMs)
            step += passive.TempoExtraCombo;
        int after = before + step;
        double window = _comboRules.WindowMs(after, WindowModifierFor(after));
        _combo.Count = after;
        // A refill during a Freeze starts draining when the Freeze ends (GAMELOGIC §8.4).
        _combo.DeadlineMs = Math.Max(_cursorMs, _runner.FreezeUntilMs) + window;
        if (after > _combo.MaxThisBoard) _combo.MaxThisBoard = after;
        if (after > _run.BestCombo) _run.BestCombo = after;
        Emit(new DomainEvent { Kind = DomainEventKind.ComboChanged, Combo = after, WindowMs = window });

        int tierBefore = _comboRules.TierIndex(before);
        int tierAfter = _comboRules.TierIndex(after);
        if (tierAfter > tierBefore)
        {
            Emit(new DomainEvent { Kind = DomainEventKind.ComboTierReached, Combo = after, TierIndex = tierAfter });
            for (int t = tierBefore + 1; t <= tierAfter; t++)
                for (int s = 0; s < _slots.Capacity; s++)
                    if (_slots[s] is { Behaviour: { } tb } td && td.Has(Trigger.OnComboTier)) tb.OnComboTier(this, s);
            // GAMELOGIC §7 "reward on reaching tier" (NICE! +$1), every time the tier is reached.
            int gold = 0;
            for (int t = tierBefore + 1; t <= tierAfter; t++) gold += _comboRules.Tier(t).RewardGold;
            if (gold > 0)
            {
                if (Tuning.Economy.TierRewardsPaidAtCashOut) _tierGold += gold;
                else
                {
                    Gold += gold;
                    Emit(new DomainEvent { Kind = DomainEventKind.GoldChanged, Gold = Gold });
                }
            }
        }

        _ctx.Set(kind, board, _cells, direct, cascade, after);
        var ev = _scheduler.Instance;
        _ctx.SetEvent(ev?.Def.Id, ev?.FinalMult ?? 1); // §6.2: event modifiers (Blood Moon ×2) apply last
        int target = (uint)_cursorCell < (uint)board.Count ? _cursorCell : direct > 0 ? _cells[0] : -1;
        int flagsAround = 0;
        if (target >= 0)
            foreach (int n in board.Grid.Neighbours(target)) if (board.IsFlagged(n)) flagsAround++;
        int distance = _prevActionCell >= 0 && target >= 0 && _prevActionCell < board.Count ? board.Grid.Distance(_prevActionCell, target) : 0;
        _ctx.SetPlay(target, distance, _actionsThisBoard == 0, before, msLeft, flagsAround, _run.HeartsLost,
            ev is Fog fog ? fog.Radius(this) : 0);
        for (int s = 0; s < _slots.Capacity; s++)
            if (_slots[s] is { Behaviour: { } bb } bd && bd.Has(Trigger.OnAction)) bb.BeforeScore(this, s, _ctx);
        int extras = BoardBonusRows(board, direct, cascade);
        var pending = _runner.PendingMult;
        bool reward = _guessPending;
        BigScore score = _pipeline.Score(_ctx, _slots, _ledger, pending, reward ? Rules.GuessRewardMult : 1, Rules.Kit.Id,
            new ReadOnlySpan<ScoreOp>(_extraOps, 0, extras));
        if (pending is not null) _runner.ClearPendingMult();
        _guessPending = false;
        for (int s = 0; s < _slots.Capacity; s++)
            if (_slots[s] is { Behaviour: { } ab } ad && ad.Has(Trigger.OnAction)) ab.AfterScore(this, s, _ctx);
        _prevActionCell = target;
        _lastActionMs = _cursorMs;
        _actionsThisBoard++;
        if (Tuning.Consumables.MulliganOnlyBeforeNextAction) _hitCell = -1;
        BoardScore += score;
        TotalScore += score;
        if (score > _run.BestAction)
        {
            _run.BestAction = score;
            _run.BestActionChips = _ledger.Chips;
            _run.BestActionMult = _ledger.Mult;
        }
        Emit(new DomainEvent { Kind = DomainEventKind.ActionScored, Score = score, Combo = after, Action = kind });
        if (_field is null && !_targetReached && BoardScore.ToDouble() >= Target)
        {
            _targetReached = true;
            Emit(new DomainEvent { Kind = DomainEventKind.TargetReached, Score = BoardScore });
        }

        // Action-counted events react after the score (Flood rises, Gold Rush places veins, Mirage picks liars).
        if (ev is not null && board.SafeHiddenCount > 0) ev.OnAction(this, _ctx);

        // GAMELOGIC §15: if the action reveals the last safe tile, Full Clear triggers after scoring.
        if (board.SafeHiddenCount == 0 && _field is null) // the field never runs out of tiles
        {
            Emit(new DomainEvent { Kind = DomainEventKind.FullClear });
            if (Tuning.Board.FullClearEndsBoard) EndBoard(BoardEndReason.FullClear);
        }

        // GAMELOGIC §8.8 Glass: a shattered charm breaks the combo after the action scored.
        if (_glassShattered)
        {
            _glassShattered = false;
            if (IsBoardActive) BreakCombo(ComboBreakReason.GlassShattered);
        }
    }

    /// <summary>
    /// GAMELOGIC §8.7–8.8: the board bonus rows of this action into <see cref="_extraOps"/>: Survey Map levels (chips
    /// per tile showing the number, mult once per action) and the charms on the tiles it opened (Echo, Lucky, Glass),
    /// then Steel for the steel tiles still hidden. Spent charms are removed. Returns the row count.
    /// </summary>
    private int BoardBonusRows(BoardState board, int direct, int cascade)
    {
        int rows = 0;
        var levels = Tuning.SurveyMaps.Levels;
        bool all = Tuning.SurveyMaps.CountCascadeTiles;
        for (int n = 0; n < ActionContext.NumberSlots; n++)
        {
            int lv = _run.MapLevels[n];
            if (lv <= 1) continue;
            int count = all ? _ctx.RevealedWithNumber(n) : _ctx.DirectWithNumber(n);
            if (count == 0) continue;
            var l = levels[Math.Min(lv, levels.Length) - 1];
            if (l.Chips != 0) _extraOps[rows++] = new ScoreOp(OpKind.AddChips, l.Chips * count, _mapIds[n]);
            if (l.Mult != 0) _extraOps[rows++] = new ScoreOp(OpKind.AddMult, l.Mult, _mapIds[n]);
        }
        double echo = 0, lucky = 0, glass = 1;
        string? echoId = null, luckyId = null, glassId = null;
        var t = Tuning.Scoring;
        for (int i = 0; i < direct + cascade; i++)
        {
            int c = _cells[i];
            if ((uint)c >= (uint)_charm.Length || _charm[c] == 0) continue;
            var def = _charmDefs[_charm[c]];
            _charm[c] = 0;
            switch (def.Charm)
            {
                case CharmKind.Echo:
                    // The tile's base chips count once more.
                    echo += i < direct
                        ? t.DirectChipsBase + t.DirectChipsPerNumber * board.NumberAt(c)
                        : t.CascadeChipsBase + t.CascadeChipsPerNumber * board.NumberAt(c);
                    echoId = def.Id;
                    Emit(new DomainEvent { Kind = DomainEventKind.CharmTriggered, Cell = c, Id = def.Id });
                    break;
                case CharmKind.Lucky:
                    if (_lootRng!.NextDouble() < def.Chance)
                    {
                        lucky += def.Mult;
                        luckyId = def.Id;
                        Emit(new DomainEvent { Kind = DomainEventKind.CharmTriggered, Cell = c, Id = def.Id });
                    }
                    break;
                case CharmKind.Glass:
                    glass *= def.Mult;
                    glassId = def.Id;
                    bool shatter = _lootRng!.NextDouble() < def.Chance;
                    if (shatter) _glassShattered = true;
                    Emit(new DomainEvent { Kind = DomainEventKind.CharmTriggered, Cell = c, Id = def.Id, Number = shatter ? 1 : 0 });
                    break;
            }
        }
        if (echoId is not null) _extraOps[rows++] = new ScoreOp(OpKind.AddChips, echo, echoId);
        if (luckyId is not null) _extraOps[rows++] = new ScoreOp(OpKind.AddMult, lucky, luckyId);
        if (glassId is not null) _extraOps[rows++] = new ScoreOp(OpKind.MulMult, glass, glassId);
        if (_steelMult > 0) _extraOps[rows++] = new ScoreOp(OpKind.MulMult, 1 + _steelMult, SteelId);
        return rows;
    }

    private string SteelId
    {
        get
        {
            for (int i = 1; i < _charmDefs.Length; i++) if (_charmDefs[i].Charm == CharmKind.Steel) return _charmDefs[i].Id;
            return "charm_steel";
        }
    }

    private void HitMine(BoardState board, int cell)
    {
        // GAMELOGIC §5.4: −1 heart (Glass Cannon: −2); the mine is shown defused and counts as known.
        board.Defuse(cell);
        int cost = Tuning.Hearts.HeartsPerMineHit + _slots.Passive.ExtraHeartsPerMineHit;
        int lost = Math.Min(Hearts, cost);
        Hearts = Math.Max(0, Hearts - cost);
        _run.HeartsLost += lost;
        // §8.9 Mulligan can take this hit back (the combo it had, the hearts it cost).
        _hitCell = cell;
        _hitHeartsCost = lost;
        _hitCombo = _combo.Count;
        Emit(new DomainEvent { Kind = DomainEventKind.MineHit, Cell = cell });
        Emit(new DomainEvent { Kind = DomainEventKind.HeartsChanged, Hearts = Hearts });
        for (int s = 0; s < _slots.Capacity; s++)
            if (_slots[s] is { Behaviour: { } b } d && d.Has(Trigger.OnMineHit)) b.OnMineDug(this, s);
    }

    /// <summary>A mine dig breaks the combo unless an OnMineHit item (Second Wind) keeps it.</summary>
    private void MineHitBreak()
    {
        for (int s = 0; s < _slots.Capacity; s++)
        {
            if (_slots[s] is not { Behaviour: { } b } d || !d.Has(Trigger.OnMineHit)) continue;
            if (!b.KeepComboOnMineHit(this, s)) continue;
            Emit(new DomainEvent { Kind = DomainEventKind.ItemTriggered, Slot = s });
            return;
        }
        BreakCombo(ComboBreakReason.MineHit);
    }

    private void DeadClick(int cell)
    {
        Emit(new DomainEvent { Kind = DomainEventKind.DeadClick, Cell = cell });
        if (Tuning.Combo.DeadClickBreaksCombo) BreakCombo(ComboBreakReason.DeadClick);
    }

    private void BreakCombo(ComboBreakReason reason)
    {
        if (_combo.Count == 0) return;
        int lost = _combo.Count;
        _combo.Count = 0;
        _combo.DeadlineMs = 0;
        Emit(new DomainEvent { Kind = DomainEventKind.ComboBroken, BreakReason = reason, Combo = lost });
        for (int s = 0; s < _slots.Capacity; s++)
        {
            if (_slots[s] is { Behaviour: { } b } d && d.Has(Trigger.OnComboBreak)) b.OnComboBreak(this, s, reason, lost);
        }
        // GAMELOGIC §8.5 Safety Net: the break still happened (the hooks above saw it), but part of the combo comes
        // back with a fresh window.
        for (int s = 0; s < _slots.Capacity; s++)
        {
            if (_slots[s] is not { Behaviour: { } b } d || !d.Has(Trigger.OnComboBreak)) continue;
            int keep = b.ComboAfterBreak(this, s, lost);
            if (keep <= 0) continue;
            _combo.Count = keep;
            double window = _comboRules.WindowMs(keep, WindowModifierFor(keep));
            _combo.DeadlineMs = Math.Max(_cursorMs, _runner.FreezeUntilMs) + window;
            Emit(new DomainEvent { Kind = DomainEventKind.ItemTriggered, Slot = s });
            Emit(new DomainEvent { Kind = DomainEventKind.ComboChanged, Combo = keep, WindowMs = window });
            break;
        }
    }

    /// <summary>
    /// GAMELOGIC §8.9 Mulligan: the last mine hit didn't happen. The mine is hidden again, its hearts come back, and the
    /// combo it broke returns with a full window. Items that reacted to the break keep what they did.
    /// </summary>
    private void UndoMineHit(BoardState board)
    {
        int cell = _hitCell;
        _hitCell = -1;
        board.Undefuse(cell);
        Hearts += _hitHeartsCost;
        _run.HeartsLost = Math.Max(0, _run.HeartsLost - _hitHeartsCost);
        Emit(new DomainEvent { Kind = DomainEventKind.MineRestored, Cell = cell });
        Emit(new DomainEvent { Kind = DomainEventKind.HeartsChanged, Hearts = Hearts });
        if (_hitCombo > _combo.Count)
        {
            _combo.Count = _hitCombo;
            double window = _comboRules.WindowMs(_hitCombo, WindowModifierFor(_hitCombo));
            _combo.DeadlineMs = Math.Max(_cursorMs, _runner.FreezeUntilMs) + window;
            Emit(new DomainEvent { Kind = DomainEventKind.ComboChanged, Combo = _hitCombo, WindowMs = window });
        }
    }

    /// <summary>Survey Map: the number can still go up a level (GAMELOGIC §8.7; the levels table's length is the top).</summary>
    private bool CanLevelMap(int number) =>
        (uint)number < (uint)_run.MapLevels.Length && _run.MapLevels[number] < Tuning.SurveyMaps.Levels.Length;

    private bool CharmCandidate(BoardState board, int c) =>
        (board.FlagsAt(c) & (CellFlags.Revealed | CellFlags.Mine | CellFlags.Flagged)) == 0 && _charm[c] == 0;

    /// <summary>Hidden, unflagged safe tiles with no charm yet (a charm never sits on a mine, so it tells nothing new).</summary>
    private int CharmCandidates(BoardState board)
    {
        if (_field is not null || _charm.Length != board.Count) return 0; // shortcut: no charms in the Endless Field, add when chunks keep per-tile extras
        int n = 0;
        for (int c = 0; c < board.Count; c++) if (CharmCandidate(board, c)) n++;
        return n;
    }

    /// <summary>GAMELOGIC §8.8: up to <c>tiles</c> charm tiles, drawn uniformly from the loot stream.</summary>
    private void PlaceCharms(BoardState board, ConsumableDef def)
    {
        byte index = 0;
        for (int i = 1; i < _charmDefs.Length; i++) if (ReferenceEquals(_charmDefs[i], def)) index = (byte)i;
        int left = CharmCandidates(board);
        for (int k = 0; k < def.Tiles && left > 0; k++)
        {
            int pick = _lootRng!.NextInt(left);
            for (int c = 0; c < board.Count; c++)
            {
                if (!CharmCandidate(board, c) || pick-- > 0) continue;
                _charm[c] = index;
                if (def.Charm == CharmKind.Steel) _steelMult += def.Mult;
                Emit(new DomainEvent { Kind = DomainEventKind.CellCharmed, Cell = c, Id = def.Id });
                break;
            }
            left--;
        }
    }

    /// <summary>Dynamite needs a target with something to blow up (a hidden tile that isn't under water).</summary>
    private ConsumableResult CheckDynamite(BoardState board, int cell, int radius)
    {
        if ((uint)cell >= (uint)board.Count) return ConsumableResult.NoTarget;
        if (!board.IsGenerated) return ConsumableResult.TooEarly;
        for (int c = 0; c < board.Count; c++)
            if (board.IsHidden(c) && board.Grid.Distance(c, cell) <= radius && !(_scheduler.Instance is { } ev && ev.BlocksDig(board, c)))
                return ConsumableResult.Used;
        return ConsumableResult.NothingToReveal;
    }

    /// <summary>
    /// GAMELOGIC §8.9 Dynamite: every hidden tile within <paramref name="radius"/> opens. Mines are defused for free (no
    /// heart, no break; a flag on one is used up), safe tiles open as direct tiles and cascade, and it scores as one
    /// action. Flooded tiles are skipped.
    /// </summary>
    private void RunDynamite(BoardState board, int cell, int radius)
    {
        _cursorCell = cell;
        var ev = _scheduler.Instance;
        int direct = 0;
        var grid = board.Grid;
        for (int c = 0; c < board.Count; c++)
        {
            if (!board.IsHidden(c) || grid.Distance(c, cell) > radius) continue;
            if (ev is not null && ev.BlocksDig(board, c)) continue;
            if (board.IsMine(c))
            {
                board.Defuse(c);
                Emit(new DomainEvent { Kind = DomainEventKind.MineHit, Cell = c, Number = 0 });
                continue;
            }
            if (board.IsFlagged(c)) board.RemoveFlag(c);
            board.RevealSafe(c);
            _cells[direct] = c;
            _rings[direct] = 0;
            direct++;
            EmitReveal(board, c, 0, false);
        }
        if (direct == 0) return;
        int cascade = RunCascade(board, direct);
        ScoreAction(board, ActionKind.Dynamite, direct, cascade);
    }

    /// <summary>
    /// GAMELOGIC §8.9 Compass: the hidden tile most likely to be safe. A tile the solver can prove safe if there is one,
    /// else the tile with the lowest local mine estimate (its known neighbours' remaining mines over their hidden
    /// tiles), else the first hidden tile. Never reads the mine layout.
    /// </summary>
    private int SafestCell(BoardState board)
    {
        int proven = _field is null && _generator!.Solver.CellCount == board.Count ? _generator.Solver.FindSafeCell(board) : -1;
        if (proven >= 0) return proven;
        var grid = board.Grid;
        int best = -1;
        double bestRisk = double.MaxValue;
        int hidden = 0;
        for (int c = 0; c < board.Count; c++) if (board.IsHidden(c) && !board.IsFlagged(c)) hidden++;
        int known = 0;
        for (int c = 0; c < board.Count; c++) if (board.IsDefused(c)) known++;
        // Unconstrained tiles carry the board average.
        double average = hidden > 0 ? Math.Max(0, board.MinesTotal - known - 0.0) / hidden : 1;
        for (int c = 0; c < board.Count; c++)
        {
            if (!board.IsHidden(c) || board.IsFlagged(c)) continue;
            if (_scheduler.Instance is { } ev && ev.BlocksDig(board, c)) continue;
            double risk = -1;
            foreach (int n in grid.Neighbours(c))
            {
                if ((board.FlagsAt(n) & (CellFlags.Revealed | CellFlags.Defused)) != CellFlags.Revealed) continue;
                if ((board.FlagsAt(n) & CellFlags.Sand) != 0) continue;
                int left = board.NumberAt(n), open = 0;
                foreach (int m in grid.Neighbours(n))
                {
                    if (board.IsDefused(m)) left--;
                    else if (board.IsHidden(m) && !board.IsFlagged(m)) open++;
                }
                if (open > 0) risk = Math.Max(risk, (double)Math.Max(0, left) / open);
            }
            if (risk < 0) risk = average;
            if (risk < bestRisk)
            {
                bestRisk = risk;
                best = c;
            }
        }
        return best;
    }

    private void EndBoard(BoardEndReason reason)
    {
        if (!IsBoardActive) return;
        IsBoardActive = false;
        EndReason = reason;
        _endedCursorMs = _cursorMs;
        Emit(new DomainEvent { Kind = DomainEventKind.BoardEnded, EndReason = reason });
        _hitCell = -1;
        // GAMELOGIC §8.5: board-end items (Pickaxe, Bounty Hunter, Rolling Stone) and Ledger's sell value.
        for (int s = 0; s < _slots.Capacity; s++)
        {
            if (_slots[s] is not { } d) continue;
            if (d.SellGrowthPerBoard > 0) _slots.State(s)++;
            if (d.Behaviour is { } b && d.Has(Trigger.OnBoardEnd)) b.OnBoardEnd(this, s, reason);
        }
        // GAMELOGIC §5.3: out of hearts, or a board cleared below its target, ends the run.
        bool failed = reason is BoardEndReason.OutOfHearts or BoardEndReason.Retired ||
                      (reason == BoardEndReason.FullClear && !_targetReached);
        if (failed && _run.IsActive && !_run.IsOver)
        {
            _run.IsOver = true;
            Emit(new DomainEvent { Kind = DomainEventKind.RunOver, EndReason = reason });
        }
    }

    private ReadOnlySpan<DomainEvent> Reject(int slot, ConsumableResult result)
    {
        Emit(new DomainEvent { Kind = DomainEventKind.ConsumableRejected, Slot = slot, ConsumableResult = result });
        return Events;
    }

    private void EmitReveal(BoardState board, int cell, int ring, bool cascade)
    {
        Emit(new DomainEvent
        {
            Kind = DomainEventKind.CellRevealed,
            Cell = cell,
            Ring = ring,
            Number = board.NumberAt(cell),
            IsCascade = cascade,
        });
        _scheduler.Instance?.OnReveal(this, cell, cascade); // Gold Rush pays, Eclipse starts the fade
        if (_field is not null) FieldNoteReveal(board, cell);
        else if ((uint)cell < (uint)_revealedAt.Length)
        {
            _revealedAt[cell] = _cursorMs; // Blindfold
            // GAMELOGIC §8.8: Gold pays when its tile opens; a Steel tile stops counting. Echo, Lucky and Glass act in
            // this action's score (BoardBonusRows).
            byte ch = _charm[cell];
            if (ch != 0)
            {
                var def = _charmDefs[ch];
                if (def.Charm == CharmKind.Gold)
                {
                    _charm[cell] = 0;
                    AddGoldClamped(def.Gold);
                    Emit(new DomainEvent { Kind = DomainEventKind.CharmTriggered, Cell = cell, Id = def.Id, Gold = def.Gold });
                }
                else if (def.Charm == CharmKind.Steel)
                {
                    _charm[cell] = 0;
                    _steelMult = Math.Max(0, _steelMult - def.Mult);
                    Emit(new DomainEvent { Kind = DomainEventKind.CharmTriggered, Cell = cell, Id = def.Id });
                }
            }
        }
        for (int s = 0; s < _slots.Capacity; s++)
            if (_slots[s] is { Behaviour: { } b } d && d.Has(Trigger.OnReveal)) b.OnReveal(this, s, cell);
    }

    /// <summary>Gold change from an item or charm: never below $0 unless economy.goldCanGoNegative (GAMELOGIC §9).</summary>
    private void AddGoldClamped(int amount)
    {
        int g = Gold + amount;
        Gold = g < 0 && !Tuning.Economy.GoldCanGoNegative ? 0 : g;
        Emit(new DomainEvent { Kind = DomainEventKind.GoldChanged, Gold = Gold });
    }

    private void Emit(in DomainEvent e)
    {
        if (_eventCount == _events.Length) Array.Resize(ref _events, _events.Length * 2);
        _events[_eventCount++] = e;
    }

    // ---- IItemHost (behaviour items) -------------------------------------------------------------------

    BoardState IItemHost.Board => Board;
    Pcg32 IItemHost.LootRng => _lootRng ?? throw new InvalidOperationException("Call NewBoard first.");
    ref int IItemHost.SlotState(int slot) => ref _slots.State(slot);
    void IItemHost.EmitEvent(in DomainEvent e) => Emit(e);
    Pcg32 IItemHost.CoinRng => _coinRng ?? throw new InvalidOperationException("Call NewBoard first.");
    ref int IItemHost.SlotBoardState(int slot) => ref _slots.BoardState(slot);
    void IItemHost.AddGold(int amount) => AddGoldClamped(amount);

    // ---- IEventHost (environment events) -----------------------------------------------------------------

    BoardState IEventHost.Board => Board;
    Pcg32 IEventHost.EventRng => _eventRng ?? throw new InvalidOperationException("Call NewBoard first.");
    int IEventHost.CursorCell => _cursorCell;
    double IEventHost.NowMs => _cursorMs;
    Solver.LogicSolver IEventHost.Solver => _generator!.Solver;
    PassiveStats IEventHost.Passive => _slots.Passive;

    void IEventHost.EmitEvent(in DomainEvent e)
    {
        Emit(e);
        // GAMELOGIC §8.5 Dune Rider: items that react when the board's event acts.
        if (e.Kind != DomainEventKind.EventTriggered || e.Id is not { } id) return;
        for (int s = 0; s < _slots.Capacity; s++)
            if (_slots[s] is { Behaviour: { } b } d && d.Has(Trigger.OnEvent)) b.OnEventTriggered(this, s, id);
    }

    void IEventHost.AddGold(int amount)
    {
        Gold += amount;
        Emit(new DomainEvent { Kind = DomainEventKind.GoldChanged, Gold = Gold });
    }
}
