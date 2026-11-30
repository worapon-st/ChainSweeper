using System;
using System.Globalization;
using ChainSweep.Core;
using Godot;

namespace ChainSweep.Godot.Scripts;

/// <summary>
/// The 4 consumable slots (ARTSTYLE §6: 772, 4, 40×40 with a 4 px gap, ending at 944; keys 1–4, GAMELOGIC §3). A click
/// reports the slot to Main, which uses it during play (Scan and the tools aim at the tile under the cursor, so they are
/// used with the keys) or selects it for selling in the shop. Shows a pending Double Down under the slots. Read-only.
/// </summary>
public sealed partial class ConsumableBarView : Control
{
    public const int SlotSize = 40;
    public const int SlotGap = 4;
    public static readonly Vector2 Origin = new(772, 4);
    private const double TooltipDelayMs = 300;
    private const double UsedFlashMs = 250;

    public event Action<int>? Clicked;

    private BoardSession _session = null!;
    private int _hover = -1;
    private ulong _hoverSinceMs;
    private double _now;
    private int _usedSlot = -1;
    private double _usedAt = double.NegativeInfinity;
    private string[] _keys = Array.Empty<string>();
    private object? _pendingDef;
    private string _pendingText = "";

    /// <summary>Selected slot in the shop (for SELL), or -1.</summary>
    public int Selected { get; private set; } = -1;

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Stop;
        Position = Origin;
        MouseExited += () => { _hover = -1; QueueRedraw(); };
    }

    public void Bind(BoardSession session)
    {
        _session = session;
        int n = session.Consumables.Capacity;
        Size = new Vector2(n * SlotSize + (n - 1) * SlotGap, SlotSize);
        _keys = new string[n];
        for (int i = 0; i < n; i++) _keys[i] = (i + 1).ToString(CultureInfo.InvariantCulture);
    }

    public static Rect2 SlotRect(int slot) => new(slot * (SlotSize + SlotGap), 0, SlotSize, SlotSize);
    public static Vector2 SlotCentre(int slot) => Origin + SlotRect(slot).GetCenter();

    public void Select(int slot)
    {
        Selected = Selected == slot || _session.Consumables[slot] is null ? -1 : slot;
        QueueRedraw();
    }

    public void ClearSelection()
    {
        Selected = -1;
        QueueRedraw();
    }

    public void OnUsed(int slot, double now)
    {
        _usedSlot = slot;
        _usedAt = now;
    }

    public void Refresh(double now)
    {
        _now = now;
        QueueRedraw();
    }

    private int SlotAt(Vector2 local)
    {
        if (local.Y < 0 || local.Y >= SlotSize || local.X < 0) return -1;
        int s = (int)local.X / (SlotSize + SlotGap);
        if (s >= _keys.Length || (int)local.X - s * (SlotSize + SlotGap) >= SlotSize) return -1;
        return s;
    }

    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseMotion mm)
        {
            int s = SlotAt(mm.Position);
            if (s != _hover) { _hover = s; _hoverSinceMs = Time.GetTicksMsec(); }
            QueueRedraw();
            return;
        }
        if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb)
        {
            AcceptEvent();
            int s = SlotAt(mb.Position);
            if (s >= 0) Clicked?.Invoke(s);
        }
    }

    public override void _Draw()
    {
        if (_session is null) return;
        var slots = _session.Consumables;
        for (int s = 0; s < slots.Capacity; s++)
        {
            var r = SlotRect(s);
            if (s == _hover) r.Position -= new Vector2(0, 1);
            if (slots[s] is { } d) ItemArt.DrawConsumable(this, r, d, s == Selected);
            else ItemArt.DrawEmptySlot(this, r);
            if (s == _usedSlot && _now - _usedAt < UsedFlashMs && _now >= _usedAt)
                DrawRect(r, new Color(Palette.Ivory, 0.6f * (1 - (float)((_now - _usedAt) / UsedFlashMs))));
            DrawString(PixelFont.Body, r.Position + new Vector2(SlotSize - 9, 11), _keys[s], HorizontalAlignment.Left, -1, PixelFont.BodySize, Palette.Ash);
        }
        if (_session.PendingMult is { } p)
        {
            if (!ReferenceEquals(p, _pendingDef)) { _pendingDef = p; _pendingText = p.Name.ToUpperInvariant() + " READY"; }
            DrawString(PixelFont.Body, new Vector2(0, SlotSize + 14), _pendingText, HorizontalAlignment.Left, -1, PixelFont.BodySize, Palette.Mult);
        }

        if (_hover >= 0 && slots[_hover] is { } h && Time.GetTicksMsec() - _hoverSinceMs >= TooltipDelayMs)
        {
            const float W = 200;
            // Right column: keep the tooltip inside the 960 px base width.
            float x = Mathf.Min(SlotRect(_hover).Position.X, WindowFit.BaseWidth - Origin.X - W - 4);
            string footer = _session.Tuning.Consumables.CanSell
                ? "sells for $" + _session.ConsumableSellPrice(_hover).ToString(CultureInfo.InvariantCulture)
                : "";
            ItemArt.DrawTooltip(this, new Vector2(x, SlotSize + 20), W, h.Name + "  [" + _keys[_hover] + "]",
                Palette.Ivory, h.Text, footer);
        }
    }
}
