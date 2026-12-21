# OFFGRID AR - Milestone Log (Milestones 1-15)

Status words used here:
* **Code complete + stub-compiled** - source exists, is included in `Tools/CompileCheck` and compiles with 0 errors against API stubs; not yet run inside Unity.
* **Verified** - actually executed and observed (automated tests, Unity Editor, device or multi-device test).
* **Pending** - not executed yet.

No milestone is marked "verified on device" because Unity, Android/iOS build toolchains and AR devices were not available in the environment where the code was written. This is recorded honestly in [../DEVELOPMENT_STATUS.md](../DEVELOPMENT_STATUS.md).

| # | Milestone | Implemented in code | Verification |
| --- | --- | --- | --- |
| 1 | Unity foundation and AR camera | `OffgridBootstrap` runtime entry, `GameApp` app flow, `ARService` (AR Foundation camera, AR session, plane manager, raycasts, XR Origin, manual centre-eye pose, simulated desktop mode), `UIKit`/`UIRoot`, package manifest, project version, editor setup + build menu | Stub-compiled. **Unity Editor compile/run pending.** |
| 2 | Surface detection and adjustable boundaries | Horizontal plane detection + plane visuals, floor raycasts, `Battlefield` (placement, boundary outline, signed distance/clamp, warning levels), placement screen, presets 3x3/5x5/8x8 + custom 2-10 m in Settings, warnings for small area, tracking loss, low light, unsuitable environment, boundary approach, safety briefing | Stub-compiled. **On-device AR pending.** |
| 3 | Weapon aiming and shooting | `PlayerRig` (AR touch look, simulator input), `WeaponController` (hitscan, pellets, spread, falloff, recoil, reload, ammo, swap, hit markers, events), `FxManager` (tracers, impacts, muzzle flash), `ProceduralModels.BuildWeapon`, `ProceduralAudio`, `HudView` | Stub-compiled. **Editor/device play pending.** |
| 4 | Enemy AI and combat | `EnemyController` + `EnemyRegistry` (pooled; Scout/Combat/Heavy/Elite behaviours, rushers, bursts, projectiles, stun, shield interaction), `EnemyProjectile`, `PlayerCombatState`, `EnemyDefinition` ScriptableObject, hit/kill feedback | Stub-compiled. **Play pending.** |
| 5 | Grenades and equipment | `EquipmentController` (4 slots, counts, cooldowns), `DeployedEquipment` (frag, EMP, smoke, shield, mine, heal), remote spawn, HUD slot buttons, inventory slot assignment + restock, multiplayer server handling | Stub-compiled. Core purchase/equip logic tested (1253 checks). **Play/device pending.** |
| 6 | Solo game modes | `SoloMatchDirector` + missions: Survival, Elimination (5 waves), Training (90 s), Missions (5 missions), Drone Survival (rushers); waves, scaling, difficulty, scoring, countdown, results, restart | Stub-compiled. Mission tracker logic in core tests. **Play pending.** |
| 7 | Coins and XP | `EconomyService`, `ProgressionService`, `RewardService`, daily challenge, achievements, configurable `EconomyConfig`, transaction history, anti-farm caps, idempotent match claims, level milestones/rewards, results screen, level-up flash | **Verified by core tests** (1253 checks) + stub-compiled UI. |
| 8 | Weapon marketplace | `MarketplaceService` (permanent purchases, duplicate rejection, level locks, equipment restock cap, loadout equip), `MarketplaceView` (tabs, cards, stats, confirm dialog, insufficient balance, success flash), `ArmoryView`, `InventoryView` | Core logic **verified by tests**; UI stub-compiled, **Editor view pending.** |
| 9 | Case opening and rewards | `CaseService` (odds, one outcome per open, duplicate compensation, history), Standard/Advanced/Elite tables, `CasesView` (odds panel, opening phase + reveal card, history, pagination), case awards from matches/missions/milestones/achievements | Core logic **verified by tests**; UI stub-compiled, **Editor view pending.** |
| 10 | Player profile and inventory | `ProfileView` (username edit, level/XP/coins, stats grid, daily claim, achievements/history/weapons tabs with pagination), `InventoryView`, `SaveStore` atomic writes + backup/recovery, `SaveCodec` validation | Core save/validation logic **verified by tests**; UI stub-compiled, **Editor view pending.** |
| 11 | Two-player local networking | `MultiplayerSession` (NGO + UTP host/join/approval/lobby/match sim), `LanDiscovery` (UDP broadcast 47777), manual IP/room code join, reconnect, `MultiplayerView` browser + lobby, remote player views, host-authoritative PvP/co-op simulation, disconnect handling, post-match results | Stub-compiled. **2-device test pending.** |
| 12 | Four-player networking | Team mode support (4 v 4 teams, team selection, team size limits), lobby for 8 slots, host sim for 4+ players, co-op modes for up to 8 | Stub-compiled. **4-device test pending.** |
| 13 | Eight-player networking | `MaxPlayers = 8` (1 host + 7 clients), 8-slot player list, FFA/co-op for 8, snapshot/event targeting, per-player results | Stub-compiled. **NOT verified on 8 physical devices - not declared complete.** |
| 14 | Shared AR alignment | Marker generator (512 px, 20 x 20 cm), `XRReferenceImageLibrary` creation in editor, `ARTrackedImageManager` marker pose + quality in `ARService`, alignment overlay in `MultiplayerView` (scan status, ALIGN WITH MARKER, PLACE IN FRONT OF ME fallback, confirm), `ConfirmAlignmentFromField`, per-player ALIGNED state in lobby, `print_marker.html` generator | Stub-compiled. **Marker/2-device test pending.** |
| 15 | Cross-platform testing and final optimization | Pooling (enemies, tracers/impacts/explosions), rate-limited network snapshots/poses, capped AI/enemy counts, quality levels (Performance/Balanced/Quality), battery-conscious update timers, bounded histories/transactions, safe-area UI, volume/quality/sensitivity settings, docs and status tracking | **In progress.** Automated checks pass; cross-platform device testing, 2 -> 4 -> 8 ladder, performance/battery measurement **pending.** |

## After every milestone (process requirement)
* Compile: stub compile run after each batch of code; 0 errors at the end of the build session (2026-12-21).
* Test: core tests run; 1253 checks pass, 0 fail (2026-12-21). No Unity/device tests could be run.
* Fix: compile errors and logic issues found during stub compilation and core tests were fixed (UI color/method name clash, event handler scoping, projectile launch, static field usage, missing align quality field, editor menu/target APIs, stub gaps).
* Previous features: re-checked by the single clean compile of all Core + Game + Editor scripts and the core test suite.
* Documentation: README, DEVELOPMENT_STATUS and Docs created/updated.
* Report: see the final status summary in [../DEVELOPMENT_STATUS.md](../DEVELOPMENT_STATUS.md).
