using System;
using ChainSweep.Core.Board;
using ChainSweep.Core.Grid;

namespace ChainSweep.Core.Solver;

/// <summary>
/// No-guess checker (ARCHITECTURE.md §10.2). Simulates a perfect logical player from a start reveal:
/// single-cell rules, subset rule, then exact enumeration of small frontier components combined with
/// the global mine count. Every deduction is sound; when in doubt it reports "not clearable"
/// (conservative), which keeps the no-guess guarantee.
/// All buffers are allocated once in the constructor.
/// </summary>
public sealed class LogicSolver
{
    private const byte Unknown = 0;
    private const byte Safe = 1;
    private const byte KnownMine = 2;

    private readonly int _cellCount;
    private readonly int _maxDegree;
    private readonly int _maxEnumCells;
    private readonly int _maxNodes;

    private readonly byte[] _st;
    private readonly int[] _stack;

    // Enumeration pass buffers.
    private readonly int[] _cellStamp;      // frontier membership per pass
    private readonly int[] _consStamp;      // constraint membership per component
    private readonly int[] _consIndex;      // local constraint index per cell
    private readonly int[] _frontier;       // all component cells, concatenated
    private readonly int[] _compOffset;
    private readonly int[] _compLen;
    private readonly uint[] _compCounts;    // bit c: some solution uses c mines
    private readonly bool[] _compEnumerated;
    private readonly uint[] _mineMask;      // per cell: bit c if mine in a solution with c mines
    private readonly uint[] _safeMask;
    private readonly int[] _consCells;
    private readonly int[] _need;
    private readonly int[] _cur;
    private readonly int[] _rem;
    private readonly int[] _cellCons;       // [localCell * maxDegree + t] -> local constraint
    private readonly int[] _cellConsCount;
    private readonly byte[] _assign;        // per local cell: 1 = mine in the current branch
    private readonly int[] _deductCells;
    private readonly byte[] _deductKind;
    private int _stampValue;

    // Per-run state.
    private BoardState _board = null!;
    private IGrid _grid = null!;
    private int _safeRevealed;
    private int _safeTotal;
    private int _knownMines;
    private int _unknownCount;
    private bool[]? _numberUnknown; // Mirage: revealed cells whose number is not a clue (null = all are)
    private bool[]? _target;        // region mode (Endless chunks): only these cells must be cleared
    private int _targetLeft;        // region mode: safe target cells not yet proven safe
    private bool _useMineCount = true; // false in region mode: an infinite field has no global mine count

    // Per-component enumeration state.
    private int _compBase;
    private int _compSize;
    private long _nodes;
    private bool _aborted;
    private uint _countsMask;

    public LogicSolver(int cellCount, int maxDegree, int maxEnumerationCells, int maxEnumerationNodes)
    {
        if (maxEnumerationCells < 1 || maxEnumerationCells > 30)
            throw new ArgumentOutOfRangeException(nameof(maxEnumerationCells), "Must be 1..30 (count bitmask).");
        _cellCount = cellCount;
        _maxDegree = maxDegree;
        _maxEnumCells = maxEnumerationCells;
        _maxNodes = maxEnumerationNodes;

        _st = new byte[cellCount];
        _stack = new int[cellCount];
        _cellStamp = new int[cellCount];
        _consStamp = new int[cellCount];
        _consIndex = new int[cellCount];
        _frontier = new int[cellCount];
        _compOffset = new int[cellCount];
        _compLen = new int[cellCount];
        _compCounts = new uint[cellCount];
        _compEnumerated = new bool[cellCount];
        _mineMask = new uint[cellCount];
        _safeMask = new uint[cellCount];
        _consCells = new int[cellCount];
        _need = new int[cellCount];
        _cur = new int[cellCount];
        _rem = new int[cellCount];
        _cellCons = new int[maxEnumerationCells * maxDegree];
        _cellConsCount = new int[maxEnumerationCells];
        _assign = new byte[maxEnumerationCells];
        _deductCells = new int[cellCount];
        _deductKind = new byte[cellCount];
    }

    public int CellCount => _cellCount;

    /// <summary>Count of deductions that contradicted the real layout (must stay 0; checked by tests).</summary>
    internal int SoundnessViolations { get; private set; }

