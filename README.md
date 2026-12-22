# Dodge & Counter — Cinematic Dodge/Counter RPG prototype (Unity 6, portrait 9:16)

**READ → REACT → DODGE → SURVIVE → COUNTERATTACK.**
Enemies attack in combos. Each attack is telegraphed by body language and must be dodged in the **correct direction** at the **correct time**. Survive the whole combo, then pick **Item / Attack / Skill** in a turn-based counterattack. Better dodging makes your counterattack stronger.

The game is fully playable with **zero imported art or audio**. Characters are code-built puppets with real joints, so wind-ups show shoulder turns, cocked fists, crouches and lunges. The forest background is generated pixel art, and every sound is synthesized at startup. Real sprites and sounds can replace the placeholders later without changing any gameplay code.

---

## 0. What was added on 2026-12-22

**Combat content**
- New attacks: **Switch Punch** (shows one fist, then swaps; only the glowing fist is real), **Leap Slam**, **Bell Ringer** (held overhead, dazes) and **Venom Jab** (poisons).
- Boss and elite phases (`EnemyData.phases`): Ash Raider at 40% HP, Veil Trickster at 45%, The Gravewarden at 60% and 25%. A phase clears the enemy's ailments, speeds it up and opens with its signature combo. Wind-ups never drop below 0.32 s.
- Statuses (`Core/StatusEffects.cs`): Poison (never lethal) and Daze (tighter dodge windows) on the player, Bleed and Weaken on the enemy.
- New skills **Rending Slash** and **Crippling Blow**; new item **Cleansing Herb**.

**Feel**
- Adaptive music in four synced layers (`MusicManager`), louder in later phases, ducking under big hits. **M** mutes it.
- Rebuilt punch sounds, rising pitch on flurries and streaks, camera punch-in and directional kick, sparks, speed lines, ground dust, hit-stop vibration, K.O. finish. Tune `zoomPunch` and `directionalKick` in CombatSettings.

**RPG / gamification layer: code skeleton only, no screens** (`Scripts/Meta`)

| Area | Code | State |
|---|---|---|
| Running quests, steps, GPS | `ActivityTracking.cs`, `ActivitySources.cs` | Simulator works on PC. `PhoneActivitySource` has never run on a phone |
| Class, level, stats, skills, items, shop | `CharacterSystem.cs` | Rules work |
| Daily / weekly / season quests, bonus chest, streak, narrative | `Gamification.cs` | Rules work |
| Leaderboard | `Leaderboard.cs` | This device only; needs a server |
| Save | `ProfileStore.cs` | JSON in `persistentDataPath`, with a backup |
| Combat link | `MetaGameController.cs` | Stats and equipped skills go in, EXP and coins come out |

- Turn it on with **GameBootstrap ▸ Enable Meta**. It is off by default, so the combat prototype runs alone.
- `GameProgress` is the single object the UI screens should read. `MetaGameController` lists which screen needs what.
- All classes, numbers, rewards and story lines in `DefaultMetaDefinitions.cs` are **placeholders**.
- Combat has an unlock level (`Character.CombatUnlocked`), but nothing blocks the fight yet: the camp screen must check it.
- Steps count only while the game is open. Background steps need Health Connect (Android) or HealthKit (iOS) as another `IActivitySource`.
- Raw GPS positions are never saved, only daily totals.

---

## 1. Project structure

