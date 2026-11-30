using System;
using System.Collections.Generic;
using ChainSweep.Core.Board;
using ChainSweep.Core.Commands;
using ChainSweep.Core.Common;
using ChainSweep.Core.Endless;
using ChainSweep.Core.Grid;
using ChainSweep.Core.Items;
using ChainSweep.Core.Replay;
using ChainSweep.Core.Run;
using ChainSweep.Core.Run.Save;

namespace ChainSweep.Core;

/// <summary>
/// Endless Field mode (GAMELOGIC §13, ARCHITECTURE §11, M8): one infinite board of 16 × 16 chunks with the usual
/// combo, items and scoring, no targets, cash out, shop or events, <c>endless.startingHearts</c> hearts and caches that
/// offer 1 of 3 items. Chunks are loaded at fixed points of a command (before it, for the clicked tile's chunk and its
/// neighbours; during a cascade, when a 0 on a chunk rim needs the next chunk; after it, around every chunk that got its
/// first open tile), so the field and its slots depend only on the commands.
/// </summary>
public sealed partial class BoardSession
{
    // Implementation sizing, not rules: command log entries reserved for a field (it is one long board), how many free
    // entries a chunk load keeps in reserve, and how many found caches can wait behind the open one.
    private const int FieldLogInitialCapacity = 16384;
    private const int FieldLogHeadroom = 4096;
    private const int CacheQueueCapacity = 32;

    private ChunkManager? _field;
    private int[] _cascadeSeeds = Array.Empty<int>();
    private int[] _cascadeDeferred = Array.Empty<int>();
    private readonly List<Chunk> _openedThisCommand = new(64);
    private int _fieldStamp;
    private ChunkCoord _fieldFocus, _compactFocus;
    private int _fieldDistance, _fieldTiles, _cachesFound, _cachesLost;
    private ulong _fieldEndHash;
    private bool _fieldEndCaptured;
    private readonly ChunkCoord[] _cacheQueue = new ChunkCoord[CacheQueueCapacity];
    private int _cacheHead, _cacheCount;
    private ItemDef?[] _cacheOffer = Array.Empty<ItemDef?>();
    private bool _cacheOpen;
    private ChunkCoord _cacheOfferChunk;
    private ItemDef[] _cacheScratch = Array.Empty<ItemDef>();
    private bool[] _cacheAllowed = Array.Empty<bool>();

    /// <summary>This session plays an Endless Field (StartField / a field save).</summary>
    public bool IsField => _field is not null;

    /// <summary>The field's world (chunks, grid, stats). Throws outside a field.</summary>
    public ChunkManager Field => _field ?? throw new InvalidOperationException("Not an Endless Field.");

    /// <summary>
    /// Worker-thread chunk builder used by the next <see cref="StartField"/> / field <see cref="LoadSave"/> when its seed
    /// matches (ARCHITECTURE §12.2). Optional: without one, chunks are built on the calling thread. Never changes results.
    /// </summary>
    public ChunkPrefetcher? FieldPrefetcher { get; set; }

    /// <summary>Farthest opened tile from the start, in tiles (Chebyshev): the HUD's "distance".</summary>
    public int FieldDistance => _fieldDistance;

    /// <summary>Tiles opened in the field (direct and cascade).</summary>
    public int FieldTilesOpened => _fieldTiles;

    public int CachesFound => _cachesFound;

    /// <summary>The cache offer waiting for a pick (GAMELOGIC §13: 1 of 3 items); empty when none is open.</summary>
    public ReadOnlySpan<ItemDef?> CacheOffer => _cacheOpen ? _cacheOffer : ReadOnlySpan<ItemDef?>.Empty;

    public bool CacheOfferOpen => _cacheOpen;

    /// <summary>Found caches waiting behind the open offer.</summary>
    public int CachesQueued => _cacheCount;

    /// <summary>State hash taken the moment the field ended (what a leaderboard submission claims); 0 before.</summary>
    public ulong FieldEndHash => _fieldEndHash;

    // ---- Start, commands ---------------------------------------------------------------------------------

