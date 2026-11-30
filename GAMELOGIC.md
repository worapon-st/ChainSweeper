# GAMELOGIC.md — CHAIN SWEEP

The rules and gameplay logic. **This file is the source of truth for rules.** If code disagrees with it, the code is wrong (or this file must be updated first).
All numbers are **starting tuning values** and live in `data/tuning.json`, never hard-coded (see ARCHITECTURE.md).

---

## 1. Pitch

An endless, score-chasing Minesweeper scored like Balatro. Every click is a play that scores **Chips × Mult**. Fast, correct clicks build a **combo** that pumps Mult. **Items** amplify Chips or Mult, and their slot order matters. One **environment event** per board (Sandstorm, Fog…) twists how you read it. Boards are **rectangles** or **hexagons**. Runs last 15–25 minutes and are built for high replay value.

---

## 2. Glossary

| Term | Meaning |
|---|---|
| Board | one Minesweeper field (rect or hex) |
| Action | one scoring input: a **dig** or a **chord** |
| Direct tile | a tile revealed by the action itself (dig target, or chord neighbours) |
| Cascade tile | a tile revealed by flood fill from a 0 |
| Combo | count of consecutive actions, each within the combo window |
| Ante | a group of 3 boards: Small, Big, Boss |
| Target | the score a board must reach |
| Item | a passive in one of 10 ordered slots |
| Consumable | a single-use item in one of 4 slots (Scan, Freeze, Survey Maps, Tile Charms, Tools…) |
| Event | the board's environment modifier (max one per board) |
| Kit | the starting setup chosen for a run |
| Stake | the difficulty level chosen for a run |

---

## 3. Controls

| Input | Action |
|---|---|
| **LMB** on a hidden tile | **Dig**: reveal it. Scores and counts toward the combo |
| **RMB** on a hidden tile | **Flag** / unflag. Free; does not break or refill the combo |
| **LMB** on a revealed number whose adjacent flags = its number | **Chord**: dig all its other hidden, unflagged neighbours as one action (+20 chips bonus) |
| LMB on a flagged tile | nothing (flags protect against misclicks); does not break the combo |
| LMB on a revealed number that cannot chord | **breaks the combo** ("dead click") |
| `1` – `4` | use consumable slot 1–4 (aimed ones use the tile under the cursor) |
| `Esc` | pause (pauses the combo timer and event cooldowns) |
| `Tab` (hold) | show score breakdown of the last action |

Optional setting: **Chord on both buttons** (LMB+RMB together), the classic style.

---

## 4. Boards

### 4.1 Shapes
| Shape | Neighbours | Numbers | Coordinates | Size param |
|---|---|---|---|---|
| Rectangle | 8 | 0–8 | (x, y) | width × height |
| Hexagon (a big hex made of pointy-top hex tiles) | 6 | 0–6 | axial (q, r) | radius R |

- Hex tile count: `3R² + 3R + 1` (R = 5 → 91).
- Hex neighbours (axial): `(+1,0) (−1,0) (0,+1) (0,−1) (+1,−1) (−1,+1)`.
- Hex boards get **+3% density** compared with rect boards of the same ante.

### 4.2 Generation (no-guess)
1. The player's **first dig** of a board chooses the start tile. The start tile and its neighbours are mine-free, so the first dig is always a 0 and cascades.
2. Place `mineCount = round(tiles × density)` uniformly in the remaining tiles (`board` RNG stream).
3. Run the logic solver from the start reveal. If the board can't be fully cleared without guessing, regenerate (max 300 attempts, then density −1% and retry).
4. **Gambler Kit** turns step 3 off (see §11).

The first dig scores normally and starts the combo at 1.

### 4.3 Board end
A board ends when:
- **every safe tile is revealed** (Full Clear), or
- the player presses **Cash Out** after reaching the target, or
- the player loses their **last heart**.

---

## 5. Run structure

```
Ante = Small Field → Shop → Big Field → Shop → Boss Field → Shop
Antes 1–8 = main run (win screen after Ante 8, then the choice to continue)
Ante 9+   = Endless
```

### 5.1 Target score
`target = base × growth^(ante − 1)`; base Small 1,000 / Big 1,500 / Boss 2,500; growth 1.73 for antes 1–8 (retuned from 1.6 after Items+: 10 slots made the sim win 80%), ×2 per ante from Ante 9.

| Ante | Small | Big | Boss |
|---|---|---|---|
| 1 | 1,000 | 1,500 | 2,500 |
| 2 | 1,730 | 2,595 | 4,325 |
| 3 | 2,993 | 4,489 | 7,482 |
| 4 | 5,178 | 7,767 | 12,944 |
| 8 | 46,379 | 69,569 | 115,948 |

(Display rounds to 3 significant figures: 2,993 → "2,990", 46,379 → "46,400".)

### 5.2 Reaching the target
When the board score ≥ target, the **Cash Out** button lights up. The player can:
- **Cash Out now**, or
- **keep sweeping** for bonus gold: +$1 per extra 25% of target scored, and **Full Clear** +$3.

### 5.3 Failing
- Board cleared (no safe tiles left) and score < target → **run over**.
- Hearts reach 0 → **run over**.

### 5.4 Hearts
- 3 per run (not per board).
- Digging a mine: −1 heart, combo breaks, the mine is shown as defused (it then counts as a known mine for numbers and chording), and the board continues.

### 5.5 M4 rules and numbers (all in `data/tuning.json`, flags marked ⚑)
**Run** (`run`): an ante is Small → Big → Boss; the shop opens after every cashed-out board. Beating the Boss Field of Ante 8 (`winAnte`) wins the run. The win screen then offers Endless: Ante 9+ continues with the same rules (⚑ `endlessAfterWin` true).
- Rect size = 9 (`rectSizeAnte1`) + 1 (`rectSizePerAnte`) × (ante − 1), +1 for Big (`sizeBonusBig`), +2 for Boss (`sizeBonusBoss`), capped at 16 (`rectSizeMax`).
- Density = `densityBase` 0.12 + `densityRange` 0.08 × (1 − e^(−(ante−1)/`densityAnteScale` 4)), capped at `densityMax` 0.20. A boss's `densityBonus` (from `data/bosses.json`) is added to that, still capped.

