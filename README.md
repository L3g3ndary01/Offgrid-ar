# OFFGRID AR

OFFGRID AR is an original, offline augmented reality laser-tag and virtual combat game for iPhone and Android, built in Unity (C#) with AR Foundation, ARCore, ARKit, Netcode for GameObjects and Unity Transport.

The virtual battlefield is placed on the real floor of your room. Fight AI drones and zombies alone in six solo modes, or play with up to eight phones on a local Wi-Fi router or phone hotspot without internet. Earn OFFGRID COINS and XP, unlock 14 fictional weapons, restock six equipment items, open reward cases and build a permanent local profile.

All weapons, drones, sounds, visual effects and combat are fictional and virtual. No real projectiles, no real explosives, no online account, no cloud server, no real-money purchases.

---

## 1. Current status (read this first)

| Area | Status |
| --- | --- |
| Core game logic (economy, XP, marketplace, cases, save codec, combat math, missions, zone capture) | Written in pure C# and covered by automated tests: **1583 checks pass, 0 fail** |
| Unity game code (AR, combat, AI, equipment, solo modes, UI, local multiplayer, editor tools) | Written and **compile-checked against API stubs** (`Tools/CompileCheck`), exit code 0 |
| Unity Editor compile and Play Mode run | **Not verified yet** - Unity cannot be installed in the build environment used to write the code |
| Android APK / AAB build | **Not built yet** - use the Unity menu command below on a machine with Unity 6000.3 + Android Build Support |
| iOS Xcode project / IPA | **Not built yet** - requires Unity on macOS with iOS Build Support and Xcode signing |
| On-device AR tracking and marker scanning | **Not tested on physical devices yet** |
| 8-player local multiplayer | Implemented in code (1 host + 7 clients). **Not declared complete** until it is tested on eight physical devices (2 first, then 4, then 8) |

Nothing in this repository is presented as device-tested when it has not been tested. See [DEVELOPMENT_STATUS.md](DEVELOPMENT_STATUS.md).

---

## 2. What is in the game

### Solo modes (fully offline)
* **Survival** - endless waves, difficulty rises with each wave.
* **Elimination** - clear five waves of drones.
* **Training** - 90-second practice with passive targets; small capped XP, no coins, no case (anti-farm).
* **Missions** - five missions with objectives and optional time limits (eliminate drones, heavy drones, elite drones, survive waves, reach a score).
* **Zombie / Drone Survival** - fast rusher drones swarm the player; survive as long as possible.
* **Zombie Horde** - endless levels of zombies for one player: Walkers, Runners, Spitters and Brutes. Each level adds more zombies, and zombie health and damage rise with no cap. There is no final level and no time limit. Rewards and best level are saved.

### Enemies (ScriptableObject-driven statistics)
Scout drone (fast rusher), Combat drone (ranged strafing), Heavy drone (slow, high health, heavy shots), Elite drone (fast, high damage, burst fire). Zombies (solo and co-op Zombie Horde): Walker (slow melee), Runner (fast melee), Spitter (ranged acid), Brute (tough melee).

### Weapons (14 fictional weapons, original procedural 3D models)
* Assault rifles: Vanguard AR-4 (M4-style), Volk AK-7 (AK-style), Scar XR, Plasma Lance
* Pistols: Tactical P-9 (starter, free), Desert Hawk, Ion Pistol
* Shotguns: Breacher 12, Pulse Scatter
* Snipers: Apex S-7, Rail Sniper X
* Heavy: Cyclone Minigun, Nova Cannon, Elite Energy Heavy

Each weapon has damage, fire rate, pellets, range with falloff, magazine, reserve ammo, reload time, spread, recoil, audio, muzzle flash, tracer, hit feedback and an unlock level and price. Reload, ammo and weapon swap are in the game. No unlicensed commercial assets are used: models are generated from code in `Assets/Scripts/Game/Art/ProceduralModels.cs`, sounds are synthesized in `ProceduralAudio.cs`, textures and UI sprites are generated in `ProceduralTextures.cs`.

### Equipment (6 items, 4 HUD slots, cooldowns, inventory counts, multiplayer sync)
Frag grenade, EMP grenade, Smoke grenade, Deployable energy shield, Proximity mine, Healing device. All are virtual game objects with no physical effect. Equipment charges are consumed when used in a match and are restocked with coins.

### OFFGRID COINS and XP
Configurable in `EconomyConfig` (defaults):
* Complete a match: 50 coins | Win: +75 coins | Bot elimination: 5 coins | Mission complete: 100 coins | Enemy wave survived: 20 coins | Daily challenge: 150 coins.
* XP from the same events, separate level curve. Level milestones: L1 Tactical P-9 (free), L3 M4-style rifle, L5 shotgun, L7 Advanced Case, L10 sniper, L15 heavy weapon, L20 Elite Case.
* Anti-farm rules: per-match caps (50 paid eliminations, 30 paid waves, 1200 coins, 3000 XP), minimum match time of 20 seconds for rewards, training pays only small capped XP. Idempotent match IDs prevent duplicate claims. No negative balances are possible.

### Marketplace and loadout
Buy permanent weapons with coins, or restock equipment. Owned status, locked (level) status, stats, price, purchase confirmation, insufficient-balance message, purchase success flash. Duplicate weapon purchases are rejected. Every gameplay weapon can be earned by playing; cases also drop weapons. No pay-to-win and no real-money purchases.

### Reward cases
Standard (10% nothing, 35% XP, 35% coins, 15% weapon unlock, 5% rare weapon unlock), Advanced and Elite cases with their own configurable odds. Exact probabilities are always shown before opening. One case gives exactly one outcome. A weapon that is already owned is converted into coin compensation automatically. Cases come from matches, missions, level milestones, achievements and challenges - never from real money. History is kept locally.

### Player profile, inventory, achievements, daily challenge
Username (editable), level, XP bar, coins, matches, wins, losses, win rate, eliminations, deaths, K/D, best survival wave, missions, cases opened, play time, owned weapons, match history, achievements (with coin/case rewards), 15 achievements, daily challenge with claim button, equipment inventory with slot assignment (1-4), loadout (primary + secondary weapon).

### AR play area
* AR camera, horizontal plane detection, plane visualization, floor raycasts, battlefield placement and boundary visualization.
* Preset sizes: Solo 3 x 3 m, small multiplayer 5 x 5 m, large multiplayer 8 x 8 m, plus custom 2-10 m per side in Settings.
* Tracking recovery messages, low light warning, area too small warning, approach-boundary warning, unsuitable environment warning.
* Simulation mode on desktop/editor: a virtual floor and first-person controls let you play every mode without a phone.
* AR plane detection does **not** detect all obstacles, furniture edges, people or pets. Use it only in a clear, safe space.

### Safety
A safety briefing is shown before the first match. It tells players: do not run, do not walk backwards while looking at the phone, keep at least 1 m of clear space around the boundary, keep other people and pets out of the play area, stop if tracking is lost or the area is unsuitable, and use a spotter for groups. It can be replayed or reset from Settings.

### Local multiplayer (no internet)
* 1 host + up to 7 clients (8 players). Cross-platform by design: iPhone, Android, and iPhone <-> Android.
* Connection: phone hotspot or local Wi-Fi router without internet.
* Modes: Team Deathmatch (4 v 4, first to 30), Free For All (up to 8, first to 20), Capture the Zone (two teams, first to 150), Co-op Zombie Survival (up to 8, 10 waves), Co-op Zombie Horde (up to 4, endless levels), Co-op Mission (up to 8, team score 3000).
* **Zombie Horde (co-op, up to 4 players = 1 host + 3 clients):** endless levels of zombies (walkers, runners, spitters, brutes). Each level is harder than the last: more zombies, more health and more damage with no cap (speed grows to a playable limit). Downed players return when a level is cleared. No time limit. The run ends when all players are down; rewards pay for eliminations and levels cleared within the normal anti-farm caps. The room refuses a 5th player.
* Host match, find nearby rooms (UDP broadcast discovery), join from the list, join by IP or room code, reconnect to the last address, 8-player lobby with names, teams, ready state, host match start, disconnect handling.
* **Return to lobby / rematch:** after a match, RETURN TO LOBBY on the results screen moves the whole room back to the lobby. Players stay connected and keep their READY state and battlefield alignment, so the host can press START MATCH again with no new host, join or alignment. Each rematch is a new match with its own rewards.
* **Mid-match rejoin:** if a phone loses its connection during a match, the host keeps its slot for 45 seconds. Press RECONNECT on the multiplayer screen to return to the same match with the same name, score and position. The match keeps running and the battlefield stays aligned.
* Host-authoritative simulation: the host resolves shots, damage, eliminations, grenades, enemies, objectives and scores; clients send input and render snapshots. Camera feeds are never transmitted.
* **Precise PvP targeting:** each player body is a vertical capsule and the host picks the player nearest to the aim line. Shots lock on the player under the crosshair (0.72 m aim-assist band), so when two players stand close together the right one takes the damage and all pellets of a shot hit that same player. Hit feedback shows the damaged player's name. A small label under the crosshair shows the name of the hostile player (or the drone / zombie in solo and co-op modes) that the next shot will hit. See [Docs/MULTIPLAYER.md](Docs/MULTIPLAYER.md) section 2a.
* Shared AR alignment: every player scans the same printed 20 x 20 cm OFFGRID marker (or places the field in front of themselves as a fallback), confirms quality and enters the battlefield.

See [Docs/MULTIPLAYER.md](Docs/MULTIPLAYER.md) for architecture, ports and limits.

---

## 3. Project layout

```
Assets/
  Editor/
    OffgridProjectBuilder.cs     One-click setup (database, marker, library, scene, player settings, XR loaders) + build menu
    OffgridIosPostProcess.cs     Adds NSLocalNetworkUsageDescription to the generated Xcode Info.plist
  Scripts/
    Core/                        Pure C# game rules (no UnityEngine references). Assembly: Offgrid.Core
    Game/
      App/                       OffgridBootstrap (runtime entry point), GameApp (flow), SaveStore
      AR/                        ARService (AR Foundation + simulated mode), Battlefield (boundaries, warnings)
      Combat/                    PlayerRig, PlayerCombatState, WeaponController, EquipmentController, DeployedEquipment, FxManager
      AI/                        EnemyController, EnemyRegistry (pooling), EnemyProjectile
      Modes/                     SoloMatchDirector, MissionTracker
      Net/                       MultiplayerSession (host-authoritative sim + lobby), LanDiscovery, NetworkObjects, NetMessages
      UI/                        UIKit, UIRoot, HudView, MenuViews, FlowViews, StoreViews, MultiplayerView (built in code)
      Art/ Audio/ Data/          Procedural models/textures/materials, procedural audio, ScriptableObject database
      GlobalUsings? none
    Core/Offgrid.Core.asmdef
Packages/manifest.json           AR Foundation 6.3.5, ARCore 6.3.5, ARKit 6.3.5, NGO 2.7.0, Transport 2.7.5, Input System 1.20.2, XR Management 4.6.1
ProjectSettings/ProjectVersion.txt   Unity 6000.3.0f1
Tools/CoreTests/                 Offline test runner for Offgrid.Core (1583 checks)
Tools/CompileCheck/              Compiles all game + editor scripts against API stubs (no Unity needed)
Docs/                            Installation, testing, iOS signing, multiplayer limits, save limits, milestone log
DEVELOPMENT_STATUS.md            Living status file
```

The scene `Assets/Scenes/Main.unity` is intentionally empty: `OffgridBootstrap` creates the whole game at runtime. The scene, database asset, marker PNG and marker library are generated on first project open by the editor script (menu **OFFGRID AR > Run Project Setup**).

---

## 4. Open and run in Unity

1. Install **Unity 6000.3 LTS** with **Android Build Support** (SDK, NDK, OpenJDK) and, for iOS, **iOS Build Support** on macOS.
2. In Unity Hub, add this folder as a project and open it with Unity 6000.3. If the editor asks to upgrade or enable the new Input System backends, accept (the project uses "Both").
3. Wait for package import and first compile. On first open, `OffgridProjectBuilder` automatically:
   * creates `Assets/Resources/OffgridGameDatabase.asset` (all ScriptableObject weapon, enemy, equipment and case definitions plus the economy config),
   * generates the marker `Assets/Resources/Markers/offgrid_marker.png` and the AR image library `Assets/Resources/OffgridMarkerLibrary.asset`,
   * creates `Assets/Scenes/Main.unity` and adds it to Build Settings,
   * applies player settings (Android ARM64 / IL2CPP / OpenGL ES 3 / min API 26; iOS camera usage text; portrait; bundle ids `com.offgridstudio.offgridar`),
   * assigns the ARCore and ARKit XR loaders.
4. If setup did not run automatically (for example after a script error), run **OFFGRID AR > Run Project Setup (Database, Marker, Scene, Settings)** from the menu bar.
5. Press **Play** in the Editor. The game starts in simulated mode: you can play all solo modes, the marketplace, cases, profile and settings, and you can open the multiplayer screens (a second Editor/instance on the same LAN can host/join).
6. To print the shared marker, run **OFFGRID AR > Create Marker Print Sheet** and open `Docs/print_marker.html`, or print `Assets/Resources/Markers/offgrid_marker.png` at exactly 20 x 20 cm (100% scale).

### Controls
* **Phone (AR):** drag on the 3D view to look, hold **FIRE** to shoot, buttons for **RELOAD**, **SWAP** and the four equipment slots, pause button top-right.
* **Editor / desktop simulator:** WASD or arrow keys move, hold the right mouse button to look, SPACE fires, R or X reloads, TAB swaps weapon, 1-4 uses equipment slots, ESC pauses. Click **PLACE HERE** / confirm placement in placement screens.

### Build
* **Android APK (ARM64):** menu **OFFGRID AR > Build Android APK (ARM64)** -> `Builds/Android/OFFGRID_AR.apk`.
* **Android App Bundle:** menu **OFFGRID AR > Build Android App Bundle (ARM64)** -> `Builds/Android/OFFGRID_AR.aab`.
* **Android APK from the Unity command line (CLI):** run `Tools\BuildAndroidCli.bat` on Windows or `bash Tools/BuildAndroidCli.sh` on macOS/Linux, or run Unity with `-batchmode -quit -projectPath . -executeMethod Offgrid.EditorTools.OffgridProjectBuilder.BuildAndroidFromCli`. The APK is written to `Builds/Android/OFFGRID_AR.apk`; errors are in `Builds/Android/build.log`. See [Docs/INSTALLATION.md](Docs/INSTALLATION.md).
* **iOS Xcode project:** on macOS, menu **OFFGRID AR > Build iOS Xcode Project (macOS only)** -> `Builds/iOS`; then open in Xcode, set your team, sign and run on a physical iPhone. See [Docs/iOS_BUILD_AND_SIGNING.md](Docs/iOS_BUILD_AND_SIGNING.md).

Android builds need a signing keystore for release distribution (set it in Player Settings > Publishing Settings, or use Build > Build App Bundle with your keystore). ARCore must be installed on Android devices (Google Play Services for AR). ARKit requires an ARKit-capable iPhone (A9 chip or newer). Unity 6 builds target iOS 15 or newer.

---

## 5. Offline checks (no Unity needed)

Requirements: .NET 8 SDK (in this workspace it is installed at `$HOME/.dotnet`).

```bash
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="$HOME/.dotnet"
# 1. Core game logic tests (1583 checks)
dotnet run --project Tools/CoreTests/CoreTests.csproj -c Release
# 2. Compile every game + editor script against API stubs
dotnet build Tools/CompileCheck/CompileCheck.csproj -c Release
```

`Tools/CompileCheck/Stubs` contains hand-written stubs that mirror the Unity 6, AR Foundation 6.3, Netcode for GameObjects 2.7, Unity Transport 2.7 and UnityEditor APIs used by the project. A successful stub compile proves the code is internally consistent and uses the intended API shapes; it does not replace a real Unity compile.

---

## 6. Documentation

* [DEVELOPMENT_STATUS.md](DEVELOPMENT_STATUS.md) - current milestone, done, remaining, known issues, compile/test status, next task.
* [Docs/INSTALLATION.md](Docs/INSTALLATION.md) - environment setup, Unity setup, build steps, troubleshooting.
* [Docs/TESTING.md](Docs/TESTING.md) - automated checks and manual/device test plans (solo, AR, economy, multiplayer ladder 2 -> 4 -> 8).
* [Docs/iOS_BUILD_AND_SIGNING.md](Docs/iOS_BUILD_AND_SIGNING.md) - macOS/Xcode signing and permissions.
* [Docs/MULTIPLAYER.md](Docs/MULTIPLAYER.md) - networking architecture, discovery, ports, hotspot limits, alignment.
* [Docs/SAVE_SYSTEM.md](Docs/SAVE_SYSTEM.md) - save format, recovery and limits of local progression.
* [Docs/MILESTONES.md](Docs/MILESTONES.md) - milestone 1-15 log with honest status.

---

## 7. Honest limits and safety notes

* Local progression is stored only on the device. Reinstalling, clearing app data or losing the phone deletes it. A rooted or jailbroken device can edit the save file; there is no server validation because the game is offline.
* AR plane detection is only a floor finder. It does not detect all obstacles or people. Stay in a clear space, keep the phone in your hands, never run, and never walk backwards while looking at the screen.
* Multiplayer needs a local network that allows devices to talk to each other. Some hotspots block broadcasts or client-to-client traffic. Use manual IP join or a local Wi-Fi router without internet.
* 8-player and cross-platform (iPhone <-> Android) play must be validated on real devices before release. The code supports it; testing status is tracked in DEVELOPMENT_STATUS.md.
