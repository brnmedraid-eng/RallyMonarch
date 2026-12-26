# RallyMonarch — Pre-Overhaul Bug Fixes & Refactor Checklist

Fix these core issues **before** implementing the new progression/loadout system and **Boss #1: The Timekeeper**.

## 1. Centralized Time Scale Ownership (Pause vs. Slow-Mo)
- **Files:** `Assets/Scripts/Core/GameManager.cs` (`TogglePause`), `Assets/Scripts/Effects/FeelManager.cs`
- **Problem:** `TogglePause()` hardcodes `Time.timeScale = 1f;` on unpause, overriding any active ability slow-mo / time stop while `IsChronoSnapActive` (or future Time Stop state) remains `true`.
- **Fix:** Make a single time-scale owner (`FeelManager` or a dedicated `TimeController`) responsible for `Time.timeScale`. Pausing saves/freezes at `0f`; unpausing restores the currently active time-scale state (normal, hit-stop, player Time Stop, boss Time Stop).

## 2. Separate Boss Charged Shots from Player Perfect Smashes
- **Files:** `Assets/Scripts/Gameplay/BossController.cs` (`CheckBossHit`), `Assets/Scripts/Gameplay/BallController.cs` (`ReturnShot`, `ComputeCurrentDamage`)
- **Problem:** Boss returns pass `chargedShot` into `ball.ReturnShot(..., isPerfect: chargedShot)`, overwriting `ball.LastHitWasPerfect`. `ComputeCurrentDamage()` then applies the `1.45x` Perfect Smash multiplier even if the last hit was a boss shot.
- **Fix:** Separate `LastHitWasPlayerPerfect` and `LastHitWasBossCharged` (or track `LastHitterIsPlayer` explicitly). Only player Perfect Smashes boost player damage.

## 3. Guard Instant Ability Returns Against Missed Balls & Cooldowns
- **Files:** `Assets/Scripts/Gameplay/PlayerPaddleController.cs` (`TryActivateAbility`, `ExecutePlayerReturn`)
- **Problem:** Instant abilities (like the old Eclipse Blink-Smash) call `ExecutePlayerReturn(isPerfect: true)` without checking if the ball is still in front of the paddle plane (`bPos.z >= paddlePlaneZ`) or respecting `hitCooldown`.
- **Fix:** Always validate `ball.IsInPlay`, `ball.HeadingToPlayer`, `bPos.z >= paddlePlaneZ - tolerance`, and `hitCooldown <= 0f` before executing an ability return.

## 4. Accurate Rally HUD Base Damage on Serve
- **Files:** `Assets/Scripts/Core/GameManager.cs` (`ServeNextBall`), `Assets/Scripts/UI/UIManager.cs`
- **Problem:** `ServeNextBall()` resets the HUD with raw `basePlayerDamage`, ignoring equipped paddle bonuses and ball damage multipliers until the first hit.
- **Fix:** Compute initial displayed damage using equipped paddle + active ball stats on serve.

## 5. Single Clean Reset Path for All Ability / Move States
- **Files:** `Assets/Scripts/Gameplay/PlayerPaddleController.cs` (`ResetForRound`)
- **Problem:** `ResetForRound()` clears frost and Chrono-Snap but leaves primed flags (`IsMirageSplitPrimed`, `IsMoltenPrimed`, `IsVoidSmashPrimed`) active across points.
- **Fix:** Ensure every move state (active, primed, cooldown, telegraph) is cleanly reset on point end, phase transition, and fight start.

## 6. Per-Boss Toggle for Per-Rally Speed Ramping
- **Files:** `Assets/Scripts/Gameplay/BallController.cs` (`ReturnShot`), `Assets/Scripts/Data/BossData.cs`
- **Problem:** `rallySpeedBonus` is always added on every hit.
- **Fix:** Add `bool enableRallySpeedRamp` on `BossData` so fights like **The Timekeeper** can lock base ball speed cleanly (keeping exact `0.5x`–`2.0x` zone/ball math).

## 7. Remove Scattered Hardcoded Balance Values
- **Files:** `Assets/Scripts/Core/GameManager.cs` (`BossBurnDotCoroutine`), `Assets/Scripts/Gameplay/BallController.cs`, `Assets/Scripts/Gameplay/PlayerPaddleController.cs`
- **Problem:** Values like burn damage (`4f`), damage caps, and hit radii are hardcoded inside coroutines/methods.
- **Fix:** Move tunables into `ScriptableObject` data assets (`BossData`, `BallTypeData`, `PaddleData`).

## 8. Fix Magma Ricochet Forward Velocity (If Kept Temporarily)
- **Files:** `Assets/Scripts/Gameplay/BallController.cs`
- **Problem:** Magma pillar ricochet modifies `vel.x` and `vel.y` but leaves `vel.z` untouched, causing balls to stall or drift sideways.
- **Fix:** Preserve/clamp minimum forward `|vel.z|` on any obstacle ricochet (or remove with the old Cinderforge boss when replaced).

## 9. Replace Old Random-Ball & Auto-Replace-Paddle Flow
- **Files:** `Assets/Scripts/Core/GameManager.cs` (`PickNextBall`, `ClaimRewardAndContinue`)
- **Problem:** Random ball swapping on boss damage and overwriting the player's previous paddle conflict with the new owned-ball + pre-fight loadout system.
- **Fix:** Replace with persistent unlocked **Balls** + **Paddles** collections and a **Pre-Fight Loadout Menu**.
