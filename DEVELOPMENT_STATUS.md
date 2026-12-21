# OFFGRID AR - Development Status

Last updated: 2026-12-21

## Current milestone

**Milestone 15 - Cross-platform testing and final optimization (IN PROGRESS, not verified on devices)**

Milestones 1-14 are implemented in code and compile-checked against API stubs. Milestone 15 is partially done: pooling, capped AI/network update rates, quality settings, bounded save history and documentation are in place, but Unity Editor compilation, Android/iOS builds, on-device AR tests and the 2 -> 4 -> 8 device multiplayer test ladder have not been executed yet because Unity and AR hardware are not available in the build environment.

## Completed functionality

### Core rules (`Assets/Scripts/Core`, assembly `Offgrid.Core`, no UnityEngine references)
* Definitions and configurable defaults (`GameDefaults`, `EconomyConfig`): 14 weapons, 8 enemy types (4 drones, 4 zombies), 6 equipment items, 3 cases, 5 missions, 15 achievements, daily challenges, level milestones, difficulty multipliers, anti-farm caps.
* Save data model and versioned codec (`SaveData`, `SaveCodec`) with validation, clamping, safe defaults, backup/corruption recovery (`Recover(primary, backup, ...)`).
* Economy (`EconomyService`): wallet, signed transactions, one-time event keys, per-match caps, no negative balances.
* Progression (`ProgressionService`): XP curve, levels, level-up rewards, milestones (L1 pistol, L3 M4-style, L5 shotgun, L7 Advanced Case, L10 sniper, L15 heavy, L20 Elite Case).
* Marketplace (`MarketplaceService`): permanent weapon purchases, duplicate rejection, level locks, equipment restock with cap, loadout editing (primary/secondary, 4 equipment slots).
* Reward service (`RewardService`): idempotent match reward claims (completion, win, eliminations, waves, missions, training cap, Standard Case per completed match, achievements, level-ups).
* Cases (`CaseService`): odds calculation (shown to the player), one outcome per open, configurable tables, duplicate weapon -> coin compensation, history log.
* Daily challenge and achievements services.
* Combat math, mission tracker and zone capture logic (shared with the host simulation).
* Host match rules (`HostMatchRules`, `HostPlayerMatchState`, `HostMatchStart` in `Offgrid.Core`): room capacity (`RoomCapacity`, `CanJoin`: Zombie Horde 4 players, other multiplayer modes 8, pending joins count toward the cap so the 5th player of a horde room is refused with "The room is full (4 players)."), co-op down rule (`StandingPlayers`, `CoopRunEnds`: the run ends when no player is left standing), level-clear revive rule (`RevivesDownedOnWaveClear`: Zombie Survival and Zombie Horde revive downed players at full health; `SurvivalWon`: Zombie Survival wins after 10 waves, endless Zombie Horde never wins by level count), and the match/rematch reset (`BeginMatch`: same lobby mode and difficulty, zeroed elapsed time, wave, cleared waves, zone capture and enemy counter, round timer for timed modes; `ResetPlayerForMatch`: back in the match, alive, full health, zero score/eliminations/deaths, no respawn timer, pending heal or cooldowns). The host simulation (`MultiplayerSession`) calls these rules for join approval, `CheckCoopFail`, the wave-clear revive and win check, `HostStartMatch` and `BuildMatchConfig`; `SimPlayer` inherits the Core `HostPlayerMatchState`, so match state and room state stay separate. Automated tests: `host_match_rules` group.
* Zombie Horde rules (`CombatMath`, `GameModeRules`): 4 zombie enemy types (walker, runner, brute, spitter), endless level builder (walkers from level 1, runners from level 2, spitters from level 3, brutes from level 5; level size `min(60, 5 + 2 * level)`), uncapped health (+16% per level) and damage (+9% per level) growth, speed growth capped at 2.25x, room capacity rules (Zombie Horde 4 players, other multiplayer modes 8). The solo mode (`GameMode.SoloZombieHorde`) shares the same level builder and scaling; it is endless, not multiplayer, has no round timer and holds one player. Shared enemy hit-sphere rule (`CombatMath.EnemyHitRadius`): body radius x1.3 for drones, and at least `HoverHeight * 0.9` for tall zombies.
* Automated tests: `Tools/CoreTests` - **1583 checks pass, 0 fail**.

