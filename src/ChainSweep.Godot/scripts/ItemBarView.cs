using System;
using System.Globalization;
using ChainSweep.Core;
using ChainSweep.Core.Scoring;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// The ordered item slots in one flat row (ARTSTYLE §6: from 212, 0; Items+: 10 slots of 48×48 with a 4 px gap, the
/// Hex Kit's 11 at 44×44; 5 or fewer keep the old 72×72 cards and 8 px gap). The card size is the largest whole pixel
/// size that fits <see cref="RowWidth"/>, so the row never reaches the consumables at 772. Drag a card onto another
/// slot, or click one card then another, to reorder (GAMELOGIC §8: any time, never mid-action — there is none between
/// commands). After a scoring action the cards jiggle in ledger order, 60 ms apart, and show their contribution
/// (ARTSTYLE §9); the jiggle plays pre-drawn rotated card frames (CLAUDE.md pixel rule 8: no runtime rotation). Hover
/// 300 ms for a tooltip. Reorder goes through <see cref="BoardSession.SwapItems"/>; the view never touches state otherwise.
/// </summary>
public sealed partial class ItemBarView : Control
{
    public const int MaxSlotSize = 72;
    /// <summary>The row's room: 212 → 760, leaving 12 px before the consumables.</summary>
    public const int RowWidth = 548;
    public static readonly Vector2 Origin = new(212, 0);

    /// <summary>Card size and gap for the current slot count (set by <see cref="Bind"/> / <see cref="Refresh"/>).</summary>
    public static int SlotSize { get; private set; } = MaxSlotSize;
    public static int SlotGap { get; private set; } = 8;

    /// <summary>The card size and gap for <paramref name="slots"/> slots (ARTSTYLE §6 table).</summary>
    public static (int size, int gap) LayoutFor(int slots)
    {
        int n = Math.Max(1, slots);
        int gap = n <= 5 ? 8 : 4;
        int size = Math.Min(MaxSlotSize, (RowWidth - (n - 1) * gap) / n);
        return (size - (size & 1), gap); // even sizes keep the icon centred on whole pixels
    }

    // ARTSTYLE §9 item trigger: 60 ms stagger per item, left to right in ledger order.
    private const double JiggleMs = 120;
    private const double StaggerMs = 60;
    private const double ContribMs = 700;
    private const double TooltipDelayMs = 300; // ARTSTYLE §7
    private const int ContribDigitPx = 13;

    public event Action? Swapped;
    public event Action? SelectionChanged;

    private BoardSession _session = null!;
    private GameSettings _settings = new();
    private double[] _jiggleAt = Array.Empty<double>();
    private string[] _contrib = Array.Empty<string>();
    private Color[] _contribColor = Array.Empty<Color>();
    private double _now;
    private int _hover = -1;
    private ulong _hoverSinceMs;
    private int _pressSlot = -1;
    private bool _dragging;
    private Vector2 _dragPos;

