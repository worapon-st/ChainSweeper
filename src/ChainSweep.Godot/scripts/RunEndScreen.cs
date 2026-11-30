using System;
using System.Globalization;
using ChainSweep.Core;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §6 "Game over / Win": best action breakdown, max combo, ante reached, seed, "New run". The win variant
/// (after the Ante-8 boss, GAMELOGIC §5) offers to continue into Endless instead. Buttons only raise events.
/// </summary>
public sealed partial class RunEndScreen : Control
{
    public event Action? PrimaryPressed;   // NEW RUN (game over) / CONTINUE INTO ENDLESS (win)
    public event Action? SecondaryPressed; // HOME (game over) / END RUN (win)

    private Label _title = null!;
    private Label _reason = null!;
    private Label _stats = null!;
    private Label _news = null!;
    private Button _primary = null!;
    private Button _secondary = null!;

    /// <summary>True while showing the win variant.</summary>
    public bool IsWin { get; private set; }

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        AddChild(UiTheme.MakeDim(new Color(Palette.FeltDark, 0.85f)));
        var box = UiTheme.MakeCentredPanel(this, 360);
        _title = new Label { ThemeTypeVariation = UiTheme.TitleLabel, HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_title);
        _reason = new Label { ThemeTypeVariation = UiTheme.DimLabel, HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_reason);
        _stats = new Label { HorizontalAlignment = HorizontalAlignment.Left };
        UiTheme.SetFontSize(_stats, 13);
        box.AddChild(_stats);
        _news = new Label { Name = "RunEndNews", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        UiTheme.SetFontSize(_news, 12);
        _news.AddThemeColorOverride("font_color", Palette.Mint);
        box.AddChild(_news);
        _primary = UiTheme.MakeButton("NEW RUN", primary: true);
        _primary.Name = "RunEndPrimary";
        _primary.Pressed += () => PrimaryPressed?.Invoke();
        box.AddChild(_primary);
        _secondary = UiTheme.MakeButton("HOME");
        _secondary.Name = "RunEndSecondary";
        _secondary.Pressed += () => SecondaryPressed?.Invoke();
        box.AddChild(_secondary);
    }

    /// <summary>Game over (<paramref name="win"/> false) or the win screen, filled from the session's run stats.</summary>
    public void Open(BoardSession s, bool win, string reason, string seedText, bool canContinue, string news = "")
    {
        _news.Text = news;
        _news.Visible = news.Length > 0;
        IsWin = win;
        var ci = CultureInfo.InvariantCulture;
        var d = s.Tuning.Display;
        var run = s.Run;
        _title.Text = win ? "YOU WIN!" : "RUN OVER";
        _title.AddThemeColorOverride("font_color", win ? Palette.Gold : Palette.Mult);
        _reason.Text = reason;
        _stats.Text =
            "Ante reached   " + run.Ante.ToString(ci) + "\n" +
            "Boards won     " + run.BoardsWon.ToString(ci) + "\n" +
            "Best action    " + run.BestAction.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals) +
            "  (" + Num(run.BestActionChips) + " x " + Num(run.BestActionMult) + ")\n" +
            "Max combo      x" + run.BestCombo.ToString(ci) + "\n" +
            "Run total      " + s.TotalScore.ToDisplayString(d.ScientificThreshold, d.ScientificDecimals) + "\n" +
            seedText;
        _primary.Text = win ? "CONTINUE (ENDLESS)" : "NEW RUN";
        _primary.Visible = !win || canContinue;
        _secondary.Text = win ? "END RUN" : "HOME";
        Show();
        (_primary.Visible ? _primary : _secondary).GrabFocus();
    }

    private static string Num(double v) => v.ToString("#,0.##", CultureInfo.InvariantCulture);
}
