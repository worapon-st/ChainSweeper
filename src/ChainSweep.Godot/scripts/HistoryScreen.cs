using System;
using System.Globalization;
using ChainSweep.Core;
using ChainSweep.Core.Common;
using ChainSweep.Core.Content;
using ChainSweep.Core.Meta;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M7 Run History (GAMELOGIC §14): most recent first — date, result and cause, kit, stake, final ante, score, best
/// action with its breakdown, max combo and seed. Gentle runs carry a leaf; typed-seed runs say "unscored".
/// </summary>
public sealed partial class HistoryScreen : Control
{
    public event Action? BackPressed;

    private ContentDb _content = null!;
    private Tuning _tuning = null!;
    private VBoxContainer _rows = null!;
    private Label _summary = null!;
    private Button _back = null!;

    /// <summary>Rows shown and leaves drawn (smoke test).</summary>
    public int RowCount { get; private set; }
    public int LeafCount { get; private set; }

    public void Bind(ContentDb content, Tuning tuning)
    {
        _content = content;
        _tuning = tuning;
    }

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        AddChild(UiTheme.MakeDim(Palette.FeltDark));
        var box = UiTheme.MakeCentredPanel(this, 700);
        box.AddChild(new Label { Text = "RUN HISTORY", HorizontalAlignment = HorizontalAlignment.Center });
        _summary = new Label { ThemeTypeVariation = UiTheme.DimLabel, HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_summary);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(680, 380), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        box.AddChild(scroll);
        _rows = new VBoxContainer { Name = "HistoryRows", CustomMinimumSize = new Vector2(660, 0) };
        _rows.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_rows);
        _back = UiTheme.MakeButton("BACK");
        _back.Name = "HistoryBack";
        _back.Pressed += () => BackPressed?.Invoke();
        box.AddChild(_back);
    }

    public void Open(Profile p)
    {
        foreach (Node child in _rows.GetChildren()) { _rows.RemoveChild(child); child.QueueFree(); }
        var ci = CultureInfo.InvariantCulture;
        var d = _tuning.Display;
        var st = p.Stats;
        _summary.Text = "Runs " + st.Runs.ToString(ci) + "   wins " + st.Wins.ToString(ci) + "   best ante " + st.BestAnte.ToString(ci) +
                        "   best combo x" + st.BestCombo.ToString(ci);
        RowCount = LeafCount = 0;
        if (p.History.Count == 0) _rows.AddChild(new Label { Text = "No runs yet.", ThemeTypeVariation = UiTheme.DimLabel });
        foreach (var e in p.History)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var leaf = new LeafIcon { Name = "Leaf", CustomMinimumSize = new Vector2(12, 12), Visible = e.Gentle };
            if (e.Gentle) LeafCount++;
            row.AddChild(leaf);
            string kit = _content.TryGetKit(e.Kit, out var k) ? k.Name : e.Kit;
            string stake = _content.TryGetStake(e.Stake, out var s) ? s.Name : e.Stake;
            string result = e.Result switch
            {
                RunResult.Win => "WIN",
                RunResult.Abandoned => "ABANDONED",
                _ => e.Cause == RunEndCause.OutOfHearts ? "LOST (hearts)" : "LOST (target)",
            };
            var text = new Label
            {
                Text = e.Date + "  " + result + "  " + kit + " / " + stake + "  ante " + e.Ante.ToString(ci) +
                       "  score " + Big(e.Score, d) + (e.Seeded ? "  (unscored)" : "") + "\n" +
                       "best " + Big(e.BestAction, d) + " (" + Num(e.BestActionChips) + " x " + Num(e.BestActionMult) + ")" +
                       "  max combo x" + e.MaxCombo.ToString(ci) + "  seed " + e.Seed.ToString("X16", ci),
            };
            UiTheme.SetFontSize(text, 12);
            text.AddThemeColorOverride("font_color", e.Result == RunResult.Win ? Palette.Gold : Palette.Ivory);
            row.AddChild(text);
            _rows.AddChild(row);
            RowCount++;
        }
        Show();
        _back.GrabFocus();
    }

    private static string Big(string text, Core.Content.Dto.DisplayTuning d)
    {
        try { return BigScore.Parse(text).ToDisplayString(d.ScientificThreshold, d.ScientificDecimals); }
        catch (FormatException) { return text; }
    }

    private static string Num(double v) => v.ToString("#,0.##", CultureInfo.InvariantCulture);
}
