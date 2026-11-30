namespace ChainSweep.Core.Replay;

/// <summary>What <see cref="ReplayValidator"/> decided about a submission.</summary>
public enum ReplayVerdict : byte
{
    Accepted,
    /// <summary>Played on a different Core build (rules or data differ).</summary>
    WrongCoreVersion,
    /// <summary>The replay does not decode (broken, truncated, over the limits).</summary>
    MalformedReplay,
    /// <summary>A command in the replay is not one the game could have produced (it threw).</summary>
    IllegalCommand,
    /// <summary>The replay does not end the field.</summary>
    NotFinished,
    /// <summary>Commands after the field ended.</summary>
    TrailingCommands,
    ScoreMismatch,
    HashMismatch,
    /// <summary>A stat the entry shows (combo, distance, tiles, chunks, end reason) does not match the replay.</summary>
    StatsMismatch,
}
