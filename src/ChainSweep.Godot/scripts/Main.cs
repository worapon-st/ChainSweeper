using System;
using System.Globalization;
using ChainSweep.Core;
using System.Collections.Generic;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Meta;
using ChainSweep.Core.Run;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Root: owns the <see cref="BoardSession"/>, the screens (home, pause, settings, cash out, shop), audio and FX.
/// Turns input into commands and forwards the returned events to the views, audio and FX. Presentation never
/// mutates state (CLAUDE.md hard rule 7): it only calls the session's command and shop methods.
/// <para>
/// Time (ARCHITECTURE §6): the timestamp is read when the event arrives in <c>_Input</c> and sent as
/// <c>tMs = NowMs + ms since the last Tick</c>; <c>_Process</c> then Ticks the measured frame delta. Both use the
/// same clock and the same 100 ms hitch clamp, so command timestamps never run ahead of game time. Outside
/// play (home, pause, settings, cash out, shop) the session gets Tick(0): the combo timer and cooldowns freeze
/// (GAMELOGIC §3, §7).
/// </para>
/// <para>
/// Flow (M4, GAMELOGIC §5): Ante n Small → Big → Boss. Reach the target → CASH OUT (button / Enter, any time) or
/// Full Clear → Cash Out tally → CONTINUE → Shop → NEXT → next board. Out of hearts, or a Full Clear below the
/// target → run over screen. Beating the Ante-8 boss → win screen → Endless or end the run.
/// </para>
/// <para>
/// Saves (ARCHITECTURE §14, <see cref="SaveStore"/>): after each cash out, after every shop action, at the start of
/// each board, on pause → Home and on window close. Deleted when the run ends or a new run starts.
/// </para>
/// <para>
/// Meta (M7, <see cref="ProfileRules"/>, <see cref="ProfileStore"/>): PLAY opens Run Setup (kit, stake, seed, Gentle
/// offer). The profile is updated at board start, after shop actions, after each cash out and once at run end (lost,
/// END RUN after the win, or abandoned when a new run replaces an unfinished one), and written after each update.
/// </para>
/// <para>
/// Endless Field (M8, GAMELOGIC §13): ENDLESS FIELD starts one infinite board drawn by <see cref="FieldView"/> (scroll
/// with WASD / arrows / middle-drag) with the <see cref="MinimapView"/> in the right column and cache offers in
/// <see cref="CacheOfferPanel"/>. END FIELD (or the last heart) ends it; the submission goes through the
/// <see cref="ILeaderboardClient"/> (local file, Core <c>ReplayValidator</c>) and the <see cref="FieldEndScreen"/> shows
/// the verdict. A field has its own save (<see cref="SaveStore.FieldPath"/>) and is not part of the profile history.
/// </para>
/// </summary>
public sealed partial class Main : Node2D
{
    private const double MaxTickMs = 100;        // ARCHITECTURE §6: clamp after a hitch
    private const double EndClickGuardMs = 400;  // UX: a fast click streak can't skip the end-of-board overlay
    private const double ShakeMs = 300;          // ARTSTYLE §9 mine dig: shake max 3 base px, 300 ms
    private const int ShakePx = 3;
    private const int AftershockShakePx = 1;     // ARTSTYLE §9 Aftershock: small 1 px shake
    private const string SmokeArg = "--smoke";
    private const string SmokeSavePath = "user://smoke_save.json";
    private const string SmokeProfilePath = "user://smoke_profile.json";
    private const string SmokeFieldSavePath = "user://smoke_field_save.json";
    private const string LeaderboardPath = "user://leaderboard.json";
    private const string SmokeLeaderboardPath = "user://smoke_leaderboard.json";
    private const string SmokeSettingsPath = "user://smoke_settings.cfg";
    private const double CashOutBounceMs = 500;  // ARTSTYLE §9 target reached: the Cash Out button bounces
    private const int CashOutBouncePx = 4;
    private const string LeaderboardPlayer = "PLAYER"; // no accounts yet: a local board needs no name
    private const float ScrollPxPerSecond = 600;       // WASD / arrows (presentation only)
    private const ulong SmokeRngSeed = 1;
    private static readonly Vector2 BaseSize = new(WindowFit.BaseWidth, WindowFit.BaseHeight);
    private static readonly Rect2 BoardArea = new(200, 112, 560, 416); // ARTSTYLE §6

    private static readonly Rect2 CashOutButtonRect = new(772, 452, 176, 64); // ARTSTYLE §6 right column, bottom

    internal enum Screen { Home, Playing, Paused, Settings, CashOut, Shop, RunEnd, Setup, Collection, History, FieldEnd, Leaderboard }

    private BoardSession _session = null!;
    private GameSettings _settings = null!;
    private BoardView _board = null!;
    private HudView _hud = null!;
    private ItemBarView _items = null!;
    private ConsumableBarView _consumables = null!;
    private FxPool _fx = null!;
    internal FxPool Fx => _fx;                                         // SmokeTest FX preview
    internal Rect2 BoardRect => new(_board.Position, _board.PixelSize); // SmokeTest FX preview
    private int _fxHearts = -1;
    private readonly RandomNumberGenerator _shakeRng = new(); // not GD.Rand*: that one makes the run seeds // hearts as of the last HeartsChanged, for HeartFx (-1 = not known yet)
    private AudioDirector _audio = null!;
    private Backdrop _backdrop = null!;
    private int _cursorScale;
    private HomeScreen _home = null!;
    private PauseMenu _pause = null!;
    private SettingsScreen _settingsScreen = null!;
    private CashOutScreen _cashOut = null!;
    private ShopScreen _shop = null!;
    private RunEndScreen _runEnd = null!;
    private Button _cashOutButton = null!;
    private RunSetupScreen _setup = null!;
    private CollectionScreen _collection = null!;
    private HistoryScreen _history = null!;
    // M8 Endless Field
    private FieldView _fieldView = null!;
    private MinimapView _minimap = null!;
    private CacheOfferPanel _cachePanel = null!;
    private FieldEndScreen _fieldEnd = null!;
    private LeaderboardScreen _leaderboardScreen = null!;
    private LocalLeaderboardClient _leaderboard = null!;
    private Screen _leaderboardReturn = Screen.Home;
    private Vector2I _pressTile = FieldView.NoTile;
    private bool _dragging;
    private Vector2 _dragLast;
    private readonly System.Collections.Generic.HashSet<Key> _scrollKeys = new();
    private Vector2 _scrollRemainder;

    private Profile _profile = null!;
    private ProfileRules _profileRules = null!;
    private RunSetup _lastSetup = RunSetup.Default;
    private bool _runRecorded = true;              // nothing to record until a run starts
    private readonly List<string> _news = new();  // unlocks during this run, shown on the run-end screen

    private Screen _screen = Screen.Home;
    private Screen _settingsReturn = Screen.Home;
    private Screen _pauseReturn = Screen.Playing;
    private ulong _lastTickUsec;
    private ulong _runSeed;
    private int _pressCell = -1;
    private double _endedAtMs;
    private Vector2 _layoutOrigin;
    private double _shakeUntil = double.NegativeInfinity;
    private int _shakeAmp = ShakePx;
    private int _appliedScale = -1;
    private bool _appliedFullscreen;

    internal Screen CurrentScreen => _screen;
    internal GameSettings Settings => _settings;
    internal AudioDirector Audio => _audio;
    internal Backdrop BackdropNode => _backdrop;
    internal SettingsScreen SettingsNode => _settingsScreen;
    internal BoardSession Session => _session;
    internal BoardView BoardNode => _board;
    internal HudView HudNode => _hud;
    internal HomeScreen HomeNode => _home;
    internal ItemBarView ItemBar => _items;
    internal RunEndScreen RunEnd => _runEnd;
    internal RunSetupScreen Setup => _setup;
    internal CollectionScreen Collection => _collection;
    internal HistoryScreen History => _history;
    internal Profile Profile => _profile;
    internal ProfileRules ProfileRules => _profileRules;
    /// <summary>StateHash right after the last Continue restored a save (smoke test: save → load equality).</summary>
    internal ulong LoadedStateHash { get; private set; }
    internal FieldView FieldNode => _fieldView;
    internal MinimapView Minimap => _minimap;
    internal FieldEndScreen FieldEnd => _fieldEnd;
    internal LeaderboardScreen LeaderboardNode => _leaderboardScreen;
    internal LocalLeaderboardClient Leaderboard => _leaderboard;
    /// <summary>The last field submission and what the leaderboard said (smoke test).</summary>
    internal Core.Replay.FieldSubmission? LastSubmission { get; private set; }
    internal LeaderboardSubmitResult? LastSubmitResult { get; private set; }

