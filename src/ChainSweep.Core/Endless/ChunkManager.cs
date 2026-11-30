using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Common;
using ChainSweep.Core.Content;
using ChainSweep.Core.Content.Dto;

namespace ChainSweep.Core.Endless;

/// <summary>
/// The Endless Field's world (ARCHITECTURE §11): every generated chunk by coordinate, the loaded ones in slots of one
/// <see cref="FieldGrid"/> + <see cref="BoardState"/>, and the far, fully resolved ones compacted to one byte per tile.
/// <para>
/// Chunks are created only at deterministic points of a command (BoardSession asks for them), so which chunks are
/// loaded, and in which slot, depends only on the commands, never on thread timing. A <see cref="Prefetcher"/> may
/// build layouts ahead on worker threads; a layout is a pure function of (seed, coordinates), so using a prefetched one
/// or building it here gives the same field.
/// </para>
/// Allocates only when a chunk is created, compacted or reloaded.
/// </summary>
public sealed class ChunkManager
{
    private readonly EndlessTuning _t;
    private readonly ChunkGenerator _generator;
    private readonly Dictionary<ChunkCoord, Chunk> _chunks = new();
    private readonly List<Chunk> _order = new();
    private readonly Stack<int> _freeSlots = new();
    private readonly CellFlags[] _flagBuf;
    private readonly byte[] _numberBuf;
    private Chunk?[] _slotChunk;
    private int _nextSlot;
    private ChunkPrefetcher? _prefetcher;

    // Implementation sizing, not a rule: slots allocated up front (a 9 × 9 chunk area), doubled when full.
    private const int InitialSlots = 81;

    public ChunkManager(Tuning tuning, ulong seed)
    {
        _t = tuning.Endless;
        Seed = seed;
        _generator = new ChunkGenerator(tuning);
        Grid = new FieldGrid(_t.ChunkSize, InitialSlots);
        Board = BoardState.ForField(Grid);
        _slotChunk = new Chunk?[Grid.SlotCapacity];
        _flagBuf = new CellFlags[Grid.CellsPerChunk];
        _numberBuf = new byte[Grid.CellsPerChunk];
    }

    public ulong Seed { get; }
    public FieldGrid Grid { get; }
    public BoardState Board { get; }
    public int ChunkSize => _t.ChunkSize;

    /// <summary>Every generated chunk in creation order.</summary>
    public IReadOnlyList<Chunk> Chunks => _order;

    public int ChunksGenerated => _order.Count;
    public int ChunksLoaded { get; private set; }
    public int ChunksCompacted => _order.Count - ChunksLoaded;

    /// <summary>Chunks whose border no-guess check was not fully met (GAMELOGIC §13; see ChunkGenerator).</summary>
    public int GenerationFailures { get; private set; }
    public long GenerationAttempts { get; private set; }
    public int Compactions { get; private set; }
    public int Reloads { get; private set; }
    /// <summary>Layouts taken from the prefetcher instead of being built on the calling thread.</summary>
    public int PrefetchHits { get; private set; }

    /// <summary>Changes whenever a chunk is loaded, reloaded or compacted (Presentation refreshes its chunk views).</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Optional worker-thread generator for the same seed (ARCHITECTURE §12.2: chunk generation may run on a worker
    /// thread; results are committed here, on the caller's thread). Null = build every chunk synchronously.
    /// </summary>
    public ChunkPrefetcher? Prefetcher
    {
        get => _prefetcher;
        set
        {
            if (value is not null && value.Seed != Seed) throw new ArgumentException("Prefetcher seed differs from the field seed.", nameof(value));
            _prefetcher = value;
        }
    }

    /// <summary>
    /// Bytes held for world data: loaded slots (flags, numbers, stitched neighbour lists) plus compacted chunks and the
    /// chunk records. Session buffers sized by the slot count (cascade queues, events) are reported separately.
    /// </summary>
    public long WorldBytes
    {
        get
        {
            const int chunkRecordBytes = 160; // Chunk object, dictionary entry and list slot, measured roughly
            int cpc = Grid.CellsPerChunk;
            long slotBytes = (long)Grid.SlotCapacity * cpc * (1 + 1 + 1 + 8 * sizeof(int));
            long packed = 0;
            foreach (var c in _order) if (c.Packed is { } p) packed += p.Length;
            return slotBytes + packed + (long)_order.Count * chunkRecordBytes;
        }
    }

    public bool TryGetChunk(ChunkCoord c, out Chunk chunk) => _chunks.TryGetValue(c, out chunk!);

    /// <summary>The chunk loaded in <paramref name="slot"/>, or null.</summary>
    public Chunk? ChunkInSlot(int slot) => (uint)slot < (uint)_slotChunk.Length ? _slotChunk[slot] : null;