### Unity game code (`Assets/Scripts/Game`)
* **Bootstrap and app flow:** `OffgridBootstrap` (`RuntimeInitializeOnLoadMethod`) creates the game in any scene; `GameApp` handles menu, solo setup, safety tutorial, placement, playing, results, multiplayer, pause, loadout, settings, save/autosave.
* **AR:** `ARService` (AR Foundation camera, AR session, horizontal plane detection, plane visualization, floor raycasts, marker tracking via `ARTrackedImageManager`, lighting/tracking warnings, simulated desktop mode), `Battlefield` (placement, boundary outline, signed distance, clamping, warning levels, presets 3x3 / 5x5 / 8x8 / custom 2-10 m).
* **Combat:** `PlayerRig` (AR and simulator controls), `PlayerCombatState` (health, regen, shield absorb, death), `WeaponController` (hitscan pellets, spread, falloff, recoil, reload, ammo, swap, hit markers, remote damage gate for multiplayer), `FxManager` (object-pooled tracers, impacts, explosions, electric pulses, muzzle flashes), `EquipmentController` + `DeployedEquipment` (frag, EMP, smoke, shield, mine, heal; cooldowns, counts, remote spawn).
* **AI:** `EnemyController` and `EnemyRegistry` (pooled enemies; scout, combat, heavy, elite behaviours; rushers; attack projectiles; EMP stun), `EnemyProjectile`.
* **Solo modes:** `SoloMatchDirector` with countdown, waves, training (90 s), elimination (5 waves), survival scaling, drone survival rushers, missions with objectives/timers, endless solo Zombie Horde (reuses the zombie types, level builder and horde scaling; `LEVEL n` banners, up to 12 zombies alive at once, rewards, best level saved), scoring, results and restart.
* **UI (built in code with uGUI):** main menu with all eight buttons (PLAY SOLO, MULTIPLAYER, ARMORY, MARKETPLACE, INVENTORY, CASES, PLAYER PROFILE, SETTINGS), daily challenge card, solo setup, safety briefing, placement screen, combat HUD, pause, results, armory, marketplace, inventory, cases with odds + reveal + history, profile with rename/stats/achievements/history/weapons tabs, settings (sensitivity, volumes, haptics, FPS toggle, quality, boundary presets + custom size, replay safety briefing, reset progress with confirmation), multiplayer browser/host/join/lobby/alignment overlay. Dark graphite/charcoal theme with electric blue, orange and gold accents; safe-area handling; toasts and flash banners.
* **Audio:** procedurally synthesized sound effects (shots per weapon style, reload, hits, kills, explosions, EMP, pickups, UI, level-up, case open/reveal).
* **Art:** procedural low-poly weapon models (14 styles, muzzle points), drone models, humanoid zombie models (walker, runner, brute, spitter), equipment visuals, marker board, procedural sprites/textures, unlit/lit materials.
* **Precise PvP targeting (`Offgrid.Core.TargetingMath`, `MultiplayerSession`):** player bodies are vertical capsules; the host picks the hostile player nearest to the aim line using a target hint from the shooter's crosshair. A valid hint locks the whole shot (all pellets) to one player within a 0.72 m aim-assist band. Stale or false hints are rejected when another body is clearly closer to the aim line. Hit feedback shows the hit player's name. A small label under the crosshair (`HudView` target name label) shows the name of the hostile player under the crosshair, using the same aim test and lock radius as the shot hint; in solo modes it shows the aimed drone's name (`EnemyRegistry.FindAimedEnemy`); in co-op multiplayer modes (Zombie Survival, Zombie Horde, Co-op Mission) it shows the aimed drone or zombie name (`MultiplayerSession.AimedDroneName`, same sphere test and hit radius as the host co-op shot test; clients use the replicated `NetEnemy` state). Free For All hostile check fixed (every other player is a valid target). Automated tests: `targeting` group in `Tools/CoreTests`.
* **Local multiplayer:** `MultiplayerSession` (Netcode for GameObjects + Unity Transport on port 7777): hosting, joining, connection approval, lobby snapshot sync, ready/team/alignment, host-authoritative simulation for TDM (4v4, 30 eliminations), FFA (20), Capture the Zone (150 points), Co-op Zombie Survival (10 waves), Co-op Zombie Horde (up to 4 players, endless levels), Co-op Mission (team score 3000), player/enemy pose sync, shot/equipment/damage/kill events, respawns, disconnects, post-match results, reconnect via last address. `LanDiscovery` (UDP broadcast discovery on port 47777, separate from transport), manual IP / room code join, remote player views, pooled/networked enemy views. After a match, RETURN TO LOBBY moves the room back to the lobby over the same connection with READY and ALIGN kept (see the rematch bullet below).
* **Zombie Horde (endless co-op, up to 4 players):** new mode `GameMode.CoopZombieHorde` in the host screen. Room capacity is 4 (host + 3 clients); join approval refuses a 5th player with "The room is full (4 players)." Lobby and room list show the correct capacity. Levels never end: no final level and no round timer. Each level uses `CombatMath.BuildWave(CoopZombieHorde, level)` and `CombatMath.HordeScaledHealth/Damage/Speed` (health and damage scaling has no cap, so every level is harder). Walkers, runners and brutes chase and hit in melee; spitters keep range and fire projectiles. Up to 16 zombies are alive at once, spawned every 0.3 s. HUD shows `ZOMBIE HORDE | LEVEL n | Zombies left k | Alive a/b` and level banners. Downed players return when a level is cleared; the match ends when all players are down. Rewards pay match-complete, eliminations and levels cleared (normal caps, no win bonus); best level is saved as `BestSurvivalWave`. Existing database assets are updated with the 4 new zombie enemy defs automatically (editor setup and runtime load).
* **Solo Zombie Horde (endless, one player):** new mode `GameMode.SoloZombieHorde` in PLAY SOLO (now six mode cards). Reuses the same zombie enemy defs, `CombatMath.BuildWave(SoloZombieHorde, level)`, `CombatMath.HordeScaledHealth/Damage/Speed` and zombie AI as co-op horde. Walkers, runners and brutes rush in melee; spitters stay at range and fire projectiles. Up to 12 zombies are alive at once, spawned every 0.3 s. HUD objective `ZOMBIE HORDE  |  LEVEL n  |  Zombies left k`; banners `LEVEL n` and `LEVEL n CLEARED`. No round timer and no final level; the run ends on player death. Rewards: match complete, eliminations and levels cleared (normal caps, no win bonus, Standard Case); counts as solo, so `MultiplayerMatches` stays unchanged. Best level is saved as `BestSurvivalWave`; the results screen shows `Levels`. Menu shows a horde card, description, enemy list and rewards summary.
* **Return to lobby / rematch (multiplayer):** after a multiplayer match, the results screen shows `RETURN TO LOBBY` instead of RESTART. The request (from the host or from a client to the host over the existing connection) moves the whole room from the results screen back to the lobby: `MultiplayerSession.RequestReturnToLobby` / `HostReturnToLobby` sets the room phase from `postmatch` to `lobby` and broadcasts the lobby snapshot; clients move from `PostMatch` to `InLobby` on that snapshot and `GameApp.OnReturnedToLobby` shows the lobby view. Players stay connected, keep READY and ALIGN state, and the placed battlefield is kept, so the host can press START MATCH again for a rematch with no re-host, re-join or re-align. Every rematch is a new match with a new match ID and its own rewards. If the host closes the room after a match, clients get `Failed` ("The host closed the room.") and the lobby button hides. ResultsView refreshes its buttons when the session state changes.
* **Mid-match rejoin (45 s window):** when a client connection closes during a match, `MultiplayerSession.HostHandleConnectionLost` keeps the `SimPlayer` slot open for `RejoinWindowSeconds` (45 s) instead of removing it: name, player key (profile id, or name when there is no profile id), team, score, kills, deaths, health, alive-before-disconnect state, position, yaw, READY and ALIGN state are kept. The absent player is marked `Disconnected` and not alive (not a target, no zone capture, no respawn while away); the kill feed shows `lost connection. Rejoin window: 45 s.` and snapshots mark the slot with `LobbyPlayerInfo.Connected = false` (lobby list shows `RECONNECTING`). `OnConnectionApproval` accepts a joining client during a match only when its `JoinRequest.PlayerId` (or name) matches an open disconnected slot (`FindRejoinSlot`); other joins during a match and joins during `postmatch` are refused. `RegisterNetPlayer` restores the slot in place (`RestoreRejoinSlot`), moves device and shield ownership to the new client id, pushes all player variables and sends the active `MultiplayerMatchConfig` to that client only (targeted `MatchStartedClientRpc`), so the client re-enters the same match (same match ID) and keeps its placed field and alignment. `ExpireDisconnectedSlots` removes the slot after the window (with the normal leave checks). On the disconnected phone `FailSession` opens the multiplayer screen with the RECONNECT message (`GameApp.OnDisconnectedFromMatch`) and the field stays placed. Disconnected slots are skipped in match results and cleared at match end.