    /// <summary>
    /// True if a logical player who digs <paramref name="startCell"/> first can reveal every safe cell
    /// without guessing. The board must be generated (mines placed, numbers computed).
    /// </summary>
    public bool CanClearFrom(BoardState board, int startCell)
    {
        if (board.Count != _cellCount) throw new ArgumentException("Solver sized for a different board.", nameof(board));
        if (board.IsMine(startCell)) return false;
        Begin(board, null);
        Reveal(startCell);
        return Solve();
    }

    /// <summary>
    /// True if a logical player who knows exactly what the board shows now (revealed tiles and their numbers, defused
    /// mines, the mine count; player flags are not trusted) can reveal every remaining safe cell without guessing.
    /// Aftershock re-checks this after moving a mine (GAMELOGIC §10.3). <paramref name="numberUnknown"/> marks revealed
    /// cells whose number is not a clue (Mirage: "the solver check treats them as unknown"); null = every number counts.
    /// </summary>
    public bool CanClearFromState(BoardState board, bool[]? numberUnknown = null)
    {
        if (board.Count != _cellCount) throw new ArgumentException("Solver sized for a different board.", nameof(board));
        if (!board.IsGenerated) return true;
        Begin(board, numberUnknown);
        for (int c = 0; c < _cellCount; c++)
        {
            CellFlags f = board.FlagsAt(c);
            if ((f & CellFlags.Defused) != 0) MarkMine(c);
        }
        for (int c = 0; c < _cellCount; c++)
        {
            CellFlags f = board.FlagsAt(c);
            if ((f & (CellFlags.Revealed | CellFlags.Defused)) == CellFlags.Revealed) Reveal(c);
        }
        return Solve();
    }

    /// <summary>
    /// True if a logical player who knows what the board shows now (as <see cref="CanClearFromState"/>) can prove at
    /// least one hidden tile safe. False means every remaining dig is a guess: the Gambler Kit's "forced guess"
    /// (GAMELOGIC §12). Allocation-free.
    /// </summary>
    public bool HasSafeDeduction(BoardState board)
    {
        if (board.Count != _cellCount) throw new ArgumentException("Solver sized for a different board.", nameof(board));
        if (!board.IsGenerated) return true;
        Begin(board, null);
        for (int c = 0; c < _cellCount; c++)
            if ((board.FlagsAt(c) & CellFlags.Defused) != 0) MarkMine(c);
        for (int c = 0; c < _cellCount; c++)
        {
            CellFlags f = board.FlagsAt(c);
            if ((f & (CellFlags.Revealed | CellFlags.Defused)) == CellFlags.Revealed) Reveal(c);
        }
        int known = _safeRevealed;
        if (known >= _safeTotal) return false;
        while (true)
        {
            bool progress = SingleCellPass() || SubsetPass() || EnumeratePass();
            if (_safeRevealed > known) return true;
            if (!progress) return false;
        }
    }

    /// <summary>
    /// A hidden tile a logical player can prove safe from what the board shows now (as <see cref="HasSafeDeduction"/>),
    /// or −1 if every remaining dig is a guess. The Compass tool (GAMELOGIC §8.9). Allocation-free.
    /// </summary>
    public int FindSafeCell(BoardState board)
    {
        if (!HasSafeDeduction(board)) return -1;
        for (int c = 0; c < _cellCount; c++)
            if (_st[c] == Safe && board.IsHidden(c) && !board.IsFlagged(c)) return c;
        for (int c = 0; c < _cellCount; c++)
            if (_st[c] == Safe && board.IsHidden(c)) return c;
        return -1;
    }

    /// <summary>
    /// Region check for Endless chunks (GAMELOGIC §13, ARCHITECTURE §11): true if a logical player who knows what the
    /// board shows now (revealed tiles, defused mines; flags not trusted) can prove every safe cell marked in
    /// <paramref name="target"/> safe without guessing. The board is a window of an infinite field, so there is no
    /// global mine count; cells outside the target may stay unknown. <paramref name="numberUnknown"/> marks revealed
    /// cells whose number is not a clue (window rims whose neighbours lie outside it).
    /// </summary>
    public bool CanClearRegion(BoardState board, bool[] target, bool[]? numberUnknown)
    {
        if (board.Count != _cellCount) throw new ArgumentException("Solver sized for a different board.", nameof(board));
        if (target is null || target.Length < _cellCount) throw new ArgumentException("Target mask too small.", nameof(target));
        Begin(board, numberUnknown);
        _useMineCount = false;
        _target = target;
        _targetLeft = 0;
        for (int c = 0; c < _cellCount; c++)
            if (target[c] && !board.IsMine(c)) _targetLeft++;
        try
        {
            for (int c = 0; c < _cellCount; c++)
                if ((board.FlagsAt(c) & CellFlags.Defused) != 0) MarkMine(c);
            for (int c = 0; c < _cellCount; c++)
            {
                CellFlags f = board.FlagsAt(c);
                if ((f & (CellFlags.Revealed | CellFlags.Defused)) == CellFlags.Revealed) Reveal(c);
            }
            return Solve();
        }
        finally
        {
            _target = null;
            _useMineCount = true;
        }
    }

