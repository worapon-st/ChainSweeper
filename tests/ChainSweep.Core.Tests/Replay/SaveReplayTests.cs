using System;
using System.Text.Json.Nodes;
using ChainSweep.Core.Common;
using ChainSweep.Core.Run.Save;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Replay;

/// <summary>ARCHITECTURE §14: record → replay → equal state hash; save round trips in the shop and mid-board.</summary>
public sealed class SaveReplayTests
{
    private static BoardSession NewSession() => new(Tuning, TestUtil.Content);

    private static BoardSession RoundTrip(BoardSession s)
    {
        string json = SaveCodec.ToJson(s.CreateSave());
        var loaded = NewSession();
        loaded.LoadSave(SaveCodec.FromJson(json));
        return loaded;
    }

    /// <summary>
    /// A busy stretch of play with every logged command kind: flags, digs, chords, a consumable, swaps, a sale,
    /// many small ticks and a timeout break (with Dowsing Rod using the loot stream).
    /// </summary>
    private static void PlaySome(BoardSession s, int actions, ref double t)
    {
        var b = s.Board;
        if (!b.IsGenerated) s.Dig(s.Grid.CentreCell, t += 16);
        int done = 0;
        for (int c = 0; c < b.Count && s.IsBoardActive && done < actions; c++)
        {
            for (int k = 0; k < 3; k++) s.Tick(5.3);       // frame ticks between inputs
            t = s.NowMs + 1.7;
            if (b.IsHidden(c) && b.IsMine(c)) { if (!b.IsFlagged(c)) { s.Flag(c, t); done++; } }
            else if (b.IsHidden(c)) { s.Dig(c, t); done++; }
            else if (b.IsRevealed(c) && b.NumberAt(c) > 0 && done % 7 == 0) { s.Chord(c, t); done++; }
            if (done == actions / 2)
            {
                s.SwapItems(0, 1);
                for (int k = 0; k < 400; k++) s.Tick(16.6); // > 5 s of ticks: the combo times out
            }
        }
    }

