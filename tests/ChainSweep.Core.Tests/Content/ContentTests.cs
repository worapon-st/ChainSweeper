using System;
using System.IO;
using ChainSweep.Core.Content;
using ChainSweep.Core.Items;
using ChainSweep.Core.Scoring;
using Xunit;

namespace ChainSweep.Core.Tests.Content;

public sealed class ContentTests
{
    private static string DataDir => Path.Combine(AppContext.BaseDirectory, "data");

    [Fact]
    public void FileOnDisk_MatchesEmbeddedCopy()
    {
        var disk = Tuning.Load(Path.Combine(DataDir, "tuning.json"));
        var embedded = Tuning.LoadDefault();
        Assert.Equal(disk.Generation.MaxAttempts, embedded.Generation.MaxAttempts);
        Assert.Equal(disk.Combo.Tiers.Length, embedded.Combo.Tiers.Length);
        Assert.Equal(300, disk.Generation.MaxAttempts);
        Assert.Equal(5000, disk.Combo.Tiers[0].WindowMs);
        Assert.Equal(20, disk.Scoring.ChordBonusChips);
        var disk2 = ContentDb.Load(DataDir);
        Assert.Equal(TestUtil.Content.Items.Count, disk2.Items.Count);
        Assert.Equal(70, disk2.Items.Count); // M6: + Hex Key; M8: + Chain Reactor (caches are packs); Items+: + 50
        Assert.Equal(6, disk2.BossList.Count);
        Assert.Equal(23, disk2.Consumables.Count); // Items+: + 9 Survey Maps, 5 Tile Charms, 5 Tools
        Assert.Equal(8, disk2.EventList.Count);
        Assert.Equal(TestUtil.Content.EventList.Count, disk2.EventList.Count);
        Assert.Equal(disk.Economy.StartingGold, embedded.Economy.StartingGold);
    }

    [Fact]
    public void UnknownKey_FailsAtLoad()
    {
        string json = File.ReadAllText(Path.Combine(DataDir, "tuning.json")).Replace("\"noGuess\"", "\"noGues\"");
        Assert.Throws<FormatException>(() => Tuning.Parse(json));
    }

    [Fact]
    public void UnsortedTiers_FailAtLoad()
    {
        string json = File.ReadAllText(Path.Combine(DataDir, "tuning.json")).Replace("\"minCombo\": 10", "\"minCombo\": 3");
        Assert.Throws<FormatException>(() => Tuning.Parse(json));
    }

    [Fact]
    public void Items_CompileToOps()
    {
        var m = TestUtil.Content.Item("metronome");
        Assert.Equal(Rarity.Common, m.Rarity);
        var op = Assert.Single(m.OnActionOps);
        Assert.Equal(OpKind.AddMult, op.Kind);
        Assert.Equal(OpValueKind.PerCombo, op.ValueKind);
        Assert.Equal(5, op.Every);
        var hot = Assert.Single(TestUtil.Content.Item("hot_streak").OnActionOps);
        Assert.Equal(10, hot.ComboAtLeast);
        Assert.Equal(OpConditions.ComboAtLeast, hot.Conditions);
    }

    [Fact]
    public void BadItemJson_FailsAtLoad()
    {
        const string json = "{ \"items\": [ { \"id\": \"x\", \"name\": \"X\", \"rarity\": \"Common\", \"price\": 1, " +
                            "\"triggers\": [ { \"on\": \"OnAction\", \"ops\": [ { \"op\": \"PowMult\", \"value\": 2 } ] } ] } ] }";
        Assert.Throws<FormatException>(() => ContentDb.ParseItems(json));
    }
}
