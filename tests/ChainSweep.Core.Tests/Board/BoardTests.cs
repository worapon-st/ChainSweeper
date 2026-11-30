using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Scoring;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Board;

public sealed class BoardTests
{
    [Fact]
    public void Numbers_CountNeighbourMines()
    {
        var (w, h, mines) = Parse(
            "*..",
            "...",
            "..*");
        var b = BoardState.FromMines(new RectGrid(w, h), mines);
        Assert.Equal(2, b.NumberAt(4));     // centre
        Assert.Equal(1, b.NumberAt(1));
        Assert.Equal(0, b.NumberAt(2));
        Assert.Equal(7, b.SafeHiddenCount);
        Assert.Equal(2, b.MinesTotal);
    }

    [Fact]
    public void DigZero_CascadesWithRingsAndFullClears()
    {
        var s = Session(
            ".....",
            ".....",
            ".....",
            ".....",
            "....*");
        var ev = ToList(s.Dig(Cell(s, 0, 0), 0));

        var reveals = ev.FindAll(e => e.Kind == DomainEventKind.CellRevealed);
        Assert.Equal(24, reveals.Count);
        Assert.Equal((Cell(s, 0, 0), 0, false), (reveals[0].Cell, reveals[0].Ring, reveals[0].IsCascade));
        var ring = new Dictionary<int, int>();
        foreach (var r in reveals) ring[r.Cell] = r.Ring;
        Assert.Equal(2, ring[Cell(s, 2, 2)]);
        Assert.Equal(4, ring[Cell(s, 4, 3)]);
        for (int i = 1; i < reveals.Count; i++)
        {
            Assert.True(reveals[i].IsCascade);
            Assert.True(reveals[i].Ring >= reveals[i - 1].Ring); // BFS order: rings never go back
        }

        int scored = ev.FindIndex(e => e.Kind == DomainEventKind.ActionScored);
        int clear = ev.FindIndex(e => e.Kind == DomainEventKind.FullClear);
        int ended = ev.FindIndex(e => e.Kind == DomainEventKind.BoardEnded);
        Assert.True(scored >= 0 && scored < clear && clear < ended); // GAMELOGIC §15: Full Clear after scoring
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
        Assert.False(s.IsBoardActive);
        Assert.Equal(0, s.Dig(Cell(s, 4, 4), 1).Length); // ended board ignores input

        // 1 direct (number 0) + 20 cascade 0s + 3 cascade 1s; combo 1 → mult 1.5.
        double chips = 10 + 20 * 3 + 3 * 4;
        Assert.Equal(chips, s.LastLedger.Chips);
        Assert.Equal(System.Math.Floor(chips * 1.5), s.BoardScore.ToDouble());
    }

    [Fact]
    public void Cascade_DoesNotOpenFlaggedTiles()
    {
        var s = Session(
            ".....",
            ".....",
            ".....",
            ".....",
            "....*");
        s.Flag(Cell(s, 2, 2), 0);
        var ev = s.Dig(Cell(s, 0, 0), 0);
        Assert.Equal(0, CountKind(ev, DomainEventKind.FullClear));
        Assert.True(s.Board.IsHidden(Cell(s, 2, 2)));
        Assert.Equal(1, s.Board.SafeHiddenCount);
        Assert.True(s.IsBoardActive);
    }

    [Fact]
    public void DigNumber_RevealsOnlyThatTile()
    {
        var s = Session(
            "*..",
            "...",
            "...");
        var ev = s.Dig(Cell(s, 1, 1), 0);
        Assert.Equal(1, CountKind(ev, DomainEventKind.CellRevealed));
        Assert.Equal(1, First(ev, DomainEventKind.CellRevealed).Number);
        Assert.Equal(1, s.ComboCount);
    }

    private static readonly string[] ChordLayout =
    {
        ".*.",
        "...",
        "...",
    };

    [Fact]
    public void Chord_OpensNeighboursAsOneAction()
    {
        var s = Session(ChordLayout);
        s.Dig(Cell(s, 1, 2), 0);   // 0 → opens rows 1–2
        s.Flag(Cell(s, 1, 0), 10);
        var ev = s.Chord(Cell(s, 1, 1), 20);

        Assert.Equal(2, CountKind(ev, DomainEventKind.CellRevealed));
        var scored = First(ev, DomainEventKind.ActionScored);
        Assert.Equal(ActionKind.Chord, scored.Action);
        Assert.Equal(2, scored.Combo);
        Assert.Equal(Ledger.SourceChordBonus, s.LastLedger[1].Op.Source);
        // Two direct 1s: 2 × 15 + chord 20 = 50 chips; combo 2 → mult 2.
        Assert.Equal(100.0, scored.Score.ToDouble());
        Assert.Equal(1, CountKind(ev, DomainEventKind.FullClear));
    }

    [Fact]
    public void LeftClickOnSatisfiedNumber_Chords()
    {
        var s = Session(ChordLayout);
        s.Dig(Cell(s, 1, 2), 0);
        s.Flag(Cell(s, 1, 0), 10);
        var ev = s.Dig(Cell(s, 1, 1), 20);
        Assert.Equal(ActionKind.Chord, First(ev, DomainEventKind.ActionScored).Action);
    }

