using System;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Title screen (ARTSTYLE §6 "Main menu", trimmed to what exists: Continue / Play / Endless Field / Leaderboard /
/// Collection / History / Settings / Quit; Daily arrives with M10). Logo centre-top on the felt background. CONTINUE
/// shows only when a run save exists, CONTINUE FIELD only when an Endless Field save exists; PLAY opens Run Setup (M7)
/// for a new run, ENDLESS FIELD starts a new field (M8).
/// </summary>
public sealed partial class HomeScreen : Control
{
    public event Action? ContinuePressed;
    public event Action? PlayPressed;
    public event Action? SettingsPressed;
    public event Action? CollectionPressed;
    public event Action? HistoryPressed;
    public event Action? QuitPressed;
    public event Action? EndlessPressed;
    public event Action? ContinueFieldPressed;
    public event Action? LeaderboardPressed;

    private Button _continue = null!;
    private Button _play = null!;
    private Button _endless = null!;
    private Button _continueField = null!;
    private VBoxContainer _main = null!;
    private VBoxContainer _field = null!;
    private bool _hasFieldSave;

    /// <summary>True while the CONTINUE FIELD / NEW FIELD choice is open (Esc closes it).</summary>
    public bool FieldMenuOpen => _field.Visible;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        MouseFilter = MouseFilterEnum.Ignore;

        var title = new Label
        {
            Text = "CHAIN SWEEP",
            ThemeTypeVariation = UiTheme.TitleLabel,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(0, 60),
            Size = new Vector2(WindowFit.BaseWidth, 60),
        };
        AddChild(title);
        var tagline = new Label
        {
            Text = "Minesweeper, but every click is a Chips x Mult hand.",
            ThemeTypeVariation = UiTheme.DimLabel,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(0, 128),
            Size = new Vector2(WindowFit.BaseWidth, 24),
        };
        AddChild(tagline);

        // One centred column. With a run save it holds 8 buttons (CONTINUE … QUIT): 8 × 39 + 7 × 4 = 340 px from
        // y 164 ends at 504, above the key hint at 516. The field choice lives in its own small menu so the main
        // column never grows past that.
        _main = MakeColumn();
        _continue = Add(_main, "CONTINUE", "HomeContinue", () => ContinuePressed?.Invoke(), primary: true);
        _play = Add(_main, "PLAY", "HomePlay", () => PlayPressed?.Invoke(), primary: true);
        _endless = Add(_main, "ENDLESS FIELD", "HomeEndless", OnEndless);
        Add(_main, "LEADERBOARD", "HomeLeaderboard", () => LeaderboardPressed?.Invoke());
        Add(_main, "COLLECTION", "HomeCollection", () => CollectionPressed?.Invoke());
        Add(_main, "HISTORY", "HomeHistory", () => HistoryPressed?.Invoke());
        Add(_main, "SETTINGS", "HomeSettings", () => SettingsPressed?.Invoke());
        Add(_main, "QUIT", "HomeQuit", () => QuitPressed?.Invoke());

        // ENDLESS FIELD with a field save on disk: continue it or start a new one.
        _field = MakeColumn();
        _field.Visible = false;
        var fieldLabel = new Label
        {
            Text = "ENDLESS FIELD",
            ThemeTypeVariation = UiTheme.DimLabel,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _field.AddChild(fieldLabel);
        _continueField = Add(_field, "CONTINUE FIELD", "HomeContinueField", () => ContinueFieldPressed?.Invoke(), primary: true);
        Add(_field, "NEW FIELD", "HomeNewField", () => EndlessPressed?.Invoke());
        Add(_field, "BACK", "HomeFieldBack", CloseFieldMenu);

        var hint = new Label
        {
            Text = "LMB dig / chord    RMB flag    hold Tab: ledger    Esc: pause",
            ThemeTypeVariation = UiTheme.DimLabel,
            HorizontalAlignment = HorizontalAlignment.Center,
            Position = new Vector2(0, 516),
            Size = new Vector2(WindowFit.BaseWidth, 20),
        };
        UiTheme.SetFontSize(hint, 12);
        AddChild(hint);
    }

    public void Open(bool canContinue, bool canContinueField = false)
    {
        _continue.Visible = canContinue;
        _hasFieldSave = canContinueField;
        // PLAY stays primary only when there is nothing to continue (one gold button at a time).
        _play.ThemeTypeVariation = canContinue ? "" : UiTheme.PrimaryButton;
        _field.Visible = false;
        _main.Visible = true;
        Show();
        (canContinue ? _continue : _play).GrabFocus();
    }

    public void CloseFieldMenu()
    {
        _field.Visible = false;
        _main.Visible = true;
        _endless.GrabFocus();
    }

    private void OnEndless()
    {
        if (!_hasFieldSave)
        {
            EndlessPressed?.Invoke();
            return;
        }
        _main.Visible = false;
        _field.Visible = true;
        _continueField.GrabFocus();
    }

    private VBoxContainer MakeColumn()
    {
        var box = new VBoxContainer
        {
            Position = new Vector2((WindowFit.BaseWidth - 220) / 2, 164),
            Size = new Vector2(220, 0),
        };
        box.AddThemeConstantOverride("separation", 4);
        AddChild(box);
        return box;
    }

    private static Button Add(VBoxContainer box, string text, string name, Action pressed, bool primary = false)
    {
        var b = UiTheme.MakeButton(text, primary);
        b.Name = name;
        b.Pressed += pressed;
        box.AddChild(b);
        return b;
    }
}
