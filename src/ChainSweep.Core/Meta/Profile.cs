using System.Collections.Generic;

namespace ChainSweep.Core.Meta;

/// <summary>
/// The player's progress across runs (GAMELOGIC §11.2, §14): unlocks, stake wins, collection, run history, stats and
/// the Gentle streak. Plain data, JSON via <see cref="ProfileCodec"/>; <see cref="ProfileRules"/> updates it at board
/// and run end (never per action). Core does no file IO: the host stores the text (Godot: user://profile.json).
/// </summary>
public sealed class Profile
{
    public int ProfileVersion { get; set; } = ProfileCodec.CurrentVersion;
    /// <summary>Kit ids unlocked by their condition (kits that are always unlocked aren't listed).</summary>
    public List<string> UnlockedKits { get; set; } = new();
    /// <summary>Kit id → highest stake level won with it (GAMELOGIC §11.2: winning stake n unlocks n + 1).</summary>
    public Dictionary<string, int> StakeWins { get; set; } = new();
    /// <summary>Boss ids whose Boss Field was cashed out at least once (kit unlocks).</summary>
    public List<string> BossesBeaten { get; set; } = new();
    public ProfileStats Stats { get; set; } = new();
    public CollectionData Collection { get; set; } = new();
    /// <summary>Losses in a row that ended in Ante 1–2 (GAMELOGIC §11.2 Gentle seed offer).</summary>
    public int GentleStreak { get; set; }
    /// <summary>Most recent run first, capped at tuning.meta.historyMax.</summary>
    public List<RunHistoryEntry> History { get; set; } = new();

    /// <summary>Replaces nulls from a hand-edited or old file with empty values.</summary>
    internal void Normalize()
    {
        UnlockedKits ??= new();
        StakeWins ??= new();
        BossesBeaten ??= new();
        Stats ??= new();
        Stats.BestScore ??= "0";
        Collection ??= new();
        Collection.Items ??= new();
        Collection.Consumables ??= new();
        Collection.Events ??= new();
        Collection.Bosses ??= new();
        Collection.Kits ??= new();
        History ??= new();
        History.RemoveAll(h => h is null);
    }
}
