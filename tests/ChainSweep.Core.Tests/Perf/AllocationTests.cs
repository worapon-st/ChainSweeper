using System;
using Xunit;

namespace ChainSweep.Core.Tests.Perf;

/// <summary>
/// CLAUDE.md hard rule 6: zero allocations per action in dig, chord, cascade, score and tick — with items
/// (ops, conditions, passives, behaviours) and consumables in play.
/// </summary>
// Runs alone: other test classes running in parallel make the per-thread byte count flaky (0/20 fails alone, ~25% in parallel).
[Collection(nameof(AllocationTestsCollection))]
public sealed class AllocationTests
{
    private static readonly string[] FiveItems = { "shovel", "big_numbers", "pair_up", "defusers_calm", "dowsing_rod" };

    private static void Equip(BoardSession s, string[] ids)
    {
        for (int i = 0; i < ids.Length; i++) s.SetItem(i, ids[i]);
    }

    private static void PlayBoard(BoardSession s, ulong seed)
    {
        s.NewBoard(16, 16, 0.2, seed);
        Equip(s, FiveItems);
        PlayOnce(s);
    }

    private static void PlayOnce(BoardSession s)
    {
        double t = 0;
        s.SetConsumable(0, "double_down");
        s.UseConsumable(0, -1, t);    // pending ×2 for the first dig
        s.Dig(8 * 16 + 8, t);        // first dig: generation + solver + cascade
        var b = s.Board;
        s.SetConsumable(0, "freeze");
        s.SetConsumable(1, "scan");
        s.UseConsumable(0, -1, t += 5);
        for (int c = 0; c < b.Count; c++)
        {
            if (!b.IsMine(c) && b.IsHidden(c)) { s.UseConsumable(1, c, t += 5); break; } // Scan as an action
        }
        s.UseConsumable(1, -1, t += 5);  // rejected: empty slot
        for (int c = 0; c < b.Count; c++)
        {
            if (b.IsMine(c) && b.IsHidden(c)) s.Flag(c, t += 5);
        }
        for (int pass = 0; pass < 3 && s.IsBoardActive; pass++)
        {
            for (int c = 0; c < b.Count && s.IsBoardActive; c++)
            {
                if (b.IsRevealed(c)) s.Chord(c, t += 5);   // satisfied chords open neighbours; 0s are no-ops
                else if (!b.IsMine(c)) s.Dig(c, t += 5);
                s.Tick(5);
            }
            s.Tick(100_000);                               // timeout break path (+ Dowsing Rod hint)
        }
        s.Tick(100_000);
    }

    [Fact]
    public void BoardPlay_WithItemsAndConsumables_AllocatesNothing_AfterNewBoard()
    {
        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        PlayBoard(s, 2); // warm-up on the measured seed: a different seed can reach un-JITted paths, which allocate

        s.NewBoard(16, 16, 0.2, 2);
        long before = AllocationProbe.Begin();
        PlayOnce(s);
        long allocated = AllocationProbe.End(before);

        Assert.Equal(0, allocated);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
    }