    private static BoardSession RunWithLoadout(ulong seed)
    {
        var s = NewSession();
        s.StartRun(seed);
        // Skip to Ante 4's Boss Field (14×14, The Hourglass) so there is room to play.
        for (int i = 0; i < 11; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        // Before the first command, dev hooks become part of the board's start state (replayable).
        s.SetItem(0, "dowsing_rod");
        s.SetItem(1, "shovel");
        s.SetItem(2, "second_wind");
        s.SetItem(3, "metronome");
        s.SetConsumable(0, "freeze");
        s.SetConsumable(1, "double_down");
        return s;
    }

    [Fact]
    public void Replay_FromTheCommandLog_GivesAnEqualStateHash()
    {
        var live = RunWithLoadout(77);
        double t = 0;
        live.UseConsumable(1, -1, t += 3);   // Double Down pending for the first dig
        PlaySome(live, 2, ref t);
        Assert.True(live.IsBoardActive); // the sale below must be a board command, not a shop-time sale
        live.SellItem(3);
        live.UseConsumable(0, -1, t = live.NowMs + 2); // Freeze
        PlaySome(live, 30, ref t);
        for (int k = 0; k < 50; k++) live.Tick(7.77);   // trailing ticks after the last command

        var log = live.CreateSave();   // flushes the trailing ticks into the log
        var replay = RunWithLoadout(77);
        foreach (var c in log.Board!.Commands) replay.Execute(c);

        Assert.Equal(live.StateHash(), replay.StateHash());
        Assert.Equal(live.NowMs, replay.NowMs);
        Assert.Equal(live.BoardScore, replay.BoardScore);
        Assert.Equal(log.Board.Commands, replay.CreateSave().Board!.Commands); // replay rebuilds the same log
        // Ticks are merged: far fewer entries than ticks sent.
        Assert.True(log.Board.Commands.Length < 600, "log has " + log.Board.Commands.Length + " entries");
    }

    [Fact]
    public void MidBoardSave_RoundTrips_AndPlayContinuesIdentically()
    {
        var s = RunWithLoadout(1234);
        double t = 0;
        s.UseConsumable(1, -1, t += 1);
        PlaySome(s, 25, ref t);
        Assert.True(s.IsBoardActive);

        var loaded = RoundTrip(s);
        Assert.Equal(s.StateHash(), loaded.StateHash());
        Assert.Equal(s.Hearts, loaded.Hearts);
        Assert.Equal(s.ComboCount, loaded.ComboCount);
        Assert.Equal(s.ComboRemainingMs, loaded.ComboRemainingMs);

        double t2 = t;
        PlaySome(s, 30, ref t);
        PlaySome(loaded, 30, ref t2);
        Assert.Equal(s.StateHash(), loaded.StateHash());

        // A second save after loading carries the whole board log.
        var again = RoundTrip(loaded);
        Assert.Equal(loaded.StateHash(), again.StateHash());
    }

    [Fact]
    public void MidBoardSave_BeforeTheFirstDig_RoundTrips()
    {
        var s = RunWithLoadout(8);
        var loaded = RoundTrip(s);
        Assert.Equal(s.StateHash(), loaded.StateHash());
        Assert.False(loaded.Board.IsGenerated);
        Assert.Equal("dowsing_rod", loaded.Slots[0]?.Id);
    }

    [Fact]
    public void FullyClearedBoard_NotYetCashedOut_RoundTrips()
    {
        var s = NewSession();
        s.StartRun(3);
        ClearBoard(s, 0);
        Assert.True(s.CanCashOut);
        var loaded = RoundTrip(s);
        Assert.True(loaded.CanCashOut);
        Assert.Equal(s.CashOut(), loaded.CashOut());
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }

    [Fact]
    public void ShopSave_RoundTrips_RerollsAndNextBoardMatch()
    {
        var s = NewSession();
        s.StartRun(21);
        WinTrivialBoard(s);
        s.CashOut();
        s.SetGold(60);
        s.BuyItem(0);
        s.Reroll();
        s.BuyConsumable(1);

        var loaded = RoundTrip(s);
        Assert.Equal(s.StateHash(), loaded.StateHash());
        Assert.True(loaded.Shop.IsOpen);
        Assert.False(loaded.HasBoard);
        Assert.True(loaded.CanStartNextBoard);
        Assert.Equal(s.Shop.Visit, loaded.Shop.Visit);
        Assert.Equal(s.Shop.RerollCost, loaded.Shop.RerollCost);

        Assert.Equal(s.Reroll(), loaded.Reroll());        // the shop RNG continues from the same position
        Assert.Equal(s.StateHash(), loaded.StateHash());

        s.StartNextBoard();
        loaded.StartNextBoard();
        Assert.Equal(s.Target, loaded.Target);
        double ta = 0, tb = 0;
        PlaySome(s, 20, ref ta);
        PlaySome(loaded, 20, ref tb);
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }

    [Fact]
    public void Save_KeepsRunProgress()
    {
        var s = NewSession();
        s.StartRun(6);
        for (int i = 0; i < 4; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        WinTrivialBoard(s);
        s.CashOut();
        var save = s.CreateSave();
        Assert.Equal(2, save.Ante);
        Assert.Equal(1, save.BoardInAnte);
        Assert.Equal(5, save.BoardsWon);
        var loaded = RoundTrip(s);
        loaded.StartNextBoard();
        Assert.Equal(Core.Run.BoardKind.Boss, loaded.BoardKind);
        Assert.Equal(s.TargetFor(2, Core.Run.BoardKind.Boss), loaded.Target);
    }

    [Fact]
    public void SaveJson_HasAVersion_NewerVersionsAreRefused()
    {
        var s = NewSession();
        s.StartRun(1);
        string json = SaveCodec.ToJson(s.CreateSave());
        Assert.Contains("\"saveVersion\":" + SaveCodec.CurrentVersion, json);
        Assert.Contains("\"kind\"", SaveCodec.ToJson(RunWithLoadoutAfterDig()));

        var node = JsonNode.Parse(json)!.AsObject();
        node["saveVersion"] = SaveCodec.CurrentVersion + 1;
        Assert.Throws<FormatException>(() => SaveCodec.FromJson(node.ToJsonString()));
        node.Remove("saveVersion");
        Assert.Throws<FormatException>(() => SaveCodec.FromJson(node.ToJsonString()));
        Assert.Throws<FormatException>(() => SaveCodec.FromJson("not json"));
        Assert.Throws<FormatException>(() => SaveCodec.FromJson("{\"saveVersion\":1,\"bogus\":2}"));
    }

    private static RunSave RunWithLoadoutAfterDig()
    {
        var s = RunWithLoadout(2);
        s.Dig(40, 1);
        return s.CreateSave();
    }

    [Fact]
    public void Migrations_UpgradeOldSavesStepByStep()
    {
        var s = NewSession();
        s.StartRun(1);
        var node = JsonNode.Parse(SaveCodec.ToJson(s.CreateSave()))!.AsObject();
        node["saveVersion"] = 1;
        node["gold"] = null;
        node["oldGold"] = 42;  // pretend v1 named it differently and v2 renamed it
        Func<JsonObject, JsonObject>[] steps =
        {
            o => { o["gold"] = o["oldGold"]!.GetValue<int>(); o.Remove("oldGold"); return o; },
        };
        var save = SaveCodec.FromJson(node.ToJsonString(), steps, currentVersion: 2);
        Assert.Equal(42, save.Gold);
    }

    [Fact]
    public void V1Save_KeepsTheHourglass_AndPlaysNormal()
    {
        // A v1 save (M4): no boss or board event fields. v1 could only draw The Hourglass and had no events.
        var s = NewSession();
        s.StartRun(5);
        s.Dig(s.Grid.CentreCell, 1);
        var node = JsonNode.Parse(SaveCodec.ToJson(s.CreateSave()))!.AsObject();
        node["saveVersion"] = 1;
        node.Remove("boss");
        node["board"]!.AsObject().Remove("event");
        node["board"]!.AsObject().Remove("eventReplaced");
        var save = SaveCodec.FromJson(node.ToJsonString());
        Assert.Equal(SaveCodec.CurrentVersion, save.SaveVersion);
        Assert.Equal("the_hourglass", save.Boss);
        Assert.Equal("normal", save.Board!.Event);
        var loaded = NewSession();
        loaded.LoadSave(save);
        Assert.Equal("the_hourglass", loaded.Run.Boss!.Id);
        Assert.Null(loaded.ActiveEvent);
        Assert.Equal(s.StateHash(), loaded.StateHash()); // Ante 1 Small: Normal either way
    }

    [Fact]
    public void Replay_WithSandstormAndAftershockBosses_GivesAnEqualStateHash()
    {
        foreach (var id in new[] { "sandstorm", "aftershock" })
        {
            var live = RunWithLoadout(77);
            live.SetEvent(id);
            double t = 0;
            PlaySome(live, 30, ref t);
            for (int k = 0; k < 2000; k++) live.Tick(16.6); // > 30 s: gusts and shifts
            var save = live.CreateSave();
            var replay = RunWithLoadout(77);
            replay.SetEvent(id);
            foreach (var c in save.Board!.Commands) replay.Execute(c);
            Assert.Equal(live.StateHash(), replay.StateHash());
            Assert.Equal(live.StateHash(), RoundTrip(live).StateHash());
        }
    }

    [Fact]
    public void BigScore_TextRoundTrips()
    {
        var small = BigScore.FromLong(123_456_789);
        Assert.Equal(small, BigScore.Parse(small.ToString()));
        var big = BigScore.MultiplyFloor(1.234567e200, 3.3);
        var back = BigScore.Parse(big.ToString());
        Assert.Equal(big, back);
        Assert.Equal(big.ToString(), back.ToString());
    }

    [Fact]
    public void NoRun_NothingToSave()
    {
        var s = Session("*..");
        Assert.False(s.CanSave);
        Assert.Throws<InvalidOperationException>(() => s.CreateSave());
    }
}