### Editor tooling (`Assets/Editor`)
* `OffgridProjectBuilder`: auto first-run setup and menu `OFFGRID AR/...`: creates ScriptableObject database asset (sub-assets for weapons/enemies/equipment/cases), marker PNG (512 px generator, intended print size 20 x 20 cm), marker `XRReferenceImageLibrary`, empty `Main.unity` scene, build settings, player settings (Android ARM64/IL2CPP/OpenGL ES 3/min API 26; iOS camera usage text and target 15.0; portrait; both input backends; bundle ids), ARCore and ARKit XR loader assignment, Android APK/AAB build menu, iOS Xcode build menu (macOS), marker print sheet generator. Command-line build: `OffgridProjectBuilder.BuildAndroidFromCli` and `RunSetupFromCli` for Unity batch mode (`-batchmode -quit -executeMethod Offgrid.EditorTools.OffgridProjectBuilder.BuildAndroidFromCli`), with helper scripts `Tools/BuildAndroidCli.bat` (Windows) and `Tools/BuildAndroidCli.sh` (macOS/Linux). Exit code 0 when `Builds/Android/OFFGRID_AR.apk` is written, 1 on failure with the errors in the log.
* `OffgridIosPostProcess`: adds `NSLocalNetworkUsageDescription` to the generated Xcode `Info.plist`.