    [Fact]
    public void RunBoard_WithCommandLogTargetAndBoss_AllocatesNothing()
    {
        // A real run board (Ante 4 Boss, The Hourglass): the command log, merged ticks, TargetReached and
        // the boss window modifier are all on the hot path.
        static BoardSession Make(ulong seed)
        {
            var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
            s.StartRun(seed);
            for (int i = 0; i < 11; i++) { TestUtil.WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
            Equip(s, FiveItems);
            return s;
        }

        static void Play(BoardSession s)
        {
            double t = 0;
            s.Dig(s.Grid.CentreCell, t += 5);
            var b = s.Board;
            for (int c = 0; c < b.Count && s.IsBoardActive; c++)
            {
                if (b.IsMine(c)) { if (!b.IsFlagged(c)) s.Flag(c, t += 5); }
                else if (b.IsHidden(c)) s.Dig(c, t += 5);
                else s.Chord(c, t += 5);
                s.Tick(3);
                s.Tick(2);
                t = s.NowMs;
            }
            s.Tick(100_000);
        }

        Play(Make(2)); // warm-up on the measured seed
        var s = Make(2);
        long before = AllocationProbe.Begin();
        Play(s);
        long allocated = AllocationProbe.End(before);
        Assert.Equal(0, allocated);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
        Assert.True(s.CommandLog.Length > 100);
    }

    /// <summary>
    /// Every environment event on the hot path: triggers inside Tick (gusts, Aftershock's solver re-check), action
    /// hooks (Flood, Gold Rush, Mirage's solver checks), sand re-digs, cursor commands and Visibility masks.
    /// </summary>
    [Theory]
    [InlineData("sandstorm")]
    [InlineData("fog")]
    [InlineData("flood")]
    [InlineData("eclipse")]
    [InlineData("gold_rush")]
    [InlineData("blood_moon")]
    [InlineData("aftershock")]
    [InlineData("mirage")]
    public void BoardPlay_WithEachEvent_AllocatesNothing(string eventId)
    {
        static void Play(BoardSession s)
        {
            double t = 0;
            s.Dig(8 * 16 + 8, t);
            var b = s.Board;
            for (int pass = 0; pass < 2 && s.IsBoardActive; pass++)
            {
                for (int c = 0; c < b.Count && s.IsBoardActive; c++)
                {
                    s.SetCursor(c, s.NowMs);
                    s.Visibility(c);
                    if (b.IsMine(c)) { if (!b.IsFlagged(c) && b.IsHidden(c)) s.Flag(c, s.NowMs); }
                    else if (b.IsHidden(c)) s.Dig(c, s.NowMs);
                    else s.Chord(c, s.NowMs); // a sand tile is re-dug, numbers chord
                    s.Tick(250);              // ~64 s per pass: gusts, warnings, shifts (2 passes stay inside the log's initial capacity)
                    s.ShownNumber(c);
                }
            }
            s.Tick(100_000);
        }

        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        s.NewBoard(16, 16, 0.18, 2); // warm-up on the measured seed
        Equip(s, FiveItems);
        s.SetEvent(eventId);
        Play(s); // warm-up: JIT, first-size buffers

        s.NewBoard(16, 16, 0.18, 2);
        s.SetEvent(eventId); // the event instance is built here, at board start
        long before = AllocationProbe.Begin();
        Play(s);
        long allocated = AllocationProbe.End(before);
        Assert.Equal(0, allocated);
        Assert.Equal(eventId, s.ActiveEvent!.Id);
    }

    /// <summary>M6: the same hot paths on a radius-8 hex board (217 tiles, degree 6), plain and with each event.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("sandstorm")]
    [InlineData("fog")]
    [InlineData("flood")]
    [InlineData("eclipse")]
    [InlineData("gold_rush")]
    [InlineData("blood_moon")]
    [InlineData("aftershock")]
    [InlineData("mirage")]
    public void HexBoardPlay_WithEachEvent_AllocatesNothing(string? eventId)
    {
        static void Play(BoardSession s)
        {
            double t = 0;
            s.SetConsumable(0, "scan");
            s.Dig(s.Grid.CentreCell, t);
            var b = s.Board;
            for (int c = 0; c < b.Count; c++)
                if (!b.IsMine(c) && b.IsHidden(c)) { s.UseConsumable(0, c, s.NowMs + 1); break; }
            for (int pass = 0; pass < 2 && s.IsBoardActive; pass++)
            {
                for (int c = 0; c < b.Count && s.IsBoardActive; c++)
                {
                    s.SetCursor(c, s.NowMs);
                    s.Visibility(c);
                    if (b.IsMine(c)) { if (!b.IsFlagged(c) && b.IsHidden(c)) s.Flag(c, s.NowMs); }
                    else if (b.IsHidden(c)) s.Dig(c, s.NowMs);
                    else s.Chord(c, s.NowMs);
                    s.Tick(250);
                    s.ShownNumber(c);
                }
            }
            s.Tick(100_000);
        }

        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        s.NewHexBoard(8, 0.21, 2); // warm-up on the measured seed
        Equip(s, new[] { "hex_key", "corner_store", "pair_up", "defusers_calm", "dowsing_rod" });
        s.SetEvent(eventId);
        Play(s); // warm-up

        s.NewHexBoard(8, 0.21, 2);
        s.SetEvent(eventId);
        long before = AllocationProbe.Begin();
        Play(s);
        long allocated = AllocationProbe.End(before);
        Assert.Equal(0, allocated);
        Assert.Equal(eventId, s.ActiveEvent?.Id);
    }

    /// <summary>
    /// Items+: a full ten-slot loadout of the new items (copies, counters, behaviours, cash-out-free passives) plus
    /// Survey Map rows, every Tile Charm and every Tool on the hot path.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void BoardPlay_WithTheNewItemsMapsCharmsAndTools_AllocatesNothing(int loadout)
    {
        string[][] loadouts =
        {
            new[] { "mirror", "fossil", "twin_engines", "gamblers_coin", "safety_net",
                    "treasure_map", "snowball", "hot_potato", "calm_mind", "anchor" },
            new[] { "leader", "prospector", "odd_one", "long_shot", "clean_sweep", "full_house", "monochrome",
                    "steady_hand", "encore", "rolling_stone" },
        };
        string[] ids = loadouts[loadout];
        string[] tools = { "charm_gold", "charm_glass", "charm_echo", "charm_lucky", "charm_steel",
                           "metal_detector", "compass", "time_stop", "dynamite", "mulligan" };

        void Play(BoardSession s)
        {
            double t = 0;
            s.Dig(s.Grid.CentreCell, t);
            var b = s.Board;
            int k = 0;
            for (int pass = 0; pass < 2 && s.IsBoardActive; pass++)
            {
                for (int c = 0; c < b.Count && s.IsBoardActive; c++)
                {
                    if (c % 23 == 0 && k < tools.Length)
                    {
                        s.SetConsumable(k % 4, tools[k]); // a dev hook, not timed: the slot write is a plain store
                        s.UseConsumable(k % 4, c, s.NowMs + 1);
                        k++;
                    }
                    if (b.IsMine(c)) { if (b.IsHidden(c) && !b.IsFlagged(c)) s.Flag(c, s.NowMs + 1); }
                    else if (b.IsHidden(c)) s.Dig(c, s.NowMs + 1);
                    else s.Chord(c, s.NowMs + 1);
                    s.Tick(40);
                    s.Visibility(c);
                }
                s.Tick(100_000);
            }
        }

        BoardSession Make()
        {
            var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
            s.NewBoard(16, 16, 0.18, 2);
            Equip(s, ids);
            for (int n = 0; n < 9; n++) { s.SetConsumable(0, "map_" + n); s.UseConsumable(0, -1, 0); }
            return s;
        }

        Play(Make()); // warm-up on the measured seed
        var s = Make();
        long before = AllocationProbe.Begin();
        Play(s);
        long allocated = AllocationProbe.End(before);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void MineHitAndDeadClick_WithBehaviourItems_AllocateNothing()
    {
        static BoardSession Make()
        {
            var s = TestUtil.Session(
                ".*.",
                "...",
                "...");
            s.SetItem(0, "second_wind");
            s.SetItem(1, "glass_cannon");
            s.SetItem(2, "dowsing_rod");
            s.SetItem(3, "hourglass");
            return s;
        }

        static void Play(BoardSession s)
        {
            s.Dig(7, 0);   // cascade
            s.Dig(4, 1);   // dead click → combo break → Dowsing Rod hint
            s.Dig(6, 2);
            s.Dig(1, 3);   // mine hit, Second Wind keeps the combo, Glass Cannon costs 2 hearts
            s.Chord(4, 4); // chord through a defused mine
        }

        Play(Make()); // warm-up paths
        var s = Make();
        long before = AllocationProbe.Begin();
        Play(s);
        long allocated = AllocationProbe.End(before);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void GamblerKitDigs_WithTheGuessCheck_AllocateNothing()
    {
        // M7: the Gambler Kit runs LogicSolver.HasSafeDeduction before every dig (GAMELOGIC §12).
        static void Play(BoardSession s)
        {
            double t = 0;
            var b = s.Board;
            s.Dig(s.Grid.CentreCell, t);
            for (int c = 0; c < b.Count && s.IsBoardActive; c++)
            {
                if (b.IsMine(c)) { if (b.IsHidden(c) && !b.IsFlagged(c)) s.Flag(c, t += 5); }
                else if (b.IsHidden(c)) s.Dig(c, t += 5);
                s.Tick(5);
            }
        }
        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        s.StartRun(1, new ChainSweep.Core.Run.RunSetup("gambler_kit"));
        s.NewBoard(16, 16, 0.2, 2); // warm-up on the measured seed
        Play(s); // warm-up
        s.NewBoard(16, 16, 0.2, 2);
        long before = AllocationProbe.Begin();
        Play(s);
        Assert.Equal(0, AllocationProbe.End(before));
    }

    /// <summary>
    /// M8: digs, flags, chords, cascades across chunk borders, cache picks and ticks in the Endless Field allocate
    /// nothing once the chunks they touch exist (loading a new chunk is the only allocating step, ARCHITECTURE §11).
    /// </summary>
    [Fact]
    public void FieldPlay_AcrossChunkBorders_AllocatesNothing()
    {
        static BoardSession Make(ulong seed)
        {
            var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
            s.StartField(seed);
            Equip(s, FiveItems);
            s.Field.EnsureLoadedAround(new Core.Endless.ChunkCoord(1, 0), 5); // every chunk the measured play can reach
            var (x0, y0) = s.Field.Grid.StartTile;
            s.DigAt(x0, y0, 5); // the first command after loading sizes the session buffers to the slots
            return s;
        }

        static void Play(BoardSession s)
        {
            Tests.Endless.FieldBot.SweepEast(s, 0, 3 * 16 - 1);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 48; x++)
                {
                    s.ChordAt(x, y, s.NowMs + 1);
                    s.Tick(4);
                }
            s.Tick(100_000); // the combo runs out
        }

        Play(Make(3)); // warm-up on the measured seed
        var s = Make(3);
        int generated = s.Field.ChunksGenerated;
        long before = AllocationProbe.Begin();
        Play(s);
        long allocated = AllocationProbe.End(before);
        Assert.Equal(generated, s.Field.ChunksGenerated); // nothing new was generated while measuring
        Assert.Equal(0, allocated);
        Assert.True(s.IsBoardActive);
        Assert.True(s.FieldDistance >= 2 * 16);
    }
}