    private void Begin(BoardState board, bool[]? numberUnknown)
    {
        _board = board;
        _grid = board.Grid;
        _numberUnknown = numberUnknown;
        Array.Clear(_st);
        _unknownCount = _cellCount;
        _safeTotal = _cellCount - board.MinesTotal;
        _safeRevealed = 0;
        _knownMines = 0;
    }

    private int Remaining => _target is null ? _safeTotal - _safeRevealed : _targetLeft;

    private bool Solve()
    {
        while (Remaining > 0)
        {
            if (SingleCellPass()) continue;
            if (SubsetPass()) continue;
            if (EnumeratePass()) continue;
            return false;
        }
        return true;
    }

    /// <summary>A safe cell whose number is a usable constraint (not a 0, not a Mirage liar).</summary>
    private bool IsClue(int c) => _st[c] == Safe && _board.NumberAt(c) != 0 && (_numberUnknown is null || !_numberUnknown[c]);

    private void Reveal(int c)
    {
        if (_st[c] != Unknown) return;
        if (_board.IsMine(c)) SoundnessViolations++; // must never happen
        _st[c] = Safe;
        _safeRevealed++;
        _unknownCount--;
        if (_target is not null && _target[c]) _targetLeft--;
        int sp = 0;
        _stack[sp++] = c;
        while (sp > 0)
        {
            int x = _stack[--sp];
            // A number that is not a clue (Mirage liar, window rim) is not a known 0 either: no flood from it.
            if (_board.NumberAt(x) != 0 || (_numberUnknown is not null && _numberUnknown[x])) continue;
            foreach (int n in _grid.Neighbours(x))
            {
                if (_st[n] != Unknown) continue;
                _st[n] = Safe;
                _safeRevealed++;
                _unknownCount--;
                if (_target is not null && _target[n]) _targetLeft--;
                _stack[sp++] = n;
            }
        }
    }

    private void MarkMine(int c)
    {
        if (_st[c] != Unknown) return;
        if (!_board.IsMine(c)) SoundnessViolations++; // must never happen
        _st[c] = KnownMine;
        _knownMines++;
        _unknownCount--;
    }

    private void CountAround(int c, out int unknown, out int need)
    {
        int u = 0, m = 0;
        foreach (int n in _grid.Neighbours(c))
        {
            byte s = _st[n];
            if (s == Unknown) u++;
            else if (s == KnownMine) m++;
        }
        unknown = u;
        need = _board.NumberAt(c) - m;
    }

    private bool SingleCellPass()
    {
        bool progress = false;
        for (int c = 0; c < _cellCount; c++)
        {
            if (!IsClue(c)) continue;
            CountAround(c, out int unknown, out int need);
            if (unknown == 0) continue;
            if (need == 0)
            {
                foreach (int n in _grid.Neighbours(c))
                    if (_st[n] == Unknown) Reveal(n);
                progress = true;
            }
            else if (need == unknown)
            {
                foreach (int n in _grid.Neighbours(c))
                    if (_st[n] == Unknown) MarkMine(n);
                progress = true;
            }
        }
        return progress;
    }

    private bool IsNeighbour(int a, int b)
    {
        foreach (int n in _grid.Neighbours(a))
            if (n == b) return true;
        return false;
    }