    /// <summary>The chunk is within the world edge (endless.maxChunkDistance).</summary>
    public bool InWorld(ChunkCoord c) => c.Distance <= _t.MaxChunkDistance;

    /// <summary>
    /// What a generated tile shows, loaded or compacted (minimap, drawing far chunks). False if never generated.
    /// </summary>
    public bool TryReadTile(int wx, int wy, out CellFlags flags, out int number)
    {
        var cc = ChunkCoord.OfTile(wx, wy, ChunkSize);
        flags = CellFlags.None;
        number = 0;
        if (!_chunks.TryGetValue(cc, out var ch)) return false;
        int local = (wy - cc.Y * ChunkSize) * ChunkSize + (wx - cc.X * ChunkSize);
        if (ch.Packed is { } p)
        {
            Unpack(p[local], out flags, out number);
            if (ch.PackedCache && local == ch.CacheCell) flags |= CellFlags.Gold;
            return true;
        }
        int cell = ch.Slot * Grid.CellsPerChunk + local;
        flags = Board.FlagsAt(cell);
        number = Board.NumberAt(cell);
        return true;
    }

    // ---- Loading (called by BoardSession at fixed points of a command) --------------------------------------

    /// <summary>
    /// Makes chunk <paramref name="c"/> loaded: generates it the first time, reloads it if compacted. False beyond the
    /// world edge.
    /// </summary>
    internal bool EnsureLoaded(ChunkCoord c)
    {
        if (Grid.IsLoaded(c)) return true;
        if (!InWorld(c)) return false;
        if (_chunks.TryGetValue(c, out var existing))
        {
            Reload(existing);
            return true;
        }
        ChunkLayout? layout = null;
        if (_prefetcher is not null && _prefetcher.TryTake(c, out var pre))
        {
            layout = pre;
            PrefetchHits++;
        }
        layout ??= _generator.Generate(Seed, c);
        var chunk = new Chunk(layout, _order.Count);
        _chunks.Add(c, chunk);
        _order.Add(chunk);
        GenerationAttempts += layout.Attempts;
        if (layout.Failed) GenerationFailures++;
        for (int i = 0; i < _flagBuf.Length; i++)
        {
            CellFlags f = layout.Mines[i] ? CellFlags.Mine : CellFlags.None;
            if (i == layout.CacheCell) f |= CellFlags.Gold; // GAMELOGIC §13: the cache tile (gold, safe)
            _flagBuf[i] = f;
        }
        Load(chunk, _flagBuf, layout.Numbers, true);
        return true;
    }

    /// <summary>Loads every chunk within <paramref name="radius"/> of <paramref name="c"/> (row by row: deterministic slots).</summary>
    internal void EnsureLoadedAround(ChunkCoord c, int radius)
    {
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
                EnsureLoaded(new ChunkCoord(c.X + dx, c.Y + dy));
    }

