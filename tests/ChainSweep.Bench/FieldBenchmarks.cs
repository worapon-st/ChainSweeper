using System;
using BenchmarkDotNet.Attributes;
using ChainSweep.Core;
using ChainSweep.Core.Board;
using ChainSweep.Core.Endless;

namespace ChainSweep.Bench;

/// <summary>
/// M8 chunk generation including the border no-guess check, one chunk per op (ARCHITECTURE §12.1 holds it to the board
/// generation budget: &lt; 8 ms median, &lt; 30 ms p99). Near the start (distance 1–3, density ≈ 0.13) and far out
/// (distance 45+, density at its 0.22 cap, where most re-rolls happen).
/// </summary>
[MemoryDiagnoser]
public class ChunkGenerationBenchmarks
{
    private ChunkGenerator _generator = null!;
    private int _i;

    [Params(2, 45)]
    public int Distance;

    [GlobalSetup]
    public void GlobalSetup() => _generator = new ChunkGenerator(Setup.Tuning);

    [Benchmark]
    public int GenerateChunkWithBorderNoGuess()
    {
        int i = _i++;
        // Walk the ring at this distance (and the seeds): every op is a different chunk.
        var c = new ChunkCoord(Distance, (i % (2 * Distance + 1)) - Distance);
        return _generator.Generate(1000UL + (ulong)(i / (2 * Distance + 1)), c).Attempts;
    }
}

/// <summary>
/// One field dig whose cascade crosses from chunk (0, 0) into chunk (1, 0): reveal + stitched cascade + scoring +
/// chunk bookkeeping (ARCHITECTURE §12.1: dig + cascade + score &lt; 0.5 ms). The chunks around are already opened in
/// setup, so no generation is measured (that is <see cref="ChunkGenerationBenchmarks"/>).
/// </summary>
[MemoryDiagnoser]
[InvocationCount(Sessions)]
[IterationCount(15)]
public class FieldDigBenchmarks
{
    private const int Sessions = 128;
    private const int Size = 16;
    private readonly BoardSession[] _sessions = new BoardSession[Sessions];
    private readonly (int x, int y)[] _targets = new (int, int)[Sessions];
    private ulong _seed;
    private int _i;

    [IterationSetup]
    public void IterationSetup()
    {
        _i = 0;
        for (int s = 0; s < Sessions; s++)
        {
            while (true)
            {
                var session = new BoardSession(Setup.Tuning, Setup.Content);
                session.StartField(++_seed);
                session.SetItem(0, "shovel");
                session.SetItem(1, "metronome");
                session.DigAt(Size / 2, Size / 2, 0);
                OpenAround(session);
                var t = PickTarget(session);
                if (t.x < 0) continue;
                _sessions[s] = session;
                _targets[s] = t;
                break;
            }
        }
    }

    /// <summary>One safe tile in every chunk of the 3 × 3 around the start, far from the target rim, so they're opened.</summary>
    private static void OpenAround(BoardSession s)
    {
        for (int cy = -1; cy <= 1; cy++)
        {
            for (int cx = -1; cx <= 1; cx++)
            {
                bool done = false;
                for (int y = cy * Size + 4; y < cy * Size + 12 && !done; y++)
                {
                    for (int x = cx * Size + 4; x < cx * Size + 12 && !done; x++)
                    {
                        if (cx == 1 && x < Size + 6) continue;
                        if (!s.Field.TryReadTile(x, y, out var f, out _) || (f & (CellFlags.Mine | CellFlags.Revealed)) != 0) continue;
                        s.DigAt(x, y, 1);
                        done = true;
                    }
                }
            }
        }
    }

    /// <summary>A hidden safe 0 on the start chunk's east rim with a hidden tile across the border.</summary>
    private static (int x, int y) PickTarget(BoardSession s)
    {
        for (int y = 1; y < Size - 1; y++)
        {
            s.Field.TryReadTile(Size - 1, y, out var f, out int n);
            if ((f & (CellFlags.Mine | CellFlags.Revealed)) != 0 || n != 0) continue;
            s.Field.TryReadTile(Size, y, out var e, out _);
            if ((e & CellFlags.Revealed) == 0) return (Size - 1, y);
        }
        return (-1, -1);
    }

    [Benchmark]
    public int FieldDigCascadeAcrossBorder()
    {
        int i = _i++;
        var (x, y) = _targets[i];
        return _sessions[i].DigAt(x, y, 2).Length;
    }
}

/// <summary>
/// ARCHITECTURE §12.1: Endless world data &lt; 50 MB. Plays an hour of fast play (4 actions a second) with a bot that
/// keeps heading into new ground, and reports the world bytes (loaded slots + compacted chunks + records).
/// </summary>
public static class FieldMemoryCheck
{
    public const long BudgetBytes = 50L * 1024 * 1024;
    private const int ActionsPerHour = 4 * 3600;

    public static bool Run()
    {
        var s = new BoardSession(Setup.Tuning, Setup.Content);
        s.StartField(424242);
        s.DigAt(8, 8, 0);
        int actions = 0, x = 0;
        long peak = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        // A serpentine through a band 3 chunks tall, so the bot opens new chunks the whole hour (the worst case for memory).
        while (actions < ActionsPerHour && s.IsBoardActive)
        {
            for (int y = -16; y < 32 && actions < ActionsPerHour && s.IsBoardActive; y++)
            {
                if (!s.Field.TryReadTile(x, y, out var f, out _) || (f & CellFlags.Revealed) != 0) continue;
                if ((f & CellFlags.Mine) != 0)
                {
                    if ((f & CellFlags.Flagged) != 0) continue;
                    s.Tick(250);
                    s.FlagAt(x, y, s.NowMs);
                }
                else
                {
                    s.Tick(250);
                    s.DigAt(x, y, s.NowMs);
                }
                if (s.CacheOfferOpen) s.PickCacheItem(-1, s.NowMs);
                actions++;
            }
            x++;
            peak = Math.Max(peak, s.Field.WorldBytes);
        }
        var f2 = s.Field;
        Console.WriteLine($"FieldMemoryCheck: {actions} actions (1 h at 4/s) in {sw.ElapsedMilliseconds} ms, distance {s.FieldDistance} tiles, " +
                          $"{f2.ChunksGenerated} chunks generated ({f2.GenerationFailures} failed), {f2.ChunksLoaded} loaded, {f2.ChunksCompacted} compacted, " +
                          $"world {peak / 1024.0:F0} KB peak (budget {BudgetBytes / (1024 * 1024)} MB), log {s.CommandLog.Length} commands");
        return peak < BudgetBytes;
    }
}