### Project files and documentation
* `Packages/manifest.json` pinned packages: AR Foundation 6.3.5, ARCore 6.3.5, ARKit 6.3.5, Netcode for GameObjects 2.7.0, Unity Transport 2.7.5, Input System 1.20.2, XR Management 4.6.1, uGUI 2.0.0.
* `ProjectSettings/ProjectVersion.txt` (Unity 6000.3.0f1), `.gitignore`.
* `README.md`, `DEVELOPMENT_STATUS.md`, `Docs/INSTALLATION.md`, `Docs/TESTING.md`, `Docs/iOS_BUILD_AND_SIGNING.md`, `Docs/MULTIPLAYER.md`, `Docs/SAVE_SYSTEM.md`, `Docs/MILESTONES.md`.

## Remaining functionality

1. Open the project in Unity 6000.3 and fix any real-compiler differences between Unity APIs and the stubs (stubs were written from extracted package sources, but only a real Unity compile proves it).
2. Run the menu setup and Play Mode in the Editor (simulated mode); fix runtime issues in UI layout, spawning, flow and results.
3. Produce Android APK/AAB with the Unity build menu; install on ARCore phones; verify camera permission, AR session, plane detection, placement, boundary warnings, performance and battery.
4. Produce the iOS Xcode project on macOS, sign with an Apple team, add/verify `NSCameraUsageDescription` and `NSLocalNetworkUsageDescription`, run on ARKit devices.
5. Shared marker test on two devices (iPhone + Android): print sheet at 20 x 20 cm, verify identical marker detection, alignment, pose sync, shooting, equipment, results.
6. Multiplayer test ladder: 2 players -> 4 players -> 8 players on hotspot and on a local Wi-Fi router; fix any issues found. Only then mark 8-player support as verified.
7. Optional polish after device tests: richer case reveal animation, more weapon model detail, per-device performance tuning, additional automated play-mode tests.

## Known issues

