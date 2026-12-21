# OFFGRID AR - Testing Documentation

Two kinds of testing exist: **automated offline checks** (run now) and **manual / device testing** (must be run in Unity and on real phones; see checklists below). Results are tracked in [../DEVELOPMENT_STATUS.md](../DEVELOPMENT_STATUS.md).

---

## 1. Automated offline checks

```bash
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="$HOME/.dotnet"
# Core rules (economy, XP, marketplace, cases, save codec, rewards, achievements, daily, combat math, missions, zone)
dotnet run --project Tools/CoreTests/CoreTests.csproj -c Release
# Compile all Core + Game + Editor scripts against API stubs
dotnet build Tools/CompileCheck/CompileCheck.csproj -c Release
```

Last results (2026-12-21):
* Core tests: **1469 checks passed, 0 failed**, exit code 0.
* Stub compile: **exit code 0, 0 errors**.

The core tests cover:
* Starting profile (200 coins, starter pistol, starter equipment counts).
* Coin rewards: match complete 50, win +75, bot elimination 5, mission 100, wave 20, daily challenge 150.
* Anti-farm caps and no negative balances; duplicate match claims rejected; insufficient funds rejected; duplicate purchases rejected.
* Level milestones (L1 pistol, L3 M4-style, L5 shotgun, L7 Advanced Case, L10 sniper, L15 heavy, L20 Elite Case) and level-up reward idempotency.
* Marketplace purchases (weapons permanent, equipment restock cap, loadout editing, level locks).
* Case odds sum to 100% (Standard 10/35/35/15/5), one outcome per open, no case without stock, duplicate weapon -> coin compensation, history.
* Save serialization/deserialization roundtrip, invalid data clamping, backup recovery.
* Achievements, daily challenge progress/claim, mission tracker, combat math, zone capture, multiplayer score/zone verification helpers, full gameplay roundtrip.
* Zombie Horde (`zombie_horde`): 4 zombie enemy defs, mode rules (co-op, endless, no timer, 4-player room cap), level composition for levels 1-40 (only zombies, level size, unlocks at levels 2/3/5), endless health/damage growth with no cap, speed limit, difficulty multipliers, rewards and duplicate-claim protection.

---

## 2. Manual test in Unity (Editor, simulated mode)

Run **OFFGRID AR > Run Project Setup** first. Press **Play** in `Assets/Scenes/Main.unity` (or any scene).

### 2.1 Main menu
- [ ] All eight buttons are visible: PLAY SOLO, MULTIPLAYER, ARMORY, MARKETPLACE, INVENTORY, CASES, PLAYER PROFILE, SETTINGS.
- [ ] Each button opens its screen; BACK returns to the main menu.
- [ ] Level, XP bar, coins and next unlock text match the save; daily challenge card shows progress; CLAIM works when complete (button state changes, coins +150, XP +300, toast).
- [ ] Coins display updates after every purchase/reward/claim.

### 2.2 Safety briefing and solo flow
- [ ] PLAY SOLO -> choose Training -> DEPLOY shows the safety briefing on first run (8 rules, accept toggle required).
- [ ] Decline returns to solo setup; accepting is remembered in the save.
- [ ] Placement screen shows instructions and status; PLACE HERE / PLACE AT CENTER places the field; CANCEL returns.
- [ ] Countdown plays; HUD shows health, score, objective, weapon/ammo, equipment slots, FIRE, RELOAD, SWAP, pause.
- [ ] Each of the 5 solo modes ends properly: Training (90 s), Survival (death -> results), Elimination (5 waves or death), Missions (objective or time-out), Drone Survival (death).
- [ ] Results show reward breakdown, totals, case earned (if any), level-ups/achievements, RESTART and MAIN MENU.
- [ ] RESTART starts the same setup again; MAIN MENU returns; rewards are applied once per match (RESTART creates a new match).
- [ ] Pause: RESUME, RESTART MATCH, LEAVE MATCH TO MENU; time is paused while the overlay is open.

