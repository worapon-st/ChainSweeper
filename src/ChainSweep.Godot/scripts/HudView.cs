using System.Globalization;
using ChainSweep.Core;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common;
using ChainSweep.Core.Run;
using ChainSweep.Core.Scoring;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// HUD drawn from code (ARTSTYLE §6 layout): ante / board kind header, target with progress bar, board score, last action Chips × Mult, hearts, gold, run total,
/// combo count/tier/bar (with Freeze), max combo, mines left, Tab ledger, end-of-board overlay. The item and
/// consumable bars are their own views (ItemBarView, ConsumableBarView). Strings are rebuilt only when a value changes
/// (ARCHITECTURE §12.2); the canvas is re-recorded every frame because the combo bar drains continuously.
/// Read-only: never mutates Core state.
/// </summary>
public sealed partial class HudView : Control
{
    private const int SmallFont = 11;
    private const int LabelFont = 16;
    private const int HeaderMaxPx = 176;
    private const int BigFont = 32;
    private const double BarDangerMs = 1000; // ARTSTYLE §9: bar turns Mult red in the last 1 s
    private const int MaxLedgerRows = 24;
    private const int ComboStringCache = 1000;
    // ARTSTYLE §9 juice (position/colour only: no runtime scaling or rotation of pixel art).
    private const double TierSlamMs = 400;   // tier word slams in from above
    // Combo bar fire (2026-11-27): flames rise off the filled bar from GREAT up, in the tier colour with an Ivory core.
    private const int FireFromTier = 2;
    private static readonly int[] FireMaxPx = { 0, 0, 7, 10, 13 };   // flame height per tier (base px)
    private const int FireColumnPx = 2;      // flame columns are 2 px wide
    private const double FireFrameMs = 70;   // flicker steps at ~14 fps, pixel-art style
    private const int EmberCount = 10;
    private const double EmberCycleMs = 900;
    private const int EmberRisePx = 22;
    private const int TierSlamPx = 24;
    private const double ComboPopMs = 120;   // combo +1 pop: pre-drawn 1.2x / 1.1x frames, tilted +3 / -3 degrees
    private const double HeartBreakMs = 300; // mine dig: the heart breaks in the left column
    private const double ScoreTickMs = 250;  // ARTSTYLE §9 board score counts up, wobbling ±2 px
    private const int ScoreWobblePx = 2;
    private const double ScoreClickMs = 40;  // ARTSTYLE §10 score tick: a soft click at most every 40 ms
    private const double TargetFlashMs = 500; // ARTSTYLE §9 target reached: the target box flashes Gold
    private const double TierFlashMs = 160;  // tier up: the bar flashes the tier colour (Flashing setting)
    private const double BarPulseMs = 125;   // last 1 s: the red bar pulses
    // Numeral heights (ARTSTYLE §8 chunky numerals; every height is its own pre-drawn set).
    private const int ScoreDigitPx = 26, BoxDigitPx = 20, GoldDigitPx = 18, ComboDigitPx = 20;
    private static readonly int[] BoxDigitFits = { 20, 16, 13 };
    private static readonly int[] ScoreDigitFits = { 26, 20, 16 };
    private static readonly int[] PopHeights = { 24, 22 };   // 1.2x, 1.1x of ComboDigitPx
    private static readonly int[] PopTilts = { 3, -3 };

    private static readonly Rect2 TotalBox = new(12, 48, 176, 40);
    private static readonly Rect2 BoardScoreBox = new(12, 96, 176, 56);
    private static readonly Rect2 ChipsBox = new(12, 164, 80, 52);
    private static readonly Rect2 MultBox = new(108, 164, 80, 52);
    // ARTSTYLE §6 combo row (212, 76, 536, 28): "COMBO x12 GREAT!!" on the left, the draining bar on the right.
    private static readonly Rect2 ComboBar = new(456, 76, 292, 28);
    public static Rect2 ComboBarRect => ComboBar;

    /// <summary>SmokeTest FX preview: draws the combo-bar fire at this tier over 80% of the bar (-1 = off).</summary>
    internal int PreviewFireTier { get; set; } = -1;
    private static readonly Rect2 InfoCard = new(772, 112, 176, 200);
    private static readonly Rect2 MaxComboBox = new(772, 324, 176, 40);
    private static readonly Rect2 BoardArea = new(200, 112, 560, 416);

    private readonly string[] _comboStrings = new string[ComboStringCache];
    private readonly string[] _ledgerRows = new string[MaxLedgerRows];
    private int _ledgerRowCount;

    private BoardSession? _session;
    private GameSettings _settings = new();
    private Font _font = null!;
    private double _scoreFrom, _scoreTo, _scoreAt = double.NegativeInfinity, _lastClickAt = double.NegativeInfinity;
    private string _countText = "";
    private bool _wasReached;
    private double _targetAt = double.NegativeInfinity;

    /// <summary>The board score's count-up showed a new number (Main plays the soft tick, ARTSTYLE §10).</summary>
    public event System.Action? ScoreTicked;

    /// <summary>When the target was reached on this board (Main bounces the Cash Out button).</summary>
    public double TargetReachedAt => _targetAt;
    private double _now;
    private double _tierAt = double.NegativeInfinity, _comboAt = double.NegativeInfinity;
    private double _heartAt = double.NegativeInfinity;
    private int _heartLostIndex = -1;

