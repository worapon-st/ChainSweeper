using System;
using System.IO;
using ChainSweep.Core.Commands;
using ChainSweep.Core.Consumables;
using ChainSweep.Core.Content;
using ChainSweep.Core.Scoring;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Consumables;

/// <summary>GAMELOGIC §8.4: Scan, Freeze, Double Down.</summary>
public sealed class ConsumableTests
{
    private static readonly string[] Strip =
    {
        "*.*.*.*",
        "*******",
    };

    [Fact]
    public void Freeze_StopsTheComboTimerFor8s()
    {
        var s = Session(Strip);
        s.SetConsumable(0, "freeze");
        s.Dig(Cell(s, 1, 0), 0);
        double window = s.ComboRemainingMs;
        var ev = s.UseConsumable(0, -1, 1000);
        Assert.Equal("freeze", First(ev, DomainEventKind.ConsumableUsed).Id);
        Assert.Null(s.Consumables[0]);
        Assert.Equal(window - 1000, s.ComboRemainingMs);
        s.Tick(1000 + 8000);                       // all frozen
        Assert.Equal(window - 1000, s.ComboRemainingMs);
        Assert.Equal(0, s.FreezeRemainingMs);
        s.Tick(window - 1000 - 1);
        Assert.Equal(1, s.ComboCount);
        s.Tick(2);
        Assert.Equal(0, s.ComboCount);              // timer runs again
    }

    [Fact]
    public void Freeze_StacksAndClearsOnANewBoard()
    {
        var s = Session(Strip);
        s.SetConsumable(0, "freeze");
        s.SetConsumable(1, "freeze");
        s.UseConsumable(0, -1, 0);
        s.UseConsumable(1, -1, 0);
        Assert.Equal(16000, s.FreezeRemainingMs);
        s.NewBoardWithMines(7, 2, Parse(Strip).mines);
        Assert.Equal(0, s.FreezeRemainingMs);
    }

    [Fact]
    public void DoubleDown_DoublesTheNextActionOnly()
    {
        var plain = Session(Strip);
        plain.Dig(Cell(plain, 1, 0), 0);
        double chips = plain.LastLedger.Chips, mult = plain.LastLedger.Mult;

        var s = Session(Strip);
        s.SetConsumable(1, "double_down");
        s.UseConsumable(1, -1, 0);
        Assert.NotNull(s.PendingMult);
        s.Dig(Cell(s, 1, 0), 0);
        var l = s.LastLedger;
        var last = l.Entries[l.Count - 1];
        Assert.Equal((OpKind.MulMult, 2.0, "double_down"), (last.Op.Kind, last.Op.Value, last.Op.Source));
        Assert.Equal(mult * 2, l.Mult);
        Assert.Equal(Math.Floor(chips * mult * 2), l.Score.ToDouble());
        Assert.Null(s.PendingMult);
        s.Dig(Cell(s, 3, 0), 10);
        Assert.NotEqual("double_down", s.LastLedger.Entries[s.LastLedger.Count - 1].Op.Source);
    }

    [Fact]
    public void DoubleDown_RejectedWhileOneIsPending()
    {
        var s = Session(Strip);
        s.SetConsumable(0, "double_down");
        s.SetConsumable(1, "double_down");
        s.UseConsumable(0, -1, 0);
        var ev = s.UseConsumable(1, -1, 0);
        Assert.Equal(ConsumableResult.AlreadyActive, First(ev, DomainEventKind.ConsumableRejected).ConsumableResult);
        Assert.NotNull(s.Consumables[1]);
    }

    [Fact]
    public void Scan_BeforeTheFirstDig_StartsTheBoardAndScoresOneAction()
    {
        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        s.NewBoard(9, 9, 0.15, 3);
        s.SetConsumable(0, "scan");
        int target = 4 * 9 + 4;
        var ev = s.UseConsumable(0, target, 0);
        Assert.True(s.Board.IsGenerated);
        Assert.True(s.Board.IsRevealed(target));
        foreach (int n in s.Grid.Neighbours(target)) Assert.True(s.Board.IsRevealed(n));
        var scored = First(ev, DomainEventKind.ActionScored);
        Assert.Equal(ActionKind.Scan, scored.Action);
        Assert.Equal(1, s.ComboCount);
        Assert.Equal(9, CountDirect(ev));
        Assert.Null(s.Consumables[0]);
    }