```
DodgeCounterRPG/
├─ Assets/
│  ├─ Game/
│  │  ├─ Scripts/                     (assembly: DodgeCounter.Game)
│  │  │  ├─ Core/        Pure C#, no UnityEngine. Unit-testable outside Unity.
│  │  │  │   DodgeTypes.cs       DodgeDirection, DodgeResult, DodgeWindows, DodgeEvaluation
│  │  │  │   DodgeEvaluator.cs   direction + timing + buffer grading (the heart of the game)
│  │  │  │   ComboRunner.cs      per-attack timeline: lead-in → telegraph → impact → resolve → recovery
│  │  │  │   CombatFlow.cs       CombatPhase enum, transition rules, generic StateMachine<T>
│  │  │  │   CounterBonus.cs     how dodging converts into counterattack power
│  │  │  ├─ Data/        ScriptableObjects: AttackData, ComboData, EnemyData, SkillData, ItemData,
│  │  │  │               DifficultySettings, CombatSettings (energy, bonuses, impact profiles), GameContent,
│  │  │  │               DefaultContent (builds the full default content set in code)
│  │  │  ├─ Combat/      CombatManager (state machine orchestration), EnemyController, PlayerController
│  │  │  │               (+ PlayerDodgeController), HealthSystem/StaggerSystem, SkillSystem, InventorySystem,
│  │  │  │               DifficultyManager, EnemyAI (+ EnemyAttackController)
│  │  │  ├─ Input/       PlayerInputHandler (keyboard for both Unity input backends + touch → same events)
│  │  │  ├─ Presentation/ PuppetRig/PuppetAnimator/AnimationController, PoseLibrary, CharacterBuilder,
│  │  │  │               CombatEffectsManager, AudioManager, TelegraphIndicator, CameraFitter, ProceduralSprites
│  │  │  ├─ UI/          CombatUIManager, UIKit (bars, press buttons, safe area), DebugOverlay
│  │  │  └─ Bootstrap/   GameBootstrap (builds the whole scene at runtime)
│  │  ├─ Editor/        Tools ▸ Dodge Counter menu (data assets, scene, player settings)
│  │  └─ Tests/EditMode/ NUnit tests (Unity Test Runner)
│  └─ Scenes/          (Combat.unity is created by the editor menu)
├─ Packages/manifest.json   Input System 1.20.1, uGUI 2.6.0, Test Framework 1.8.0
├─ ProjectSettings/        Unity 6000.6.10f1
└─ Tools/LogicTests/        Console test harness for Core (no Unity needed)
```

Architecture rules:
- **Input, combat logic, animation and UI are separate.** The combat rules live in `Core` and never reference Unity. `CombatManager` wires them to the rest. The UI only raises events.
- **Gameplay timing never comes from animations.** Every attack has an explicit `impactTime`. The enemy pose is *sampled from combat time* each frame (`EnemyController.SampleAttack`), so the strike lands exactly on the impact timestamp. Player hits fire at `SkillData.hitTimes`. If you swap the puppets for sprite animations, gameplay stays the same.
- **Data lives in ScriptableObjects.** That covers attacks, combos, enemies, skills, items, difficulties and feel settings.

---

## 2. Opening the project in Unity

The project is set up for **Unity 6000.6.10f1**. It has already been compiled and set up with that version, and every test passes.

1. Unity Hub ▸ **Add ▸ Add project from disk** ▸ select the `DodgeCounterRPG` folder, then open it with 6000.6.10f1.
2. If it asks **"enable the new Input System backends?"**, answer **Yes** (the editor restarts). Answering No also works: the code supports both the new Input System and the legacy Input Manager.
3. Setup has **already been run**: data assets are in `Assets/Game/Data/` and the scene is `Assets/Scenes/Combat.unity`. To regenerate the defaults, run **Tools ▸ Dodge Counter ▸ Run All Setup Steps**. It:
   - writes every default attack, combo, enemy, skill, item and difficulty as editable assets in `Assets/Game/Data/`,
   - sets portrait player settings (540×960 window on PC, portrait-only on iOS),
   - creates and saves `Assets/Scenes/Combat.unity` and adds it to Build Settings.

You can skip step 4 and press **Play in any scene**. A `GameBootstrap` is created automatically and uses the built-in default content.

## 3. Running on Windows

- **In the editor:** open `Assets/Scenes/Combat.unity`, set the Game view aspect to a portrait size (e.g. add **1080×1920** or **9:16**), and press Play. Wider aspects get pillarboxed, so the layout always stays 9:16.
- **Standalone build:** File ▸ Build Profiles ▸ Windows ▸ make sure `Combat.unity` is in the scene list ▸ **Build And Run**. The window opens at 540×960 and is resizable.

## 4. Controls (PC)

| Phase | Keys | Action |
|---|---|---|
| Enemy turn | **A** / ← | Dodge Left |
| | **D** / → | Dodge Right |
| | **S** / ↓ | Backstep |
| Your turn | ← → (↑ ↓ in sub-menus), mouse | Move selection |
| | **Enter / Space** or click | Confirm |
| | **1 2 3** (up to **6** in sub-menus) | Item / Attack / Skill, then pick an entry |
| | **Esc / Backspace** | Back |
| Any | **M** music on/off · **F1** debug panel · **F2** cycle difficulty · **F3** test single attack · **F4** god mode · **F5** indicator mode · **R** title screen | |

On touch devices, the three large bottom buttons are the dodge controls. They fire on **touch-down**, so there is no release delay, and they call the same code path as the keyboard.

