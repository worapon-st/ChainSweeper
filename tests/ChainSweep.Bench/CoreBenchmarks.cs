using BenchmarkDotNet.Attributes;
using ChainSweep.Core;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Content;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Scoring;

namespace ChainSweep.Bench;

/// <summary>Shared setup: 16×16 at 20% (the ARCHITECTURE.md §12.1 reference board).</summary>
internal static class Setup
{
    public const int Size = 16;
    public const double Density = 0.2;
    public const int Center = (Size / 2) * Size + Size / 2;
    public static readonly Tuning Tuning = Tuning.LoadDefault();
    public static readonly ContentDb Content = ContentDb.LoadDefault();
}

/// <summary>No-guess generation (mine placement + numbers + solver, retries included), one board per op.</summary>
[MemoryDiagnoser]
public class GenerationBenchmarks
{
    private RectGrid _grid = null!;
    private BoardState _board = null!;
    private Generator _generator = null!;
    private Pcg32 _rng = null!;

    [GlobalSetup]
    public void GlobalSetup()
    {
        _grid = new RectGrid(Setup.Size, Setup.Size);
        _board = new BoardState(_grid);
        _generator = new Generator(_grid.Count, _grid.MaxDegree, Setup.Tuning);
        _rng = RngStreams.ForBoard(12345, 0, 0); // one stream: every op is a different board
    }

    [Benchmark]
    public int Generate16x16NoGuess() =>
        _generator.Generate(_board, Setup.Density, Setup.Center, _rng).Attempts;
}

/// <summary>Full CanClearFrom on pre-generated no-guess boards (Core has no incremental entry point yet).</summary>
[MemoryDiagnoser]
public class SolverBenchmarks
{
    private const int BoardCount = 64;
    private readonly BoardState[] _boards = new BoardState[BoardCount];
    private Generator _generator = null!;
    private int _i;

    [GlobalSetup]
    public void GlobalSetup()
    {
        var grid = new RectGrid(Setup.Size, Setup.Size);
        _generator = new Generator(grid.Count, grid.MaxDegree, Setup.Tuning);
        var rng = RngStreams.ForBoard(777, 0, 0);
        for (int i = 0; i < BoardCount; i++)
        {
            _boards[i] = new BoardState(grid);
            _generator.Generate(_boards[i], Setup.Density, Setup.Center, rng);
        }
    }

    [Benchmark]
    public bool CanClearFrom16x16() =>
        _generator.Solver.CanClearFrom(_boards[_i++ & (BoardCount - 1)], Setup.Center);
}

/// <summary>
/// One player dig through BoardSession: reveal + cascade + Chips × Mult scoring + events.
/// Each op runs on its own freshly prepared session (first dig already done in IterationSetup, so no
/// generation is measured); the target is a hidden safe 0 when one exists, so a cascade is included.
/// </summary>
[MemoryDiagnoser]
[InvocationCount(Sessions)]
[IterationCount(15)] // IterationSetup mode: short iterations, so take more of them
public class DigBenchmarks
{
    private const int Sessions = 2048;
    private readonly BoardSession[] _sessions = new BoardSession[Sessions];
    private readonly int[] _targets = new int[Sessions];
    private ulong _seed;
    private int _i;

    [IterationSetup]
    public void IterationSetup()
    {
        _i = 0;
        for (int s = 0; s < Sessions; s++)
        {
            var session = _sessions[s] ??= new BoardSession(Setup.Tuning, Setup.Content);
            session.ResetRun();
            session.SetItem(0, "shovel");
            session.SetItem(1, "metronome");
            session.SetItem(2, "hot_streak");
            session.NewBoard(Setup.Size, Setup.Size, Setup.Density, ++_seed);
            session.Dig(Setup.Center, 0);
            _targets[s] = PickTarget(session.Board);
        }
    }

    private static int PickTarget(BoardState b)
    {
        int fallback = -1;
        for (int c = 0; c < b.Count; c++)
        {
            if (!b.IsHidden(c) || b.IsMine(c)) continue;
            if (b.NumberAt(c) == 0) return c;
            if (fallback < 0) fallback = c;
        }
        return fallback;
    }

    [Benchmark]
    public int DigCascadeScore16x16()
    {
        int i = _i++;
        int target = _targets[i];
        return target < 0 ? 0 : _sessions[i].Dig(target, 1).Length;
    }
}

/// <summary>ScorePipeline alone: one action with 1 direct + 40 cascade cells, with 0, 3 and 5 items.</summary>
[MemoryDiagnoser]
public class ScoringBenchmarks
{
    private readonly ActionContext _ctx = new();
    private ScorePipeline _pipeline = null!;
    private BoardSession _withItems = null!;
    private BoardSession _noItems = null!;
    private BoardSession _fiveItems = null!;
    private ChainSweep.Core.Consumables.ConsumableDef _doubleDown = null!;
    private Ledger _ledger = null!;
    private int[] _cells = null!;

