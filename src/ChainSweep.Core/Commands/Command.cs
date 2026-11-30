namespace ChainSweep.Core.Commands;

/// <summary>
/// A timed input, recordable for replays (ARCHITECTURE.md §14). For Dig/Flag/Chord/UseConsumable <see cref="Ms"/> is
/// the input timestamp in game time; for Tick it is the frame delta; for AdvanceClock the absolute game time.
/// <see cref="Slot"/> is the consumable or item slot. In the Endless Field the board's log stores cells as world tiles
/// (<see cref="Endless.FieldGrid.Pack"/>), and <see cref="BoardSession.Execute"/> reads them that way there.
/// </summary>
public readonly record struct Command(CommandKind Kind, int Cell, double Ms, int Slot = 0)
{
    public static Command Dig(int cell, double tMs) => new(CommandKind.Dig, cell, tMs);
    public static Command Flag(int cell, double tMs) => new(CommandKind.Flag, cell, tMs);
    public static Command Chord(int cell, double tMs) => new(CommandKind.Chord, cell, tMs);
    public static Command Tick(double dtMs) => new(CommandKind.Tick, -1, dtMs);
    /// <summary><paramref name="cell"/> is the target (Scan) or -1.</summary>
    public static Command UseConsumable(int slot, int cell, double tMs) => new(CommandKind.UseConsumable, cell, tMs, slot);
    public static Command AdvanceClock(double nowMs) => new(CommandKind.AdvanceClock, -1, nowMs);
    public static Command SwapItems(int slotA, int slotB) => new(CommandKind.SwapItems, slotA, 0, slotB);
    public static Command SellItem(int slot) => new(CommandKind.SellItem, -1, 0, slot);
    public static Command SellConsumable(int slot) => new(CommandKind.SellConsumable, -1, 0, slot);
    public static Command Cursor(int cell, double tMs) => new(CommandKind.Cursor, cell, tMs);
    /// <summary>Endless Field: take cache offer <paramref name="index"/> (−1 = skip).</summary>
    public static Command PickCache(int index, double tMs) => new(CommandKind.PickCache, -1, tMs, index);
    public static Command EndField(double tMs) => new(CommandKind.EndField, -1, tMs);
}
