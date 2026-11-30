using System;
using System.Globalization;
using ChainSweep.Core;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M8 end of an Endless Field: score, distance, max combo, chunks explored and what the leaderboard said about the
/// submission (accepted with its rank, or the validator's reason). Buttons only raise events.
/// </summary>
public sealed partial class FieldEndScreen : Control
{
    public event Action? NewFieldPressed;
    public event Action? LeaderboardPressed;
    public event Action? HomePressed;

    private Label _title = null!;
    private Label _stats = null!;
    private Label _result = null!;
    private Button _newField = null!;

    /// <summary>The submission line (smoke test).</summary>
    public string ResultText => _result.Text;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        AddChild(UiTheme.MakeDim(new Color(Palette.FeltDark, 0.85f)));
        var box = UiTheme.MakeCentredPanel(this, 380);
        _title = new Label { ThemeTypeVariation = UiTheme.TitleLabel, HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_title);
        _stats = new Label { HorizontalAlignment = HorizontalAlignment.Left };
        UiTheme.SetFontSize(_stats, 13);
        box.AddChild(_stats);
        _result = new Label { Name = "FieldEndResult", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        UiTheme.SetFontSize(_result, 12);
        box.AddChild(_result);
        _newField = UiTheme.MakeButton("NEW FIELD", primary: true);
        _newField.Name = "FieldEndNew";
        _newField.Pressed += () => NewFieldPressed?.Invoke();
        box.AddChild(_newField);
        var board = UiTheme.MakeButton("LEADERBOARD");
        board.Name = "FieldEndLeaderboard";
        board.Pressed += () => LeaderboardPressed?.Invoke();
        box.AddChild(board);
        var home = UiTheme.MakeButton("HOME");
        home.Name = "FieldEndHome";
        home.Pressed += () => HomePressed?.Invoke();
        box.AddChild(home);
    }

    public void Open(BoardSession s, string seedText)
    {
        var ci = CultureInfo.InvariantCulture;
        var d = s.Tuning.Display;
        _title.Text = "FIELD OVER";
        _title.AddThemeColorOverride("font_color", s.EndReason == BoardEndReason.OutOfHearts ? Palette.Mult : Palette.Gold);
        _stats.Text =
            "Score          " + s.TotalScore.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals) + "\n" +
            "Distance       " + s.FieldDistance.ToString(ci) + " tiles\n" +
            "Tiles opened   " + s.FieldTilesOpened.ToString(ci) + "\n" +
            "Max combo      x" + s.Run.BestCombo.ToString(ci) + "\n" +
            "Chunks         " + s.Field.ChunksGenerated.ToString(ci) + "   caches " + s.CachesFound.ToString(ci) + "\n" +
            "Ended          " + (s.EndReason == BoardEndReason.OutOfHearts ? "out of hearts" : "by you") + "\n" +
            seedText;
        SetResult("Checking the replay...", Palette.Ash);
        Show();
        _newField.GrabFocus();
    }

    public void SetResult(string text, Color color)
    {
        _result.Text = text;
        _result.AddThemeColorOverride("font_color", color);
    }
}
