using System;
using System.Text.Json.Nodes;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Run;
using ChainSweep.Core.Run.Save;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Run;

/// <summary>
/// GAMELOGIC §11.1 hex boards in the run: which boards are hex, their radius and density, The Hive (§10.5), and
/// save/replay of the board shape (ARCHITECTURE §14, save v3).
/// </summary>
public sealed class HexRunTests
{
    [Theory]
    [InlineData(1, 5, 6, 7)]
    [InlineData(2, 5, 6, 7)]
    [InlineData(3, 6, 7, 8)]
    [InlineData(4, 6, 7, 8)]
    [InlineData(5, 7, 8, 8)]
    [InlineData(7, 8, 8, 8)]
    [InlineData(8, 8, 8, 8)]
    [InlineData(20, 8, 8, 8)]
    public void HexRadius_GrowsHalfPerAnte_BigPlus1_BossPlus2_Capped(int ante, int small, int big, int boss)
    {
        Assert.Equal(small, AnteRules.HexRadius(Tuning, ante, BoardKind.Small));
        Assert.Equal(big, AnteRules.HexRadius(Tuning, ante, BoardKind.Big));
        Assert.Equal(boss, AnteRules.HexRadius(Tuning, ante, BoardKind.Boss));
        Assert.Equal(small, AnteRules.BoardSize(Tuning, ante, BoardKind.Small, GridShape.Hex));
        Assert.Equal(AnteRules.RectSize(Tuning, ante, BoardKind.Small), AnteRules.BoardSize(Tuning, ante, BoardKind.Small, GridShape.Rect));
    }

    [Fact]
    public void HexDensity_IsRectPlus3_CappedAt23()
    {
        var hive = TestUtil.Content.Boss("the_hive");
        for (int ante = 1; ante <= 12; ante++)
        {
            double rect = AnteRules.BoardDensity(Tuning, ante, null);
            double hex = AnteRules.BoardDensity(Tuning, ante, null, GridShape.Hex);
            Assert.Equal(Math.Min(rect + Tuning.Run.HexDensityBonus, Tuning.Run.HexDensityMax), hex, 9);
            Assert.True(AnteRules.BoardDensity(Tuning, ante, hive, GridShape.Hex) <= Tuning.Run.HexDensityMax + 1e-12);
        }
        Assert.Equal(0.15, AnteRules.BoardDensity(Tuning, 1, null, GridShape.Hex), 9);
        Assert.Equal(0.23, AnteRules.BoardDensity(Tuning, 8, hive, GridShape.Hex), 9);
    }

    [Fact]
    public void BoardShape_NeverHexAtAnte1_AboutAThirdLater_Deterministic()
    {
        int hex = 0, total = 0;
        for (ulong seed = 0; seed < 2000; seed++)
        {
            Assert.Equal(GridShape.Rect, AnteRules.BoardShape(Tuning, seed, 1, 0, null));
            Assert.Equal(GridShape.Rect, AnteRules.BoardShape(Tuning, seed, 1, 1, null));
            for (int board = 0; board < 2; board++)
            {
                var shape = AnteRules.BoardShape(Tuning, seed, 3, board, null);
                Assert.Equal(shape, AnteRules.BoardShape(Tuning, seed, 3, board, null));
                if (shape == GridShape.Hex) hex++;
                total++;
            }
            // A Boss Field is hex only for The Hive.
            Assert.Equal(GridShape.Rect, AnteRules.BoardShape(Tuning, seed, 3, 2, TestUtil.Content.Boss("the_hourglass")));
            Assert.Equal(GridShape.Hex, AnteRules.BoardShape(Tuning, seed, 3, 2, TestUtil.Content.Boss("the_hive")));
        }
        double rate = (double)hex / total;
        Assert.InRange(rate, Tuning.Run.HexChance - 0.03, Tuning.Run.HexChance + 0.03);
    }

    [Fact]
    public void TheHive_IsEligibleFromAnte2_Only()
    {
        var hive = TestUtil.Content.Boss("the_hive");
        Assert.True(hive.IsHex);
        Assert.False(AnteRules.IsEligible(Tuning, hive, 1));
        Assert.True(AnteRules.IsEligible(Tuning, hive, 2));
        var off = TuningWith(("\"hexBossesEnabled\": true", "\"hexBossesEnabled\": false"));
        Assert.False(AnteRules.IsEligible(off, hive, 5));
        for (ulong seed = 0; seed < 300; seed++) Assert.NotEqual("the_hive", AnteRules.PickBoss(Tuning, TestUtil.Content, seed, 1)?.Id);
    }

    private static ulong HiveSeed(int ante)
    {
        for (ulong seed = 0; seed < 10_000; seed++)
            if (AnteRules.PickBoss(Tuning, TestUtil.Content, seed, ante)?.Id == "the_hive") return seed;
        throw new InvalidOperationException("no Hive seed");
    }

    private static BoardSession AtAnte2Boss(ulong seed)
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(seed);
        for (int i = 0; i < 5; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        Assert.Equal(BoardKind.Boss, s.BoardKind);
        return s;
    }

    [Fact]
    public void TheHive_PlaysAHexBossBoard_WithItsRadiusAndDensity()
    {
        var s = AtAnte2Boss(HiveSeed(2));
        Assert.Equal("the_hive", s.Boss!.Id);
        Assert.Equal(GridShape.Hex, s.BoardShape);
        Assert.Equal(AnteRules.HexRadius(Tuning, 2, BoardKind.Boss), s.BoardSize);
        Assert.Equal(HexGrid.CellCount(s.BoardSize), s.Board.Count);
        s.Dig(s.Grid.CentreCell, 1);
        double d = AnteRules.BoardDensity(Tuning, 2, s.Boss, GridShape.Hex);
        Assert.Equal((int)Math.Round(s.Board.Count * d, MidpointRounding.AwayFromZero), s.Board.MinesTotal);
        ClearBoard(s, 2);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
    }