    private BigScore _total, _boardScore;
    private string _totalText = "0", _boardText = "0";
    private string _chipsText = "0", _multText = "0", _lastScoreText = "";
    private int _combo = -1, _maxCombo = -1, _minesLeft = int.MinValue, _gold = int.MinValue;
    private double _target = -1;
    private string _goldText = "", _targetText = "";
    private int _freezeTenths = -1;
    private string _freezeText = "";
    private string _comboText = "", _maxComboText = "", _minesText = "", _seedText = "";
    private int _ante = -1, _boardInAnte = -1;
    private bool _endless;
    // M8 Endless Field: the left column shows distance and score (no target), the right column the minimap.
    private bool _fieldMode;
    private int _distance = -1, _chunks = -1;
    private string _distanceText = "", _chunksText = "";
    private string _headerText = "", _bossName = "", _bossText = "";
    // M5 event card (ARTSTYLE §6 right column) and the board-start banner (GAMELOGIC §10.1.4).
    private const double BannerMs = 2600;
    private const double BannerFadeMs = 600;
    private Core.Events.EventDef? _event;
    private bool _eventDirty;
    private string _eventName = "", _eventText = "", _eventStatus = "";
    private int _eventStatusKey = int.MinValue;
    private double _bannerAt = double.NegativeInfinity;

    /// <summary>Where the minimap goes in the right column (M8, HUD-local base px).</summary>
    public static Vector2 MinimapPosition => InfoCard.Position + new Vector2((InfoCard.Size.X - MinimapView.SizePx) / 2, 34);

    /// <summary>Show the event card banner over the board (board start, or Re-roll Weather swapped it).</summary>
    public void ShowEventBanner(double now)
    {
        _eventDirty = true; // re-read on the next Refresh (keep _event: _Draw may run first)
        _eventStatusKey = int.MinValue;
        _bannerAt = now;
    }

    /// <summary>The banner is up (smoke test).</summary>
    public bool BannerVisible => _eventName.Length > 0 && _now - _bannerAt < Scaled(BannerMs);

    /// <summary>Hold Tab: show the last action's ledger rows (ARTSTYLE §11).</summary>
    public bool ShowLedger { get; set; }

    public override void _Ready()
    {
        _font = PixelFont.Body;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        Size = new Vector2(960, 540);
    }

    public void Bind(BoardSession session, GameSettings settings)
    {
        _session = session;
        _settings = settings;
        RefreshHints();
    }

    private string _hintMouse = "", _hintConsumables = "", _hintRunKeys = "", _hintFieldKeys = "", _hintCashOut = "", _endHintField = "", _endHintGood = "", _endHintBad = "";

    /// <summary>The control hints follow the key bindings and the left-handed swap (ARTSTYLE §12); Main calls this when settings change.</summary>
    public void RefreshHints()
    {
        string dig = _settings.LeftHanded ? "RMB" : "LMB", flag = _settings.LeftHanded ? "LMB" : "RMB";
        string newRun = KeyName(KeyAction.NewRun), cashOut = KeyName(KeyAction.CashOut);
        _hintMouse = dig + " dig / chord   " + flag + " flag";
        _hintConsumables = KeyName(KeyAction.Consumable1) + " - " + KeyName(KeyAction.Consumable4) + ": consumable (aim)";
        _hintRunKeys = "hold " + KeyName(KeyAction.Ledger) + ": ledger   " + newRun + ": new run";
        _hintFieldKeys = "hold " + KeyName(KeyAction.Ledger) + ": ledger   " + newRun + ": new field";
        _hintCashOut = cashOut + ": cash out at target";
        _endHintField = "click / " + cashOut + ": submit score   " + newRun + ": new field";
        _endHintGood = "click / " + cashOut + ": cash out   " + newRun + ": new run";
        _endHintBad = "click / " + cashOut + ": continue   " + newRun + ": new run";
        QueueRedraw();
    }

    private string KeyName(KeyAction a)
    {
        string k = OS.GetKeycodeString(_settings.KeyFor(a));
        return k.Length > 1 ? k[..1] + k[1..].ToLowerInvariant() : k; // "Tab", "Enter", "R"
    }

    /// <summary>Where popups fly to and where the combo number shatters (HUD-local base px).</summary>
    public static Vector2 ChipsAnchor => ChipsBox.GetCenter();
    public static Vector2 MultAnchor => MultBox.GetCenter();
    public static Vector2 ComboAnchor => new(300, 92);
    public static Vector2 GoldAnchor => new(40, 272);
    public static Vector2 TargetAnchor => new(100, 68);   // centre of the target box (ARTSTYLE §6: 12, 48, 176, 40)

    /// <summary>Centre of heart <paramref name="index"/> in the left column (24 px icons on a 26 px pitch at y 236).</summary>
    public static Vector2 HeartAnchor(int index) => new(12 + index * 26 + 11, 246);

    /// <summary>Raised once when the board score first reaches the target (the gold flash starts too).</summary>
    public event System.Action<double>? TargetReached;

    /// <summary>False while the cash-out/shop screens cover the board.</summary>
    public bool ShowEndOverlay { get; set; } = true;

    public string SeedText => _seedText;
    /// <summary>"SPEED KIT - RED STAKE" (smoke test).</summary>
    public string SetupText => _setupText;
    private string _setupText = "";
    private bool _gentle;

    private double Scaled(double ms) => ms / _settings.AnimationSpeed;

    public void OnComboChanged(double now) => _comboAt = now;
    public void OnTierReached(double now) => _tierAt = now;

    public void OnHeartsChanged(int hearts, double now)
    {
        _heartLostIndex = hearts; // the heart at this index just broke
        _heartAt = now;
    }