    /// <summary>Subset rule: if unknowns(A) ⊆ unknowns(B), the difference holds need(B) − need(A) mines.</summary>
    private bool SubsetPass()
    {
        bool progress = false;
        for (int a = 0; a < _cellCount; a++)
        {
            if (!IsClue(a)) continue;
            CountAround(a, out int unkA, out int needA);
            if (unkA == 0) continue;

            bool changed = false;
            foreach (int u in _grid.Neighbours(a))
            {
                if (_st[u] != Unknown) continue;
                foreach (int b in _grid.Neighbours(u))
                {
                    if (b == a || !IsClue(b)) continue;
                    CountAround(b, out int unkB, out int needB);
                    if (unkB <= unkA) continue;

                    bool subset = true;
                    foreach (int x in _grid.Neighbours(a))
                    {
                        if (_st[x] == Unknown && !IsNeighbour(b, x))
                        {
                            subset = false;
                            break;
                        }
                    }
                    if (!subset) continue;

                    int diffMines = needB - needA;
                    int diffCount = unkB - unkA;
                    if (diffMines != 0 && diffMines != diffCount) continue;
                    foreach (int x in _grid.Neighbours(b))
                    {
                        if (_st[x] != Unknown || IsNeighbour(a, x)) continue;
                        if (diffMines == 0) Reveal(x);
                        else MarkMine(x);
                    }
                    changed = true;
                    break;
                }
                if (changed) break;
            }
            if (changed) progress = true;
        }
        return progress;
    }

    private bool EnumeratePass()
    {
        int stamp = NextStamp();
        int frontierLen = 0;
        int compCount = 0;

        for (int start = 0; start < _cellCount; start++)
        {
            if (_st[start] != Unknown || _cellStamp[start] == stamp || !HasSafeNeighbour(start)) continue;

            // Gather the component: unknown cells linked through shared constraints (BFS).
            int compBase = frontierLen;
            int consCount = 0;
            _cellStamp[start] = stamp;
            _frontier[frontierLen++] = start;
            for (int qi = compBase; qi < frontierLen; qi++)
            {
                int x = _frontier[qi];
                foreach (int k in _grid.Neighbours(x))
                {
                    if (_st[k] != Safe || _consStamp[k] == stamp) continue;
                    if (_numberUnknown is not null && _numberUnknown[k]) continue;
                    _consStamp[k] = stamp;
                    _consIndex[k] = consCount;
                    _consCells[consCount++] = k;
                    foreach (int m in _grid.Neighbours(k))
                    {
                        if (_st[m] != Unknown || _cellStamp[m] == stamp) continue;
                        _cellStamp[m] = stamp;
                        _frontier[frontierLen++] = m;
                    }
                }
            }

            int size = frontierLen - compBase;
            _compOffset[compCount] = compBase;
            _compLen[compCount] = size;
            _compEnumerated[compCount] = size <= _maxEnumCells && EnumerateComponent(compBase, size, consCount);
            if (_compEnumerated[compCount]) _compCounts[compCount] = _countsMask;
            compCount++;
        }

        // Region mode (an infinite field): no global mine count, only each component's own solutions.
        if (!_useMineCount) return ApplyLocalDeductions(compCount);

        // Global mine-count constraint across components (relaxed to ranges: sound, possibly incomplete).
        int remainingMines = _board.MinesTotal - _knownMines;
        int interior = _unknownCount - frontierLen;
        int sumMin = 0, sumMax = 0;
        for (int k = 0; k < compCount; k++)
        {
            if (_compEnumerated[k])
            {
                sumMin += LowestBit(_compCounts[k]);
                sumMax += HighestBit(_compCounts[k]);
            }
            else
            {
                sumMax += _compLen[k];
            }
        }

        int deductions = 0;
        for (int k = 0; k < compCount; k++)
        {
            if (!_compEnumerated[k]) continue;
            uint counts = _compCounts[k];
            int othersMin = sumMin - LowestBit(counts);
            int othersMax = sumMax - HighestBit(counts);
            uint feasible = 0;
            for (int c = 0; c <= _maxEnumCells; c++)
            {
                if ((counts & (1u << c)) == 0) continue;
                int lo = remainingMines - c - interior;
                int hi = remainingMines - c;
                if (hi >= othersMin && lo <= othersMax) feasible |= 1u << c;
            }
            if (feasible == 0) continue;

            int off = _compOffset[k], len = _compLen[k];
            for (int i = 0; i < len; i++)
            {
                int cell = _frontier[off + i];
                bool canBeMine = (_mineMask[cell] & feasible) != 0;
                bool canBeSafe = (_safeMask[cell] & feasible) != 0;
                if (canBeMine == canBeSafe) continue;
                _deductCells[deductions] = cell;
                _deductKind[deductions] = canBeMine ? KnownMine : Safe;
                deductions++;
            }
        }

        if (interior > 0)
        {
            bool allSafe = remainingMines - sumMin <= 0;
            bool allMines = remainingMines - sumMax >= interior;
            if (allSafe || allMines)
            {
                for (int c = 0; c < _cellCount; c++)
                {
                    if (_st[c] != Unknown || _cellStamp[c] == stamp) continue;
                    _deductCells[deductions] = c;
                    _deductKind[deductions] = allSafe ? Safe : KnownMine;
                    deductions++;
                }
            }
        }

        for (int i = 0; i < deductions; i++)
        {
            if (_deductKind[i] == Safe) Reveal(_deductCells[i]);
            else MarkMine(_deductCells[i]);
        }
        return deductions > 0;
    }

