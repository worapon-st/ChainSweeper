using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using ChainSweep.Core.Content;

namespace ChainSweep.Core.Endless;

/// <summary>
/// Builds chunk layouts ahead of need on background threads (ARCHITECTURE §12.2: chunk generation may run on a
/// worker thread; results are committed on the main thread). It never touches the field: the
/// <see cref="ChunkManager"/> takes a finished layout when, and only when, a command needs that chunk. A layout is a pure
/// function of (seed, coordinates), so whether it came from here or was built on the spot changes nothing, and replays
/// stay bit-identical whatever the thread timing.
/// </summary>
public sealed class ChunkPrefetcher : IDisposable
{
    private readonly Tuning _tuning;
    private readonly ConcurrentDictionary<ChunkCoord, ChunkLayout> _ready = new();
    private readonly HashSet<ChunkCoord> _requested = new();
    private readonly Queue<ChunkCoord> _queue = new();
    private readonly object _lock = new();
    private readonly Thread[] _threads;
    private bool _stopped;

    public ChunkPrefetcher(Tuning tuning, ulong seed, int threads = 1)
    {
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        Seed = seed;
        _threads = new Thread[Math.Max(1, threads)];
        for (int i = 0; i < _threads.Length; i++)
        {
            _threads[i] = new Thread(Work) { IsBackground = true, Name = "ChunkPrefetch" + i, Priority = ThreadPriority.BelowNormal };
            _threads[i].Start();
        }
    }

    public ulong Seed { get; }

    /// <summary>Layouts finished and not yet taken.</summary>
    public int ReadyCount => _ready.Count;

    /// <summary>Layouts built so far (for stats).</summary>
    public int Built => _built;
    private int _built;

    /// <summary>Queues <paramref name="c"/> once (later requests for the same chunk are ignored).</summary>
    public void Request(ChunkCoord c)
    {
        lock (_lock)
        {
            if (_stopped || !_requested.Add(c)) return;
            _queue.Enqueue(c);
            Monitor.PulseAll(_lock); // wake a worker (WaitIdle waits on the same lock)
        }
    }

    /// <summary>A finished layout for <paramref name="c"/>, if one is ready (it is removed).</summary>
    public bool TryTake(ChunkCoord c, out ChunkLayout layout) => _ready.TryRemove(c, out layout!);

    /// <summary>Blocks until the queue is empty and no worker is busy (tests, tools).</summary>
    public void WaitIdle()
    {
        lock (_lock)
        {
            while (_queue.Count > 0 || _busy > 0) Monitor.Wait(_lock);
        }
    }

    private int _busy;

    private void Work()
    {
        var generator = new ChunkGenerator(_tuning); // own buffers per thread
        while (true)
        {
            ChunkCoord c;
            lock (_lock)
            {
                while (_queue.Count == 0 && !_stopped) Monitor.Wait(_lock);
                if (_stopped) return;
                c = _queue.Dequeue();
                _busy++;
            }
            try
            {
                _ready[c] = generator.Generate(Seed, c);
                Interlocked.Increment(ref _built);
            }
            finally
            {
                lock (_lock)
                {
                    _busy--;
                    Monitor.PulseAll(_lock);
                }
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _stopped = true;
            _queue.Clear();
            Monitor.PulseAll(_lock);
        }
        foreach (var t in _threads) t.Join();
    }
}
