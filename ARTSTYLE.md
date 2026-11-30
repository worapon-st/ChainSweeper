# ARTSTYLE.md — CHAIN SWEEP

Art direction, UX and UI. Rules are in GAMELOGIC.md; code structure in ARCHITECTURE.md.

**Style in one line:** 2D, high-resolution pixel art, minimal like Balatro — a dark swirling background, flat rounded tiles, and a few loud colours that each mean exactly one thing.

---

## 1. Principles

1. **Readability first.** Numbers must be readable in under 200 ms at full speed. Nothing decorative may sit on or near the board.
2. **Colour = meaning.** Blue is always Chips, Red is always Mult, Gold is always money, Purple is always rare/boss. Never use them as decoration.
3. **Juice on feedback, calm on the board.** The board stays still and clean; the score, combo and items do the shaking.
4. **Every input answers within one frame.** A click must show its result immediately; animations play on top, never delay the logic.

---

## 2. Resolution and scaling

| Item | Value |
|---|---|
| Target screen | **1920×1080 (16:9)** |
| Base (art) resolution | **960×540** |
| Scale | **×2** integer (1 art px = 2×2 screen px) |
| Also supported | 1280×720 (×1, see below), 2560×1440 (×2, extra space filled by the background), 3840×2160 (×4) |
| Rule | integer scaling only; nearest-neighbour filtering; no sub-pixel movement for sprites |

For 1280×720 the game renders the 960×540 base at ×1 inside a 1280×720 window with the extra space filled by the background shader (UI is designed inside 960×540, so nothing is lost).

**Godot 4.7 project settings**
```
display/window/size/viewport_width  = 960
display/window/size/viewport_height = 540
display/window/size/window_width_override  = 960     # startup size; resized at launch (below)
display/window/size/window_height_override = 540
display/window/stretch/mode = "viewport"
display/window/stretch/aspect = "expand"        # background fills extra space
display/window/stretch/scale_mode = "integer"
rendering/textures/canvas_textures/default_texture_filter = "Nearest"
rendering/2d/snap/snap_2d_transforms_to_pixel = true
```
**Window size (changed 2026-11-25).** A fixed 1920×1080 window doesn't fit a 1080p desktop with a taskbar (Windows clamps it to e.g. 1920×1055, which drops the integer scale to ×1 with a lopsided border). So the windowed size is always an exact integer multiple of 960×540: by default ("Auto") the largest one whose window *including its title bar and borders* fits the screen's usable area (taskbar excluded), falling back to ×1. Settings → Window size offers Auto or any ×N that fits; Fullscreen (Settings or F11) uses the whole screen, where the `integer` stretch mode picks the scale (×2 on 1920×1080) and the background fills the rest. Free resizing still works: the scale stays an integer and the base layout stays centred.

