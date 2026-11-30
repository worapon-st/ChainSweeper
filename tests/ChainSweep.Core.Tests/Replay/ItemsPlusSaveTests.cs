using System.Text.Json.Nodes;
using ChainSweep.Core.Run.Save;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Replay;

/// <summary>Items+ saves (v6) and replays with the new items, maps, charms and tools.</summary>
public sealed class ItemsPlusSaveTests
{
    private static readonly string[] Loadout =
    {
        "mirror", "fossil", "twin_engines", "gamblers_coin", "safety_net",
        "treasure_map", "snowball", "hot_potato", "calm_mind", "anchor",
    };

    private static BoardSession Start(ulong seed)
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(seed);
        for (int i = 0; i < 11; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        for (int i = 0; i < Loadout.Length; i++) s.SetItem(i, Loadout[i]);
        s.SetConsumable(0, "map_1");
        s.SetConsumable(1, "charm_steel");
        s.SetConsumable(2, "dynamite");
        s.SetConsumable(3, "mulligan");
        return s;
    }

    private static void Play(BoardSession s)
    {
        double t = 0;
        s.UseConsumable(0, -1, t += 5);
        s.Dig(s.Grid.CentreCell, t += 20);
        s.UseConsumable(1, -1, t += 20);
        var b = s.Board;
        int hit = -1;
        for (int c = 0; c < b.Count; c++) if (b.IsMine(c) && b.IsHidden(c)) { hit = c; break; }
        s.Dig(hit, t += 20);
        s.UseConsumable(3, -1, t += 20); // Mulligan
        for (int c = 0; c < b.Count && s.IsBoardActive; c++)
        {
            s.Tick(13);
            if (c == b.Count / 2) s.UseConsumable(2, c, s.NowMs + 1);
            if (b.IsHidden(c) && b.IsMine(c)) { if (c % 3 == 0) s.Flag(c, s.NowMs + 1); }
            else if (b.IsHidden(c) && c % 2 == 0) s.Dig(c, s.NowMs + 1);
        }
    }

    [Fact]
    public void MidBoardSave_WithTheNewContent_ReplaysToTheSameHash()
    {
        var live = Start(31);
        Play(live);
        Assert.True(live.IsBoardActive);
        var json = SaveCodec.ToJson(live.CreateSave());
        Assert.Contains("\"mapLevels\"", json);
        var loaded = new BoardSession(Tuning, TestUtil.Content);
        loaded.LoadSave(SaveCodec.FromJson(json));
        Assert.Equal(live.StateHash(), loaded.StateHash());
        Assert.Equal(2, loaded.MapLevel(1));
        for (int i = 0; i < Loadout.Length; i++) Assert.Equal(live.Slots.State(i), loaded.Slots.State(i));
    }

    [Fact]
    public void SameSeedAndCommands_GiveTheSameHash()
    {
        var a = Start(32);
        var b = Start(32);
        Play(a);
        Play(b);
        Assert.Equal(a.StateHash(), b.StateHash());
    }

    [Fact]
    public void V5Save_MigratesToV6_WithBaseMapLevels()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(5);
        WinTrivialBoard(s);
        s.CashOut();
        var root = JsonNode.Parse(SaveCodec.ToJson(s.CreateSave()))!.AsObject();
        Assert.Equal(6, (int)root["saveVersion"]!);
        root.Remove("mapLevels");
        root.Remove("heartsLost");
        root["saveVersion"] = 5;
        // A v5 build had 5 item and 2 consumable slots.
        root["items"] = new JsonArray(null, null, null, null, null);
        root["itemStates"] = new JsonArray(0, 0, 0, 0, 0);
        root["consumables"] = new JsonArray("scan", null);
        var save = SaveCodec.FromJson(root.ToJsonString());
        Assert.Equal(6, save.SaveVersion);
        Assert.Equal(new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1 }, save.MapLevels);
        Assert.Equal(0, save.HeartsLost);
        var t = new BoardSession(Tuning, TestUtil.Content);
        t.LoadSave(save);
        Assert.Equal(10, t.Slots.Capacity);
        Assert.Equal("scan", t.Consumables[0]!.Id);
        Assert.Null(t.Consumables[3]);
        Assert.Equal(1, t.MapLevel(8));
    }
}
