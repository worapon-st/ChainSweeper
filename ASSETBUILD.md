# ASSETBUILD.md — CHAIN SWEEP art build list

The list of sprites to make for the hand-drawn art pass (ARTSTYLE §13), using the pipeline
**normal image (generated or painted) → pixel-art filter → hand clean-up**.
ARTSTYLE.md wins on every visual rule; this file only says *what* to make, *at what size*, and *how to feed the filter*.

Today all of these are generated in code (`TileArt`, `IconArt`, `ItemArt`, `UiArt`, `Numerals`, `PixelFont`).
A finished PNG replaces its code sprite; anything not yet drawn keeps the code version.

---

## 1. Pipeline

```
1. Source     generate/paint a clean image at the SOURCE size (table below), flat lighting,
              plain background (pure #FF00FF magenta, keyed out later), one subject, centred.
2. Downscale  area/box downsample to the TARGET size (never bilinear-then-nearest; it smears edges).
3. Quantize   map every pixel to the nearest ARTSTYLE §3 palette colour (asset's allowed palette below),
              no dithering for tiles/UI, ordered 2×2 dither allowed for event/boss card art only.
4. Alpha      magenta → transparent; alpha is 0 or 255 only (no soft edges).
5. Outline    1 px outline in the asset's outline colour on the outside edge (icons, items, cursor).
6. Clean-up   fix by hand in Aseprite (`art_src/`): orphan pixels, broken curves, readable silhouette at ×1.
7. Export     PNG, RGBA8, no colour profile, to the path in this file. Import in Godot with
              Filter = Nearest, Mipmaps = off, Compress = Lossless.
```

| Target size | Source size | Downscale factor |
|---|---|---|
| 16×16 | 512×512 | ÷32 |
| 32×32 | 1024×1024 | ÷32 |
| Tiles 40 / 32 / 26 px (hex 40×46 / 32×37 / 26×30) | target × 32 (e.g. 1280×1280, 1024×1024, 832×832) | ÷32, one source per size |
| 160×120 cards | 1280×960 | ÷8 |
| 120×168 kit cards | 960×1344 | ÷8 |

**Prompt template** (for image generators):
`<subject>, single object, centred, flat 2D game icon, bold simple silhouette, 2–3 flat colour tones, no gradient, no text, no shadow on background, plain magenta background, top-down front view`

**Filter settings to keep constant** — locked in `art_src/filter_preset.json`, run with `tools/pixel_filter/pixel_filter.py`:
downsample = **mode** (snap every source pixel to the palette, then each block takes its most common colour), palette = per-asset list, dither = off (cards: ordered 2×2), outline = 1 px outer, alpha threshold = 50%.

```powershell
python tools/pixel_filter/pixel_filter.py --in art_src/<id>/<id>_source.png --out src/ChainSweep.Godot/assets/icons/<id>.png --size 32 --palette <list> --preview art_src/<id>/<id>_preview.png
python tools/pixel_filter/pixel_filter.py --in art_src/<id>/<id>_source.png --out src/ChainSweep.Godot/assets/icons/<id>_16.png --size 16 --palette <list> --preview art_src/<id>/<id>_preview16.png
```

**Where files live.** Sources and their scripts: `art_src/<id>/`. Shipped sprites: inside the Godot project, `src/ChainSweep.Godot/assets/` (so `res://assets/...`); every `assets/...` path below means that folder. Godot imports them (Lossless, no mipmaps) — run `godot --headless --path src/ChainSweep.Godot --import` after adding files.

**In game (as built 2026-11-27).** `IconArt.Image(id, scale)` uses `res://assets/icons/<id>.png` for the ×2 (32 px) icon and `<id>_16.png` for the ×1 (16 px) one, and falls back to the code pixel-strings when a file is missing. PNGs are authored in the default palette; for a colour-blind preset the loader swaps the exact default Chips / Mult pixels for the preset's colours, so the presets keep working (option (a) in §9 is not needed for icons).

