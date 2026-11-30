# ARCHITECTURE.md — CHAIN SWEEP

Code structure and performance. Rules: GAMELOGIC.md · Visuals/UX: ARTSTYLE.md · Agent rules: CLAUDE.md.

**Stack:** Godot **4.7** (.NET build, pinned to 4.7.2-stable) · C# 12 / .NET 8 target · xUnit · System.Text.Json.

### Engine version (pinned)
| Item | Value |
|---|---|
| Godot editor | **4.7.2-stable, .NET edition** (`Godot_v4.7.2-stable_mono_win64`) |
| Game project SDK | `<Project Sdk="Godot.NET.Sdk/4.7.2">` |
| Target framework | `net8.0` for the Godot project and `ChainSweep.Core` (Godot 4.7 C# targets .NET 8) |
| .NET SDK installed | .NET 8 or newer (a newer SDK can still build `net8.0`) |
| `project.godot` | `config/features=PackedStringArray("4.7", "C#", "Forward Plus")` (or `"Mobile"` renderer if targeting low-end devices) |
| Renderer for this game | Forward+ on desktop; the game is 2D, so the Compatibility renderer is an option for old GPUs (test the swirl shader on both) |
| HDR output (new in 4.7) | **off**: the palette is designed for SDR/sRGB |

Upgrade rule: stay on the 4.7.x line (patch updates are fine). Before moving to 4.8+, read Godot's migration guide, update this table and run the full test and benchmark suites.
The rules live in a plain C# library with **no Godot dependency**, so they are fast to test and could move to another engine.

---

## 1. Principles

1. **Pure, deterministic core.** `ChainSweep.Core` never references Godot, never reads the clock directly, never uses `System.Random`. Same seed + same timed inputs ⇒ same result.
2. **Commands in, events out.** Presentation sends commands (`Dig`, `Flag`, `Chord`, `UseConsumable`, `Tick`), Core returns `DomainEvent`s; Presentation animates them. Presentation never mutates state.
3. **Logic first, animation after.** State is updated immediately; animations are cosmetic and never block input (ARTSTYLE.md §1.4).
4. **Data-driven.** Items, consumables, events, kits, stakes and tuning are JSON. A normal new item needs no new C# class — only ops and triggers.
5. **Time is an input.** Real time enters Core only through `Tick(dtMs)` and command timestamps, so combo timers and cooldowns are testable and replayable.

---

## 2. Layers

```
┌────────────────────────────────────────────────────────────┐
│ ChainSweep.Godot  (Presentation: scenes, input, rendering, │
│                    audio, animation, shaders)              │
├────────────────────────────────────────────────────────────┤
│ ChainSweep.App    (run flow, shop flow, save/load,         │
│                    settings, leaderboard client, ViewModels)│
├────────────────────────────────────────────────────────────┤
│ ChainSweep.Core   (grids, generation, solver, scoring,     │
│                    combo, items, events, run, endless)     │
└────────────────────────────────────────────────────────────┘
```

---

## 3. Folder layout

```
ChainSweeper/
├─ README.md  CLAUDE.md  GAMELOGIC.md  ARTSTYLE.md  ARCHITECTURE.md
├─ ChainSweeper.sln
├─ src/
│  ├─ ChainSweep.Core/
│  │  ├─ Common/      Rng/Pcg32.cs, Rng/RngStreams.cs, Hash64.cs, BigScore.cs, Result.cs
│  │  ├─ Grid/        IGrid.cs, RectGrid.cs, HexGrid.cs, CellId.cs
│  │  ├─ Board/       BoardState.cs, CellFlags.cs, Generator.cs, Cascade.cs
│  │  ├─ Solver/      Solver.cs, Constraint.cs, FrontierSplit.cs, Enumerator.cs
│  │  ├─ Scoring/     ActionContext.cs, ScoreOp.cs, ScorePipeline.cs, Ledger.cs
│  │  ├─ Combo/       ComboState.cs, ComboRules.cs
│  │  ├─ Items/       ItemDef.cs, ItemInstance.cs, Triggers.cs, OpInterpreter.cs, Slots.cs
│  │  │               (now: ItemDef, ItemOp (value kinds + OpConditions, evaluated by a switch), ItemSlots,
│  │  │                PassiveStats, Trigger, IItemBehaviour/IItemHost, Behaviours/ SecondWind, DowsingRod)
│  │  ├─ Consumables/ ConsumableDef.cs, ConsumableRunner.cs (+ ConsumableSlots, ConsumableResult, ConsumableEffect)
│  │  ├─ Events/      IFieldEvent.cs, EventScheduler.cs, Sandstorm.cs, Fog.cs, Flood.cs,
│  │  │               Eclipse.cs, GoldRush.cs, BloodMoon.cs, Aftershock.cs, Mirage.cs
│  │  │               (now, M5: + EventDef, EventRules (chance/roll/pick), EventFactory, IEventHost,
│  │  │                VisibilityMask, GridDistance, EventType)
│  │  ├─ Run/         RunState.cs, AnteRules.cs, Targets.cs, Shop.cs, Economy.cs, Kits.cs, Stakes.cs
│  │  │               (now, M3: Shop, ShopOffer, ShopResult, Economy, CashOutBreakdown, BoardKind;
│  │  │                M4: RunState, AnteRules (targets, sizes, density, boss pick), BossDef,
│  │  │                Save/ RunSave, ShopSave, OfferSave, BoardSave, RunSnapshot, SaveCodec;
│  │  │                M7: KitDef, StakeDef, RuleModifiers, RunRules (kit + stakes + Gentle folded once at
│  │  │                run start), RunSetup, UnlockCondition, UnlockKind)
│  │  ├─ Meta/        (M7) Profile, ProfileStats, CollectionData, RunHistoryEntry, RunResult, RunEndCause,
│  │  │               ProfileRules (unlocks, collection, history, Gentle offer), ProfileUpdate, Discovery,
│  │  │               DiscoveryKind, StakeUnlock, ProfileCodec (profileVersion + migrations; no file IO)
│  │  ├─ Endless/     ChunkManager.cs, Chunk.cs, ChunkGenerator.cs
│  │  │               (now, M8: + ChunkCoord, ChunkLayout, FieldGrid (stitched IGrid over chunk slots),
│  │  │                ChunkPrefetcher (worker threads); BoardSession.Field.cs is the field's command flow)
│  │  ├─ Replay/      (M8) ReplayCodec (compressed command log), FieldSubmission, ReplayValidator,
│  │  │               ReplayVerdict, ReplayValidation; CoreInfo.cs holds the Core version / build id
│  │  ├─ Commands/    Dig.cs, Flag.cs, Chord.cs, UseConsumable.cs, CashOut.cs, Tick.cs
│  │  ├─ DomainEvents.cs
│  │  └─ Content/     ContentDb.cs, Tuning.cs, Dto/*.cs
│  ├─ ChainSweep.App/     RunController.cs, BoardController.cs, SaveService.cs,
│  │                      LeaderboardClient.cs, ViewModels/*.cs
│  │                      (not created yet: BoardSession drives the run flow, and the Godot SaveStore.cs does
│  │                       the file IO until a second front end needs this layer)
│  └─ ChainSweep.Godot/   (Godot project root)
│     ├─ project.godot
│     ├─ scenes/   Main.tscn, Board.tscn, Hud.tscn, Shop.tscn, CashOut.tscn, RunSetup.tscn, Endless.tscn
│     ├─ scripts/  BoardView.cs, TileRenderer.cs, InputRouter.cs, FxPool.cs, ComboBarView.cs,
│     │            ItemBarView.cs, ScorePanelView.cs, AudioDirector.cs, EventFx/*.cs
│     │            (now: Main.cs, BoardView.cs, HudView.cs, FxPool.cs, AudioDirector.cs, SfxSynth.cs,
│     │             HomeScreen.cs, PauseMenu.cs, SettingsScreen.cs, GameSettings.cs → user://settings.cfg,
│     │             WindowFit.cs, UiTheme.cs, ItemBarView.cs, ConsumableBarView.cs, ItemArt.cs, CashOutScreen.cs,
│     │             ShopScreen.cs, ShopCardView.cs, RunEndScreen.cs, SaveStore.cs → user://run_save.json,
│     │             M7: RunSetupScreen.cs, CollectionScreen.cs, HistoryScreen.cs, LeafIcon.cs,
│     │             ProfileStore.cs → user://profile.json,
│     │             M8: FieldView.cs, MinimapView.cs, CacheOfferPanel.cs, FieldEndScreen.cs, LeaderboardScreen.cs,
│     │             ILeaderboardClient.cs, LocalLeaderboardClient.cs → user://leaderboard.json,
│     │             SaveStore.FieldPath → user://field_save.json,
│     │             M9: Palette.cs (colour-blind / high-contrast presets), PixelGlyphs.cs + PixelFont.cs (bitmap
│     │             fonts), Numerals.cs, TileArt.cs + TileSprites.cs, IconArt.cs, UiArt.cs, Backdrop.cs (swirl + CRT
│     │             shaders), MusicSynth.cs, KeyAction.cs (rebindable keys),
│     │             SmokeTest.cs: `godot --path src/ChainSweep.Godot -- --smoke` (add `--screenshots` in a window to
│     │             save docs/screenshots/*.png), which saves to user://smoke_save.json, user://smoke_profile.json,
│     │             user://smoke_field_save.json, user://smoke_leaderboard.json and user://smoke_settings.cfg)
│     ├─ assets/   (ARTSTYLE.md §13)
│     └─ shaders/
├─ tests/
│  ├─ ChainSweep.Core.Tests/  Grid/ Board/ Solver/ Scoring/ Combo/ Items/ Events/ Run/ Endless/ Golden/ Replay/
│  └─ ChainSweep.Bench/       BenchmarkDotNet perf tests
├─ tools/
│  └─ ChainSweep.Sim/         headless bot for balance and soak tests
└─ data/
   tuning.json items.json consumables.json events.json bosses.json kits.json stakes.json targets.json
   (now: tuning.json (targets live in its `targets` block, M7 meta numbers in `meta`), items.json, consumables.json,
    bosses.json, events.json, kits.json, stakes.json — all embedded in Core)
```

---

## 4. Grid abstraction (rect + hex)

```csharp
public readonly record struct CellId(int Index);          // dense index 0..Count-1

public interface IGrid {
    int Count { get; }
    ReadOnlySpan<int> Neighbours(int cell);                // precomputed, 8 for rect / 6 for hex (fewer at edges)
    (int a, int b) Coords(int cell);                       // (x,y) rect or (q,r) hex — for rendering only
    int? CellAt(int a, int b);
    bool IsEdge(int cell);
    GridShape Shape { get; }                               // Rect | Hex (M6)
    int MaxDegree { get; }                                 // 8 rect, 6 hex: sizes solver/generator buffers
    int Distance(int a, int b);                            // Chebyshev (rect) / hex distance — every rule radius
    int HalfColumn(int cell);                              // screen column in half tiles: 2x rect, 2q + r hex
    int CentreCell { get; }                                // start tile: (W/2, H/2) rect, (0, 0) hex
}
```
- Neighbour lists are **precomputed once** into one flat `int[]` with an offsets array (CSR layout). No allocation per lookup.
- All board logic works on cell indices, so rect and hex share every algorithm (generation, cascade, solver, events).
- **M6:** `HexGrid(radius)` numbers its cells row by row from r = −R (top) to R; `CellAt` is O(1) through a row-start table; `Ring(cell)` is the distance from the centre, `IsEdge` is ring R. Nothing outside `Grid/` (and the renderer) asks for x/y or casts to `RectGrid`: Fog/Scan/cursor safety use `Distance`, the Sandstorm fill order uses `HalfColumn`, Flood bands use `Coords().b` (rows, b grows downward for both shapes) or `Distance(cell, CentreCell)` (rings), item `boardShape` / `onEdge` use `Shape` / `IsEdge`. `BoardSession.Grid`, `BoardShape` and `BoardSize` (side or radius) expose it to presentation; `NewHexBoard(radius, …)` starts a free hex board, and `SetBoardShape(shape)` is the dev hook that swaps a fresh run board.

---

## 5. Board state (struct-of-arrays, allocation-free)

```csharp
[Flags] public enum CellFlags : byte { Mine=1, Revealed=2, Flagged=4, Sand=8, Flooded=16, Defused=32, Gold=64, Stale=128 }

public sealed class BoardState {
    public IGrid Grid;
    public CellFlags[] Flags;          // per cell
    public byte[] Number;              // cached neighbour mine count, updated incrementally
    public int SafeHiddenCount;        // for Full Clear checks in O(1)
    public int MinesTotal, Version;    // Version++ on every change (cache key for solver/probability)
}
```
- **Numbers are cached** and updated incrementally when a mine moves (Aftershock): only the old and new cells' neighbours change (≤ 16 updates).
- **Cascade** is an iterative BFS with a reusable `int[]` queue and a `stamp[]` visited array (no `HashSet`, no recursion). It returns revealed cells with their ring index for the animation.

---

## 6. Time, combo and input

- Core keeps **no wall clock**. `Tick(dtMs)` advances combo timer and event cooldowns. Godot calls it from `_Process` with the real frame delta (clamped to 100 ms after a hitch, and 0 while paused).
- Commands carry the input timestamp: `Dig(cell, tMs)`. Presentation reads timestamps from Godot input events (`Time.GetTicksUsec()` when the event arrives in `_Input`), so the combo window is judged on when the player clicked, **not** when the frame ran.
- Order inside a frame: process queued input commands (by timestamp) → `Tick` the remainder → render.
- Timestamps are in **game time** (the sum of `Tick` deltas, `BoardSession.NowMs`): `tMs = NowMs + ms since the last Tick`. Real time spent paused never enters game time, so a click after a pause isn't judged as late.
- `data/*.json` is embedded into `ChainSweep.Core.dll` at build (`Tuning.LoadDefault()`, `ContentDb.LoadDefault()`); `Tuning.Load(path)` / `Tuning.Parse(json)` load an override (tests copy `data/` into their output).
- `ComboState { int Count; double RemainingMs; int MaxThisBoard; }` — pure data; `ComboRules` computes the window from tuning and modifiers (clamped to [1500, 8000] ms).

---

## 7. Scoring

```csharp
public sealed class ActionContext {
    public ActionKind Kind;                     // Dig | Chord | Scan | SandRedig
    public List<int> DirectCells, CascadeCells; // pooled lists
    public int ComboAfter;
    public BoardState Board; public RunState Run; public IFieldEvent? Event;
}
public readonly record struct ScoreOp(OpKind Kind, double Value, string Source); // AddChips | AddMult | MulMult

ScoreResult Score(ActionContext ctx) {
    var l = ledgerPool.Rent();
    BigScore chips = Base(ctx, l);              // tiles + chord bonus (GAMELOGIC.md §6.1)
    double mult = 1 + 0.5 * ctx.ComboAfter; l.Add("Combo", ...);
    foreach (var item in ctx.Run.Slots)         // slot order
        foreach (var op in item.OpsFor(Trigger.OnAction, ctx)) Apply(op, ref chips, ref mult, l);
    ApplyConsumables(ctx, ref chips, ref mult, l);
    ApplyEventModifiers(ctx, ref chips, ref mult, l);
    return new ScoreResult((chips * mult).Floor(), l);
}
```
- **`BigScore`**: a `double` mantissa + `int` exponent (base 10) struct, so Endless scores never overflow (`1e308` is not a cap). Fast path: values < 2^53 stay exact as `long`. Formatting per GAMELOGIC.md §6.4.
- Mult is a `double`. Display rounds to 1 decimal; the ledger keeps full precision.
- The **ledger** feeds the Tab breakdown, the item jiggle order, and golden tests.

---

## 8. Items and triggers

```json
{ "id": "metronome", "rarity": "Common", "price": 5,
  "triggers": [ { "on": "OnAction",
                  "ops": [ { "op": "AddMult", "value": { "per": "combo", "every": 5, "amount": 1 } } ] } ] }
```
- Triggers: `OnAction, OnReveal, OnFlag, OnComboTier, OnComboBreak, OnMineHit, OnBoardStart, OnBoardEnd, Passive`.
- Value expressions are a small, closed set: constant, `per(combo|correctFlags|directTiles|...)`, `if(condition)`. Conditions: `boardShape==hex`, `combo>=n`, `event==fog`, `directHasPair`, `directNumber>=n`, `onEdge`.
- `OpInterpreter` compiles each item's JSON to a delegate once at load (no per-action reflection or string parsing).
- Items with real special logic (Glass Cannon heart cost, Second Wind, Dowsing Rod) implement `IItemBehaviour` hooks; keep these rare.

---

## 9. Environment events

```csharp
public interface IFieldEvent {
    string Id { get; }  bool IsDebuff { get; }
    void OnBoardStart(BoardState b, EventContext c);
    void OnTick(double dtMs, BoardState b, EventContext c, List<DomainEvent> outEvents);
    void OnAction(ActionContext a, EventContext c);          // e.g. Flood counts actions
    void ModifyScore(ref BigScore chips, ref double mult);   // e.g. Blood Moon
    VisibilityMask? Visibility(int cursorCell);              // Fog / Eclipse rendering hint
}
```
- **`EventScheduler`** owns the single active event (GAMELOGIC.md §10.1: one per board). Replacing an event calls `OnBoardStart` on the new one with `replaced = true`, which sets the first cooldown to `1.5 × cooldown`.
- Cooldowns come from `tuning.json`; time cooldowns start at the first dig; all pause with the game.
- Fairness checks (Sandstorm cursor safety, Aftershock solvability, Flood skip) run inside the event before it emits changes.
- Fog/Eclipse never change state — they only return a `VisibilityMask` that Presentation uses. Pause hides the board for them.
- **Now (M5):** the real interface is internal and event-driven, not tick-driven. Its members are `Def`, `UsesCursor`, `OnBoardStart(host, firstCooldownFactor)`, `OnFirstDig`, `NextDueMs` + `OnDue` (absolute due time), `OnAction`, `OnReveal`, `BlocksDig`, `ComboWindowModifierMs`, `FinalMult` (a last ledger row), `Visibility(host, cursor)`, `ShownNumber` and `Hash`. Events act through `IEventHost`, which `BoardSession` implements explicitly: board, events RNG, cursor, now, solver, passive stats, `EmitEvent` and `AddGold`. `BoardSession.AdvanceTo` interleaves combo timeouts with the event's `NextDueMs` in time order, so ticks stay splittable. Tick allocates nothing with any event (AllocationTests; EventTickBenchmarks).
- **Selection:** `EventRules.Chance/Roll/Pick` use the board's `events` RNG stream (`RngStreams.Create(seed, Events, ante, boardIndex)`). A boss board takes `BossDef.Event` with its twist copy. Re-roll Weather calls `Pick` excluding the active event and activates the result as replaced.
- **Solver from state:** Aftershock and Mirage check fairness with `LogicSolver.CanClearFromState(board, numberUnknown?)`. It seeds from the revealed tiles, treats defused mines as known and player flags as unknown, and Mirage passes a mask of the lying numbers. Aftershock moves with `BoardState.MoveMine` and undoes the move when the check fails (one shift on 16×16 ≈ 98 µs).
- **Cursor:** `BoardSession.SetCursor(cell, tMs)` is logged as `CommandKind.Cursor` only while the event `UsesCursor` (Sandstorm, Aftershock), so other boards log nothing on mouse moves.

---

## 10. Generation and solver

### 10.1 Generator
```
Generate(grid, density, firstCell, rng):
  safeZone = firstCell + Neighbours(firstCell)
  repeat up to 300:
     place mines with a partial Fisher–Yates over non-safe cells   // O(mines)
     compute Number[] in one pass                                  // O(cells × deg)
     if Solver.CanClearFrom(firstCell): return
  density -= 0.01; retry
```
- Generation runs **on the first dig**, because it needs the first cell. It runs synchronously within a budget of < 8 ms for 16×16 (§12). If a board goes over budget, it finishes on a worker thread while the first dig animation plays, and the state is committed as soon as it's ready.

### 10.2 Solver (`CanClearFrom`)
1. Single-cell rules (n = flagged → rest safe; n − flagged = hidden → all mines).
2. Subset rule between constraints sharing cells.
3. Frontier split into independent components; enumerate components ≤ 24 unknown cells with backtracking + early pruning; global mine-count constraint across components.
4. Loop until no progress.
- Works on a scratch copy using `stackalloc`/pooled arrays. Incremental: re-check only constraints touching changed cells (dirty list).

### 10.3 Probability (for hints/bot only, not shown in base game)
Weighted enumeration with `C(U, M − m)`; log-space binomials. Cached by `BoardState.Version`.

---

## 11. Endless Field

- World = `Dictionary<ChunkCoord, Chunk>`; each chunk is a 16×16 `BoardState` slice with its own `RectGrid`, plus **border neighbour stitching** (neighbour lookups cross chunk edges through `ChunkManager`).
- A chunk is generated when the revealed area comes within 1 chunk of it. Generation seed = `Hash64(runSeed, cx, cy)`, so the world is the same for a seed regardless of exploration order.
- No-guess across borders: the new chunk's generator runs the solver over the **frontier band** (the 2-cell strip on both sides of the border) and rejects layouts that make the current frontier unsolvable.
- Memory: chunks farther than 6 chunks from the camera and fully resolved are **compacted** (flags + numbers packed into 1 byte per cell; render nodes released). Typical 1-hour session < 50 MB.
- Rendering only draws chunks intersecting the camera rect.

**As built (M8):**
- **Storage.** `ChunkManager` owns one `FieldGrid` (an `IGrid` + `ICascadeGate`) and one `BoardState` over **chunk slots**: cell = slot × 256 + local index. A slot's neighbour lists are stitched to the 8 neighbouring slots (CSR, stride 8, a degree per cell), so the usual cascade, chord, scoring and items run on the field unchanged. Vacant slot cells read as revealed. `Dictionary<ChunkCoord, Chunk>` holds every generated chunk (loaded or compacted) in creation order.
- **Generation.** `ChunkGenerator.Generate(seed, coord)` is pure (stream `Hash64(runSeed, "endless", cx, cy)`): a frame of `frontierBand + 1` rings placed blind, then an interior re-rolled until the border check passes (GAMELOGIC §13.1). Because a chunk only looks at its neighbours' frames, which are pure too, numbers are final when a chunk is created (its rim numbers count the neighbours' frame mines) and no stitching of numbers is ever needed. Typical cost: 0.35 ms near the start, ~3 ms at the density cap (bench).
- **When chunks load.** Only at fixed points of a command, so the world and its slot layout depend on the commands alone: before a dig / flag / chord / Scan, the clicked chunk and its neighbours; during a cascade, `ICascadeGate` holds back a 0 on a rim whose neighbour chunk isn't loaded, the gap is loaded and the cascade goes on from there; after a command, the neighbours of every chunk that got its first open tile. Logged commands store **world tiles** (`FieldGrid.Pack(x, y)`), never slot indices, because slots are reused.
- **Threading.** `ChunkPrefetcher` builds layouts on background threads for chunks within `endless.prefetchRadius` of the action into a concurrent dictionary. The manager takes a layout only when a command needs that chunk (and builds it on the spot otherwise), on the main thread. A layout is a pure function of (seed, coordinates), so the result is identical whether it came from a worker or not, whatever the timing (tested).
- **Compaction.** When the focus (the chunk of the last command, not the camera: Core has no camera) moves, loaded chunks farther than `endless.compactDistance` (6) chunks and not touched by this command are packed to one byte per tile (number in bits 0–3, Mine, Revealed, Flagged, Defused) plus a cache bit on the chunk, and their slot is freed for reuse. Hidden tiles pack too, so half-opened chunks behind the player don't stay loaded. A compacted chunk is reloaded, exactly as it was, when a command needs it. The board counters (flags, mines) stay world-wide. Compaction is invisible to the game: the state hash covers the world per chunk in packed form, summed over chunks, so it ignores slots, creation order and storage (tested by replaying the same commands with compaction on every move and with none). Measured: 1 hour of fast play (14,400 actions, ~290 chunks) peaks at ~0.8 MB of world data (budget 50 MB).
- **Zero allocation.** Digs, flags, chords, cascades across borders, cache picks and ticks allocate nothing once the chunks they touch exist; only creating or reloading a chunk allocates (tested with `AllocationProbe`).
- Rendering draws only the tiles inside the board area (`FieldView`), read through `ChunkManager.TryReadTile`.