    [Fact]
    public void RunBoards_FollowTheShapeRoll()
    {
        // Every Small/Big board from Ante 2 has the shape AnteRules rolls, and its size follows that shape.
        for (ulong seed = 0; seed < 30; seed++)
        {
            var s = new BoardSession(Tuning, TestUtil.Content);
            s.StartRun(seed);
            for (int i = 0; i < 8; i++)
            {
                int ante = s.Run.Ante, board = s.Run.BoardInAnte;
                var expected = AnteRules.BoardShape(Tuning, seed, ante, board, s.Run.Boss);
                Assert.Equal(expected, s.BoardShape);
                Assert.Equal(AnteRules.BoardSize(Tuning, ante, s.BoardKind, expected), s.BoardSize);
                WinTrivialBoard(s); s.CashOut(); s.StartNextBoard();
            }
        }
    }

    [Fact]
    public void SetBoardShape_DevHook_SwapsAFreshRunBoard()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(4);
        s.SetBoardShape(GridShape.Hex);
        Assert.Equal(GridShape.Hex, s.BoardShape);
        Assert.Equal(AnteRules.HexRadius(Tuning, 1, BoardKind.Small), s.BoardSize);
        s.SetBoardShape(GridShape.Rect);
        Assert.Equal(GridShape.Rect, s.BoardShape);
        s.Dig(s.Grid.CentreCell, 1);
        Assert.Throws<InvalidOperationException>(() => s.SetBoardShape(GridShape.Hex));
    }

    private static BoardSession HexMidBoard(out double t)
    {
        var s = AtAnte2Boss(HiveSeed(2));
        s.SetItem(0, "hex_key");
        s.SetItem(1, "dowsing_rod");
        t = 0;
        s.Dig(s.Grid.CentreCell, t += 10);
        var b = s.Board;
        int done = 0;
        for (int c = 0; c < b.Count && done < 25 && s.IsBoardActive; c++)
        {
            s.Tick(7.3);
            t = s.NowMs + 1.1;
            if (b.IsHidden(c) && b.IsMine(c)) { if (!b.IsFlagged(c)) { s.Flag(c, t); done++; } }
            else if (b.IsHidden(c)) { s.Dig(c, t); done++; }
        }
        Assert.True(s.IsBoardActive);
        return s;
    }

    [Fact]
    public void HexMidBoardSave_RoundTrips_AndReplays()
    {
        var s = HexMidBoard(out double t);
        string json = SaveCodec.ToJson(s.CreateSave());
        Assert.Contains("\"shape\":\"Hex\"", json);
        var loaded = new BoardSession(Tuning, TestUtil.Content);
        loaded.LoadSave(SaveCodec.FromJson(json));
        Assert.Equal(GridShape.Hex, loaded.BoardShape);
        Assert.Equal(s.BoardSize, loaded.BoardSize);
        Assert.Equal(s.StateHash(), loaded.StateHash());

        // Play continues identically.
        double t2 = t;
        ClearBoard(s, t);
        ClearBoard(loaded, t2);
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }

    [Fact]
    public void ForcedHexBoard_SaveKeepsTheShape_AndTheCommandLogReplays()
    {
        static BoardSession Make()
        {
            var s = new BoardSession(Tuning, TestUtil.Content);
            s.StartRun(91);
            s.SetBoardShape(GridShape.Hex); // Ante 1 is always rect; the dev hook forces hex
            s.SetEvent("sandstorm");
            return s;
        }
        var live = Make();
        double t = 0;
        live.Dig(live.Grid.CentreCell, t += 5);
        for (int c = 0; c < live.Board.Count && live.IsBoardActive; c += 3)
        {
            live.SetCursor(c, live.NowMs + 1);
            if (live.Board.IsHidden(c) && !live.Board.IsMine(c)) live.Dig(c, live.NowMs + 2);
            live.Tick(400);
        }
        var save = live.CreateSave();
        Assert.Equal(GridShape.Hex, save.Board!.Shape);
        var replay = Make();
        foreach (var c in save.Board.Commands) replay.Execute(c);
        Assert.Equal(live.StateHash(), replay.StateHash());

        var loaded = new BoardSession(Tuning, TestUtil.Content);
        loaded.LoadSave(SaveCodec.FromJson(SaveCodec.ToJson(save)));
        Assert.Equal(live.StateHash(), loaded.StateHash());
        Assert.Equal(GridShape.Hex, loaded.BoardShape);
    }

    [Fact]
    public void V2Save_MigratesToRect()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(5);
        s.Dig(s.Grid.CentreCell, 1);
        var node = JsonNode.Parse(SaveCodec.ToJson(s.CreateSave()))!.AsObject();
        node["saveVersion"] = 2;
        node["board"]!.AsObject().Remove("shape");
        node["board"]!.AsObject().Remove("size");
        var save = SaveCodec.FromJson(node.ToJsonString());
        Assert.True(SaveCodec.CurrentVersion >= 3); // v2 → v3 here, then v3 → v4 (M7 kits) on top
        Assert.Equal(SaveCodec.CurrentVersion, save.SaveVersion);
        Assert.Equal(GridShape.Rect, save.Board!.Shape);
        Assert.Equal(0, save.Board.Size);
        var loaded = new BoardSession(Tuning, TestUtil.Content);
        loaded.LoadSave(save);
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }
}
