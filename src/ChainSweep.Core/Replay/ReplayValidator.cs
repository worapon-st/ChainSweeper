using System;
using ChainSweep.Core.Commands;
using ChainSweep.Core.Content;

namespace ChainSweep.Core.Replay;

/// <summary>
/// Server-side check of an Endless Field entry (ARCHITECTURE §14): decode the replay, re-simulate it headless from the
/// seed with this Core build, and accept only if the Core version, the final score, the end state hash and the shown
/// stats all match and the replay ends the field exactly at its last command. Pure: no clock, no I/O.
/// </summary>
public sealed class ReplayValidator
{
    private readonly Tuning _tuning;
    private readonly ContentDb _content;

    public ReplayValidator(Tuning tuning, ContentDb content)
    {
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        _content = content ?? throw new ArgumentNullException(nameof(content));
    }

    public static ReplayValidator CreateDefault() => new(Tuning.LoadDefault(), ContentDb.LoadDefault());

    public ReplayValidation Validate(FieldSubmission entry)
    {
        if (entry is null) throw new ArgumentNullException(nameof(entry));
        if (entry.CoreVersion != CoreInfo.BuildId)
            return Fail(ReplayVerdict.WrongCoreVersion, "Played on Core " + entry.CoreVersion + ", this is " + CoreInfo.BuildId + ".");
        Command[] commands;
        var lb = _tuning.Leaderboard;
        try { commands = ReplayCodec.FromText(entry.Replay, lb.MaxReplayCommands, lb.MaxReplayBytes); }
        catch (FormatException e) { return Fail(ReplayVerdict.MalformedReplay, e.Message); }

        var s = new BoardSession(_tuning, _content);
        s.StartField(entry.Seed);
        for (int i = 0; i < commands.Length; i++)
        {
            if (!s.IsBoardActive)
                return Fail(ReplayVerdict.TrailingCommands, "Command " + i + " comes after the field ended.", s);
            try { s.Execute(commands[i]); }
            catch (Exception e) // a tampered replay may hit any guard: reject it, never crash the server
            {
                return Fail(ReplayVerdict.IllegalCommand, "Command " + i + " (" + commands[i].Kind + ") is illegal: " + e.Message, s);
            }
        }
        if (s.IsBoardActive) return Fail(ReplayVerdict.NotFinished, "The replay does not end the field.", s);
        string score = s.TotalScore.ToString();
        if (score != entry.Score) return Fail(ReplayVerdict.ScoreMismatch, "Claimed " + entry.Score + ", replay scores " + score + ".", s);
        if (s.FieldEndHash != entry.StateHash) return Fail(ReplayVerdict.HashMismatch, "End state hash differs.", s);
        var sub = s.CreateFieldSubmission(entry.Player, entry.Date);
        if (sub.MaxCombo != entry.MaxCombo || sub.Distance != entry.Distance || sub.Tiles != entry.Tiles ||
            sub.Chunks != entry.Chunks || sub.EndReason != entry.EndReason)
            return Fail(ReplayVerdict.StatsMismatch, "Shown stats differ from the replay.", s);
        return new ReplayValidation(ReplayVerdict.Accepted, "OK", score, s.FieldEndHash);
    }

    private static ReplayValidation Fail(ReplayVerdict v, string reason, BoardSession? s = null) =>
        new(v, reason, s?.TotalScore.ToString() ?? "", s?.FieldEndHash ?? 0);
}