**What the three test icons taught (2026-11-27: shovel, metronome, piggy_bank)**
- `--downsample box` averages neighbouring colours into a third palette colour: grey specks on edges, smeared eyes. `mode` keeps shapes crisp. Use box only for painterly card art.
- Any part thinner than **2 target px** (1/16 of the source width, e.g. 128 px on a 2048 source) breaks up or vanishes, worst on diagonals. Ask the generator for chunky, thick shapes.
- Holes and gaps smaller than 2 target px fill in (the shovel grip hole). Fix them in clean-up or draw them bigger.
- Give each icon a short palette (5–8 colours, its meaning colour + light/dark + Ivory/Paper + one dark). The full palette lets edges snap to off-meaning colours.
- The Panel-coloured outline vanishes on dark panels; it only shows on light cards. Still an open choice.

**Hard rules from ARTSTYLE / CLAUDE.md that the filter must respect**
- Colour = meaning: Chip blue only on Chips things, Mult red only on Mult things, Gold only on money, Violet only on rare/boss.
- Integer scale only. Each tile size is its own drawing; never ship one size scaled to another.
- No baked rotation frames except the item jiggle (0°, ±3°, ±6°), which are made from the finished 32×32 icon with nearest rotation.
- Readability first: tile numbers and fonts are **not** made with this pipeline (see §9).

---

## 2. Palettes per asset group

| Group | Allowed colours (ARTSTYLE §3) | Outline |
|---|---|---|
| Tiles | Stone, Stone dark, Stone light, Paper, Paper alt, Ivory, Mult red/dark, Ash | none (tiles are flat shapes) |
| Item icons | the full palette, but the *main* colour follows the item's role (§4) | Panel `#1A1F24` |
| Consumable icons | full palette; Survey Maps use Paper + number colour | Panel |
| UI | Panel, Panel edge, Ivory, Ash + the one meaning colour of the element | none |
| Event / boss cards | felt colours + the event's tint (§6) | none |

---

## 3. Tiles — `assets/tiles/`

Make each sprite three times (L / M / S). Rect: L 40×40, M 32×32, S 26×26 (and S′ 24×24 for 16-wide boards, see the CLAUDE.md open question).
Hex (pointy-top): L 40×46, M 32×37, S 26×30. Corner radius rect 4 / 3 / 3 px.

**Recommendation:** the plain state tiles (hidden, hover, pressed, revealed, revealed_alt) are flat rounded shapes — draw them directly in Aseprite or keep them code-generated; the filter adds nothing. Use the pipeline for the tiles with a *picture* on them (mine, flag, sand, flood, charms).

| File | Look (ARTSTYLE §4.2) | Pipeline? |
|---|---|---|
| `hidden.png` | Stone rounded square, 2 px Stone-dark bottom edge | draw |
| `hidden_hover.png` | Stone light, raised 1 px | draw |
| `pressed.png` | Stone dark, flat, no edge | draw |
| `revealed.png` | flat Paper | draw |
| `revealed_alt.png` | flat Paper alt (checker / hex 3-shade) | draw |
| `flag.png` | small Mult-red pennant on an Ivory pole, on a hidden tile | yes — "small triangular red pennant flag on a thin white pole" |
| `flag_wrong.png` | `flag.png` + red ✕ | derive from flag |
| `mine.png` | dark round sea-mine with a Mult-red core, on Paper | yes — "round naval mine, dark grey body, short spikes, glowing red core" |
| `mine_defused.png` | same mine in grey with a white cross | derive from mine |
| `sand.png` | Paper covered by sand `#C9A66B`, 3 px ripple lines, no number | yes — "flat tile of desert sand with three wavy ripple lines" |
| `fog.png` | Paper at 35% brightness, no number | draw (colour shift of revealed) |
| `flood.png` | Chip-dark tile with 2 wave lines; plus `flood_f1..f3.png` animation frames | yes — "two simple wave lines on deep blue water tile" |
| `flood_hidden.png` | hidden tile under water (darker Stone + blue tint) | derive |
| `gold_vein_f1..f4.png` | 1 px Gold glint sparkling on a hidden tile (overlay, transparent) | draw (too small for the filter) |
| `charm_gold.png` / `charm_glass.png` / `charm_echo.png` / `charm_lucky.png` / `charm_steel.png` | 3×3 gem in the tile corner (overlay) | draw (3×3 px) |
| `treasure_glint.png` | Treasure Map glint overlay | draw |
| `sand_hint_digits` | Goggles: faint number on sand | code (uses tile digits at low alpha) |