HDR output (added in Godot 4.7) stays **off**: the palette and pixel art are authored for SDR/sRGB.
The **background shader** renders at full window resolution (it's smooth, not pixel art); everything else is pixel art in the 960×540 viewport.

---

## 3. Palette

| Role | Name | Hex |
|---|---|---|
| Background deep | Felt dark | `#14211F` |
| Background swirl | Felt light | `#1F3430` |
| Background swirl accent | Felt glow | `#2A4A43` |
| Panel | Panel | `#1A1F24` |
| Panel border | Panel edge | `#2E363E` |
| Hidden tile top | Stone | `#4A5560` |
| Hidden tile edge (bottom 2 px) | Stone dark | `#333C45` |
| Hidden tile hover | Stone light | `#5E6B77` |
| Revealed tile | Paper | `#DCD6C8` |
| Revealed tile alt (checker, 3% darker) | Paper alt | `#D3CDBE` |
| Text main | Ivory | `#F4F1EA` |
| Text dim | Ash | `#8C949C` |
| **Chips** | Chip blue / dark | `#009DFF` / `#0067A8` |
| **Mult** | Mult red / dark | `#FE5F55` / `#B23A33` |
| **Gold** | Gold / dark | `#F5B143` / `#B07A1E` |
| **Rare / boss** | Violet / dark | `#8E6BD8` / `#5B3F9E` |
| Safe / success | Mint | `#5FD39A` |
| Hearts | Heart | `#FF4D6D` |

### Number colours (on Paper)
| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|
| `#1F6FD1` | `#2E9B4F` | `#D7263D` | `#5B3F9E` | `#8C2F1B` | `#16857F` | `#1A1F24` | `#6C737A` |
Each digit glyph has a unique silhouette so colour is never the only cue.

### Combo tier colours
| Tier | Colour |
|---|---|
| — | Ash |
| NICE! | Mint |
| GREAT!! | Chip blue |
| INSANE!!! | Mult red |
| CHAIN GOD | Gold, with a slow rainbow shimmer on the outline |

---

## 4. Board art

### 4.1 Tile sizes (base px) — chosen by board size so the board fits the board area (§6)
| Board | Rect tile | Hex tile (pointy-top, w×h) |
|---|---|---|
| ≤ 10 wide / R ≤ 5 | 40×40 | 40×46 |
| 11–13 / R 6 | 32×32 | 32×37 |
| 14–16 / R 7–8 | 26×26 | 26×30 |

Gap between tiles: 2 px (rect), 2 px (hex). Each size has its own hand-drawn sprite set (no runtime scaling).

### 4.2 Tile looks
| State | Look |
|---|---|
| Hidden | rounded square (corner radius 4 / 3 / 3 px) in Stone with a 2 px Stone-dark bottom edge, so it looks slightly raised |
| Hidden + hover | Stone light, raised 1 px |
| Pressed (LMB held) | Stone dark, flat (edge gone) |
| Revealed | flat Paper (Paper alt on a checker pattern), no edge |
| Number | pixel digit centred: 20 px tall on L tiles, 16 px on M, 13 px on S |
| Flag | a small Mult-red pennant on an Ivory pole, centred |
| Mine (dug / defused) | a dark round mine with a Mult-red core; defused = grey with a white cross |
| Sand | Paper tile covered by a warm sand texture `#C9A66B` with 3-pixel ripple lines; no number |
| Fogged revealed | Paper at 35% brightness, no number |
| Flooded | Chip-dark tile with 2 animated wave lines; hidden tiles under water look darker |
| Gold vein (Gold Rush) | a 1-pixel Gold glint that sparkles every 2–3 s on a hidden tile |
| Wrong flag (end of board) | flag with a red ✕ |

### 4.3 Hex grid
- Pointy-top hexes; each row is offset half a tile from the one above (axial layout, not "odd rows"), so the board is drawn as one big hexagon.
- Axial → pixel (integer, M6): `pitchX = w + 2`, `rowStep = h − cut + 2` with `cut = ceil(h / 4)` (the slanted top/bottom part of a tile); `x = pitchX × q + (pitchX / 2) × r`, `y = rowStep × r`, from an origin of `(R × pitchX, R × rowStep)`. If the board doesn't fit the board area (§6), the tile shrinks by 2 px until it does.
- Revealed hex tiles use a 3-shade pattern instead of the checker: `(q − r) mod 3 == 0` is Paper alt.
- Picking: pixel → fractional axial → cube rounding, then an exact point-in-hexagon test on that tile and its 6 neighbours; a point in a gap picks nothing.
- Boss boards (The Hive) get a Violet-dark border around the board panel.

---

## 5. Background

- A full-window **swirl shader** (two slow, counter-rotating noise fields mixing Felt dark / Felt light / Felt glow).
- Swirl speed is tied to the combo: idle 0.05, GREAT 0.12, INSANE 0.25, CHAIN GOD 0.4 (with a faint gold tint).
- Boss Fields tint the swirl toward Violet; Blood Moon toward Mult dark; Sandstorm toward sand; Fog adds a soft grey vignette.
- Optional **CRT** (scanlines + slight curvature) and **bloom**: off by default, toggles in settings.

---

## 6. Screen layout (base 960×540)

```
x: 0        200                                            760        960
y:0 ┌────────┬───────────────────────────────────────────────┬──────────┐
    │ ANTE   │ [item1][item2][item3][item4][item5]           │ [c1][c2] │  top bar h 72
 72 │ & BOARD├───────────────────────────────────────────────┤          │
    │ TARGET │  COMBO ×12  GREAT!!  ████████████░░░░░        │  EVENT   │  combo bar h 36
108 │ SCORE  ├───────────────────────────────────────────────┤  CARD    │
    │        │                                               │          │
    │[chips]×│                 BOARD AREA                    │  max     │
    │ [mult] │              (560×416 max)                    │  combo   │
    │        │                                               │          │
    │ ♥♥♡    │                                               │ [CASH    │
    │ $14    │                                               │  OUT]    │
540 └────────┴───────────────────────────────────────────────┴──────────┘
```

| Element | Box (x, y, w, h) |
|---|---|
| Left column | 0, 0, 200, 540 |
| Ante + board name ("ANTE 3 · BIG") | 12, 12, 176, 28 |
| Target score | 12, 48, 176, 40 |
| Board score (big) | 12, 96, 176, 56 |
| Last action: Chips box × Mult box | 12, 164, 176, 52 (two boxes 80×52 with a "×") |
| Hearts | 12, 232, 176, 20 |
| Gold | 12, 260, 176, 24 |
| Run info (seed, stake icon) | 12, 500, 176, 28 |
| Item slots (10 × 50×50, 4 px gap; Hex Kit 11 × 46×46; ≤ 5 slots use 72×72 with 8 px) | 212, 0, 536, 50 (row max 548 wide) |
| Combo bar | 212, 76, 536, 28 |
| Board area | 200, 112, 560, 416 (board centred inside) |
| Consumable slots (4 × 40×40, 4 px gap) | 772, 4, 172, 40 |
| Event card | 772, 112, 176, 200 |
| Max combo | 772, 324, 176, 40 |
| Cash Out button | 772, 452, 176, 64 |

### Other screens
| Screen | Layout notes |
|---|---|
| Main menu | logo centre-top; a small demo board plays itself in the background; Play / Endless Field / Daily / Collection / Settings. Now (M7): Continue / Play / Collection / History / Settings / Quit, no demo board yet Now (M8): + Continue Field / Endless Field / Leaderboard. |
| Run setup | Kit carousel (big card, left/right) + Stake chips below + seed field. Now (M7): one centred panel — kit name in Gold with `<` `>`, its text, and a Mult "LOCKED: hint" line; 8 stake chips (locked ones at 45% alpha, hint in the tooltip and under the chips); the rules of every stake in force; a hex seed field (a typed seed says "unscored"); the Gentle offer in Mint with an unticked toggle when it applies; BACK / START (START disabled while the kit or stake is locked) |
| Collection (M7) | one panel, "Seen n / total", then Items, Consumables, Events, Bosses, Kits; unseen entries are `???` |
| Run history (M7) | one panel with a stats line, then one row per run (most recent first): date, result, kit / stake, ante, score, best action (chips × mult), max combo, seed; Gentle runs start with a 10×10 Mint leaf; wins in Gold |
| HUD run line (M7) | left column, y 504 above the seed: "KIT - STAKE STAKE" in Ivory (Mint with the leaf on a Gentle run); the key hints move up 14 px |
| Blind select (board preview) | 3 cards (Small, Big, Boss) showing target, board shape, size and event; the current one is raised |
| Shop | items row (2 cards), consumables (2), pack (1), Reroll button, "Next board" button; your item slots stay at the top |
| Pack open | 3 item cards fan out; pick 1 |
| Cash out | a tally list: board reward, overflow bonus, full clear, max combo bonus, interest → total, counting up one line at a time |
| Game over / Win | best action breakdown, max combo, ante reached, seed, "New run" (M7: unlocks earned this run in Mint; NEW RUN opens Run setup) |
| Endless Field | same layout; left column shows distance and score; no target/cash out; a minimap (120×120) replaces the event card Now (M8): the board area is a clipped, scrolling view of 24 px tiles at a 26 px pitch (same tile art as a 16×16 board), camera in whole pixels, only on-screen tiles drawn; scroll with WASD/arrows or MMB drag. The minimap is 1 px per tile around the camera (hidden / open / flag / mine / cache colours from the palette) with the view rectangle. The left column shows DISTANCE and the score; the button reads END FIELD. A cache offer is a small panel at the bottom of the board area (3 item cards + SKIP) that never blocks digging. Field end and the leaderboard are plain panels on the dimmed felt. |

---

## 7. UI components

- **Panels:** rounded rectangles (radius 6), Panel fill, 2 px Panel-edge border, 2 px darker drop shadow offset (0, 3). No textures.
- **Item cards:** 50×50 in slot with 10 slots (72×72 with 5 or fewer, see §6), 120×168 when hovered/in shop. Rarity border: Common Ash, Uncommon Chip blue, Rare Mult red, Legendary Gold + shimmer. A small icon top-left shows its type: `+C` (chips), `+M` (add mult), `×M` (multiply), `⚙` (utility).
- **Chips/Mult boxes:** Chip-blue box with Ivory digits, a white "×", Mult-red box with Ivory digits. They are the most prominent element after the board.
- **Buttons:** flat, rounded, 2 px bottom edge; hover lifts 1 px; press removes the edge. Primary (Cash Out, Next) in Gold with dark text; secondary in Panel-edge grey.
- **Tooltips:** after 300 ms hover; item text uses coloured keywords: "+10 **Chips**" in blue, "×1.5 **Mult**" in red.
- **Score numbers:** abbreviate per GAMELOGIC.md §6.4.

---

## 8. Typography

| Use | Size (base px) | Font |
|---|---|---|
| Body, tooltips | 11 px line | a 6×11 pixel font (e.g. m6x11) |
| Labels, buttons | 16 px | a 16 px pixel font cut, made as its own sprite font (never a runtime-scaled 11 px font) |
| Big score, combo text | 32–48 px | a chunky custom pixel numeral set (0–9, ×, +, %, $, e, comma) |
| Tile numbers | per §4.2 | custom digit sprites per tile size |

Check every font licence before shipping. Text is Ivory on dark, Panel colour on light.

**As built (M9):** no font files ship. `PixelFont` builds three bitmap `FontFile`s at load from one hand-authored 5×7 glyph set (`PixelGlyphs`): the 11 px body cut is the glyphs 1:1, the 16 px label cut and the 32 px title cut are Scale2x-derived (so they get their own pixel shapes, not a stretched 11 px font). Score, combo, Chips / Mult and price numbers use `Numerals` (stroke-rasterised per pixel height, with pre-drawn tilt frames); tile digits are part of `TileArt` per tile size.

---

## 9. Animation and juice

All animations are **visual only**: the game state is already updated when they start. A new input can be made while they play.

| Event | Animation | Duration |
|---|---|---|
| Dig | tile flips: 3 frames (squash → white flash → paper) | 90 ms |
| Cascade | same flip, in rings from the source | 25 ms per ring |
| Chord | the number pulses once, then its neighbours flip together | 120 ms |
| Flag | pennant drops in with a 1-frame bounce | 80 ms |
| Mine dig | screen shake 3 px, red flash on the tile, heart breaks in the left column | 300 ms |
| Score popup | "+chips" in blue and "×mult" in red rise from the tile, then fly to the left column boxes | 400 ms |
| Board score tick | counts up to the new total; the number wobbles ±2 px | 250 ms |
| Item trigger | the item card jiggles (rotate ±6°) and shows its contribution under it, left to right in order | 60 ms stagger per item |
| Combo +1 | combo number pops (scale 1.2 → 1.0 using pre-drawn frames, not runtime scaling of pixel art) and tilts ±3° | 120 ms |
| Tier up | tier word slams in from above, background swirl speeds up, a rising chord sound | 400 ms |
| Combo bar | drains smoothly; turns Mult red and pulses in the last 1 s | — |
| Combo break | combo number shatters into pixels, bar empties, record-scratch SFX | 300 ms |
| Target reached | target box flashes Gold, Cash Out button bounces | 500 ms |
| Sandstorm warning | wind arrow sweeps across the board edge | 2 s before gust |
| Sand gust | sand particles stream across, affected tiles fill left-to-right | 400 ms |
| Aftershock | the changed numbers flash white, small 1 px shake | 1 s |

**Particles (added 2026-11-27, `FxPool`, pooled, whole pixels, all skipped under Reduce motion):** mine dig = dark/red/white sparks from the tile (450 ms); a lost heart breaks into Heart-red shards, a gained one sparkles; tier up = a sparkle ring in the tier colour at the combo; gold gained, gold veins, treasure and caches = Gold sparkles; charms sparkle in their colour; a used consumable sparkles at its slot; target reached = a Gold ring on the target box; Sandstorm gust = sand streams across the board left to right. **Combo bar fire and fireworks (2026-11-27):** from GREAT up, pixel flames lick off the top of the filled combo bar in the tier colour (blue / red / gold) with an Ivory core and drifting embers: 7 / 10 / 13 px tall by tier, flickering at ~14 fps, dying down over the last second (red, like the bar) and gone while frozen, off the board or under Reduce motion. Each tier up launches fireworks from the bar, one rocket more per tier (NICE 2 … CHAIN GOD 5), bursting into rings of the tier colour. The windowed smoke run with `--screenshots` saves `fx_preview.png` with all of them at once.

**Limits:** shake max 3 base px, 300 ms. Settings: *Reduce motion* (no shake, no tilt, simple fades), *Animation speed* ×1 / ×1.5 / ×2.

**As built (M9):** everything above runs on game time (it freezes while paused). The item jiggle uses 5 pre-rotated card frames (0°, ±6°, ±3°) made with nearest rotation at build time; the combo pop uses pre-drawn numeral heights (24 / 22 px) and tilt frames. The felt swirl is a `canvas_item` shader on a background layer: its speed follows the combo tier, and the board tints it (boss violet, Blood Moon red, Sandstorm sand, Fog a grey vignette, CHAIN GOD a faint gold). The optional CRT is a screen-texture shader on the top layer. Not built: bloom on the swirl, the legendary card shimmer.

---

## 10. Sound (UX-relevant)

- **Dig pitch follows the combo:** each combo step plays the next note of a pentatonic scale (wraps every 2 octaves), so a streak plays a rising melody.
- Tier up: a short chord. Combo break: a record scratch. Mine: a muffled thump plus a glass crack.
- Score tick: soft clicks whose rate follows the count-up.
- Music: one calm loop per ante range; a tension layer fades in while combo ≥ 20; a boss variant.

**As built (M9):** all sound is synthesised at load (`SfxSynth`, `MusicSynth`; no audio files). Music has 4 loops (Antes 1–3 calm, 4–6 middle, 7+ late, and a boss loop; the Endless Field plays the middle loop) plus a hat/kick tension layer that plays in sync and fades in at combo ≥ 20 (`AudioDirector.TensionCombo`). SFX and music have their own buses and volume sliders.

**Grooves (2026-11-27):** five bass-forward loops (`MusicSynth.Grooves.cs`), each with its own tempo; the tension layer is built at each loop's tempo (4 bars), so it always locks on. **Lounge** (96 BPM, 8 bars: cool jazz, swung ride and brushes, walking bass, Rhodes, a vibraphone tune), **Funk** (128 BPM, 16 bars, E minor: slap bass with a sine sub under the root hits, busy kick, snare + clap backbeat, 16th hats with open hats, clav, brass, a tom fill and crash every 8 bars), **Drive** (96 BPM D minor disco-funk), **Boss Groove** (96 BPM A phrygian half-time riff) and **Showdown** (288 BPM, 24 bars, F minor: an original fast big-band drum feature in the style of a jazz-drumming film finale (no existing tune is used): A = walking bass, ride, trumpet tune over sax pads; B = shout chorus with drum fills in every gap; C = a drum solo over a pedal C building from triplets to a 16th snare roll; D = band hits with crashes; no tension layer). Which plays: Small boards keep the calm / middle / late loop of their ante range; Big boards play that range's groove (antes 1–3 Lounge, 4–6 Funk, 7+ Drive); Boss Fields: Ante 1 the boss loop, even antes Boss Groove, odd antes from 3 and the final Ante 8 boss Showdown; menus Lounge; the Endless Field Funk. Grooves are matched to the old loops by RMS (−19.5 dBFS) with the bass 8–10 dB stronger. Building every loop at load takes about 1 s. `godot --path src/ChainSweep.Godot -- --export-music=DIR` writes every loop as a WAV for listening.

---

## 11. UX rules

- **Input latency:** the result of a click is drawn in the same frame the input is processed. Use the input event's timestamp for the combo timer (ARCHITECTURE.md §6).
- **Misclick protection:** a dig needs press and release on the same tile; flags protect tiles; a dead click flashes the number red so the player learns why the combo broke.
- **Cursor:** custom pixel cursor (16×16) with a dot centre; in Fog, a soft ring shows the visible radius.
- **Teaching:** the first run shows 4 one-line tips at the right moments (first combo, first item, first event, first chord). No tutorial screen.
- **Information is honest:** every number that affects score can be inspected (hold Tab for the last action's full ledger).
- **Pause hides the board** during Fog and Eclipse so pausing can't be used to peek.

---

## 12. Accessibility

- Colourblind presets: remap Chips / Mult / number colours (deuteranopia, protanopia, tritanopia); chips and mult also differ by position and the "×" sign.
- High-contrast tiles option (hidden = solid dark, revealed = solid white, numbers bold black outline).
- Combo assist: optional +1 s window (marks the run as "assisted" in leaderboards).
- Reduce motion, screen-shake toggle, flashing toggle (affects Aftershock, tier-ups).
- Remappable controls; left-handed mouse swap.

**As built (M9):** Settings has colour-blind presets (`Palette.Apply` remaps Chips / Mult / numbers and every sprite cache rebuilds), high-contrast tiles (solid dark hidden tiles, white revealed tiles, digits with a black outline, light gaps), reduce motion, screen shake, flashing (mine-hit flash, Aftershock flash, tier-up flash, target flash), animation speed, a left-handed mouse swap, and rebinding for consumables 1–3, ledger, new run and cash out (Esc and F11 are fixed; a taken key swaps). Not built: combo assist (it changes a rule, see CLAUDE.md open questions) and a text-size option.

---

## 13. Asset list and naming

```
assets/
├─ tiles/rect/{L,M,S}/  hidden.png hidden_hover.png pressed.png revealed.png revealed_alt.png
│                       sand.png fog.png flood.png mine.png mine_defused.png flag.png flag_wrong.png
├─ tiles/hex/{L,M,S}/   (same set)
├─ digits/{L,M,S}/      digits.png (sheet 0–8 + ?)
├─ ui/                  panel_9s.png button_9s.png chips_box.png mult_box.png heart.png coin.png
│                       combo_bar.png cursor.png slot.png
├─ items/               <item_id>.png (32×32 icon) + card frames by rarity
├─ events/              <event_id>.png (event card art 160×120)
├─ fonts/               body.fnt big_digits.fnt
├─ fx/                  popup_digits.png shatter.png sand_particles.png wave.png
└─ shaders/             swirl.gdshader crt.gdshader
```
Source files in `art_src/` (Aseprite). Names in `lower_snake_case`, matching ids in `data/*.json`.

**As built (M9):** the asset tree above is the plan for hand-drawn art. For now every sprite is generated in code at load, palette-exact and integer-scaled with nearest filtering: tiles and digits per tile size, rect and hex (`TileArt`), item / consumable / UI icons as 16×16 hand-authored pixel maps shown at ×2 (`IconArt`), cards, panels and boxes (`ItemArt`, `UiArt`), and the shaders inline in `Backdrop`. Event card art (160×120) isn't made yet. The Items+ content (50 items, Survey Maps, Tile Charms, Tools) uses 16 shared 16×16 motifs (gem, coin, flag, clock, scroll, bolt, eye, star, pick, heart, bomb, mirror, arrow, die, dial, wave) recoloured per id from the palette (`IconArt.Templates`); Survey Maps add a 3×5 digit. Icons draw at ×2 on cards of 44 px and up (items) or 40 px and up (consumables), ×1 below. Tile Charms draw a 3×3 gem in the tile's corner; Treasure Map a glint.

**Icons (2026-11-27):** the 70 item icons and 14 consumable icons now ship as PNGs from the ASSETBUILD.md pipeline (`src/ChainSweep.Godot/assets/icons/<id>.png` 32×32 and `<id>_16.png` 16×16, each size its own drawing). `IconArt` prefers a PNG and falls back to the code pixel-strings; Survey Maps, heart, coin and cursor are still code-drawn. Colour-blind presets recolour the exact default Chips / Mult pixels of a PNG.
