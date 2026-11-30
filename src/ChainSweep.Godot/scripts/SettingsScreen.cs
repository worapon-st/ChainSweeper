using System;
using System.Globalization;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Settings (ARTSTYLE §5, §9, §10, §12) in four groups, two columns: AUDIO (master, music, SFX volume), VIDEO (window
/// scale — integer multiples of the base only, ARTSTYLE §2 — fullscreen, CRT), ACCESSIBILITY (colour-blind preset,
/// high-contrast tiles, reduce motion, screen shake, flashing, animation speed) and CONTROLS (left-handed mouse, one
/// rebind button per <see cref="KeyAction"/>: click it, then press a key; Esc cancels). Edits the shared
/// <see cref="GameSettings"/> in place and raises <see cref="Changed"/>; Main applies and saves.
/// </summary>
public sealed partial class SettingsScreen : Control
{
    public event Action? Changed;
    public event Action? BackPressed;

    // Indexed by KeyAction (Consumable 4 was appended last).
    private static readonly string[] ActionNames = { "Consumable 1", "Consumable 2", "Consumable 3", "Ledger (hold)", "New run", "Cash out", "Consumable 4" };

    private GameSettings _s = new();
    private bool _syncing;
    private HSlider _master = null!, _music = null!, _sfx = null!;
    private OptionButton _scale = null!, _speed = null!, _colorBlind = null!;
    private CheckButton _fullscreen = null!, _crt = null!, _shake = null!, _reduceMotion = null!, _flashing = null!;
    private CheckButton _highContrast = null!, _leftHanded = null!;
    private readonly Button[] _bind = new Button[Enum.GetValues<KeyAction>().Length];
    private Button _back = null!;
    private ColorRect _dim = null!;

    /// <summary>The action waiting for a key, or null (smoke test).</summary>
    public KeyAction? Listening { get; private set; }

    public override void _Ready()
    {
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        Theme = UiTheme.Get(); // a Node2D parent breaks theme inheritance from the window
        _dim = UiTheme.MakeDim(new Color(Palette.FeltDark, 0.8f));
        AddChild(_dim);
        var box = UiTheme.MakeCentredPanel(this, 820);
        box.AddThemeConstantOverride("separation", 6);
        box.AddChild(new Label { Text = "SETTINGS", HorizontalAlignment = HorizontalAlignment.Center });

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 28);
        box.AddChild(columns);
        var left = Column(columns);
        var right = Column(columns);

        Header(left, "AUDIO");
        _master = Slider(left, "Master volume", v => _s.MasterVolume = v);
        _music = Slider(left, "Music volume", v => _s.MusicVolume = v);
        _sfx = Slider(left, "SFX volume", v => _s.SfxVolume = v);
        Header(left, "VIDEO");
        _scale = Option(left, "Window size", i => _s.WindowScale = i); // item id = scale, 0 = auto
        _fullscreen = Toggle(left, "Fullscreen (F11)", v => _s.Fullscreen = v);
        _crt = Toggle(left, "CRT effect", v => _s.Crt = v);
        Header(left, "CONTROLS");
        _leftHanded = Toggle(left, "Left-handed mouse", v => _s.LeftHanded = v);

        Header(right, "ACCESSIBILITY");
        _colorBlind = Option(right, "Colour-blind", i => _s.ColorBlind = i);
        for (int i = 0; i < Palette.ColorBlindNames.Length; i++) _colorBlind.AddItem(Palette.ColorBlindNames[i], i);
        _highContrast = Toggle(right, "High-contrast tiles", v => _s.HighContrast = v);
        _reduceMotion = Toggle(right, "Reduce motion", v => _s.ReduceMotion = v);
        _shake = Toggle(right, "Screen shake", v => _s.ScreenShake = v);
        _flashing = Toggle(right, "Flashing", v => _s.Flashing = v);
        _speed = Option(right, "Animation speed", i => _s.AnimationSpeedIndex = i);
        for (int i = 0; i < GameSettings.AnimationSpeeds.Length; i++)
            _speed.AddItem("x" + GameSettings.AnimationSpeeds[i].ToString("0.#", CultureInfo.InvariantCulture), i);

        // Key bindings under the left column's CONTROLS header, three per row: with Consumable 4 (Items+) two per row
        // pushed RESET KEYS / BACK below the 540 px screen.
        var keys = new GridContainer { Columns = 6 };
        keys.AddThemeConstantOverride("h_separation", 8);
        keys.AddThemeConstantOverride("v_separation", 4);
        box.AddChild(keys);
        foreach (KeyAction a in Enum.GetValues<KeyAction>())
        {
            var l = new Label { Text = ActionNames[(int)a], CustomMinimumSize = new Vector2(110, 0), ThemeTypeVariation = UiTheme.DimLabel };
            UiTheme.SetFontSize(l, 11);
            keys.AddChild(l);
            var b = new Button { Name = "Bind" + a, CustomMinimumSize = new Vector2(140, 0), FocusMode = FocusModeEnum.All };
            var action = a;
            b.Pressed += () => StartListening(action);
            keys.AddChild(b);
            _bind[(int)a] = b;
        }

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 12);
        box.AddChild(row);
        var reset = UiTheme.MakeButton("RESET KEYS");
        reset.Name = "ResetKeys";
        reset.Pressed += () =>
        {
            _s.ResetKeys();
            SyncKeys();
            Raise();
        };
        row.AddChild(reset);
        _back = UiTheme.MakeButton("BACK", primary: true);
        _back.Pressed += () => BackPressed?.Invoke();
        row.AddChild(_back);
    }

    private static VBoxContainer Column(HBoxContainer parent)
    {
        var grid = new VBoxContainer();
        grid.AddThemeConstantOverride("separation", 4);
        parent.AddChild(grid);
        return grid;
    }

    private static void Header(VBoxContainer col, string text)
    {
        var l = new Label { Text = text, ThemeTypeVariation = UiTheme.DimLabel };
        UiTheme.SetFontSize(l, 11);
        col.AddChild(l);
    }

    /// <param name="maxScale">Largest integer window scale that fits this screen.</param>
    /// <param name="overGame">Dim the paused board behind; on the home screen the felt shows instead.</param>
    public void Open(GameSettings settings, int maxScale, bool overGame)
    {
        _s = settings;
        _syncing = true;
        Listening = null;
        _master.Value = settings.MasterVolume;
        _music.Value = settings.MusicVolume;
        _sfx.Value = settings.SfxVolume;
        _scale.Clear();
        _scale.AddItem("Auto (x" + maxScale.ToString(CultureInfo.InvariantCulture) + ")", 0);
        for (int k = 1; k <= maxScale; k++)
            _scale.AddItem("x" + k.ToString(CultureInfo.InvariantCulture) + "  " +
                           (WindowFit.BaseWidth * k).ToString(CultureInfo.InvariantCulture) + "x" +
                           (WindowFit.BaseHeight * k).ToString(CultureInfo.InvariantCulture), k);
        _scale.Select(_scale.GetItemIndex(Mathf.Clamp(settings.WindowScale, 0, maxScale)));
        _scale.Disabled = settings.Fullscreen;
        _fullscreen.ButtonPressed = settings.Fullscreen;
        _crt.ButtonPressed = settings.Crt;
        _shake.ButtonPressed = settings.ScreenShake;
        _reduceMotion.ButtonPressed = settings.ReduceMotion;
        _flashing.ButtonPressed = settings.Flashing;
        _speed.Select(_speed.GetItemIndex(settings.AnimationSpeedIndex));
        _colorBlind.Select(_colorBlind.GetItemIndex(settings.ColorBlind));
        _highContrast.ButtonPressed = settings.HighContrast;
        _leftHanded.ButtonPressed = settings.LeftHanded;
        SyncKeys();
        _syncing = false;
        _dim.Visible = overGame;
        Show();
        _back.GrabFocus();
    }

    /// <summary>F11 while this screen is open: keep the checkbox in sync.</summary>
    public void SyncFullscreen()
    {
        _syncing = true;
        _fullscreen.ButtonPressed = _s.Fullscreen;
        _scale.Disabled = _s.Fullscreen;
        _syncing = false;
    }

    private void SyncKeys()
    {
        foreach (KeyAction a in Enum.GetValues<KeyAction>())
            _bind[(int)a].Text = OS.GetKeycodeString(_s.KeyFor(a)).ToUpperInvariant();
    }

    private void StartListening(KeyAction a)
    {
        Listening = a;
        SyncKeys();
        _bind[(int)a].Text = "PRESS A KEY";
    }

    /// <summary>While a rebind button waits: the next key binds (Esc cancels; F11 stays the fullscreen key).</summary>
    public override void _Input(InputEvent ev)
    {
        if (Listening is not { } a || !Visible || ev is not InputEventKey { Pressed: true, Echo: false } key || key.Keycode == Key.F11) return;
        GetViewport().SetInputAsHandled();
        Listening = null;
        if (key.Keycode != Key.Escape && _s.Bind(a, key.Keycode)) Raise();
        SyncKeys();
        _bind[(int)a].GrabFocus();
    }

    private void Raise()
    {
        if (_syncing) return;
        _scale.Disabled = _s.Fullscreen;
        Changed?.Invoke();
    }

    /// <summary>Control name from its label ("High-contrast tiles" → "OptHighcontrasttiles"), for the smoke test.</summary>
    private static string OptName(string label)
    {
        var sb = new System.Text.StringBuilder("Opt");
        foreach (char ch in label) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }

    private static void RowLabel(Control row, string text) =>
        row.AddChild(new Label { Text = text, CustomMinimumSize = new Vector2(170, 0) });

    private HBoxContainer Row(VBoxContainer col, string label)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        col.AddChild(row);
        RowLabel(row, label);
        return row;
    }

    private HSlider Slider(VBoxContainer col, string label, Action<float> set)
    {
        var s = new HSlider
        {
            Name = OptName(label),
            MinValue = 0, MaxValue = 1, Step = 0.05,
            CustomMinimumSize = new Vector2(190, 24),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        s.ValueChanged += v => { if (_syncing) return; set((float)v); Raise(); };
        Row(col, label).AddChild(s);
        return s;
    }

    private CheckButton Toggle(VBoxContainer col, string label, Action<bool> set)
    {
        var c = new CheckButton { Name = OptName(label) };
        c.Toggled += v => { if (_syncing) return; set(v); Raise(); };
        Row(col, label).AddChild(c);
        return c;
    }

    private OptionButton Option(VBoxContainer col, string label, Action<int> set)
    {
        var o = new OptionButton { Name = OptName(label), CustomMinimumSize = new Vector2(190, 0) };
        o.ItemSelected += index => { if (_syncing) return; set(o.GetItemId((int)index)); Raise(); };
        Row(col, label).AddChild(o);
        return o;
    }
}
