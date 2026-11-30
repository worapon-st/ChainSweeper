namespace ChainSweep.Core.Content.Dto;

/// <summary>GAMELOGIC §10.5 Boss Fields.</summary>
public sealed class BossesTuning
{
    /// <summary>
    /// Bosses whose twist is an environment event (The Dune, The Veil, The Quake, The Liar) may be drawn (on since M5).
    /// </summary>
    public required bool EventBossesEnabled { get; init; }
    /// <summary>Bosses on hex boards (The Hive) may be drawn (on since M6).</summary>
    public required bool HexBossesEnabled { get; init; }
    /// <summary>
    /// CLAUDE.md open question: a hex boss is drawn only from run.hexFromAnte (GAMELOGIC §11.1: Ante 1 is rect only).
    /// False lets The Hive appear in Ante 1.
    /// </summary>
    public required bool HexBossesFromHexAnte { get; init; }
    /// <summary>Boss Tag (GAMELOGIC §10.5): free shop rerolls after beating a boss. Packs (the other choice) aren't stocked yet.</summary>
    public required int TagFreeRerolls { get; init; }
}
