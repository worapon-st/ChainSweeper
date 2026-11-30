using System;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// Esc pause (GAMELOGIC §3): Main stops feeding game time (Tick(0)), so the combo timer and cooldowns freeze.
/// Shows the seed (GAMELOGIC §14). The board stays visible behind the dim: only Fog/Eclipse hide it (M5).
/// </summary>
public sealed partial class PauseMenu : Control
{
    public event Action? ResumePressed;
    public event Action? SettingsPressed;
    public event Action? HomePressed;

    private Button _resume = null!;
    private Label _seed = null!;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        AddChild(UiTheme.MakeDim(new Color(Palette.FeltDark, 0.8f)));
        var box = UiTheme.MakeCentredPanel(this, 280);

        box.AddChild(new Label { Text = "PAUSED", HorizontalAlignment = HorizontalAlignment.Center });
        _seed = new Label { ThemeTypeVariation = UiTheme.DimLabel, HorizontalAlignment = HorizontalAlignment.Center };
        UiTheme.SetFontSize(_seed, 12);
        box.AddChild(_seed);
        _resume = UiTheme.MakeButton("RESUME", primary: true);
        _resume.Pressed += () => ResumePressed?.Invoke();
        box.AddChild(_resume);
        var settings = UiTheme.MakeButton("SETTINGS");
        settings.Pressed += () => SettingsPressed?.Invoke();
        box.AddChild(settings);
        var home = UiTheme.MakeButton("HOME");
        home.Pressed += () => HomePressed?.Invoke();
        box.AddChild(home);
    }

    public void Open(string seedText)
    {
        _seed.Text = seedText;
        Show();
        _resume.GrabFocus();
    }
}