---

## 12. Performance

### 12.1 Budgets
| Item | Budget |
|---|---|
| Frame | 60 fps minimum on integrated GPUs, target 144 fps; < 4 ms CPU per frame typical |
| Input → visible result | same frame (≤ 1 frame, < 7 ms at 144 Hz) |
| Dig + cascade + score (16×16) | < 0.5 ms |
| Board generation incl. no-guess (16×16, 20%) | < 8 ms median, < 30 ms p99 |
| Solver incremental check | < 1 ms |
| GC allocations during a board | **zero** per action in Core (pooled lists, structs) |
| Memory | < 300 MB total; Endless < 50 MB for world data |

Measured (M8, Release, this dev machine): Endless chunk generation with border no-guess 0.34 ms near the start, 3.1 ms at the density cap (~950 B, the chunk itself); a field dig whose cascade crosses a chunk border 168 µs mean, 222 µs P95 (its ~850 B is the chunks it creates; digs in existing chunks allocate nothing, tested); 1 hour of play at 4 actions/s (14,400 actions, 287 chunks): 0.8 MB world data peak, 55 chunks loaded, checked on every bench run (`FieldMemoryCheck`, fails the run over 50 MB).

### 12.2 Techniques
- **Rendering tiles:** one `MultiMeshInstance2D` per tile layer (base, number, overlay) using a texture atlas; each tile is an instance with per-instance custom data (atlas frame, tint). 16×16 = 256 instances; Endless renders only visible chunks. Avoid one `Sprite2D` node per tile.
- **Dirty updates:** Core emits changed cell indices; `TileRenderer` updates only those instances.
- **FX pooling:** score popups, particles, shards come from `FxPool` (pre-allocated, recycled). No `instantiate()` during play.
- **Text:** score labels update their string only when the value changes; use cached formatted strings for small numbers.
- **Shaders:** the swirl background is one full-screen quad, computed at a lower internal resolution (½) and upscaled smoothly; CRT/bloom are optional passes. (M9: the swirl runs at the 960×540 viewport resolution, not ½; CRT is built, bloom isn't.)
- **Generated sprites (M9):** tiles, digits, icons, cards and fonts are built into `ImageTexture`s once per size (and per palette version) and cached; drawing uses `DrawTexture`, never runtime scaling or rotation of pixel sprites.
- **No LINQ, no closures, no boxing** in hot paths (Core actions, Tick, rendering updates).
- **Threading:** only board generation (and Endless chunk generation) may run on a worker thread; results are committed on the main thread.
- **Audio:** pre-loaded short SFX in an `AudioStreamPolyphonic`; combo notes are pitch-shifted from one sample set.
- **Benchmarks:** `ChainSweep.Bench` with BenchmarkDotNet for generation, cascade, solver, scoring; CI fails if a benchmark regresses > 20%.

---

## 13. RNG streams

`Pcg32` seeded per stream via `Hash64(runSeed, streamName[, extra])`:
`board`, `events`, `shop`, `packs`, `loot`, `bosses`, `shape`, `endless`, `cosmetic`. A Small/Big Field's shape is rolled on `Hash64(runSeed, "shape", ante, boardIndex)` (M6).
Presentation may use only `cosmetic`. Each board's generator gets `Hash64(runSeed, "board", ante, boardIndex)`, so shop rerolls never change the boards. In a run, `boardIndex` is the board's place in its ante (0 Small, 1 Big, 2 Boss). Each ante's boss is drawn from `Hash64(runSeed, "bosses", ante)`. The shop uses `Hash64(runSeed, "shop", visit)`, and its live RNG state is saved with an open shop.

---

## 14. Save, replay and leaderboards

- **Save:** after each board and in the shop (JSON, `saveVersion`, migrations). Mid-board saves store the board seed + the timed command log and replay it on load.
  - **Now (M4):** `BoardSession.CreateSave()` returns a `RunSave` and `SaveCodec.ToJson`/`FromJson` turn it into JSON (System.Text.Json source generation, camelCase, enums as strings, unknown keys rejected). Core does no file IO. The Godot `SaveStore` writes `user://run_save.json` through a temp file and a rename.
  - **Fields:** `saveVersion`, `runSeed`, `ante`, `boardInAnte`, `hasWon`, `boardsWon`, `hearts`, `gold`, `totalScore` (a BigScore string), the best-action stats, item ids plus per-slot behaviour state, consumable ids, the pending Double Down, `shopVisit` and `clockMs`. Exactly one of these follows:
    - `shop` (an open shop): rerolls, free rerolls, the shop RNG state and increment, and the offers as id + sold.
    - `board`: the run state captured at **board start**, plus `board.commands`, the board's command log.
  - **Loading:** `LoadSave` rebuilds a board save from the run seed, restores the board-start state and replays the log through `Execute`. A shop save restores the shop with no board.
  - **M5 fields:** `boss` (the ante's boss id) and `board.event` / `board.eventReplaced` (the board's start event). A Re-roll Weather swap is an ordinary logged UseConsumable, and cursor moves on cursor events are logged. The state hash also covers the event slot (`EventScheduler.Hash`), the events RNG and, on cursor events, the cursor.
  - **M6 fields:** `board.shape` (`Rect`/`Hex`) and `board.size` (side or radius; 0 = from the ante rules). Loading rebuilds the board with that shape and size, so a dev-forced shape replays too. The state hash covers shape and size.
  - **M7 fields:** `kit`, `stake`, `gentle`, `seeded`. Loading applies them before anything else (kit slots, starting hearts, the stake's prices for a restored shop). The state hash covers the kit id, stake level, Gentle and seeded flags, the slot capacity and the Gambler Kit's pending reward.
  - **Versions:** `SaveCodec.CurrentVersion` is 5 (v4 → v5: `mode` "Run"; v1 → v2: `boss` defaults to `the_hourglass`, `board.event` to `normal`; v2 → v3: `board.shape` defaults to `Rect`, `board.size` to 0; v3 → v4: `kit` "classic", `stake` "white", `gentle` and `seeded` false). `Migrations[i]` upgrades JSON v(i+1) to v(i+2) on a `JsonNode`. A save that is newer than the build, has no version or is broken is refused (`FormatException`), and the game then ignores it.
  - **When saved:** after a cash out, after every shop action, at the start of every board, on pause → Home and on window close. The save is deleted when a run is lost or ended, or when a new run starts.
- **Profile (M7):** a separate file from the run save. `Profile` is plain data (lists and dictionaries, no logic); `ProfileRules` (Core) updates it at board start, after shop actions, after each cash out (`RecordBoardWon`) and once at run end (`RecordRunEnd(profile, session, abandoned, date)` — the date comes from the caller because Core never reads the clock), never per action, so the hot paths are untouched. `ProfileCodec` has its own `profileVersion` (1) and the same migration/refusal rules as `SaveCodec`. The Godot `ProfileStore` writes `user://profile.json` through a temp file and a rename; an unreadable profile is moved to `profile.json.bad` instead of being overwritten.
- **Command log (M4):** `BoardSession` logs every command while a board is active (Dig/Flag/Chord/UseConsumable with their `tMs`, plus SwapItems). Ticks are not logged one by one. Before the next logged command, and on save, the clock is written once as `AdvanceClock(absoluteMs)`. This works because the combo timer is an absolute deadline (`ComboState.DeadlineMs`, `ConsumableRunner.FreezeUntilMs`) rather than a draining counter, so time cut into more or fewer ticks gives bit-identical state. The log is a `List<Command>` pre-sized to cells × 8 and cleared on each new board, so logging allocates nothing per action. Dev hooks (`SetItem`, `SetConsumable`) before the first command re-snapshot the board start. After that they are not replayable.
- **State hash:** `BoardSession.StateHash()` covers the run, slots, gold, hearts, scores and the shop. While a board is live it also covers the board cells, combo deadline, freeze, cursor, RNG positions and ledger. A closed shop contributes only its visit number.
- **Replay:** a run = seed + list of `(command, tMs)` + tick deltas. `Replay` tests assert identical final state hash.
- **Leaderboards (daily/Endless):** submit seed, score, and the compressed replay; the server re-simulates the replay headless with the same Core build before accepting the score. Reject if the Core version differs.
  - **Now (M8, Endless Field):** `BoardSession.CreateFieldSubmission(player, date)` gives a `FieldSubmission`: `CoreVersion` (`CoreInfo.BuildId` = `CoreInfo.Version` "0.8.0" + a hash of the embedded rule data), seed, exact score string, `StateHash` (taken the moment the field ended), max combo, distance, tiles, chunks, end reason and the replay. `ReplayValidator.Validate` refuses a different Core build, decodes the replay (limits from `leaderboard.*`), re-simulates it on a fresh session from `StartField(seed)`, and accepts only if the replay ends the field exactly at its last command and the score, the end hash and every shown stat match (`ReplayVerdict`). The Godot `ILeaderboardClient` is async so a server client can replace the only implementation, `LocalLeaderboardClient` (user://leaderboard.json, best first, no network), which validates before it writes.
  - **Replay format** (`ReplayCodec`, v1): `"CSRP"`, a format byte, a varint command count, then per command its kind byte, a zigzag varint of the cell delta from the previous command, a zigzag varint slot, and the timestamp as the XOR of its IEEE bits with the previous one's (trailing-zero count + varint), all raw-DEFLATE compressed (base64 as text). Bit-exact round trip; broken, truncated, unknown-format or oversized data is a `FormatException`.
  - **Field saves (save v5):** `mode` (`Run` / `Field`; the v4 → v5 migration sets `Run`) and, for a field, `board.replay` (the compressed log) instead of `board.commands`. Loading starts the field from its seed and replays. A field is saved in its own file (user://field_save.json) at its start, on pause → Home and on window close, and deleted when it ends. A field starts at game time 0 so it replays the same on a fresh session.

---

## 15. Testing

| Suite | Covers |
|---|---|
| Golden | worked example **1,552**; swapped order **1,437** (GAMELOGIC.md §6.3) |
| Grid | rect/hex neighbour counts, edges, hex tile count `3R²+3R+1` |
| Board | numbers, cascade, chord (incl. wrong-flag chord), Full Clear, defused mines |
| Solver | handcrafted puzzles; 10,000 seeds per size are no-guess; perf under budget |
| Combo | window table, clamps, flags don't refill, dead-click break, timestamps |
| Items | each item's ops; slot order; JSON compile errors fail at load |
| Events | one event per board; cooldowns; replaced event 1.5× first cooldown; fairness checks |
| Run | targets per ante, cash out, overflow gold, interest, shop rerolls, stakes |
| Endless | deterministic chunks per seed regardless of order (generator, manager, prefetcher); stitched numbers; border no-guess re-checked on a stitched 5 × 5-chunk board for many seeds; cascade and chord across borders; caches; compaction invisible (same hash with and without) and pack round trip; bounded memory over a long session; field save → load → equal hash |
| Replay | record → replay → equal hash; save → JSON → load round trips (shop and mid-board); version/migration refusal; replay codec round trip and broken data; validator accepts a genuine field and rejects a tampered score / hash / stat / command, a different Core version, unfinished, padded and illegal replays |
| Sim | bot plays 5,000 runs per kit; reports ante reached, score curve, item pick rates |

`dotnet test` must pass before every commit.
