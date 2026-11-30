using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using ChainSweep.Core;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Run;

namespace ChainSweep.Sim;

/// <summary>
/// Headless balance bot. Default (M4): full runs (M7: with a kit and stake, or every kit with --all-kits) — Ante 1 Small → … → the Ante-8 boss (stops at the win), with
/// greedy or no shop buying; reports win rate, ante reached, score/target per ante and item pick rates.
/// <c>--mode board</c> keeps the M2 report: independent boards of one size and density.
/// Rule values come from the embedded tuning; the options below are bot-only (pace, policy, board shape).
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        Options o;
        try { o = Options.Parse(args); }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(Options.Usage);
            return 2;
        }

        var session = BoardSession.CreateDefault();
        if (o.Mode == "endless") return EndlessPlayer.RunAll(session, o);
        var bot = new Bot(session, o);
        var wall = Stopwatch.StartNew();
        if (o.Mode == "run")
        {
            // M7: one block of runs per (kit, stake). Unknown ids fail here, before any run is played.
            List<RunSetup> setups;
            try { setups = Setups(session, o); }
            catch (ArgumentException e) { Console.Error.WriteLine(e.Message); return 2; }
            var players = new List<RunPlayer>();
            foreach (var setup in setups)
            {
                var runs = new RunPlayer(session, bot, o, setup);
                var started = Stopwatch.StartNew();
                for (int i = 0; i < o.Runs; i++) runs.Play(i);
                started.Stop();
                if (setups.Count == 1) runs.Report(started.Elapsed.TotalSeconds);
                players.Add(runs);
            }
            wall.Stop();
            if (setups.Count > 1) RunPlayer.Summary(players, o, wall.Elapsed.TotalSeconds);
            return 0;
        }
        var r = new BoardResult[o.Runs];
        for (int i = 0; i < o.Runs; i++) r[i] = bot.Play(i);
        wall.Stop();

        Report(o, r, wall.Elapsed.TotalSeconds);
        return 0;
    }

    private static void Report(Options o, BoardResult[] r, double wallSeconds)
    {
        int n = r.Length;
        int clears = 0, outOfHearts = 0, hitBoards = 0, genRetried = 0, fallbacks = 0, maxAttempts = 0;
        long hits = 0, logicHits = 0, guesses = 0, rejected = 0, actions = 0, timeouts = 0, deadClicks = 0;
        int maxCombo = 0;
        double comboSum = 0, simMsSum = 0;
        var scores = new double[n];
        var firstDig = new double[n];
        for (int i = 0; i < n; i++)
        {
            var b = r[i];
            if (b.End == BoardEndReason.FullClear) clears++;
            if (b.End == BoardEndReason.OutOfHearts) outOfHearts++;
            if (b.MineHits > 0) hitBoards++;
            hits += b.MineHits;
            logicHits += b.LogicHits;
            guesses += b.Guesses;
            actions += b.Actions;
            timeouts += b.Timeouts;
            deadClicks += b.DeadClicks;
            if (b.Attempts > 1) genRetried++;
            rejected += b.Attempts - 1;
            if (b.Attempts > maxAttempts) maxAttempts = b.Attempts;
            if (b.FinalDensity < o.Density - 1e-9) fallbacks++;
            if (b.MaxCombo > maxCombo) maxCombo = b.MaxCombo;
            comboSum += b.MaxCombo;
            simMsSum += b.SimMs;
            scores[i] = b.Score;
            firstDig[i] = b.FirstDigMs;
        }
        Array.Sort(scores);
        Array.Sort(firstDig);
        double scoreMean = 0;
        foreach (double s in scores) scoreMean += s;
        scoreMean /= n;

        var ci = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Format(ci, "CHAIN SWEEP sim (single boards): runs={0} seed={1} {2} density={3:0.###}", n, o.Seed,
            o.Shape == "hex" ? "hex radius " + o.Size.ToString(ci) : o.Size.ToString(ci) + "x" + o.Size.ToString(ci), o.Density));
        Console.WriteLine(string.Format(ci, "  pace: click {0} ms, flag {1} ms, jitter ±{2} ms, stuck +{3} ms", o.ClickMs, o.FlagMs, o.JitterMs, o.StuckMs));
        Console.WriteLine(string.Format(ci, "Full clear       {0}/{1} ({2:0.0%}); out of hearts {3}", clears, n, (double)clears / n, outOfHearts));
        Console.WriteLine(string.Format(ci, "Mine hits        {0} total, {1:0.000}/board, {2} boards with a hit; {3} on non-guess moves (must be 0)", hits, (double)hits / n, hitBoards, logicHits));
        Console.WriteLine(string.Format(ci, "Guesses          {0} total, {1:0.000}/board (bot is weaker than the generator's solver)", guesses, (double)guesses / n));
        Console.WriteLine(string.Format(ci, "Board score      mean {0:N0}  median {1:N0}  p90 {2:N0}  min {3:N0}  max {4:N0}",
            scoreMean, Pct(scores, 0.5), Pct(scores, 0.9), scores[0], scores[n - 1]));
        Console.WriteLine(string.Format(ci, "Combo            max {0}, mean board max {1:0.0}; timeout breaks {2}, dead clicks {3}", maxCombo, comboSum / n, timeouts, deadClicks));
        Console.WriteLine(string.Format(ci, "Actions          {0:0.0}/board; simulated time {1:0.0} s/board", (double)actions / n, simMsSum / n / 1000));
        Console.WriteLine(string.Format(ci, "Generation       {0} boards retried ({1} rejected layouts, max attempts {2}); density fallbacks {3}",
            genRetried, rejected, maxAttempts, fallbacks));
        Console.WriteLine(string.Format(ci, "First dig wall   median {0:0.000} ms  p99 {1:0.000} ms  max {2:0.000} ms (generation + no-guess + cascade + score; incl. JIT on board 0)",
            Pct(firstDig, 0.5), Pct(firstDig, 0.99), firstDig[n - 1]));
        Console.WriteLine(string.Format(ci, "Wall time        {0:0.00} s", wallSeconds));
    }

    private static List<RunSetup> Setups(BoardSession session, Options o)
    {
        var content = session.Content;
        var kits = new List<string>();
        if (o.AllKits) foreach (var k in content.KitList) kits.Add(k.Id);
        else kits.Add(o.Kit ?? "classic");
        var stakes = new List<string>();
        if (o.Stake == "all") foreach (var st in content.StakeList) stakes.Add(st.Id);
        else if (o.Stake is null) stakes.Add(content.StakeList[0].Id);
        else if (int.TryParse(o.Stake, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
        {
            if (level < 0 || level >= content.StakeList.Count) throw new ArgumentException("--stake level out of range.");
            stakes.Add(content.StakeList[level].Id);
        }
        else stakes.Add(o.Stake);
        var list = new List<RunSetup>();
        foreach (var k in kits)
        {
            if (!content.TryGetKit(k, out _)) throw new ArgumentException("Unknown kit " + k);
            foreach (var st in stakes)
            {
                if (!content.TryGetStake(st, out _)) throw new ArgumentException("Unknown stake " + st);
                list.Add(new RunSetup(k, st));
            }
        }
        return list;
    }

    private static double Pct(double[] sorted, double p) =>
        sorted[Math.Clamp((int)Math.Ceiling(p * sorted.Length) - 1, 0, sorted.Length - 1)];
}

/// <summary>Full runs (M4): plays each board with <see cref="Bot"/>, cashes out, shops, and moves on.</summary>
internal sealed class RunPlayer
{
    private readonly BoardSession _s;
    private readonly Bot _bot;
    private readonly Options _o;
    private readonly RunSetup _setup;
    private readonly int _winAnte;
    private readonly int[] _anteReached;          // runs whose last ante was a (index = ante)
    private readonly double[] _ratioSum;          // per ante: sum of board score / target
    private readonly int[] _boardsPlayed;         // per ante
    private readonly double[] _scoreSum;          // per ante: sum of board score
    private readonly int[] _boardFails;           // per ante: boards that ended the run
    private readonly Dictionary<string, int> _bought = new();
    private readonly Dictionary<string, int> _offered = new();
    // Per environment event (M5): boards played, boards that ended the run, sum of score / target.
    private readonly Dictionary<string, (int boards, int lost, double ratio)> _byEvent = new();
    // Per board shape (M6): rect / hex, same columns.
    private readonly Dictionary<string, (int boards, int lost, double ratio)> _byShape = new();
    private long _anteSum;
    private int _wins, _outOfHearts, _belowTarget, _earlyCashOuts, _fullClears, _boards;
    private long _goldSpent;

    public RunPlayer(BoardSession session, Bot bot, Options o, RunSetup setup)
    {
        _s = session;
        _bot = bot;
        _o = o;
        _setup = setup;
        _winAnte = session.Tuning.Run.WinAnte;
        _anteReached = new int[_winAnte + 1];
        _ratioSum = new double[_winAnte + 1];
        _boardsPlayed = new int[_winAnte + 1];
        _scoreSum = new double[_winAnte + 1];
        _boardFails = new int[_winAnte + 1];
    }

    public void Play(int index)
    {
        var s = _s;
        s.StartRun(_o.Seed * 1_000_003UL + (ulong)index, _setup);
        while (true)
        {
            int ante = s.Run.Ante;
            string ev = s.ActiveEvent?.Id ?? "normal";
            string shape = s.BoardShape == ChainSweep.Core.Grid.GridShape.Hex ? "hex" : "rect";
            // Cash out early only when told to, or when one more mine would end the run.
            _bot.PlayBoard(() => _o.CashOutPolicy == "early" || s.Hearts <= 1);
            var st = _byEvent.GetValueOrDefault(ev);
            _byEvent[ev] = (st.boards + 1, st.lost + (s.CanCashOut ? 0 : 1), st.ratio + s.BoardScore.ToDouble() / s.Target);
            var sh = _byShape.GetValueOrDefault(shape);
            _byShape[shape] = (sh.boards + 1, sh.lost + (s.CanCashOut ? 0 : 1), sh.ratio + s.BoardScore.ToDouble() / s.Target);
            _boards++;
            _boardsPlayed[ante]++;
            _scoreSum[ante] += s.BoardScore.ToDouble();
            _ratioSum[ante] += s.BoardScore.ToDouble() / s.Target;
            if (s.CanCashOut)
            {
                if (s.IsBoardActive) _earlyCashOuts++;
                else _fullClears++;
                s.CashOut();
            }
            else
            {
                // Out of hearts, or a Full Clear below the target (GAMELOGIC §5.3); the bot's action cap also lands here.
                if (s.EndReason == BoardEndReason.OutOfHearts) _outOfHearts++;
                else _belowTarget++;
                _boardFails[ante]++;
                _anteReached[ante]++;
                _anteSum += ante;
                return;
            }
            if (s.Run.HasWon)
            {
                _wins++;
                _anteReached[ante]++;
                _anteSum += ante;
                return; // the report stops at the win (Endless is unbounded)
            }
            if (_o.ShopPolicy == "greedy") Shop();
            s.StartNextBoard();
        }
    }

    /// <summary>Greedy: buy the priciest affordable item while a slot is free; reroll never.</summary>
    private void Shop()
    {
        var s = _s;
        var offers = s.Shop.ItemOffers;
        for (int i = 0; i < offers.Length; i++)
            if (!offers[i].IsEmpty) _offered[offers[i].Id] = _offered.GetValueOrDefault(offers[i].Id) + 1;
        while (true)
        {
            offers = s.Shop.ItemOffers;
            int best = -1;
            for (int i = 0; i < offers.Length; i++)
            {
                var o = offers[i];
                if (o.IsEmpty || o.Sold || o.Price > s.Gold) continue;
                if (best < 0 || o.Price > offers[best].Price) best = i;
            }
            if (best < 0) return;
            string id = offers[best].Id;
            int price = offers[best].Price;
            if (s.BuyItem(best) != ShopResult.Ok) break;
            _bought[id] = _bought.GetValueOrDefault(id) + 1;
            _goldSpent += price;
        }
        BuyMaps();
    }

    /// <summary>
    /// Items+ (GAMELOGIC §8.7): with the gold left after items, buy any Survey Map on the shelf and read it at once
    /// (maps work in the shop). Other consumables stay unused: the bot has no aim.
    /// </summary>
    private void BuyMaps()
    {
        var s = _s;
        var offers = s.Shop.ConsumableOffers;
        for (int i = 0; i < offers.Length; i++)
        {
            var o = offers[i];
            if (o.IsEmpty || o.Sold || o.Consumable!.Effect != ChainSweep.Core.Consumables.ConsumableEffect.SurveyMap) continue;
            _offered[o.Id] = _offered.GetValueOrDefault(o.Id) + 1;
            if (o.Price > s.Gold || s.Consumables.FirstEmpty() < 0) continue;
            int slot = s.Consumables.FirstEmpty();
            if (s.BuyConsumable(i) != ShopResult.Ok) continue;
            s.UseConsumable(slot, -1, s.NowMs);
            if (s.Consumables[slot] is not null) s.SellConsumable(slot); // already at the top level
            _bought[o.Id] = _bought.GetValueOrDefault(o.Id) + 1;
            _goldSpent += o.Price;
        }
    }

    public void Report(double wallSeconds)
    {
        var ci = CultureInfo.InvariantCulture;
        int n = _o.Runs;
        Console.WriteLine(string.Format(ci, "CHAIN SWEEP sim (M7, full runs): runs={0} seed={1} kit={4} stake={5} shop={2} cashout={3}", n, _o.Seed, _o.ShopPolicy, _o.CashOutPolicy, _setup.KitId, _setup.StakeId));
        Console.WriteLine(string.Format(ci, "  pace: click {0} ms, flag {1} ms, jitter ±{2} ms, stuck +{3} ms; the bot reads Survey Maps in the shop and uses no other consumable", _o.ClickMs, _o.FlagMs, _o.JitterMs, _o.StuckMs));
        Console.WriteLine(string.Format(ci, "Win rate         {0}/{1} ({2:0.0%}) beat the Ante-{3} boss", _wins, n, (double)_wins / n, _winAnte));
        Console.WriteLine(string.Format(ci, "Run ends         out of hearts {0}, full clear below target {1}", _outOfHearts, _belowTarget));
        Console.WriteLine(string.Format(ci, "Boards           {0} played ({1:0.0}/run): {2} full clears, {3} early cash outs", _boards, (double)_boards / n, _fullClears, _earlyCashOuts));
        Console.WriteLine("Ante  reached(final)  boards  lost-here  mean score   score/target");
        for (int a = 1; a <= _winAnte; a++)
        {
            int b = _boardsPlayed[a];
            Console.WriteLine(string.Format(ci, "{0,4}  {1,6} ({2,5:0.0%})  {3,6}  {4,9}  {5,10:N0}   {6,8:0.00}x",
                a, _anteReached[a], (double)_anteReached[a] / n, b, _boardFails[a],
                b == 0 ? 0 : _scoreSum[a] / b, b == 0 ? 0 : _ratioSum[a] / b));
        }
        Console.WriteLine("Event        boards  lost  loss rate  score/target   (the bot remembers every number: Fog/Eclipse don't slow it)");
        var events = new List<string>(_byEvent.Keys);
        events.Sort(StringComparer.Ordinal);
        foreach (var id in events)
        {
            var (boards, lost, ratio) = _byEvent[id];
            Console.WriteLine(string.Format(ci, "  {0,-11} {1,6} {2,5}  {3,8:0.0%}  {4,10:0.00}x", id, boards, lost, (double)lost / boards, ratio / boards));
        }
        Console.WriteLine("Shape        boards  lost  loss rate  score/target");
        foreach (var id in new[] { "rect", "hex" })
        {
            var (boards, lost, ratio) = _byShape.GetValueOrDefault(id);
            Console.WriteLine(string.Format(ci, "  {0,-11} {1,6} {2,5}  {3,8:0.0%}  {4,10:0.00}x", id, boards, lost,
                boards == 0 ? 0 : (double)lost / boards, boards == 0 ? 0 : ratio / boards));
        }
        if (_o.ShopPolicy == "greedy")
        {
            Console.WriteLine(string.Format(ci, "Items bought    {0} total, ${1} spent; pick rate = bought / times offered", Sum(_bought), _goldSpent));
            var ids = new List<string>(_offered.Keys);
            ids.Sort((x, y) => _bought.GetValueOrDefault(y).CompareTo(_bought.GetValueOrDefault(x)));
            foreach (var id in ids)
            {
                int bought = _bought.GetValueOrDefault(id), offered = _offered[id];
                Console.WriteLine(string.Format(ci, "  {0,-16} bought {1,5}  offered {2,5}  pick {3,6:0.0%}  per run {4:0.00}",
                    id, bought, offered, (double)bought / offered, (double)bought / n));
            }
        }
        Console.WriteLine(string.Format(ci, "Wall time        {0:0.00} s", wallSeconds));
    }

    /// <summary>M7: one line per (kit, stake): win rate and where runs ended.</summary>
    public static void Summary(List<RunPlayer> players, Options o, double wallSeconds)
    {
        var ci = CultureInfo.InvariantCulture;
        int n = o.Runs;
        int winAnte = players[0]._winAnte;
        Console.WriteLine(string.Format(ci, "CHAIN SWEEP sim (M7, kits x stakes): runs={0} per row, seed={1} shop={2} cashout={3}", n, o.Seed, o.ShopPolicy, o.CashOutPolicy));
        var head = new System.Text.StringBuilder("kit          stake   win rate  mean ante  hearts-out  below-target  boards/run  final ante:");
        for (int a = 1; a <= winAnte; a++) head.Append(string.Format(ci, "{0,5}", a));
        Console.WriteLine(head);
        foreach (var p in players)
        {
            var sb = new System.Text.StringBuilder();
            for (int a = 1; a <= winAnte; a++) sb.Append(string.Format(ci, "{0,5:0%}", (double)p._anteReached[a] / n));
            Console.WriteLine(string.Format(ci, "{0,-12} {1,-7} {2,8:0.0%}  {3,9:0.00}  {4,10}  {5,12}  {6,10:0.0}  {7,11}{8}",
                p._setup.KitId, p._setup.StakeId, (double)p._wins / n, (double)p._anteSum / n, p._outOfHearts, p._belowTarget,
                (double)p._boards / n, "", sb));
        }
        Console.WriteLine(string.Format(ci, "Wall time        {0:0.00} s", wallSeconds));
    }

    private static int Sum(Dictionary<string, int> d)
    {
        int t = 0;
        foreach (var v in d.Values) t += v;
        return t;
    }
}

internal readonly record struct BoardResult(
    BoardEndReason End, double Score, int MineHits, int Guesses, int MaxCombo, int Actions,
    int Timeouts, int DeadClicks, int LogicHits, int Attempts, double FinalDensity, double FirstDigMs, double SimMs);

internal sealed class Options
{
    public const string Usage =
        "usage: ChainSweep.Sim [--mode run|board] [--runs N] [--seed N] [--shop greedy|none] [--cashout clear|early]\n" +
        "                      [--shape rect|hex] [--size N] [--density D] (board mode; hex: size = radius)\n" +
        "                      [--click-ms MS] [--flag-ms MS] [--jitter-ms MS] [--stuck-ms MS]\n" +
        "                      [--kit ID] [--stake ID|LEVEL|all] [--all-kits] (run mode, M7)\n" +
        "                      [--endless] [--actions N] (M8 Endless Field: N actions per field, default 3000; --runs default 20)";

    public string Mode = "run";
    public string ShopPolicy = "greedy";
    public string CashOutPolicy = "clear";
    public string Shape = "rect";
    public string? Kit;
    public string? Stake;
    public bool AllKits;
    public int Runs = 1000;
    public bool RunsGiven;
    public int Actions = 3000; // Endless: actions per field before the bot ends it
    public ulong Seed = 1;
    public int Size = 16;
    public double Density = 0.2;
    // Bot-only pace (not game rules): ms between a player's actions.
    public double ClickMs = 300;
    public double FlagMs = 250;
    public double JitterMs = 100;
    public double StuckMs = 800;   // extra think time before a subset deduction or a guess

    public static Options Parse(string[] args)
    {
        var o = new Options();
        var ci = CultureInfo.InvariantCulture;
        for (int i = 0; i < args.Length; i++)
        {
            string key = args[i];
            if (key == "--all-kits") { o.AllKits = true; continue; } // a flag: no value
            if (key == "--endless") { o.Mode = "endless"; continue; }
            if (i + 1 >= args.Length) throw new ArgumentException("Missing value for " + key);
            string v = args[++i];
            switch (key)
            {
                case "--mode": o.Mode = v; break;
                case "--kit": o.Kit = v; break;
                case "--stake": o.Stake = v; break;
                case "--shop": o.ShopPolicy = v; break;
                case "--cashout": o.CashOutPolicy = v; break;
                case "--runs": o.Runs = int.Parse(v, ci); o.RunsGiven = true; break;
                case "--actions": o.Actions = int.Parse(v, ci); break;
                case "--seed": o.Seed = ulong.Parse(v, ci); break;
                case "--size": o.Size = int.Parse(v, ci); break;
                case "--shape": o.Shape = v; break;
                case "--density": o.Density = double.Parse(v, ci); break;
                case "--click-ms": o.ClickMs = double.Parse(v, ci); break;
                case "--flag-ms": o.FlagMs = double.Parse(v, ci); break;
                case "--jitter-ms": o.JitterMs = double.Parse(v, ci); break;
                case "--stuck-ms": o.StuckMs = double.Parse(v, ci); break;
                default: throw new ArgumentException("Unknown option " + key);
            }
        }
        if ((o.AllKits || o.Kit is not null || o.Stake is not null) && o.Mode != "run")
            throw new ArgumentException("--kit / --stake / --all-kits need --mode run.");
        if (o.AllKits && o.Kit is not null) throw new ArgumentException("Use --kit or --all-kits, not both.");
        if (o.Shape is not ("rect" or "hex")) throw new ArgumentException("Unknown --shape value.");
        if (o.Runs < 1 || o.Size < (o.Shape == "hex" ? 1 : 4) || o.Density < 0 || o.Density >= 1) throw new ArgumentException("Out-of-range option.");
        if (o.Mode == "endless" && !o.RunsGiven) o.Runs = 20;
        if (o.Actions < 1) throw new ArgumentException("Out-of-range option.");
        if (o.Mode is not ("run" or "board" or "endless") || o.ShopPolicy is not ("greedy" or "none") || o.CashOutPolicy is not ("clear" or "early"))
            throw new ArgumentException("Unknown --mode / --shop / --cashout value.");
        return o;
    }
}

/// <summary>
/// Plays from the visible state only (revealed numbers, flags, defused mines, total mine count):
/// single-cell rules → global mine count → subset rule → lowest-risk guess.
/// </summary>
internal sealed class Bot
{
    private enum Move { None, Dig, Chord, Flag }

    private readonly BoardSession _s;
    private readonly Options _o;
    private readonly Pcg32 _pace;
    private readonly int[] _a = new int[8];
    private readonly int[] _b = new int[8];

    public Bot(BoardSession session, Options options)
    {
        _s = session;
        _o = options;
        _pace = RngStreams.Create(options.Seed, "sim_pace");
    }

    public BoardResult Play(int index)
    {
        _s.ResetRun(); // board mode: every board is independent (fresh hearts)
        if (_o.Shape == "hex") _s.NewHexBoard(_o.Size, _o.Density, _o.Seed, 0, index);
        else _s.NewBoard(_o.Size, _o.Size, _o.Density, _o.Seed, 0, index);
        return PlayBoard(stopAtTarget: null);
    }

    /// <summary>
    /// Plays the session's current board until it ends, or — when <paramref name="stopAtTarget"/> says so — until the
    /// target is reached (the caller then cashes out early).
    /// </summary>
    public BoardResult PlayBoard(Func<bool>? stopAtTarget)
    {
        var s = _s;
        double start = s.NowMs;
        int hits = 0, guesses = 0, actions = 0, timeouts = 0, dead = 0, logicHits = 0;

        int center = s.Grid.CentreCell; // rect or hex: the bot only uses IGrid neighbours from here on
        var sw = Stopwatch.StartNew();
        Count(s.Dig(center, s.NowMs), ref hits, ref timeouts, ref dead);
        sw.Stop();
        double firstDigMs = sw.Elapsed.TotalMilliseconds;
        s.Tick(Delay(_o.ClickMs));
        actions++;

        int cap = s.Board.Count * 4;
        while (s.IsBoardActive && actions < cap)
        {
            if (stopAtTarget is not null && s.TargetReached && stopAtTarget()) break;
            bool stuck = false, guess = false;
            Move m = Sand(out int cell);                   // Sandstorm: re-dig buried tiles first (a scoring action)
            if (m == Move.None) m = SingleCell(out cell);
            if (m == Move.None) m = Global(out cell);
            if (m == Move.None) { stuck = true; m = Subset(out cell); }
            if (m == Move.None) { guess = true; m = Move.Dig; cell = Guess(); }
            if (cell < 0) break; // Flood: every hidden tile is under water and nothing else is known (should not happen)
            if (guess) guesses++;

            double delay = Delay(m == Move.Flag ? _o.FlagMs : _o.ClickMs) + (stuck ? _o.StuckMs : 0);
            double t = s.NowMs + delay;
            int hitsBefore = hits;
            var ev = m switch
            {
                Move.Chord => s.Chord(cell, t),
                Move.Flag => s.Flag(cell, t),
                _ => s.Dig(cell, t),
            };
            Count(ev, ref hits, ref timeouts, ref dead);
            if (!guess && hits > hitsBefore) logicHits += hits - hitsBefore; // must stay 0: deductions are sound
            Count(s.Tick(delay), ref hits, ref timeouts, ref dead);
            actions++;
        }

        var g = s.LastGeneration;
        return new BoardResult(s.EndReason, s.BoardScore.ToDouble(), hits, guesses, s.MaxComboThisBoard, actions,
            timeouts, dead, logicHits, g.Attempts, g.FinalDensity, firstDigMs, s.NowMs - start);
    }

    private double Delay(double baseMs) =>
        Math.Max(1, baseMs + _o.JitterMs * (2 * _pace.NextDouble() - 1));

    private static void Count(ReadOnlySpan<DomainEvent> events, ref int hits, ref int timeouts, ref int dead)
    {
        foreach (var e in events)
        {
            if (e.Kind == DomainEventKind.MineHit) hits++;
            else if (e.Kind == DomainEventKind.DeadClick) dead++;
            else if (e.Kind == DomainEventKind.ComboBroken && e.BreakReason == ComboBreakReason.Timeout) timeouts++;
        }
    }

    // M5: a sand tile hides its number and a Mirage liar shimmers, so neither is used as a clue. The bot remembers
    // every number, so Fog and Eclipse don't change what it knows.
    private bool IsNumber(int c) => _s.Board.IsRevealed(c) && !_s.Board.IsDefused(c) && _s.Board.NumberAt(c) > 0 &&
                                    (_s.Board.FlagsAt(c) & CellFlags.Sand) == 0 && !_s.IsMirageLiar(c);
    private bool IsUnknown(int c) => (_s.Board.FlagsAt(c) & (CellFlags.Revealed | CellFlags.Flagged)) == 0;
    /// <summary>Flood: a hidden tile under water can't be dug (it can still be flagged).</summary>
    private bool Blocked(int c) => (_s.Board.FlagsAt(c) & (CellFlags.Flooded | CellFlags.Revealed)) == CellFlags.Flooded;

    private Move Sand(out int cell)
    {
        var b = _s.Board;
        for (int c = 0; c < b.Count; c++)
            if ((b.FlagsAt(c) & CellFlags.Sand) != 0) { cell = c; return Move.Dig; }
        cell = -1;
        return Move.None;
    }

    private bool AnyDiggable(int[] buf, int len)
    {
        for (int i = 0; i < len; i++) if (!Blocked(buf[i])) return true;
        return false;
    }

    /// <summary>Hidden unflagged neighbours into buf; returns the count. Remaining mines go to need.</summary>
    private int Unknowns(int c, int[] buf, out int need)
    {
        var b = _s.Board;
        int u = 0;
        foreach (int n in b.Grid.Neighbours(c)) if (IsUnknown(n)) buf[u++] = n;
        need = b.NumberAt(c) - b.KnownMinesAround(c);
        return u;
    }

    private Move SingleCell(out int cell)
    {
        var b = _s.Board;
        for (int c = 0; c < b.Count; c++)
        {
            if (!IsNumber(c)) continue;
            int u = Unknowns(c, _a, out int need);
            if (u == 0) continue;
            if (need == 0 && AnyDiggable(_a, u)) { cell = c; return Move.Chord; } // all mines known: chord the rest open
            if (need == u) { cell = _a[0]; return Move.Flag; }    // every unknown is a mine
        }
        cell = -1;
        return Move.None;
    }

    private Move Global(out int cell)
    {
        var b = _s.Board;
        int unknown = 0, known = 0, first = -1;
        for (int c = 0; c < b.Count; c++)
        {
            if (IsUnknown(c)) { unknown++; if (first < 0 || (Blocked(first) && !Blocked(c))) first = c; }
            else if (b.IsFlagged(c) || b.IsDefused(c)) known++;
        }
        int remaining = b.MinesTotal - known;
        cell = first;
        if (unknown == 0) return Move.None;
        if (remaining == 0) return Blocked(first) ? Move.None : Move.Dig;
        if (remaining == unknown) return Move.Flag;
        return Move.None;
    }

    /// <summary>If A's unknowns ⊆ B's unknowns, the difference holds exactly need(B) − need(A) mines.</summary>
    private Move Subset(out int cell)
    {
        var b = _s.Board;
        var grid = b.Grid;
        for (int ca = 0; ca < b.Count; ca++)
        {
            if (!IsNumber(ca)) continue;
            int ua = Unknowns(ca, _a, out int na);
            if (ua == 0) continue;
            // Any B sharing an unknown with A is a neighbour of one of A's unknowns.
            for (int k = 0; k < ua; k++)
            {
                foreach (int cb in grid.Neighbours(_a[k]))
                {
                    if (cb == ca || !IsNumber(cb)) continue;
                    int ub = Unknowns(cb, _b, out int nb);
                    if (ub <= ua || !Contains(_b, ub, _a, ua)) continue;
                    int diffMines = nb - na;
                    int diffCount = ub - ua;
                    if (diffMines != 0 && diffMines != diffCount) continue;
                    for (int j = 0; j < ub; j++)
                    {
                        if (Has(_a, ua, _b[j])) continue;
                        if (diffMines == 0 && Blocked(_b[j])) continue;
                        cell = _b[j];
                        return diffMines == 0 ? Move.Dig : Move.Flag;
                    }
                }
            }
        }
        cell = -1;
        return Move.None;
    }

    private static bool Has(int[] set, int len, int v)
    {
        for (int i = 0; i < len; i++) if (set[i] == v) return true;
        return false;
    }

    private static bool Contains(int[] super, int superLen, int[] sub, int subLen)
    {
        for (int i = 0; i < subLen; i++) if (!Has(super, superLen, sub[i])) return false;
        return true;
    }

    /// <summary>Lowest estimated risk: worst local ratio for frontier cells, global density otherwise.</summary>
    private int Guess()
    {
        var b = _s.Board;
        int unknown = 0, known = 0;
        for (int c = 0; c < b.Count; c++)
        {
            if (IsUnknown(c)) unknown++;
            else if (b.IsFlagged(c) || b.IsDefused(c)) known++;
        }
        double globalRisk = unknown == 0 ? 1 : (double)(b.MinesTotal - known) / unknown;
        int best = -1;
        double bestRisk = double.MaxValue;
        for (int c = 0; c < b.Count; c++)
        {
            if (!IsUnknown(c) || Blocked(c)) continue;
            double risk = -1;
            foreach (int n in b.Grid.Neighbours(c))
            {
                if (!IsNumber(n)) continue;
                int u = Unknowns(n, _a, out int need);
                double r = (double)need / u;
                if (r > risk) risk = r;
            }
            if (risk < 0) risk = globalRisk;
            if (risk < bestRisk) { bestRisk = risk; best = c; }
        }
        return best;
    }
}