`assets/tiles/hex/{L,M,S}/` — same file list, hex outline. Picking and layout stay in code (ARTSTYLE §4.3).

---

## 4. Item icons — `assets/icons/<item_id>.png` (32×32) + `<item_id>_16.png` (16×16)

Main colour by role (ARTSTYLE §7 type badge): **+C** chips → Chip blue, **+M** add mult → Mult red, **×M** multiply → Mult red with Violet accent, **$** money → Gold, **⚙** utility → Ivory/Ash/Mint.
Rarity is shown by the card border, **not** by the icon. Card frames are a separate set (§5).

| id | Name | Rarity | Role | Icon subject (prompt) |
|---|---|---|---|---|
| shovel | Shovel | Common | +C | a small garden shovel |
| big_numbers | Big Numbers | Common | +C | a large bold number 3 block |
| landslide | Landslide | Uncommon | +C | tumbling rocks down a slope |
| chord_master | Chord Master | Uncommon | +C | three music notes joined by a beam |
| hex_key | Hex Key | Uncommon | +C | an allen hex key wrench |
| corner_store | Corner Store | Common | +C | a tiny shop front on a corner |
| sand_sifter | Sand Sifter | Uncommon | ⚙ | a round sieve with sand falling |
| metronome | Metronome | Common | +M | a pyramid metronome with a swinging arm |
| pair_up | Pair Up | Common | +M | two identical dice side by side |
| lucky_seven | Lucky Seven | Rare | +M | a slot-machine number seven |
| fog_lamp | Fog Lamp | Uncommon | ×M | an old lantern cutting through mist |
| hot_streak | Hot Streak | Uncommon | ×M | a flame trail |
| defusers_calm | Defuser's Calm | Uncommon | +M | wire cutters over a cut wire |
| glass_cannon | Glass Cannon | Rare | ×M | a cracked glass cannon |
| hourglass | Hourglass | Uncommon | ⚙ | an hourglass with sand |
| second_wind | Second Wind | Uncommon | ⚙ | a swirl of wind with a small heart |
| spare_heart | Spare Heart | Common | ⚙ | a heart with a plus sign |
| piggy_bank | Piggy Bank | Common | $ | a piggy bank |
| dowsing_rod | Dowsing Rod | Uncommon | ⚙ | a Y-shaped dowsing stick |
| chain_reactor | Chain Reactor | Legendary | ×M | chain links around a glowing atom |
| prospector | Prospector | Common | +C | a miner's helmet with lamp |
| odd_one | Odd One | Common | +C | the numbers 1 3 5 stacked |
| even_keel | Even Keel | Common | +C | a balanced scale with two even weights |
| long_shot | Long Shot | Uncommon | +C | an arrow flying far with a dotted trail |
| clean_sweep | Clean Sweep | Uncommon | +C | a broom sweeping a line |
| first_blood | First Blood | Common | +M | a single red drop |
| perfect_read | Perfect Read | Uncommon | +M | an eye with a check mark |
| sharpshooter | Sharpshooter | Common | +M | a crosshair target |
| full_house | Full House | Rare | +M | a fan of five playing cards |
| centre_stage | Centre Stage | Common | +M | a spotlight on a centre mark |
| steady_hand | Steady Hand | Uncommon | +M | an open steady hand |
| monochrome | Monochrome | Rare | ×M | a black-and-white split circle |
| glass_heart | Glass Heart | Rare | ×M | a cracked glass heart |
| big_bang | Big Bang | Uncommon | ×M | a starburst explosion |
| fossil | Fossil | Uncommon | +C | an ammonite fossil |
| pickaxe_collection | Pickaxe Collection | Rare | +M | three crossed pickaxes |
| bounty_hunter | Bounty Hunter | Uncommon | +M | a wanted poster |
| rolling_stone | Rolling Stone | Rare | ×M | a round stone rolling with motion lines |
| snowball | Snowball | Uncommon | +M | a growing snowball |
| ledger | Ledger | Common | $ | an open account book |
| overclock | Overclock | Rare | +M | a speed gauge needle in the red |
| tuning_fork | Tuning Fork | Uncommon | ⚙ | a tuning fork with sound waves |
| tempo_lock | Tempo Lock | Uncommon | ⚙ | a padlock with a music note |
| encore | Encore | Rare | ×M | a theatre curtain with a star |
| safety_net | Safety Net | Uncommon | ⚙ | a small net |
| calm_mind | Calm Mind | Uncommon | ⚙ | a closed-eye meditating head |
| mind_reader | Mind Reader | Rare | ⚙ | a crystal ball |
| flag_bearer | Flag Bearer | Uncommon | $ | a raised flag with a coin |
| tip_jar | Tip Jar | Common | $ | a glass jar with coins |
| loan_shark | Loan Shark | Uncommon | $ | a shark fin with a dollar sign |
| coupon | Coupon | Uncommon | $ | a ticket coupon with dashed edge |
| golden_shovel | Golden Shovel | Uncommon | $ | a gold shovel |
| treasure_map | Treasure Map | Common | $ | a rolled map with an X |
| planted_charges | Planted Charges | Rare | $ | a dynamite bundle with a timer |
| goggles | Goggles | Common | ⚙ | desert goggles |
| dune_rider | Dune Rider | Uncommon | ×M | a sand dune with a surfer board |
| night_vision | Night Vision | Uncommon | ⚙ | night-vision goggles, green lens |
| life_jacket | Life Jacket | Common | ⚙ | an orange life jacket |
| photographic_memory | Photographic Memory | Common | ⚙ | an old camera |
| moon_pact | Moon Pact | Uncommon | ⚙ | a crescent moon with a seal |
| seismograph | Seismograph | Uncommon | ⚙ | a seismograph zig-zag line on paper |
| mirror | Mirror | Rare | ⚙ | a hand mirror |
| twin_engines | Twin Engines | Rare | ⚙ | two small jet engines side by side |
| leader | Leader | Uncommon | ×M | a crown on a number 1 |
| anchor | Anchor | Uncommon | +M | a ship anchor |
| minimalist | Minimalist | Common | +M | a single empty square frame |
| blindfold | Blindfold | Rare | ×M | a tied blindfold cloth |
| daredevil | Daredevil | Uncommon | ×M | a motorcycle helmet with lightning |
| hot_potato | Hot Potato | Uncommon | +M | a steaming potato |
| gamblers_coin | Gambler's Coin | Uncommon | ×M | a coin mid-flip |

