# RallyMonarch — Redesign Architecture & Boss #1: The Timekeeper

> **Visual Identity:** Keep the current sharp toon / *Ultrakill*-meets-architectural aesthetic and palette. **Upgrade quality:** replace rough block models with proper sculpted multi-part Blender assets (arena, table, ball, paddle, boss).

---

## 1. Core System Redesign (Applies to Every Boss)
- **Replace bosses one by one**, starting with **The Arbiter → The Timekeeper**.
- **Unique themed assets per boss:** Every boss gets their own **Arena**, **Table**, **Ball**, **Paddle**, and **character silhouette** (no copy-pasted manor hall).
- **One Ball per Boss + Side-Based Ownership Rule:**
  - Player starts with the **Regular Ball**.
  - No random ball swaps every time a boss takes damage.
  - Each boss has **1 signature ball**.
  - **Core twist:** A ball's special effect **only activates on the opponent's half/arena** (your ball works on the boss's side; the boss's ball works on your side).
- **Paddle = Full Moveset (3 Abilities, Layout-Independent Physical Keys):**
  - Defeating a boss unlocks their **Ball** and **Paddle (full 3-move kit)**—never discards previous unlocks.
  - Bind by **physical scan-code position** (top-row left-hand cluster):
    - Slot 1: `Q` (QWERTY) / `A` (AZERTY)
    - Slot 2: `W` (QWERTY) / `Z` (AZERTY)
    - Slot 3: `E` (QWERTY) / `E` (AZERTY)
  - HUD always renders the player's actual key label via the Input System display string (never hardcoded letters).
- **Pre-Fight Loadout Menu:** Before each fight, choose any **collected Ball** and any **collected Paddle**.
- **Real AI Vulnerability:** Every boss AI must genuinely react to and be fooled by player abilities (caught off guard by Skip and Rewind, frozen by Stop)—never cosmetic.

---

## 2. Boss #1: The Timekeeper

### General Rules & Balance
- **Theme:** Dedicated **Timekeeper Arena & Table** (clockwork / celestial / surreal architectural toon look).
- **Ball Speed Rule:** **Fixed base ball speed** (`enableRallySpeedRamp = false`) so zone + ball math stays exact and predictable.
- **Boss TTK (16–17 hits):** Boss HP and damage scaling tuned so defeating The Timekeeper takes **16–17 scoring hits** (Phase 2 triggers cleanly at 50% HP around hit 8–9).
- **Player Survival (5–6 hits):** Boss hits deal **17–20 damage** against `100` player HP, so the player can only survive **5–6 hits**.
- **Harder AI & Zero Sideline Blind Spots:**
  - Full sideline lateral reach (at least `±1.85` matching player court width — never clamped short at `±1.62`).
  - Much lower `trackingError`, tighter `reactionLag`, and faster court speed than v0.1.0 bosses so corner shots cannot be cheesed.

### The Timekeeper's Ball (Fast / Slow Ball)
- Spends **most of the time at Normal speed (`1.0x`)**.
- When its effect triggers, **50/50 split**:
  - **Slow:** `0.75x`
  - **Fast:** `1.5x`
- Only applies on the **opponent's half** per the core ball rule.

### The Table — 4 Ever-Changing Time Zones
- **4 quadrants:** 2 on the player's side, 2 on the boss's side.
- Each side has **1 Speed-Up zone (`+0.5x`)** and **1 Slow-Down zone (`-0.25x`)**.
- **Opposite layout:** Player's Speed-Up is opposite the boss's Slow-Down (and vice versa).
- **Side Activation Rule:** Arena speed modifiers **only apply on the opposite side of whoever just hit the ball**.
  - Player shoots → normal speed across player's half → modified only once it crosses the net onto the boss's half.
  - Boss shoots → normal speed across boss's half → modified only once it crosses the net onto the player's half.
- **Additive Speed Matrix (`0.5x` – `2.0x` range):**

| Ball State | Slow Zone (`-0.25x`) | Speed Zone (`+0.5x`) |
| :--- | :---: | :---: |
| **Slow (`0.75x`)** | **`0.5x`** | **`1.25x`** |
| **Normal (`1.0x`)** | **`0.75x`** | **`1.5x`** |
| **Fast (`1.5x`)** | **`1.25x`** | **`2.0x`** |

