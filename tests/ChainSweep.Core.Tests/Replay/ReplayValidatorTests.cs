using System;
using System.Linq;
using ChainSweep.Core.Commands;
using ChainSweep.Core.Endless;
using ChainSweep.Core.Replay;
using ChainSweep.Core.Tests.Endless;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Replay;

/// <summary>ARCHITECTURE §14 (M8): the leaderboard validator re-simulates the replay and checks every claim.</summary>
public sealed class ReplayValidatorTests
{
    private static readonly ReplayValidator Validator = new(Tuning, TestUtil.Content);

    private static FieldSubmission Genuine(ulong seed = 61, int toX = 3 * 16)
    {
        var s = FieldBot.Start(seed);
        FieldBot.SweepEast(s, 0, toX);
        s.EndField(s.NowMs + 10);
        return s.CreateFieldSubmission("tester", "2026-11-26");
    }

    private static FieldSubmission Copy(FieldSubmission e) => new()
    {
        CoreVersion = e.CoreVersion, Seed = e.Seed, Player = e.Player, Date = e.Date, Score = e.Score, StateHash = e.StateHash,
        MaxCombo = e.MaxCombo, Distance = e.Distance, Tiles = e.Tiles, Chunks = e.Chunks, EndReason = e.EndReason, Replay = e.Replay,
    };

    [Fact]
    public void Genuine_IsAccepted()
    {
        var e = Genuine();
        var r = Validator.Validate(e);
        Assert.True(r.IsAccepted, r.Reason);
        Assert.Equal(e.Score, r.ReplayedScore);
        Assert.Equal(e.StateHash, r.ReplayedHash);
        Assert.Equal(CoreInfo.BuildId, e.CoreVersion);
        Assert.True(e.Distance > 0 && e.Tiles > 0 && e.Chunks >= 9);
        Assert.Equal(BoardEndReason.Retired, e.EndReason);
    }

    [Fact]
    public void OutOfHearts_IsAcceptedToo()
    {
        var s = FieldBot.Start(62);
        double t = s.NowMs;
        for (int y = 0; y < 16 && s.IsBoardActive; y++)
            for (int x = 0; x < 16 && s.IsBoardActive; x++)
                if (s.Field.TryReadTile(x, y, out var f, out _) && (f & Core.Board.CellFlags.Mine) != 0 && (f & Core.Board.CellFlags.Revealed) == 0)
                    s.DigAt(x, y, t += 100);
        Assert.Equal(BoardEndReason.OutOfHearts, s.EndReason);
        var r = Validator.Validate(s.CreateFieldSubmission("p", "d"));
        Assert.True(r.IsAccepted, r.Reason);
    }

    [Fact]
    public void ASecondField_OnTheSameSession_IsAccepted()
    {
        // The game reuses one session: a field must replay from game time 0 whatever was played before it.
        var s = FieldBot.Start(63);
        FieldBot.SweepEast(s, 0, 20);
        s.EndField(s.NowMs + 1);
        s.StartField(64);
        s.DigAt(8, 8, s.NowMs + 5);
        FieldBot.SweepEast(s, 0, 20);
        s.EndField(s.NowMs + 1);
        var r = Validator.Validate(s.CreateFieldSubmission("p", "d"));
        Assert.True(r.IsAccepted, r.Reason);
    }

    [Fact]
    public void TamperedScore_IsRejected()
    {
        var e = Copy(Genuine());
        e.Score = (double.Parse(e.Score, System.Globalization.CultureInfo.InvariantCulture) * 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(ReplayVerdict.ScoreMismatch, Validator.Validate(e).Verdict);
    }

    [Fact]
    public void TamperedHashOrStats_AreRejected()
    {
        var g = Genuine();
        var e = Copy(g);
        e.StateHash ^= 1;
        Assert.Equal(ReplayVerdict.HashMismatch, Validator.Validate(e).Verdict);
        e = Copy(g);
        e.Distance += 100;
        Assert.Equal(ReplayVerdict.StatsMismatch, Validator.Validate(e).Verdict);
        e = Copy(g);
        e.Seed += 1; // the same commands on another field: a different game
        Assert.False(Validator.Validate(e).IsAccepted);
    }

    [Fact]
    public void TamperedCommand_IsRejected()
    {
        var g = Genuine();
        var cmds = ReplayCodec.FromText(g.Replay, 1 << 20, 1 << 26);
        // Move one dig to a tile that is a mine: the replay no longer reaches the claimed score / hash.
        var probe = new BoardSession(Tuning, TestUtil.Content);
        probe.StartField(g.Seed);
        int idx = Array.FindIndex(cmds, 5, c => c.Kind == CommandKind.Dig);
        var (x, y) = FieldGrid.Unpack(cmds[idx].Cell);
        cmds[idx] = cmds[idx] with { Cell = FieldGrid.Pack(x, y + 1) };
        var e = Copy(g);
        e.Replay = ReplayCodec.ToText(cmds);
        var r = Validator.Validate(e);
        Assert.False(r.IsAccepted);
        Assert.Contains(r.Verdict, new[] { ReplayVerdict.ScoreMismatch, ReplayVerdict.HashMismatch, ReplayVerdict.StatsMismatch, ReplayVerdict.NotFinished, ReplayVerdict.TrailingCommands });
        // A changed timestamp (here: a long pause that lets the combo run out) changes the outcome too.
        cmds = ReplayCodec.FromText(g.Replay, 1 << 20, 1 << 26);
        cmds[idx] = cmds[idx] with { Ms = cmds[idx].Ms + 60_000 };
        e.Replay = ReplayCodec.ToText(cmds);
        Assert.False(Validator.Validate(e).IsAccepted);
    }

    [Fact]
    public void DifferentCoreVersion_IsRejected()
    {
        var e = Copy(Genuine());
        e.CoreVersion = "0.7.0+0000000000000000";
        Assert.Equal(ReplayVerdict.WrongCoreVersion, Validator.Validate(e).Verdict);
    }

    [Fact]
    public void BrokenUnfinishedOrPaddedReplays_AreRejected()
    {
        var g = Genuine();
        var e = Copy(g);
        e.Replay = "AAAA";
        Assert.Equal(ReplayVerdict.MalformedReplay, Validator.Validate(e).Verdict);
        var cmds = ReplayCodec.FromText(g.Replay, 1 << 20, 1 << 26);
        e.Replay = ReplayCodec.ToText(cmds.AsSpan(0, cmds.Length - 1)); // no EndField
        Assert.Equal(ReplayVerdict.NotFinished, Validator.Validate(e).Verdict);
        e.Replay = ReplayCodec.ToText(cmds.Append(Command.Tick(5)).ToArray());
        Assert.Equal(ReplayVerdict.TrailingCommands, Validator.Validate(e).Verdict);
        e.Replay = ReplayCodec.ToText(cmds.Prepend(Command.SwapItems(99, -4)).ToArray());
        Assert.Equal(ReplayVerdict.IllegalCommand, Validator.Validate(e).Verdict);
    }
}