The jiggle frames (0°, ±3°, ±6°) are made in code from the finished icon at load (`ItemArt`, nearest rotation), so no frame files are needed.

---

## 5. Cards and frames — `assets/frames/`, `assets/ui/`

Draw these directly (flat shapes); the filter is not needed.

| File | Size | Notes |
|---|---|---|
| `card_common.png` / `card_uncommon.png` / `card_rare.png` / `card_legendary.png` | 120×168 (hover/shop) | border Ash / Chip blue / Mult red / Gold |
| `card_<rarity>_slot.png` | 72×72, 50×50, 46×46 | slot-size versions (ARTSTYLE §6) |
| `card_legendary_shimmer_f1..f6.png` | 120×168 | shimmer overlay (not built yet) |
| `badge_chips.png` `badge_addmult.png` `badge_xmult.png` `badge_util.png` | 12×8 | the `+C` `+M` `×M` `⚙` corner badge |
| `card_consumable.png` | 40×40 + 120×168 | consumable frame |

---

## 6. Consumable icons — `assets/icons/<id>.png` (32×32) + `<id>_16.png` (16×16)

| id | Name | Icon subject (prompt) | Main colour |
|---|---|---|---|
| scan | Scan | a radar sweep over a 3×3 grid | Mint |
| freeze | Freeze | a snowflake on a stopwatch | Chip blue (light) / Ivory |
| double_down | Double Down | a "×2" chip stack | Mult red |
| reroll_weather | Re-roll Weather | a cloud with circular arrows | Ivory |
| map_0 … map_8 | Survey Map: N | still code-drawn (`IconArt.Templates`): the digit must stay pixel-exact; a shared map PNG with the digit stamped in code is a later option | Paper |
| charm_gold | Gold Charm | a gold gem | Gold |
| charm_glass | Glass Charm | a clear glass gem with a crack | Ivory/Ash |
| charm_echo | Echo Charm | a gem with sound rings | Chip blue |
| charm_lucky | Lucky Charm | a four-leaf clover gem | Mint |
| charm_steel | Steel Charm | a steel faceted gem | Ash |
| metal_detector | Metal Detector | a metal detector wand | Ash |
| dynamite | Dynamite | a stick of dynamite with lit fuse | Mult red |
| compass | Compass | a compass rose | Ivory |
| time_stop | Time Stop | a stopped clock with a pause sign | Violet |
| mulligan | Mulligan | a curved undo arrow | Mint |