### 2.3 Weapons and equipment
- [ ] FIRE uses ammo, tracers and muzzle flash appear, hits give hit markers and hit sounds, kills give kill sound/marker.
- [ ] Aim at a drone: a small label under the crosshair shows the drone's name; move the aim away and the label hides.
- [ ] RELOAD refills magazine from reserve; SWAP switches primary/secondary; ammo panel updates.
- [ ] Equipment slots 1-4 (HUD buttons or keys 1-4): frag, EMP, smoke, shield, mine, heal each consume one charge, start a cooldown, show their effect and play sound; count reaches 0 and the slot shows empty/disabled.
- [ ] With zero charges, the HUD button is disabled and a toast explains why.

### 2.4 Marketplace, Armory, Inventory
- [ ] MARKETPLACE tabs: ALL, PISTOLS, ASSAULT, SHOTGUNS, SNIPERS, HEAVY, EQUIPMENT; pagination works.
- [ ] Locked weapons (level too low) show LOCKED and cannot be bought; unaffordable weapons show NOT ENOUGH COINS and a toast explains how many coins are missing.
- [ ] Buying a weapon: confirmation dialog -> balance decreases, card becomes OWNED, purchase flash, balance never negative.
- [ ] EQUIP PRIMARY / EQUIP SECONDARY updates ARMORY and the HUD loadout.
- [ ] EQUIPMENT tab: RESTOCK shows storage cap; buying adds 1 charge; insufficient funds message works.
- [ ] INVENTORY: slot buttons 1-4 assign/clear equipment; orange slot means assigned but no charges; RESTOCK asks for confirmation.
- [ ] ARMORY: owned weapons paginate, stats panel matches selected card, SET PRIMARY / SET SECONDARY works.

### 2.5 Cases
- [ ] CASES: three case cards show owned counts; OPEN CASE disabled at 0.
- [ ] VIEW ODDS shows the probability table with percentages, bars and descriptions; Standard reads 10% Nothing, 35% XP, 35% Coins, 15% Weapon, 5% Rare Weapon and totals 100%.
- [ ] Opening plays the opening phase, then a single reveal card with reward text; CONTINUE returns and history shows the entry.
- [ ] Case count decreases by 1; coins/XP/weapon applied once; duplicate weapon shows DUPLICATE CONVERTED and coin compensation.
- [ ] Cases cannot be bought with real money anywhere.

### 2.6 Profile and Settings
- [ ] PROFILE shows username, level, XP bar, coins, stats grid (matches, wins, losses, win rate, eliminations, deaths, K/D, best wave, missions, cases, multiplayer matches, score, play time, weapons owned).
- [ ] Rename accepts letters/numbers, rejects empty, updates the top bars.
- [ ] Tabs: ACHIEVEMENTS (progress bars, rewards, pagination), MATCH HISTORY (entries with rewards/no rewards, pagination), WEAPONS (owned list and equipped tags).
- [ ] SETTINGS: sliders update values immediately; volumes change audio live; haptics and FPS toggle; GRAPHICS cycles Performance/Balanced/Quality; boundary presets highlight and CUSTOM uses the width/depth sliders (2-10 m); REPLAY SAFETY BRIEFING resets the briefing; RESET ALL PROGRESS requires confirmation and starts a fresh profile (200 coins, level 1, starter gear, tutorial not accepted).
- [ ] SAVE & APPLY saves; restarting Play Mode keeps all progress and settings.

