namespace ChainSweep.Core.Run;

/// <summary>
/// What the player picks on Run Setup: kit and stake ids (null = the first in kits.json / stakes.json), whether this
/// is the offered Gentle run (GAMELOGIC §11.2) and whether the seed was typed in (unscored, GAMELOGIC §14).
/// </summary>
public readonly record struct RunSetup(string? KitId = null, string? StakeId = null, bool Gentle = false, bool Seeded = false)
{
    /// <summary>Classic on White.</summary>
    public static RunSetup Default => default;
}
