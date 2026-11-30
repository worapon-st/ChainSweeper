using ChainSweep.Core.Commands;

namespace ChainSweep.Core.Run.Save;

/// <summary>The board in progress: its start event and its timed command log (ticks merged into AdvanceClock entries).</summary>
public sealed class BoardSave
{
    /// <summary>
    /// The board's event when its first command came (an events.json id, or "normal"). Rolling again on load gives the
    /// same result; this also keeps dev-hook events. Re-roll Weather is a logged command and replays from the log.
    /// </summary>
    public string Event { get; set; } = "normal";
    /// <summary>That start event arrived by replacement (its first trigger waits 1.5× its cooldown).</summary>
    public bool EventReplaced { get; set; }
    /// <summary>
    /// The board's shape (v3, M6). Rolling again on load gives the same shape; saving it keeps a dev-hook shape and
    /// guards against a tuning change.
    /// </summary>
    public Grid.GridShape Shape { get; set; }
    /// <summary>Rect side or hex radius (v3); 0 = from the ante rules.</summary>
    public int Size { get; set; }
    public Command[] Commands { get; set; } = System.Array.Empty<Command>();
    /// <summary>
    /// Endless Field (v5): the command log as a compressed replay (ReplayCodec, base64) instead of <see cref="Commands"/>,
    /// because a field is one long board. Null on run boards.
    /// </summary>
    public string? Replay { get; set; }
}