* **No Unity verification in this environment.** Unity Editor, Android SDK/Xcode and AR devices are not available here. The game compiles against stubs (`Tools/CompileCheck`), not against the real Unity assemblies. API details were checked against extracted AR Foundation 6.3, Netcode 2.7, Transport 2.7 and XR Management 4.6 sources, but real compile errors or warnings are still possible.
* **No APK/AAB/IPA has been produced yet.**
* **AR features are untested on devices** (plane detection quality, marker scanning, light warnings, boundary warning distances, tracking loss recovery).
* **8-player and cross-platform multiplayer is untested.** Do not claim 8-player support as complete before testing on 8 physical devices.
* **iOS build menu on Windows** only shows an explanation; iOS builds need Unity on macOS. Post-process adds `NSLocalNetworkUsageDescription` by editing XML `Info.plist`; if Unity generates a binary plist or the edit fails, add the key manually in Xcode (documented).
* **Editor scene check:** `Main.unity` is created by the editor setup script on first open. If automatic setup is skipped, run `OFFGRID AR > Run Project Setup`.
* **Case opening animation** is a short "OPENING..." phase (about 1.1 seconds) followed by a card with title, reward text and sound; there is no spinning 3D reel.
* **Weapon and enemy visuals** are original procedural low-poly models with glowing accents. They are functional game assets, not hand-sculpted final art.
* **Noise in first Unity import:** the project relies on `[RuntimeInitializeOnLoadMethod]` bootstrap in an empty scene, so pressing Play in any scene starts the game. Opening the editor on a new untitled scene and pressing Play also starts the game, by design.
* **Local save trust:** local saves can be edited on rooted/jailbroken devices; daily challenge uses the device clock. This is a limit of offline local storage (see Docs/SAVE_SYSTEM.md).
* **Android INTERNET permission:** `forceInternetPermission` is enabled because local UDP/TCP sockets require it on Android. The game does not contact any internet server. If a store listing requires a stricter explanation, describe it as "used for local Wi-Fi multiplayer only".
* **Hotspot discovery:** UDP broadcast discovery can fail on hotspots with client isolation or blocked broadcasts. Manual IP join and reconnect are implemented as fallbacks; if the hotspot blocks all peer-to-peer traffic, use a Wi-Fi router without internet.

## Compilation status

| Check | Result | Date |
| --- | --- | --- |
| Core offline tests (`dotnet run --project Tools/CoreTests/CoreTests.csproj -c Release`) | **PASS** - 1583 checks passed, 0 failed | 2026-12-21 |
| Stub compile of Core + Game + Editor scripts (`dotnet build Tools/CompileCheck/CompileCheck.csproj -c Release`) | **PASS** - exit code 0, 0 errors | 2026-12-21 |
| Real Unity 6000.3 Editor compile | **NOT RUN** - Unity not installed | - |
| Android Gradle/IL2CPP build | **NOT RUN** | - |
| Xcode iOS build | **NOT RUN** | - |

## Testing status

| Test area | Status |
| --- | --- |
| Economy, XP, marketplace, cases, save codec, daily, achievements, combat math, missions, zone logic | Automated, passing (1583 checks) |
| Compile consistency of all scripts against API stubs | Passing |
| Editor simulated gameplay (menu, solo modes, store, cases, profile, settings) | **Not run** (needs Unity Editor) |
| AR on Android device | **Not run** (needs device) |
| AR on iOS device | **Not run** (needs macOS + device) |
| Marker alignment across two devices | **Not run** |
| Multiplayer 2 / 4 / 8 players on hotspot and Wi-Fi router | **Not run** |
| Save corruption recovery on device | Core logic tested; device file test not run |

Test instructions and checklists: [Docs/TESTING.md](Docs/TESTING.md).

## Next implementation task

1. Open the project with Unity **6000.3 LTS** (Android Build Support installed). Accept the Input System backend prompt if shown. Wait for first import and the automatic OFFGRID AR setup; check the Console for compile errors.
2. Fix any real Unity compile issues (the most likely places are API details in `Assets/Editor/OffgridProjectBuilder.cs` and AR Foundation/NGO calls in `Assets/Scripts/Game/AR`, `Net`).
3. Run `OFFGRID AR > Run Project Setup`, confirm the database asset, marker PNG, marker library, `Main.unity`, player settings and XR loaders. Press Play and test the simulated solo loop, all eight main menu buttons, marketplace, cases, profile and settings.
4. Build `OFFGRID AR > Build Android APK (ARM64)`, install on two ARCore phones, test solo AR and shared marker alignment, then the multiplayer ladder (2 -> 4 -> 8 players).
5. Update this file with real results after each step.
