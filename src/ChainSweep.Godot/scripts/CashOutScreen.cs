using System;
using System.Globalization;
using ChainSweep.Core.Run;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// ARTSTYLE §6 "Cash out": a tally list — board reward, overflow bonus, full clear, max combo bonus, combo tiers,
/// interest → total — counting up one line at a time, over the board area. Shows the breakdown Core already paid
/// (BoardSession.CashOut); CONTINUE (or Enter) goes to the shop. Real-time animation: game time is frozen here.
/// </summary>
public sealed partial class CashOutScreen : Control
{
    private const double LineMs = 250;
    private static readonly Rect2 Area = new(200, 112, 560, 416); // ARTSTYLE §6 board area

    public event Action? ContinuePressed;
    public event Action? LineShown;

    private readonly Label[] _names = new Label[7];
    private readonly Label[] _values = new Label[7];
    private Label _total = null!;
    private Label _totalValue = null!;
    private Label _sub = null!;
    private Button _continue = null!;
    private ulong _openedMs;
    private int _shown;
    private float _speed = 1;

    public override void _Ready()
    {
        Theme = UiTheme.Get();
        Size = new Vector2(WindowFit.BaseWidth, WindowFit.BaseHeight);
        MouseFilter = MouseFilterEnum.Ignore;
        var panel = new PanelContainer { Position = Area.Position + new Vector2(110, 30), CustomMinimumSize = new Vector2(340, 0) };
        AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        panel.AddChild(box);
        box.AddChild(new Label { Text = "CASH OUT", HorizontalAlignment = HorizontalAlignment.Center });
        _sub = new Label { ThemeTypeVariation = UiTheme.DimLabel, HorizontalAlignment = HorizontalAlignment.Center };
        UiTheme.SetFontSize(_sub, 12);
        box.AddChild(_sub);
        for (int i = 0; i < _names.Length; i++) AddRow(box, out _names[i], out _values[i]);
        box.AddChild(new HSeparator());
        AddRow(box, out _total, out _totalValue);
        _total.Text = "TOTAL";
        _continue = UiTheme.MakeButton("CONTINUE", primary: true);
        _continue.Name = "CashOutContinue";
        _continue.Pressed += () => ContinuePressed?.Invoke();
        box.AddChild(_continue);
    }

    private static void AddRow(VBoxContainer box, out Label name, out Label value)
    {
        var row = new HBoxContainer();
        name = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        value = new Label { HorizontalAlignment = HorizontalAlignment.Right };
        value.AddThemeColorOverride("font_color", Palette.Gold);
        row.AddChild(name);
        row.AddChild(value);
        box.AddChild(row);
    }

    /// <summary>All lines shown (the tally finished counting).</summary>
    public bool Done => _shown > _names.Length;

    public void Open(in CashOutBreakdown b, int maxCombo, string score, string target, int goldAfter, float animationSpeed)
    {
        var ci = CultureInfo.InvariantCulture;
        _sub.Text = "score " + score + " / target " + target;
        Set(0, "Board reward", b.BoardReward);
        Set(1, "Overflow bonus", b.OverflowBonus);
        Set(2, "Full clear", b.FullClearBonus);
        Set(3, "Max combo x" + maxCombo.ToString(ci), b.MaxComboBonus);
        Set(4, "Combo tiers", b.TierBonus);
        Set(5, "Interest", b.Interest);
        // GAMELOGIC §8.5 cash-out items (Flag Bearer, Tip Jar, Loan Shark; Planted Charges adds score).
        Set(6, b.BonusScore > 0 ? "Items (+" + b.BonusScore.ToString("#,0", ci) + " score)" : "Items", b.ItemGold);
        _totalValue.Text = "+$" + b.Total.ToString(ci) + "   ($" + goldAfter.ToString(ci) + ")";
        // Hidden lines keep their space (alpha 0) so the panel doesn't grow while counting.
        for (int i = 0; i < _names.Length; i++) _names[i].Modulate = _values[i].Modulate = Colors.Transparent;
        _total.Modulate = _totalValue.Modulate = Colors.Transparent;
        _shown = 0;
        _speed = Math.Max(0.1f, animationSpeed);
        _openedMs = Time.GetTicksMsec();
        Show();
        _continue.GrabFocus();
    }

    private void Set(int i, string name, int dollars)
    {
        _names[i].Text = name;
        _values[i].Text = (dollars < 0 ? "-$" : "$") + Math.Abs(dollars).ToString(CultureInfo.InvariantCulture);
    }

    public override void _Process(double delta)
    {
        if (!Visible || Done) return;
        int due = (int)((Time.GetTicksMsec() - _openedMs) * _speed / LineMs) + 1;
        while (_shown < due && !Done)
        {
            if (_shown < _names.Length) _names[_shown].Modulate = _values[_shown].Modulate = Colors.White;
            else _total.Modulate = _totalValue.Modulate = Colors.White;
            _shown++;
            LineShown?.Invoke();
        }
    }
}
