using System.Text.Json.Nodes;
using ChainSweep.Core.Run;
using ChainSweep.Core.Run.Save;
using Xunit;
using static ChainSweep.Core.Tests.Meta.MetaTestUtil;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Meta;

/// <summary>Kit and stake are part of the run save (v4) and of the replay/state hash.</summary>
public sealed class MetaSaveTests
{
    private static void Play(BoardSession s, int actions)
    {
        var b = s.Board;
        double t = s.NowMs;
        if (!b.IsGenerated) s.Dig(s.Grid.CentreCell, t += 16);
        int done = 0;
        for (int c = 0; c < b.Count && s.IsBoardActive && done < actions; c++)
        {
            s.Tick(40);
            t = s.NowMs + 1;
            if (b.IsHidden(c) && b.IsMine(c)) { if (!b.IsFlagged(c)) { s.Flag(c, t); done++; } }
            else if (b.IsHidden(c)) { s.Dig(c, t); done++; }
        }
    }

    private static BoardSession Load(RunSave save)
    {
        var s = new BoardSession(Tuning, Db);
        s.LoadSave(SaveCodec.FromJson(SaveCodec.ToJson(save)));
        return s;
    }

    [Theory]
    [InlineData("speed_kit", "gold")]
    [InlineData("gambler_kit", "blue")]
    [InlineData("hex_kit", "purple")]
    [InlineData("lantern_kit", "black")]
    public void Replay_WithAKitAndAStake_GivesAnEqualStateHash(string kit, string stake)
    {
        var live = Start(kit, stake, 31);
        WinTrivialBoard(live);
        live.CashOut();
        live.StartNextBoard(); // Ante 1 Big
        Play(live, 12);
        Assert.True(live.IsBoardActive);
        for (int k = 0; k < 300; k++) live.Tick(16.6);
        var save = live.CreateSave();

        var replay = Start(kit, stake, 31);
        WinTrivialBoard(replay);
        replay.CashOut();
        replay.StartNextBoard();
        foreach (var c in save.Board!.Commands) replay.Execute(c);
        Assert.Equal(live.StateHash(), replay.StateHash());

        var loaded = Load(save);
        Assert.Equal(live.StateHash(), loaded.StateHash());
        Assert.Equal(kit, loaded.Run.Kit.Id);
        Assert.Equal(stake, loaded.Run.Stake.Id);
        Assert.Equal(live.Rules.ComboWindowMs, loaded.Rules.ComboWindowMs);
        Assert.Equal(live.Slots.Capacity, loaded.Slots.Capacity);
    }

    [Fact]
    public void KitStakeAndGentle_ChangeTheStateHash()
    {
        ulong classic = Start("classic").StateHash();
        Assert.NotEqual(classic, Start("speed_kit").StateHash());
        Assert.NotEqual(classic, Start("classic", "red").StateHash());
        Assert.NotEqual(classic, Start("classic", gentle: true).StateHash());
        Assert.Equal(classic, Start("classic").StateHash());
    }

    [Fact]
    public void ShopSave_KeepsKitAndStakePrices()
    {
        var s = Start("desert_kit", "purple", 9);
        WinTrivialBoard(s);
        s.CashOut();
        var loaded = Load(s.CreateSave());
        Assert.Equal(s.StateHash(), loaded.StateHash());
        for (int i = 0; i < s.Shop.ItemOffers.Length; i++) Assert.Equal(s.Shop.ItemOffers[i].Price, loaded.Shop.ItemOffers[i].Price);
        loaded.StartNextBoard();
        s.StartNextBoard();
        Assert.Equal("sandstorm", loaded.ActiveEvent!.Id);
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }

    [Fact]
    public void GentleAndSeededFlags_RoundTrip()
    {
        var s = Start("classic", gentle: true, seeded: true);
        var loaded = Load(s.CreateSave());
        Assert.True(loaded.Run.Gentle);
        Assert.True(loaded.Run.Seeded);
        Assert.Equal(Tuning.Meta.GentleComboWindowMs, loaded.ComboWindowModifierMs);
    }

    [Fact]
    public void V3Save_MigratesToClassicOnWhite()
    {
        var s = Start("classic", seed: 5);
        s.Dig(s.Grid.CentreCell, 1);
        var node = JsonNode.Parse(SaveCodec.ToJson(s.CreateSave()))!.AsObject();
        Assert.Equal(SaveCodec.CurrentVersion, (int)node["saveVersion"]!);
        node["saveVersion"] = 3;
        node.Remove("mode"); // v5 field
        foreach (var k in new[] { "kit", "stake", "gentle", "seeded" }) Assert.True(node.Remove(k), k);
        var save = SaveCodec.FromJson(node.ToJsonString());
        Assert.Equal(SaveCodec.CurrentVersion, save.SaveVersion);
        Assert.Equal("classic", save.Kit);
        Assert.Equal("white", save.Stake);
        Assert.False(save.Gentle);
        Assert.False(save.Seeded);
        var loaded = new BoardSession(Tuning, Db);
        loaded.LoadSave(save);
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }

    [Fact]
    public void SaveWithAnUnknownKit_IsRefusedAtLoad()
    {
        var save = Start("classic").CreateSave();
        save.Kit = "nope";
        Assert.Throws<System.ArgumentException>(() => new BoardSession(Tuning, Db).LoadSave(save));
    }
}
