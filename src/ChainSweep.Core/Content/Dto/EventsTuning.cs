namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §10.1 / §10.4: how often a board gets an event, and the replacement rule. Per-event numbers live in events.json.</summary>
public sealed class EventsTuning
{
    /// <summary>§10.4: chance of a non-Normal event on Small/Big Fields, index = ante − 1.</summary>
    public required double[] ChanceByAnte { get; init; }
    /// <summary>§10.4: chance for the first ante after the table (Ante 5: 60%).</summary>
    public required double ChanceFirstAfterTable { get; init; }
    /// <summary>§10.4: +10% per ante after that.</summary>
    public required double ChanceStepAfterTable { get; init; }
    /// <summary>§10.4: the chance never goes above this (100%).</summary>
    public required double ChanceMax { get; init; }
    /// <summary>§10.1.3: a debuff event that arrived by replacement waits this × its cooldown for its first trigger.</summary>
    public required double ReplacedFirstCooldownFactor { get; init; }
    /// <summary>CLAUDE.md open question: may Re-roll Weather replace a boss's event? Current: no.</summary>
    public required bool RerollWeatherOnBoss { get; init; }
    /// <summary>CLAUDE.md open question: may Re-roll Weather roll an event onto a Normal board? Current: no (rejected, kept).</summary>
    public required bool RerollWeatherOnNormal { get; init; }
}
