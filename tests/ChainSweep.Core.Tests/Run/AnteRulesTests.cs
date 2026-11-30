using System;
using ChainSweep.Core.Run;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Run;

/// <summary>GAMELOGIC §5.1 targets, §11.1 size/density per ante, §10.5 boss draws.</summary>
public sealed class AnteRulesTests
{
    [Theory]
    [InlineData(1, 1000, 1500, 2500)]
    [InlineData(2, 1730, 2595, 4325)]
    [InlineData(3, 2993, 4489, 7482)]
    [InlineData(4, 5178, 7767, 12944)]
    [InlineData(8, 46379, 69569, 115948)]
    public void Targets_MatchTheTable(int ante, double small, double big, double boss)
    {
        Assert.Equal(small, AnteRules.Target(Tuning, ante, BoardKind.Small));
        Assert.Equal(big, AnteRules.Target(Tuning, ante, BoardKind.Big));
        Assert.Equal(boss, AnteRules.Target(Tuning, ante, BoardKind.Boss));
    }

    [Fact]
    public void Endless_DoublesPerAnte_FromAnte9()
    {
        double a8 = 1000 * Math.Pow(1.73, 7);
        Assert.Equal(Math.Round(a8 * 2), AnteRules.Target(Tuning, 9, BoardKind.Small));
        Assert.Equal(Math.Round(a8 * 8), AnteRules.Target(Tuning, 11, BoardKind.Small));
    }

    [Theory]
    [InlineData(2560, 2560)]
    [InlineData(26844, 26800)]
    [InlineData(4096, 4100)]
    [InlineData(67109, 67100)]
    [InlineData(1000, 1000)]
    [InlineData(999, 999)]
    public void DisplayTarget_ThreeSignificantFigures(double target, double shown)
    {
        Assert.Equal(shown, AnteRules.DisplayTarget(target, Tuning.Display.TargetSignificantFigures));
    }

    [Theory]
    [InlineData(1, 9, 10, 11)]
    [InlineData(4, 12, 13, 14)]
    [InlineData(7, 15, 16, 16)]
    [InlineData(8, 16, 16, 16)]
    [InlineData(20, 16, 16, 16)]
    public void RectSize_GrowsPerAnte_BigPlus1_BossPlus2_Capped(int ante, int small, int big, int boss)
    {
        Assert.Equal(small, AnteRules.RectSize(Tuning, ante, BoardKind.Small));
        Assert.Equal(big, AnteRules.RectSize(Tuning, ante, BoardKind.Big));
        Assert.Equal(boss, AnteRules.RectSize(Tuning, ante, BoardKind.Boss));
    }

    [Fact]
    public void Density_FollowsTheCurve_AndCaps()
    {
        Assert.Equal(0.12, AnteRules.Density(Tuning, 1), 9);
        Assert.Equal(0.12 + 0.08 * (1 - Math.Exp(-0.75)), AnteRules.Density(Tuning, 4), 9);   // ≈ 16%
        Assert.Equal(0.12 + 0.08 * (1 - Math.Exp(-1.75)), AnteRules.Density(Tuning, 8), 9);   // ≈ 18.6%
        Assert.True(AnteRules.Density(Tuning, 60) <= 0.20);
        Assert.Equal(0.20, AnteRules.BoardDensity(Tuning, 60, TestUtil.Content.Boss("the_hive")), 9);  // bonus still capped
    }

    [Fact]
    public void KindAt_SmallBigBoss()
    {
        Assert.Equal(BoardKind.Small, AnteRules.KindAt(0));
        Assert.Equal(BoardKind.Big, AnteRules.KindAt(1));
        Assert.Equal(BoardKind.Boss, AnteRules.KindAt(2));
    }

    [Fact]
    public void Bosses_EventBossesSinceM5_HexBossFromAnte2SinceM6()
    {
        // With event bosses off (the M4 behaviour) only The Hourglass is left.
        for (ulong seed = 0; seed < 50; seed++)
            Assert.Equal("the_hourglass", AnteRules.PickBoss(TestUtil.NoEventBosses, TestUtil.Content, seed, 1)?.Id);

        var withEvents = Tuning; // M5: tuning.bosses.eventBossesEnabled is on
        Assert.True(withEvents.Bosses.EventBossesEnabled);
        var seen = new System.Collections.Generic.HashSet<string>();
        for (ulong seed = 0; seed < 200; seed++)
        {
            // Ante 1 is rect only (GAMELOGIC §11.1, bosses.hexBossesFromHexAnte): The Hive can't be drawn there.
            var b = AnteRules.PickBoss(withEvents, TestUtil.Content, seed, 1)!;
            Assert.False(b.IsHex);
            seen.Add(b.Id);
        }
        Assert.Equal(5, seen.Count);
        seen.Clear();
        bool hive = false;
        for (ulong seed = 0; seed < 200; seed++)
        {
            var b = AnteRules.PickBoss(withEvents, TestUtil.Content, seed, 3)!;
            hive |= b.IsHex;
            seen.Add(b.Id);
            Assert.Same(b, AnteRules.PickBoss(withEvents, TestUtil.Content, seed, 3)); // deterministic per seed and ante
        }
        Assert.True(hive);
        Assert.Equal(6, seen.Count); // M6: tuning.bosses.hexBossesEnabled adds The Hive
    }

    [Fact]
    public void NoBosses_GivesAPlainBossBoard()
    {
        var noBosses = Core.Content.ContentDb.Parse(
            System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "items.json")),
            System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", "consumables.json")));
        Assert.Null(AnteRules.PickBoss(Tuning, noBosses, 1, 1));
    }
}