    /// <summary>
    /// A new Endless Field run (GAMELOGIC §13): Classic rules, endless.startingHearts, no items, the start chunk and its
    /// neighbours generated. The start tile is <see cref="FieldGrid.StartTile"/> (a 0, like a board's first dig).
    /// </summary>
    public void StartField(ulong seed)
    {
        // A field's replay starts at game time 0 (the leaderboard validator re-simulates it on a fresh session).
        _clockMs = _cursorMs = _endedCursorMs = _loggedClockMs = 0;
        ResetRun(seed);
        _run.IsActive = true;
        _run.IsField = true;
        Hearts = Tuning.Endless.StartingHearts;
        BeginField();
    }

    private void BeginField()
    {
        var t = Tuning.Endless;
        _field = new ChunkManager(Tuning, RunSeed);
        if (FieldPrefetcher is { } p && p.Seed == RunSeed) _field.Prefetcher = p;
        _grid = _field.Grid;
        _board = _field.Board;
        _boardSize = 0;
        var origin = new ChunkCoord(0, 0);
        _field.EnsureLoadedAround(origin, Math.Max(1, t.GenerateRadius));
        _field.RequestAround(origin, t.PrefetchRadius);
        SyncFieldBuffers();
        _chordTargets = new int[_grid.MaxDegree];
        int cpc = _field.Grid.CellsPerChunk;
        if (_events.Length < 4 * cpc + 64) _events = new DomainEvent[4 * cpc + 64];
        if (_log.Capacity < FieldLogInitialCapacity) _log = new List<Command>(FieldLogInitialCapacity);
        _log.Clear();
        _openedThisCommand.Clear();
        _fieldStamp = 0;
        _fieldFocus = _compactFocus = origin;
        _fieldDistance = _fieldTiles = _cachesFound = _cachesLost = 0;
        _fieldEndHash = 0;
        _fieldEndCaptured = false;
        _cacheHead = _cacheCount = 0;
        _cacheOpen = false;
        _cacheOffer = new ItemDef?[t.CacheOffers];
        var items = Content.ItemList;
        _cacheScratch = new ItemDef[items.Count];
        _cacheAllowed = new bool[items.Count];
        for (int i = 0; i < items.Count; i++) _cacheAllowed[i] = Array.IndexOf(t.CacheExcludedItems, items[i].Id) < 0;
        ResetBoardCommon(RunSeed, 0, 0, BoardKind.Small, 0, 0);
    }

    /// <summary>LMB on world tile (x, y) of the field (see <see cref="Dig"/>). A tile of a chunk never generated does nothing.</summary>
    public ReadOnlySpan<DomainEvent> DigAt(int wx, int wy, double tMs) =>
        ResolveTile(wx, wy, out int cell) ? Dig(cell, tMs) : Events;

    public ReadOnlySpan<DomainEvent> FlagAt(int wx, int wy, double tMs) =>
        ResolveTile(wx, wy, out int cell) ? Flag(cell, tMs) : Events;

    public ReadOnlySpan<DomainEvent> ChordAt(int wx, int wy, double tMs) =>
        ResolveTile(wx, wy, out int cell) ? Chord(cell, tMs) : Events;

    /// <summary>The loaded cell at a world tile, reloading its chunk if it was compacted. False if never generated.</summary>
    private bool ResolveTile(int wx, int wy, out int cell)
    {
        _eventCount = 0;
        cell = -1;
        if (_field is null) throw new InvalidOperationException("Not an Endless Field.");
        if (!IsBoardActive) return false;
        var cc = ChunkCoord.OfTile(wx, wy, _field.ChunkSize);
        if (!_field.Grid.IsLoaded(cc))
        {
            if (!_field.TryGetChunk(cc, out _)) return false;
            _field.EnsureLoaded(cc); // a compacted chunk comes back (same point in a replay: deterministic)
            SyncFieldBuffers();
        }
        cell = _field.Grid.CellAt(wx, wy)!.Value;
        return true;
    }

