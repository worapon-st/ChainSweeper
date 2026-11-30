using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Events;
using ChainSweep.Core.Run;
using ChainSweep.Core.Solver;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Events;

/// <summary>ARCHITECTURE §15 Events row: one event per board, cooldowns, fairness checks, each event's effect.</summary>
public sealed class EventTests
{
    private static Core.Content.ContentDb Db => TestUtil.Content;
    private const int Size = 16;
    private const double Density = 0.15;

    private static BoardSession Play(string? id, ulong seed, bool replaced = false, Core.Content.Tuning? tuning = null)
    {
        var s = new BoardSession(tuning ?? Tuning, Db);
        s.NewBoard(Size, Size, Density, seed);
        s.SetEvent(id, replaced);
        return s;
    }

    private static int Centre(BoardSession s) => s.Grid.CentreCell;

    private static int Distance(BoardSession s, int a, int b)
    {
        var (ax, ay) = s.Grid.Coords(a);
        var (bx, by) = s.Grid.Coords(b);
        return Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));
    }

    private static LogicSolver SolverFor(BoardSession s) =>
        new(s.Board.Count, s.Grid.MaxDegree, Tuning.Solver.MaxEnumerationCells, Tuning.Solver.MaxEnumerationNodes);

    // ---- Selection (§10.4, §10.5) --------------------------------------------------------------------

    [Theory]
    [InlineData(1, 0.0)]
    [InlineData(2, 0.25)]
    [InlineData(3, 0.40)]
    [InlineData(4, 0.50)]
    [InlineData(5, 0.60)]
    [InlineData(6, 0.70)]
    [InlineData(9, 1.00)]
    [InlineData(20, 1.00)]
    public void Chance_FollowsTheTable(int ante, double chance) =>
        Assert.Equal(chance, EventRules.Chance(Tuning.Events, ante), 9);

    [Fact]
    public void Roll_PicksByWeight_NeverBossOnly()
    {
        var counts = new Dictionary<string, int>();
        const int n = 20_000;
        for (ulong seed = 0; seed < n; seed++)
        {
            var ev = EventRules.Roll(Tuning.Events, Db.EventList, 9, RngStreams.Create(seed, RngStreams.Events, 9, 0));
            Assert.NotNull(ev);
            Assert.False(ev!.BossOnly);
            counts[ev.Id] = counts.GetValueOrDefault(ev.Id) + 1;
        }
        double total = 0;
        foreach (var e in Db.EventList) if (!e.BossOnly) total += e.Weight;
        foreach (var e in Db.EventList)
        {
            if (e.BossOnly) { Assert.False(counts.ContainsKey(e.Id)); continue; }
            Assert.InRange(counts[e.Id] / (double)n, e.Weight / total - 0.02, e.Weight / total + 0.02);
        }
    }

    [Fact]
    public void RunBoards_Ante1IsNormal_RollIsDeterministic()
    {
        for (ulong seed = 0; seed < 30; seed++)
        {
            var s = new BoardSession(Tuning, Db);
            s.StartRun(seed);
            Assert.Null(s.ActiveEvent); // §10.4: 0% at Ante 1
        }
        // From Ante 2 on, the same seed gives the same event.
        static string? EventAt(ulong seed)
        {
            var s = new BoardSession(Tuning, Db);
            s.StartRun(seed);
            for (int i = 0; i < 3; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
            Assert.Equal(2, s.Run.Ante);
            return s.ActiveEvent?.Id;
        }
        int withEvent = 0;
        for (ulong seed = 0; seed < 200; seed++)
        {
            Assert.Equal(EventAt(seed), EventAt(seed));
            if (EventAt(seed) is not null) withEvent++;
        }
        Assert.InRange(withEvent, 25, 75); // 25% of 200
    }

    [Fact]
    public void BossBoards_BringTheirEvent_WithTheTwist()
    {
        var seen = new HashSet<string>();
        for (ulong seed = 0; seed < 60; seed++)
        {
            var s = new BoardSession(Tuning, Db);
            s.StartRun(seed);
            for (int i = 0; i < 2; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
            var boss = s.Boss!;
            seen.Add(boss.Id);
            var ev = s.ActiveEvent;
            switch (boss.Id)
            {
                case "the_dune": Assert.Equal("sandstorm", ev!.Id); Assert.Equal(10_000, ev.CooldownMs); break;
                case "the_veil": Assert.Equal("fog", ev!.Id); Assert.Equal(1, ev.Radius); break;
                case "the_quake": Assert.Equal("aftershock", ev!.Id); break;
                case "the_liar": Assert.Equal("mirage", ev!.Id); break;
                case "the_hourglass": Assert.Null(ev); break;
                default: throw new Xunit.Sdk.XunitException("unexpected boss " + boss.Id);
            }
        }
        Assert.Equal(5, seen.Count); // The Hive is hex (M6)
        // The shipped events keep their own numbers (the twist is a copy).
        Assert.Equal(15_000, Db.Event("sandstorm").CooldownMs);
        Assert.Equal(2, Db.Event("fog").Radius);
    }

    [Fact]
    public void EventBossesOff_BossBoardsPlayNormal()
    {
        var s = new BoardSession(NoEventBosses, Db);
        s.StartRun(3);
        for (int i = 0; i < 2; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); }
        Assert.Equal("the_hourglass", s.Boss!.Id);
        Assert.Null(s.ActiveEvent);
    }

    // ---- One event per board (§10.1.1) ---------------------------------------------------------------

    [Fact]
    public void OneEventPerBoard_SettingAnotherReplacesIt()
    {
        var s = Play("fog", 1);
        Assert.NotNull(s.Visibility(0));
        s.SetEvent("sandstorm");
        Assert.Equal("sandstorm", s.ActiveEvent!.Id);
        Assert.Null(s.Visibility(0)); // Fog is gone, not stacked
        s.SetEvent(null);
        Assert.Null(s.ActiveEvent);
        s.NewBoard(Size, Size, Density, 2);
        Assert.Null(s.ActiveEvent); // a new board starts clean
    }

    [Fact]
    public void RerollWeather_SwapsForADifferentEvent_Replaced()
    {
        for (ulong seed = 0; seed < 20; seed++)
        {
            var s = Play("fog", seed);
            s.SetConsumable(0, "reroll_weather");
            var ev = s.UseConsumable(0, -1, 0);
            Assert.Equal(1, CountKind(ev, DomainEventKind.ConsumableUsed));
            var started = First(ev, DomainEventKind.EventStarted);
            Assert.True(started.Replaced);
            Assert.NotEqual("fog", s.ActiveEvent!.Id);
            Assert.False(s.ActiveEvent.BossOnly);
            Assert.Equal(started.Id, s.ActiveEvent.Id);
            Assert.True(s.EventSlot.Replaced);
            Assert.Null(s.Consumables[0]);
        }
    }

    [Fact]
    public void RerollWeather_Rejected_AfterFirstDig_OnNormal_OnBoss()
    {
        var s = Play("fog", 1);
        s.SetConsumable(0, "reroll_weather");
        s.Dig(Centre(s), 0);
        Assert.Equal(ConsumableResult.TooLate, First(s.UseConsumable(0, -1, 1), DomainEventKind.ConsumableRejected).ConsumableResult);
        Assert.NotNull(s.Consumables[0]);

        var normal = Play(null, 1);
        normal.SetConsumable(0, "reroll_weather");
        Assert.Equal(ConsumableResult.NoEvent, First(normal.UseConsumable(0, -1, 0), DomainEventKind.ConsumableRejected).ConsumableResult);

        var boss = new BoardSession(Tuning, Db);
        boss.NewBoard(Size, Size, Density, 1, kind: BoardKind.Boss);
        boss.SetEvent("aftershock");
        boss.SetConsumable(0, "reroll_weather");
        Assert.Equal(ConsumableResult.BossEvent, First(boss.UseConsumable(0, -1, 0), DomainEventKind.ConsumableRejected).ConsumableResult);
        Assert.Equal("aftershock", boss.ActiveEvent!.Id);
    }

    // ---- Cooldowns (§10.1.3, §10.1.5) ----------------------------------------------------------------

    [Fact]
    public void Sandstorm_CooldownStartsAtFirstDig_AndOnlyRunsOnGameTime()
    {
        var s = Play("sandstorm", 4);
        for (int i = 0; i < 60; i++) Assert.Equal(0, CountKind(s.Tick(1000), DomainEventKind.SandFilled));
        Assert.Equal(double.PositiveInfinity, s.EventNextDueMs);
        double t0 = s.NowMs;
        s.Dig(Centre(s), t0);
        Assert.Equal(t0 + 13_000, s.EventNextDueMs); // warning 2 s before the 15 s gust
        for (int i = 0; i < 100; i++) Assert.Empty(s.Tick(0).ToArray()); // paused: Tick(0)
        Assert.Equal(0, CountKind(s.Tick(12_999), DomainEventKind.EventWarning));
        var warn = First(s.Tick(1), DomainEventKind.EventWarning);
        Assert.Equal(2000, warn.DurationMs);
        Assert.Equal(0, CountKind(s.Tick(1999), DomainEventKind.SandFilled));
        var gust = s.Tick(1).ToArray();
        int sand = CountKind(gust, DomainEventKind.SandFilled);
        Assert.InRange(sand, 1, 8);
        Assert.Equal(sand, First(gust, DomainEventKind.EventTriggered).Number);
        Assert.Equal(t0 + 15_000 + 13_000, s.EventNextDueMs);
    }

    [Fact]
    public void ReplacedDebuff_FirstTriggerWaits1_5x()
    {
        var s = Play("sandstorm", 4, replaced: true);
        s.Dig(Centre(s), 0);
        Assert.Equal(22_500 - 2000, s.EventNextDueMs);
        Assert.Equal(0, CountKind(s.Tick(22_499), DomainEventKind.SandFilled));
        Assert.True(CountKind(s.Tick(1), DomainEventKind.SandFilled) > 0);
        Assert.Equal(22_500 + 15_000 - 2000, s.EventNextDueMs); // later gusts use the plain cooldown

        // Flood counts actions: 30 instead of 20 for the first rise.
        var f = Play("flood", 4, replaced: true);
        Assert.Equal(30, f.FloodActionsUntilRise);
        // A buff that arrives by replacement doesn't change (only debuffs start slow).
        var g = Play("gold_rush", 4, replaced: true);
        Assert.True(g.EventSlot.Replaced);
    }

    [Fact]
    public void TimedTriggers_SameResult_WhateverTheTickSize()
    {
        static ulong Run(double step)
        {
            var s = Play("sandstorm", 9);
            s.Dig(Centre(s), 0);
            while (s.NowMs + step < 70_000) s.Tick(step);
            s.AdvanceClock(70_000); // the same end time whatever the step (float sums differ)
            return s.StateHash();
        }
        Assert.Equal(Run(70_000), Run(16.6));
        Assert.Equal(Run(1000), Run(7.3));
    }

    // ---- Sandstorm -------------------------------------------------------------------------------------

    [Fact]
    public void Sandstorm_NeverBuriesTheCursorOrItsNeighbours()
    {
        for (ulong seed = 0; seed < 40; seed++)
        {
            var s = Play("sandstorm", seed);
            s.Dig(Centre(s), 0);
            var b = s.Board;
            int cursor = -1;
            for (int c = (int)(seed * 7 % (ulong)b.Count); c < b.Count; c++) if (b.IsRevealed(c)) { cursor = c; break; }
            if (cursor < 0) cursor = Centre(s);
            s.SetCursor(cursor, 1);
            var ev = s.Tick(15_000);
            foreach (var e in ev)
                if (e.Kind == DomainEventKind.SandFilled) Assert.True(Distance(s, cursor, e.Cell) > 1);
        }
    }

    private static (BoardSession s, int cell) AfterGust(string? item = null)
    {
        var s = Play("sandstorm", 5);
        if (item is not null) s.SetItem(0, item);
        s.Dig(Centre(s), 0);
        s.SetCursor(-1, 0);
        foreach (var e in s.Tick(15_000))
            if (e.Kind == DomainEventKind.SandFilled && s.Board.NumberAt(e.Cell) > 0) return (s, e.Cell);
        throw new Xunit.Sdk.XunitException("no numbered sand tile");
    }

    [Fact]
    public void SandRedig_IsAnAction_ScoringAsACascadeTile()
    {
        var (s, cell) = AfterGust();
        Assert.True((s.Board.FlagsAt(cell) & CellFlags.Sand) != 0);
        int combo = s.ComboCount;
        var ev = s.Dig(cell, s.NowMs);
        Assert.Equal(Core.Scoring.ActionKind.SandRedig, First(ev, DomainEventKind.ActionScored).Action);
        Assert.Equal(combo + 1, s.ComboCount);
        Assert.Equal(Tuning.Scoring.CascadeChipsBase + Tuning.Scoring.CascadeChipsPerNumber * s.Board.NumberAt(cell), s.LastLedger.Chips);
        Assert.Equal(0, (int)(s.Board.FlagsAt(cell) & CellFlags.Sand));
    }

    [Fact]
    public void SandSifter_RedigScoresAsADirectTile()
    {
        var (s, cell) = AfterGust("sand_sifter");
        s.Dig(cell, s.NowMs);
        Assert.Equal(Tuning.Scoring.DirectChipsBase + Tuning.Scoring.DirectChipsPerNumber * s.Board.NumberAt(cell), s.LastLedger.Chips);
    }

    // ---- Fog and Eclipse never change state (ARCHITECTURE §9) --------------------------------------------

    [Fact]
    public void Fog_ShowsOnlyTheRadius_AndChangesNothing()
    {
        var s = Play("fog", 2);
        s.Dig(Centre(s), 0);
        ulong h = s.StateHash();
        int version = s.Board.Version;
        int cursor = Centre(s);
        var mask = s.Visibility(cursor)!;
        for (int c = 0; c < s.Board.Count; c++)
        {
            bool near = Distance(s, cursor, c) <= 2;
            Assert.Equal(near, mask.ShowsNumber(c));
            Assert.Equal(!near, mask.IsFogged(c));
        }
        for (int c = 0; c < s.Board.Count; c++) s.Visibility(c);
        Assert.Equal(h, s.StateHash());
        Assert.Equal(version, s.Board.Version);
        Assert.True(Db.Event("fog").HidesBoardOnPause);
    }

    [Fact]
    public void FogLamp_RadiusPlusOne_AndMultDuringFog()
    {
        var s = Play("fog", 2);
        s.SetItem(0, "fog_lamp");
        var mask = s.Visibility(Centre(s))!;
        for (int c = 0; c < s.Board.Count; c++) Assert.Equal(Distance(s, Centre(s), c) <= 3, mask.ShowsNumber(c));
        s.Dig(Centre(s), 0);
        bool row = false;
        foreach (var e in s.LastLedger.Entries) if (e.Op.Source == "fog_lamp" && e.Op.Value == 1.5) row = true;
        Assert.True(row);

        var plain = Play(null, 2);
        plain.SetItem(0, "fog_lamp");
        plain.Dig(Centre(plain), 0);
        foreach (var e in plain.LastLedger.Entries) Assert.NotEqual("fog_lamp", e.Op.Source); // no Fog, no mult
    }

    [Fact]
    public void Eclipse_NumbersFadeAfter2_5s_HoverShowsThem_StateUnchanged()
    {
        var s = Play("eclipse", 2);
        s.Dig(Centre(s), 0);
        var b = s.Board;
        int open = -1;
        for (int c = 0; c < b.Count; c++) if (b.IsRevealed(c) && c != Centre(s)) { open = c; break; }
        Assert.True(s.Visibility(-1)!.ShowsNumber(open));
        s.Tick(2499);
        Assert.True(s.Visibility(-1)!.ShowsNumber(open));
        s.Tick(1);
        ulong h = s.StateHash();
        Assert.False(s.Visibility(-1)!.ShowsNumber(open));
        Assert.True(s.Visibility(open)!.ShowsNumber(open)); // hovering brings it back
        Assert.False(s.Visibility(open)!.IsFogged(open));
        Assert.Equal(h, s.StateHash());
    }

    // ---- Flood -------------------------------------------------------------------------------------------

    private static BoardSession FloodAfterRise(ulong seed)
    {
        var s = Play("flood", seed);
        double t = 0;
        s.Dig(Centre(s), t);
        var b = s.Board;
        // Score actions until the first rise (20 actions), staying off the bottom row.
        for (int c = 0; c < b.Count && s.FloodLevel == 0 && s.IsBoardActive; c++)
            if (b.IsHidden(c) && !b.IsMine(c)) s.Dig(c, t += 10);
        return s;
    }

    [Fact]
    public void Flood_RisesAfter20Actions_FloodedTilesCantBeDug()
    {
        var s = FloodAfterRise(3);
        Assert.Equal(1, s.FloodLevel);
        var b = s.Board;
        int w = TestUtil.Rect(s).Width, y = TestUtil.Rect(s).Height - 1;
        int blocked = -1;
        for (int x = 0; x < w; x++)
        {
            int c = y * w + x;
            if ((b.FlagsAt(c) & (CellFlags.Flooded | CellFlags.Revealed)) == CellFlags.Flooded) { blocked = c; break; }
        }
        Assert.True(blocked >= 0);
        int combo = s.ComboCount, version = b.Version;
        var ev = s.Dig(blocked, s.NowMs);
        Assert.Equal(1, CountKind(ev, DomainEventKind.DigBlocked));
        Assert.Equal(combo, s.ComboCount);
        Assert.True(b.IsHidden(blocked));
        Assert.Equal(version, b.Version);
        Assert.Equal(20, s.FloodActionsUntilRise);
    }

    /// <summary>The shipped content with events.json edited (e.g. a shorter Flood cooldown).</summary>
    private static Core.Content.ContentDb ContentWithEvents(string from, string to)
    {
        static string Read(string f) => System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "data", f));
        string events = Read("events.json");
        Assert.Contains(from, events);
        return Core.Content.ContentDb.Parse(Read("items.json"), Read("consumables.json"), Read("bosses.json"), events.Replace(from, to));
    }

    [Fact]
    public void Flood_SkipsARiseThatWouldDrownEveryHiddenSafeTile()
    {
        // Rise after every action. 3×3, mine in the bottom middle: the top-left 0 opens the top two rows, and the
        // only hidden safe tiles left are in the bottom row, so the rise there must be skipped.
        var content = ContentWithEvents("\"cooldownActions\": 20", "\"cooldownActions\": 1");
        var s = new BoardSession(Tuning, content);
        var (w, h, mines) = Parse(
            "...",
            "...",
            ".*.");
        s.NewBoardWithMines(w, h, mines);
        s.SetEvent("flood");
        var ev = s.Dig(0, 0);
        Assert.Equal(2, s.Board.SafeHiddenCount);
        Assert.Equal(1, CountKind(ev, DomainEventKind.EventSkipped));
        Assert.Equal(0, s.FloodLevel);
        // Both stay diggable: the board can be finished.
        s.Dig(6, 1);
        s.Dig(8, 2);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
    }

    [Fact]
    public void Flood_AlwaysLeavesADryHiddenSafeTile()
    {
        var content = ContentWithEvents("\"cooldownActions\": 20", "\"cooldownActions\": 1");
        for (ulong seed = 0; seed < 10; seed++)
        {
            var s = new BoardSession(Tuning, content);
            s.NewBoard(10, 10, 0.15, seed);
            s.SetEvent("flood");
            s.Dig(55, 0);
            double t = 0;
            var b = s.Board;
            for (int guard = 0; guard < 200 && s.IsBoardActive; guard++)
            {
                int pick = -1;
                for (int c = 0; c < b.Count; c++)
                    if (b.IsHidden(c) && !b.IsMine(c) && (b.FlagsAt(c) & CellFlags.Flooded) == 0) { pick = c; break; }
                Assert.True(pick >= 0, "no dry hidden safe tile left while the board is active");
                s.Dig(pick, t += 10);
            }
            Assert.Equal(BoardEndReason.FullClear, s.EndReason);
        }
    }

    // ---- Gold Rush and Blood Moon ------------------------------------------------------------------------

    [Fact]
    public void GoldRush_FiveVeins_PayTwoEach()
    {
        var s = Play("gold_rush", 6);
        int gold = s.Gold;
        var first = s.Dig(Centre(s), 0);
        Assert.Equal(5, First(first, DomainEventKind.EventTriggered).Number);
        var b = s.Board;
        var veins = new List<int>();
        for (int c = 0; c < b.Count; c++)
            if ((b.FlagsAt(c) & CellFlags.Gold) != 0) { veins.Add(c); Assert.False(b.IsMine(c)); Assert.True(b.IsHidden(c)); }
        Assert.Equal(5, veins.Count);
        int paid = 0;
        double t = 0;
        foreach (int v in veins)
        {
            if (!b.IsHidden(v)) continue; // opened by an earlier cascade (paid then)
            foreach (var e in s.Dig(v, t += 10)) if (e.Kind == DomainEventKind.GoldVeinDug) { paid++; Assert.Equal(2, e.Gold); }
        }
        foreach (int v in veins) Assert.Equal(0, (int)(b.FlagsAt(v) & CellFlags.Gold));
        Assert.Equal(gold + 2 * 5, s.Gold);
        Assert.True(paid >= 1);
    }

    [Fact]
    public void BloodMoon_WindowMinus1s_FinalMultX2Last()
    {
        var s = Play("blood_moon", 6);
        s.SetItem(0, "shovel");
        s.SetConsumable(0, "double_down");
        s.UseConsumable(0, -1, 0);
        Assert.Equal(Tuning.Combo.Tiers[0].WindowMs - 1000, s.ComboWindowMs);
        s.Dig(Centre(s), 0);
        var rows = s.LastLedger.Entries;
        var last = rows[rows.Length - 1];
        Assert.Equal("blood_moon", last.Op.Source);
        Assert.Equal(2, last.Op.Value);
        Assert.Equal("double_down", rows[rows.Length - 2].Op.Source);
        Assert.Equal(Math.Floor(s.LastLedger.Chips * s.LastLedger.Mult), s.LastLedger.Score.ToDouble());
    }

    // ---- Aftershock --------------------------------------------------------------------------------------

    [Fact]
    public void Aftershock_ShiftsAMine_KeepsTheBoardSolvable_NeverNearTheCursorOrOntoAFlag()
    {
        int shifts = 0;
        for (ulong seed = 0; seed < 25; seed++)
        {
            var s = Play("aftershock", seed);
            s.Dig(Centre(s), 0);
            var b = s.Board;
            // Flag one hidden mine: it must never move.
            int flagged = -1;
            for (int c = 0; c < b.Count; c++) if (b.IsMine(c) && b.IsHidden(c)) { flagged = c; s.Flag(c, 1); break; }
            int cursor = Centre(s);
            s.SetCursor(cursor, 1);
            var minesBefore = new bool[b.Count];
            for (int c = 0; c < b.Count; c++) minesBefore[c] = b.IsMine(c);
            var ev = s.Tick(30_000).ToArray();
            Assert.Equal(1, CountKind(ev, DomainEventKind.EventTriggered) + CountKind(ev, DomainEventKind.EventSkipped));
            Assert.True(b.IsMine(flagged));
            int moved = 0, arrived = -1;
            for (int c = 0; c < b.Count; c++)
            {
                if (minesBefore[c] != b.IsMine(c)) moved++;
                if (!minesBefore[c] && b.IsMine(c)) arrived = c;
            }
            if (CountKind(ev, DomainEventKind.EventTriggered) == 0) { Assert.Equal(0, moved); continue; }
            shifts++;
            Assert.Equal(2, moved);
            Assert.True(Distance(s, cursor, arrived) > 1);
            Assert.True(b.IsHidden(arrived));
            Assert.True(SolverFor(s).CanClearFromState(b));
            foreach (var e in ev)
            {
                if (e.Kind != DomainEventKind.NumberChanged) continue;
                Assert.True(b.IsRevealed(e.Cell));
                Assert.Equal(b.NumberAt(e.Cell), e.Number);
                Assert.Equal(1000, e.DurationMs);
            }
        }
        Assert.True(shifts > 10);
    }

    [Fact]
    public void Aftershock_SkipsWhenNoMoveIsAllowed()
    {
        // Every mine is flagged: nothing may move.
        var s = Session(
            "*..",
            "...",
            "..*");
        s.SetEvent("aftershock");
        s.Flag(0, 0);
        s.Flag(8, 0);
        s.Dig(4, 0);
        var ev = s.Tick(30_000);
        Assert.Equal(1, CountKind(ev, DomainEventKind.EventSkipped));
        Assert.True(s.Board.IsMine(0) && s.Board.IsMine(8));
    }

    [Fact]
    public void Solver_FromState_TrustsOnlyWhatIsShown()
    {
        var s = Session(
            "*..",
            "...",
            "...");
        s.Dig(8, 0); // the corner 0 opens everything but the mine
        Assert.True(SolverFor(s).CanClearFromState(s.Board));
        // 2×2 with one mine and only (1,1) open: its 1 can't tell the other three apart.
        var m = Session(
            "*.",
            "..");
        m.Board.RevealSafe(3);
        Assert.False(SolverFor(m).CanClearFromState(m.Board));
        // ".*.." with the right end dug: the 0 opens (2,0) = 1, which says (1,0) is the mine and (0,0) is safe.
        var line = Session(".*..");
        line.Dig(3, 0);
        Assert.True(SolverFor(line).CanClearFromState(line.Board));
        // Mirage: with that 1 treated as unknown, (0,0) vs (1,0) is a guess.
        var unknown = new bool[4];
        unknown[2] = true;
        Assert.False(SolverFor(line).CanClearFromState(line.Board, unknown));
        // Defused mines count as known: dig the mine, and (0,0) follows from the mine count.
        line.Dig(1, 1);
        Assert.True(SolverFor(line).CanClearFromState(line.Board, unknown));
    }

    // ---- Mirage ------------------------------------------------------------------------------------------

    [Fact]
    public void Mirage_ThreeNumbersLieByOne_RulesUseTheTruth_StaysSolvable()
    {
        int boards = 0;
        for (ulong seed = 0; seed < 15; seed++)
        {
            var s = Play("mirage", seed);
            double t = 0;
            var b = s.Board;
            var liars = new List<int>();
            for (int c = -1; c < b.Count && s.IsBoardActive && liars.Count < 3; c++)
            {
                if (c >= 0 && (!b.IsHidden(c) || b.IsMine(c))) continue;
                foreach (var e in s.Dig(c < 0 ? Centre(s) : c, t += 10))
                    if (e.Kind == DomainEventKind.MirageNumber)
                    {
                        liars.Add(e.Cell);
                        Assert.Equal(1, Math.Abs(e.Number - b.NumberAt(e.Cell)));
                        Assert.Equal(e.Number, s.ShownNumber(e.Cell));
                        Assert.True(e.Number >= 1);
                    }
            }
            Assert.True(liars.Count <= 3);
            if (liars.Count == 0) continue;
            boards++;
            foreach (int c in liars) Assert.True(s.IsMirageLiar(c));
            var unknown = new bool[b.Count];
            foreach (int c in liars) unknown[c] = true;
            Assert.True(SolverFor(s).CanClearFromState(b, unknown));
            // Non-liars show the truth.
            for (int c = 0; c < b.Count; c++) if (!unknown[c] && b.IsRevealed(c)) Assert.True(b.NumberAt(c) == s.ShownNumber(c), "cell " + c + " liar=" + s.IsMirageLiar(c) + " liars=" + string.Join(",", liars));
        }
        Assert.True(boards >= 5);
    }

    // ---- Save / replay with events -----------------------------------------------------------------------

    [Theory]
    [InlineData("sandstorm")]
    [InlineData("fog")]
    [InlineData("flood")]
    [InlineData("eclipse")]
    [InlineData("gold_rush")]
    [InlineData("blood_moon")]
    [InlineData("aftershock")]
    [InlineData("mirage")]
    public void MidBoardSave_WithEachEvent_ReplaysToTheSameHash(string id)
    {
        var s = new BoardSession(Tuning, Db);
        s.StartRun(41);
        for (int i = 0; i < 1; i++) { WinTrivialBoard(s); s.CashOut(); s.StartNextBoard(); } // Big Field (Re-roll Weather can't swap a boss event)
        s.SetEvent(id, replaced: id == "sandstorm");
        if (id == "fog")
        {
            // Re-roll Weather is a logged command: the replay swaps the event the same way.
            s.SetConsumable(0, "reroll_weather");
            s.UseConsumable(0, -1, s.NowMs);
            Assert.NotEqual("fog", s.ActiveEvent!.Id);
        }
        double t = s.NowMs;
        s.Dig(Centre(s), t);
        var b = s.Board;
        int done = 0;
        for (int c = 0; c < b.Count && s.IsBoardActive && done < 8 && b.SafeHiddenCount > 12; c++)
        {
            s.SetCursor((c * 7) % b.Count, s.NowMs + 0.5);
            for (int k = 0; k < 250; k++) s.Tick(16.6); // ~4 s per step: gusts and shifts happen before the save
            t = s.NowMs + 1;
            if (b.IsHidden(c) && !b.IsMine(c)) { s.Dig(c, t); done++; }
            else if ((b.FlagsAt(c) & CellFlags.Sand) != 0) { s.Dig(c, t); done++; }
        }
        Assert.True(s.IsBoardActive, s.EndReason + " done=" + done + " hidden=" + b.SafeHiddenCount + " size=" + s.BoardSize);
        var json = Core.Run.Save.SaveCodec.ToJson(s.CreateSave());
        var loaded = new BoardSession(Tuning, Db);
        loaded.LoadSave(Core.Run.Save.SaveCodec.FromJson(json));
        Assert.Equal(s.ActiveEvent!.Id, loaded.ActiveEvent!.Id);
        Assert.Equal(s.StateHash(), loaded.StateHash());
        // And both keep going identically.
        s.Tick(31_000);
        loaded.Tick(31_000);
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }
}