    [GlobalSetup]
    public void GlobalSetup()
    {
        _pipeline = new ScorePipeline(Setup.Tuning.Scoring);
        _ledger = new Ledger(8 + Setup.Tuning.Items.SlotCount * 4);

        _noItems = new BoardSession(Setup.Tuning, Setup.Content);
        _noItems.NewBoard(Setup.Size, Setup.Size, Setup.Density, 99);
        _noItems.Dig(Setup.Center, 0);

        _withItems = new BoardSession(Setup.Tuning, Setup.Content);
        _withItems.SetItem(0, "shovel");
        _withItems.SetItem(1, "metronome");
        _withItems.SetItem(2, "hot_streak");

        // Five conditional/scaling items + a pending Double Down: the most rows one action can produce in M3.
        _fiveItems = new BoardSession(Setup.Tuning, Setup.Content);
        _fiveItems.SetItem(0, "shovel");
        _fiveItems.SetItem(1, "big_numbers");
        _fiveItems.SetItem(2, "metronome");
        _fiveItems.SetItem(3, "pair_up");
        _fiveItems.SetItem(4, "hot_streak");
        _doubleDown = Setup.Content.Consumable("double_down");

        var board = _noItems.Board;
        _cells = new int[41];
        int n = 0;
        for (int c = 0; c < board.Count && n < _cells.Length; c++)
            if (!board.IsMine(c)) _cells[n++] = c;
        _ctx.Set(ActionKind.Dig, board, _cells, 1, n - 1, 12);
    }

    [Benchmark(Baseline = true)]
    public BigScore ScoreNoItems() => _pipeline.Score(_ctx, _noItems.Slots, _ledger);

    [Benchmark]
    public BigScore ScoreThreeItems() => _pipeline.Score(_ctx, _withItems.Slots, _ledger);

    [Benchmark]
    public BigScore ScoreFiveItemsDoubleDown() => _pipeline.Score(_ctx, _fiveItems.Slots, _ledger, _doubleDown);
}

/// <summary>
/// Tick with an event active (M5): a 60 fps frame tick on a played 16×16 board. Sandstorm gusts every 15 s of game
/// time (every ~900 ticks) and warns 2 s before, so the mean includes the gusts; Fog/Eclipse add the Visibility mask
/// the renderer asks for each frame.
/// </summary>
[MemoryDiagnoser]
public class EventTickBenchmarks
{
    private BoardSession _sandstorm = null!;
    private BoardSession _fog = null!;
    private BoardSession _eclipse = null!;
    private int _cursor;

    private static BoardSession Make(string id)
    {
        var s = new BoardSession(Setup.Tuning, Setup.Content);
        s.NewBoard(Setup.Size, Setup.Size, Setup.Density, 4242);
        s.SetEvent(id);
        s.Dig(Setup.Center, 0);
        return s;
    }

    [GlobalSetup]
    public void GlobalSetup()
    {
        _sandstorm = Make("sandstorm");
        _fog = Make("fog");
        _eclipse = Make("eclipse");
    }

    [Benchmark(Baseline = true)]
    public int TickSandstorm16x16() => _sandstorm.Tick(16.6).Length;

    [Benchmark]
    public int TickFogWithVisibility16x16()
    {
        _cursor = (_cursor + 1) & 255;
        int n = _fog.Tick(16.6).Length;
        return n + (_fog.Visibility(_cursor)!.ShowsNumber(_cursor) ? 1 : 0);
    }

    [Benchmark]
    public int TickEclipseWithVisibility16x16()
    {
        _cursor = (_cursor + 1) & 255;
        int n = _eclipse.Tick(16.6).Length;
        return n + (_eclipse.Visibility(_cursor)!.ShowsNumber(_cursor) ? 1 : 0);
    }
}

/// <summary>
/// One Aftershock shift (GAMELOGIC §10.2): a tick that crosses the 30 s cooldown, so it builds the (mine, tile)
/// pairs, moves a mine and re-runs the solver from the visible state (up to `attempts` times). Each op uses its own
/// prepared session (first dig done in IterationSetup).
/// </summary>
[MemoryDiagnoser]
[InvocationCount(Sessions)]
[IterationCount(15)]
public class AftershockBenchmarks
{
    private const int Sessions = 1024;
    private readonly BoardSession[] _sessions = new BoardSession[Sessions];
    private ulong _seed;
    private int _i;

    [IterationSetup]
    public void IterationSetup()
    {
        _i = 0;
        for (int s = 0; s < Sessions; s++)
        {
            var session = _sessions[s] ??= new BoardSession(Setup.Tuning, Setup.Content);
            session.ResetRun();
            session.NewBoard(Setup.Size, Setup.Size, Setup.Density, ++_seed);
            session.SetEvent("aftershock");
            session.Dig(Setup.Center, session.NowMs);
            session.SetCursor(Setup.Center, session.NowMs);
        }
    }

    [Benchmark]
    public int AftershockShift16x16() => _sessions[_i++].Tick(30_000).Length;
}