    /// <summary>
    /// GAMELOGIC §13 cache: take offer <paramref name="index"/> into the first free item slot, or −1 to skip it. A full
    /// set of slots rejects the pick (sell an item first) and the offer stays. Spare Heart adds its heart as if bought.
    /// </summary>
    public ReadOnlySpan<DomainEvent> PickCacheItem(int index, double tMs)
    {
        _eventCount = 0;
        if (_field is null || !IsBoardActive) return Events;
        Log(Command.PickCache(index, tMs));
        AdvanceTo(tMs);
        if (!_cacheOpen) return CacheReject(ShopResult.EmptyOffer);
        if (index < 0)
        {
            Emit(new DomainEvent { Kind = DomainEventKind.CacheSkipped });
            NextCache();
            return Events;
        }
        if (index >= _cacheOffer.Length) return CacheReject(ShopResult.InvalidIndex);
        if (_cacheOffer[index] is not { } item) return CacheReject(ShopResult.EmptyOffer);
        int slot = _slots.FirstEmpty();
        if (slot < 0) return CacheReject(ShopResult.NoFreeSlot);
        _slots.Set(slot, item);
        Emit(new DomainEvent { Kind = DomainEventKind.CachePicked, Id = item.Id, Slot = slot });
        if (item.PurchaseHearts > 0)
        {
            AddHearts(item.PurchaseHearts);
            Emit(new DomainEvent { Kind = DomainEventKind.HeartsChanged, Hearts = Hearts });
        }
        NextCache();
        return Events;
    }

    /// <summary>The player ends the field (the run is over; submit it to the leaderboard).</summary>
    public ReadOnlySpan<DomainEvent> EndField(double tMs)
    {
        _eventCount = 0;
        if (_field is null || !IsBoardActive) return Events;
        Log(Command.EndField(tMs));
        AdvanceTo(tMs);
        EndBoard(BoardEndReason.Retired);
        FieldFinish();
        return Events;
    }

    /// <summary>
    /// The finished field as a leaderboard entry (ARCHITECTURE §14: seed, score and the compressed replay). The
    /// <paramref name="date"/> comes from the caller (Core reads no clock).
    /// </summary>
    public FieldSubmission CreateFieldSubmission(string player, string date)
    {
        if (_field is null || IsBoardActive) throw new InvalidOperationException("Only a finished field can be submitted.");
        return new FieldSubmission
        {
            CoreVersion = CoreInfo.BuildId,
            Seed = RunSeed,
            Player = player ?? "",
            Date = date ?? "",
            Score = TotalScore.ToString(),
            StateHash = _fieldEndHash,
            MaxCombo = _run.BestCombo,
            Distance = _fieldDistance,
            Tiles = _fieldTiles,
            Chunks = _field.ChunksGenerated,
            EndReason = EndReason,
            Replay = ReplayCodec.ToText(CommandLog),
        };
    }

    // ---- Command plumbing -------------------------------------------------------------------------------

    /// <summary>Replay entry for the field: cells in logged commands are world tiles.</summary>
    private ReadOnlySpan<DomainEvent> ExecuteField(in Command c)
    {
        switch (c.Kind)
        {
            case CommandKind.Dig:
            {
                var (x, y) = FieldGrid.Unpack(c.Cell);
                return DigAt(x, y, c.Ms);
            }
            case CommandKind.Flag:
            {
                var (x, y) = FieldGrid.Unpack(c.Cell);
                return FlagAt(x, y, c.Ms);
            }
            case CommandKind.Chord:
            {
                var (x, y) = FieldGrid.Unpack(c.Cell);
                return ChordAt(x, y, c.Ms);
            }
            case CommandKind.Cursor: return SetCursor(WorldCell(c.Cell), c.Ms);
            case CommandKind.UseConsumable: return UseConsumable(c.Slot, WorldCell(c.Cell), c.Ms);
            case CommandKind.PickCache: return PickCacheItem(c.Slot, c.Ms);
            case CommandKind.EndField: return EndField(c.Ms);
            case CommandKind.Tick: return Tick(c.Ms);
            case CommandKind.AdvanceClock: return AdvanceClock(c.Ms);
            case CommandKind.SwapItems:
                _eventCount = 0;
                SwapItems(c.Cell, c.Slot);
                return Events;
            case CommandKind.SellItem:
                _eventCount = 0;
                SellItem(c.Slot);
                return Events;
            case CommandKind.SellConsumable:
                _eventCount = 0;
                SellConsumable(c.Slot);
                return Events;
            default: throw new ArgumentOutOfRangeException(nameof(c));
        }
    }