**Targets** (`targets`): `target = base × growth^(min(ante, 8) − 1) × endlessGrowth^(max(0, ante − 8))`, rounded to the nearest whole point. The values are `baseSmall` 1,000, `baseBig` 1,500, `baseBoss` 2,500, `growth` 1.73, `growthUntilAnte` 8 and `endlessGrowth` 2. The stored target is exact. Only the label rounds, to the nearest value with 3 significant figures (`display.targetSignificantFigures`): 26,844 shows as "26,800" and 40,265 as "40,300". The score is always compared with the exact target.

**Cash out**: it is allowed once the board score reaches the target, either while the board is still active (early cash out ends the board, with no Full Clear bonus) or after a Full Clear. A Full Clear below the target ends the run (§5.3). Boards outside a run (tests, tools) have target 0 and can always cash out after a Full Clear.

**Hearts** (`hearts`): `maxHearts` 0 means there is no cap (⚑). **Spare Heart** adds +1 heart when bought (`onPurchase.hearts` in `items.json`). It sells for $0 (`sellPrice`), and selling it does not take the heart back.

**Bosses** (`bosses`, `data/bosses.json`): one boss is drawn per ante, uniformly among the eligible ones, from the `bosses` RNG stream (run seed, ante). A boss that needs an environment event (The Dune, The Veil, The Quake, The Liar) is eligible only when ⚑ `eventBossesEnabled` is set; it is on since M5, so five bosses can be drawn. The Hive (hex) needs ⚑ `hexBossesEnabled`, on since M6, and only from Ante 2 (§10.7), so six bosses can be drawn from Ante 2. **The Hourglass** has no event (combo window −1.5 s, `comboWindowMs` −1500 in `bosses.json`); its board plays Normal. A boss's event and twist are in §10.5–10.6. The **Boss Tag** for beating a boss is 1 free reroll in the next shop (`tagFreeRerolls`). A free reroll costs $0 and doesn't raise the next reroll's price. Packs aren't stocked yet, so the free-pack choice doesn't exist.

---

## 6. Scoring

### 6.1 Chips per action
| Source | Chips |
|---|---|
| Direct tile | `10 + 5 × number` |
| Cascade tile | `3 + number` |
| Chord bonus | `+20` |
| Item chip amps | §8 |

### 6.2 Mult per action
```
mult = 1 + 0.5 × combo            // combo AFTER this action is counted
board rows: Survey Map levels, then Tile Charms (§8.7, §8.8)
for item in slots[1..N]:           // left to right
    item.apply(ctx)                // AddChips, AddMult, MulMult
for consumable effects active (e.g. Double Down): apply
for event modifiers (e.g. Blood Moon ×2): apply last
score = floor(chips × mult)
boardScore += score
```
Op types: `AddChips(n)`, `AddMult(n)`, `MulMult(n)`. Only the order of AddMult vs MulMult changes results.

### 6.3 Worked example (golden test)
Combo goes to 12 with this action. The player chords a satisfied 3; it opens 4 direct tiles showing 1, 2, 2, 4 (no cascades). Slots: 1 Shovel (+10 chips), 2 Metronome (+1 mult per 5 combo), 3 Hot Streak (×1.5 mult while combo ≥ 10).

| Step | Chips | Mult |
|---|---|---|
| Tiles 15 + 20 + 20 + 30 | 85 | |
| Chord +20 | 105 | |
| Combo 12 → 1 + 6 | 105 | 7 |
| Shovel +10 chips | 115 | 7 |
| Metronome +2 mult | 115 | 9 |
| Hot Streak ×1.5 | 115 | 13.5 |
| **Score** | **floor(115 × 13.5) = 1,552** | |

Swap slots 2 and 3: mult = 7 × 1.5 + 2 = 12.5 → **1,437**. Both are golden tests.

The ledger (hold `Tab`) shows these steps as running totals: the chip rows carry the base mult (`scoring.multBase`, 1), and the combo row adds only `0.5 × combo` (+6 here, 1 → 7), so each row is the previous row with its op applied.

### 6.4 Large numbers
Scores can grow very large in Endless. Score values use the `BigScore` type (ARCHITECTURE.md §7). Display: full digits below 1e9, then scientific notation (`1.23e12`).

---

## 7. Combo

