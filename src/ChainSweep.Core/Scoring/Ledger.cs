using System;
using ChainSweep.Core.Common;

namespace ChainSweep.Core.Scoring;

/// <summary>
/// Step-by-step breakdown of one action's score (ARCHITECTURE.md §7). Reused for every action: the content is
/// valid until the next scoring action, so Presentation must read it when it receives ActionScored.
/// </summary>
public sealed class Ledger
{
    public const string SourceDirectTiles = "direct_tiles";
    public const string SourceCascadeTiles = "cascade_tiles";
    public const string SourceChordBonus = "chord_bonus";
    public const string SourceCombo = "combo";

    private LedgerEntry[] _entries;

    public Ledger(int capacity)
    {
        _entries = new LedgerEntry[Math.Max(capacity, 4)];
    }

    public int Count { get; private set; }
    public double Chips { get; internal set; }
    public double Mult { get; internal set; }
    public BigScore Score { get; internal set; }

    public LedgerEntry this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _entries[index];
        }
    }

    public ReadOnlySpan<LedgerEntry> Entries => new(_entries, 0, Count);

    internal void Clear()
    {
        Count = 0;
        Chips = 0;
        Mult = 0;
        Score = BigScore.Zero;
    }

    internal void Add(in ScoreOp op, double chipsAfter, double multAfter, int slot = -1)
    {
        // Grows only if a slot loadout has more ops than the initial capacity (set at item-change time, not per action).
        if (Count == _entries.Length) Array.Resize(ref _entries, _entries.Length * 2);
        _entries[Count++] = new LedgerEntry(op, chipsAfter, multAfter, slot);
    }
}