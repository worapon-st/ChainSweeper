using System;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common.Rng;
using ChainSweep.Core.Content;
using ChainSweep.Core.Content.Dto;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Solver;

namespace ChainSweep.Core.Endless;

/// <summary>
/// Endless Field chunk generation with border no-guess (GAMELOGIC §13, ARCHITECTURE §11).
/// <para>
/// A chunk is laid out in two stages, both drawn from its own <c>endless</c> stream Hash64(runSeed, "endless", cx, cy):
/// first its <b>frame</b> (the outer <c>frontierBand</c> + 1 rings, mines placed blind), then its <b>interior</b>, which is
/// re-rolled until the border check passes. The check only needs the chunk itself and its eight neighbours'
/// <i>frames</i>, which are pure functions of their own coordinates, so a chunk never depends on which neighbours were
/// generated first: the field is the same for a seed in any exploration order and on any thread.
/// </para>
/// <para>
/// Border check, per side: a window of the chunk plus the frontier band around it; the neighbour's band on that side is
/// known (safe tiles open, mines known), everything else hidden, and window-rim numbers (whose neighbours lie outside)
/// are no clue. The logic solver (no global mine count: the field is infinite) must prove every safe tile of the
/// chunk. A chunk that passes from all four sides can be cleared from whichever neighbour the player arrives from, so
/// a player who clears chunk by chunk never has to guess. The start chunk must also clear from the start tile.
/// </para>
/// Not thread-safe: use one instance per thread (the buffers are reused). The result does not depend on the instance.
/// </summary>
public sealed class ChunkGenerator
{
    private readonly EndlessTuning _t;
    private readonly int _size, _band, _frame, _win;
    private readonly int _cellsPerChunk;
    private readonly BoardState _window;
    private readonly LogicSolver _solver;
    private readonly bool[] _target;          // window cells of the chunk itself
    private readonly bool[] _unknownNumber;   // window rim: numbers there count tiles outside the window
    private readonly int[] _windowFrame;      // window cell -> frame index (0..8, 4 = the chunk) x cells + local cell
    private readonly bool[][] _frames;        // 3 x 3 chunk frames (index (dy + 1) x 3 + dx + 1)
    private readonly int[] _frameCells;
    private readonly int[] _interiorCells;
    private readonly int[] _candidates;
    private readonly bool[] _startZone;
    private readonly bool[] _best;
    private readonly int[] _marked;
    private readonly int _startLocal;

    public ChunkGenerator(Tuning tuning)
    {
        _t = tuning.Endless;
        _size = _t.ChunkSize;
        _band = _t.FrontierBand;
        // The frame is one ring wider than the known band, so every tile of the neighbours' bands has a fixed number
        // (its neighbours are all frame tiles): the check can prove tiles of a neighbouring band and use their numbers,
        // as a player who works along a border would.
        _frame = _band + 1;
        _win = _size + 2 * _frame;
        _cellsPerChunk = _size * _size;
        var grid = new RectGrid(_win, _win);
        _window = new BoardState(grid);
        _solver = new LogicSolver(grid.Count, grid.MaxDegree, tuning.Solver.MaxEnumerationCells, tuning.Solver.MaxEnumerationNodes);
        _target = new bool[grid.Count];
        _unknownNumber = new bool[grid.Count];
        _windowFrame = new int[grid.Count];
        _marked = new int[grid.Count];
        for (int y = 0; y < _win; y++)
        {
            for (int x = 0; x < _win; x++)
            {
                int c = y * _win + x;
                int lx = x - _frame, ly = y - _frame;
                int fx = ChunkCoord.FloorDiv(lx, _size), fy = ChunkCoord.FloorDiv(ly, _size);
                int local = (ly - fy * _size) * _size + (lx - fx * _size);
                _windowFrame[c] = ((fy + 1) * 3 + fx + 1) * _cellsPerChunk + local;
                _target[c] = fx == 0 && fy == 0;
                _unknownNumber[c] = x == 0 || y == 0 || x == _win - 1 || y == _win - 1;
            }
        }
        _frames = new bool[9][];
        for (int i = 0; i < 9; i++) _frames[i] = new bool[_cellsPerChunk];
        int frameN = 0;
        for (int c = 0; c < _cellsPerChunk; c++) if (Ring(c) < _frame) frameN++;
        _frameCells = new int[frameN];
        _interiorCells = new int[_cellsPerChunk - frameN];
        int f = 0, n = 0;
        for (int c = 0; c < _cellsPerChunk; c++)
        {
            if (Ring(c) < _frame) _frameCells[f++] = c;
            else _interiorCells[n++] = c;
        }
        _candidates = new int[_cellsPerChunk];
        _best = new bool[_cellsPerChunk];
        _startLocal = StartLocal(_size);
        _startZone = new bool[_cellsPerChunk];
        int sx = _startLocal % _size, sy = _startLocal / _size;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                _startZone[(sy + dy) * _size + sx + dx] = true;
    }

