using System;
using System.Globalization;
using System.Text;
using ChainSweep.Core.Content;
using ChainSweep.Core.Meta;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M7 Run Setup (ARTSTYLE §6 "Run setup"): pick a kit (◀ ▶) and a stake (chips), optionally type a seed (an unscored
/// run, GAMELOGIC §14), and — after three early losses in a row — accept or decline the Gentle seed (GAMELOGIC §11.2:
/// offered, never forced; off by default). Locked kits and stakes stay visible with their unlock hint and can't start.
/// Reads the profile; Main applies the answer and starts the run.
/// </summary>
public sealed partial class RunSetupScreen : Control
{
    /// <summary>Kit id, stake id, the typed seed (null = random) and whether the Gentle seed was accepted.</summary>
    public event Action<string, string, ulong?, bool>? StartPressed;
    public event Action? BackPressed;

    private ContentDb _content = null!;
    private ProfileRules _rules = null!;
    private Profile _profile = null!;
    private double _gentleMs;
    private int _kit;
    private int _stake;

    private Label _kitName = null!;
    private Label _kitText = null!;
    private Label _kitLock = null!;
    private Button[] _stakeButtons = Array.Empty<Button>();
    private Label _stakeText = null!;
    private Label _stakeLock = null!;
    private LineEdit _seed = null!;
    private Label _seedNote = null!;
    private VBoxContainer _gentleBox = null!;
    private CheckButton _gentle = null!;
    private Button _start = null!;

    public string KitId => _content.KitList[_kit].Id;
    public string StakeId => _content.StakeList[_stake].Id;
    public bool GentleShown => _gentleBox.Visible;

    public void Bind(ContentDb content, ProfileRules rules, double gentleComboWindowMs)
    {
        _content = content;
        _rules = rules;
        _gentleMs = gentleComboWindowMs;
    }

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        AddChild(UiTheme.MakeDim(Palette.FeltDark));
        var box = UiTheme.MakeCentredPanel(this, 560);
        box.AddChild(new Label { Text = "NEW RUN", HorizontalAlignment = HorizontalAlignment.Center });

        box.AddChild(Dim("KIT"));
        var kitRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        kitRow.AddThemeConstantOverride("separation", 12);
        box.AddChild(kitRow);
        var prev = Small("<", "SetupKitPrev");
        prev.Pressed += () => StepKit(-1);
        kitRow.AddChild(prev);
        _kitName = new Label { Name = "SetupKitName", HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(240, 0) };
        _kitName.AddThemeColorOverride("font_color", Palette.Gold);
        kitRow.AddChild(_kitName);
        var next = Small(">", "SetupKitNext");
        next.Pressed += () => StepKit(1);
        kitRow.AddChild(next);
        _kitText = Body();
        box.AddChild(_kitText);
        _kitLock = Body();
        _kitLock.AddThemeColorOverride("font_color", Palette.Mult);
        box.AddChild(_kitLock);

        box.AddChild(Dim("STAKE"));
        var stakeRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        stakeRow.AddThemeConstantOverride("separation", 4);
        box.AddChild(stakeRow);
        _stakeText = Body();
        _stakeLock = Body();
        _stakeLock.AddThemeColorOverride("font_color", Palette.Mult);
        box.AddChild(_stakeText);
        box.AddChild(_stakeLock);
        _stakeRow = stakeRow;

        box.AddChild(Dim("SEED"));
        _seed = new LineEdit
        {
            Name = "SetupSeed",
            PlaceholderText = "random (or type a hex seed: unscored)",
            MaxLength = 16,
            CustomMinimumSize = new Vector2(320, 0),
        };
        _seed.TextChanged += _ => Refresh();
        box.AddChild(_seed);
        _seedNote = Body();
        box.AddChild(_seedNote);

        _gentleBox = new VBoxContainer { Name = "SetupGentleBox", Visible = false };
        box.AddChild(_gentleBox);
        var offer = Body();
        offer.Name = "SetupGentleOffer";
        offer.AddThemeColorOverride("font_color", Palette.Mint);
        _gentleBox.AddChild(offer);
        _gentle = new CheckButton { Name = "SetupGentle", Text = "GENTLE SEED", FocusMode = FocusModeEnum.All };
        _gentleBox.AddChild(_gentle);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 12);
        box.AddChild(buttons);
        var back = UiTheme.MakeButton("BACK");
        back.Name = "SetupBack";
        back.CustomMinimumSize = new Vector2(160, 0);
        back.Pressed += () => BackPressed?.Invoke();
        buttons.AddChild(back);
        _start = UiTheme.MakeButton("START", primary: true);
        _start.Name = "SetupStart";
        _start.CustomMinimumSize = new Vector2(160, 0);
        _start.Pressed += OnStart;
        buttons.AddChild(_start);
    }

    private HBoxContainer _stakeRow = null!;

    /// <summary>Shows the screen for <paramref name="profile"/>, keeping the last kit and stake picked.</summary>
    public void Open(Profile profile)
    {
        _profile = profile;
        if (_stakeButtons.Length != _content.StakeList.Count)
        {
            foreach (var b in _stakeButtons) b.QueueFree();
            _stakeButtons = new Button[_content.StakeList.Count];
            for (int i = 0; i < _stakeButtons.Length; i++)
            {
                int level = i;
                var b = Small(_content.StakeList[i].Name.ToUpperInvariant(), "SetupStake" + i.ToString(CultureInfo.InvariantCulture));
                b.ToggleMode = true;
                UiTheme.SetFontSize(b, 11);
                b.Pressed += () => { _stake = level; Refresh(); };
                _stakeRow.AddChild(b);
                _stakeButtons[i] = b;
            }
        }
        bool offered = _rules.IsGentleOffered(profile);
        _gentleBox.Visible = offered;
        _gentle.ButtonPressed = false; // never forced: the player opts in
        if (offered)
        {
            var offer = (Label)_gentleBox.GetChild(0);
            offer.Text = "Tough few runs. Try a Gentle seed? One run with +" +
                         (_gentleMs / 1000).ToString("0.#", CultureInfo.InvariantCulture) +
                         " s on the combo window, marked with a leaf in history.";
        }
        Refresh();
        Show();
        _start.GrabFocus();
    }

    /// <summary>Smoke test: select a kit / stake by id as if clicked.</summary>
    internal void Select(string kitId, string stakeId)
    {
        for (int i = 0; i < _content.KitList.Count; i++) if (_content.KitList[i].Id == kitId) _kit = i;
        for (int i = 0; i < _content.StakeList.Count; i++) if (_content.StakeList[i].Id == stakeId) _stake = i;
        Refresh();
    }

    private void StepKit(int d)
    {
        int n = _content.KitList.Count;
        _kit = ((_kit + d) % n + n) % n;
        Refresh();
    }

    private bool TryParseSeed(out ulong? seed)
    {
        string text = _seed.Text.Trim();
        seed = null;
        if (text.Length == 0) return true;
        if (!ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong v)) return false;
        seed = v;
        return true;
    }

    private void Refresh()
    {
        if (_profile is null) return;
        var kit = _content.KitList[_kit];
        bool kitOk = _rules.IsKitUnlocked(_profile, kit.Id);
        _kitName.Text = kit.Name.ToUpperInvariant();
        _kitText.Text = kit.Text;
        _kitLock.Text = kitOk ? "" : "LOCKED: " + kit.UnlockText;

        bool stakeOk = _rules.IsStakeUnlocked(_profile, kit.Id, _stake);
        for (int i = 0; i < _stakeButtons.Length; i++)
        {
            bool open = _rules.IsStakeUnlocked(_profile, kit.Id, i);
            _stakeButtons[i].SetPressedNoSignal(i == _stake);
            _stakeButtons[i].Modulate = open ? Colors.White : new Color(1, 1, 1, 0.45f);
            _stakeButtons[i].TooltipText = open ? _content.StakeList[i].Text : "Locked: " + _rules.StakeUnlockText(i);
        }
        // Stakes stack downward (GAMELOGIC §11.2): list every rule in force.
        var sb = new StringBuilder();
        for (int i = 1; i <= _stake; i++)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(_content.StakeList[i].Name).Append(": ").Append(_content.StakeList[i].Text);
        }
        _stakeText.Text = _stake == 0 ? _content.StakeList[0].Text : sb.ToString();
        _stakeLock.Text = stakeOk ? "" : "LOCKED: " + _rules.StakeUnlockText(_stake);

        bool seedOk = TryParseSeed(out var seed);
        _seedNote.Text = !seedOk ? "Seeds are hex digits (0-9, A-F)."
            : seed is null ? "" : "Typed seed: this run is unscored and counts for nothing.";
        _start.Disabled = !kitOk || !stakeOk || !seedOk;
    }

    private void OnStart()
    {
        if (_start.Disabled || !TryParseSeed(out var seed)) return;
        StartPressed?.Invoke(KitId, StakeId, seed, _gentleBox.Visible && _gentle.ButtonPressed);
    }

    private static Label Dim(string text) => new() { Text = text, ThemeTypeVariation = UiTheme.DimLabel };

    private static Label Body()
    {
        var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(520, 0) };
        UiTheme.SetFontSize(l, 12);
        return l;
    }

    private static Button Small(string text, string name)
    {
        var b = new Button { Text = text, Name = name, FocusMode = FocusModeEnum.All };
        return b;
    }
}
