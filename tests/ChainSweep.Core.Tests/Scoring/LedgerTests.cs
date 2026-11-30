using ChainSweep.Core.Scoring;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Scoring;

/// <summary>
/// The Tab breakdown must read as a running total (ARTSTYLE §11 "information is honest"): every row applies its
/// op to the previous row's chips/mult. Regression: chip rows used to show mult 0 and the combo row jumped to
/// 1 + 0.5 × combo while claiming only +0.5 × combo.
/// </summary>
public sealed class LedgerTests
{
    private static readonly string[] ChordLayout =
    {
        "...",
        "...",
        ".*.",
        "...",
        "...",
    };

    private static void AssertRowsChain(Ledger ledger)
    {
        double chips = 0, mult = Tuning.Scoring.MultBase;
        foreach (var e in ledger.Entries)
        {
            switch (e.Op.Kind)
            {
                case OpKind.AddChips: chips += e.Op.Value; break;
                case OpKind.AddMult: mult += e.Op.Value; break;
                case OpKind.MulMult: mult *= e.Op.Value; break;
            }
            Assert.Equal(chips, e.ChipsAfter, 9);
            Assert.Equal(mult, e.MultAfter, 9);
        }
        Assert.Equal(chips, ledger.Chips, 9);
        Assert.Equal(mult, ledger.Mult, 9);
    }

    [Fact]
    public void DigWithCascade_RowsChainFromBaseMult()
    {
        var s = Session(ChordLayout);
        s.Dig(Cell(s, 0, 0), 0); // 0 → cascade
        var l = s.LastLedger;
        Assert.Equal(Ledger.SourceDirectTiles, l[0].Op.Source);
        Assert.Equal(Tuning.Scoring.MultBase, l[0].MultAfter);
        Assert.Equal(Ledger.SourceCascadeTiles, l[1].Op.Source);
        Assert.Equal(Tuning.Scoring.MultBase, l[1].MultAfter);
        Assert.Equal(Ledger.SourceCombo, l[2].Op.Source);
        Assert.Equal(Tuning.Scoring.MultPerCombo * 1, l[2].Op.Value);
        Assert.Equal(Tuning.Scoring.MultBase + Tuning.Scoring.MultPerCombo, l[2].MultAfter);
        AssertRowsChain(l);
    }

    [Fact]
    public void ChordWithItems_RowsChain()
    {
        var s = Session(ChordLayout);
        s.SetItem(0, "shovel");
        s.SetItem(1, "metronome");
        s.SetItem(2, "hot_streak");
        s.Dig(Cell(s, 0, 0), 0);
        s.Flag(Cell(s, 1, 2), 10);
        var ev = s.Dig(Cell(s, 1, 1), 20); // satisfied 1 → chord opens (0,2) and (2,2)
        Assert.Equal(ActionKind.Chord, First(ev, DomainEventKind.ActionScored).Action);
        var l = s.LastLedger;
        Assert.Equal(Ledger.SourceChordBonus, l[1].Op.Source);
        Assert.Equal(Tuning.Scoring.MultBase, l[1].MultAfter);
        AssertRowsChain(l);
    }
}
