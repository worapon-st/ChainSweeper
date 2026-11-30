using System;
using System.Diagnostics;
using System.Globalization;
using ChainSweep.Core;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Endless;
using ChainSweep.Core.Replay;

namespace ChainSweep.Sim;

/// <summary>
/// M8 <c>--endless</c>: plays Endless Fields from the visible state only (revealed numbers, flags, defused mines; no
/// mine count, the field is infinite): single-cell rules, then the lowest-risk guess next to the frontier. Each field
/// ends after <c>--actions</c> actions or when the hearts run out. Reports score, distance, chunks generated,
/// generation failures, guesses (the "stuck" metric) and memory, and runs the leaderboard validator on every field.
/// </summary>
internal sealed class EndlessPlayer
{
    private readonly BoardSession _s;
    private readonly Options _o;
    private readonly Pcg32 _pace;
    private readonly ReplayValidator _validator;

    private EndlessPlayer(BoardSession s, Options o)
    {
        _s = s;
        _o = o;
        _pace = RngStreams.Create(o.Seed, "sim_pace");
        _validator = new ReplayValidator(s.Tuning, s.Content);
    }

    public static int RunAll(BoardSession session, Options o)
    {
        var p = new EndlessPlayer(session, o);
        var ci = CultureInfo.InvariantCulture;
        var wall = Stopwatch.StartNew();
        int validated = 0, rejected = 0, outOfHearts = 0;
        long chunks = 0, failures = 0, guesses = 0, hits = 0, actions = 0, peakWorld = 0, peakManaged = 0;
        double scoreSum = 0, distSum = 0, scoreMax = 0, playMs = 0, validateMs = 0, gameHours = 0;
        int distMax = 0;
        for (int i = 0; i < o.Runs; i++)
        {
            var sw = Stopwatch.StartNew();
            var r = p.Play(o.Seed + (ulong)i);
            playMs += sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            var v = p._validator.Validate(session.CreateFieldSubmission("sim", ""));
            validateMs += sw.Elapsed.TotalMilliseconds;
            if (v.IsAccepted) validated++;
            else
            {
                rejected++;
                Console.WriteLine($"  field {i}: validator {v.Verdict}: {v.Reason}");
            }
            var f = session.Field;
            chunks += f.ChunksGenerated;
            failures += f.GenerationFailures;
            guesses += r.Guesses;
            hits += r.Hits;
            actions += r.Actions;
            if (session.EndReason == BoardEndReason.OutOfHearts) outOfHearts++;
            double score = session.TotalScore.ToDouble();
            scoreSum += score;
            scoreMax = Math.Max(scoreMax, score);
            distSum += session.FieldDistance;
            distMax = Math.Max(distMax, session.FieldDistance);
            peakWorld = Math.Max(peakWorld, r.PeakWorldBytes);
            peakManaged = Math.Max(peakManaged, GC.GetTotalMemory(false));
            gameHours += session.NowMs / 3_600_000.0;
        }
        wall.Stop();
        int n = o.Runs;
        Console.WriteLine($"Endless Field: {n} fields, seed {o.Seed}, {o.Actions} actions max each, pace {o.ClickMs} ms (+{o.JitterMs} jitter)");
        Console.WriteLine($"  score     mean {(scoreSum / n).ToString("N0", ci)}  max {scoreMax.ToString("N0", ci)}");
        Console.WriteLine($"  distance  mean {(distSum / n).ToString("F1", ci)} tiles  max {distMax}");
        Console.WriteLine($"  ended     {outOfHearts}/{n} out of hearts, {n - outOfHearts} retired at the action cap");
        Console.WriteLine($"  actions   {actions} total, {((double)guesses / Math.Max(1, actions) * 100).ToString("F2", ci)}% guesses ({guesses}), {hits} mine hits");
        Console.WriteLine($"  chunks    {chunks} generated, {failures} generation failures ({((double)failures / Math.Max(1, chunks) * 100).ToString("F1", ci)}%), mean {((double)chunks / n).ToString("F1", ci)} per field");
        Console.WriteLine($"  memory    world data peak {(peakWorld / 1024.0).ToString("F0", ci)} KB, managed heap peak {(peakManaged / (1024.0 * 1024.0)).ToString("F1", ci)} MB, {gameHours.ToString("F2", ci)} game hours");
        Console.WriteLine($"  validator {validated}/{n} accepted, {rejected} rejected ({(validateMs / n).ToString("F1", ci)} ms per replay)");
        Console.WriteLine($"  wall      {wall.Elapsed.TotalSeconds.ToString("F1", ci)} s ({(playMs / Math.Max(1, actions) * 1000).ToString("F1", ci)} us per action incl. the bot)");
        return rejected == 0 ? 0 : 1;
    }