**How to read attacks** (this is also shown on the title screen):
| Tell | Attack | Correct response |
|---|---|---|
| Right shoulder turns, right fist (screen-left) cocks up, weight shifts left | Right Punch / Quick Jab / Heavy Punch (red glow) | **Dodge Right** (away), or **Left** to parry |
| Left fist (screen-right) cocks, body turns the other way | Left Punch / Quick Jab | **Dodge Left** (away), or **Right** to parry |
| Left fist (screen-right) cocked and **held, trembling** | Delayed Punch | **Dodge Left on the release**, or **Right** to parry |
| Both arms raised high | Heavy Overhead | **Backstep** |
| Body drops low, leg slides out | Low Sweep | **Backstep** |
| Both arms spread wide, leaning in | Grab | **Backstep** |
| Shows one fist, then **swaps**; the real one glows orange | Switch Punch | Follow the **glowing** fist |
| Jumps high with both fists raised | Leap Slam | **Backstep** on the drop |
| Both arms raised and **held, trembling** | Bell Ringer | **Backstep on the release** |
| Right fist (screen-left) glows green | Venom Jab | **Dodge Right**, or **Left** to parry |
| Leans **back**, tilts head, off-hand beckons | Feint | **Don't dodge** (dodging = "Baited") |

## 5. The dodge rules

Every dodge needs the right **direction** AND the right **timing** (`DodgeEvaluator.cs`):

| Result | Condition | Effect |
|---|---|---|
| **Perfect** | correct direction, press within ±Perfect window of impact | no damage, slow-mo, cyan flash, afterimage, chime, +18 EP, +stagger on enemy, counter damage bonus |
| **Normal** | correct direction, within ±Normal window | no damage, +8 EP |
| **Failed** | wrong direction (even with perfect timing) / too early / too late / no input | damage, hit-stop, shake, knockback, damage number |
| Feint read / Baited | no press during a feint / any press during a feint | +EP / small punish |
| **Parry** | punch only: press **toward** the fist within ±Parry window (Easy 120 / Normal 90 / Hard 60 ms); never from the buffer | no damage, metallic clang, sparks, enemy reels back, **+25 EP** |
| Parry missed | pressed toward the fist but outside the Parry window | **full hit**, same as a failed dodge |

Overhead, Low Sweep and Grab cannot be parried: only Backstep works. Pressing anything during a feint is still Baited.

- **One press per attack.** The first press commits you, and mashing is ignored. A too-early dodge visibly whiffs and you return to centre before the hit lands.
- **Input buffer.** A press up to *buffer* ms **before** the Normal window opens is held and executed when the window opens. It is always graded Normal (never Perfect) and never changes your direction.
- A committed attack resolves at the impact timestamp. With no press, it resolves at the end of the late window, so a late dodge can still count.

**Counter bonus** (`CounterBonus.cs`, tuned in CombatSettings): +10% damage per Perfect, +10% more for 2+ Perfects, +15% and +15 EP for a flawless combo (max ×2). Perfect-dodging the **final** attack grants **Counter Chance**: Attack becomes a ×1.5 *Riposte* and **Counter Blow** deals ×2.5.

**Skills:** Rending Slash (30 EP, bleed), Crippling Blow (25 EP, weaken), Heavy Strike (30 EP, big hit), Quick Combo (25 EP, 4 hits), Counter Blow (20 EP, empowered by Counter Chance), Breaker (35 EP, huge stagger). If you **Break** an enemy (fill its stagger bar), it loses its next turn and takes ×1.5 damage. **Items:** Healing Potion ×2, Energy Potion ×2, Cleansing Herb ×2. Using an item ends your turn.

**Encounter progression:** Hollow Brawler (normal) → Ash Raider (elite, fast jabs and sweeps) → Veil Trickster (elite, feints, delays and grabs) → **The Gravewarden** (boss, 4–7 attack combos mixing everything). You recover 50% HP between fights.

## 6. Adjusting dodge timing and difficulty