### 2.7 Save recovery (Editor)
1. Play once so `offgrid_save.json` exists. Location: `Application.persistentDataPath` (printed in logs or find it per platform: Windows `%USERPROFILE%\AppData\LocalLow\Offgrid Studio\OFFGRID AR\`, macOS `~/Library/Application Support/Offgrid Studio/OFFGRID AR/`).
2. Make a change (buy something, play a match) so a backup file exists (`offgrid_save.backup.json`).
3. Close Play Mode. Corrupt `offgrid_save.json` (replace content with `{broken`). Start Play Mode.
4. Expected: the game loads from the backup, keeps `offgrid_save.corrupt.json` for diagnostics, and progress from the backup is present. With both files corrupt, a new profile starts without crashing.
5. Delete both files -> new profile with 200 coins, pistol only, tutorial required again.

---

## 3. Android device test (after building the APK)

Build: **OFFGRID AR > Build Android APK (ARM64)**. Install with `adb install -r Builds/Android/OFFGRID_AR.apk`.

- [ ] App starts, no crash, requests Camera permission with a clear reason.
- [ ] AR session starts (if Google Play Services for AR is missing, the in-game message says so).
- [ ] Move the phone slowly over the floor: horizontal plane grid appears (blue).
- [ ] Placement: aim at the floor, PLACE HERE puts the field on the floor; boundary outline is visible around you.
- [ ] Stand inside the 3 x 3 m boundary: approach the edge -> orange/red warning appears; step back -> warning clears.
- [ ] Block the camera (tracking loss), cover the camera in low light, or shake the phone -> warning text appears; recovery works when tracking returns.
- [ ] Try to place in a very small space -> "area too small" style warning; cancel and move to a larger space.
- [ ] Solo Survival: drones spawn, move, attack, can be shot; player health drops, respawn/downed flow works; results screen appears after death.
- [ ] Swap weapons, reload, use each equipment item; verify sound, vibration (if enabled), and on-screen effects.
- [ ] Check frame rate feel and phone temperature over a 5-minute match; note device model and any lag in the test log.
- [ ] Rotate the phone / check notch safe areas: UI stays inside the safe area.
- [ ] Pause, background the app and return, receive a notification/call: the game should not crash.

---

## 4. iOS device test (after Xcode build)

See [iOS_BUILD_AND_SIGNING.md](iOS_BUILD_AND_SIGNING.md).

- [ ] App starts on a physical iPhone (ARKit does not work in the Simulator).
- [ ] Camera permission prompt shows the OFFGRID AR reason text.
- [ ] Same AR placement, boundary warnings, tracking recovery, low light and solo combat checks as Android.
- [ ] Local network permission prompt appears the first time Multiplayer is used; allow it.

---

## 5. Shared AR marker and alignment test (2 devices, ideally 1 Android + 1 iPhone)

1. Print the marker at 100% scale; measure the black square: 20 x 20 cm.
2. Put the sheet flat on the floor in the middle of the room. Place the phones 2-4 m from each other.
3. Host creates a room (5 x 5 m or 8 x 8 m). Client joins.
4. Both players press **ALIGN BATTLEFIELD**:
   - [ ] Point the camera at the marker at 1-2 m: status changes to MARKER DETECTED with a quality percentage.
   - [ ] Press **ALIGN WITH MARKER**: field appears on the floor, status becomes ALIGNMENT CONFIRMED, lobby shows ALIGNED n% for that player.
   - [ ] Compare both phones: the field outline and center should cover the same physical area (differences of a few centimeters are expected; note them).
   - [ ] Fallback: **PLACE IN FRONT OF ME** also confirms alignment.
5. Start the match: both players should see each other as remote players at the same physical location relative to the marker.
6. If a hotspot blocks discovery, type the host IP shown in the host lobby into **JOIN BY IP ADDRESS**.

---

## 6. Local multiplayer test ladder

Do not mark 8-player support as complete until step 3 passes on eight physical devices.

### Ladder
1. **2 players** (host + 1 client), hotspot and Wi-Fi router.
2. **4 players** (host + 3 clients).
3. **8 players** (host + 7 clients), mixed iPhone and Android.

### Checklist per step
- [ ] Host creates a room for each mode (TDM, FFA, Capture the Zone, Zombie Survival, Zombie Horde, Co-op Mission) with 5 x 5 and 8 x 8 fields.
- [ ] Discovery: clients see the room in NEARBY ROOMS and can join; STOP SEARCH stops listing.
- [ ] Manual join: IP address and `ip:port` work; room code works for a discovered room; wrong address shows a clear error or timeout.
- [ ] RECONNECT joins the last address again after leaving/failing.
- [ ] Lobby shows all players, names, HOST tag, team, READY and ALIGNED states; SWITCH TEAM moves players between ALPHA/BRAVO; non-team modes hide it.
- [ ] START MATCH is refused with a readable reason when someone is not ready/aligned or a team is empty (host sees a toast).
- [ ] Countdown, then HUD with match objective text and timer; all players enter the match together.
- [ ] Player movement/rotation of others looks smooth; shooting shows tracers on all devices; hits/kills update scores on all devices; kill feed toasts appear.
- [ ] Target label: aim at a hostile player (TDM/Capture the Zone enemy, or any other player in Free For All) and a small label under the crosshair shows that player's name; aim at a teammate or empty space and the label hides; with two players close together the label matches the player named in `HIT <name>`.
- [ ] Equipment (frag, EMP, smoke, shield, mine, heal) effects appear on every device.
- [ ] Co-op modes: enemies appear and move on all devices; enemy deaths match the host; waves advance; results match.
- [ ] Co-op target label (Zombie Survival, Zombie Horde and Co-op Mission): aim at an enemy drone or zombie and the small label under the crosshair shows its name (for example `SCOUT DRONE` or `ZOMBIE WALKER`); aim at empty space or move the aim away and the label hides. Check this on the host and on a client device; when the enemy is hit, the label matches the enemy that explodes.
- [ ] Zombie Horde room: select ZOMBIE HORDE on the host screen. The lobby shows `PLAYERS x / 4`. A 5th phone is refused with "The room is full (4 players)." Other modes still show `/ 8`.
- [ ] Zombie Horde levels: HUD shows `ZOMBIE HORDE | LEVEL 1 | Zombies left k | Alive a/b` with no timer. Walkers walk to players and hit them in melee. Clearing the level shows `LEVEL 1 CLEARED`, then `LEVEL 2`. Check this on the host and on a client phone.
- [ ] Zombie Horde unlocks: level 2 has runners (fast melee), level 3 has spitters (they stop at range and shoot green projectiles), level 5 has brutes (large, slow, high health).
- [ ] Zombie Horde growth: each next level has more zombies and each zombie takes more hits and deals more damage than the level before. Record the wave list and health values at level 5 and level 10 to confirm.
- [ ] Zombie Horde downed players: a downed player cannot shoot and returns with full health when a level is cleared. When all 4 players are down, the match ends. Results show rewards with no victory bonus and the best level is saved in the profile.
- [ ] PvP modes: respawn after death works; match ends at the target score or when the round timer ends; results screen shows rewards on every player; rewards differ correctly for winners/losers and are claimed once.
- [ ] Disconnect handling: turn off Wi-Fi on one client -> other players continue; the host removes the player; host leaving ends the session and clients show the failed/offline state without crashing.
- [ ] After the match, MAIN MENU leaves the room; a new room can be hosted without restarting the app.
- [ ] Voice/microphone is never requested; no camera feed is sent over the network.

### Notes to record
For each ladder step write down: date, devices and OS versions, router/hotspot model, mode, player count, ping/lag feel, errors seen, and whether it passed. Update `DEVELOPMENT_STATUS.md` with real results.

---

## 7. Economy and anti-exploit checks (on device or Editor)
- [ ] Finish a short match faster than 20 seconds: rewards are marked ineligible with a reason.
- [ ] Training gives no coins and no case; XP is capped.
- [ ] Replaying the same results screen does not pay twice (match IDs are idempotent).
- [ ] Case opens: count drops by exactly one, exactly one outcome is granted, odds shown match the table.
- [ ] Reset All Progress returns to 200 coins, level 1, starter pistol, starter equipment, empty history, tutorial accepted = false.
- [ ] Set the device clock forward one day: a new daily challenge appears (one claim per date key).