    public void OnNewBoard(ulong seed)
    {
        _seedText = "SEED " + seed.ToString("X16", CultureInfo.InvariantCulture);
        // M7: the run's kit and stake (and the Gentle leaf) sit above the seed.
        var run = _session?.Run;
        _setupText = run is { IsActive: true } ? run.Kit.Name.ToUpperInvariant() + " - " + run.Stake.Name.ToUpperInvariant() + " STAKE" +
                                                 (run.Seeded ? " - UNSCORED" : "") : "";
        _gentle = run is { IsActive: true, Gentle: true };
        _chipsText = "0";
        _multText = "0";
        _lastScoreText = "";
        _ledgerRowCount = 0;
        _tierAt = _comboAt = _heartAt = _scoreAt = _targetAt = double.NegativeInfinity;
        _heartLostIndex = -1;
        _wasReached = false;
        _scoreFrom = _scoreTo = 0;
        _combo = _maxCombo = -1;
        _minesLeft = int.MinValue;
        _total = _boardScore = BigScore.Zero;
        _totalText = _boardText = "";
        _gold = int.MinValue;
        _target = -1;
        _ante = _boardInAnte = -1;
        Refresh(_now, force: true);
    }

    /// <summary>Read the ledger now: it is overwritten by the next scoring action.</summary>
    public void OnActionScored(Ledger ledger, BigScore score)
    {
        var d = _session!.Tuning.Display;
        _chipsText = Num(ledger.Chips);
        _multText = Num(ledger.Mult);
        _lastScoreText = "+" + score.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals);