---

## 7. Event, boss and kit art

### 7.1 Event cards — `assets/events/<event_id>.png` (160×120)
Painterly source is fine here; ordered 2×2 dither allowed. Keep the bottom 24 px calm (the event name is drawn over it in code).

| id | Name | Type | Scene (prompt) | Tint |
|---|---|---|---|---|
| sandstorm | Sandstorm | debuff | a wall of desert sand blowing across a stone grid | sand `#C9A66B` |
| fog | Fog | debuff | thick grey fog over a dark grid, one lantern ring of light | grey |
| flood | Flood | debuff | water rising over stone tiles, waves | Chip dark |
| eclipse | Eclipse | debuff | a solar eclipse ring above a dim grid | Panel / Ivory ring |
| gold_rush | Gold Rush | buff | gold veins glinting in rock | Gold |
| blood_moon | Blood Moon | mixed | a huge red moon over the felt | Mult dark |
| aftershock | Aftershock | debuff | cracked ground with shifting stones | Stone / Ivory cracks |
| mirage | Mirage | debuff | shimmering heat-haze numbers in the air | Violet / sand |

### 7.2 Boss cards — `assets/bosses/<boss_id>.png` (160×120)
Always Violet / Violet-dark dominant (ARTSTYLE: purple = boss).

| id | Name | Scene (prompt) |
|---|---|---|
| the_dune | The Dune | a giant sand dune with a face-like ridge |
| the_veil | The Veil | a hooded figure made of fog |
| the_hive | The Hive | a honeycomb of hexagons |
| the_hourglass | The Hourglass | a towering cracked hourglass |
| the_quake | The Quake | a fissure splitting the ground |
| the_liar | The Liar | a smiling mask with a second face behind it |

### 7.3 Kit cards — `assets/kits/<kit_id>.png` (120×168)

| id | Name | Scene (prompt) |
|---|---|---|
| classic | Classic | a single shovel over a stone grid |
| hex_kit | Hex Kit | a hexagon board with a hex key |
| speed_kit | Speed Kit | a stopwatch with speed lines |
| gambler_kit | Gambler Kit | a pair of dice on a grid |
| desert_kit | Desert Kit | a sand sifter in a dune |
| lantern_kit | Lantern Kit | a lantern in fog |