    /// <summary>Asks the prefetcher (if any) for the not-yet-generated chunks within <paramref name="radius"/> of <paramref name="c"/>.</summary>
    internal void RequestAround(ChunkCoord c, int radius)
    {
        if (_prefetcher is null) return;
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                var n = new ChunkCoord(c.X + dx, c.Y + dy);
                if (!_chunks.ContainsKey(n) && InWorld(n)) _prefetcher.Request(n);
            }
        }
    }

    /// <summary>
    /// ARCHITECTURE §11: loaded chunks farther than endless.compactDistance from <paramref name="focus"/> and not
    /// touched by the current command (<paramref name="stamp"/>) are packed to one byte per tile and their slot is freed.
    /// Hidden tiles pack too (a half-opened chunk far behind the player would otherwise stay loaded for ever), so
    /// memory stays bounded; a chunk is reloaded, exactly as it was, when a command needs it.
    /// </summary>
    internal void CompactFar(ChunkCoord focus, int stamp)
    {
        int cpc = Grid.CellsPerChunk;
        for (int slot = 0; slot < _slotChunk.Length; slot++)
        {
            var ch = _slotChunk[slot];
            if (ch is null || ch.TouchStamp == stamp || ch.Coord.DistanceTo(focus) <= _t.CompactDistance) continue;
            int baseCell = slot * cpc;
            bool packable = true;
            for (int i = 0; i < cpc && packable; i++)
            {
                CellFlags extra = Board.FlagsAt(baseCell + i) & ~PackedBits;
                if (extra != CellFlags.None && !(extra == CellFlags.Gold && i == ch.CacheCell)) packable = false;
            }
            if (!packable) continue;
            ch.PackedCache = ch.CacheCell >= 0 && (Board.FlagsAt(baseCell + ch.CacheCell) & CellFlags.Gold) != 0;
            var packed = new byte[cpc];
            for (int i = 0; i < cpc; i++) packed[i] = Pack(Board.FlagsAt(baseCell + i), Board.NumberAt(baseCell + i));
            ch.Packed = packed;
            Board.VacateRange(baseCell, cpc);
            Grid.Release(slot);
            _slotChunk[slot] = null;
            ch.Slot = -1;
            _freeSlots.Push(slot);
            ChunksLoaded--;
            Compactions++;
            Version++;
        }
    }

    private void Reload(Chunk ch)
    {
        var p = ch.Packed!;
        for (int i = 0; i < p.Length; i++)
        {
            Unpack(p[i], out var f, out int n);
            _flagBuf[i] = f;
            _numberBuf[i] = (byte)n;
        }
        if (ch.PackedCache) _flagBuf[ch.CacheCell] |= CellFlags.Gold;
        ch.Packed = null;
        ch.PackedCache = false;
        Load(ch, _flagBuf, _numberBuf, false);
        Reloads++;
    }

    private void Load(Chunk ch, ReadOnlySpan<CellFlags> flags, ReadOnlySpan<byte> numbers, bool isNew)
    {
        int slot = _freeSlots.Count > 0 ? _freeSlots.Pop() : _nextSlot++;
        Grid.Assign(ch.Coord, slot);
        if (Grid.SlotCapacity > _slotChunk.Length)
        {
            Array.Resize(ref _slotChunk, Grid.SlotCapacity);
            Board.GrowTo(Grid.Count);
        }
        Board.LoadRange(slot * Grid.CellsPerChunk, flags, numbers, isNew);
        Grid.Link(slot);
        _slotChunk[slot] = ch;
        ch.Slot = slot;
        ChunksLoaded++;
        Version++;
    }

    private const CellFlags PackedBits = CellFlags.Mine | CellFlags.Revealed | CellFlags.Flagged | CellFlags.Defused;

    /// <summary>One byte per tile: number (0–8) in bits 0–3, then Mine, Revealed, Flagged, Defused.</summary>
    internal static byte Pack(CellFlags f, int number)
    {
        int b = number & 0x0F;
        if ((f & CellFlags.Mine) != 0) b |= 0x10;
        if ((f & CellFlags.Revealed) != 0) b |= 0x20;
        if ((f & CellFlags.Flagged) != 0) b |= 0x40;
        if ((f & CellFlags.Defused) != 0) b |= 0x80;
        return (byte)b;
    }

    internal static void Unpack(byte b, out CellFlags f, out int number)
    {
        number = b & 0x0F;
        f = CellFlags.None;
        if ((b & 0x10) != 0) f |= CellFlags.Mine;
        if ((b & 0x20) != 0) f |= CellFlags.Revealed;
        if ((b & 0x40) != 0) f |= CellFlags.Flagged;
        if ((b & 0x80) != 0) f |= CellFlags.Defused;
    }

    /// <summary>
    /// Hash of the world (coordinates + every tile in its packed form), independent of which slot a chunk sits in, of
    /// whether it is compacted, and of the order chunks were created in (a cascade into a compacted chunk can create
    /// its neighbours a little earlier): per-chunk hashes are summed. Compaction is storage, not game state.
    /// </summary>
    internal ulong StableHash(ulong h)
    {
        const CellFlags packedBits = PackedBits;
        int cpc = Grid.CellsPerChunk;
        ulong sum = 0;
        foreach (var ch in _order)
        {
            ulong c = Hash64.Combine(0x9E3779B97F4A7C15UL, ch.Coord.X, ch.Coord.Y);
            c = Hash64.Combine(c, ch.Opened ? 1 : 0, 0);
            var p = ch.Packed;
            int baseCell = ch.Slot * cpc;
            for (int i = 0; i < cpc; i += 8)
            {
                long v = 0;
                for (int k = 0; k < 8; k++)
                {
                    byte b;
                    if (p is not null)
                    {
                        b = p[i + k];
                        if (ch.PackedCache && i + k == ch.CacheCell) c = Hash64.Combine(c, (long)CellFlags.Gold, i + k);
                    }
                    else
                    {
                        CellFlags f = Board.FlagsAt(baseCell + i + k);
                        b = Pack(f, Board.NumberAt(baseCell + i + k));
                        if ((f & ~packedBits) != 0) c = Hash64.Combine(c, (long)(f & ~packedBits), i + k); // Gold etc.
                    }
                    v |= (long)b << (8 * k);
                }
                c = Hash64.Combine(c, v, i);
            }
            sum += c;
        }
        h = Hash64.Combine(h, _order.Count, unchecked((long)sum));
        return h;
    }
}
