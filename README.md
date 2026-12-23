# RallyMonarch

A surreal 3D boss-rush roguelite ping pong game built in **Unity 6 (`6000.7.1f1`, URP)** with custom **Blender 5.3** models and a whole-frame *Blue Prince* / colored *Obra Dinn* architectural toon aesthetic.

## Controls
- **Mouse:** Aim & move your 3D paddle across the court
- **Left-Click:** Swing / **Perfect Smash** (time contact for hit-stop, bonus damage, and sharp corner shots)
- **Right-Click / `Q` / `Space`:** Activate your claimed Boss Paddle's ability when charged
- **`Esc` / `P`:** Pause & Audio Settings

## Gameplay Loop
- Both you and the boss have **HP bars** — every point scored deals damage scaled by rally count, ball type, and Perfect Smashes.
- Every time you damage a boss, their next serve **telegraphs and randomly switches** to a new ball from their pool (*Standard*, *Verdigris Curvy*, *Vermilion Heavy*, *Amber Boomerang*, *Glacial Frost*).
- You start Boss I with the **Ashwood Plain** paddle (no abilities) and claim each defeated boss's paddle for the next fight:
  1. **The Arbiter** *(Rising Mechanical Net)* → Loot **The Pendulum** (*Chrono-Snap*)
  2. **The Prism** *(Portal Side Rails + Mirage Decoys)* → Loot **The Prism** (*Mirage Split*)
  3. **Cinderforge** *(Erupting Magma Pillars)* → Loot **The Anvil** (*Molten Shatter + Burn DoT*)
  4. **The Void Monarch** *(Gravity Vortex + Tilting Court + Portals)* → Loot **The Eclipse** (*Blink-Smash*)

## Opening in Unity
Open this folder in **Unity Hub** with **Unity `6000.7.1f1`** (or newer Unity 6 URP) and load `Assets/Scenes/MainArena.unity`.

## Pushing to GitHub Later
```bash
git remote add origin https://github.com/<your-username>/RallyMonarch.git
git push -u origin main
```