    /// <summary>Selected slot (click-to-swap, and what the shop's SELL button sells), or -1.</summary>
    public int Selected { get; private set; } = -1;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Stop;
        Position = Origin;
        MouseExited += () => { _hover = -1; QueueRedraw(); };
    }

    public void Bind(BoardSession session, GameSettings settings)
    {
        _session = session;
        _settings = settings;
        // M7: a kit can add slots (Hex Kit), so the buffers fit the largest loadout; the drawn bar follows Capacity.
        int n = session.Slots.MaxCapacity;
        _jiggleAt = new double[n];
        _contrib = new string[n];
        _contribColor = new Color[n];
        Array.Fill(_jiggleAt, double.NegativeInfinity);
        FitSize();
    }

    private void FitSize()
    {
        int n = _session.Slots.Capacity;
        (SlotSize, SlotGap) = LayoutFor(n);
        var size = new Vector2(n * SlotSize + (n - 1) * SlotGap, SlotSize);
        if (Size != size) Size = size;
    }

    public static Rect2 SlotRect(int slot) => new(slot * (SlotSize + SlotGap), 0, SlotSize, SlotSize);

    /// <summary>Slot centre in Main's (layout) space, for the smoke test and FX.</summary>
    public static Vector2 SlotCentre(int slot) => Origin + SlotRect(slot).GetCenter();

    public bool IsJiggling(int slot) => _now - _jiggleAt[slot] < ContribMs && _now >= _jiggleAt[slot];

    public void ClearSelection()
    {
        if (Selected < 0) return;
        Selected = -1;
        SelectionChanged?.Invoke();
        QueueRedraw();
    }

    public void ResetFx()
    {
        Array.Fill(_jiggleAt, double.NegativeInfinity);
        _pressSlot = -1;
        _dragging = false;
        ClearSelection();
    }

    /// <summary>ActionScored: every item row of the ledger jiggles its card, in ledger order.</summary>
    public void OnActionScored(Ledger ledger, double now)
    {
        int k = 0;
        foreach (var e in ledger.Entries)
        {
            if (e.Slot < 0 || e.Slot >= _jiggleAt.Length) continue;
            _jiggleAt[e.Slot] = now + Scaled(StaggerMs) * k++;
            (_contrib[e.Slot], _contribColor[e.Slot]) = e.Op.Kind switch
            {
                OpKind.AddChips => ("+" + Num(e.Op.Value), Palette.Chip),
                OpKind.AddMult => ("+" + Num(e.Op.Value), Palette.Mult),
                _ => ("x" + Num(e.Op.Value), Palette.Mult),
            };
        }
    }

    /// <summary>A behaviour item acted (Second Wind, Dowsing Rod).</summary>
    public void Jiggle(int slot, string text, double now)
    {
        if ((uint)slot >= (uint)_jiggleAt.Length) return;
        _jiggleAt[slot] = now;
        _contrib[slot] = text;
        _contribColor[slot] = Palette.Mint;
    }

    private double Scaled(double ms) => ms / _settings.AnimationSpeed;

    private static string Num(double v) => v.ToString("#,0.##", CultureInfo.InvariantCulture);

    public void Refresh(double now)
    {
        _now = now;
        FitSize(); // a new run may have a different slot count (M7 kits)
        QueueRedraw();
    }

    private int SlotAt(Vector2 local)
    {
        if (local.Y < 0 || local.Y >= SlotSize || local.X < 0) return -1;
        int s = (int)local.X / (SlotSize + SlotGap);
        if (s >= _session.Slots.Capacity || (int)local.X - s * (SlotSize + SlotGap) >= SlotSize) return -1;
        return s;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseMotion mm)
        {
            int s = SlotAt(mm.Position);
            if (s != _hover)
            {
                _hover = s;
                _hoverSinceMs = Time.GetTicksMsec();
            }
            if (_pressSlot >= 0) _dragPos = mm.Position;
            QueueRedraw();
            return;
        }
        if (ev is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        int at = SlotAt(mb.Position);
        if (mb.Pressed)
        {
            _pressSlot = at;
            _dragging = at >= 0 && _session.Slots[at] is not null;
            _dragPos = mb.Position;
            return;
        }
        int from = _pressSlot;
        bool dragging = _dragging;
        _pressSlot = -1;
        _dragging = false;
        if (from < 0 || at < 0) { QueueRedraw(); return; }
        if (at != from)
        {
            if (dragging) Swap(from, at);
        }
        else if (Selected >= 0 && Selected != at)
        {
            Swap(Selected, at);
        }
        else
        {
            Selected = Selected == at || _session.Slots[at] is null ? -1 : at;
            SelectionChanged?.Invoke();
        }
        QueueRedraw();
    }

    private void Swap(int a, int b)
    {
        _session.SwapItems(a, b);
        (_jiggleAt[a], _jiggleAt[b]) = (_jiggleAt[b], _jiggleAt[a]);
        (_contrib[a], _contrib[b]) = (_contrib[b], _contrib[a]);
        (_contribColor[a], _contribColor[b]) = (_contribColor[b], _contribColor[a]);
        Selected = -1;
        SelectionChanged?.Invoke();
        Swapped?.Invoke();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        var slots = _session.Slots;
        bool calm = _settings.ReduceMotion;
        for (int s = 0; s < slots.Capacity; s++)
        {
            var r = SlotRect(s);
            var d = slots[s];
            if (d is null || (_dragging && s == _pressSlot))
            {
                ItemArt.DrawEmptySlot(this, r);
                continue;
            }
            // ARTSTYLE §9 jiggle (rotate ±6°): the pre-drawn frames −6, +6, −3, +3, then upright.
            double k = (_now - _jiggleAt[s]) / Scaled(JiggleMs);
            int frame = !calm && k >= 0 && k < 1 ? 1 + (int)(k * (ItemArt.JiggleAngles.Length - 1)) : 0;
            if (s == _hover && _pressSlot < 0) r.Position -= new Vector2(0, 1); // hover lifts 1 px (ARTSTYLE §7)
            ItemArt.DrawItem(this, r, d, s == Selected, frame);
        }

        // Contributions under the cards, after each card's own stagger.
        for (int s = 0; s < slots.Capacity; s++)
        {
            double t = _now - _jiggleAt[s];
            if (t < 0 || t >= Scaled(ContribMs) || _contrib[s] is null) continue;
            float alpha = 1 - (float)(t / Scaled(ContribMs));
            int w = Numerals.Measure(_contrib[s], ContribDigitPx);
            var at = new Vector2(SlotRect(s).Position.X + Mathf.Floor((SlotSize - w) / 2f), SlotSize + 2);
            Numerals.DrawOutlined(this, _contrib[s], at, ContribDigitPx, new Color(_contribColor[s], alpha), new Color(Palette.Panel, alpha));
        }

        if (_dragging && _pressSlot >= 0 && slots[_pressSlot] is { } dragged)
        {
            var r = new Rect2((_dragPos - new Vector2(SlotSize / 2, SlotSize / 2)).Floor(), new Vector2(SlotSize, SlotSize));
            ItemArt.DrawItem(this, r, dragged, true);
        }
        else if (_hover >= 0 && slots[_hover] is { } h && Time.GetTicksMsec() - _hoverSinceMs >= TooltipDelayMs)
        {
            string footer = "sells for $" + _session.ItemSellPrice(_hover).ToString(CultureInfo.InvariantCulture);
            ItemArt.DrawTooltip(this, SlotRect(_hover).Position + new Vector2(0, SlotSize + 4), 220,
                h.Name + "  (" + h.Rarity + ")", ItemArt.RarityColor(h.Rarity), h.Text, footer);
        }
    }
}