    public override void _Ready()
    {
        if (ExportMusic()) return;
        bool smoke = Array.IndexOf(OS.GetCmdlineUserArgs(), SmokeArg) >= 0;
        if (smoke)
        {
            GameSettings.Path = SmokeSettingsPath; // defaults every time, and never the player's settings
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SmokeSettingsPath));
        }
        _settings = GameSettings.Load();
        Palette.Apply((Palette.ColorBlindMode)_settings.ColorBlind, _settings.HighContrast);
        // ARTSTYLE §8: popups (OptionButton lists, tooltips) are their own windows and take the root theme. Controls
        // under a Node2D don't inherit it, so the screens and the Cash Out button set it themselves.
        GetTree().Root.Theme = UiTheme.Get();
        if (smoke)
        {
            GD.Seed(SmokeRngSeed); // fixed run seeds: random boards made the smoke test flaky (a Full Clear below target ends the run)
            SaveStore.Path = SmokeSavePath; // never touch the player's save
            SaveStore.Delete();
            ProfileStore.Path = SmokeProfilePath; // nor the player's profile
            ProfileStore.Delete();
            SaveStore.FieldPath = SmokeFieldSavePath;
            SaveStore.DeleteField();
        }
        _session = BoardSession.CreateDefault();
        _leaderboard = new LocalLeaderboardClient(smoke ? SmokeLeaderboardPath : LeaderboardPath,
            new Core.Replay.ReplayValidator(_session.Tuning, _session.Content), _session.Tuning.Leaderboard.MaxEntries);
        if (smoke) _leaderboard.Delete();
        _profile = ProfileStore.Read();
        _profileRules = new ProfileRules(_session.Tuning, _session.Content);

        _audio = new AudioDirector { Name = "Audio" };
        AddChild(_audio);
        _audio.ApplyVolumes(_settings);
        _backdrop = new Backdrop { Name = "Backdrop" };
        AddChild(_backdrop);
        _backdrop.SetCrt(_settings.Crt);

        _board = new BoardView { Name = "Board" };
        _fx = new FxPool { Name = "Fx" };
        _hud = new HudView { Name = "Hud" };
        _cashOut = new CashOutScreen { Name = "CashOut", Visible = false };
        _shop = new ShopScreen { Name = "Shop", Visible = false };
        _items = new ItemBarView { Name = "ItemBar" };
        _consumables = new ConsumableBarView { Name = "ConsumableBar" };
        AddChild(_board);
        _fieldView = new FieldView { Name = "Field", Visible = false };
        AddChild(_fieldView);
        AddChild(_hud);         // above the board: Tab ledger and end overlay draw on top
        _minimap = new MinimapView { Name = "Minimap", Visible = false, Position = HudView.MinimapPosition };
        AddChild(_minimap);
        _cachePanel = new CacheOfferPanel { Name = "CachePanel" };
        AddChild(_cachePanel);
        AddChild(_cashOut);
        AddChild(_shop);
        _cashOutButton = UiTheme.MakeButton("CASH OUT", primary: true);
        _cashOutButton.Theme = UiTheme.Get(); // under a Node2D: the window theme doesn't reach it
        _cashOutButton.Name = "CashOutButton";
        _cashOutButton.Position = CashOutButtonRect.Position;
        _cashOutButton.Size = CashOutButtonRect.Size;
        _cashOutButton.FocusMode = Control.FocusModeEnum.None; // Space/Enter during play are ours, not the button's
        _cashOutButton.Pressed += () =>
        {
            _audio.Play(SfxId.UiClick);
            if (_session.IsField) EndFieldNow();
            else OpenCashOut();
        };
        AddChild(_cashOutButton);
        AddChild(_items);       // above the shop: tooltips and the dragged card draw on top
        AddChild(_consumables);
        AddChild(_fx);          // popups fly over the HUD boxes
        _board.Bind(_session, _settings);
        _fieldView.Bind(_session, _settings);
        _minimap.Bind(_session, _fieldView);
        _cachePanel.Picked += i => { _audio.Play(SfxId.UiClick); Handle(_session.PickCacheItem(i, InputTimeMs()), -1); };
        _hud.Bind(_session, _settings);
        _hud.ScoreTicked += () => _audio.Play(SfxId.ScoreTick);
        _items.Bind(_session, _settings);
        _consumables.Bind(_session);
        _fx.Bind(_settings);
        _hud.TargetReached += now => _fx.Sparkle(HudView.TargetAnchor, Palette.Gold, TierSparkles, now, 20);

        _home = new HomeScreen { Name = "Home" };
        _pause = new PauseMenu { Name = "Pause", Visible = false };
        _settingsScreen = new SettingsScreen { Name = "Settings", Visible = false };
        _runEnd = new RunEndScreen { Name = "RunEnd", Visible = false };
        _setup = new RunSetupScreen { Name = "RunSetup", Visible = false };
        _collection = new CollectionScreen { Name = "Collection", Visible = false };
        _history = new HistoryScreen { Name = "History", Visible = false };
        _setup.Bind(_session.Content, _profileRules, _session.Tuning.Meta.GentleComboWindowMs);
        _collection.Bind(_session.Content);
        _history.Bind(_session.Content, _session.Tuning);
        _fieldEnd = new FieldEndScreen { Name = "FieldEnd", Visible = false };
        _leaderboardScreen = new LeaderboardScreen { Name = "LeaderboardScreen", Visible = false };
        _leaderboardScreen.Bind(_session.Tuning);
        AddChild(_fieldEnd);
        AddChild(_leaderboardScreen);
        AddChild(_runEnd);
        AddChild(_home);
        AddChild(_setup);
        AddChild(_collection);
        AddChild(_history);
        AddChild(_pause);
        AddChild(_settingsScreen);
        _home.PlayPressed += () => { _audio.Play(SfxId.UiClick); OpenSetup(); };
        _home.CollectionPressed += () => { _audio.Play(SfxId.UiClick); SetScreen(Screen.Collection); _collection.Open(_profile); };
        _home.HistoryPressed += () => { _audio.Play(SfxId.UiClick); SetScreen(Screen.History); _history.Open(_profile); };
        _setup.StartPressed += (kit, stake, seed, gentle) => { _audio.Play(SfxId.UiClick); StartFromSetup(kit, stake, seed, gentle); };
        _setup.BackPressed += () => { _audio.Play(SfxId.UiClick); GoHome(); };
        _collection.BackPressed += () => { _audio.Play(SfxId.UiClick); GoHome(); };
        _history.BackPressed += () => { _audio.Play(SfxId.UiClick); GoHome(); };
        _home.ContinuePressed += () => { _audio.Play(SfxId.UiClick); ContinueSavedRun(); };
        _home.EndlessPressed += () => { _audio.Play(SfxId.UiClick); StartField(); };
        _home.ContinueFieldPressed += () => { _audio.Play(SfxId.UiClick); ContinueField(); };
        _home.LeaderboardPressed += () => { _audio.Play(SfxId.UiClick); OpenLeaderboard(Screen.Home); };
        _fieldEnd.NewFieldPressed += () => { _audio.Play(SfxId.UiClick); StartField(); };
        _fieldEnd.LeaderboardPressed += () => { _audio.Play(SfxId.UiClick); OpenLeaderboard(Screen.FieldEnd); };
        _fieldEnd.HomePressed += () => { _audio.Play(SfxId.UiClick); GoHome(); };
        _leaderboardScreen.BackPressed += () => { _audio.Play(SfxId.UiClick); CloseLeaderboard(); };
        _runEnd.PrimaryPressed += () => { _audio.Play(SfxId.UiClick); RunEndPrimary(); };
        _runEnd.SecondaryPressed += () => { _audio.Play(SfxId.UiClick); RunEndSecondary(); };
        _home.SettingsPressed += () => { _audio.Play(SfxId.UiClick); OpenSettings(); };
        _home.QuitPressed += () => GetTree().Quit();
        _pause.ResumePressed += () => { _audio.Play(SfxId.UiClick); Resume(); };
        _pause.SettingsPressed += () => { _audio.Play(SfxId.UiClick); OpenSettings(); };
        _pause.HomePressed += () => { _audio.Play(SfxId.UiClick); SaveRun(); GoHome(); };
        _settingsScreen.Changed += OnSettingsChanged;
        _settingsScreen.BackPressed += () => { _audio.Play(SfxId.UiClick); CloseSettings(); };

        _cashOut.ContinuePressed += () => { _audio.Play(SfxId.UiClick); AfterCashOut(); };
        _cashOut.LineShown += () => _audio.Play(SfxId.CashTick);
        _shop.BuyItemPressed += i => ShopAction(_session.BuyItem(i), SfxId.Buy);
        _shop.BuyConsumablePressed += i => ShopAction(_session.BuyConsumable(i), SfxId.Buy);
        _shop.RerollPressed += () => ShopAction(_session.Reroll(), SfxId.Reroll);
        _shop.SellPressed += SellSelected;
        _shop.NextPressed += () => { _audio.Play(SfxId.UiClick); NextBoard(); };
        _items.SelectionChanged += () =>
        {
            if (_items.Selected >= 0) _consumables.ClearSelection();
            if (_screen == Screen.Shop) RefreshShop();
        };
        _items.Swapped += () =>
        {
            _audio.Play(SfxId.UiClick);
            if (_screen == Screen.Shop) SaveRun();
        };
        _consumables.Clicked += OnConsumableClicked;

        _lastTickUsec = Time.GetTicksUsec();
        GetViewport().SizeChanged += CentreLayout;
        GetViewport().SizeChanged += ApplyCursor;
        CentreLayout();
        ApplyCursor();
        // After the window is shown, so its title bar/border size is known for the fit (ARTSTYLE §2).
        Callable.From(ApplyWindow).CallDeferred();
        GoHome();

        if (smoke) AddChild(new SmokeTest { Name = "SmokeTest" });
    }

    /// <summary>
    /// ARTSTYLE §2: with stretch aspect "expand" the viewport can be wider/taller than the 960×540 base;
    /// keep the base layout centred on whole pixels and let the clear colour (Felt dark) fill the rest.
    /// </summary>
    private void CentreLayout()
    {
        Vector2 extra = GetViewportRect().Size - BaseSize;
        _layoutOrigin = new Vector2(Mathf.Floor(Mathf.Max(0, extra.X) / 2), Mathf.Floor(Mathf.Max(0, extra.Y) / 2));
        Position = _layoutOrigin;
    }

    /// <summary>
    /// ARTSTYLE §11 custom 16×16 pixel cursor with a dot centre, pre-scaled to the current integer scale (the OS cursor
    /// isn't stretched with the viewport). Not in headless runs.
    /// </summary>
    private void ApplyCursor()
    {
        if (DisplayServer.GetName() == "headless") return;
        Vector2I win = GetWindow().Size;
        int scale = Math.Max(1, Math.Min(win.X / WindowFit.BaseWidth, win.Y / WindowFit.BaseHeight));
        if (scale == _cursorScale) return;
        _cursorScale = scale;
        var tex = IconArt.Get("cursor", scale);
        if (tex is not null) Input.SetCustomMouseCursor(tex, Input.CursorShape.Arrow, new Vector2(7, 7) * scale + new Vector2(scale / 2, scale / 2));
    }

    private void ApplyWindow()
    {
        WindowFit.Apply(GetWindow(), _settings);
        _appliedScale = _settings.WindowScale;
        _appliedFullscreen = _settings.Fullscreen;
    }

    // ---- Screens ----------------------------------------------------------------------------------------

    private static bool IsRunScreen(Screen s) => s is Screen.Playing or Screen.CashOut or Screen.Shop;
    private static bool ShowsRun(Screen s) => IsRunScreen(s) || s == Screen.RunEnd || s == Screen.FieldEnd;

    private void SetScreen(Screen screen)
    {
        _screen = screen;
        // The run's screens stay drawn behind pause, and behind settings opened from pause.
        Screen under = screen == Screen.Paused ? _pauseReturn
            : screen == Screen.Settings && _settingsReturn == Screen.Paused ? _pauseReturn
            : screen;
        bool inRun = ShowsRun(under);
        _hud.Visible = _fx.Visible = _items.Visible = _consumables.Visible = inRun;
        bool field = _session.IsField;
        _board.Visible = (under == Screen.Playing || under == Screen.RunEnd) && _session.HasBoard && !field;
        _fieldView.Visible = _minimap.Visible = field && (under == Screen.Playing || under == Screen.FieldEnd);
        _cachePanel.Visible = false; // Sync shows it again on the next frame while an offer is open during play
        _cashOutButton.Visible = under == Screen.Playing;
        _cashOutButton.Text = field ? "END FIELD" : "CASH OUT";
        _fieldEnd.Visible = screen == Screen.FieldEnd;
        _leaderboardScreen.Visible = screen == Screen.Leaderboard;
        _runEnd.Visible = screen == Screen.RunEnd;
        _cashOut.Visible = under == Screen.CashOut;
        _shop.Visible = under == Screen.Shop;
        _hud.ShowEndOverlay = under == Screen.Playing;
        _home.Visible = screen == Screen.Home;
        _pause.Visible = screen == Screen.Paused;
        _settingsScreen.Visible = screen == Screen.Settings;
        _setup.Visible = screen == Screen.Setup;
        _collection.Visible = screen == Screen.Collection;
        _history.Visible = screen == Screen.History;
        // GAMELOGIC §15: pausing hides the board during Fog / Eclipse (no peeking).
        _board.Concealed = screen != Screen.Playing && _session.HasBoard && _session.IsBoardActive &&
                           _session.ActiveEvent is { HidesBoardOnPause: true };
        // Bars only take clicks on their own screens (not through a menu on top).
        var filter = IsRunScreen(screen) ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        _items.MouseFilter = _consumables.MouseFilter = filter;
        if (screen != Screen.Playing)
        {
            // Nothing half-done survives a menu: no stale press, hover or ledger.
            _pressCell = -1;
            _board.SetPressed(-1);
            _board.SetHover(-1);
            _pressTile = FieldView.NoTile;
            _fieldView.SetPressed(FieldView.NoTile);
            _fieldView.SetHover(FieldView.NoTile);
            _dragging = false;
            _scrollKeys.Clear();
            _hud.ShowLedger = false;
            _shakeUntil = double.NegativeInfinity;
            Position = _layoutOrigin;
        }
    }

    private void GoHome()
    {
        _fx.Clear();
        SetScreen(Screen.Home);
        _home.Open(SaveStore.Exists(), SaveStore.FieldExists());
    }

    private void OpenSetup()
    {
        SetScreen(Screen.Setup);
        _setup.Open(_profile);
    }

    /// <summary>Run Setup START: the Gentle answer is recorded now (GAMELOGIC §11.2: the offer is for one run).</summary>
    private void StartFromSetup(string kit, string stake, ulong? seed, bool acceptGentle)
    {
        bool gentle = _profileRules.IsGentleOffered(_profile) && _profileRules.AnswerGentleOffer(_profile, acceptGentle);
        _lastSetup = new RunSetup(kit, stake);
        StartPlay(new RunSetup(kit, stake, gentle, seed is not null), seed);
    }

    /// <summary>R / a missing save: a new run with the last kit and stake (random seed, no Gentle).</summary>
    private void StartPlay() => StartPlay(_lastSetup, null);

    /// <summary>A new run: an unfinished one is recorded as abandoned, then the old save is dropped.</summary>
    private void StartPlay(RunSetup setup, ulong? seed)
    {
        RecordAbandoned();
        SaveStore.Delete();
        // Seeds are presentation-side (Core's rule against System.Random doesn't apply here); Core derives
        // every stream from this run seed (ARCHITECTURE §13).
        _runSeed = seed ?? (((ulong)GD.Randi() << 32) | GD.Randi());
        _session.StartRun(_runSeed, setup);
        _runRecorded = false;
        _news.Clear();
        _items.ResetFx();
        _consumables.ClearSelection();
        OnBoardStarted();
        SetScreen(Screen.Playing);
        SaveRun();
    }

    // ---- Profile (M7) -----------------------------------------------------------------------------------

    private void ApplyProfileUpdate(ProfileUpdate u)
    {
        foreach (var id in u.UnlockedKits)
            _news.Add("Kit unlocked: " + (_session.Content.TryGetKit(id, out var k) ? k.Name : id));
        foreach (var st in u.UnlockedStakes)
            _news.Add("Stake unlocked: " + (_session.Content.TryGetStake(st.StakeId, out var d) ? d.Name : st.StakeId));
        ProfileStore.Write(_profile);
    }

    private void ObserveProfile()
    {
        // M8: an Endless Field is not a run of the profile (open question in CLAUDE.md).
        if (_session.Run.IsActive && !_session.IsField) ApplyProfileUpdate(_profileRules.Observe(_profile, _session));
    }

    /// <summary>Once per run: lost, END RUN after the win, or abandoned. The date is the caller's (Core has no clock).</summary>
    private void RecordRunEnd(bool abandoned)
    {
        if (_runRecorded || !_session.Run.IsActive || _session.IsField) return;
        _runRecorded = true;
        ApplyProfileUpdate(_profileRules.RecordRunEnd(_profile, _session, abandoned, Time.GetDateStringFromSystem()));
    }

    /// <summary>
    /// A new run replaces an unfinished one: the run in the session, or (after a restart) the one in the save file.
    /// </summary>
    private void RecordAbandoned()
    {
        if (!_runRecorded && _session.Run.IsActive)
        {
            RecordRunEnd(abandoned: true);
            return;
        }
        if (_runRecorded && SaveStore.Read() is { } save)
        {
            try
            {
                _session.LoadSave(save);
                _runRecorded = false;
                RecordRunEnd(abandoned: true);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException)
            {
                GD.PushWarning("Unfinished run could not be read for history: " + e.Message);
            }
        }
    }

    /// <summary>Dev hook (smoke test): edit the profile, re-check unlocks, save.</summary>
    internal ProfileUpdate DevEditProfile(Action<Profile> edit)
    {
        edit(_profile);
        var u = _profileRules.RefreshUnlocks(_profile);
        ApplyProfileUpdate(u);
        return u;
    }

    /// <summary>Home CONTINUE: the saved run comes back mid-board (replayed) or in its shop.</summary>
    private void ContinueSavedRun()
    {
        var save = SaveStore.Read();
        if (save is null)
        {
            StartPlay();
            return;
        }
        try
        {
            _session.LoadSave(save);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException)
        {
            GD.PushWarning("Save could not be restored, starting a new run: " + e.Message);
            StartPlay();
            return;
        }
        LoadedStateHash = _session.StateHash();
        _runSeed = _session.RunSeed;
        _runRecorded = false;
        _lastSetup = new RunSetup(_session.Run.Kit.Id, _session.Run.Stake.Id);
        ObserveProfile();
        _items.ResetFx();
        _consumables.ClearSelection();
        _fx.Clear();
        _hud.OnNewBoard(_runSeed);
        if (_session.HasBoard)
        {
            _pressCell = -1;
            _board.OnNewBoard();
            ShowEventCard();
            SetScreen(Screen.Playing);
        }
        else OpenShop();
    }

    /// <summary>Writes the run save when there is a run to save (no-op on game over and free boards).</summary>
    internal void SaveRun()
    {
        if (_session.CanSave) SaveStore.Write(_session.CreateSave());
    }

    private void Pause()
    {
        _pauseReturn = _screen;
        SetScreen(Screen.Paused);
        _pause.Open(_hud.SeedText);
    }

    private void Resume()
    {
        SetScreen(_pauseReturn);
        if (_screen == Screen.Shop) RefreshShop();
    }

    private void OpenSettings()
    {
        _settingsReturn = _screen == Screen.Paused ? Screen.Paused : Screen.Home;
        SetScreen(Screen.Settings);
        _settingsScreen.Open(_settings, WindowFit.MaxScale(GetWindow()), overGame: _settingsReturn == Screen.Paused);
    }

    private void CloseSettings()
    {
        _settings.Save();
        if (_settingsReturn == Screen.Paused)
        {
            SetScreen(Screen.Paused);
            _pause.Open(_hud.SeedText);
        }
        else GoHome();
    }

    private void OnSettingsChanged()
    {
        _audio.ApplyVolumes(_settings);
        _backdrop.SetCrt(_settings.Crt);
        Palette.Apply((Palette.ColorBlindMode)_settings.ColorBlind, _settings.HighContrast);
        _items.QueueRedraw();
        _consumables.QueueRedraw();
        _hud.RefreshHints();
        _audio.Play(SfxId.UiClick);
        if (_settings.WindowScale != _appliedScale || _settings.Fullscreen != _appliedFullscreen) ApplyWindow();
        _settings.Save();
    }

    private void ToggleFullscreen()
    {
        // F11 from anywhere. A 1080p desktop with a taskbar can't fit a 1920×1080 window, so fullscreen is the
        // way to get ×2 there (ARTSTYLE §2).
        _settings.Fullscreen = !_settings.Fullscreen;
        ApplyWindow();
        _settings.Save();
        if (_screen == Screen.Settings) _settingsScreen.SyncFullscreen();
    }

    // ---- Endless Field (M8) ------------------------------------------------------------------------------

    /// <summary>A new field: the run in the session (if any) stays in its own save, a previous field save is dropped.</summary>
    private void StartField()
    {
        if (!_runRecorded && _session.Run.IsActive && !_session.IsField)
        {
            SaveRun();            // the run goes on from its save
            _runRecorded = true;  // a later new run records it as abandoned from that save
        }
        SaveStore.DeleteField();
        _runSeed = ((ulong)GD.Randi() << 32) | GD.Randi();
        _session.StartField(_runSeed);
        OnFieldStarted();
        SaveRun();
    }

    private void ContinueField()
    {
        var save = SaveStore.ReadField();
        if (save is null)
        {
            StartField();
            return;
        }
        if (!_runRecorded && _session.Run.IsActive && !_session.IsField)
        {
            SaveRun();
            _runRecorded = true;
        }
        try
        {
            _session.LoadSave(save);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException)
        {
            GD.PushWarning("Field save could not be restored, starting a new field: " + e.Message);
            StartField();
            return;
        }
        LoadedStateHash = _session.StateHash();
        _runSeed = _session.RunSeed;
        OnFieldStarted();
    }

    private void OnFieldStarted()
    {
        _pressTile = FieldView.NoTile;
        _fx.Clear();
        _items.ResetFx();
        _consumables.ClearSelection();
        _fieldView.OnNewField();
        _minimap.OnNewField();
        _hud.OnNewBoard(_runSeed);
        SetScreen(Screen.Playing);
    }

    private void EndFieldNow()
    {
        if (!_session.IsField || !_session.IsBoardActive) return;
        Handle(_session.EndField(InputTimeMs()), -1);
    }

    /// <summary>The field is over: show the stats and submit the replay to the leaderboard (validated by Core).</summary>
    private async void OpenFieldEnd()
    {
        SaveStore.DeleteField();
        _fx.Clear();
        SetScreen(Screen.FieldEnd);
        _fieldEnd.Open(_session, _hud.SeedText);
        var sub = _session.CreateFieldSubmission(LeaderboardPlayer, Time.GetDateStringFromSystem());
        LastSubmission = sub;
        LastSubmitResult = null;
        var r = await _leaderboard.SubmitAsync(sub);
        LastSubmitResult = r;
        if (r.Accepted)
            _fieldEnd.SetResult(r.Rank > 0 ? "Score accepted: #" + r.Rank.ToString(CultureInfo.InvariantCulture) + " on the leaderboard." : "Score accepted (not in the top list).", Palette.Mint);
        else
            _fieldEnd.SetResult("Score rejected: " + r.Reason, Palette.Mult);
    }

    /// <summary>Dev hook (smoke test): the last submission with its score changed must be rejected by the validator.</summary>
    internal async System.Threading.Tasks.Task<LeaderboardSubmitResult> DevSubmitTampered()
    {
        var g = LastSubmission ?? throw new InvalidOperationException("No field submitted yet.");
        var bad = new Core.Replay.FieldSubmission
        {
            CoreVersion = g.CoreVersion, Seed = g.Seed, Player = g.Player, Date = g.Date, StateHash = g.StateHash, MaxCombo = g.MaxCombo,
            Distance = g.Distance, Tiles = g.Tiles, Chunks = g.Chunks, EndReason = g.EndReason, Replay = g.Replay,
            Score = (Core.Common.BigScore.Parse(g.Score) + Core.Common.BigScore.FromLong(1000)).ToString(),
        };
        return await _leaderboard.SubmitAsync(bad);
    }

    private async void OpenLeaderboard(Screen from)
    {
        _leaderboardReturn = from;
        SetScreen(Screen.Leaderboard);
        _leaderboardScreen.Open(await _leaderboard.TopAsync(_session.Tuning.Leaderboard.MaxEntries));
    }

    private void CloseLeaderboard()
    {
        if (_leaderboardReturn == Screen.FieldEnd) SetScreen(Screen.FieldEnd);
        else GoHome();
    }

    private Vector2I FieldTileUnder(InputEvent ev)
    {
        var local = (InputEventMouse)_fieldView.MakeInputLocal(ev);
        return _fieldView.TileAt(local.Position);
    }

    /// <summary>Loaded resident cell of the hovered world tile (Scan's aim), or -1.</summary>
    private int FieldHoverCell()
    {
        var t = _fieldView.HoverTile;
        if (t == FieldView.NoTile) return -1;
        return _session.Field.Grid.CellAt(t.X, t.Y) ?? -1;
    }

    private static bool IsScrollKey(Key k) => k is Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right;

    private void ScrollField(double dtMs)
    {
        if (_scrollKeys.Count == 0) return;
        var dir = Vector2.Zero;
        if (_scrollKeys.Contains(Key.W) || _scrollKeys.Contains(Key.Up)) dir.Y -= 1;
        if (_scrollKeys.Contains(Key.S) || _scrollKeys.Contains(Key.Down)) dir.Y += 1;
        if (_scrollKeys.Contains(Key.A) || _scrollKeys.Contains(Key.Left)) dir.X -= 1;
        if (_scrollKeys.Contains(Key.D) || _scrollKeys.Contains(Key.Right)) dir.X += 1;
        // Whole pixels only (pixel rules); the remainder carries to the next frame.
        _scrollRemainder += dir * ScrollPxPerSecond * (float)(dtMs / 1000);
        var step = new Vector2I((int)_scrollRemainder.X, (int)_scrollRemainder.Y);
        _scrollRemainder -= step;
        if (step != Vector2I.Zero) _fieldView.Scroll(step);
    }

    /// <summary>Mouse input on the field (dig / flag / middle-drag scroll). Returns true when handled.</summary>
    private void FieldMouse(InputEvent ev, double t)
    {
        if (ev is InputEventMouseMotion)
        {
            var local = ((InputEventMouse)_fieldView.MakeInputLocal(ev)).Position;
            if (_dragging)
            {
                var d = local - _dragLast;
                var step = new Vector2I(Mathf.RoundToInt(d.X), Mathf.RoundToInt(d.Y));
                if (step != Vector2I.Zero)
                {
                    _fieldView.Scroll(-step);
                    _dragLast += step;
                }
            }
            var over = FieldTileUnder(ev);
            _fieldView.SetHover(over);
            if (_pressTile != FieldView.NoTile) _fieldView.SetPressed(over == _pressTile ? over : FieldView.NoTile);
            return;
        }
        if (ev is not InputEventMouseButton mb) return;
        MouseButton button = Hand(mb.ButtonIndex);
        if (button == MouseButton.Middle)
        {
            _dragging = mb.Pressed;
            _dragLast = ((InputEventMouse)_fieldView.MakeInputLocal(ev)).Position;
            return;
        }
        if (!_session.IsBoardActive)
        {
            if (mb.Pressed && button == MouseButton.Left && _session.NowMs - _endedAtMs >= EndClickGuardMs &&
                BoardArea.HasPoint(((InputEventMouse)MakeInputLocal(ev)).Position))
                Continue();
            return;
        }
        var tile = FieldTileUnder(ev);
        if (button == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                _pressTile = tile;
                _fieldView.SetPressed(tile);
            }
            else
            {
                var pressed = _pressTile;
                _pressTile = FieldView.NoTile;
                _fieldView.SetPressed(FieldView.NoTile);
                if (pressed != FieldView.NoTile && pressed == tile) Handle(_session.DigAt(tile.X, tile.Y, t), -1, tile);
            }
        }
        else if (button == MouseButton.Right && mb.Pressed && tile != FieldView.NoTile)
        {
            Handle(_session.FlagAt(tile.X, tile.Y, t), -1, tile);
        }
    }

    // ---- Cash out and shop ------------------------------------------------------------------------------

    private void OpenCashOut()
    {
        if (!_session.CanCashOut) return;
        var b = _session.CashOut();
        SaveRun(); // the shop is open now: a shop save
        ApplyProfileUpdate(_profileRules.RecordBoardWon(_profile, _session));
        var d = _session.Tuning.Display;
        _cashOut.Open(b, _session.MaxComboThisBoard,
            _session.BoardScore.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals),
            BigScore(AnteRules.DisplayTarget(_session.Target, _session.Tuning.Display.TargetSignificantFigures)),
            _session.Gold, _settings.AnimationSpeed);
        _fx.Clear();
        SetScreen(Screen.CashOut);
    }

    private string BigScore(double v)
    {
        var d = _session.Tuning.Display;
        return Core.Common.BigScore.FromFloor(v).ToDisplayString(d.ScientificThreshold, d.ScientificDecimals);
    }

    /// <summary>After the tally: the win screen once (GAMELOGIC §5: beat the Ante-8 boss), otherwise the shop.</summary>
    private void AfterCashOut()
    {
        if (_session.Run.JustWon) OpenRunEnd(win: true);
        else OpenShop();
    }

    private void OpenRunEnd(bool win)
    {
        string reason = win ? "Ante " + _session.Tuning.Run.WinAnte.ToString(CultureInfo.InvariantCulture) + " boss beaten."
            : _session.EndReason == Core.BoardEndReason.OutOfHearts ? "Out of hearts."
            : "Board cleared below its target.";
        _fx.Clear();
        SetScreen(Screen.RunEnd);
        _runEnd.Open(_session, win, reason, _hud.SeedText, canContinue: _session.CanStartNextBoard, news: string.Join("\n", _news));
    }

    private void RunEndPrimary()
    {
        if (_runEnd.IsWin) OpenShop(); // continue into Endless: the shop of the beaten boss first
        else OpenSetup();
    }

    private void RunEndSecondary()
    {
        if (_runEnd.IsWin)
        {
            RecordRunEnd(abandoned: false); // END RUN after the win: a won run in history
            SaveStore.Delete();
        }
        GoHome();
    }

    private string NextBoardText()
    {
        if (!_session.CanStartNextBoard) return "RUN COMPLETE";
        var run = _session.Run;
        int ante = run.Ante, inAnte = run.BoardInAnte + 1;
        if (inAnte >= AnteRules.BoardsPerAnte) { inAnte = 0; ante++; }
        var kind = AnteRules.KindAt(inAnte);
        double target = AnteRules.DisplayTarget(_session.TargetFor(ante, kind), _session.Tuning.Display.TargetSignificantFigures);
        string name = kind switch { BoardKind.Small => "SMALL", BoardKind.Big => "BIG", _ => "BOSS" };
        return "NEXT: " + name + " " + BigScore(target);
    }

    private void OpenShop()
    {
        _items.ClearSelection();
        _consumables.ClearSelection();
        SetScreen(Screen.Shop);
        _shop.Open();
        RefreshShop();
        ObserveProfile(); // shop offers count as seen (collection)
    }

    private void RefreshShop()
    {
        string? sell = null;
        var ci = CultureInfo.InvariantCulture;
        if (_items.Selected >= 0 && _session.Slots[_items.Selected] is { } item)
            sell = "SELL " + item.Name.ToUpperInvariant() + " $" + _session.ItemSellPrice(_items.Selected).ToString(ci);
        else if (_consumables.Selected >= 0 && _session.Consumables[_consumables.Selected] is { } c && _session.Tuning.Consumables.CanSell)
            sell = "SELL " + c.Name.ToUpperInvariant() + " $" + _session.ConsumableSellPrice(_consumables.Selected).ToString(ci);
        _shop.Refresh(_session, sell);
        _shop.SetNext(NextBoardText(), _session.CanStartNextBoard);
    }

    private void ShopAction(ShopResult r, SfxId okSound)
    {
        _audio.Play(r == ShopResult.Ok ? okSound : SfxId.Error);
        _shop.SetStatus(r switch
        {
            ShopResult.Ok => "",
            ShopResult.NotEnoughGold => "Not enough gold.",
            ShopResult.NoFreeSlot => "No free slot: sell something first.",
            ShopResult.SoldOut => "Sold out.",
            _ => r.ToString(),
        });
        RefreshShop();
        if (r == ShopResult.Ok)
        {
            SaveRun();
            ObserveProfile();
        }
    }

    private void SellSelected()
    {
        ShopResult r = ShopResult.EmptySlot;
        if (_items.Selected >= 0) r = _session.SellItem(_items.Selected);
        else if (_consumables.Selected >= 0) r = _session.SellConsumable(_consumables.Selected);
        _items.ClearSelection();
        _consumables.ClearSelection();
        ShopAction(r, SfxId.Sell);
    }

    private void OnConsumableClicked(int slot)
    {
        if (_screen == Screen.Shop)
        {
            _consumables.Select(slot);
            if (_consumables.Selected >= 0) _items.ClearSelection();
            RefreshShop();
            return;
        }
        if (_screen == Screen.Playing) UseConsumable(slot, -1, InputTimeMs());
        if (_screen == Screen.Playing) _cachePanel.Sync(_session);
    }

    private void UseConsumable(int slot, int cell, double t)
    {
        if (!_session.HasBoard) return;
        Handle(_session.UseConsumable(slot, cell, t), cell);
    }

    private void NextBoard()
    {
        if (!_session.CanStartNextBoard) return;
        _items.ClearSelection();
        _consumables.ClearSelection();
        _session.StartNextBoard();
        OnBoardStarted();
        SetScreen(Screen.Playing);
        SaveRun();
    }

    // ---- Input ------------------------------------------------------------------------------------------

    public override void _Input(InputEvent ev)
    {
        double t = InputTimeMs(); // first thing: the combo window is judged on when the player clicked

        if (ev is InputEventKey key)
        {
            if (key.Pressed && !key.Echo && key.Keycode == Key.F11)
            {
                ToggleFullscreen();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Pressed && !key.Echo && key.Keycode == Key.Escape)
            {
                switch (_screen)
                {
                    case Screen.Playing or Screen.CashOut or Screen.Shop: Pause(); break;
                    case Screen.Paused: Resume(); break;
                    case Screen.Settings: CloseSettings(); break;
                    case Screen.Setup or Screen.Collection or Screen.History: GoHome(); break;
                    case Screen.Leaderboard: CloseLeaderboard(); break;
                    case Screen.Home when _home.FieldMenuOpen: _home.CloseFieldMenu(); break;
                    case Screen.FieldEnd: return; // a button decides
                    case Screen.RunEnd: return; // a button decides
                }
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_screen == Screen.CashOut && key.Pressed && !key.Echo && IsConfirm(key.Keycode))
            {
                _audio.Play(SfxId.UiClick);
                OpenShop();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_screen != Screen.Playing) return; // menus: let the GUI have the keys
            if (_session.IsField && IsScrollKey(key.Keycode))
            {
                if (key.Pressed) _scrollKeys.Add(key.Keycode);
                else _scrollKeys.Remove(key.Keycode);
                GetViewport().SetInputAsHandled();
                return;
            }

            KeyAction? action = _settings.ActionFor(key.Keycode);
            if (action == KeyAction.Ledger || key.Keycode == Key.Tab)
            {
                // ARTSTYLE §11 hold for the ledger; Tab never moves GUI focus during play, whatever it is bound to.
                if (action == KeyAction.Ledger) _hud.ShowLedger = key.Pressed;
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!key.Pressed || key.Echo) return;
            if (action == KeyAction.NewRun)
            {
                if (_session.IsField) StartField();
                else StartPlay();
                GetViewport().SetInputAsHandled();
            }
            else if (IsConfirm(key.Keycode) && (!_session.IsBoardActive || _session.CanCashOut))
            {
                // GAMELOGIC §5.2: once the target is reached, Enter cashes out early.
                Continue();
                GetViewport().SetInputAsHandled();
            }
            else if (action is { } a && GameSettings.ConsumableSlot(a) is var slot && slot >= 0 &&
                     slot < _session.Consumables.Capacity)
            {
                // GAMELOGIC §3: 1–4 use a consumable; Scan and the tools aim at the tile under the cursor.
                UseConsumable(slot, _session.IsField ? FieldHoverCell() : _board.HoverCell, t);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_screen != Screen.Playing) return; // menus own the mouse
        if (_session.IsField)
        {
            FieldMouse(ev, t);
            return;
        }

        if (ev is InputEventMouseMotion)
        {
            int over = CellUnder(ev);
            _board.SetHover(over);
            // Sandstorm / Aftershock never touch the tiles around the cursor (GAMELOGIC §10.3): Core needs to know it.
            if (_session.HasBoard) Handle(_session.SetCursor(over, t), -1);
            // ARTSTYLE §11: the pressed look follows the cursor only while it stays on the pressed tile.
            if (_pressCell >= 0) _board.SetPressed(over == _pressCell ? over : -1);
            return;
        }

        if (ev is not InputEventMouseButton mb) return;
        MouseButton button = Hand(mb.ButtonIndex);

        if (!_session.IsBoardActive)
        {
            // Only clicks on the board area continue, so the item bar can still be reordered.
            if (mb.Pressed && button == MouseButton.Left && _session.NowMs - _endedAtMs >= EndClickGuardMs &&
                BoardArea.HasPoint(((InputEventMouse)MakeInputLocal(ev)).Position))
                Continue();
            return;
        }

        int cell = CellUnder(ev);
        if (button == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                _pressCell = cell;
                _board.SetPressed(cell);
            }
            else
            {
                // ARTSTYLE §11 misclick protection: press and release on the same tile.
                int pressed = _pressCell;
                _pressCell = -1;
                _board.SetPressed(-1);
                if (pressed >= 0 && pressed == cell) Handle(_session.Dig(cell, t), cell);
            }
        }
        else if (button == MouseButton.Right && mb.Pressed && cell >= 0)
        {
            Handle(_session.Flag(cell, t), cell);
        }
    }

    /// <summary>The Cash Out key (ARTSTYLE §12 remappable), plus keypad Enter and Space.</summary>
    private bool IsConfirm(Key k) => k == _settings.KeyFor(KeyAction.CashOut) || k is Key.KpEnter or Key.Space;

    /// <summary>ARTSTYLE §12 left-handed mouse: swaps the dig (LMB) and flag (RMB) buttons on the board.</summary>
    private MouseButton Hand(MouseButton b) => !_settings.LeftHanded ? b
        : b == MouseButton.Left ? MouseButton.Right : b == MouseButton.Right ? MouseButton.Left : b;

    public override void _ExitTree()
    {
        // Hand the cursor texture back before the RenderingServer shuts down (else it leaks at exit).
        if (_cursorScale > 0) Input.SetCustomMouseCursor(null);
    }

    public override void _Notification(int what)
    {
        // The cursor left the window: no tile should stay lit.
        if (what == NotificationWMMouseExit && _board is not null)
        {
            _board.SetHover(-1);
            _fieldView?.SetHover(FieldView.NoTile);
            if (_session is { HasBoard: true, IsField: false } && _screen == Screen.Playing) Handle(_session.SetCursor(-1, InputTimeMs()), -1);
        }
        // Closing the window keeps the run (ARCHITECTURE §14: a mid-board save replays its command log).
        if (what == NotificationWMCloseRequest && _session is not null && _screen != Screen.Home) SaveRun();
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        double dt = Math.Min((now - _lastTickUsec) / 1000.0, MaxTickMs);
        _lastTickUsec = now;
        // GAMELOGIC §3/§7: the combo timer only runs during play; menus, cash out and the shop feed Tick(0).
        Handle(_session.Tick(_screen == Screen.Playing ? dt : 0), -1);

        double t = _session.NowMs;
        if (_session.IsField)
        {
            if (_screen == Screen.Playing) ScrollField(dt);
            _fieldView.Refresh(t);
            if (_minimap.Visible) _minimap.Refresh();
            if (_screen == Screen.Playing) _cachePanel.Sync(_session);
        }
        else if (_session.HasBoard) _board.Refresh(t);
        if (_hud.Visible) _hud.Refresh(t);
        if (_cashOutButton.Visible) _cashOutButton.Disabled = _session.IsField ? !_session.IsBoardActive : !_session.CanCashOut;
        if (_items.Visible) _items.Refresh(t);
        if (_consumables.Visible) _consumables.Refresh(t);
        _fx.Advance(t);
        _fxHearts = _session.Hearts; // the count before the next command, for HeartFx
        UpdateShake(t);
        UpdateCashOutBounce(t);
        UpdateMood(dt);
    }

    /// <summary>ARTSTYLE §9 target reached: the Cash Out button bounces (whole pixels; reduce motion: still).</summary>
    private void UpdateCashOutBounce(double now)
    {
        if (!_cashOutButton.Visible) return;
        double k = (now - _hud.TargetReachedAt) / (CashOutBounceMs / _settings.AnimationSpeed);
        float dy = k >= 0 && k < 1 && !_settings.ReduceMotion
            ? -Mathf.Round(CashOutBouncePx * Mathf.Abs(Mathf.Sin((float)k * Mathf.Pi * 3)) * (float)(1 - k)) : 0;
        var at = CashOutButtonRect.Position + new Vector2(0, dy);
        if (_cashOutButton.Position != at) _cashOutButton.Position = at;
    }

    /// <summary>ARTSTYLE §5 swirl (speed by combo tier, board tints) and §10 music (loop by ante range, boss, tension).</summary>
    private void UpdateMood(double dtMs)
    {
        bool board = _session.HasBoard && ShowsRun(_screen is Screen.Paused or Screen.Settings ? _pauseReturn : _screen) && _screen != Screen.Home;
        int tier = board && _session.IsBoardActive ? _session.ComboTierIndex : 0;
        var ev = board ? _session.ActiveEvent : null;
        Color tint = Palette.FeltDark;
        float amount = 0, fog = 0;
        if (board && _session.Boss is not null) { tint = Palette.Violet; amount = 0.16f; }
        if (ev?.Id == Core.Events.EventDef.BloodMoonId) { tint = Palette.MultDark; amount = 0.25f; }
        else if (ev?.Id == Core.Events.EventDef.SandstormId) { tint = Palette.Sand; amount = 0.14f; }
        else if (ev?.Id == Core.Events.EventDef.FogId) fog = 0.55f;
        if (tier >= 4 && amount == 0) { tint = Palette.Gold; amount = 0.07f; } // CHAIN GOD: a faint gold tint
        _backdrop.Advance(dtMs, tier, tint, amount, fog, _settings.ReduceMotion);

        int loop = MusicSynth.Lounge; // menus: the jazz lounge
        if (board && _session.IsField) loop = MusicSynth.Funk;
        else if (board && _session.Run.IsActive) loop = RunLoop(_session.Run.Kind, _session.Run.Ante);
        _audio.UpdateMusic(loop, board && _screen == Screen.Playing && _session.ComboCount >= AudioDirector.TensionCombo, dtMs);
    }

    /// <summary>
    /// ARTSTYLE §10 music per board: Small boards play the ante range's calm loop, Big boards its groove
    /// (antes 1–3 Lounge, 4–6 Funk, 7+ Drive); Boss Fields: Ante 1 the boss loop, even antes Boss Groove, odd antes
    /// from 3 and the final Ante 8 boss Showdown.
    /// </summary>
    private static int RunLoop(BoardKind kind, int ante)
    {
        if (kind == BoardKind.Boss)
        {
            // The final boss and the odd antes from 3 get Showdown, the even antes Boss Groove, Ante 1 the boss loop.
            if (ante >= 8) return MusicSynth.Showdown;
            if ((ante & 1) == 0) return MusicSynth.BossGroove;
            return ante == 1 ? MusicSynth.Boss : MusicSynth.Showdown;
        }
        bool big = kind == BoardKind.Big;
        if (ante <= 3) return big ? MusicSynth.Lounge : MusicSynth.Calm;
        if (ante <= 6) return big ? MusicSynth.Funk : MusicSynth.Middle;
        return big ? MusicSynth.Drive : MusicSynth.Late;
    }

    /// <summary>Dev hook: <c>-- --export-music=DIR</c> writes every music loop as a WAV into DIR, then quits.</summary>
    private bool ExportMusic()
    {
        const string arg = "--export-music=";
        foreach (string a in OS.GetCmdlineUserArgs())
        {
            if (!a.StartsWith(arg, StringComparison.Ordinal)) continue;
            string dir = a[arg.Length..];
            DirAccess.MakeDirRecursiveAbsolute(dir);
            string[] names = { "calm", "middle", "late", "boss", "lounge", "funk", "drive", "boss_groove", "showdown" };
            for (int i = 0; i < MusicSynth.LoopCount; i++)
            {
                Error err = MusicSynth.Loop(i).SaveToWav(System.IO.Path.Combine(dir, names[i] + ".wav"));
                GD.Print(err == Error.Ok ? "  music " + names[i] + ".wav" : "  music " + names[i] + " failed: " + err);
            }
            MusicSynth.Tension()!.SaveToWav(System.IO.Path.Combine(dir, "tension.wav"));
            MusicSynth.Tension(MusicSynth.Funk)!.SaveToWav(System.IO.Path.Combine(dir, "tension_128.wav"));
            SetProcess(false); // nothing else was set up
            SetProcessInput(false);
            SetProcessUnhandledInput(false);
            GetTree().Quit();
            return true;
        }
        return false;
    }

    private void UpdateShake(double now)
    {
        if (now >= _shakeUntil)
        {
            if (Position != _layoutOrigin) Position = _layoutOrigin;
            return;
        }
        // Whole-pixel jitter that shrinks to 0 over the shake (cosmetic randomness only).
        int amp = Mathf.CeilToInt(_shakeAmp * (float)((_shakeUntil - now) / ShakeMs));
        Position = _layoutOrigin + new Vector2(_shakeRng.RandiRange(-amp, amp), _shakeRng.RandiRange(-amp, amp));
    }

    private double InputTimeMs()
    {
        double since = (Time.GetTicksUsec() - _lastTickUsec) / 1000.0;
        return _session.NowMs + Math.Min(since, MaxTickMs);
    }

    /// <summary>
    /// Picking: Godot has already mapped the window position through the stretch transform into viewport
    /// space; MakeInputLocal undoes the layout offset, shake and board position, so it holds at any window size.
    /// </summary>
    private int CellUnder(InputEvent ev)
    {
        var local = (InputEventMouse)_board.MakeInputLocal(ev);
        return _board.CellAt(local.Position);
    }

    /// <summary>
    /// Enter / click after the end overlay (or Enter at the target): cash out when allowed; a finished run shows the
    /// run-over screen.
    /// </summary>
    private void Continue()
    {
        if (_session.IsField)
        {
            if (!_session.IsBoardActive) OpenFieldEnd();
            return;
        }
        if (_session.CanCashOut) OpenCashOut();
        else if (_session.Run.IsOver || !_session.Run.IsActive) OpenRunEnd(win: false);
    }

    private void OnBoardStarted()
    {
        _pressCell = -1;
        _fx.Clear();
        _board.OnNewBoard();
        _hud.OnNewBoard(_runSeed);
        ShowEventCard();
        ObserveProfile();
    }

    /// <summary>GAMELOGIC §10.1.4: the event card shows when the board starts (a banner; input is not blocked).</summary>
    private void ShowEventCard()
    {
        if (_session.ActiveEvent is null) return;
        _hud.ShowEventBanner(_session.NowMs);
        _audio.Play(SfxId.EventStart);
    }

    private void Shake(double now, int amp)
    {
        if (!_settings.ScreenShake || _settings.ReduceMotion) return;
        if (now < _shakeUntil && amp < _shakeAmp) return; // a bigger shake is already running
        _shakeAmp = amp;
        _shakeUntil = now + ShakeMs;
    }

    // ---- Dev hooks (smoke test, debugging): not reachable from play ----

    /// <summary>Forces this board's event (before its first command), as if rolled.</summary>
    internal void DevSetEvent(string? id)
    {
        _session.SetEvent(id);
        _hud.ShowEventBanner(_session.NowMs);
    }

    /// <summary>
    /// Dev hook (smoke test): swaps the fresh run board for one of <paramref name="shape"/> before its first command,
    /// then relays out the board and saves, so Continue restores the same shape.
    /// </summary>
    internal void DevSetBoardShape(ChainSweep.Core.Grid.GridShape shape)
    {
        _session.SetBoardShape(shape);
        OnBoardStarted();
        SaveRun();
    }

    /// <summary>Advances game time and shows what happened (gusts, shifts).</summary>
    internal void DevAdvance(double ms) => Handle(_session.Tick(ms), -1);

    // ---- Events → views, FX, audio ------------------------------------------------------------------------

    private void Handle(ReadOnlySpan<DomainEvent> events, int sourceCell) => Handle(events, sourceCell, FieldView.NoTile);

    /// <summary><paramref name="fieldTile"/>: the world tile an Endless Field command was aimed at (score popup).</summary>
    private void Handle(ReadOnlySpan<DomainEvent> events, int sourceCell, Vector2I fieldTile)
    {
        if (events.Length == 0) return;
        if (_session.IsField)
        {
            HandleField(events, fieldTile);
            return;
        }
        double now = _session.NowMs;
        bool scored = false, cascade = false, mine = false, dead = false, tier = false, broke = false, full = false;
        bool flagged = false, unflagged = false, itemFx = false, used = false, rejected = false;
        bool eventStart = false, sandWarn = false, sandGust = false, floodRise = false, aftershock = false, goldVein = false;
        DomainEvent scoredEvent = default;

        for (int i = 0; i < events.Length; i++)
        {
            ref readonly DomainEvent e = ref events[i];
            switch (e.Kind)
            {
                case DomainEventKind.CellRevealed:
                    _board.AnimateReveal(e.Cell, e.Ring, now);
                    cascade |= e.IsCascade;
                    break;
                case DomainEventKind.CellFlagged:
                    _board.AnimateFlag(e.Cell, now);
                    flagged = true;
                    break;
                case DomainEventKind.CellUnflagged:
                    unflagged = true;
                    break;
                case DomainEventKind.MineHit:
                    _board.FlashMine(e.Cell, now);
                    _fx.Explode(_board.Position + _board.CellCenter(e.Cell), now);
                    Shake(now, ShakePx);
                    mine = true;
                    break;
                case DomainEventKind.HeartsChanged:
                    _hud.OnHeartsChanged(e.Hearts, now);
                    HeartFx(e.Hearts, now);
                    break;
                case DomainEventKind.ActionScored:
                    _hud.OnActionScored(_session.LastLedger, e.Score);
                    _items.OnActionScored(_session.LastLedger, now);
                    itemFx |= HasItemRows(_session.LastLedger);
                    scored = true;
                    scoredEvent = e;
                    break;
                case DomainEventKind.ComboChanged:
                    _hud.OnComboChanged(now);
                    break;
                case DomainEventKind.ComboTierReached:
                    _hud.OnTierReached(now);
                    TierFx(e.Combo, now);
                    tier = true;
                    break;
                case DomainEventKind.ComboBroken:
                    _fx.Shatter(HudView.ComboAnchor, Palette.Tier(_session.ComboRules.TierIndex(e.Combo)), now);
                    broke = true;
                    break;
                case DomainEventKind.DeadClick:
                    _board.FlashDeadClick(e.Cell, now);
                    dead = true;
                    break;
                case DomainEventKind.FullClear:
                    _fx.Burst(_board.Position + _board.PixelSize / 2, now);
                    full = true;
                    break;
                case DomainEventKind.BoardEnded:
                    _endedAtMs = now;
                    _board.SetHover(-1);
                    break;
                case DomainEventKind.ItemTriggered:
                    _items.Jiggle(e.Slot, "SAVED", now);
                    itemFx = true;
                    break;
                case DomainEventKind.CellHinted:
                    _board.ShowHint(e.Cell, now, e.DurationMs);
                    _items.Jiggle(e.Slot, "GLOW", now);
                    itemFx = true;
                    break;
                case DomainEventKind.ConsumableUsed:
                    _consumables.OnUsed(e.Slot, now);
                    _fx.Sparkle(ConsumableBarView.SlotCentre(e.Slot), Palette.Ivory, SmallSparkles, now, 12);
                    used = true;
                    break;
                case DomainEventKind.ConsumableRejected:
                    _fx.SpawnText(ConsumableBarView.SlotCentre(e.Slot) + new Vector2(0, 44), RejectText(e.ConsumableResult), Palette.Ivory, now);
                    rejected = true;
                    break;
                case DomainEventKind.RunOver:
                    SaveStore.Delete(); // GAMELOGIC §5.3: a lost run can't be continued
                    RecordRunEnd(abandoned: false);
                    break;
                case DomainEventKind.GoldChanged:
                    _fx.SpawnText(HudView.GoldAnchor, "+$", Palette.Gold, now);
                    _fx.Sparkle(HudView.GoldAnchor - new Vector2(12, 0), Palette.Gold, SmallSparkles, now);
                    break;
                // ---- M5 environment events ----
                case DomainEventKind.EventStarted:
                    _hud.ShowEventBanner(now); // Re-roll Weather swapped it
                    eventStart = true;
                    break;
                case DomainEventKind.EventWarning:
                    _board.ShowWind(now, e.DurationMs);
                    sandWarn = true;
                    break;
                case DomainEventKind.SandFilled:
                    if (!sandGust) _fx.SandStream(new Rect2(_board.Position, _board.PixelSize), now); // one stream per gust
                    sandGust = true;
                    break;
                case DomainEventKind.EventTriggered:
                    if (e.Id == Core.Events.EventDef.FloodId) floodRise = true;
                    else if (e.Id == Core.Events.EventDef.AftershockId)
                    {
                        Shake(now, AftershockShakePx);
                        aftershock = true;
                    }
                    break;
                case DomainEventKind.NumberChanged:
                    _board.FlashNumber(e.Cell, now, e.DurationMs);
                    break;
                case DomainEventKind.GoldVeinDug:
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), "+$" + e.Gold.ToString(CultureInfo.InvariantCulture), Palette.Gold, now);
                    _fx.Sparkle(_board.Position + _board.CellCenter(e.Cell), Palette.Gold, SmallSparkles, now);
                    goldVein = true;
                    break;
                case DomainEventKind.DigBlocked:
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), "UNDER WATER", Palette.WaterLight, now);
                    rejected = true;
                    break;
                // ---- Items+ (GAMELOGIC §8.5–8.9) ----
                case DomainEventKind.FlagWarned:
                    _board.FlashDeadClick(e.Cell, now); // Mind Reader: the wrong flag shakes red
                    _items.Jiggle(e.Slot, "WRONG?", now);
                    itemFx = true;
                    break;
                case DomainEventKind.FlagRejected:
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), "NO FLAGS", Palette.Ash, now);
                    rejected = true;
                    break;
                case DomainEventKind.CellTreasure:
                    _items.Jiggle(e.Slot, "X", now);
                    itemFx = true;
                    break;
                case DomainEventKind.TreasureFound:
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), "TREASURE +$" + e.Gold.ToString(CultureInfo.InvariantCulture), Palette.Gold, now);
                    _fx.Sparkle(_board.Position + _board.CellCenter(e.Cell), Palette.Gold, TierSparkles, now);
                    goldVein = true;
                    break;
                case DomainEventKind.CharmTriggered:
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), CharmText(e), CharmColor(e.Id), now);
                    _fx.Sparkle(_board.Position + _board.CellCenter(e.Cell), CharmColor(e.Id), SmallSparkles, now);
                    itemFx = true;
                    break;
                case DomainEventKind.MinesCounted:
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), e.Number.ToString(CultureInfo.InvariantCulture) + (e.Number == 1 ? " MINE" : " MINES"), Palette.Ivory, now);
                    break;
                case DomainEventKind.MineRestored:
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), "UNDONE", Palette.Mint, now);
                    break;
                case DomainEventKind.ComboRefilled:
                    _hud.OnComboChanged(now);
                    break;
                case DomainEventKind.ShiftWarning:
                    // Seismograph: a warning near the mine that will move (the text sits over its area).
                    _fx.SpawnText(_board.Position + _board.CellCenter(e.Cell), "QUAKE", Palette.Sand, now);
                    break;
            }
        }

        if (scored && sourceCell >= 0)
        {
            var ledger = _session.LastLedger;
            _fx.SpawnScore(_board.Position + _board.CellCenter(sourceCell),
                "+" + Num(ledger.Chips), "x" + Num(ledger.Mult), HudView.ChipsAnchor, HudView.MultAnchor, now);
        }

        // One sound per kind per command; combo notes climb the scale (ARTSTYLE §10).
        if (mine) _audio.Play(SfxId.MineHit);
        if (scored)
            _audio.PlayCombo(scoredEvent.Action == Core.Scoring.ActionKind.Chord ? SfxId.Chord : SfxId.Dig, scoredEvent.Combo);
        if (cascade) _audio.Play(SfxId.Cascade);
        if (flagged) _audio.Play(SfxId.Flag);
        if (unflagged) _audio.Play(SfxId.Unflag);
        if (dead) _audio.Play(SfxId.DeadClick);
        if (broke && !mine) _audio.Play(SfxId.ComboBreak); // a mine already has its own thump
        if (tier) _audio.Play(SfxId.ComboTier);
        if (full) _audio.Play(SfxId.FullClear);
        if (itemFx) _audio.Play(SfxId.ItemTrigger);
        if (used) _audio.Play(SfxId.Consumable);
        if (rejected) _audio.Play(SfxId.Error);
        if (eventStart) _audio.Play(SfxId.EventStart);
        if (sandWarn) _audio.Play(SfxId.SandWarning);
        if (sandGust) _audio.Play(SfxId.SandGust);
        if (floodRise) _audio.Play(SfxId.FloodRise);
        if (aftershock) _audio.Play(SfxId.Aftershock);
        if (goldVein) _audio.Play(SfxId.GoldVein);
    }

    /// <summary>
    /// The Endless Field's events: cells in events are loaded resident cells, mapped to world tiles here (their chunks
    /// are loaded while the command's events are read).
    /// </summary>
    private void HandleField(ReadOnlySpan<DomainEvent> events, Vector2I source)
    {
        double now = _session.NowMs;
        var grid = _session.Field.Grid;
        bool scored = false, cascade = false, mine = false, tier = false, broke = false, flagged = false, unflagged = false;
        bool itemFx = false, used = false, rejected = false, cache = false, dead = false;
        DomainEvent scoredEvent = default;
        for (int i = 0; i < events.Length; i++)
        {
            ref readonly DomainEvent e = ref events[i];
            switch (e.Kind)
            {
                case DomainEventKind.CellRevealed:
                {
                    var (x, y) = grid.Coords(e.Cell);
                    _fieldView.AnimateReveal(x, y, e.Ring, now);
                    cascade |= e.IsCascade;
                    break;
                }
                case DomainEventKind.CellFlagged: flagged = true; break;
                case DomainEventKind.CellUnflagged: unflagged = true; break;
                case DomainEventKind.MineHit:
                {
                    var (x, y) = grid.Coords(e.Cell);
                    _fieldView.FlashMine(x, y, now);
                    _fx.Explode(_fieldView.Position + _fieldView.TileCenter(x, y), now);
                    Shake(now, ShakePx);
                    mine = true;
                    break;
                }
                case DomainEventKind.HeartsChanged:
                    _hud.OnHeartsChanged(e.Hearts, now);
                    HeartFx(e.Hearts, now);
                    break;
                case DomainEventKind.ActionScored:
                    _hud.OnActionScored(_session.LastLedger, e.Score);
                    _items.OnActionScored(_session.LastLedger, now);
                    itemFx |= HasItemRows(_session.LastLedger);
                    scored = true;
                    scoredEvent = e;
                    break;
                case DomainEventKind.ComboChanged: _hud.OnComboChanged(now); break;
                case DomainEventKind.ComboTierReached:
                    _hud.OnTierReached(now);
                    TierFx(e.Combo, now);
                    tier = true;
                    break;
                case DomainEventKind.ComboBroken:
                    _fx.Shatter(HudView.ComboAnchor, Palette.Tier(_session.ComboRules.TierIndex(e.Combo)), now);
                    broke = true;
                    break;
                case DomainEventKind.DeadClick: dead = true; break;
                case DomainEventKind.BoardEnded:
                    _endedAtMs = now;
                    _fieldView.SetHover(FieldView.NoTile);
                    break;
                case DomainEventKind.ItemTriggered:
                    _items.Jiggle(e.Slot, "SAVED", now);
                    itemFx = true;
                    break;
                case DomainEventKind.CellHinted:
                    _items.Jiggle(e.Slot, "GLOW", now);
                    itemFx = true;
                    break;
                case DomainEventKind.ConsumableUsed:
                    _consumables.OnUsed(e.Slot, now);
                    _fx.Sparkle(ConsumableBarView.SlotCentre(e.Slot), Palette.Ivory, SmallSparkles, now, 12);
                    used = true;
                    break;
                case DomainEventKind.ConsumableRejected:
                    _fx.SpawnText(ConsumableBarView.SlotCentre(e.Slot) + new Vector2(0, 44), RejectText(e.ConsumableResult), Palette.Ivory, now);
                    rejected = true;
                    break;
                case DomainEventKind.CacheFound:
                {
                    var (x, y) = grid.Coords(e.Cell);
                    _fx.SpawnText(_fieldView.Position + _fieldView.TileCenter(x, y), "CACHE!", Palette.Gold, now);
                    _fx.Sparkle(_fieldView.Position + _fieldView.TileCenter(x, y), Palette.Gold, TierSparkles, now);
                    cache = true;
                    break;
                }
                case DomainEventKind.CachePicked:
                    _items.Jiggle(e.Slot, "NEW", now);
                    break;
                case DomainEventKind.CacheRejected:
                    rejected = true;
                    break;
                case DomainEventKind.RunOver:
                    SaveStore.DeleteField(); // a finished field can't be continued
                    break;
            }
        }
        if (scored && source != FieldView.NoTile)
        {
            var ledger = _session.LastLedger;
            _fx.SpawnScore(_fieldView.Position + _fieldView.TileCenter(source.X, source.Y),
                "+" + Num(ledger.Chips), "x" + Num(ledger.Mult), HudView.ChipsAnchor, HudView.MultAnchor, now);
        }
        if (mine) _audio.Play(SfxId.MineHit);
        if (scored) _audio.PlayCombo(scoredEvent.Action == Core.Scoring.ActionKind.Chord ? SfxId.Chord : SfxId.Dig, scoredEvent.Combo);
        if (cascade) _audio.Play(SfxId.Cascade);
        if (flagged) _audio.Play(SfxId.Flag);
        if (unflagged) _audio.Play(SfxId.Unflag);
        if (dead) _audio.Play(SfxId.DeadClick);
        if (broke && !mine) _audio.Play(SfxId.ComboBreak);
        if (tier) _audio.Play(SfxId.ComboTier);
        if (itemFx) _audio.Play(SfxId.ItemTrigger);
        if (used) _audio.Play(SfxId.Consumable);
        if (rejected) _audio.Play(SfxId.Error);
        if (cache) _audio.Play(SfxId.GoldVein);
        _cachePanel.Sync(_session);
    }

    // Presentation-only particle counts for FxPool.Sparkle (not rules, so not in tuning.json).
    private const int TierSparkles = 16;
    private const int SmallSparkles = 10;

    /// <summary>Tier up: a sparkle at the combo number and fireworks over the bar, one more rocket per tier.</summary>
    private void TierFx(int combo, double now)
    {
        int tier = _session.ComboRules.TierIndex(combo);
        var color = Palette.Tier(tier);
        _fx.Sparkle(HudView.ComboAnchor, color, TierSparkles, now, 10);
        _fx.Fireworks(HudView.ComboBarRect, color, tier + 1, now);
    }

    /// <summary>A lost heart breaks into shards; a gained one (Spare Heart) sparkles. Tracks the last count shown.</summary>
    private void HeartFx(int hearts, double now)
    {
        if (hearts < _fxHearts) _fx.HeartShards(HudView.HeartAnchor(hearts), now);
        else if (hearts > _fxHearts && _fxHearts >= 0) _fx.Sparkle(HudView.HeartAnchor(hearts - 1), Palette.Heart, SmallSparkles, now);
        _fxHearts = hearts;
    }

    private static bool HasItemRows(Core.Scoring.Ledger l)
    {
        foreach (var e in l.Entries) if (e.Slot >= 0) return true;
        return false;
    }

    private static string RejectText(ConsumableResult r) => r switch
    {
        ConsumableResult.NoTarget => "AIM AT A TILE",
        ConsumableResult.NothingToReveal => "NOTHING THERE",
        ConsumableResult.TooEarly => "DIG FIRST",
        ConsumableResult.MaxLevel => "MAX LEVEL",
        ConsumableResult.NothingToUndo => "NOTHING TO UNDO",
        ConsumableResult.AlreadyActive => "ALREADY ACTIVE",
        ConsumableResult.BoardNotActive => "BOARD OVER",
        ConsumableResult.NoEvent => "NO EVENT TO REPLACE",
        ConsumableResult.TooLate => "ONLY BEFORE THE FIRST DIG",
        ConsumableResult.BossEvent => "BOSS EVENTS STAY",
        _ => "EMPTY",
    };

    private static string Num(double v) => v.ToString("#,0.##", CultureInfo.InvariantCulture);

    /// <summary>GAMELOGIC §8.8: the charm's pop-up text.</summary>
    private static string CharmText(in DomainEvent e) => e.Id switch
    {
        "charm_gold" => "+$" + e.Gold.ToString(CultureInfo.InvariantCulture),
        "charm_glass" => e.Number != 0 ? "SHATTER!" : "GLASS",
        "charm_echo" => "ECHO",
        "charm_lucky" => "LUCKY!",
        "charm_steel" => "STEEL",
        _ => "CHARM",
    };

    public static Color CharmColor(string? id) => id switch
    {
        "charm_gold" => Palette.Gold,
        "charm_glass" => Palette.WaterLight,
        "charm_echo" => Palette.Chip,
        "charm_lucky" => Palette.Mint,
        _ => Palette.StoneLight,
    };
}
