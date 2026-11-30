using ChainSweep.Core.Run;

namespace ChainSweep.Core.Tests.Meta;

internal static class MetaTestUtil
{
    public static Core.Content.ContentDb Db => TestUtil.Content;

    public static BoardSession Start(string kit, string stake = "white", ulong seed = 7, bool gentle = false, bool seeded = false)
    {
        var s = new BoardSession(TestUtil.Tuning, TestUtil.Content);
        s.StartRun(seed, new RunSetup(kit, stake, gentle, seeded));
        return s;
    }

    /// <summary>Cashes out trivial boards until the Ante-8 boss is beaten (the run is won).</summary>
    public static void WinRun(BoardSession s, Core.Meta.ProfileRules? rules = null, Core.Meta.Profile? p = null)
    {
        while (!s.Run.HasWon)
        {
            TestUtil.WinTrivialBoard(s);
            s.CashOut();
            if (rules is not null) rules.RecordBoardWon(p!, s);
            if (!s.Run.HasWon) s.StartNextBoard();
        }
    }

    /// <summary>Ends the run on its current board: one heart left, the first dig, then a mine.</summary>
    public static void LoseRun(BoardSession s)
    {
        s.SetHearts(1);
        double t = s.NowMs;
        if (!s.Board.IsGenerated) s.Dig(s.Grid.CentreCell, t += 10);
        var b = s.Board;
        for (int c = 0; c < b.Count && !s.Run.IsOver; c++)
            if (b.IsHidden(c) && b.IsMine(c) && !b.IsFlagged(c)) s.Dig(c, t += 10);
    }
}