- **Phase 1 Arena:** Periodically, a clock **tick** flips all 4 zones to their opposite (`Speed ↔ Slow`).
- **Phase 2 Arena (< 50% HP):** All 4 zones **rotate clockwise every 3 seconds** with a clock-sweep animation.

### Phase 1 Moveset (100% → 50% HP — Single Moves Only, No Combos)
1. **Time Stop:**
   - **Player** is completely frozen (no paddle movement).
   - **Boss, boss paddle, and ball** are all **slowed down** (so the boss cannot blitz you).
   - When the ball crosses the **halfway point (net)** onto your side, **you, the boss, and the ball** all snap back to normal speed → tight reaction deflection.
2. **Time Rewind:**
   - Right as the boss sees you're about to deflect the ball, he **rewinds time**, pulling the ball back and redirecting it to a **different angle** → quick re-read + tight timing.
3. **Time Skip:**
   - **Only triggers when the ball is at Normal (`1.0x`) speed** and **ignores all speed modifiers/zones**.
   - Follows the **exact same trajectory/course as a normal rally**—just teleporting halfway along its flight path so it vanishes and reappears straight onto your side for a tight deflection.
   - Reappearing includes a crisp **spawn/flash effect** so you immediately spot where the ball returned.

### Visual Identity, VFX, Screen Filters & Audio
- **Boss & Paddle Silhouettes:**
  - **The Timekeeper** must look unmistakably like a sculpted timekeeper (not stacked blocks).
  - **The Timekeeper Paddle** must be **clock-themed**, distinct, and memorable so players instantly recognize it in the pre-fight loadout menu.
- **Ball Speed Visual States (All 6 Readable at a Glance):**
  - **Ultra Slow (`0.5x`):** distinct heavy/frozen slow-state visual (e.g. icy/muted clock-drift aura + stretched slow trail).
  - **Slow (`0.75x`):** lighter slow-state visual.
  - **Normal (`1.0x`):** clean baseline look.
  - **Mixed (`1.25x`):** **blended visual** combining both the slow and fast effects.
  - **Fast (`1.5x`):** crisp accelerated look (sharper glow + faster trail).
  - **Super Fast (`2.0x`):** high-intensity fast visual (brightest streak/afterimages).
- **Move Screen Filters & Ball VFX:**
  - **Time Stop:** dedicated full-screen filter/tint so you instantly know time is stopped.
  - **Time Rewind:** dedicated rewind filter/effect (reverse trail + screen cue).
  - **Time Skip:** distinct disappear + **reappear burst/ring effect** on the ball so you spot it immediately when it comes back.
- **Audio Cues:**
  - Suited sound effects for every move (Time Stop, Time Rewind, Time Skip).
  - **Phase 1 Arena:** crisp clock **tick** sound whenever the 4 zones flip to their opposite.
  - **Phase 2 Arena:** rhythmic **clockwise sweep/tick** sound every 3 seconds when the 4 zones rotate.

### Phase 2 Moveset (< 50% HP — 6 Combos Unlocked)
1. **Stop → Skip:** Normal Time Stop tell, then **teleports** the ball to your half the instant the boss hits it. *(Skip timing.)*
2. **Rewind → Skip:** Rewinds your deflection, then **teleports** the ball to your half on his hit. *(Skip timing.)*
3. **Double Rewind:** Rewinds your first deflection, then **re-rewinds** your second deflection.
4. **Double Time Stop:** Stops time for the first half of the boss's side → resumes → crosses the net → **stops time again** until the final quarter of your side → resumes.
5. **Rewind → Stop:** Rewinds your deflection, then **stops time** as he hits it back. *(Stop timing.)*
6. **Stop → Rewind:** Stops time until the net, then **rewinds** right as you're about to catch it. *(Rewind timing.)*

### Player's Unlocked Timekeeper Paddle (3-Move Kit)
- **Slot 1 (`Q` / `A`) — Time Stop:** Slows time from the player's perspective while **completely freezing the opponent boss**.
- **Slot 2 (`W` / `Z`) — Time Rewind:** Rewinds and redirects the ball to **genuinely catch the boss off guard**.
- **Slot 3 (`E` / `E`) — Time Skip:** Teleports the ball straight onto the boss's side for a late reaction.