/// <summary>
/// M6 hex boards (GAMELOGIC §4.1): the largest run hex board, radius 8 (217 tiles, degree 6), at the Ante 8 hex
/// density (21%) and The Hive's capped 23%. Generation, one dig + cascade + score, a frame tick with Sandstorm, Fog
/// with its Visibility mask, and one Aftershock shift.
/// </summary>
[MemoryDiagnoser]
public class HexGenerationBenchmarks
{
    public const int Radius = 8;
    private HexGrid _grid = null!;
    private BoardState _board = null!;
    private Generator _generator = null!;
    private Pcg32 _rng = null!;

    [GlobalSetup]
    public void GlobalSetup()
    {
        _grid = new HexGrid(Radius);
        _board = new BoardState(_grid);
        _generator = new Generator(_grid.Count, _grid.MaxDegree, Setup.Tuning);
        _rng = RngStreams.ForBoard(12345, 0, 0);
    }

    [Benchmark(Baseline = true)]
    public int GenerateHexR8At21NoGuess() => _generator.Generate(_board, 0.21, _grid.CentreCell, _rng).Attempts;

    [Benchmark]
    public int GenerateHexR8At23NoGuess() => _generator.Generate(_board, 0.23, _grid.CentreCell, _rng).Attempts;
}

/// <summary>One dig + cascade + score on a played hex R8 board (as <see cref="DigBenchmarks"/>).</summary>
[MemoryDiagnoser]
[InvocationCount(Sessions)]
[IterationCount(15)]
public class HexDigBenchmarks
{
    private const int Sessions = 2048;
    private readonly BoardSession[] _sessions = new BoardSession[Sessions];
    private readonly int[] _targets = new int[Sessions];
    private ulong _seed;
    private int _i;

    [IterationSetup]
    public void IterationSetup()
    {
        _i = 0;
        for (int s = 0; s < Sessions; s++)
        {
            var session = _sessions[s] ??= new BoardSession(Setup.Tuning, Setup.Content);
            session.ResetRun();
            session.SetItem(0, "shovel");
            session.SetItem(1, "hex_key");
            session.SetItem(2, "hot_streak");
            session.NewHexBoard(HexGenerationBenchmarks.Radius, 0.21, ++_seed);
            session.Dig(session.Grid.CentreCell, 0);
            _targets[s] = PickTarget(session.Board);
        }
    }

    private static int PickTarget(BoardState b)
    {
        int fallback = -1;
        for (int c = 0; c < b.Count; c++)
        {
            if (!b.IsHidden(c) || b.IsMine(c)) continue;
            if (b.NumberAt(c) == 0) return c;
            if (fallback < 0) fallback = c;
        }
        return fallback;
    }

    [Benchmark]
    public int DigCascadeScoreHexR8()
    {
        int i = _i++;
        int target = _targets[i];
        return target < 0 ? 0 : _sessions[i].Dig(target, 1).Length;
    }
}

/// <summary>Frame ticks with an event on a played hex R8 board (as <see cref="EventTickBenchmarks"/>).</summary>
[MemoryDiagnoser]
public class HexEventTickBenchmarks
{
    private BoardSession _sandstorm = null!;
    private BoardSession _fog = null!;
    private int _cursor;

    private static BoardSession Make(string id)
    {
        var s = new BoardSession(Setup.Tuning, Setup.Content);
        s.NewHexBoard(HexGenerationBenchmarks.Radius, 0.21, 4242);
        s.SetEvent(id);
        s.Dig(s.Grid.CentreCell, 0);
        return s;
    }

    [GlobalSetup]
    public void GlobalSetup()
    {
        _sandstorm = Make("sandstorm");
        _fog = Make("fog");
    }

    [Benchmark(Baseline = true)]
    public int TickSandstormHexR8() => _sandstorm.Tick(16.6).Length;

    [Benchmark]
    public int TickFogWithVisibilityHexR8()
    {
        _cursor = (_cursor + 1) % 217;
        int n = _fog.Tick(16.6).Length;
        return n + (_fog.Visibility(_cursor)!.ShowsNumber(_cursor) ? 1 : 0);
    }
}

/// <summary>One Aftershock shift on hex R8 (as <see cref="AftershockBenchmarks"/>).</summary>
[MemoryDiagnoser]
[InvocationCount(Sessions)]
[IterationCount(15)]
public class HexAftershockBenchmarks
{
    private const int Sessions = 1024;
    private readonly BoardSession[] _sessions = new BoardSession[Sessions];
    private ulong _seed;
    private int _i;

    [IterationSetup]
    public void IterationSetup()
    {
        _i = 0;
        for (int s = 0; s < Sessions; s++)
        {
            var session = _sessions[s] ??= new BoardSession(Setup.Tuning, Setup.Content);
            session.ResetRun();
            session.NewHexBoard(HexGenerationBenchmarks.Radius, 0.21, ++_seed);
            session.SetEvent("aftershock");
            session.Dig(session.Grid.CentreCell, session.NowMs);
            session.SetCursor(session.Grid.CentreCell, session.NowMs);
        }
    }

    [Benchmark]
    public int AftershockShiftHexR8() => _sessions[_i++].Tick(30_000).Length;
}
