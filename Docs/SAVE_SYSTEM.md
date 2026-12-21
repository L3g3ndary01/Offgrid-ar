# OFFGRID AR - Local Save System and Limits

All progression is stored **only on the device**. There is no account, no cloud sync and no server.

## 1. What is saved
`SaveData` (JSON, versioned with `SaveCodec.CurrentVersion`):
* Profile: generated player id, username, total XP.
* Wallet: coins, total coins earned, total coins spent, transaction history (bounded to the newest 200 entries).
* Inventory: permanently owned weapons, equipment stacks with counts.
* Loadout: primary weapon, secondary weapon, four equipment slots.
* Cases: owned case counts and case history (bounded to the newest 50 entries).
* Statistics: matches played, wins, losses, eliminations, deaths, best survival wave, waves cleared, missions completed, cases opened, multiplayer matches, total score, play time.
* Achievements progress/unlock state.
* Match history (bounded to the newest 50 matches).
* Daily challenge: date key, challenge id, progress, goal, claimed flag.
* Settings: aim sensitivity, master/SFX volume, haptics, FPS counter, boundary preset and custom width/depth, graphics quality, safety tutorial accepted, preferred difficulty.
* Idempotency records: claimed level rewards and processed reward event keys (prevents duplicate payouts), plus created/last-saved timestamps.

## 2. Where it is stored
Under `Application.persistentDataPath`:
* Android: app-private storage (typically `/storage/emulated/0/Android/data/com.offgridstudio.offgridar/files/`)
* iOS: app sandbox (Application Support/Documents area of the app container)
* Windows Editor: `%USERPROFILE%\AppData\LocalLow\Offgrid Studio\OFFGRID AR\`
* macOS Editor: `~/Library/Application Support/Offgrid Studio/OFFGRID AR/`

Files:
| File | Purpose |
| --- | --- |
| `offgrid_save.json` | Current save (primary). |
| `offgrid_save.backup.json` | Previous good save (rolling backup). |
| `offgrid_save.tmp` | Temporary file used while writing (atomic replace). |
| `offgrid_save.corrupt.json` | Copy of a damaged primary save, kept for diagnostics after a backup recovery. |

## 3. Write and recovery behaviour
* **Atomic writes:** the new save is written to `offgrid_save.tmp`, then the old primary is replaced. A crash during writing should leave either the old or the new complete file.
* **Rolling backup:** before replacing the primary, the previous primary is copied to `offgrid_save.backup.json` if it looks like a complete JSON document.
* **Autosave:** the app marks the save dirty on changes and autosaves shortly after (and saves on important events: purchases, case opens, results, settings apply, match end, reset).
* **Recovery on load (`SaveCodec.Recover`):**
  1. Try the primary file. If it parses and validates, use it.
  2. Otherwise try the backup file. If it parses and validates, use it and copy the damaged primary to `offgrid_save.corrupt.json`.
  3. Otherwise create a fresh profile (200 starting coins, starter pistol, starter equipment, safety briefing required again) without crashing.
* **Validation and clamping on load:** negative or invalid values are corrected (wallet never negative, counts clamped, unknown ids dropped, loadout repaired to owned weapons, history lengths trimmed, usernames sanitized).
* **Versioning:** the save carries a version number. `SaveCodec` validates the loaded document, applies defaults for missing fields and upgrades older layouts when supported.

## 4. Limits of local storage (important)
* **Device-only:** progress does not move between phones. There is no cloud backup or account transfer.
* **Uninstall / clear data / "Reset all progress" deletes it:** reinstalling the app, clearing app data in system settings, or using Settings > RESET ALL PROGRESS removes the local save and all purchases, unlocks, levels, coins and history. It cannot be restored.
* **Device loss or damage:** if the phone is lost, wiped or the app storage is inaccessible, progression is lost.
* **Editable on compromised devices:** on rooted or jailbroken phones, and on desktop with file access, the JSON save can be read and edited. There is no server-side validation because the game is fully offline. Do not treat local coins, levels or unlocked weapons as secure or competitive data.
* **Daily challenge and timestamps use the device clock:** changing the device date can change which daily challenge is active and when it resets. Each date key can be claimed once.
* **No real-money value:** OFFGRID COINS, weapons, cases and equipment have no monetary value and cannot be bought or sold. Nothing in the save represents real money.
* **One profile per device/install:** there is no multi-profile switcher. RESET ALL PROGRESS is the only way to start over.
* **Backup files are not synced:** `offgrid_save.backup.json` sits in the same app folder, so uninstalling removes it too.
* **Storage errors:** if the device storage is full or read-only, the save call returns failure and logs an error; progress since the last successful save can be lost when the app closes.

## 5. Manual backup (optional, for testing)
Copy the whole save folder (all four files) to another location while the app is closed. To restore, copy the files back into the same folder. This is only practical in the Editor/desktop or on rooted Android / iOS backups; normal users are not expected to do this.
