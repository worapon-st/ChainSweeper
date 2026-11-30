using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Scoring;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Board;

/// <summary>GAMELOGIC §4.1 hex boards: numbers 0–6, cascade, chord, Full Clear and Scan through the same Core paths as rect.</summary>
public sealed class HexBoardTests
{
    [Fact]
    public void Numbers_Count6Neighbours_UpTo6()
    {
        // Radius 1: the six ring cells are mines, so the centre shows 6.
        var s = HexSession(1, (1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1));
        Assert.Equal(GridShape.Hex, s.BoardShape);
        Assert.Equal(1, s.BoardSize);
        Assert.Equal(6, s.Board.NumberAt(s.Grid.CentreCell));
        s.Dig(s.Grid.CentreCell, 1);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason); // the only safe tile
    }

    [Fact]
    public void Dig_CascadesFromAZero_ToAFullClear()
    {
        var s = HexSession(2, (2, -2));
        var events = ToList(s.Dig(s.Grid.CentreCell, 1));
        Assert.Equal(0, s.Board.NumberAt(s.Grid.CentreCell));
        Assert.Equal(1, s.Board.NumberAt(Hx(s, 1, -1)));
        Assert.Equal(1, s.Board.NumberAt(Hx(s, 2, -1)));
        Assert.Equal(1, s.Board.NumberAt(Hx(s, 1, -2)));
        Assert.Equal(0, s.Board.NumberAt(Hx(s, -2, 2)));
        int revealed = 0;
        foreach (var e in events) if (e.Kind == DomainEventKind.CellRevealed) revealed++;
        Assert.Equal(18, revealed);                       // every safe hex: 19 − 1 mine
        Assert.Equal(0, s.Board.SafeHiddenCount);
        Assert.Equal(BoardEndReason.FullClear, s.EndReason);
        Assert.True(s.Board.IsHidden(Hx(s, 2, -2)));
        // Cascade rings grow by one hex per step from the dug tile.
        foreach (var e in events)
            if (e.Kind == DomainEventKind.CellRevealed) Assert.Equal(s.Grid.Distance(s.Grid.CentreCell, e.Cell), e.Ring);
    }

    [Fact]
    public void Chord_OnASatisfiedNumber_OpensItsOtherFiveNeighbours()
    {
        var s = HexSession(2, (1, -1));
        int centre = s.Grid.CentreCell;
        s.Dig(centre, 1);
        Assert.Equal(1, s.Board.NumberAt(centre));
        Assert.Equal(1, CountRevealed(s));                // a number: no cascade
        s.Flag(Hx(s, 1, -1), 2);
        var ev = s.Dig(centre, 3);                         // LMB on a satisfied number chords
        var scored = First(ev, DomainEventKind.ActionScored);
        Assert.Equal(ActionKind.Chord, scored.Action);
        foreach (int n in s.Grid.Neighbours(centre))
            if (n != Hx(s, 1, -1)) Assert.True(s.Board.IsRevealed(n));
        // The 0s among them cascade round the rim, but the corner (2, −2) only touches numbers, so it stays hidden.
        Assert.True(s.Board.IsHidden(Hx(s, 2, -2)));
        Assert.Equal(1, s.Board.SafeHiddenCount);
        Assert.Equal(2, s.ComboCount);
        Assert.Contains(s.LastLedger.Entries.ToArray(), e => e.Op.Source == Ledger.SourceChordBonus);
    }

    [Fact]
    public void WrongFlagChord_DetonatesOnHex()
    {
        var s = HexSession(2, (1, -1), (-2, 2));
        int centre = s.Grid.CentreCell;
        s.Dig(centre, 1);
        s.Flag(Hx(s, -1, 1), 2);                           // wrong: the mine is at (1, −1)
        int hearts = s.Hearts;
        var ev = s.Chord(centre, 3);
        Assert.Equal(1, CountKind(ev, DomainEventKind.MineHit));
        Assert.Equal(hearts - 1, s.Hearts);
        Assert.True(s.Board.IsDefused(Hx(s, 1, -1)));
    }

    [Fact]
    public void Scan_RevealsTheRadius1Hex()
    {
        // Radius 3 with mines on the whole ring 2: the centre's radius-1 hex (7 tiles) is safe and numbered at its rim.
        var ring2 = new System.Collections.Generic.List<(int, int)>();
        var g = new HexGrid(3);
        for (int c = 0; c < g.Count; c++) if (g.Ring(c) == 2) ring2.Add(g.Coords(c));
        Assert.Equal(12, ring2.Count);
        var s = HexSession(3, ring2.ToArray());
        s.SetConsumable(0, "scan");
        var ev = s.UseConsumable(0, s.Grid.CentreCell, 1);
        Assert.Equal(1, CountKind(ev, DomainEventKind.ConsumableUsed));
        var scored = First(ev, DomainEventKind.ActionScored);
        Assert.Equal(ActionKind.Scan, scored.Action);
        Assert.Equal(7, CountRevealed(s));
        Assert.Equal(1, s.ComboCount);
    }

    [Fact]
    public void HexKey_Adds25Chips_OnlyOnHexBoards()
    {
        var hex = HexSession(2, (2, -2));
        hex.SetItem(0, "hex_key");
        hex.Dig(hex.Grid.CentreCell, 1);
        Assert.Contains(hex.LastLedger.Entries.ToArray(), e => e.Op.Source == "hex_key" && e.Op.Value == 25);

        var rect = Session(
            "...",
            "...",
            "..*");
        rect.SetItem(0, "hex_key");
        rect.Dig(0, 1);
        Assert.DoesNotContain(rect.LastLedger.Entries.ToArray(), e => e.Op.Source == "hex_key");
    }

    [Fact]
    public void CornerStore_UsesTheHexRimAsTheEdge()
    {
        var s = HexSession(2, (0, 0));
        s.SetItem(0, "corner_store");
        s.Dig(Hx(s, 1, 0), 1);                             // ring 1: a number next to the centre mine, not the edge
        Assert.DoesNotContain(s.LastLedger.Entries.ToArray(), e => e.Op.Source == "corner_store");
        s.Dig(Hx(s, 2, -2), 2);                            // a rim corner
        Assert.Contains(s.LastLedger.Entries.ToArray(), e => e.Op.Source == "corner_store");
    }

    [Fact]
    public void LuckySeven_NeverAppliesOnHex()
    {
        var s = HexSession(1, (1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1));
        s.SetItem(0, "lucky_seven");
        s.Dig(s.Grid.CentreCell, 1);
        Assert.DoesNotContain(s.LastLedger.Entries.ToArray(), e => e.Op.Source == "lucky_seven");
    }

    private static int CountRevealed(BoardSession s)
    {
        int n = 0;
        for (int c = 0; c < s.Board.Count; c++) if (s.Board.IsRevealed(c)) n++;
        return n;
    }
}