    private int WorldCell(int packed)
    {
        if (packed < 0) return -1;
        var (x, y) = FieldGrid.Unpack(packed);
        return _field!.Grid.CellAt(x, y) ?? -1;
    }

    /// <summary>The log keeps world tiles, never slot indices (slots are reused after compaction).</summary>
    private Command ToWorldCommand(in Command c)
    {
        if (c.Kind is not (CommandKind.Dig or CommandKind.Flag or CommandKind.Chord or CommandKind.Cursor or CommandKind.UseConsumable)
            || c.Cell < 0 || !_field!.Grid.IsLoaded(c.Cell))
            return c;
        var (x, y) = _field.Grid.Coords(c.Cell);
        return c with { Cell = FieldGrid.Pack(x, y) };
    }

    /// <summary>Before a dig / chord / flag / Scan on <paramref name="cell"/>: its chunk and the chunks around it are loaded.</summary>
    private void FieldPrepare(int cell)
    {
        if ((uint)cell >= (uint)_field!.Grid.Count) return;
        _fieldStamp++;
        var cc = _field.Grid.ChunkOfCell(cell);
        _fieldFocus = cc;
        _field.EnsureLoadedAround(cc, Math.Max(1, Tuning.Endless.GenerateRadius));
        SyncFieldBuffers();
    }

    /// <summary>
    /// After a field command: generate around chunks that got their first open tile, compact far resolved chunks when
    /// the focus moved, and take the end hash once the field is over.
    /// </summary>
    private void FieldFinish()
    {
        var f = _field!;
        if (!IsBoardActive)
        {
            _openedThisCommand.Clear();
            if (!_fieldEndCaptured)
            {
                _fieldEndHash = StateHash();
                _fieldEndCaptured = true;
            }
            return;
        }
        int version = f.Version;
        var t = Tuning.Endless;
        for (int i = 0; i < _openedThisCommand.Count; i++)
        {
            var c = _openedThisCommand[i].Coord;
            f.EnsureLoadedAround(c, t.GenerateRadius);
            f.RequestAround(c, t.PrefetchRadius);
        }
        _openedThisCommand.Clear();
        if (_fieldFocus != _compactFocus)
        {
            f.CompactFar(_fieldFocus, _fieldStamp);
            _compactFocus = _fieldFocus;
        }
        if (f.Version != version)
        {
            SyncFieldBuffers();
            // Keep room in the log so plain actions never grow it (allocations happen with chunk loads only).
            if (_log.Capacity - _log.Count < FieldLogHeadroom) _log.Capacity = Math.Max(_log.Capacity * 2, _log.Count + FieldLogHeadroom);
        }
    }

    /// <summary>Per-cell buffers follow the field's slot count (grown, never shrunk; only when chunks load).</summary>
    private void SyncFieldBuffers()
    {
        int count = _field!.Grid.Count;
        if (_cells.Length < count)
        {
            Array.Resize(ref _cells, count);
            Array.Resize(ref _rings, count);
        }
        if (_cascade is null || _cascade.Capacity < count) _cascade = new Cascade(count);
        if (_cascadeDeferred.Length < count)
        {
            Array.Resize(ref _cascadeDeferred, count);
            Array.Resize(ref _cascadeSeeds, count);
        }
    }