    /// <summary>The start tile's local index in chunk (0, 0): its middle (GAMELOGIC §4.2: it and its neighbours are mine-free).</summary>
    public static int StartLocal(int size) => (size / 2) * size + size / 2;

    /// <summary>GAMELOGIC §13: density = 0.13 + 0.002 x chunkDistance, capped at 0.22.</summary>
    public static double Density(EndlessTuning t, ChunkCoord c) => Math.Min(t.DensityMax, t.DensityBase + t.DensityPerChunk * c.Distance);

    /// <summary>GAMELOGIC §13: every 4th chunk holds a cache (one chunk in each 2 x 2 block: both coordinates even).</summary>
    public static bool IsCacheChunk(EndlessTuning t, ChunkCoord c) =>
        Mod(c.X, t.CacheChunkSpacing) == 0 && Mod(c.Y, t.CacheChunkSpacing) == 0;

    private static int Mod(int a, int m) => ((a % m) + m) % m;

    private int Ring(int local)
    {
        int x = local % _size, y = local / _size;
        return Math.Min(Math.Min(x, y), Math.Min(_size - 1 - x, _size - 1 - y));
    }

    /// <summary>Builds the chunk at <paramref name="coord"/> for <paramref name="runSeed"/>. Allocates the result only.</summary>
    public ChunkLayout Generate(ulong runSeed, ChunkCoord coord)
    {
        bool origin = coord.X == 0 && coord.Y == 0;
        double density = Density(_t, coord);
        var rng = Frame(runSeed, coord, _frames[4], density);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var n = new ChunkCoord(coord.X + dx, coord.Y + dy);
                Frame(runSeed, n, _frames[(dy + 1) * 3 + dx + 1], Density(_t, n));
            }
        }

        // The cache tile (gold, safe) is an interior tile picked before the interior mines.
        int cacheCell = -1;
        uint[] rolls = Array.Empty<uint>();
        int cand = 0;
        for (int i = 0; i < _interiorCells.Length; i++)
            if (!origin || !_startZone[_interiorCells[i]]) _candidates[cand++] = _interiorCells[i];
        if (IsCacheChunk(_t, coord) && cand > 0)
        {
            int k = rng.NextInt(cand);
            cacheCell = _candidates[k];
            _candidates[k] = _candidates[--cand];
            var packs = RngStreams.Create(runSeed, RngStreams.Packs, coord.X, coord.Y);
            rolls = new uint[2 * _t.CacheOffers];
            for (int i = 0; i < rolls.Length; i++) rolls[i] = packs.NextUInt();
        }
        int interiorMines = Math.Clamp((int)Math.Round(_interiorCells.Length * density, MidpointRounding.AwayFromZero), 0, cand);

        var centre = _frames[4];
        int required = _t.EntrySidesRequired;
        int bestScore = -1, bestSides = 0, attempts = 0;
        bool accepted = false;
        for (int a = 0; a < _t.MaxAttempts; a++)
        {
            attempts++;
            for (int i = 0; i < _interiorCells.Length; i++) centre[_interiorCells[i]] = false;
            for (int i = 0; i < interiorMines; i++)
            {
                int j = i + rng.NextInt(cand - i);
                (_candidates[i], _candidates[j]) = (_candidates[j], _candidates[i]);
                centre[_candidates[i]] = true;
            }
            BuildWindow();
            bool startOk = !origin || CheckStart();
            int sides = startOk ? CountSides(required) : 0;
            int score = (startOk ? 8 : 0) + sides;
            if (score > bestScore)
            {
                bestScore = score;
                bestSides = sides;
                Array.Copy(centre, _best, _cellsPerChunk);
            }
            if (startOk && sides >= required)
            {
                accepted = true;
                break;
            }
        }
        if (!accepted)
        {
            Array.Copy(_best, centre, _cellsPerChunk);
            BuildWindow();
        }

        var mines = new bool[_cellsPerChunk];
        var numbers = new byte[_cellsPerChunk];
        int mineCount = 0;
        for (int y = 0; y < _size; y++)
        {
            for (int x = 0; x < _size; x++)
            {
                int local = y * _size + x;
                mines[local] = centre[local];
                if (mines[local]) mineCount++;
                numbers[local] = (byte)_window.NumberAt((y + _frame) * _win + x + _frame);
            }
        }
        return new ChunkLayout(coord, mines, numbers, cacheCell, rolls, density, mineCount, attempts, bestSides, !accepted);
    }

    /// <summary>
    /// Stage 1: the chunk's frame (its outer frontierBand + 1 rings), from its own stream. Returns the stream so the interior
    /// continues from it. A neighbour's frame is rebuilt the same way, so it never depends on that neighbour existing.
    /// </summary>
    private Pcg32 Frame(ulong runSeed, ChunkCoord c, bool[] outMines, double density)
    {
        var rng = RngStreams.Create(runSeed, RngStreams.Endless, c.X, c.Y);
        Array.Clear(outMines);
        bool origin = c.X == 0 && c.Y == 0;
        int n = 0;
        for (int i = 0; i < _frameCells.Length; i++)
            if (!origin || !_startZone[_frameCells[i]]) _candidates[n++] = _frameCells[i];
        int count = Math.Clamp((int)Math.Round(_frameCells.Length * density, MidpointRounding.AwayFromZero), 0, n);
        for (int i = 0; i < count; i++)
        {
            int j = i + rng.NextInt(n - i);
            (_candidates[i], _candidates[j]) = (_candidates[j], _candidates[i]);
            outMines[_candidates[i]] = true;
        }
        return rng;
    }

    private void BuildWindow()
    {
        _window.ResetCells();
        for (int c = 0; c < _windowFrame.Length; c++)
        {
            int v = _windowFrame[c];
            if (_frames[v / _cellsPerChunk][v % _cellsPerChunk]) _window.PlaceMine(c);
        }
        _window.ComputeNumbers();
        _window.IsGenerated = true;
    }

    /// <summary>Sides passed, in W, E, N, S order; stops once <paramref name="required"/> can no longer be met.</summary>
    private int CountSides(int required)
    {
        int passed = 0;
        for (int side = 0; side < 4; side++)
        {
            if (CheckSide(side)) passed++;
            else if (passed + (3 - side) < required) break;
        }
        return passed;
    }

    private bool CheckSide(int side)
    {
        int n = 0;
        for (int i = 0; i < _size; i++)
        {
            for (int d = 0; d < _band; d++)
            {
                int x, y, o = _frame - _band; // the band is the strip next to the chunk, inside the window margin
                switch (side)
                {
                    case 0: x = o + d; y = _frame + i; break;                  // west neighbour's band
                    case 1: x = _frame + _size + d; y = _frame + i; break;     // east
                    case 2: x = _frame + i; y = o + d; break;                  // north
                    default: x = _frame + i; y = _frame + _size + d; break;    // south
                }
                int c = y * _win + x;
                _window.SetFlag(c, _window.IsMine(c) ? CellFlags.Revealed | CellFlags.Defused : CellFlags.Revealed);
                _marked[n++] = c;
            }
        }
        bool ok = _solver.CanClearRegion(_window, _target, _unknownNumber);
        for (int i = 0; i < n; i++) _window.ClearFlag(_marked[i], CellFlags.Revealed | CellFlags.Defused);
        return ok;
    }

    private bool CheckStart()
    {
        int sx = _startLocal % _size + _frame, sy = _startLocal / _size + _frame;
        int c = sy * _win + sx;
        _window.SetFlag(c, CellFlags.Revealed);
        bool ok = _solver.CanClearRegion(_window, _target, _unknownNumber);
        _window.ClearFlag(c, CellFlags.Revealed);
        return ok;
    }
}
