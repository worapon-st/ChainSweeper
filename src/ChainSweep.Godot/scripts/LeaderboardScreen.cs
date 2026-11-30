using System;
using System.Collections.Generic;
using System.Globalization;
using ChainSweep.Core;
using ChainSweep.Core.Common;
using ChainSweep.Core.Content;
using ChainSweep.Core.Replay;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// M8 Endless Field leaderboard: rank, score, distance, max combo, chunks, date and seed of every accepted entry (all
/// re-simulated by the validator before they were written). Fed by an <see cref="ILeaderboardClient"/>.
/// </summary>
public sealed partial class LeaderboardScreen : Control
{
    public event Action? BackPressed;

    private Tuning _tuning = null!;
    private VBoxContainer _rows = null!;
    private Button _back = null!;

    /// <summary>Rows shown, and their text (smoke test).</summary>
    public int RowCount { get; private set; }
    public string BodyText { get; private set; } = "";

    public void Bind(Tuning tuning) => _tuning = tuning;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        AddChild(UiTheme.MakeDim(Palette.FeltDark));
        var box = UiTheme.MakeCentredPanel(this, 700);
        box.AddChild(new Label { Text = "ENDLESS FIELD LEADERBOARD", HorizontalAlignment = HorizontalAlignment.Center });
        box.AddChild(new Label
        {
            Text = "Local scores. Every entry was replayed and checked before it was added.",
            ThemeTypeVariation = UiTheme.DimLabel,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(680, 360), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        box.AddChild(scroll);
        _rows = new VBoxContainer { Name = "LeaderboardRows", CustomMinimumSize = new Vector2(660, 0) };
        _rows.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_rows);
        _back = UiTheme.MakeButton("BACK");
        _back.Name = "LeaderboardBack";
        _back.Pressed += () => BackPressed?.Invoke();
        box.AddChild(_back);
    }

    public void Open(IReadOnlyList<FieldSubmission> entries)
    {
        foreach (Node child in _rows.GetChildren()) { _rows.RemoveChild(child); child.QueueFree(); }
        var ci = CultureInfo.InvariantCulture;
        var d = _tuning.Display;
        RowCount = 0;
        var all = new System.Text.StringBuilder();
        if (entries.Count == 0) _rows.AddChild(new Label { Text = "No scores yet. Play an Endless Field.", ThemeTypeVariation = UiTheme.DimLabel });
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            string score;
            try { score = BigScore.Parse(e.Score).ToDisplayString(d.ScientificThreshold, d.ScientificDecimals); }
            catch (FormatException) { score = e.Score; }
            var text = new Label
            {
                Text = "#" + (i + 1).ToString(ci) + "  " + score + "   distance " + e.Distance.ToString(ci) + "   combo x" + e.MaxCombo.ToString(ci) +
                       "   chunks " + e.Chunks.ToString(ci) + "   " + (e.EndReason == BoardEndReason.OutOfHearts ? "out of hearts" : "ended") +
                       "\n" + e.Player + "  " + e.Date + "  seed " + e.Seed.ToString("X16", ci),
            };
            UiTheme.SetFontSize(text, 12);
            text.AddThemeColorOverride("font_color", i == 0 ? Palette.Gold : Palette.Ivory);
            _rows.AddChild(text);
            all.Append(text.Text).Append('\n');
            RowCount++;
        }
        BodyText = all.ToString();
        Show();
        _back.GrabFocus();
    }
}