    [Fact]
    public void Chord_WithWrongFlag_DetonatesButStillScoresSafeTiles()
    {
        var s = Session(ChordLayout);
        s.Dig(Cell(s, 1, 2), 0);
        s.Flag(Cell(s, 0, 0), 10);   // wrong flag: (0,0) is safe
        var ev = ToList(s.Chord(Cell(s, 1, 1), 20));

        Assert.Equal(Cell(s, 1, 0), ev.Find(e => e.Kind == DomainEventKind.MineHit).Cell);
        Assert.Equal(2, s.Hearts);
        Assert.Equal(ComboBreakReason.MineHit, ev.Find(e => e.Kind == DomainEventKind.ComboBroken).BreakReason);
        Assert.Equal(Cell(s, 2, 0), ev.Find(e => e.Kind == DomainEventKind.CellRevealed).Cell);
        // tuning.chord.wrongFlagBreaksComboBeforeScoring = true → the safe tile scores at combo 1.
        Assert.Equal(1, ev.Find(e => e.Kind == DomainEventKind.ActionScored).Combo);
        Assert.True(s.Board.IsDefused(Cell(s, 1, 0)));
        Assert.True(s.Board.IsFlagged(Cell(s, 0, 0)));
        Assert.True(s.IsBoardActive);
    }

    [Fact]
    public void DigMine_DefusesAndCountsAsKnownForChording()
    {
        var s = Session(ChordLayout);
        s.Dig(Cell(s, 1, 2), 0);
        var ev = s.Dig(Cell(s, 1, 0), 10);
        Assert.Equal(1, CountKind(ev, DomainEventKind.MineHit));
        Assert.Equal(2, First(ev, DomainEventKind.HeartsChanged).Hearts);
        Assert.Equal(ComboBreakReason.MineHit, First(ev, DomainEventKind.ComboBroken).BreakReason);
        Assert.Equal(0, CountKind(ev, DomainEventKind.ActionScored));
        Assert.True(s.Board.IsDefused(Cell(s, 1, 0)));
        Assert.Equal(0, s.Dig(Cell(s, 1, 0), 11).Length); // digging a defused mine again does nothing

        var chord = s.Chord(Cell(s, 1, 1), 20);
        Assert.Equal(2, CountKind(chord, DomainEventKind.CellRevealed));
        Assert.Equal(1, First(chord, DomainEventKind.ActionScored).Combo);
    }

    [Fact]
    public void LosingLastHeart_EndsBoard_HeartsCarryAcrossBoards()
    {
        var s = Session(
            "*.*.*",
            ".....",
            ".....");
        s.Dig(Cell(s, 2, 2), 0);
        s.Dig(Cell(s, 0, 0), 1);
        s.Dig(Cell(s, 2, 0), 2);
        Assert.Equal(1, s.Hearts);
        var ev = s.Dig(Cell(s, 4, 0), 3);
        Assert.Equal(BoardEndReason.OutOfHearts, First(ev, DomainEventKind.BoardEnded).EndReason);
        Assert.False(s.IsBoardActive);
        Assert.Equal(0, s.Dig(Cell(s, 1, 0), 4).Length);

        s.NewBoard(9, 9, 0.12, 1);
        Assert.Equal(0, s.Hearts);
        s.ResetRun();
        Assert.Equal(TestUtil.Tuning.Hearts.StartingHearts, s.Hearts);
    }

    [Fact]
    public void FlagToggles_AndProtectsFromDig()
    {
        var s = Session(ChordLayout);
        int c = Cell(s, 0, 0);
        Assert.Equal(DomainEventKind.CellFlagged, s.Flag(c, 0)[0].Kind);
        Assert.Equal(1, s.Board.FlagCount);
        Assert.Equal(0, s.Dig(c, 1).Length);
        Assert.True(s.Board.IsHidden(c));
        Assert.Equal(DomainEventKind.CellUnflagged, s.Flag(c, 2)[0].Kind);
        Assert.Equal(0, s.Board.FlagCount);
    }

    [Fact]
    public void FirstDig_GeneratesSafeZeroStart()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
            s.NewBoard(9, 9, 0.12, seed);
            int start = Cell(s, (int)(seed % 9), (int)(seed * 7 % 9));
            var ev = s.Dig(start, 0);
            var gen = First(ev, DomainEventKind.BoardGenerated);
            Assert.Equal(10, gen.MineCount); // round(81 × 0.12)
            Assert.Equal(0, s.Board.NumberAt(start));
            Assert.False(s.Board.IsMine(start));
            foreach (int n in s.Grid.Neighbours(start)) Assert.False(s.Board.IsMine(n));
            Assert.True(CountKind(ev, DomainEventKind.CellRevealed) > 1);
            Assert.Equal(1, s.ComboCount); // GAMELOGIC §4.2: the first dig scores and starts the combo at 1
        }
    }

    [Fact]
    public void Generation_IsDeterministicPerSeed()
    {
        static bool[] Layout(ulong seed, int boardIndex)
        {
            var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
            s.NewBoard(16, 16, 0.2, seed, ante: 1, boardIndex: boardIndex);
            s.Dig(Cell(s, 8, 8), 0);
            var m = new bool[s.Board.Count];
            for (int i = 0; i < m.Length; i++) m[i] = s.Board.IsMine(i);
            return m;
        }
        Assert.Equal(Layout(123, 0), Layout(123, 0));
        Assert.NotEqual(Layout(123, 0), Layout(123, 1));
        Assert.NotEqual(Layout(123, 0), Layout(124, 0));
    }
}
