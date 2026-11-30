namespace ChainSweep.Core.Combo;

/// <summary>
/// Pure combo data (ARCHITECTURE.md §6). Rules live in <see cref="ComboRules"/>. The timer is stored as the absolute
/// game time at which it runs out (<see cref="DeadlineMs"/>, Freeze already added), not as a draining remainder:
/// the combo breaks when time reaches the deadline, however many ticks it took to get there (exact replays).
/// </summary>
public struct ComboState
{
    public int Count { get; internal set; }
    public double DeadlineMs { get; internal set; }
    public int MaxThisBoard { get; internal set; }
}
