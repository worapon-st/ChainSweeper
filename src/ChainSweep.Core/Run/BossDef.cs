using ChainSweep.Core.Events;

namespace ChainSweep.Core.Run;

/// <summary>
/// A Boss Field from data/bosses.json (GAMELOGIC §10.5). Twists that need no event (combo window, density) apply
/// directly; <see cref="EventId"/> (M5) and <see cref="IsHex"/> (M6) gate eligibility through tuning.bosses.
/// </summary>
public sealed class BossDef
{
    internal BossDef(string id, string name, string text, string? eventId, bool isHex, double comboWindowMs,
        double densityBonus, double eventCooldownMs = 0, int eventRadius = -1)
    {
        Id = id;
        Name = name;
        Text = text;
        EventId = eventId;
        IsHex = isHex;
        ComboWindowMs = comboWindowMs;
        DensityBonus = densityBonus;
        EventCooldownMs = eventCooldownMs;
        EventRadius = eventRadius;
    }

    public string Id { get; }
    public string Name { get; }
    public string Text { get; }
    /// <summary>The event the boss forces (sandstorm, fog, aftershock, mirage), or null.</summary>
    public string? EventId { get; }
    /// <summary>
    /// The boss's event with its twist applied (The Dune: cooldown 10 s, The Veil: radius 1), resolved against
    /// events.json at load. Null when the boss has no event.
    /// </summary>
    public EventDef? Event { get; internal set; }
    public bool IsHex { get; }
    /// <summary>Added to the combo window on this board (The Hourglass: −1500).</summary>
    public double ComboWindowMs { get; }
    /// <summary>Added to the board density (The Hive: +0.05).</summary>
    public double DensityBonus { get; }
    /// <summary>Replaces the event's cooldown (The Dune: 10 s); 0 keeps it.</summary>
    public double EventCooldownMs { get; }
    /// <summary>Replaces the event's radius (The Veil: Fog radius 1); −1 keeps it.</summary>
    public int EventRadius { get; }
}
