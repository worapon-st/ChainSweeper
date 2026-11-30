# CLAUDE.md — instructions for coding agents

You are working on **CHAIN SWEEP**, a 2D endless score-attack Minesweeper roguelite (Balatro-style Chips × Mult scoring, combo timer, items, one environment event per board, rect and hex boards).

## Read first (in this order)
1. `GAMELOGIC.md` — the rules. **Source of truth for gameplay.**
2. `ARCHITECTURE.md` — code structure, data model, performance budgets.
3. `ARTSTYLE.md` — visuals, UI layout, UX and animation rules.
4. `README.md` — project overview and build steps.

## Stack
- **Godot 4.7** (.NET edition, pinned to **4.7.2-stable**) · C# 12 · target `net8.0` · xUnit · BenchmarkDotNet
- The Godot project uses `Godot.NET.Sdk/4.7.2`. Don't change the engine or SDK version unless asked (see ARCHITECTURE.md "Engine version").
- When you look up Godot APIs, use the **4.7** docs (docs.godotengine.org/en/4.7). Many online examples are for Godot 3 or early 4.x and use old names.
- Rules library: `src/ChainSweep.Core` (no Godot references)
- Godot project: `src/ChainSweep.Godot`

## Commands
```bash
dotnet build ChainSweeper.sln
dotnet test tests/ChainSweep.Core.Tests
dotnet run -c Release --project tests/ChainSweep.Bench      # perf benchmarks
dotnet run --project tools/ChainSweep.Sim -- --runs 1000     # balance bot (M7: --kit ID, --stake ID|N|all, --all-kits)
godot --path src/ChainSweep.Godot                            # run the game (Godot 4.7.2 .NET on PATH as `godot`)
godot --headless --path src/ChainSweep.Godot --quit          # import / smoke check
```

## Hard rules
1. **`ChainSweep.Core` must not reference Godot**, read the system clock, or use `System.Random`. Time comes from `Tick(dtMs)` and command timestamps; randomness from `RngStreams`.
2. **No magic numbers.** Every rule value goes in `data/tuning.json` (or the content JSON) and is read through `Tuning`. If you add one, also add it to GAMELOGIC.md.
3. **Tests with every rule change.** Add or update tests in the same commit. `dotnet test` must pass before you commit.
4. **Golden tests never change** without the rules changing first: scoring example **1,552** and swapped order **1,437** (GAMELOGIC.md §6.3).
5. **One event per board.** Never write code that lets two environment events be active at once.
6. **Zero allocations per action in Core hot paths** (dig, chord, cascade, score, tick): no LINQ, closures, boxing or new lists — use pools and spans.
7. **Presentation never mutates state.** It sends commands and animates returned `DomainEvent`s. Animations never block input.
8. **Pixel rules:** integer scaling, nearest filtering, no runtime scaling or rotation of pixel sprites except the documented exceptions (item jiggle uses pre-drawn frames).
9. Don't add packages without a reason written in the commit message.

## When something is unclear
- If docs disagree: GAMELOGIC.md wins for rules, ARCHITECTURE.md for code, ARTSTYLE.md for visuals.
- If a rule is missing or ambiguous, **don't guess**: add an entry to "Open questions" at the bottom of this file, pick the simplest reasonable behaviour behind a tuning flag, and say so in your summary.

## Code style
- C#: file-scoped namespaces, `sealed` by default, `readonly record struct` for small values, nullable enabled, warnings as errors in Core.
- Names: `PascalCase` types/methods, `_camelCase` private fields, JSON ids `lower_snake_case`.
- One public type per file; folder = namespace.
- Comments explain *why*; link the rule: `// GAMELOGIC §7: flags don't refill the combo`.

## Definition of done (every task)
- [ ] Builds with no warnings in Core
- [ ] Tests added/updated and passing
- [ ] No new hot-path allocations (check with the benchmark if you touched one)
- [ ] Docs updated if behaviour or numbers changed
- [ ] Short summary: what changed, why, any open questions