    private readonly record struct FieldResult(int Actions, int Guesses, int Hits, long PeakWorldBytes);

    private FieldResult Play(ulong seed)
    {
        var s = _s;
        s.StartField(seed);
        var (sx, sy) = s.Field.Grid.StartTile;
        s.DigAt(sx, sy, s.NowMs);
        int actions = 1, guesses = 0, hits = 0;
        long peak = 0;
        while (actions < _o.Actions && s.IsBoardActive)
        {
            s.Tick(Delay(_o.ClickMs));
            int hearts = s.Hearts;
            if (!Step(out bool guessed)) break;
            if (guessed)
            {
                guesses++;
                s.Tick(_o.StuckMs);
            }
            if (s.Hearts < hearts) hits++;
            if (s.CacheOfferOpen) s.PickCacheItem(s.CacheOffer[0] is not null && s.Slots.FirstEmpty() >= 0 ? 0 : -1, s.NowMs);
            if (s.CacheOfferOpen) s.PickCacheItem(-1, s.NowMs);
            actions++;
            if ((actions & 63) == 0) peak = Math.Max(peak, s.Field.WorldBytes);
        }
        if (s.IsBoardActive) s.EndField(s.NowMs + 1);
        peak = Math.Max(peak, s.Field.WorldBytes);
        return new FieldResult(actions, guesses, hits, peak);
    }

    private const int MaxDegree = 8; // rect field: every tile has 8 neighbours away from the world edge
    private double Delay(double ms) => ms + _pace.NextDouble() * _o.JitterMs;

    private static bool Known(CellFlags f) => (f & CellFlags.Flagged) != 0 || (f & (CellFlags.Defused | CellFlags.Revealed)) == (CellFlags.Defused | CellFlags.Revealed);
    private static bool Hidden(CellFlags f) => (f & CellFlags.Revealed) == 0 && (f & CellFlags.Flagged) == 0;

    /// <summary>One move: a certain one if any (first in slot order), else the lowest-risk frontier guess.</summary>
    private bool Step(out bool guessed)
    {
        guessed = false;
        var s = _s;
        var g = s.Field.Grid;
        var b = s.Board;
        int bestGuess = -1;
        double bestRisk = 2;
        for (int c = 0; c < g.Count; c++)
        {
            if (!g.IsLoaded(c)) { c += g.CellsPerChunk - 1 - c % g.CellsPerChunk; continue; }
            var f = b.FlagsAt(c);
            if ((f & CellFlags.Revealed) == 0 || (f & CellFlags.Mine) != 0) continue;
            int n = b.NumberAt(c);
            if (n == 0) continue;
            int hidden = 0, known = 0;
            int degree = 0;
            foreach (int m in g.Neighbours(c))
            {
                degree++;
                var mf = b.FlagsAt(m);
                if (Known(mf)) known++;
                else if (Hidden(mf)) hidden++;
            }
            // A rim tile whose neighbour chunk is compacted has fewer than 8 stitched neighbours: the bot can't count
            // what it can't see in the slots, so it skips the tile (a player sees it through the view; a command on it
            // reloads the chunk first).
            if (degree != MaxDegree || hidden == 0) continue;
            var (x, y) = g.Coords(c);
            if (known == n)
            {
                s.ChordAt(x, y, s.NowMs);
                return true;
            }
            if (n - known == hidden)
            {
                foreach (int m in g.Neighbours(c))
                {
                    if (!Hidden(b.FlagsAt(m))) continue;
                    var (mx, my) = g.Coords(m);
                    s.FlagAt(mx, my, s.NowMs);
                    return true;
                }
            }
            double risk = (double)(n - known) / hidden;
            if (risk < bestRisk)
            {
                foreach (int m in g.Neighbours(c))
                {
                    if (!Hidden(b.FlagsAt(m))) continue;
                    bestRisk = risk;
                    bestGuess = m;
                    break;
                }
            }
        }
        if (bestGuess < 0) return false;
        guessed = true;
        var (gx, gy) = g.Coords(bestGuess);
        s.DigAt(gx, gy, s.NowMs);
        return true;
    }
}
