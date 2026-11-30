# CHAIN SWEEP

**Minesweeper, but every click is a Balatro hand.**

CHAIN SWEEP is an endless, score-chasing Minesweeper roguelite. Every dig scores **Chips × Mult**. Click fast to build a **combo** that pumps your Mult, collect **items** that amplify Chips or Mult (their order matters), and survive one **environment event** per board — Sandstorm, Fog, Flood and more — on **rectangle** and **hexagon** boards.

> Status: in development (pre-alpha). M9 art and audio are in: every sprite, font and sound is generated in code at load.

![A rect board mid-play](docs/screenshots/rect_board.png)

More in [docs/screenshots](docs/screenshots): home, hex board, cash out, shop, settings, high contrast + colour-blind.

---

## Features

- **Chips × Mult scoring** on every click, with a full score breakdown (hold `Tab`)
- **Combo timer** (5 s → 3 s window) with NICE / GREAT / INSANE / CHAIN GOD tiers
- **5 ordered item slots** — chip amps, mult amps and rule benders — plus consumables
- **Environment events:** Sandstorm, Fog, Flood, Eclipse, Gold Rush, Blood Moon, and boss-only Aftershock and Mirage (one per board, never stacked)
- **Rectangle and hexagon boards**, always solvable without guessing
- **Endless runs:** antes of Small, Big and Boss boards, with a win at Ante 8 and Endless after it
- **Endless Field mode:** one infinite board, generated as you dig
- **Kits and Stakes** for replay value; **daily seed** and leaderboards
- High-resolution pixel art in a minimal style, 1920×1080

## Controls

| Input | Action |
|---|---|
| Left mouse button | Dig a tile · Chord on a satisfied number |
| Right mouse button | Flag / unflag |
| `1` / `2` | Use consumable (Scan aims at the tile under the cursor) |
| Click / drag item cards | Reorder items (click two cards, or drag one onto another) |
| `Enter` / **CASH OUT** button | Once the board score reaches the target: cash out (early, or after a Full Clear), then shop |
| `Enter` / click board | After the board ends: cash out, or see the run-over screen |
| `R` | New run |
| `Tab` (hold) | Last action's score breakdown |
| `Esc` | Pause (Pause → Home keeps the run; **Continue** on Home resumes it, mid-board too) |
| `F11` | Fullscreen |

`1` / `2` / `3`, `Tab`, `R` and `Enter` can be rebound in **Settings → Controls** (`Esc` and `F11` are fixed; keypad Enter and Space also confirm). **Left-handed mouse** swaps the two buttons.

Settings also has music / SFX volume, window size, CRT effect, colour-blind presets (deuteranopia, protanopia, tritanopia), high-contrast tiles, reduce motion, screen shake, flashing and animation speed. They are saved to `user://settings.cfg`.

## How a click scores

```
chips = tile chips (10 + 5 × number per direct tile, 3 + number per cascade tile) + bonuses
mult  = 1 + 0.5 × combo, then items left to right (+Mult, ×Mult)
score = chips × mult
```
Example: a chord at combo 12 with Shovel, Metronome and Hot Streak scores **115 × 13.5 = 1,552**.

## Tech

- [Godot 4.7](https://godotengine.org/releases/4.7/) (.NET build, 4.7.2-stable)
- C# 12, targeting .NET 8
- xUnit, BenchmarkDotNet

## Getting started

### Requirements
- Godot **4.7.2 .NET** edition
- .NET 8 SDK or newer

### Build and run
```bash
git clone <repo-url> ChainSweeper
cd ChainSweeper
dotnet build ChainSweeper.sln
dotnet test tests/ChainSweep.Core.Tests
godot --path src/ChainSweep.Godot
```
Or open `src/ChainSweep.Godot/project.godot` in the Godot editor and press **Play**.

## Project structure

```
src/ChainSweep.Core    rules library (no Godot dependency)
src/ChainSweep.App     run flow, saves, view models
src/ChainSweep.Godot   Godot project: scenes, rendering, input, audio
tests/                 unit, golden, replay tests and benchmarks
tools/ChainSweep.Sim   balance bot
data/                  tuning and content JSON (items, events, kits…)
```

## Documentation

| File | Contents |
|---|---|
| [GAMELOGIC.md](GAMELOGIC.md) | rules, scoring, combo, items, events, difficulty |
| [ARCHITECTURE.md](ARCHITECTURE.md) | code structure, data model, performance |
| [ARTSTYLE.md](ARTSTYLE.md) | art direction, UI layout, UX, animation |
| [CLAUDE.md](CLAUDE.md) | instructions for coding agents, milestones |

## Roadmap

- [x] M1 Rect board with no-guess generation
- [x] M2 Scoring and combo
- [x] M3 Items and shop
- [x] M4 Run loop (antes, targets, Boss Fields without events, hearts, win/Endless, save/continue)
- [x] M5 Environment events (8 events, event bosses, Sand Sifter / Fog Lamp / Re-roll Weather)
- [x] M6 Hex boards (hex runs from Ante 2, The Hive, Hex Key, every event on hex)
- [x] M7 Kits, stakes, collection (6 kits, 8 stakes, unlocks, run history, Gentle seed offer, profile save)
- [x] M8 Endless Field and leaderboards (deterministic 16×16 chunks, border no-guess, caches, compaction, minimap, field save, replay-validated local leaderboard)
- [x] M9 Art and juice (code-generated pixel tiles, icons, fonts and UI; jiggle frames; score count-up, combo pop, swirl and CRT; procedural SFX and music with a tension layer; accessibility settings and key rebinding)
- [ ] M10 Release

## Contributing

Issues and pull requests are welcome. Please read [CLAUDE.md](CLAUDE.md) for code rules (they apply to humans too): keep `ChainSweep.Core` free of Godot, add tests with every rule change, and keep tuning values in `data/`.

## License

TBD. <!-- Choose a licence (e.g. MIT for code) before making the repo public. Art and audio may need a separate licence. -->

## Credits

Inspired by Minesweeper and Balatro (LocalThunk). Not affiliated with either.