## Milestones (build in this order)
| # | Milestone | Done when |
|---|---|---|
| M0 | Setup | solution, Godot project at 960×540 ×2, CI running `dotnet test` |
| M1 | Rect board | no-guess generation, dig/flag/chord (LMB/RMB), cascade, Full Clear; playable with placeholder tiles |
| M2 | Score + combo | per-action Chips × Mult, ledger, combo timer with timestamps, combo bar UI; golden tests green. **Playtest: is fast clicking fun on its own?** |
| M3 | Items + shop | 5 ordered slots, ~10 items, consumables, shop, economy, cash out |
| M4 | Run loop | antes, targets, boss boards, hearts, game over/win, save/load |
| M5 | Events | Sandstorm, Fog first; then Flood, Eclipse, Gold Rush, Blood Moon; bosses (Aftershock, Mirage); one-per-board + cooldown rules |
| M6 | Hex boards | `HexGrid`, hex rendering and picking, hex items |
| M7 | Meta | kits, stakes, collection, run history, Gentle seed offer |
| M8 | Endless Field | chunk manager, border no-guess, minimap, leaderboard with replay validation |
| M9 | Art + juice | final art per ARTSTYLE.md, animation, audio, accessibility, settings |
| M10 | Release | performance pass against ARCHITECTURE.md §12, daily seed, builds |

Work on one milestone at a time. Keep commits small (one feature or fix each).