### 7.4 Stake chips — `assets/stakes/<stake_id>.png` (16×16)
A round poker chip in the stake's colour, drawn by hand (too small for the filter):
white, red, green, black, blue, purple, orange, gold.

---

## 8. UI and FX — `assets/ui/`, `assets/fx/`

| File | Size | Make with | Notes |
|---|---|---|---|
| `ui/heart.png` + `heart_empty.png` + `heart_break_f1..f4.png` | 16×16 | pipeline: "a simple pixel heart" | Heart `#FF4D6D` |
| `ui/coin.png` | 16×16 | pipeline: "a gold coin with a $" | Gold |
| `ui/cursor.png` | 16×16 | draw | dot centre, Ivory with Panel outline |
| `ui/fog_ring.png` | 96×96 | draw | soft ring (alpha steps of 25%) |
| `ui/panel_9s.png` | 16×16 nine-slice | draw | radius 6, 2 px edge, shadow (0,3) |
| `ui/button_9s.png` `button_gold_9s.png` | 16×16 nine-slice | draw | 2 px bottom edge |
| `ui/chips_box.png` `mult_box.png` | 80×52 | draw | Chip blue / Mult red |
| `ui/combo_bar.png` | 536×28 frame + 1 px fill | draw | |
| `ui/slot.png` | 50×50, 72×72, 46×46, 40×40 | draw | empty slot |
| `ui/leaf.png` | 10×10 | draw | Gentle-run Mint leaf |
| `ui/logo.png` | ~480×120 | pipeline from a painted logo, then hand clean-up | "CHAIN SWEEP" — letters must be hand-fixed |
| `fx/shatter.png` | 8 frames × 32×32 | draw | combo number breaking into pixels |
| `fx/sand_particles.png` | 4 × 4×4 | draw | |
| `fx/wave.png` | 4 frames × 26×4 | draw | flood wave line |
| `fx/wind_arrow.png` | 64×16 | pipeline: "a wind gust arrow" | sandstorm warning |
| `fx/quake_marker.png` | 16×16 | draw | Seismograph "QUAKE" warning |
| `fx/mirage_shimmer_f1..f4.png` | tile size | draw | shimmer over a liar number |

---

## 9. Not made with this pipeline

| Asset | Why | Keep as |
|---|---|---|
| Tile digits `digits/{L,M,S}/digits.png` (0–8 + ?) | must read in < 200 ms, unique silhouettes (ARTSTYLE §1, §3) | hand-drawn per size, or the current `TileArt` digits |
| Fonts `fonts/body.fnt`, 16 px and 32 px cuts, big numerals | glyph shapes must be pixel-exact | hand-drawn or `PixelFont` / `Numerals` |
| Popup digits `fx/popup_digits.png` | same | `Numerals` |
| Swirl and CRT shaders | not pixel art (ARTSTYLE §2) | `shaders/*.gdshader` |
| High-contrast and colour-blind variants | must recolour at runtime from `Palette` | keep sprites in *index* colours, or recolour in code |

**Colour-blind note:** `Palette.Apply` rebuilds every sprite cache. Hand-drawn PNGs in fixed colours would break the presets, so either (a) keep a greyscale + mask version of each icon and tint the meaning colour in code, or (b) export one PNG per preset. (a) is simpler.

---

## 10. Order of work

1. Pick and lock the filter preset (§1) on 3 test icons: `shovel`, `metronome`, `piggy_bank`.
2. Tiles with pictures: mine, flag, sand, flood (L, M, S; rect then hex).
3. UI basics: heart, coin, cursor, logo.
4. The 70 item icons + jiggle frames.
5. Consumable icons.
6. Event, boss and kit cards.
7. Remaining FX.

Each step: drop PNGs in `assets/`, hook the loader to prefer a PNG over the code sprite, check at ×1 and ×2 in the game, and log any style question in CLAUDE.md "Open questions".