    /// <summary>Deductions from each enumerated component alone (no mine count): a cell that is a mine in every solution, or safe in every one.</summary>
    private bool ApplyLocalDeductions(int compCount)
    {
        int deductions = 0;
        for (int k = 0; k < compCount; k++)
        {
            if (!_compEnumerated[k]) continue;
            uint all = _compCounts[k];
            int off = _compOffset[k], len = _compLen[k];
            for (int i = 0; i < len; i++)
            {
                int cell = _frontier[off + i];
                bool canBeMine = (_mineMask[cell] & all) != 0;
                bool canBeSafe = (_safeMask[cell] & all) != 0;
                if (canBeMine == canBeSafe) continue;
                _deductCells[deductions] = cell;
                _deductKind[deductions] = canBeMine ? KnownMine : Safe;
                deductions++;
            }
        }
        for (int i = 0; i < deductions; i++)
        {
            if (_deductKind[i] == Safe) Reveal(_deductCells[i]);
            else MarkMine(_deductCells[i]);
        }
        return deductions > 0;
    }

    /// <summary>Backtracking over one component. Returns false if it exceeded the node budget.</summary>
    private bool EnumerateComponent(int compBase, int size, int consCount)
    {
        for (int j = 0; j < consCount; j++)
        {
            int k = _consCells[j];
            CountAround(k, out int unknown, out int need);
            _need[j] = need;
            _cur[j] = 0;
            _rem[j] = unknown;
        }
        for (int i = 0; i < size; i++)
        {
            int cell = _frontier[compBase + i];
            _mineMask[cell] = 0;
            _safeMask[cell] = 0;
            int t = 0;
            foreach (int n in _grid.Neighbours(cell))
            {
                if (_st[n] == Safe && _consStamp[n] == _stampValue) _cellCons[i * _maxDegree + t++] = _consIndex[n];
            }
            _cellConsCount[i] = t;
        }

        _compBase = compBase;
        _compSize = size;
        _nodes = 0;
        _aborted = false;
        _countsMask = 0;
        Recurse(0, 0);
        return !_aborted && _countsMask != 0;
    }

    private void Recurse(int i, int mines)
    {
        if (++_nodes > _maxNodes)
        {
            _aborted = true;
            return;
        }
        if (i == _compSize)
        {
            uint bit = 1u << mines;
            _countsMask |= bit;
            for (int x = 0; x < _compSize; x++)
            {
                int cell = _frontier[_compBase + x];
                if (_assign[x] == 1) _mineMask[cell] |= bit;
                else _safeMask[cell] |= bit;
            }
            return;
        }

        int baseIdx = i * _maxDegree;
        int consN = _cellConsCount[i];
        for (int v = 0; v <= 1; v++)
        {
            bool ok = true;
            for (int t = 0; t < consN; t++)
            {
                int j = _cellCons[baseIdx + t];
                _cur[j] += v;
                _rem[j]--;
                if (_cur[j] > _need[j] || _cur[j] + _rem[j] < _need[j]) ok = false;
            }
            if (ok)
            {
                _assign[i] = (byte)v;
                Recurse(i + 1, mines + v);
            }
            for (int t = 0; t < consN; t++)
            {
                int j = _cellCons[baseIdx + t];
                _cur[j] -= v;
                _rem[j]++;
            }
            if (_aborted) return;
        }
    }

    private bool HasSafeNeighbour(int c)
    {
        foreach (int n in _grid.Neighbours(c))
            if (_st[n] == Safe && (_numberUnknown is null || !_numberUnknown[n])) return true;
        return false;
    }

    private int NextStamp()
    {
        if (++_stampValue == int.MaxValue)
        {
            Array.Clear(_cellStamp);
            Array.Clear(_consStamp);
            _stampValue = 1;
        }
        return _stampValue;
    }

    private static int LowestBit(uint mask) => System.Numerics.BitOperations.TrailingZeroCount(mask);
    private static int HighestBit(uint mask) => 31 - System.Numerics.BitOperations.LeadingZeroCount(mask);
}