    /// <summary>
    /// The flood fill over the field: a 0 on a chunk rim next to a chunk that isn't loaded waits; the chunks are loaded
    /// and the fill goes on from those 0s, until nothing waits (or only the world edge does).
    /// </summary>
    private int RunFieldCascade(BoardState board, int directCount)
    {
        var f = _field!;
        var stop = Tuning.Endless.CacheOpensOnCascade ? CellFlags.None : CellFlags.Gold;
        int total = 0, ringBase = 0, maxRing = 0, seedCount = directCount;
        bool first = true;
        while (true)
        {
            int start = directCount + total;
            var seeds = first ? new ReadOnlySpan<int>(_cells, 0, directCount) : new ReadOnlySpan<int>(_cascadeSeeds, 0, seedCount);
            int n = _cascade!.Run(board, seeds,
                new Span<int>(_cells, start, _cells.Length - start),
                new Span<int>(_rings, start, _rings.Length - start),
                f.Grid, stop, _cascadeDeferred, out int deferred);
            for (int i = 0; i < n; i++)
            {
                int ring = _rings[start + i] + ringBase;
                _rings[start + i] = ring;
                if (ring > maxRing) maxRing = ring;
                EmitReveal(board, _cells[start + i], ring, true);
            }
            total += n;
            if (deferred == 0) break;
            Array.Copy(_cascadeDeferred, _cascadeSeeds, deferred);
            seedCount = deferred;
            int version = f.Version;
            for (int i = 0; i < deferred; i++)
                f.EnsureLoadedAround(f.Grid.ChunkOfCell(_cascadeSeeds[i]), 1);
            if (f.Version == version) break; // only the world edge is left: those 0s stay as they are
            SyncFieldBuffers();
            ringBase = maxRing;
            first = false;
        }
        return total;
    }

    /// <summary>Every opened field tile: chunk bookkeeping, distance, and caches (GAMELOGIC §13).</summary>
    private void FieldNoteReveal(BoardState board, int cell)
    {
        var f = _field!;
        var grid = f.Grid;
        var ch = f.ChunkInSlot(grid.SlotOfCell(cell))!;
        ch.TouchStamp = _fieldStamp;
        if (!ch.Opened)
        {
            ch.Opened = true;
            _openedThisCommand.Add(ch);
        }
        _fieldTiles++;
        var (x, y) = grid.Coords(cell);
        var (sx, sy) = grid.StartTile;
        int d = Math.Max(Math.Abs(x - sx), Math.Abs(y - sy));
        if (d > _fieldDistance) _fieldDistance = d;
        if ((board.FlagsAt(cell) & CellFlags.Gold) == 0) return;
        board.ClearFlag(cell, CellFlags.Gold); // the cache is taken
        _cachesFound++;
        Emit(new DomainEvent { Kind = DomainEventKind.CacheFound, Cell = cell });
        if (!_cacheOpen) OpenCache(ch);
        else if (_cacheCount < _cacheQueue.Length) _cacheQueue[(_cacheHead + _cacheCount++) % _cacheQueue.Length] = ch.Coord;
        else _cachesLost++;
    }

    private void NextCache()
    {
        _cacheOpen = false;
        Array.Clear(_cacheOffer);
        if (_cacheCount == 0) return;
        var c = _cacheQueue[_cacheHead];
        _cacheHead = (_cacheHead + 1) % _cacheQueue.Length;
        _cacheCount--;
        if (_field!.TryGetChunk(c, out var ch)) OpenCache(ch);
    }

    /// <summary>
    /// Draws the cache's cards from its chunk's pre-drawn <c>packs</c> rolls: rarity by the shop weights (Legendaries
    /// too when endless.cacheIncludesLegendary), then uniform among items not owned, not excluded and not already on
    /// the offer; an empty rarity falls back up the list like the shop. No allocation.
    /// </summary>
    private void OpenCache(Chunk ch)
    {
        var rolls = ch.CacheRolls;
        for (int i = 0; i < _cacheOffer.Length; i++)
        {
            uint r1 = 2 * i < rolls.Length ? rolls[2 * i] : 0;
            uint r2 = 2 * i + 1 < rolls.Length ? rolls[2 * i + 1] : 0;
            var rarity = CacheRarity(r1 * (1.0 / 4294967296.0));
            int n = CacheCandidates(rarity, i);
            for (int k = 0; k < 4 && n == 0; k++)
            {
                var r = (Rarity)k;
                if (r != rarity && CacheWeight(r) > 0) n = CacheCandidates(r, i);
            }
            _cacheOffer[i] = n == 0 ? null : _cacheScratch[(int)(r2 % (uint)n)];
        }
        _cacheOpen = true;
        _cacheOfferChunk = ch.Coord;
        Emit(new DomainEvent { Kind = DomainEventKind.CacheOffered, Number = _cacheOffer.Length, MineCount = _cacheCount });
    }

