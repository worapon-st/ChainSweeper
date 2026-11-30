using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Endless;
using ChainSweep.Core.Run.Save;
using Xunit;
using static ChainSweep.Core.Tests.TestUtil;

namespace ChainSweep.Core.Tests.Endless;

/// <summary>GAMELOGIC §13 / ARCHITECTURE §11 and §15: playing the Endless Field across chunk borders.</summary>
public sealed class FieldPlayTests
{
    private static int Size => Tuning.Endless.ChunkSize;

    private static bool Revealed(BoardSession s, int x, int y) =>
        s.Field.TryReadTile(x, y, out var f, out _) && (f & CellFlags.Revealed) != 0;

    [Fact]
    public void StartField_FieldRules()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartField(4);
        Assert.True(s.IsField);
        Assert.True(s.Run.IsField);
        Assert.Equal(Tuning.Endless.StartingHearts, s.Hearts);
        Assert.Equal(9, s.Field.ChunksGenerated); // the start chunk and its neighbours
        Assert.False(s.CanCashOut);
        var (x, y) = s.Field.Grid.StartTile;
        s.DigAt(x, y, 10);
        Assert.True(Revealed(s, x, y));
        Assert.True(s.FieldTilesOpened > 1);
        Assert.True(s.BoardScore.ToDouble() > 0);
        Assert.False(s.CanCashOut);
        Assert.True(s.IsBoardActive);
    }

    [Fact]
    public void Cascade_CrossesChunkBorders()
    {
        int crossings = 0;
        for (ulong seed = 1; seed <= 30 && crossings < 5; seed++)
        {
            var s = new BoardSession(Tuning, TestUtil.Content);
            s.StartField(seed);
            s.DigAt(Size / 2, Size / 2, 1);
            // Find a hidden 0 on the east rim of the start chunk and dig it: its east neighbours (next chunk) open.
            for (int y = 0; y < Size; y++)
            {
                s.Field.TryReadTile(Size - 1, y, out var f, out int n);
                if ((f & (CellFlags.Revealed | CellFlags.Mine)) != 0 || n != 0) continue;
                s.DigAt(Size - 1, y, 100);
                for (int dy = -1; dy <= 1; dy++) Assert.True(Revealed(s, Size, y + dy), $"seed {seed} y {y}");
                Assert.True(s.Field.TryGetChunk(new ChunkCoord(1, 0), out var east) && east.Opened);
                Assert.True(s.Field.ChunksGenerated > 9); // opening chunk (1, 0) generated its neighbours
                crossings++;
                break;
            }
        }
        Assert.True(crossings >= 5);
    }

    [Fact]
    public void Cascade_ThroughManyChunks_LoadsThemOnTheWay()
    {
        // A dig whose flood reaches far: every tile next to an opened 0 is open, whatever chunk it is in.
        var s = FieldBot.Start(8);
        FieldBot.SweepEast(s, 0, 3 * Size);
        var g = s.Field.Grid;
        var b = s.Board;
        for (int cell = 0; cell < g.Count; cell++)
        {
            if (!g.IsLoaded(cell) || !b.IsRevealed(cell) || b.IsMine(cell) || b.NumberAt(cell) != 0) continue;
            var (x, y) = g.Coords(cell);
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (s.Field.TryReadTile(x + dx, y + dy, out var f, out _)) Assert.True((f & CellFlags.Revealed) != 0, $"({x + dx},{y + dy}) next to 0 ({x},{y})");
        }
    }

    [Fact]
    public void Chord_AcrossAChunkBorder_OpensTheOtherChunk()
    {
        int done = 0;
        for (ulong seed = 1; seed <= 40 && done < 3; seed++)
        {
            var s = new BoardSession(Tuning, TestUtil.Content);
            s.StartField(seed);
            s.DigAt(Size / 2, Size / 2, 1);
            for (int y = 1; y < Size - 1 && done < 3; y++)
            {
                int x = Size - 1;
                s.Field.TryReadTile(x, y, out var f, out int n);
                if ((f & (CellFlags.Revealed | CellFlags.Mine)) != 0 || n == 0) continue;
                // Needs a hidden safe neighbour across the border for the chord to open.
                bool hiddenSafeEast = false;
                for (int dy = -1; dy <= 1; dy++)
                {
                    s.Field.TryReadTile(x + 1, y + dy, out var e, out _);
                    if ((e & (CellFlags.Revealed | CellFlags.Mine)) == 0) hiddenSafeEast = true;
                }
                if (!hiddenSafeEast) continue;
                double t = 50;
                s.DigAt(x, y, t += 10);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        s.Field.TryReadTile(x + dx, y + dy, out var m, out _);
                        if ((m & CellFlags.Mine) != 0 && (m & CellFlags.Flagged) == 0) s.FlagAt(x + dx, y + dy, t += 10);
                    }
                s.ChordAt(x, y, t += 10);
                for (int dy = -1; dy <= 1; dy++)
                {
                    s.Field.TryReadTile(x + 1, y + dy, out var e, out _);
                    Assert.True((e & (CellFlags.Revealed | CellFlags.Mine)) != 0, $"seed {seed}: ({x + 1},{y + dy}) after chord");
                }
                done++;
                break;
            }
        }
        Assert.Equal(3, done);
    }

    [Fact]
    public void MineHits_CostHearts_AndTheLastEndsTheRun()
    {
        var s = FieldBot.Start(3);
        var mines = new List<(int, int)>();
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (s.Field.TryReadTile(x, y, out var f, out _) && (f & CellFlags.Mine) != 0 && (f & CellFlags.Revealed) == 0) mines.Add((x, y));
        double t = 100;
        int hearts = s.Hearts;
        for (int i = 0; i < hearts; i++)
        {
            Assert.True(s.IsBoardActive);
            s.DigAt(mines[i].Item1, mines[i].Item2, t += 100);
        }
        Assert.False(s.IsBoardActive);
        Assert.Equal(BoardEndReason.OutOfHearts, s.EndReason);
        Assert.True(s.Run.IsOver);
        Assert.NotEqual(0UL, s.FieldEndHash);
    }

    [Fact]
    public void EndField_RetiresTheRun_AndFreezesTheHash()
    {
        var s = FieldBot.Start(5);
        FieldBot.SweepEast(s, 0, 20);
        s.EndField(s.NowMs + 5);
        Assert.False(s.IsBoardActive);
        Assert.Equal(BoardEndReason.Retired, s.EndReason);
        Assert.True(s.Run.IsOver);
        ulong h = s.FieldEndHash;
        Assert.NotEqual(0UL, h);
        s.DigAt(30, 3, s.NowMs + 50); // nothing happens after the end
        Assert.Equal(h, s.FieldEndHash);
        Assert.Equal(BoardEndReason.Retired, s.EndReason);
    }

    [Fact]
    public void DistanceAndTiles_Track()
    {
        var s = FieldBot.Start(6);
        FieldBot.SweepEast(s, 0, 2 * Size);
        Assert.True(s.FieldDistance >= 2 * Size - Size / 2);
        Assert.True(s.FieldTilesOpened > 2 * Size * 10);
    }

    [Fact]
    public void Caches_OfferItems_AndAPickFillsASlot()
    {
        // Chunk (2, 0) holds a cache (both coordinates even); clearing the start rows reaches it.
        var s = FieldBot.Start(11);
        int offered = 0, picked = 0;
        for (int x = 0; x <= 3 * Size && s.IsBoardActive; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                if (!s.Field.TryReadTile(x, y, out var f, out _) || (f & CellFlags.Revealed) != 0) continue;
                if ((f & CellFlags.Mine) != 0) continue;
                s.Tick(20);
                s.DigAt(x, y, s.NowMs);
                if (!s.CacheOfferOpen) continue;
                offered++;
                var offer = s.CacheOffer;
                Assert.Equal(Tuning.Endless.CacheOffers, offer.Length);
                for (int i = 0; i < offer.Length; i++)
                {
                    Assert.NotNull(offer[i]);
                    Assert.DoesNotContain(offer[i]!.Id, Tuning.Endless.CacheExcludedItems);
                    for (int k = 0; k < i; k++) Assert.NotSame(offer[k], offer[i]);
                }
                string id = offer[1]!.Id;
                var ev = s.PickCacheItem(1, s.NowMs);
                Assert.Contains(ev.ToArray(), e => e.Kind == DomainEventKind.CachePicked && e.Id == id);
                picked++;
                if (s.CacheOfferOpen) s.PickCacheItem(-1, s.NowMs);
            }
        }
        Assert.True(offered >= 1, "no cache found");
        Assert.True(s.CachesFound >= 1);
        Assert.Equal(picked, CountItems(s));
    }

    private static int CountItems(BoardSession s) => s.Slots.Count;

    [Fact]
    public void CachePick_WithNoOffer_IsRejected()
    {
        var s = FieldBot.Start(2);
        var ev = s.PickCacheItem(0, s.NowMs + 1);
        Assert.Equal(DomainEventKind.CacheRejected, ev[0].Kind);
        Assert.True(s.IsBoardActive);
    }

    /// <summary>Same commands, very different storage (compact everything vs. nothing): same game, same hash.</summary>
    [Fact]
    public void Compaction_IsInvisible_ToTheGame()
    {
        var aggressive = TuningWith(("\"compactDistance\": 6", "\"compactDistance\": 2"));
        var never = TuningWith(("\"compactDistance\": 6", "\"compactDistance\": 999"));
        var a = FieldBot.Start(21, aggressive);
        FieldBot.SweepEast(a, 0, 6 * Size, takeCaches: false);
        // Walk back west through compacted chunks: they reload exactly as they were.
        FieldBot.SweepEast(a, 0, Size, y0: -Size, takeCaches: false);
        Assert.True(a.Field.Compactions > 0);
        Assert.True(a.Field.Reloads > 0);

        var b = new BoardSession(never, TestUtil.Content);
        b.StartField(21);
        foreach (var c in a.CommandLog) b.Execute(c);
        Assert.Equal(0, b.Field.Compactions);
        Assert.Equal(a.Field.ChunksGenerated, b.Field.ChunksGenerated);
        Assert.Equal(a.TotalScore, b.TotalScore);
        Assert.Equal(a.FieldTilesOpened, b.FieldTilesOpened);
        Assert.Equal(a.Board.FlagCount, b.Board.FlagCount);
        Assert.Equal(a.Board.SafeHiddenCount, b.Board.SafeHiddenCount);
        Assert.Equal(a.Board.MinesTotal, b.Board.MinesTotal);
        for (int y = -Size; y < 2 * Size; y++)
            for (int x = -Size; x < 7 * Size; x++)
            {
                bool ha = a.Field.TryReadTile(x, y, out var fa, out int na);
                Assert.Equal(ha, b.Field.TryReadTile(x, y, out var fb, out int nb));
                Assert.Equal(fa, fb);
                Assert.Equal(na, nb);
            }
        Assert.Equal(a.Field.StableHash(0), b.Field.StableHash(0));
        Assert.Equal(a.StateHash(), b.StateHash());
    }

    [Fact]
    public void Compaction_PackRoundTrip()
    {
        for (int n = 0; n <= 8; n++)
        {
            foreach (var f in new[] { CellFlags.None, CellFlags.Mine, CellFlags.Revealed, CellFlags.Flagged, CellFlags.Mine | CellFlags.Flagged, CellFlags.Mine | CellFlags.Revealed | CellFlags.Defused })
            {
                ChunkManager.Unpack(ChunkManager.Pack(f, n), out var f2, out int n2);
                Assert.Equal(f, f2);
                Assert.Equal(n, n2);
            }
        }
    }

    /// <summary>ARCHITECTURE §11: memory stays bounded however far the player goes.</summary>
    [Fact]
    public void LongSession_KeepsLoadedChunksBounded()
    {
        var s = FieldBot.Start(31);
        int maxLoaded = 0, maxSlots = 0;
        for (int leg = 0; leg < 6; leg++)
        {
            FieldBot.SweepEast(s, leg * 8 * Size, (leg + 1) * 8 * Size - 1, takeCaches: false);
            maxLoaded = Math.Max(maxLoaded, s.Field.ChunksLoaded);
            maxSlots = Math.Max(maxSlots, s.Field.Grid.SlotCapacity);
        }
        Assert.True(s.IsBoardActive);
        Assert.True(s.FieldDistance > 40 * Size);
        int c = Tuning.Endless.CompactDistance;
        int bound = (2 * c + 3) * 3 + 9; // a strip of three chunk rows, compactDistance + 1 either side of the focus
        Assert.True(maxLoaded <= bound, $"{maxLoaded} loaded > {bound}");
        Assert.True(s.Field.ChunksCompacted > s.Field.ChunksGenerated / 2);
        Assert.True(maxSlots <= Math.Max(81, 2 * bound), $"slots {maxSlots}");
        // Compacted chunks cost one byte per tile plus a record; the loaded slots are a fixed cost.
        long compacted = s.Field.WorldBytes - (long)s.Field.Grid.SlotCapacity * Size * Size * 35;
        Assert.True(compacted <= s.Field.ChunksGenerated * (long)(Size * Size + 160), $"{compacted} bytes");
        Assert.True(s.Field.WorldBytes < 4L << 20, $"{s.Field.WorldBytes} bytes");
    }

    [Fact]
    public void FieldSave_Continue_ReplaysToTheSameHash()
    {
        var s = FieldBot.Start(41);
        FieldBot.SweepEast(s, 0, 2 * Size + 5);
        string json = SaveCodec.ToJson(s.CreateSave());
        var save = SaveCodec.FromJson(json);
        Assert.Equal(Core.Run.RunMode.Field, save.Mode);
        Assert.NotNull(save.Board!.Replay);
        Assert.Empty(save.Board.Commands);
        var loaded = new BoardSession(Tuning, TestUtil.Content);
        loaded.LoadSave(save);
        Assert.True(loaded.IsField);
        Assert.Equal(s.StateHash(), loaded.StateHash());
        Assert.Equal(s.CommandLog.Length, loaded.CommandLog.Length);
        // Both keep playing the same way.
        FieldBot.SweepEast(s, 2 * Size + 6, 3 * Size);
        FieldBot.SweepEast(loaded, 2 * Size + 6, 3 * Size);
        Assert.Equal(s.StateHash(), loaded.StateHash());
        s.EndField(s.NowMs + 1);
        loaded.EndField(loaded.NowMs + 1);
        Assert.Equal(s.FieldEndHash, loaded.FieldEndHash);
    }

    [Fact]
    public void FieldReplay_FromTheLog_GivesTheSameHash_WithOrWithoutPrefetcher()
    {
        var s = FieldBot.Start(51);
        FieldBot.SweepEast(s, 0, 3 * Size);
        using var p = new ChunkPrefetcher(Tuning, 51, threads: 2);
        var r = new BoardSession(Tuning, TestUtil.Content) { FieldPrefetcher = p };
        r.StartField(51);
        foreach (var c in s.CommandLog) r.Execute(c);
        Assert.Equal(s.StateHash(), r.StateHash());
        Assert.Same(p, r.Field.Prefetcher);
    }

    [Fact]
    public void OldRunSaves_StillLoad_AsRuns()
    {
        var s = new BoardSession(Tuning, TestUtil.Content);
        s.StartRun(3);
        s.Dig(s.Grid.CentreCell, 5);
        var save = SaveCodec.FromJson(SaveCodec.ToJson(s.CreateSave()));
        Assert.Equal(Core.Run.RunMode.Run, save.Mode);
        Assert.Null(save.Board!.Replay);
        var node = System.Text.Json.Nodes.JsonNode.Parse(SaveCodec.ToJson(s.CreateSave()))!.AsObject();
        node["saveVersion"] = 4;
        node.Remove("mode");
        var migrated = SaveCodec.FromJson(node.ToJsonString());
        Assert.Equal(SaveCodec.CurrentVersion, migrated.SaveVersion);
        Assert.Equal(Core.Run.RunMode.Run, migrated.Mode);
        var loaded = new BoardSession(Tuning, TestUtil.Content);
        loaded.LoadSave(migrated);
        Assert.False(loaded.IsField);
        Assert.Equal(s.StateHash(), loaded.StateHash());
    }
}