    private static int CountDirect(ReadOnlySpan<DomainEvent> ev)
    {
        int n = 0;
        foreach (var e in ev) if (e.Kind == DomainEventKind.CellRevealed && !e.IsCascade) n++;
        return n;
    }

    [Fact]
    public void Scan_RevealsOnlySafeTiles_MinesStayHidden()
    {
        var s = Session(
            "*.*",
            "...",
            "***",
            "...");
        s.SetConsumable(0, "scan");
        var ev = s.UseConsumable(0, Cell(s, 1, 1), 0);
        Assert.Equal(4, CountDirect(ev)); // (1,0) (0,1) (1,1) (2,1)
        Assert.Equal(0, CountKind(ev, DomainEventKind.MineHit));
        Assert.True(s.Board.IsHidden(Cell(s, 0, 0)));
        Assert.Equal(TestUtil.Tuning.Hearts.StartingHearts, s.Hearts);
        Assert.Equal(0, s.Board.FlagCount);
    }

    [Fact]
    public void Scan_CanFlagTheMinesBehindATuningFlag()
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "tuning.json"))
            .Replace("\"scanFlagsMines\": false", "\"scanFlagsMines\": true");
        var s = new BoardSession(Core.Content.Tuning.Parse(json), TestUtil.Content);
        var (w, h, mines) = Parse("*.*", "...", "***", "...");
        s.NewBoardWithMines(w, h, mines);
        s.SetConsumable(0, "scan");
        s.UseConsumable(0, 4, 0);
        Assert.Equal(5, s.Board.FlagCount);
        Assert.Equal(5, s.Board.CorrectFlagCount);
    }

    [Fact]
    public void Scan_WithNothingToReveal_IsNotSpent()
    {
        var s = Session(Strip);
        s.SetConsumable(0, "scan");
        var ev = s.UseConsumable(0, Cell(s, 3, 1), 0); // (3,1) is a mine; its only safe neighbour is (3,0)
        Assert.Equal(1, CountKind(ev, DomainEventKind.ConsumableUsed));
        s.SetConsumable(0, "scan");
        ev = s.UseConsumable(0, Cell(s, 3, 1), 10);
        Assert.Equal(ConsumableResult.NothingToReveal, First(ev, DomainEventKind.ConsumableRejected).ConsumableResult);
        ev = s.UseConsumable(0, -1, 10);
        Assert.Equal(ConsumableResult.NoTarget, First(ev, DomainEventKind.ConsumableRejected).ConsumableResult);
        Assert.NotNull(s.Consumables[0]);
    }

    [Fact]
    public void EmptySlotAndFinishedBoard_AreRejected()
    {
        var s = Session("*.");
        Assert.Equal(ConsumableResult.EmptySlot, First(s.UseConsumable(0, -1, 0), DomainEventKind.ConsumableRejected).ConsumableResult);
        s.Dig(1, 0); // full clear
        s.SetConsumable(0, "freeze");
        Assert.Equal(ConsumableResult.BoardNotActive, First(s.UseConsumable(0, -1, 1), DomainEventKind.ConsumableRejected).ConsumableResult);
    }

    [Fact]
    public void Command_UseConsumable_RoutesThroughExecute()
    {
        var s = Session(Strip);
        s.SetConsumable(1, "scan");
        var ev = s.Execute(Command.UseConsumable(1, Cell(s, 1, 0), 0));
        Assert.Equal(1, First(ev, DomainEventKind.ConsumableUsed).Slot);
        Assert.True(s.Board.IsRevealed(Cell(s, 1, 0)));
    }

    [Fact]
    public void ShippedConsumables_HaveTheirGamelogicNumbers()
    {
        var c = Core.Content.ContentDb.LoadDefault();
        Assert.Equal((ConsumableEffect.Scan, 1, 3), (c.Consumable("scan").Effect, c.Consumable("scan").Radius, c.Consumable("scan").Price));
        Assert.Equal((8000.0, 3), (c.Consumable("freeze").DurationMs, c.Consumable("freeze").Price));
        Assert.Equal((2.0, 4), (c.Consumable("double_down").Mult, c.Consumable("double_down").Price));
    }
}