- Each **dig or chord** that reveals at least one safe tile: combo +1, timer refilled to the current window.
- The timer drains in real time (paused while the game is paused, the shop is open, or a board isn't active).
- **Flags** neither break nor refill the combo.
- **The combo breaks** (back to 0) when: the timer empties; the player digs a mine; a dead click (§3).
- The first action of each board starts at combo 1 (combo doesn't carry between boards).

| Combo | Window | Tier | Reward on reaching tier |
|---|---|---|---|
| 0–4 | 5.0 s | — | — |
| 5–9 | 4.5 s | NICE! | +$1 |
| 10–19 | 4.0 s | GREAT!! | — |
| 20–39 | 3.5 s | INSANE!!! | — |
| 40+ | 3.0 s | CHAIN GOD | — |

- **Max combo** per board is recorded. At cash out, +$1 per 10 max combo.
- Window modifiers (Hourglass, Speed Kit, Blood Moon, The Hourglass boss, Gentle seed) add/subtract seconds; the final window is clamped to **[1.5 s, 8 s]**.

---

## 8. Items

- **10 slots** (`items.slotCount`), ordered, triggered left to right. The player can drag to reorder at any time except mid-action.
- Rarities and shop weights: Common 70%, Uncommon 25%, Rare 4.5%, Legendary 0.5% (Legendaries only from packs).
- Sell price = floor(buy price / 2).
- Triggers: `OnAction` (scoring), `OnReveal(tile)`, `OnFlag`, `OnComboTier`, `OnComboBreak`, `OnMineHit`, `OnBoardStart`, `OnBoardEnd`, `Passive`.

### 8.1 Chip amps
| Item | Rarity | Price | Effect |
|---|---|---|---|
| Shovel | C | $4 | +10 chips per action |
| Big Numbers | C | $5 | +8 chips per direct tile with number ≥ 3 |
| Landslide | U | $6 | cascade tiles +5 chips each |
| Chord Master | U | $6 | chord bonus ×3 (+60 instead of +20) |
| Hex Key | U | $6 | +25 chips per action on hex boards |
| Sand Sifter | U | $5 | re-dug sand tiles score as direct tiles |
| Corner Store | C | $4 | +30 chips when a direct tile is on the board edge |

### 8.2 Mult amps
| Item | Rarity | Price | Effect |
|---|---|---|---|
| Metronome | C | $5 | +1 mult per 5 combo |
| Pair Up | C | $4 | +3 mult if the action's direct tiles include two equal numbers |
| Lucky Seven | R | $8 | +7 mult per direct 7 revealed (rect only) |
| Fog Lamp | U | $6 | ×1.5 mult during Fog; Fog radius +1 |
| Hot Streak | U | $7 | ×1.5 mult while combo ≥ 10 |
| Defuser's Calm | U | $6 | +1 mult per correct flag currently on the board |
| Glass Cannon | R | $8 | ×3 mult; a mine dig costs 2 hearts |
| Chain Reactor | L | — | ×(1 + 0.1 × combo) mult |

### 8.3 Utility
| Item | Rarity | Price | Effect |
|---|---|---|---|
| Hourglass | U | $6 | combo window +1 s |
| Second Wind | U | $6 | the first mine dig of each board doesn't break the combo |
| Spare Heart | C | $5 | +1 heart on purchase (item then sells for $0) |
| Piggy Bank | C | $4 | interest cap +$5 |
| Dowsing Rod | U | $5 | on combo break, one safe hidden tile glows for 2 s |

### 8.4 Consumables (4 slots)
| Consumable | Price | Effect |
|---|---|---|
| Scan | $3 | safely reveal a 3×3 (rect) or a radius-1 hex (scores as one action) |
| Freeze | $3 | pause the combo timer for 8 s |
| Double Down | $4 | next action's score ×2 |
| Re-roll Weather | $4 | replace this board's event (only before the first dig) |

### 8.5 More items (Items+; data in `data/items.json`)
"Tile chips" = a tile's own chips (§6.1). "Grows" items keep a counter in their slot that is saved with the run.

| Group | Item | Rarity | Price | Effect |
|---|---|---|---|---|
| Chips | Prospector | C | $4 | +2 chips per tile opened |
| | Odd One | C | $4 | +6 chips per direct tile with an odd number |
| | Even Keel | C | $4 | +6 chips per direct tile with an even number (not 0) |
| | Long Shot | U | $5 | +4 chips per tile between this action and the last one (max 15 tiles) |
| | Clean Sweep | U | $6 | +100 chips when an action opens the last safe tile of a row or column (hex: any line) |
| +Mult | First Blood | C | $4 | +8 mult on the board's first action |
| | Perfect Read | U | $6 | +4 mult while you have flags and every one is on a mine |
| | Sharpshooter | C | $5 | +2 mult per flag next to the action's tile |
| | Full House | R | $7 | +15 mult if the direct tiles hold three of one number and two of another |
| | Centre Stage | C | $4 | +4 mult when a direct tile is within 2 tiles of the board centre |
| | Steady Hand | U | $5 | +1 mult per 0.5 s left on the combo bar when you act (max +8) |
| ×Mult | Monochrome | R | $8 | ×2 mult when an action opens 2+ tiles that all show the same number |
| | Glass Heart | R | $7 | ×(1 + 0.5 per heart lost this run) mult |
| | Big Bang | U | $6 | ×1.5 mult when a cascade opens 15+ tiles |
| Scaling | Fossil | U | $6 | +1 chips per 0 opened this run (grows) |
| | Pickaxe Collection | R | $7 | +2 mult per board Full Cleared while held (grows) |
| | Bounty Hunter | U | $6 | +1 mult per 2 correct flags left at each board's end (grows) |
| | Rolling Stone | R | $8 | ×(1 + 0.25 per board in a row without a combo break) mult; a break resets it |
| | Snowball | U | $6 | +3 mult per combo tier reached since your last mine dig (grows) |
| | Ledger | C | $4 | sells for $1 more per board held |
| Combo/time | Overclock | R | $8 | combo mult +0.25 per combo (0.75 instead of 0.5) |
| | Tuning Fork | U | $6 | combo window +0.05 s per combo (max +1.5 s) |
| | Tempo Lock | U | $6 | an action within 0.6 s of the last one counts +1 extra combo |
| | Encore | R | $7 | after a combo of 10+ breaks, the next action gets ×3 mult |
| | Safety Net | U | $6 | the first combo break of each board keeps half the combo (fresh window) |
| Flags | Calm Mind | U | $5 | placing a flag adds 0.5 s to the combo bar (once per tile, never above the full window) |
| | Mind Reader | R | $7 | the first wrong flag of each board shakes |
| Economy | Flag Bearer | U | $5 | cash out: +$1 per correct flag |
| | Tip Jar | C | $4 | cash out: +$3 if the board's best combo was 15+ |
| | Loan Shark | U | $0 | +$10 now; −$3 at each of the next 4 cash outs; can't be sold until paid |
| | Coupon | U | $6 | 1 free reroll in every shop |
| | Golden Shovel | U | $6 | +$1 per 40 tiles opened |
| | Treasure Map | C | $4 | after the first action, one hidden safe tile glints: +$4 when it opens |
| | Planted Charges | R | $8 | cash out: +2% board score per correct flag |
| Event | Goggles | C | $4 | sand tiles still show their number faintly |
| | Dune Rider | U | $6 | after each Sandstorm gust, the next 3 actions get ×2 mult |
| | Night Vision | U | $5 | during Fog, tiles opened at the edge of sight score their tile chips again |
| | Life Jacket | C | $4 | during Flood, a dig next to the water makes it recede 1 row |
| | Photographic Memory | C | $4 | during Eclipse, numbers stay 2.5 s longer |
| | Moon Pact | U | $6 | events can't shorten your combo window (Blood Moon keeps its ×2) |
| | Seismograph | U | $5 | Aftershock: the mine that will move is shown 3 s before it moves |
| Risk | Blindfold | R | $7 | ×2 mult; numbers vanish 1.5 s after their tile opens |
| | Daredevil | U | $6 | ×1.75 mult; you can't place flags |
| | Hot Potato | U | $5 | +1 mult per action this board; an action that starts a new combo costs $1 |
| | Gambler's Coin | U | $5 | each action flips a coin (`coin` RNG stream): ×2 or ×0.5 mult |

Rules (flags marked ⚑):
- Gold never goes below $0: Loan Shark and Hot Potato take what is there (⚑ `economy.goldCanGoNegative` false).
- Cash-out items pay on their own "Items" line; Planted Charges adds board score before the tally.
- Safety Net counts as a break for other items (Encore, Rolling Stone, Snowball, Dowsing Rod), then gives back floor(combo / 2).
- Event items are always in the shop, not only on their event's board.

### 8.6 Position and copy items
| Item | Rarity | Price | Effect |
|---|---|---|---|
| Mirror | R | $8 | copies the scoring (OnAction ops) of the item to its right |
| Twin Engines | R | $9 | the items on both sides score twice |
| Leader | U | $6 | ×1.5 mult while in slot 1 |
| Anchor | U | $6 | +10 mult while in the last slot |
| Minimalist | C | $4 | +3 mult per empty item slot |

Copies run in place, right after the copied item's own rows. Mirror never copies another Mirror or Twin Engines; an item between two Twin Engines scores three times. Behaviour hooks (counters, gold) are never copied.

### 8.7 Survey Maps (consumables `map_0` … `map_8`)
Each number 0–8 has a level (starts at 1, saved with the run). A Survey Map raises its number's level by 1, up to the last row of `tuning.surveyMaps.levels`; at the top it is rejected and kept. Maps can be used in the shop (⚑ `consumables.surveyMapsUsableOffBoard`).

| Level | Chips per tile | Mult per action |
|---|---|---|
| 1 | +0 | +0 |
| 2 | +15 | +1 |
| 3 | +30 | +2 |
| 4 | +45 | +3 |
| 5 | +60 | +4 |

Per action, for each number with level ≥ 2 opened by it: +chips × tiles opened with that number (cascade tiles count, ⚑ `surveyMaps.countCascadeTiles`) and +mult once. Hex boards have no 7 or 8, so those maps do nothing there.

### 8.8 Tile Charms (consumables `charm_*`)
A charm marks hidden, unflagged safe tiles, picked with the `loot` RNG stream. It needs the board to be started (rejected and kept before the first dig) and isn't used in the Endless Field.

| Charm | Price | Tiles | Effect when the tile opens |
|---|---|---|---|
| Gold | $4 | 3 | +$2 |
| Glass | $4 | 2 | ×2 mult on that action; 1 in 4 shatters and breaks the combo after scoring |
| Echo | $3 | 3 | its tile chips count twice |
| Lucky | $4 | 3 | 1 in 2: +10 mult on that action |
| Steel | $5 | 2 | while hidden: every action ×(1 + 0.25 per steel tile still hidden) mult |

### 8.9 Tools
| Tool | Price | Effect |
|---|---|---|
| Metal Detector | $3 | shows how many mines are within 2 tiles of the cursor |
| Dynamite | $6 | the cursor's 3×3: mines are defused for free (no heart), safe tiles open; scores as one action if any safe tile opened |
| Compass | $3 | the safest hidden tile glows for 3 s (a tile the solver proves safe, else the lowest local mine estimate) |
| Time Stop | $5 | stops the combo timer and the event's timers for 6 s |
| Mulligan | $5 | undoes your last mine dig: the heart and the combo come back. Only before your next scoring action (⚑ `consumables.mulliganOnlyBeforeNextAction`); not after a wrong-flag chord or a hit that ended the board |

Tools that need the board (all but Time Stop and Mulligan) are rejected and kept before the first dig.

---

## 9. Shop and economy

- After every board. Stock: 2 items, 2 consumables, 1 pack (pick 1 of 3 items).
- Reroll: $5, +$1 per reroll in the same shop.
- Income per board: Small $3, Big $4, Boss $5, plus bonuses (§5.2, §7), plus **interest** $1 per $5 held, cap $5 (Piggy Bank raises the cap).
- Starting gold: $4.

### 9.1 M3 rules and numbers (all in `data/tuning.json`, flags marked ⚑)
**Items** (`items`): 10 slots (`slotCount`); sell price = floor(price / `sellPriceDivisor` 2). Items with no effect this action (+0 chips, ×1 mult) add no ledger row and don't jiggle (⚑ `scoring.skipIdentityItemOps`). The shop never offers an item you own or one already on the shelf (⚑ `allowDuplicateItems` false).
Behaviour items: **Second Wind** is used by the first mine dig of the board even at combo 0. **Glass Cannon** adds +1 heart to each mine dig's cost (`stats.extraHeartsPerMineHit`). **Dowsing Rod** picks the glowing tile uniformly from safe hidden tiles with the `loot` RNG stream.

**Consumables** (`consumables`): 4 slots (`slotCount`), keys 1–4. They can be sold for floor(price / 2) (⚑ `canSell`, `sellPriceDivisor`).
- **Scan** reveals the hidden, unflagged safe tiles of the 3×3 around the hovered tile as direct tiles; 0s among them cascade as usual. It all scores as one action (`ActionKind.Scan`) and refills the combo. Mines inside stay hidden and are not flagged (⚑ `scanFlagsMines` false). Used before the first dig, the aimed tile is the start tile. It is rejected (and kept) with no tile hovered, or when nothing safe is hidden there.
- **Freeze** pauses the combo drain for 8 s. A second Freeze adds to the remaining time. The time runs out between boards.
- **Double Down** multiplies the next scoring action by ×2 as the last ledger row, after every item. Only one can be pending at a time; a second is rejected and kept. A pending one carries over to the next board.

**Cash out** (`economy`) comes once the target is reached, either early or after a Full Clear (§5.5). It pays the following lines, and the total is their sum:
- Board reward: Small $3, Big $4, Boss $5 (the board kind comes from the ante, §5.5).
- Overflow: +$1 (`goldPerOverflowStep`) per full 25% of the target (`overflowStepOfTarget`) scored above it.
- Full clear: +$3 (`fullClearGold`), only when the board was fully cleared (not on an early cash out).
- Max combo: +$1 (`goldPerMaxComboStep`) per 10 (`maxComboStep`) of the board's best combo.
- Combo tiers: the tier gold (§7) earned on the board is shown on its own line (⚑ `tierRewardsPaidAtCashOut`; when false it is paid the moment the tier is reached).
- Interest: $1 per $5 held (`interestStep`, `goldPerInterestStep`), capped at $5 (`interestCap`). Piggy Bank adds +$5 to the cap. Interest is counted on the gold held **before** this payout (⚑ `interestOnGoldBeforePayout`).

**Shop** (`shop`): each visit draws from its own `shop` stream (run seed, visit number), so the same run seed gives the same shelves.
- Stock: 2 items and 2 consumables. Packs are not stocked yet, because they have no price.
- An item's rarity is rolled with `rarityWeights`, then the item is picked uniformly within that rarity. If a rarity has nothing left, the next rarity up is used (Common → Uncommon → Rare → Legendary). Legendaries are not stocked (⚑ `legendaryInShop` false). Consumable offers are picked by their `weight` in `data/consumables.json` (default 1; each Survey Map 0.35, so the nine maps together weigh about three other consumables) and may repeat.
- Reroll costs $5 (`rerollBaseCost`) + $1 (`rerollCostStep`) per earlier reroll in the same shop. It replaces the unsold item offers and the consumable offers (⚑ `rerollIncludesConsumables`).
- Buying needs enough gold and a free slot.

---

## 10. Environment events

### 10.1 Event rules
1. **One event per board, never more.** Events never stack. A Kit's forced event replaces the rolled event, and Re-roll Weather swaps it.
2. **Debuff events run on long cooldowns** (table §10.3). Cooldowns live in tuning.
3. **A replaced debuff event starts slow:** if a debuff event arrived by replacement (Re-roll Weather or a Kit), its **first trigger waits 1.5× its cooldown**.
4. The event is shown on a card before the board starts.
5. Cooldowns only tick while the board is active and unpaused. Time-based cooldowns don't start until the first dig.

### 10.2 Event list
| Event | Type | Effect |
|---|---|---|
| Normal | — | nothing |
| Sandstorm | debuff | a gust refills 4–8 random revealed tiles with **sand** (never the cursor tile or its neighbours). A wind arrow warns 2 s before. Sand tiles are known safe and hide their number until re-dug. Re-digging a sand tile is a valid action (combo +1) that scores as a cascade tile |
| Fog | debuff | only tiles within **radius 2** of the cursor (5×5 square, or 19 hexes) show state and numbers. Outside: revealed tiles look flat and unnumbered; flags stay visible |
| Flood | debuff | water rises 1 row (rect) / 1 ring band (hex, from the bottom) per cooldown. Hidden tiles under water can't be dug. A revealed 0 next to flooded tiles drains them |
| Eclipse | debuff | numbers fade after being revealed; hovering a tile shows its number again |
| Gold Rush | buff | 5 hidden safe tiles hold gold veins (+$2 each when dug); they glint faintly |
| Blood Moon | mixed | combo window −1 s; final mult ×2 |
| Aftershock | debuff, boss only | one hidden mine moves to a neighbouring hidden tile that isn't flagged; numbers that changed flash white for 1 s |
| Mirage | debuff, boss only | 3 revealed numbers are wrong by ±1 and shimmer; the solver check treats them as unknown |

### 10.3 Debuff cooldowns
| Event | Cooldown |
|---|---|
| Sandstorm | gust every **15 s** |
| Flood | rise every **20 actions** |
| Eclipse | numbers fade after **2.5 s** |
| Aftershock (boss) | a mine shifts every **30 s** |
| The Dune (boss) | gust every **10 s** |

Fairness rules:
- Sandstorm never covers the tile under the cursor or its neighbours.
- Aftershock never moves a mine onto a flagged tile or next to the cursor, and never makes the board unsolvable (re-check with the solver; skip the shift if it would).
- Flood never covers the last reachable safe tiles: if all hidden safe tiles would be under water, the rise is skipped.

### 10.4 Event chance by ante (Small and Big Fields)
| Ante | 1 | 2 | 3 | 4 | 5+ |
|---|---|---|---|---|---|
| Chance of a non-Normal event | 0% | 25% | 40% | 50% | 60–100% (+10% per ante) |

Weights among events: Sandstorm 20, Fog 20, Flood 15, Eclipse 15, Gold Rush 15, Blood Moon 15.

### 10.5 Boss Fields
| Boss | Event + twist |
|---|---|
| The Dune | Sandstorm, gust every 10 s |
| The Veil | Fog radius 1 |
| The Hive | hex board, +5% density |
| The Hourglass | combo window −1.5 s |
| The Quake | Aftershock |
| The Liar | Mirage |

Beating a boss gives a **Boss Tag**: a free pack or a free shop reroll (player's choice).

### 10.6 M5 rules and numbers (per-event values in `data/events.json`, the rest in `data/tuning.json` → `events`; flags marked ⚑)
**Selection.** Each board has one event slot (`EventScheduler`): setting an event replaces the one before, so two can never be active. A Small or Big Field rolls on its own `events` RNG stream (run seed, "events", ante, board of the ante). First it checks `NextDouble() < chance`, where the chance is `chanceByAnte` [0, 0.25, 0.40, 0.50] for Antes 1–4 and `chanceFirstAfterTable` 0.60 + `chanceStepAfterTable` 0.10 × (ante − 5) from Ante 5, capped at `chanceMax` 1.0. On a hit, it picks by `weight` among the events that aren't `bossOnly`. A Boss Field doesn't roll. It gets its boss's event with the twist from `bosses.json` (The Dune `eventCooldownMs` 10,000; The Veil `eventRadius` 1). The Hourglass plays Normal.
**Timing.** Time cooldowns (Sandstorm, Aftershock) start at the board's first dig, or at a Scan used before it. They only advance with game time, so they stand still while paused or in a menu. A trigger runs at its exact due time, in order with combo timeouts, so splitting the same span into more or fewer ticks gives the same result. A **replaced** debuff (Re-roll Weather, later Kits) waits `replacedFirstCooldownFactor` 1.5× for its first trigger: Sandstorm's first gust comes at 22.5 s, Flood's first rise after 30 actions, and Eclipse's first-action numbers fade after 3.75 s. Buffs and mixed events don't change.
**Cursor.** Sandstorm and Aftershock read the tile under the cursor. While one of them is active, cursor moves are board commands (`Command.Cursor`), so replays see them. A dig, flag, chord or Scan also puts the cursor on its tile.
- **Sandstorm** (`cooldownMs` 15,000, `warningMs` 2,000, `tilesMin` 4, `tilesMax` 8, `cursorSafeRadius` 1). The wind warning (`EventWarning`) comes 2 s before each gust. A gust buries 4 + `NextInt(5)` revealed, non-defused, non-sand tiles. They are picked uniformly from those farther than 1 tile (Chebyshev) from the cursor; if fewer are left, it takes all of them. Sand on a revealed 0 is allowed. A sand tile stays revealed but hides its number. Digging it again (LMB or chord on it) clears the sand. That re-dig is an action (`ActionKind.SandRedig`, combo +1) worth one cascade tile, 3 + number chips; with **Sand Sifter** it is worth one direct tile instead.
- **Fog** (`radius` 2; The Veil 1; **Fog Lamp** +1 through `stats.fogRadius`). Only tiles within the radius of the cursor (Chebyshev, so radius 2 is a 5×5 square) show their numbers. Revealed tiles outside are drawn flat and unnumbered; flags and hidden tiles look as usual. With no cursor on the board, nothing shows. Fog never changes board state; it only fills a `VisibilityMask`.
- **Flood** (`cooldownActions` 20, `rowsPerRise` 1, ⚑ `recedeWhenNoDryTile` true; hex in §10.7). Every 20 scoring actions the water rises one row from the bottom. A tile in that row is flooded unless it is next to an open 0. A hidden tile under water can't be dug: the dig does nothing (`DigBlocked`) and leaves the combo alone. Chord and Scan skip such tiles. Opening a tile drains it, and an opened 0 drains its flooded neighbours. Open tiles in a flooded row keep their numbers. **Fairness:** a rise that would leave no dry hidden safe tile is skipped (`EventSkipped`). If the player opens the last dry safe tiles, the water recedes a row at a time until one is dry again.
- **Eclipse** (`fadeMs` 2,500). A number fades 2.5 s after its tile opens; hovering a tile shows its number. Eclipse never changes board state.
- **Gold Rush** (`veins` 5, `goldPerVein` 2, ⚑ `paysOnCascade` true). After the board's first action, 5 hidden safe tiles are drawn uniformly with the events stream and get a vein (they glint). Opening one pays +$2 at once, whether it was dug or opened by a cascade (`GoldVeinDug`, `GoldChanged`).
- **Blood Moon** (`comboWindowMs` −1,000, `finalMult` 2). The combo window is 1 s shorter, still clamped to [1.5 s, 8 s]. Every action's mult is ×2 as the very last ledger row, after items and Double Down (§6.2). The row's source is `blood_moon`.
- **Aftershock** (boss only, The Quake: `cooldownMs` 30,000, `flashMs` 1,000, `cursorSafeRadius` 1, `attempts` 10, ⚑ `canMoveFlaggedMines` false). Every 30 s one hidden mine moves to a hidden neighbouring tile. A flagged mine doesn't move, and the target can't be flagged, can't be a mine, and can't be within 1 tile of the cursor. Up to 10 random allowed (mine, target) pairs are tried. A move is kept only if the board can still be cleared without guessing from what the player sees: revealed numbers, defused mines and the mine count, with flags not trusted. Otherwise the move is undone and, after 10 failures, the shift is skipped. Revealed numbers that changed flash for 1 s (`NumberChanged`); where the mine went is never shown.
- **Mirage** (boss only, The Liar: `liars` 3, `offset` 1, `attemptsPerAction` 3). After each action, while fewer than 3 numbers lie, up to 3 random candidates are tried. A candidate is a revealed number ≥ 1 with a hidden neighbour. The sign (±1) comes from the events stream. A lie never shows 0 or more than the tile's neighbour count; if one sign would, the other is used, and if both would, the candidate is dropped. A candidate is kept only if the board stays solvable when every lying number is treated as unknown. A liar shimmers and keeps its lie for the rest of the board. The rules (chords, scoring) always use the true number.
**Re-roll Weather** ($4): replaces the board's event with a different one, weighted and picked with the events stream, never a boss-only event. The new event counts as replaced. It works only before the first dig (otherwise `TooLate`, and the consumable is kept). It is rejected on a Normal board (⚑ `rerollWeatherOnNormal` false → `NoEvent`) and on a boss's event (⚑ `rerollWeatherOnBoss` false → `BossEvent`).
**Fog Lamp** ($6, Uncommon): ×1.5 mult while the board's event is Fog (op condition `"if": {"event": "fog"}`), and Fog radius +1. **Sand Sifter** ($5, Uncommon): re-dug sand tiles score as direct tiles (`stats.sandRedigAsDirect`).
**Saves** (v2): the ante's boss and the board's start event are saved. A Re-roll Weather swap is a logged command and replays. A v1 save loads with The Hourglass and a Normal board.

### 10.7 M6 hex rules and numbers (`data/tuning.json` → `run`, `bosses`; flags marked ⚑)
**Board.** A hex board of radius R is the big hexagon of pointy-top tiles with `max(|q|, |r|, |q + r|) ≤ R` (3R² + 3R + 1 tiles). Rows are r = −R (top) to R (bottom). The start tile is the centre (0, 0). Every rule of §4–§9 runs unchanged over the six neighbours: numbers 0–6, cascade, chord, Full Clear, the solver and no-guess generation. **Distance** is hex distance `(|Δq| + |Δr| + |Δq + Δr|) / 2` (rect: Chebyshev); every radius in the rules (Fog, Scan, cursor safety) uses it. The **edge** (Corner Store) is the outer ring.
**Which boards are hex.** A Small or Big Field from Ante `hexFromAnte` 2 is hex when its roll on the `shape` stream (run seed, "shape", ante, board of the ante) is below `hexChance` 0.30. A Boss Field is hex only when its boss is The Hive (`"shape": "hex"` in `bosses.json`).
**Radius.** `radius = hexRadiusAnte1 5 + floor((ante − 1) × hexRadiusPerAnte 0.5)` + `sizeBonusBig` 1 / `sizeBonusBoss` 2, capped at `hexRadiusMax` 8. So Ante 2 Small is 5 (91 tiles), Ante 4 is 6, Ante 8 is 8 (217 tiles).
**Density.** The rect density for the ante (with the boss bonus, capped at `densityMax` 20%) + `hexDensityBonus` 0.03, capped at `hexDensityMax` 0.23. Ante 8 is 21% on hex; The Hive (+5%) is 21.8% at Ante 2 and reaches the 23% cap from Ante 3.
**The Hive** (⚑ `hexBossesEnabled` true since M6). It is eligible only from Ante `hexFromAnte` (⚑ `hexBossesFromHexAnte` true), so Ante 1 never has a hex board. Its board has the Boss radius and +5% density, and plays Normal (no event).
**Hex Key** ($6, Uncommon): +25 chips per action on hex boards (op condition `"if": {"boardShape": "hex"}`). **Lucky Seven** never applies on hex (no 7s).
**Events on hex.** Sandstorm: no sand within hex distance 1 of the cursor (its six neighbours); a gust fills its tiles left to right on screen. Fog radius 2 is 19 hexes. **Flood** rises one tile row at a time from the bottom row (r = R), the same as rect (⚑ `hexRisesByRow` true in `events.json`; false floods by rings from the rim inward). Aftershock moves a mine to one of its six neighbours. Mirage lies stay within 1–6. **Scan** reveals the radius-1 hex (7 tiles).
**Saves** (v3): a board saves its shape and size. A v2 save loads as a rect board sized by the ante rules.

---

## 11. Difficulty

### 11.1 Within a run
| Parameter | Ante 1 | Ante 4 | Ante 8 | Cap |
|---|---|---|---|---|
| Rect size | 9×9 | 12×12 | 16×16 | 16×16 |
| Hex radius | — (rect only) | 6 | 8 | 8 |
| Density | 12% | 15% | 18% | 20% |

- `density(ante) = 0.12 + 0.08 × (1 − e^(−(ante−1)/4))`.
- Hex boards appear from Ante 2 (30% of non-boss boards); Hex radius from Ante 2 is `5 + floor((ante − 1) / 2)`, and hex density is rect + 3%, capped at 23% (§10.7).
- Size: Small = base size, Big = +1, Boss = +2, all capped.

### 11.2 Across runs (chosen, never forced)
- **Stakes** (unlocked by winning on the previous stake):

| Stake | Adds |
|---|---|
| White | base game |
| Red | −1 heart |
| Green | targets ×1.2 |
| Black | Mirage can appear on any board |
| Blue | combo window −0.5 s |
| Purple | shop prices +$1 |
| Orange | Re-roll Weather costs $8 |
| Gold | targets ×1.5 and interest cap $3 |

Stakes stack downward: Green includes Red.
- **Gentle seed offer:** after 3 losses in Ante 1–2 in a row, offer (never force) one run with combo window +2 s. Shown in run history with a leaf icon.
- **No permanent power.** Unlocks add new items, kits and events, never stat boosts.

---

## 12. Kits (starting setups)
| Kit | Start | Rule |
|---|---|---|
| Classic | — | standard |
| Hex Kit | +1 item slot (11) | all boards are hex |
| Speed Kit | combo window +1 s | 2 hearts |
| Gambler Kit | — | no-guess off; when a forced 50/50 is dug correctly, next action ×2 mult |
| Desert Kit | Sand Sifter | Sandstorm on every board (replaces the rolled event) |
| Lantern Kit | Fog Lamp | Fog on every board (replaces the rolled event) |

### 12.1 M7 rules and numbers (kits in `data/kits.json`, stakes in `data/stakes.json`, the rest in `data/tuning.json` → `meta`; flags marked ⚑)
**Run setup.** A run starts with one kit and one stake (default Classic on White). Both are part of the run save, the replay and the state hash. A kit or stake only changes rules through its `rules` block (`RuleModifiers`), folded once at run start into `RunRules`: every stake at or below the chosen one, then the kit, then Gentle. How keys stack: hearts `startingHearts` replaces the tuning value and `heartsDelta` adds, never below `minStartingHearts` 1; `comboWindowMs` adds (to every tier, every board); `targetMult` multiplies, applied before rounding; `shopPriceDelta` adds to item and consumable prices (not rerolls, ⚑ `stakeSurchargeOnRerolls` false; sell prices stay half the list price); `consumablePrices` sets a final price (⚑ `stakePriceOverrideIsFinal` true, so Orange + Purple is still $8); `interestCap` replaces; `itemSlots` adds slots; `noGuess` false turns it off.
**Stakes** (§11.2): Red `heartsDelta` −1 → 2 hearts. Green `targetMult` 1.2 (Ante 1 Small 1,200). Black `extraEventWeights` Mirage 15: Mirage can be rolled on Small and Big Fields with weight 15 (it stays a boss event otherwise; Re-roll Weather can also pick it). Blue `comboWindowMs` −500. Purple `shopPriceDelta` +1. Orange Re-roll Weather $8. Gold `targetMult` 1.5 (×1.8 with Green) and `interestCap` 3.
**Kits** (§12): Hex Kit `itemSlots` +1 (6 slots) and `boardShape` hex on every board, including Ante 1 and every Boss Field (radius and density from §10.7). Speed Kit `comboWindowMs` +1000 and `startingHearts` 2 (1 on Red or higher). Gambler Kit `noGuess` false (every board takes the first layout) and `guessRewardMult` 2: a dig is a **forced guess** when, just before it, the logic solver finds no provably safe hidden tile from what is open (Mirage lies ignored); if that dig is safe, the next scoring action gets a ×2 mult row (source `gambler_kit`), after Double Down and before the event mult. The pending reward ends with the board. Desert Kit starts with Sand Sifter and `forcedEvent` Sandstorm; Lantern Kit starts with Fog Lamp and `forcedEvent` Fog. A forced event replaces the rolled one on every Small and Big Field and on a boss without its own event, and counts as replaced (§10.1.3: the first trigger waits 1.5× its cooldown). A boss's own event stays (⚑ `kitEventReplacesBossEvent` false). The shop never offers a kit's starting item while it is held.
**Unlocks** (pure data in the profile; no stat boosts): Classic always. Hex Kit: beat The Hive. Speed Kit: reach a ×20 combo. Gambler Kit: reach Ante 5. Desert Kit: beat The Dune. Lantern Kit: beat The Veil. Stake n is unlocked by winning a run on stake n − 1 with any kit (⚑ `stakeUnlocksPerKit` false). A win is recorded at the cash out that beats the Ante-8 boss. Runs with a typed seed count for nothing (⚑ `seededRunsCountForUnlocks` false); Gentle runs count (⚑ `gentleRunsCountForUnlocks` true).
**Gentle seed** (§11.2): a run lost at Ante ≤ `gentleMaxAnte` 2 adds 1 to the streak; a later loss or a win resets it; an abandoned run leaves it (⚑ `gentleAbandonCountsAsLoss` false). At `gentleLossStreak` 3 the Run Setup screen offers one Gentle run (off until the player ticks it). Pressing START answers the offer either way and resets the streak. A Gentle run adds `gentleComboWindowMs` 2000 to the window (on top of kit and stake) and has a leaf in history.
**Profile** (`profileVersion` 1, written by the game to `user://profile.json`): unlocked kits, highest stake won per kit, bosses beaten, stats (runs, wins, losses, abandons, Gentle runs, best ante, best combo, best score), the collection (items, consumables, events, bosses and kits seen: held, offered in a shop, or played) and run history, most recent first, capped at `historyMax` 200. A history entry has the date (from the caller), seed, typed-seed flag, kit, stake, Gentle flag, result (win / loss / abandoned) and cause (out of hearts / below target / abandoned / retired after the win), ante and board reached, boards won, score, best action with chips × mult, and max combo. A run is recorded once: when it is lost, when the player ends it after the win (END RUN or a later loss in Endless; both count as a win), or as abandoned when a new run replaces an unfinished one.
**Saves** (v4): the run save has the kit, stake, Gentle and typed-seed flags. A v3 save loads as Classic on White.

---

## 13. Endless Field mode

- One infinite board made of **16×16 chunks**, generated as the player's revealed area comes within 1 chunk of an ungenerated one.
- Density: `0.13 + 0.002 × chunkDistance`, capped at 0.22.
- No targets. 3 hearts. Combo, items and scoring as usual.
- Every 4th chunk contains a **cache tile** (gold, safe): digging it offers 1 of 3 items.
- No-guess is guaranteed **within the frontier**: new chunks are generated so the solver can continue from the current knowledge across the chunk border.
- Score is submitted to the Endless leaderboard when the run ends.

### 13.1 M8 rules and numbers (all in `data/tuning.json` → `endless` / `leaderboard`, flags marked ⚑)

| Rule | Value |
|---|---|
| Chunk size | `endless.chunkSize` = 16 |
| Density per chunk | `densityBase` 0.13 + `densityPerChunk` 0.002 × chunkDistance (Chebyshev distance of the chunk from (0, 0)), capped at `densityMax` 0.22 |
| Hearts | `startingHearts` = 3. No targets, no cash out, no shop, no antes, no events, no kits or stakes (Classic on White). |
| Start | the start tile is the middle of chunk (0, 0) (local 8, 8); it and its 8 neighbours are mine-free, so the first dig is a 0 |
| Generation | when a tile of a chunk opens for the first time, every chunk within `generateRadius` (1) of it is generated, and before any dig / flag / chord / Scan the clicked chunk and its neighbours are too. A cascade that reaches the rim of a chunk whose neighbour isn't there yet generates it and goes on. |
| World edge | chunks up to `maxChunkDistance` (1000) from (0, 0); the cascade stops at the edge |
| Border no-guess | see below: `frontierBand` 2, `entrySidesRequired` 4, `maxAttempts` 20 |
| Caches | a chunk whose coordinates are both multiples of `cacheChunkSpacing` (2) holds one cache tile: one chunk in each 2 × 2 block, i.e. "every 4th chunk". The cache is a safe interior tile (never the start zone) with a gold box on it. |
| Cache offer | opening it offers `cacheOffers` (3) items; pick one into the first free item slot or skip. Rarity by the shop weights; ⚑ `cacheIncludesLegendary` (true) adds Legendaries (Chain Reactor) with the Legendary weight. Never an item you own, never twice on one offer, never one in `cacheExcludedItems` (Hex Key, Fog Lamp, Sand Sifter: no hex or events in the field; Piggy Bank, Corner Store: no shop). A full set of slots rejects the pick and keeps the offer. Caches found while one is open wait in a queue (at most 32). Spare Heart adds its heart when picked. |
| Cache by cascade | ⚑ `cacheOpensOnCascade` (true): a cascade opens a cache like a dig. False: a cascade stops at a cache tile. |
| End | the player ends the field (END FIELD), or the hearts run out. The run is over; its score is the run total. |
| Distance | the farthest opened tile from the start tile, in tiles (Chebyshev); shown on the HUD and on the leaderboard |
| Memory (no gameplay effect) | `compactDistance` 6 chunks from the last command's chunk; layouts prefetched within `prefetchRadius` 2 on worker threads |
| Leaderboard | `leaderboard.maxEntries` 100 kept; a replay over `maxReplayCommands` (2,000,000) commands or `maxReplayBytes` (64 MiB) decompressed is refused |

**Border no-guess (how "no-guess within the frontier" is met).** A chunk's layout depends only on its own coordinates and
the run seed, so the field is the same whatever order it is explored in. It is drawn in two stages from the stream
`Hash64(runSeed, "endless", cx, cy)`: first the **frame** (the outer `frontierBand + 1` = 3 rings, mines placed blind at
the chunk's density), then the **interior** (the 10 × 10 middle), re-rolled up to `maxAttempts` times. Each attempt is
checked against all 8 neighbours' frames (also pure): for each side, the neighbour's 2-tile band along the border is
open (its mines known), and the logic solver (no global mine count: the field has none) must prove every safe tile of
the chunk. The start chunk must also be clearable from the start tile alone. An attempt that passes all
`entrySidesRequired` sides is taken; if none does, the attempt that passed the most sides is kept and the chunk is
**counted as a generation failure** (stats, Sim). A player who clears the field chunk by chunk therefore never has to
guess at a border of an accepted chunk. Measured failure rate: ~9 % near the start, rising with density (~25 % at
distance 20, more at the cap); in Sim play the bot needed no guess at all (it sees more than the one band the check
assumes).

**Chain Reactor** (Legendary, packs and caches only, price 0 as it is never sold in the shop): `×(1 + 0.1 × combo)` mult,
written in items.json as `MulMult` with `per: combo`, `base: 1`, `amount: 0.1` (the `base` key: value = base +
⌊count / every⌋ × amount).

---

## 14. Meta and replay

- **Daily seed:** same boards, events and shop rolls for everyone that day; one scored attempt.
- **Weekly challenge:** a fixed seed with a rule (e.g. "hex only, no flags").
- **Seeds** are shown in the pause menu and can be typed in for unscored runs.
- **Collection:** items, events, kits and bosses seen; achievements unlock new content.
- **Run history:** seed, kit, stake, final ante, best action (with its breakdown), max combo.

---

## 15. Edge cases

- Chord that would open a mine (a wrong flag): the mine detonates (−1 heart, combo break); other safe tiles from the chord still reveal and score. The break happens first, so those tiles score as a new combo of 1 (`chord.wrongFlagBreaksComboBeforeScoring`, see CLAUDE.md open questions).
- LMB on a revealed 0, on a defused mine, or on a satisfied number with nothing left to open does nothing — it is not a dead click (`combo.satisfiedNumberWithNothingToOpenIsDeadClick = false`).
- The no-guess solver enumerates frontier components of at most `solver.maxEnumerationCells` (24) cells and `solver.maxEnumerationNodes` (200,000) search nodes; anything larger counts as "can't deduce", so the board is regenerated.
- If a cascade reveals the last safe tile, Full Clear triggers after scoring.
- Cash Out is available only when score ≥ target and no action is resolving.
- Pausing stops the combo timer and all time cooldowns; it hides the board during Fog/Eclipse (no peeking).
- All random choices use named RNG streams so seeds reproduce exactly.