        var entries = ledger.Entries;
        int n = 0;
        for (int i = 0; i < entries.Length && n < MaxLedgerRows - 1; i++)
        {
            var e = entries[i];
            string op = e.Op.Kind switch
            {
                OpKind.AddChips => "+" + Num(e.Op.Value) + " chips",
                OpKind.AddMult => "+" + Num(e.Op.Value) + " mult",
                _ => "x" + Num(e.Op.Value) + " mult",
            };
            _ledgerRows[n++] = e.Op.Source + "   " + op + "   -> " + Num(e.ChipsAfter) + " x " + Num(e.MultAfter);
        }
        _ledgerRows[n++] = "= " + Num(ledger.Chips) + " x " + Num(ledger.Mult) + " = " +
                           score.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals);
        _ledgerRowCount = n;
    }

    public void Refresh(double now, bool force = false)
    {
        _now = now;
        if (_session is null) return;
        var d = _session.Tuning.Display;
        var run = _session.Run;
        bool field = _session.IsField;
        if (field != _fieldMode) force = true;
        _fieldMode = field;
        if (field)
        {
            if (_session.FieldDistance != _distance)
            {
                _distance = _session.FieldDistance;
                _distanceText = _distance.ToString(CultureInfo.InvariantCulture) + " TILES";
            }
            if (_session.Field.ChunksGenerated != _chunks)
            {
                _chunks = _session.Field.ChunksGenerated;
                _chunksText = "CHUNKS " + _chunks.ToString(CultureInfo.InvariantCulture);
            }
        }
        if (force || run.Ante != _ante || run.BoardInAnte != _boardInAnte)
        {
            _ante = run.Ante;
            _boardInAnte = run.BoardInAnte;
            _endless = !field && run.IsActive && _ante > _session.Tuning.Run.WinAnte;
            _headerText = !run.IsActive ? "FREE BOARD"
                : "ANTE " + _ante.ToString(CultureInfo.InvariantCulture) + " \u00B7 " + KindName(run.Kind); // ARTSTYLE §6 "ANTE 3 · BIG"
            // M6: hex boards say so in the header (ARTSTYLE §6 "ANTE 3 · BIG"); the board itself shows the shape.
            if (_session.HasBoard && _session.BoardShape == Core.Grid.GridShape.Hex) _headerText += " HEX";
            if (field) _headerText = "ENDLESS FIELD";
            var boss = !field && run.IsActive && run.Kind == BoardKind.Boss ? run.Boss : null;
            _bossName = boss?.Name.ToUpperInvariant() ?? "";
            _bossText = boss?.Text ?? "";
        }
        if (force || _session.TotalScore != _total || _totalText.Length == 0)
        {
            _total = _session.TotalScore;
            _totalText = "RUN TOTAL " + _total.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals);
        }
        if (force || _session.BoardScore != _boardScore || _boardText.Length == 0)
        {
            bool counting = !force && _boardText.Length > 0;
            _boardScore = _session.BoardScore;
            _boardText = _boardScore.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals);
            double to = _boardScore.ToDouble();
            // ARTSTYLE §9: count up from what is shown now to the new total (a finite double; giant scores just jump).
            _scoreFrom = counting && double.IsFinite(to) ? ShownScore() : to;
            _scoreTo = to;
            _scoreAt = counting ? now : double.NegativeInfinity;
        }
        TickCount(now, d);
        bool reachedNow = _session.HasBoard && !field && _session.Target > 0 && _session.TargetReached;
        if (reachedNow && !_wasReached && !force)
        {
            _targetAt = now;
            TargetReached?.Invoke(now);
        }
        _wasReached = reachedNow;
        if (_session.Gold != _gold)
        {
            _gold = _session.Gold;
            _goldText = "$" + _gold.ToString(CultureInfo.InvariantCulture);
        }
        if (_session.Target != _target)
        {
            _target = _session.Target;
            // GAMELOGIC §5.1: the target is exact; only the label rounds (display.targetSignificantFigures).
            _targetText = _target <= 0 ? "FREE"
                : BigScore.FromFloor(AnteRules.DisplayTarget(_target, d.TargetSignificantFigures))
                    .ToDisplayString(d.ScientificThreshold, d.ScientificDecimals);
        }
        if (!_session.HasBoard)
        {
            QueueRedraw(); // shop loaded from a save: run column only
            return;
        }
        RefreshEvent();
        int tenths = (int)System.Math.Ceiling(_session.FreezeRemainingMs / 100);
        if (tenths != _freezeTenths)
        {
            _freezeTenths = tenths;
            _freezeText = "FROZEN " + (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + "s";
        }
        if (_session.ComboCount != _combo)
        {
            _combo = _session.ComboCount;
            _comboText = ComboString(_combo);
        }
        if (_session.MaxComboThisBoard != _maxCombo)
        {
            _maxCombo = _session.MaxComboThisBoard;
            _maxComboText = "MAX COMBO " + ComboString(_maxCombo);
        }
        var board = _session.Board;
        int minesLeft = board.IsGenerated ? board.MinesTotal - board.FlagCount - DefusedCount() : -1;
        if (minesLeft != _minesLeft)
        {
            _minesLeft = minesLeft;
            _minesText = minesLeft < 0 ? "MINES ?" : "MINES " + minesLeft.ToString(CultureInfo.InvariantCulture);
        }
        QueueRedraw();
    }

    private void RefreshEvent()
    {
        var ev = _session!.ActiveEvent;
        if (_eventDirty || !ReferenceEquals(ev, _event))
        {
            _event = ev;
            _eventDirty = false;
            _eventName = ev?.Name.ToUpperInvariant() ?? "";
            _eventText = ev?.Text ?? "";
            _eventStatusKey = int.MinValue;
        }
        if (ev is null) { _eventStatus = ""; return; }
        // A short live line per event; the string is rebuilt only when the shown number changes.
        int key;
        string status;
        double due = _session.EventNextDueMs;
        switch (ev.Id)
        {
            case Core.Events.EventDef.SandstormId:
            case Core.Events.EventDef.AftershockId:
                if (double.IsPositiveInfinity(due)) { key = -1; status = "starts at the first dig"; break; }
                // Sandstorm: the next due time is the wind warning, then the gust itself.
                key = (int)System.Math.Max(0, System.Math.Ceiling((due - _session.NowMs) / 1000));
                status = (ev.Id == Core.Events.EventDef.SandstormId ? "next wind in " : "next shift in ") + key.ToString(CultureInfo.InvariantCulture) + "s";
                break;
            case Core.Events.EventDef.FloodId:
                key = _session.FloodActionsUntilRise * 100 + _session.FloodLevel;
                status = "rises in " + _session.FloodActionsUntilRise.ToString(CultureInfo.InvariantCulture) + " actions";
                break;
            default:
                key = 0;
                status = "";
                break;
        }
        if (key != _eventStatusKey)
        {
            _eventStatusKey = key;
            _eventStatus = status;
        }
    }

    private int DefusedCount()
    {
        // Defused mines count as known (GAMELOGIC §5.4). Only recounted when the board changed.
        var board = _session!.Board;
        if (board.Version == _defusedVersion) return _defused;
        int k = 0;
        var flags = board.Flags;
        for (int i = 0; i < flags.Length; i++)
            if ((flags[i] & CellFlags.Defused) != 0) k++;
        _defusedVersion = board.Version;
        _defused = k;
        return k;
    }

    private int _defusedVersion = -1, _defused;

    private static string KindName(BoardKind k) => k switch
    {
        BoardKind.Small => "SMALL",
        BoardKind.Big => "BIG",
        _ => "BOSS",
    };

    private string ComboString(int combo)
    {
        if ((uint)combo >= ComboStringCache) return "x" + combo.ToString(CultureInfo.InvariantCulture);
        return _comboStrings[combo] ??= "x" + combo.ToString(CultureInfo.InvariantCulture);
    }

    private static string Num(double v) => v.ToString("#,0.##", CultureInfo.InvariantCulture);

    private double CountK => (_now - _scoreAt) / Scaled(ScoreTickMs);

    private double ShownScore()
    {
        double k = CountK;
        return k >= 1 || k < 0 ? _scoreTo : _scoreFrom + (_scoreTo - _scoreFrom) * k;
    }

    /// <summary>During the count-up: rebuild the shown number when it changes and tick at most every 40 ms.</summary>
    private void TickCount(double now, Core.Content.Dto.DisplayTuning d)
    {
        double k = (now - _scoreAt) / Scaled(ScoreTickMs);
        if (k < 0 || k >= 1)
        {
            _countText = _boardText;
            return;
        }
        string t = BigScore.FromFloor(ShownScore()).ToDisplayString(d.ScientificThreshold, d.ScientificDecimals);
        if (t != _countText)
        {
            _countText = t;
            if (now - _lastClickAt >= ScoreClickMs || now < _lastClickAt) // the game clock restarts with a new run or field
            {
                _lastClickAt = now;
                ScoreTicked?.Invoke();
            }
        }
    }

    /// <summary>The largest of <paramref name="heights"/> at which <paramref name="text"/> fits <paramref name="width"/>.</summary>
    private static int Fit(string text, float width, int[] heights)
    {
        for (int i = 0; i < heights.Length; i++)
            if (Numerals.Measure(text, heights[i]) <= width) return heights[i];
        return heights[^1];
    }

    public override void _Draw()
    {
        if (_session is null) return;
        var s = _session;
        bool boss = _bossName.Length > 0;

        // ---- Left column ----
        DrawPanel(new Rect2(0, 0, 200, 540));
        // A long header ("ANTE 8 · BOSS HEX") drops to the body cut rather than leave the 200 px column.
        int headerSize = PixelFont.Measure(_headerText, 2) <= HeaderMaxPx ? LabelFont : SmallFont;
        Text(new Vector2(12, 30), _headerText, headerSize, boss ? Palette.Violet : Palette.Ivory);
        if (_endless) Text(new Vector2(140, 14), "ENDLESS", SmallFont, Palette.Violet);

        DrawPanel(TotalBox);
        bool reached = s.HasBoard && (s.TargetReached || s.Target <= 0);
        double tk = (_now - _targetAt) / Scaled(TargetFlashMs);
        if (tk >= 0 && tk < 1)
        {
            // ARTSTYLE §9 target reached: the box flashes Gold (Flashing off: a steady Gold border instead).
            if (_settings.Flashing)
                UiArt.Style(new Color(Palette.Gold, 0.55f * (float)(1 - tk) * (((int)(tk * 6) & 1) == 0 ? 1 : 0.4f)), Palette.Gold, UiArt.PanelRadius, 2)
                    .Draw(GetCanvasItem(), TotalBox);
            else
                UiArt.Style(new Color(0, 0, 0, 0), Palette.Gold, UiArt.PanelRadius, 2).Draw(GetCanvasItem(), TotalBox);
        }
        if (_fieldMode)
        {
            Text(TotalBox.Position + new Vector2(8, 14), "DISTANCE", SmallFont, Palette.Ash);
            Text(TotalBox.Position + new Vector2(8, 30), _distanceText, LabelFont, Palette.Ivory);
        }
        else
        {
            Text(TotalBox.Position + new Vector2(8, 14), "TARGET", SmallFont, Palette.Ash);
            Text(TotalBox.Position + new Vector2(8, 30), _targetText, LabelFont, reached ? Palette.Gold : Palette.Ivory);
        }
        if (!_fieldMode && s.HasBoard && s.Target > 0)
        {
            // Progress toward the target: fills Gold once reached.
            var bar = new Rect2(TotalBox.Position.X + 8, TotalBox.Position.Y + 33, TotalBox.Size.X - 16, 3);
            float ratio = Mathf.Clamp((float)(s.BoardScore.ToDouble() / s.Target), 0, 1);
            DrawRect(bar, Palette.StoneDark);
            DrawRect(new Rect2(bar.Position, new Vector2(Mathf.Floor(bar.Size.X * ratio), bar.Size.Y)),
                reached ? Palette.Gold : Palette.Chip);
        }

        DrawPanel(BoardScoreBox);
        Text(BoardScoreBox.Position + new Vector2(8, 14), _fieldMode ? "SCORE" : "BOARD SCORE", SmallFont, Palette.Ash);
        {
            // ARTSTYLE §9 board score tick: counts up to the new total, wobbling ±2 px (reduce motion: no wobble).
            double ck = CountK;
            float wobble = ck >= 0 && ck < 1 && !_settings.ReduceMotion
                ? Mathf.Round(ScoreWobblePx * Mathf.Sin((float)ck * Mathf.Pi * 4) * (float)(1 - ck)) : 0;
            string shown = _countText.Length > 0 ? _countText : _boardText;
            int h = Fit(shown, BoardScoreBox.Size.X - 16, ScoreDigitFits);
            Numerals.Draw(this, shown, BoardScoreBox.Position + new Vector2(8, 48 - h + wobble), h, Palette.Ivory);
        }

        // ARTSTYLE §7 Chips × Mult boxes: the most prominent element after the board.
        UiArt.DrawBox(this, ChipsBox, Palette.Chip, Palette.ChipDark);
        UiArt.DrawBox(this, MultBox, Palette.Mult, Palette.MultDark);
        Numerals.DrawCentered(this, _chipsText, ChipsBox, Fit(_chipsText, ChipsBox.Size.X - 8, BoxDigitFits), Palette.Ivory);
        Numerals.DrawCentered(this, _multText, MultBox, Fit(_multText, MultBox.Size.X - 8, BoxDigitFits), Palette.Ivory);
        Numerals.DrawCentered(this, "\u00D7", new Rect2(92, 164, 16, 52), 13, Palette.Ivory);
        Text(new Vector2(12, 228), _lastScoreText, SmallFont, Palette.Ash);

        // Hearts (12, 232 in ARTSTYLE; shifted 8 px for the last-score line).
        int hearts = s.Hearts, maxHearts = System.Math.Max(hearts, s.Tuning.Hearts.StartingHearts); // Spare Heart can go above
        double hk = (_now - _heartAt) / Scaled(HeartBreakMs);
        var full = IconArt.Get("heart", 2)!;
        var empty = IconArt.Get("heart_empty", 2)!;
        for (int i = 0; i < maxHearts; i++)
        {
            var tex = i < hearts ? full : empty;
            float dy = 0;
            if (i == _heartLostIndex && hk >= 0 && hk < 1)
            {
                // Breaking heart: blinks between full and empty and drops 2 px (whole pixels only).
                tex = ((int)(hk * 6) & 1) == 0 ? full : empty;
                dy = _settings.ReduceMotion ? 0 : Mathf.Floor(2 * (float)hk + 0.5f);
            }
            DrawTexture(tex, new Vector2(12 + i * 26, 236 + dy));
        }

        // ARTSTYLE §6 gold (12, 260): Gold is always money.
        DrawTexture(IconArt.Get("coin", 2)!, new Vector2(12, 260));
        Numerals.Draw(this, _goldText, new Vector2(40, 262), GoldDigitPx, Palette.Gold);
        Text(new Vector2(12, 304), _totalText, SmallFont, Palette.Ash);

        Text(new Vector2(12, 410), _hintMouse, SmallFont, Palette.Ash);
        Text(new Vector2(12, 424), _hintConsumables, SmallFont, Palette.Ash);
        if (_fieldMode)
        {
            Text(new Vector2(12, 438), "WASD / arrows / MMB drag: scroll", SmallFont, Palette.Ash);
            Text(new Vector2(12, 452), _hintFieldKeys, SmallFont, Palette.Ash);
            Text(new Vector2(12, 466), "Esc: pause   F11: fullscreen", SmallFont, Palette.Ash);
            Text(new Vector2(12, 480), "END FIELD: submit your score", SmallFont, Palette.Ash);
        }
        else
        {
            Text(new Vector2(12, 438), "drag items to reorder", SmallFont, Palette.Ash);
            Text(new Vector2(12, 452), _hintRunKeys, SmallFont, Palette.Ash);
            Text(new Vector2(12, 466), "Esc: pause   F11: fullscreen", SmallFont, Palette.Ash);
            Text(new Vector2(12, 480), _hintCashOut, SmallFont, Palette.Ash);
        }
        int setupX = 12;
        if (_gentle)
        {
            DrawLeaf(new Vector2(12, 495));
            setupX = 26;
        }
        Text(new Vector2(setupX, 504), _setupText, SmallFont, _gentle ? Palette.Mint : Palette.Ivory);
        Text(new Vector2(12, 518), _seedText, SmallFont, Palette.Ash);
        if (!s.HasBoard) return;

        // ---- Combo bar ----
        int tier = s.ComboTierIndex;
        Color tierColor = Palette.Tier(tier);
        bool frozen = s.FreezeRemainingMs > 0 && s.IsBoardActive;
        DrawRect(ComboBar, Palette.Panel);
        if (s.ComboCount > 0 && s.ComboWindowMs > 0)
        {
            float ratio = Mathf.Clamp((float)(s.ComboRemainingMs / s.ComboWindowMs), 0, 1);
            bool danger = s.ComboRemainingMs <= BarDangerMs;
            // ARTSTYLE §9: drains smoothly; turns Mult red and pulses (red / dark red) in the last 1 s.
            Color fill = frozen ? Palette.Ivory
                : danger ? ((int)(s.ComboRemainingMs / BarPulseMs) & 1) == 0 ? Palette.Mult : Palette.MultDark
                : tierColor;
            float fillW = Mathf.Floor(ComboBar.Size.X * ratio);
            DrawRect(new Rect2(ComboBar.Position, new Vector2(fillW, ComboBar.Size.Y)), fill);
            if (tier >= FireFromTier && !frozen && !_settings.ReduceMotion && s.IsBoardActive)
            {
                // The fire dies down over the last second of the window, with the bar's red pulse.
                float heat = Mathf.Clamp((float)(s.ComboRemainingMs / BarDangerMs), 0.25f, 1);
                DrawComboFire(fillW, danger ? Palette.Mult : tierColor, FireMaxPx[Mathf.Min(tier, FireMaxPx.Length - 1)] * heat);
            }
        }
        if (PreviewFireTier >= FireFromTier) // SmokeTest fx_preview only
            DrawComboFire(Mathf.Floor(ComboBar.Size.X * 0.8f), Palette.Tier(PreviewFireTier), FireMaxPx[Mathf.Min(PreviewFireTier, FireMaxPx.Length - 1)]);
        double fk = (_now - _tierAt) / Scaled(TierFlashMs);
        if (_settings.Flashing && fk >= 0 && fk < 1) DrawRect(ComboBar, new Color(tierColor, 0.7f * (float)(1 - fk))); // tier-up flash
        DrawRect(ComboBar, frozen ? Palette.Ivory : Palette.PanelEdge, filled: false, width: 2);
        if (frozen) TextCentered(ComboBar, _freezeText, SmallFont + 2, Palette.Panel);
        float comboBase = ComboBar.Position.Y + 22;
        Text(new Vector2(212, comboBase), "COMBO", LabelFont, Palette.Ash);
        float comboX = 212 + PixelFont.Label.GetStringSize("COMBO", HorizontalAlignment.Left, -1, LabelFont).X + 8;
        {
            // ARTSTYLE §9 combo +1: pops 1.2x -> 1.0 and tilts +-3 deg using pre-drawn numeral frames (reduce motion: none).
            double pk = (_now - _comboAt) / Scaled(ComboPopMs);
            int frame = !_settings.ReduceMotion && pk >= 0 && pk < 1 ? (int)(pk * PopHeights.Length) : -1;
            int h = frame >= 0 ? PopHeights[frame] : ComboDigitPx;
            int tilt = frame >= 0 ? PopTilts[frame] : 0;
            float grow = h - ComboDigitPx;
            Numerals.Draw(this, _comboText, new Vector2(comboX - Mathf.Floor(grow / 2), ComboBar.Position.Y + 4 - Mathf.Floor(grow / 2)), h,
                s.ComboCount > 0 ? Palette.Ivory : Palette.Ash, tilt);
        }
        string tierName = s.ComboRules.Tier(tier).Name;
        if (tierName.Length > 0)
        {
            // Tier up: the word slams in from above with a 2 px overshoot (reduce motion: fades in).
            float k = (float)((_now - _tierAt) / Scaled(TierSlamMs));
            float dy = 0, alpha = 1;
            if (k >= 0 && k < 1)
            {
                if (_settings.ReduceMotion) alpha = Mathf.Min(1, k * 3);
                else if (k < 0.3f) dy = -Mathf.Floor(TierSlamPx * (1 - k / 0.3f));
                else if (k < 0.45f) dy = 2;
            }
            Text(new Vector2(Mathf.Max(comboX + Numerals.Measure(_comboText, ComboDigitPx) + 12, 350), comboBase + dy), tierName, LabelFont + 2, new Color(tierColor, alpha));
        }

        // ---- Right column ----
        DrawPanel(InfoCard);
        if (_fieldMode)
        {
            // The minimap (MinimapView, a child control) sits in this card instead of the event card.
            Text(InfoCard.Position + new Vector2(10, 22), "MAP", LabelFont, Palette.Ivory);
            Text(InfoCard.Position + new Vector2(10, 188), _chunksText, SmallFont, Palette.Ash);
            if (s.CachesFound > 0)
                Text(InfoCard.Position + new Vector2(100, 188), "CACHES " + s.CachesFound.ToString(CultureInfo.InvariantCulture), SmallFont, Palette.Gold);
            DrawPanel(MaxComboBox);
            Text(MaxComboBox.Position + new Vector2(10, 26), _maxComboText, LabelFont, Palette.Ivory);
            if (ShowLedger) DrawLedger();
            if (!s.IsBoardActive && ShowEndOverlay) DrawEndOverlay();
            return;
        }
        Text(InfoCard.Position + new Vector2(10, 24), _minesText, LabelFont, Palette.Ivory);
        if (boss)
        {
            // Placeholder boss presentation (ARTSTYLE §3: Purple = boss): name, rule text, violet frames.
            DrawRect(InfoCard, Palette.Violet, filled: false, width: 2);
            DrawRect(BoardArea.Grow(2), Palette.Violet, filled: false, width: 2);
            Text(InfoCard.Position + new Vector2(10, 56), _bossName, LabelFont, Palette.Violet);
            DrawMultilineString(_font, InfoCard.Position + new Vector2(10, 78), _bossText, HorizontalAlignment.Left,
                InfoCard.Size.X - 20, SmallFont + 1, -1, Palette.Ivory);
        }
        if (_eventName.Length > 0)
        {
            // Event card: below the boss rule (a boss event repeats its name here with the live status).
            float y = InfoCard.Position.Y + (boss ? 132 : 56);
            Text(new Vector2(InfoCard.Position.X + 10, y), _eventName, LabelFont, EventColor(_event));
            if (_eventStatus.Length > 0) Text(new Vector2(InfoCard.Position.X + 10, y + 18), _eventStatus, SmallFont + 1, Palette.Ash);
            if (!boss)
                DrawMultilineString(_font, new Vector2(InfoCard.Position.X + 10, y + 38), _eventText, HorizontalAlignment.Left,
                    InfoCard.Size.X - 20, SmallFont + 1, -1, Palette.Ivory);
        }
        DrawPanel(MaxComboBox);
        Text(MaxComboBox.Position + new Vector2(10, 26), _maxComboText, LabelFont, Palette.Ivory);
        DrawBanner();

        if (ShowLedger) DrawLedger();
        if (!s.IsBoardActive && ShowEndOverlay) DrawEndOverlay();
    }

    private void DrawLedger()
    {
        float h = 40 + _ledgerRowCount * 16;
        var r = new Rect2(BoardArea.Position.X + 20, BoardArea.Position.Y + 20, BoardArea.Size.X - 40, h);
        UiArt.DrawPanel(this, r, new Color(Palette.Panel, 0.95f), Palette.PanelEdge);
        Text(r.Position + new Vector2(12, 22), _ledgerRowCount == 0 ? "LEDGER (no action yet)" : "LEDGER - last action",
            LabelFont, Palette.Ivory);
        for (int i = 0; i < _ledgerRowCount; i++)
        {
            Color c = i == _ledgerRowCount - 1 ? Palette.Gold : Palette.Ivory;
            Text(r.Position + new Vector2(12, 42 + i * 16), _ledgerRows[i], SmallFont + 2, c);
        }
    }

    private void DrawEndOverlay()
    {
        var s = _session!;
        bool good = s.CanCashOut || (_fieldMode && s.EndReason == BoardEndReason.Retired);
        string title = _fieldMode ? (s.EndReason == BoardEndReason.Retired ? "FIELD OVER" : "OUT OF HEARTS") : s.EndReason switch
        {
            BoardEndReason.FullClear when good => "FULL CLEAR!",
            BoardEndReason.FullClear when s.Run.IsActive => "TARGET MISSED",
            BoardEndReason.FullClear => "FULL CLEAR!",
            BoardEndReason.CashOut => "CASHED OUT",
            _ => "OUT OF HEARTS",
        };
        string hint = _fieldMode ? _endHintField : good ? _endHintGood : _endHintBad;
        var r = new Rect2(BoardArea.Position.X + 100, BoardArea.Position.Y + 150, BoardArea.Size.X - 200, 100);
        UiArt.DrawPanel(this, r, new Color(Palette.Panel, 0.95f), good ? Palette.Mint : Palette.Mult);
        TextCentered(new Rect2(r.Position, new Vector2(r.Size.X, 56)), title, BigFont, good ? Palette.Mint : Palette.Mult);
        TextCentered(new Rect2(r.Position + new Vector2(0, 52), new Vector2(r.Size.X, 40)), hint, SmallFont + 2, Palette.Ivory);
    }

    /// <summary>Buff Gold, debuff Mult red, mixed Violet (ARTSTYLE §3 colour = meaning).</summary>
    private static Color EventColor(Core.Events.EventDef? e) => e?.Type switch
    {
        Core.Events.EventType.Buff => Palette.Gold,
        Core.Events.EventType.Mixed => Palette.Violet,
        _ => Palette.Mult,
    };

    /// <summary>GAMELOGIC §10.1.4: the event card shows when the board starts. Visual only: input is never blocked.</summary>
    private void DrawBanner()
    {
        if (_eventName.Length == 0) return;
        double k = _now - _bannerAt, total = Scaled(BannerMs);
        if (k < 0 || k >= total) return;
        float alpha = (float)System.Math.Min(1, (total - k) / Scaled(BannerFadeMs));
        var r = new Rect2(BoardArea.Position.X + 60, BoardArea.Position.Y + 150, BoardArea.Size.X - 120, 96);
        UiArt.DrawPanel(this, r, new Color(Palette.Panel, 0.92f * alpha), new Color(EventColor(_event), alpha), shadow: alpha >= 1);
        TextCentered(new Rect2(r.Position, new Vector2(r.Size.X, 44)), _eventName, BigFont - 8, new Color(EventColor(_event), alpha));
        DrawMultilineString(_font, r.Position + new Vector2(14, 62), _eventText, HorizontalAlignment.Center, r.Size.X - 28,
            SmallFont + 1, -1, new Color(Palette.Ivory, alpha));
    }

    private void DrawPanel(Rect2 r) => UiArt.DrawPanel(this, r);

    /// <summary>The Gentle leaf (same pixels as <see cref="LeafIcon"/>).</summary>
    private static readonly int[] LeafX = { 6, 4, 3, 2, 2, 1, 1, 2, 1, 0 }, LeafW = { 3, 5, 6, 6, 5, 5, 4, 2, 1, 1 };

    private void DrawLeaf(Vector2 at)
    {
        for (int y = 0; y < LeafX.Length; y++) DrawRect(new Rect2(at.X + LeafX[y], at.Y + y, LeafW[y], 1), Palette.Mint);
    }

    /// <summary>
    /// Combo bar fire: 2 px flame columns along the top of the filled bar whose heights flicker on a coarse hash
    /// (whole pixels, ~14 fps), an Ivory core in each, and embers that drift up and fade. Deterministic from the
    /// game clock, so it allocates nothing and freezes with the pause like the other HUD animation.
    /// </summary>
    private void DrawComboFire(float fillW, Color color, float maxPx)
    {
        if (fillW < FireColumnPx * 2 || maxPx < 1) return;
        float top = ComboBar.Position.Y, left = ComboBar.Position.X;
        int frame = (int)(_now / FireFrameMs);
        int columns = (int)(fillW / FireColumnPx);
        for (int c = 0; c < columns; c++)
        {
            // Pointed tongues: columns grouped in fives peak in the middle of each group, each group's height
            // flickers on its own hash, plus per-column jitter; tall near the bar's leading edge.
            int g = (c + (frame / 3) % 5) / 5;       // the groups drift a column now and then
            float within = 1 - Mathf.Abs(((c + (frame / 3) % 5) % 5) - 2) / 2.5f;
            float tongue = within * (0.4f + 0.6f * Hash01(g, frame / 2 + 3));
            float n = 0.18f + 0.22f * Hash01(c, frame) + 0.6f * tongue;
            float edge = Mathf.Min(1, 0.55f + 0.45f * c / Mathf.Max(1, columns - 1));
            int h = (int)Mathf.Round(maxPx * n * edge);
            if (h <= 0) continue;
            float x = left + c * FireColumnPx;
            DrawRect(new Rect2(x, top - h, FireColumnPx, h), color);
            int core = h / 3;
            if (core > 0) DrawRect(new Rect2(x, top - core, FireColumnPx, core), Palette.Ivory);
            if (h >= 3) DrawRect(new Rect2(x, top - h - 1, FireColumnPx / 2, 1), new Color(color, 0.5f)); // a flickering tip
        }
        for (int e = 0; e < EmberCount; e++)
        {
            double phase = (_now / EmberCycleMs + e * 0.37) % 1.0;
            int cycle = (int)(_now / EmberCycleMs + e * 0.37);
            float x = left + Mathf.Floor(Hash01(e, cycle) * fillW);
            float y = top - maxPx - Mathf.Floor((float)phase * EmberRisePx);
            DrawRect(new Rect2(x, y, 1, 1), new Color(e % 3 == 0 ? Palette.Ivory : color, 1 - (float)phase));
        }
    }

    /// <summary>Cheap integer hash → [0, 1) for the fire (presentation only).</summary>
    private static float Hash01(int a, int b)
    {
        uint h = (uint)a * 0x8DA6B343u ^ (uint)b * 0xD8163841u;
        h ^= h >> 13;
        h *= 0x85EBCA6Bu;
        h ^= h >> 16;
        return (h & 0xFFFF) / 65536f;
    }

    private void Text(Vector2 baseline, string text, int size, Color color) =>
        DrawString(PixelFont.For(size), baseline, text, HorizontalAlignment.Left, -1, size, color);

    private void TextCentered(Rect2 box, string text, int size, Color color)
    {
        var font = PixelFont.For(size);
        float baseline = Mathf.Floor((box.Size.Y + font.GetAscent(size) - font.GetDescent(size)) / 2);
        DrawString(font, new Vector2(box.Position.X, box.Position.Y + baseline), text, HorizontalAlignment.Center,
            box.Size.X, size, color);
    }
}