- **Live, while playing:** press **F1**. The sliders change the Perfect window, Normal window, input buffer, telegraph multiplier and attack speed immediately. Changes affect the current session only. The panel also shows the current phase, attack, required direction, impact timestamp, your press timestamp and offset in ms, the result category (*Perfect / Normal / Incorrect Direction / Early / Late / No Input / Baited*), a history list, and a timing bar.
- **Test one attack:** press **F3** to cycle through attacks. Each enemy turn then becomes that attack ×3. **F4** god mode makes practice easier.
- **Permanently:** run *Create Default Data Assets* once, then edit:
  - `Data/Difficulty/Difficulty_Easy|Normal|Hard`: Perfect/Normal window (ms), input buffer (ms), telegraph multiplier, attack speed, combo length bonus, enemy damage/HP multipliers, player HP.
  - `Data/Attacks/Attack_*`: telegraph duration, **impact time** (more than the telegraph means a held, delayed wind-up), recovery, damage, heavy flag, per-attack window scale, required direction.
  - `Data/Combos/*` (attack order, weight, HP gate, minimum difficulty) and `Data/Enemies/*` (HP, stagger, combo list, min/max combo length, colours).
  - `Data/CombatSettings`: energy gains, counter bonuses, slow-mo, camera shake (global multiplier and max offset), and impact profiles (hit-stop, shake, flash, particles, knockback) for *normal / heavy / skill / perfect dodge / enemy critical / player hit*.

Defaults (Perfect / Normal / Parry, buffer): **Easy** ±160 / ±420 / ±120 ms, 140 ms buffer · **Normal** ±120 / ±300 / ±90 ms, 100 ms buffer · **Hard** ±80 / ±210 / ±60 ms, 70 ms buffer, with shorter wind-ups and +1 combo length. Each attack's direction and parry side are the `requiredDodge` / `parryDirection` fields on its `Attack_*` asset; parry energy is `parryEnergy` in CombatSettings.

**Attack indicators** (title screen or F5): *Off* means read the body language only. *Subtle* (default) shows a faint arrow late in the wind-up. *Strong* (accessibility) shows a big arrow and label plus a closing ring that meets the player exactly at impact.

## 7. Tests

- **Without Unity:** `powershell -File Tools/LogicTests/run-tests.ps1` compiles `Core/` with the .NET Framework compiler that ships with Windows and runs 60 checks. These include the eight required cases (perfect, normal, wrong direction, early, late, no input, combo → counterattack, counterattack → next enemy turn), plus buffering, feints, mashing and resolve timing. **All 60 pass.**
- **In Unity:** Window ▸ General ▸ Test Runner.
  - **EditMode** (35 tests): dodge rules, content fairness, statuses, phases, music, and the RPG layer (quests, streak, levels, GPS filter, saves).
  - **PlayMode** (`CombatLoopSmokeTest`, 2 tests): one fights the boss through every phase with statuses and rewards; the other boots the real game and plays a full combo with an automatic perfect dodger. It checks for zero damage, the counter bonus, Riposte, damage on the enemy, a return to the enemy turn, and an undodged combo dealing damage. Set the env var `DC_SCREENSHOT_DIR` to save screenshots.
- From the command line, Unity is closed:
  ```
  Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode -testResults results.xml
  ```
  Use `-testPlatform PlayMode` to run the smoke test instead.
- Latest run on 6000.6.10f1: **EditMode 35/35, PlayMode 2/2**, no compile warnings.

## 8. Known limitations

- Placeholder art: puppets made from shapes, not finished sprites. The poses are readable but simple.
- Input timestamps are sampled per frame (~16 ms at 60 fps). That is fine for ±120 ms windows. For tighter windows, use Input System event timestamps.
- The late part of the Normal window (+300 ms) means a no-input hit resolves slightly after the visual contact pose.
- No settings menu or pause menu. The combat prototype is a single run of four encounters.
- iOS: touch controls, safe area and portrait settings are in place, but no iOS build has been made or profiled on a device.

## 9. Next steps

1. Play-test the timing by hand on Normal using the F1 timing bar, and tune windows and telegraphs to taste.
2. Replace puppets with real sprite animation. Implement a sprite/Animator `AnimationController` that receives the same telegraph/impact timestamps.
3. Replace synthesized audio with authored clips (`AttackData.impactSfx/telegraphSfx`, `SkillData.sfx`, `AudioManager.Override`, `MusicManager.SetLayerClip`).
4. Build the RPG screens (character creation, camp, quests, leaderboard, shop, hero) on top of `GameProgress`.
5. Test step counting and GPS on a real phone, then decide on Health Connect / HealthKit and a leaderboard server.
6. iOS: build with Xcode, test the safe area on notched devices, tune touch-button size, consider haptics on Perfect Dodge, and profile on an older device.