    private double CacheWeight(Rarity r)
    {
        var w = Tuning.Shop.RarityWeights;
        return r switch
        {
            Rarity.Common => w.Common,
            Rarity.Uncommon => w.Uncommon,
            Rarity.Rare => w.Rare,
            _ => Tuning.Endless.CacheIncludesLegendary ? w.Legendary : 0,
        };
    }

    private Rarity CacheRarity(double u)
    {
        double total = 0;
        for (int k = 0; k < 4; k++) total += CacheWeight((Rarity)k);
        double x = u * total;
        for (int k = 0; k < 4; k++)
        {
            double w = CacheWeight((Rarity)k);
            if (w <= 0) continue;
            if (x < w) return (Rarity)k;
            x -= w;
        }
        return Rarity.Common;
    }

    private int CacheCandidates(Rarity rarity, int filled)
    {
        var list = Content.ItemList;
        int n = 0;
        for (int i = 0; i < list.Count; i++)
        {
            var d = list[i];
            if (d.Rarity != rarity || !_cacheAllowed[i] || _slots.Contains(d)) continue;
            bool dup = false;
            for (int k = 0; k < filled && !dup; k++) dup = ReferenceEquals(_cacheOffer[k], d);
            if (!dup) _cacheScratch[n++] = d;
        }
        return n;
    }

    private ReadOnlySpan<DomainEvent> CacheReject(ShopResult r)
    {
        Emit(new DomainEvent { Kind = DomainEventKind.CacheRejected, Number = (int)r });
        return Events;
    }

    // ---- Hash, save ----------------------------------------------------------------------------------------

    private ulong FieldHash(ulong h)
    {
        h = _field!.StableHash(h);
        h = Hash64.Combine(h, _fieldDistance, _fieldTiles);
        h = Hash64.Combine(h, _cachesFound, _cachesLost);
        h = Hash64.Combine(h, _cacheCount, _cacheOpen ? 1 : 0);
        for (int i = 0; i < _cacheCount; i++)
        {
            var c = _cacheQueue[(_cacheHead + i) % _cacheQueue.Length];
            h = Hash64.Combine(h, c.X, c.Y);
        }
        if (_cacheOpen)
        {
            h = Hash64.Combine(h, _cacheOfferChunk.X, _cacheOfferChunk.Y);
            for (int i = 0; i < _cacheOffer.Length; i++) h = Hash64.Combine(h, _cacheOffer[i]?.Id ?? "", i, 0);
        }
        return h;
    }

    /// <summary>A field save: the start state plus the whole log as a compressed replay (v5).</summary>
    private RunSave CreateFieldSave()
    {
        var s = _boardStart.ToSave();
        s.Mode = RunMode.Field;
        s.Board = new BoardSave
        {
            Event = Events_NormalId,
            Shape = GridShape.Rect,
            Size = 0,
            Replay = ReplayCodec.ToText(CommandLog),
        };
        return s;
    }

    private static string Events_NormalId => ChainSweep.Core.Events.EventDef.NormalId;

    private void LoadFieldSave(RunSave save)
    {
        _clockMs = _cursorMs = _endedCursorMs = _loggedClockMs = save.ClockMs;
        ResetRun(save.RunSeed);
        _run.IsActive = true;
        _run.IsField = true;
        Hearts = Tuning.Endless.StartingHearts;
        BeginField();
        ApplyRun(save);
        Snapshot(_boardStart);
        var board = save.Board!;
        var lb = Tuning.Leaderboard;
        Command[] commands = board.Replay is { } text ? ReplayCodec.FromText(text, lb.MaxReplayCommands, lb.MaxReplayBytes) : board.Commands;
        foreach (var c in commands) Execute(c);
        _eventCount = 0;
    }
}