## Open questions
_(Agents: append here, with date and context.)_
- Should a dead click (LMB on a number that can't chord) break the combo, or only flash? (Current: breaks.)
- Should Cash Out be automatic when the board is fully cleared? (Current: yes, Full Clear ends the board.)
- 2026-11-25 (M1–M2 Core): Wrong-flag chord (GAMELOGIC §15) — does the detonation break the combo before the chord's safe tiles score (they score at combo 1) or after (they score at old combo + 1, then break)? Current: before. Flag: `chord.wrongFlagBreaksComboBeforeScoring`.
- 2026-11-25 (M1–M2 Core): Is LMB on a satisfied number with no hidden neighbours left a dead click? Current: no, it does nothing. Flag: `combo.satisfiedNumberWithNothingToOpenIsDeadClick`. LMB on a revealed 0 or a defused mine also does nothing (they aren't "numbers").
- 2026-11-25 (M1–M2 Core): Does the NICE! tier's +$1 (and other tier rewards) pay every time the tier is reached, or once per board? Core emits `ComboTierReached` each time the combo climbs into a tier; payout is M4's call.
- 2026-11-25 (M1 Godot): ARTSTYLE's 26 px tiles + 2 px gaps make a 16×16 board 446 px tall, but the board area is 416 px. Current: keep the 2 px gap and shrink tiles to fit (24 px at 16×16). (Resolved in M4: board size and density now come from `tuning.run`, and the exports on `Main` are gone.)
- 2026-11-25 · ~~Home "Play" always starts a new run, and pause → Home abandons the current run.~~ Resolved in M4: Home shows CONTINUE when a save exists, and pause → Home saves. PLAY still starts a new run and drops the old save.
- 2026-11-25 · Window "Auto" scale = largest integer multiple of 960×540 whose decorated window fits the usable screen; on a 1080p desktop with a taskbar that is ×1 (960×540) windowed, ×2 only in fullscreen. Is ×1 windowed acceptable, or should the default be fullscreen?
- 2026-11-25 · Presentation FX/animation run on game time (BoardSession.NowMs), so they freeze while paused. Sounds and FX play one per kind per command (a mine hit plays its thump instead of the combo-break scratch).
- 2026-11-25 · The "Flashing" setting (ARTSTYLE §12) currently turns off the mine-hit tile flash only; tier-up and Aftershock flashes will respect it when they exist.
- 2026-11-25 (M3) Items with no effect this action (+0 chips / ×1 mult) leave no ledger row and don't jiggle. Flag: `scoring.skipIdentityItemOps` = true.
- 2026-11-25 (M3) Can the shop offer an item you already own? Current: no, and no duplicates on one shelf. Flag: `items.allowDuplicateItems` = false.
- 2026-11-25 (M3) Can consumables be sold? GAMELOGIC only gives an item sell price. Current: yes, for floor(price / 2). Flags: `consumables.canSell`, `consumables.sellPriceDivisor`.
- 2026-11-25 (M3) Does Scan flag the mines in its 3×3? Current: no, they stay hidden. Flag: `consumables.scanFlagsMines` = false. Scan skips flagged tiles, and it is rejected (and kept) with no target or nothing to reveal.
- 2026-11-25 (M3) Is interest counted on gold before or after the board payout? Current: before. Flag: `economy.interestOnGoldBeforePayout`.
- 2026-11-25 (M3) Combo tier gold (§7) is paid each time a tier is reached, and is shown as a cash-out line. Flag: `economy.tierRewardsPaidAtCashOut`; false pays it at once.
- 2026-11-25 (M3) Overflow bonus (§5.2): "+$1 per extra 25% of target". Implemented as one dollar per **full** 25% above the target, rounded down.
- 2026-11-25 (M3) Does a reroll also replace the consumable offers? Current: yes. Flag: `shop.rerollIncludesConsumables`.
- 2026-11-25 (M3) Packs are not stocked: GAMELOGIC gives no pack price. Legendaries (Chain Reactor) are therefore unobtainable for now. Flag: `shop.legendaryInShop` = false.
- 2026-11-25 (M3) Freeze stacks: a second one adds 8 s to the remaining time. Double Down is rejected while one is pending, and a pending one carries over to the next board.
- 2026-11-25 (M3) Second Wind is used by the first mine dig of a board even at combo 0, when there is nothing to save.
- 2026-11-25 (M3) Defuser's Calm counts correct flags, so its ledger row tells the player how many of their flags are right. Is that intended?
- 2026-11-25 (M3) ~~Until M4 every board is Small with `economy.defaultTarget` and pays out even below target.~~ Resolved in M4: targets come from the ante (`tuning.targets`), and `defaultTarget` is removed. A Full Clear below the target ends the run, and CASH OUT (button or Enter) is offered as soon as the target is reached.
- 2026-11-25 (M3) Skipped content:
  - ~~Hex Key~~ (done in M6).
  - ~~Sand Sifter, Fog Lamp, Re-roll Weather~~ (done in M5).
  - Chain Reactor (Legendary, packs only).
  - ~~Spare Heart~~ (done in M4: `onPurchase.hearts`, and see the heart cap question below).
- 2026-11-26 (M4) Is there a heart cap? GAMELOGIC doesn't give one. Current: no cap (`hearts.maxHearts` = 0, where 0 means no cap). Spare Heart sells for $0 (`sellPrice` in items.json), and selling it doesn't take the heart back.
- 2026-11-26 (M4) Boss Tag (§10.5: "a free pack or a free shop reroll, player's choice"). Packs aren't stocked, so the tag is always 1 free reroll in the next shop (`bosses.tagFreeRerolls`). A free reroll doesn't raise the next reroll's price.
- 2026-11-26 (M4) ~~Bosses that need an event can't be drawn until M5, so every Boss Field is The Hourglass.~~ Resolved in M5: `bosses.eventBossesEnabled` = true, so the Dune, Veil, Quake and Liar can be drawn. The Hive is on since M6 (`bosses.hexBossesEnabled`). The M5 hook is in `BoardSession.StartRunBoard`. Should a boss be allowed to repeat across antes? Current: yes, the draw is independent per ante.
- 2026-11-26 (M4) §5.1 says "display rounds to 3 significant figures". Current: the target is exact, and only the label rounds (`display.targetSignificantFigures`), to the nearest value: 40,265 shows as "40,300", so a board can show "40,300" while 40,265 is enough. Should the label round down instead?
- 2026-11-26 (M4) Does an early cash out get the Full Clear bonus? Current: no, and the board ends (`BoardEndReason.CashOut`). The overflow, combo, tier and interest lines still pay.
- 2026-11-26 (M4) Endless after the win: the win screen appears after the Ante-8 boss's tally and offers CONTINUE (ENDLESS) or END RUN (`run.endlessAfterWin`). Endless targets grow ×2 per ante (`targets.endlessGrowth`), and size and density stay at their caps. The win counts once (`RunState.HasWon`), and a later game over in Endless shows the normal run-over screen.
- 2026-11-26 (M4) The targets table lives in `tuning.json` (`targets` block) instead of a separate `targets.json` as ARCHITECTURE §3 lists. Is that OK?
- 2026-11-26 (M4) Saves: a shop save drops the finished board (it is never used again), so Continue in the shop shows no board behind it. Dev hooks (`SetItem`/`SetConsumable`/`SetGold`/`SetHearts`) used after a board's first command are not in the command log and won't replay. The App layer (SaveService) isn't created yet; the file IO is `scripts/SaveStore.cs` in Godot.
- 2026-11-26 (M4) R during a run starts a new run straight away and deletes the save, with no confirmation. Should it ask first?
- 2026-11-26 (M5) Re-roll Weather is rejected on a boss's event (`events.rerollWeatherOnBoss` = false) and on a Normal board (`events.rerollWeatherOnNormal` = false), and after the first dig (TooLate). In every case the consumable is kept. The new event is never Normal and never boss-only.
- 2026-11-26 (M5) Flood: if the player opens the last dry safe tiles, the water recedes a row at a time until one is dry (`flood.recedeWhenNoDryTile`). Open tiles under water keep their numbers. A dig on a flooded hidden tile does nothing and leaves the combo alone: it isn't a dead click.
- 2026-11-26 (M5) Gold Rush: veins are placed after the board's first action, and a vein opened by a cascade still pays (`gold_rush.paysOnCascade`).
- 2026-11-26 (M5) Aftershock never moves a flagged mine (`aftershock.canMoveFlaggedMines` = false). Fairness: a move is kept only if the board can be cleared from the visible state without trusting flags. The 30 s cooldown starts at the first dig.
- 2026-11-26 (M5) Mirage picks a new liar after each action until there are 3 (`mirage.liars`). The lie shifts the shown number by ±1 and is never 0 or above the neighbour count. Chords and scoring use the true number. Should a chord on a liar follow the shown number instead?
- 2026-11-26 (M5) Sandstorm can bury revealed 0 tiles too. A re-dig is an action (combo +1) worth one cascade tile, or one direct tile with Sand Sifter. Sand Sifter is a Passive Uncommon, and it's in the shop on every board, not only on Sandstorm boards.
- 2026-11-26 (M5) A replaced Eclipse (factor 1.5) only lengthens the fade for the tiles of the first action. Later tiles fade after the normal 2.5 s.
- 2026-11-26 (M5) Presentation: the Sandstorm wind warning always blows left to right. The Fog and Eclipse cursor isn't logged because those events never change state, so replays don't need it. Sandstorm and Aftershock log every cursor move to another tile.
- 2026-11-26 (M5) The board command log is pre-sized to cells × 16 because cursor moves are logged. A very long board on a cursor event can still grow it, which is one amortised allocation and not per action.
- 2026-11-26 (M5) ~~The Flood code assumes a rect grid (rows from the bottom). How should hex Flood rise? (M6)~~ Resolved in M6, see below.
- 2026-11-26 (M6) Hex Flood: GAMELOGIC says "1 ring band (hex, from the bottom)", which can mean rows or rings. Current: one tile row per rise from the bottom row (r = R), like rect, so the water still comes up from the bottom of the screen. Flag: `flood.hexRisesByRow` = true in events.json; false floods rings from the rim inward.
- 2026-11-26 (M6) The Hive can't be drawn at Ante 1, because GAMELOGIC says hex boards appear from Ante 2 and the Hive radius at Ante 1 isn't given. Flag: `bosses.hexBossesFromHexAnte` = true. So Ante 1 draws among 5 bosses, and from Ante 2 among 6.
- 2026-11-26 (M6) Hex density: the rect density (boss bonus included, capped at 20%) + 3%, capped at `run.hexDensityMax` 23%. GAMELOGIC gives no hex cap. The Hive at Ante 3+ (20% + 3%) hits it. Should the hex cap be 20% too?
- 2026-11-26 (M6) The hex radius formula isn't in GAMELOGIC, only the table (Ante 4 → 6, Ante 8 → 8). Current: `5 + floor((ante − 1) × 0.5)` (`run.hexRadiusAnte1`, `hexRadiusPerAnte`, `hexRadiusMax`). Big +1 / Boss +2 reuse `sizeBonusBig` / `sizeBonusBoss`, capped at 8, so Ante 5+ Boss and Ante 7+ boards are all radius 8.
- 2026-11-26 (M6) Hex shape roll: its own `shape` RNG stream (run seed, "shape", ante, board of the ante), so shop rolls never change it. A Boss Field is hex only when its boss is The Hive. The Hive plays Normal (no event).
- 2026-11-26 (M6) Presentation: revealed hex tiles use a 3-shade pattern (a checker needs a 2-colourable grid; hexes aren't). ARTSTYLE §4.3 said "odd rows offset", but the big-hexagon axial layout offsets every row by half a tile; ARTSTYLE is updated. Hex tiles are drawn as polygons until the hand-drawn hex sprite set exists (M9). The Sandstorm wind arrow still blows left to right.
- 2026-11-26 (M6) Hex Key stacks with Corner Store on the rim. Lucky Seven can never fire on hex (numbers stop at 6). Should Lucky Seven be kept out of the shop on hex-heavy runs (e.g. the Hex Kit in M7)?
- 2026-11-26 (M6) The Core tests run with tiered JIT compilation off (`TieredCompilation` false in the test csproj): with it on, tier-0 → tier-1 transitions put a few runtime bytes on the test thread at random moments and made the zero-allocation tests flake (16–4,000 B, rect and hex alike).
- 2026-11-26 (M7) Kit unlock conditions aren't in GAMELOGIC (only "unlocks add new kits"). Current (`data/kits.json` → `unlock`): Hex Kit = beat The Hive, Speed Kit = reach a x20 combo, Gambler Kit = reach Ante 5, Desert Kit = beat The Dune, Lantern Kit = beat The Veil.
- 2026-11-26 (M7) Are stakes unlocked per kit (Balatro) or once for all kits? Current: for all kits — winning on stake n with any kit unlocks n + 1. Flag: `meta.stakeUnlocksPerKit` = false.
- 2026-11-26 (M7) Do typed-seed runs count for unlocks, stats and the Gentle streak? Current: no (they still fill the collection and history). Flag: `meta.seededRunsCountForUnlocks` = false. Gentle runs do count for unlocks: `meta.gentleRunsCountForUnlocks` = true.
- 2026-11-26 (M7) Gentle streak: does an abandoned run count as a loss? Current: no, it leaves the streak as it is (`meta.gentleAbandonCountsAsLoss` = false). A loss at Ante 3+ or a win resets it. Declining the offer also resets it (the offer is for one run); the answer is taken when START is pressed. Is "+2 s" on top of the kit and stake windows (Speed Kit + Blue + Gentle = +2.5 s)? Current: yes, it sums.
- 2026-11-26 (M7) Desert / Lantern Kit on a Boss Field with its own event (The Dune, The Veil, Aftershock, Mirage bosses): current: the boss keeps its event. Flag: `meta.kitEventReplacesBossEvent` = false. On a boss without an event the kit's event is forced. The forced event counts as replaced (§10.1.3), so its first trigger waits 1.5x its cooldown.
- 2026-11-26 (M7) Orange + Purple: is Re-roll Weather $8 or $9? Current: $8, the override is the final price (`meta.stakePriceOverrideIsFinal` = true). Purple's +$1 doesn't apply to rerolls (`meta.stakeSurchargeOnRerolls` = false); sell prices stay half the list price.
- 2026-11-26 (M7) Black ("Mirage can appear on any board"): current: Mirage joins the Small/Big Field roll with weight 15 (`data/stakes.json` → `extraEventWeights`), still under the per-ante event chance (§10.4) and the one-event rule. Re-roll Weather can pick it too.
- 2026-11-26 (M7) Gold "targets x1.5" on top of Green's x1.2: current: they multiply (x1.8). Should Gold replace Green's multiplier (x1.5 total)?
- 2026-11-26 (M7) Gambler Kit "forced 50/50": current: a dig is a forced guess when the logic solver finds no provably safe hidden tile from what is open, before the dig (any odds, not only exactly 50/50; Mirage liars are not taken into account). Safe → the next scoring action gets x2 mult (after Double Down, before the event mult); it doesn't stack and ends with the board. The value is `guessRewardMult` in `data/kits.json`.
- 2026-11-26 (M7) Speed Kit "2 hearts" plus Red's -1 heart = 1 heart; hearts never start below `meta.minStartingHearts` 1. Should Red instead be skipped for kits with 2 hearts?
- 2026-11-26 (M7) When is a win recorded? Current: at the cash out that beats the Ante-8 boss (stake unlock at once), and the history entry is written when the run ends (END RUN, or a later loss in Endless; both are a win). History keeps `meta.historyMax` 200 entries.
- 2026-11-26 (M7) The collection counts an item or consumable as seen when it is held or offered in a shop, an event when a board starts with it, a boss when its Boss Field starts. GAMELOGIC §14 mentions achievements; none exist yet.
- 2026-11-26 (M7, resolved) Zero-allocation test flakes (1.9–8 KB, random test each time, ~25% of full runs) came from a GC landing during the measurement and skewing the per-thread counter by up to one ~8 KB allocation quantum, not from Core. Fix: `Perf/AllocationProbe` measures inside a no-GC region, and the allocation tests run in a non-parallel collection. 0 fails in 30 full runs; `AllocationProbeTests` checks the probe still sees a real allocation. The M6 tiered-JIT setting may no longer be needed; left as is.
- 2026-11-26 (M8) Field rules GAMELOGIC §13 leaves open, all in `tuning.json` → `endless`: no events, kits or stakes in the field (Classic on White); 3 hearts; the start tile is the middle of chunk (0, 0) with a mine-free 3×3; density 0.13 + 0.002 per chunk of distance, capped at 0.22; "every 4th chunk" holds a cache = chunks with both coordinates even (`cacheChunkSpacing` 2).
- 2026-11-26 (M8) Caches: 1 of `cacheOffers` 3 items or skip; Legendaries allowed (`cacheIncludesLegendary` true, the only way to get Chain Reactor); `cacheExcludedItems` drops hex/event/shop items; a cascade opens a cache (`cacheOpensOnCascade` true); caches found while an offer is open queue (max 32; more are lost). Is that the intended reward shape?
- 2026-11-26 (M8) Border no-guess is checked per chunk against its neighbours' frames (2-tile band, no mine count). A chunk that fails all `maxAttempts` 20 re-rolls keeps its best layout and is counted as a generation failure (~9 % near the start, ~25 % at distance 20, more at the density cap). Should a failed chunk be made safe another way (e.g. lower density, or a pre-opened hint tile)?
- 2026-11-26 (M8) Compaction focus is the chunk of the last command, not the camera (Core has no camera). Any loaded chunk farther than `compactDistance` is packed, half-opened ones too, not only "fully resolved" ones as ARCHITECTURE §11 first said; it is invisible to play and to the hash.
- 2026-11-26 (M8) Dowsing Rod, Scan and other "whole board" effects only see loaded chunks (the action's surroundings), not compacted ones.
- 2026-11-26 (M8) `StartField` resets the game clock to 0, so a field replays the same on any session. Fields are not written to the profile run history or collection, and they have their own save file (user://field_save.json) next to the run save.
- 2026-11-26 (M8) The field end screen submits to the local leaderboard at once (player name "PLAYER": there is no name entry yet). Submitting the same replay twice keeps one entry. The leaderboard keeps 100 entries, best score first.
- 2026-11-26 (M9) Combo assist (ARTSTYLE §12: +1 s window, marks the run "assisted") is not built: it changes a rule and GAMELOGIC has no entry for it or for an "assisted" leaderboard flag. Should it go into GAMELOGIC (and `tuning.json`) first?
- 2026-11-26 (M9) Art is generated in code at load (no files under `assets/` yet): tiles and digits per tile size, 16x16 item/consumable/UI icons shown at x2 (ARTSTYLE §13 asks for 32x32 icons), cards, panels, and bitmap fonts. The 16 px label and 32 px title cuts are Scale2x-derived from one 5x7 glyph set rather than separately drawn cuts. Event card art (160x120) and the first-run teaching tips (§11) are not done. Should hand-drawn art replace the generated sprites later, or is the generated set final?
- 2026-11-26 (M9) No text-size setting: the pixel fonts have fixed cuts (11 / 16 / 32 px) and runtime scaling is not allowed. Is a text-size option needed?
- 2026-11-26 (M9) Swirl background: rendered at the 960x540 viewport resolution (not 1/2 as ARCHITECTURE §12.2 says), no bloom, and it runs on real frame time (it keeps moving while paused); reduce motion holds it at the idle speed. Board tints: boss violet, Blood Moon red, Sandstorm sand, Fog a grey vignette, CHAIN GOD faint gold. The legendary card shimmer is skipped.
- 2026-11-26 (M9) The Flashing setting now covers the mine-hit flash, the Aftershock number flash, the tier-up flash and the target-reached flash. The combo bar's last-second pulse and the dead-click red tint are not flashes and stay on.
- 2026-11-26 (M9) Colour-blind presets swap Chips / Mult and the number colours to hues picked by hand for each type (no simulation-checked palette). High contrast is a separate toggle and stacks with a preset. Should the presets be validated with a simulator?
- 2026-11-26 (M9) Music: Antes 1-3 calm, 4-6 middle, 7+ late, any Boss Field the boss loop, Endless Field the middle loop, menus the calm loop. Tension layer at combo >= 20 (`AudioDirector.TensionCombo`, a presentation constant).
- 2026-11-26 (M9) Rebindable keys: consumables 1-3, ledger (hold), new run, cash out. Esc and F11 are fixed; keypad Enter and Space always confirm a cash out too; the Endless Field scroll keys (WASD / arrows) are not rebindable. Binding a key that another action has swaps the two. Tab never moves GUI focus during play, whatever it is bound to. The home screen's one-line hint still names the default keys; the in-run hints follow the bindings.
- 2026-11-26 (M9) Left-handed mouse swaps LMB and RMB on the board and in the field only (menus, item cards and the shop keep the normal buttons).
- 2026-11-26 (M9) Bug fixed on the way: the score count-up's tick sound stopped after a new run or field, because the game clock restarts at 0 and the last-tick time was from the old clock.
- 2026-11-26 (M9) The windowed smoke run (`-- --smoke --screenshots`) failed once in 4 runs at its very first click (PLAY did not open Run Setup), probably because the real mouse was over the new window. The headless runs (the done check) passed every time.
- 2026-11-26 (Items+) Slots: 10 items (`items.slotCount`), 4 consumables (`consumables.slotCount`, key 4 is new and rebindable). Item cards shrink to fit the 548 px row: 10 × 50 px (Hex Kit 11 × 46 px), 4 px gap; consumable cards 4 × 40 px. The settings key grid is now three bindings per row so it still fits 540 px. Save version 6 (v5 saves migrate: slot arrays keep their length and pad on load, map levels all 1, heartsLost 0).
- 2026-11-26 (Items+) Balance: the 1000-run sim (Classic, White) went from 68.6% to 80.0% wins and Ante 4–8 score/target from 3–8x to 16–25x. 10 slots plus the new items make targets easy for a greedy bot; Resolved 2026-11-30: `targets.growth` 1.6 → 1.73 brings Classic/White back to 68.9% (kits: Hex 69%, Speed 62%, Gambler 32%, Desert 71%, Lantern 77%).
- 2026-11-26 (Items+) Calm Mind refills on any new flag (not only correct ones), once per tile, never above the full window, so it can't be used to test where mines are.
- 2026-11-26 (Items+) Mirror / Twin Engines copy OnAction ops only (no behaviour hooks, counters or gold). Mirror can't copy a Mirror or Twin Engines; an item between two Twin Engines scores three times.
- 2026-11-26 (Items+) Safety Net: the break still counts as a break for other items (Encore arms, Rolling Stone resets, Snowball…), then floor(combo / 2) comes back with a fresh window.
- 2026-11-26 (Items+) Mulligan only works before the next scoring action (`consumables.mulliganOnlyBeforeNextAction`). It can't undo a wrong-flag chord hit or a hit that ended the board, and item side effects of the break (Encore armed, Rolling Stone reset) are kept.
- 2026-11-26 (Items+) Dynamite's defused mines play the mine-hit feedback but cost no heart and don't break the combo. It scores only if at least one safe tile opened. Rejected before the first dig.
- 2026-11-26 (Items+) Compass reads the true numbers, so under Mirage it can point more safely than the player could. Field mode uses a local estimate (no solver).
- 2026-11-26 (Items+) Survey Maps: levels table in `tuning.surveyMaps.levels` (level 1 = nothing, max 5). Chips per tile, mult once per action per number; cascade tiles count (`surveyMaps.countCascadeTiles`). Usable in the shop (`consumables.surveyMapsUsableOffBoard`). Maps 7 and 8 do nothing on hex — should they be kept out of hex-heavy shops?
- 2026-11-26 (Items+) Consumable shop weights (`weight` in consumables.json): each map 0.35, others 1. Not in GAMELOGIC before; now in §9.1.
- 2026-11-26 (Items+) Tile Charms: only after the first dig, on hidden unflagged safe tiles from the `loot` stream. shortcut: charms are off in the Endless Field (per-chunk charm storage isn't built); upgrade when the field gets consumable parity.
- 2026-11-26 (Items+) Gold never goes negative (`economy.goldCanGoNegative` false): Loan Shark and Hot Potato take only what is there. Loan Shark can't be sold until paid off.
- 2026-11-26 (Items+) Seismograph's "QUAKE" marker shows where a mine is (3 s before it moves). Blindfold also hides the number on hover. Is that intended?
- 2026-11-26 (Items+) Event-synergy items are always in the shop, like Sand Sifter and Fog Lamp, and are excluded from Endless caches (`endless.cacheExcludedItems`), as are shop/economy and run-scaling items.
- 2026-11-26 (Items+) Field mode: Long Shot and Mulligan track the last cell by slot index, so after a chunk is recycled they can see a stale cell (Long Shot distance off, or Mulligan rejected). shortcut: minor; upgrade by storing world coordinates.
- 2026-11-26 (Items+) Icons for the new content are 16 shared motifs recoloured per id (`IconArt.Templates`), not one hand-drawn icon each. shortcut: placeholder quality; upgrade with the M9 hand-drawn art pass.
- 2026-11-26 (Items+) The sim bot buys items and Survey Maps (it reads maps at once in the shop) but uses no other consumable, so Charms and Tools have no sim numbers.
- 2026-11-27 (Art) Item and consumable icons are PNGs made by the ASSETBUILD.md pipeline (code-drawn source → `tools/pixel_filter`), not hand-drawn or AI-generated. Weakest reads: mirror, twin_engines, scan, snowball, glass_cannon at 16 px. The 1 px outline is Panel `#1A1F24`, so it vanishes on dark panels. Should the sources be replaced with generated/painted art, and should the outline be lighter?
- 2026-11-27 (Music) Which board plays which song is a presentation choice, not in GAMELOGIC: Small = the ante range's calm loop, Big = its groove (Lounge / Funk / Drive), Boss = the boss loop at Ante 1, Boss Groove on even antes, Showdown on odd antes from 3 and on the Ante 8 boss, menus = Lounge, Endless Field = Funk (`Main.RunLoop`). Should there be a Music style setting (Classic / Groove / Mixed) instead?
- 2026-11-27 (FX) Bug fixed on the way: particle FX and the screen shake drew from Godot's global RNG, which also makes run / field seeds (and is seeded by the smoke test), so adding effects changed the smoke test's boards (a field check started failing). FxPool and the shake now use their own `RandomNumberGenerator`.
