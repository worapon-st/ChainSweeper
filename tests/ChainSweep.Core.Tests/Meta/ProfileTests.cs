using System;
using System.Text.Json.Nodes;
using ChainSweep.Core.Meta;
using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.Meta.MetaTestUtil;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Meta;

/// <summary>GAMELOGIC §11.2, §12, §14: profile codec, unlocks, collection, history and the Gentle seed offer.</summary>
public sealed class ProfileTests
{
    private const string Date = "2026-11-26";
    private static ProfileRules Rules() => new(Tuning, Db);

    // ---- Codec ------------------------------------------------------------------------------------

    [Fact]
    public void Codec_RoundTrips()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("classic");
        r.Observe(p, s);
        LoseRun(s);
        r.RecordRunEnd(p, s, false, Date);
        p.UnlockedKits.Add("speed_kit");
        p.StakeWins["classic"] = 2;
        p.BossesBeaten.Add("the_hive");

        string json = ProfileCodec.ToJson(p);
        Assert.Contains("\"profileVersion\":" + ProfileCodec.CurrentVersion, json);
        var back = ProfileCodec.FromJson(json);
        Assert.Equal(json, ProfileCodec.ToJson(back));
        Assert.Single(back.History);
        Assert.Equal(RunResult.Loss, back.History[0].Result);
        Assert.Equal(2, back.StakeWins["classic"]);
        Assert.Contains("classic", back.Collection.Kits);
    }

    [Fact]
    public void Codec_EmptyProfileRoundTrips_AndNullListsAreNormalized()
    {
        var p = ProfileCodec.FromJson("{\"profileVersion\":1,\"history\":null,\"collection\":null}");
        Assert.Empty(p.History);
        Assert.Empty(p.Collection.Items);
        Assert.Equal(ProfileCodec.ToJson(new Profile()), ProfileCodec.ToJson(p));
    }

    [Fact]
    public void Codec_RefusesNewerMissingAndBrokenVersions()
    {
        Assert.Throws<FormatException>(() => ProfileCodec.FromJson("{\"profileVersion\":" + (ProfileCodec.CurrentVersion + 1) + "}"));
        Assert.Throws<FormatException>(() => ProfileCodec.FromJson("{}"));
        Assert.Throws<FormatException>(() => ProfileCodec.FromJson("{\"profileVersion\":0}"));
        Assert.Throws<FormatException>(() => ProfileCodec.FromJson("{\"profileVersion\":\"one\"}"));
        Assert.Throws<FormatException>(() => ProfileCodec.FromJson("not json"));
        Assert.Throws<FormatException>(() => ProfileCodec.FromJson("[]"));
        Assert.Throws<FormatException>(() => ProfileCodec.FromJson("{\"profileVersion\":1,\"bogus\":2}"));
    }

    [Fact]
    public void Codec_MigrationsRunStepByStep()
    {
        var node = JsonNode.Parse(ProfileCodec.ToJson(new Profile()))!.AsObject();
        node["profileVersion"] = 1;
        node.Remove("gentleStreak");
        node["oldStreak"] = 2; // pretend v1 named it differently
        Func<JsonObject, JsonObject>[] steps =
        {
            o => { o["gentleStreak"] = o["oldStreak"]!.GetValue<int>(); o.Remove("oldStreak"); return o; },
        };
        var p = ProfileCodec.FromJson(node.ToJsonString(), steps, currentVersion: 2);
        Assert.Equal(2, p.GentleStreak);
        Assert.Equal(2, p.ProfileVersion);
    }

    // ---- Unlocks ----------------------------------------------------------------------------------

    [Fact]
    public void NewProfile_OnlyClassicAndWhite()
    {
        var p = new Profile();
        var r = Rules();
        foreach (var k in Db.KitList) Assert.Equal(k.Id == "classic", r.IsKitUnlocked(p, k.Id));
        for (int level = 0; level < Db.StakeList.Count; level++) Assert.Equal(level == 0, r.IsStakeUnlocked(p, "classic", level));
        Assert.Equal("Win on White", r.StakeUnlockText(1));
    }

    [Fact]
    public void SpeedKit_UnlocksAtCombo20()
    {
        var p = new Profile();
        var r = Rules();
        p.Stats.BestCombo = 19;
        Assert.Empty(r.RefreshUnlocks(p).UnlockedKits);
        p.Stats.BestCombo = 20;
        var u = r.RefreshUnlocks(p);
        Assert.Equal(new[] { "speed_kit" }, u.UnlockedKits);
        Assert.True(r.IsKitUnlocked(p, "speed_kit"));
        Assert.Empty(r.RefreshUnlocks(p).UnlockedKits); // once
    }

    [Theory]
    [InlineData("hex_kit", "the_hive")]
    [InlineData("desert_kit", "the_dune")]
    [InlineData("lantern_kit", "the_veil")]
    public void BossKits_UnlockWhenTheirBossIsBeaten(string kit, string boss)
    {
        var p = new Profile();
        var r = Rules();
        Assert.False(r.IsKitUnlocked(p, kit));
        p.BossesBeaten.Add(boss);
        Assert.Contains(kit, r.RefreshUnlocks(p).UnlockedKits);
    }

    [Fact]
    public void PlayingARun_RecordsBossesBeaten_AnteReached_AndUnlocksTheGamblerAtAnte5()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("classic", seed: 11);
        bool gambler = false;
        while (s.Run.Ante < 6)
        {
            WinTrivialBoard(s);
            s.CashOut();
            var won = r.RecordBoardWon(p, s);
            if (s.BoardKind == BoardKind.Boss) Assert.Contains(s.Run.Boss!.Id, p.BossesBeaten);
            s.StartNextBoard();
            var seen = r.Observe(p, s);
            gambler |= seen.UnlockedKits.Contains("gambler_kit") || won.UnlockedKits.Contains("gambler_kit");
            Assert.Equal(s.Run.Ante >= 5, r.IsKitUnlocked(p, "gambler_kit"));
        }
        Assert.True(gambler);
        Assert.Equal(6, p.Stats.BestAnte);
        Assert.InRange(p.BossesBeaten.Count, 1, 5); // five Boss Fields beaten; a boss may come up twice
    }

    [Fact]
    public void WinningOnAStake_UnlocksTheNextOne_ForEveryKit()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("classic", "white", 3);
        WinRun(s, r, p);
        Assert.True(s.Run.HasWon);
        Assert.Equal(0, p.StakeWins["classic"]);
        Assert.True(r.IsStakeUnlocked(p, "classic", 1));
        Assert.True(r.IsStakeUnlocked(p, "speed_kit", 1)); // ⚑ meta.stakeUnlocksPerKit = false
        Assert.False(r.IsStakeUnlocked(p, "classic", 2));

        var end = r.RecordRunEnd(p, s, false, Date); // the player stops after the win
        Assert.Equal(RunResult.Win, end.Entry!.Result);
        Assert.Equal(RunEndCause.Retired, end.Entry.Cause);
        Assert.Equal(1, p.Stats.Wins);
        Assert.Empty(end.UnlockedStakes); // already reported at the winning cash out
    }

    [Fact]
    public void WinningCashOut_ReportsTheStakeUnlock()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("classic", "red", 4);
        p.StakeWins["classic"] = 0;
        ProfileUpdate? last = null;
        while (!s.Run.HasWon)
        {
            WinTrivialBoard(s);
            s.CashOut();
            last = r.RecordBoardWon(p, s);
            if (!s.Run.HasWon) s.StartNextBoard();
        }
        Assert.Equal(new[] { new StakeUnlock(null, "green") }, last!.UnlockedStakes);
        Assert.True(r.IsStakeUnlocked(p, "hex_kit", 2));
    }

    [Fact]
    public void SeededRuns_DontCountForUnlocks()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("classic", seed: 11, seeded: true);
        for (int i = 0; i < 12; i++) { WinTrivialBoard(s); s.CashOut(); r.RecordBoardWon(p, s); s.StartNextBoard(); r.Observe(p, s); }
        Assert.Equal(5, s.Run.Ante);
        Assert.Equal(0, p.Stats.BestAnte);
        Assert.Empty(p.BossesBeaten);
        Assert.False(r.IsKitUnlocked(p, "gambler_kit"));
        Assert.NotEmpty(p.Collection.Bosses); // the collection still fills in
    }

    // ---- Collection -------------------------------------------------------------------------------

    [Fact]
    public void Observe_DiscoversKitItemsConsumablesEventsAndBosses_Once()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("lantern_kit", seed: 2);
        var u = r.Observe(p, s);
        Assert.Contains(new Discovery(DiscoveryKind.Kit, "lantern_kit"), u.Discovered);
        Assert.Contains(new Discovery(DiscoveryKind.Item, "fog_lamp"), u.Discovered);
        Assert.Contains(new Discovery(DiscoveryKind.Event, "fog"), u.Discovered);
        Assert.True(u.HasNews);
        Assert.Empty(r.Observe(p, s).Discovered);

        WinTrivialBoard(s);
        s.CashOut();
        u = r.Observe(p, s); // shop offers count as seen
        foreach (var o in s.Shop.ItemOffers) if (o.Item is { } it) Assert.Contains(it.Id, p.Collection.Items);
        foreach (var o in s.Shop.ConsumableOffers) if (o.Consumable is { } c) Assert.Contains(c.Id, p.Collection.Consumables);
        Assert.NotEmpty(u.Discovered);

        s.StartNextBoard();
        while (s.BoardKind != BoardKind.Boss) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        r.Observe(p, s);
        Assert.Contains(s.Boss!.Id, p.Collection.Bosses);
    }

    // ---- History ----------------------------------------------------------------------------------

    [Fact]
    public void History_Loss()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("speed_kit", "red", 77);
        LoseRun(s);
        Assert.True(s.Run.IsOver);
        var u = r.RecordRunEnd(p, s, false, Date);
        var e = Assert.Single(p.History);
        Assert.Same(e, u.Entry);
        Assert.Equal(RunResult.Loss, e.Result);
        Assert.Equal(RunEndCause.OutOfHearts, e.Cause);
        Assert.Equal(Date, e.Date);
        Assert.Equal(77UL, e.Seed);
        Assert.Equal("speed_kit", e.Kit);
        Assert.Equal("red", e.Stake);
        Assert.Equal(1, e.Ante);
        Assert.Equal(s.TotalScore.ToString(), e.Score);
        Assert.Equal(1, p.Stats.Losses);
        Assert.Equal(1, p.Stats.Runs);
        Assert.Equal(1, p.GentleStreak);
    }

    [Fact]
    public void History_Win()
    {
        var p = new Profile();
        var r = Rules();
        var s = Start("classic", seed: 8);
        WinRun(s, r, p);
        s.StartNextBoard(); // Endless after the win (§5), then the run is lost there
        LoseRun(s);
        var e = r.RecordRunEnd(p, s, false, Date).Entry!;
        Assert.Equal(RunResult.Win, e.Result);
        Assert.Equal(RunEndCause.OutOfHearts, e.Cause);
        Assert.True(e.Ante > Tuning.Run.WinAnte);
        Assert.Equal(1, p.Stats.Wins);
        Assert.Equal(0, p.Stats.Losses);
    }

    [Fact]
    public void History_Abandon_LeavesTheGentleStreak()
    {
        var p = new Profile { GentleStreak = 2 };
        var r = Rules();
        var s = Start("classic", seed: 1);
        s.Dig(s.Grid.CentreCell, 1);
        var e = r.RecordRunEnd(p, s, true, Date).Entry!;
        Assert.Equal(RunResult.Abandoned, e.Result);
        Assert.Equal(RunEndCause.Abandoned, e.Cause);
        Assert.Equal(1, p.Stats.Abandons);
        Assert.Equal(2, p.GentleStreak); // ⚑ meta.gentleAbandonCountsAsLoss = false
    }

    [Fact]
    public void History_IsMostRecentFirst_AndCapped()
    {
        var p = new Profile();
        var r = Rules();
        for (int i = 0; i < Tuning.Meta.HistoryMax + 3; i++)
        {
            var s = Start("classic", seed: (ulong)i);
            r.RecordRunEnd(p, s, true, "d" + i);
        }
        Assert.Equal(Tuning.Meta.HistoryMax, p.History.Count);
        Assert.Equal("d" + (Tuning.Meta.HistoryMax + 2), p.History[0].Date);
    }

    [Fact]
    public void RecordRunEnd_NeedsARun()
    {
        var s = new BoardSession(Tuning, Db);
        s.NewBoard(9, 9, 0.1, 1);
        Assert.Throws<InvalidOperationException>(() => Rules().RecordRunEnd(new Profile(), s, false, Date));
    }

    // ---- Gentle seed ------------------------------------------------------------------------------

    [Fact]
    public void Gentle_OfferedAfterThreeEarlyLossesInARow()
    {
        var p = new Profile();
        var r = Rules();
        for (int i = 0; i < 3; i++)
        {
            Assert.False(r.IsGentleOffered(p));
            var s = Start("classic", seed: (ulong)(100 + i));
            LoseRun(s);
            var u = r.RecordRunEnd(p, s, false, Date);
            Assert.Equal(i == 2, u.GentleOffered);
        }
        Assert.True(r.IsGentleOffered(p));

        // Accepting: one Gentle run with +2 s combo window, and the offer is gone.
        Assert.True(r.AnswerGentleOffer(p, accepted: true));
        Assert.False(r.IsGentleOffered(p));
        var g = Start("classic", seed: 200, gentle: true);
        Assert.Equal(Tuning.Meta.GentleComboWindowMs, g.ComboWindowModifierMs);
        Assert.Equal(Tuning.Combo.Tiers[0].WindowMs + 2000, g.ComboWindowMs);
        LoseRun(g);
        var e = r.RecordRunEnd(p, g, false, Date).Entry!;
        Assert.True(e.Gentle); // the leaf in history
        Assert.Equal(1, p.Stats.GentleRuns);
    }

    [Fact]
    public void Gentle_DecliningAlsoClearsTheOffer_AndIsNeverForced()
    {
        var p = new Profile { GentleStreak = 3 };
        var r = Rules();
        Assert.False(r.AnswerGentleOffer(p, accepted: false));
        Assert.False(r.IsGentleOffered(p));
        Assert.False(r.AnswerGentleOffer(p, accepted: true)); // nothing to accept now
    }

    [Fact]
    public void Gentle_LateLossOrWin_ResetsTheStreak()
    {
        var p = new Profile { GentleStreak = 2 };
        var r = Rules();
        var s = Start("classic", seed: 5);
        for (int i = 0; i < 6; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); } // Ante 3
        LoseRun(s);
        r.RecordRunEnd(p, s, false, Date);
        Assert.Equal(0, p.GentleStreak);
    }

    [Fact]
    public void Gentle_StacksWithKitAndStake()
    {
        var s = Start("speed_kit", "blue", gentle: true);
        Assert.Equal(1000 - 500 + 2000, s.ComboWindowModifierMs);
    }
}
