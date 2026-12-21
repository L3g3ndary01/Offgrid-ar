# OFFGRID AR - Local Multiplayer Guide and Limits

Local multiplayer is fully offline. One phone is the **host** and up to **seven** phones are **clients** (8 players total). No cloud relay, no external internet server, no account. Cross-platform by design (iPhone, Android, and iPhone <-> Android).

## 1. Architecture

```
             UDP 47777 (broadcast discovery, separate from transport)
  Host  <---------------------------------------------->  Clients
  (LanDiscovery responder)     "who is there?" / room info    (LanDiscovery browser)

             UDP 7777 (Unity Transport + Netcode for GameObjects)
  Host  <===============================================>  Clients
  Authoritative simulation        inputs / snapshots          input + rendering
  (MultiplayerSession)            events (shots, kills, ...)
```

* **Game state is host-authoritative.** The host simulates players, health, respawns, hitscan shots, equipment (grenades, smoke, shields, mines, healing), AI enemies, zone capture, wave logic, scores and the match timer. Clients send pose updates, fire requests and equipment requests. The host validates and resolves them, then sends snapshots and short events.
* **Not transmitted:** camera feeds, microphone audio, photos or any personal data. Only the player name, a generated local player id, positions, rotations, weapon ids, equipment ids and score data are exchanged.
* **Transport:** Unity Transport 2.7 (`UnityTransport`) on UDP port **7777**. Netcode for GameObjects 2.7 handles connections, approval (protocol version + name checks), NetworkVariables for positions/health/scores and reliable RPCs for events (JSON string payloads through `Offgrid.Core.Json`).
* **Discovery is separate:** `LanDiscovery` uses `System.Net.Sockets.UdpClient` on UDP port **47777**. The host answers broadcast probes with a small room announcement (room code, name, mode, players, port). Browsers keep rooms for 5 seconds after the last announcement. Discovery can be stopped/started without touching the transport.
* **Manual fallback:** join by IP address (for example `192.168.43.1` or `192.168.43.1:7777`), by room code for a discovered room, or **RECONNECT** to the last address used.

## 2. Modes

| Mode | Players | Teams | Win condition |
| --- | --- | --- | --- |
| Team Deathmatch | Host + up to 7 (max 4 v 4) | ALPHA vs BRAVO | First team to 30 eliminations, or highest score after 300 s |
| Free For All | Host + up to 7 | none | First player to 20 eliminations, or highest score after 300 s |
| Capture the Zone | Host + up to 7 (max 4 v 4) | ALPHA vs BRAVO | Hold the central zone to earn points; first team to 150 points |
| Co-op Zombie Survival | Host + up to 7 | one team | Survive 10 waves of AI drones |
| Co-op Mission | Host + up to 7 | one team | Reach team score 3000 before 300 s run out |

Team modes need at least one player on each team; the host sees a reason if this is not true. Respawn delay is 3.5 seconds in PvP modes. Up to 10 AI enemies are active at once in co-op modes.

## 2a. Precise target selection (two players close together)

PvP shots are hit-scan and host-authoritative. Target selection uses the body axis, not one point:

* Each player body is a vertical capsule from the feet (0.05 m) to the head (1.85 m).
* For each shot the shooter's device finds the hostile player nearest to the crosshair line and sends that player id as a **target hint** with the fire request.
* The host runs the same test on its own player positions. The hint is accepted only when the body is within **0.72 m** of the aim line. If a different body is clearly closer to the aim line (more than 0.22 m), the host uses that body. A false or stale hint cannot redirect damage to a player you are not aiming at.
* The chosen player is locked for the whole shot: every pellet (for example all pellets of a shotgun) hits that same player. Pellets never spread onto a second player standing nearby.
* Two players side by side: the one nearer the aim line takes the hit. Two players in one line: the nearer one blocks and takes the hit.
* A small label under the crosshair shows the name of the hostile player that the next shot will hit. It uses the same aim test and **0.72 m** lock radius as the shot hint, so the label matches the player that receives the damage. Teammates and dead players are never shown.
* The hit confirmation in the HUD shows the damaged player's name (`HIT <name>` / `ELIMINATED <name>`), so you can see that the correct player got the damage.
* In solo modes and in co-op multiplayer modes (Co-op Zombie Survival, Co-op Mission) the same label shows the name of the enemy drone (for example `SCOUT DRONE`) under the crosshair. In co-op modes the label uses the same sphere test, hit radius and range as the host's co-op shot test, so it matches the drone that receives the damage. On a client device it uses the latest host position sent over the network.
* Free For All: every other player is a valid target. Team modes: players on your own team are never targets.
* The rules are in `Assets/Scripts/Core/TargetingMath.cs` and covered by automated tests (`targeting` in `Tools/CoreTests`).
* Spawn points are unchanged; players can still stand close together. If the crosshair is exactly between two bodies at the same distance, the nearer one wins. Move the crosshair slightly toward the player you want.

## 3. Lobby flow

1. All phones join the same **hotspot** or **local Wi-Fi router** (no internet needed). If the phone warns that the Wi-Fi has no internet, choose to stay connected.
2. Host: MULTIPLAYER -> choose room name, mode, difficulty and field size (5 x 5 m, 8 x 8 m, or CUSTOM from Settings) -> **HOST A ROOM**.
3. Clients: MULTIPLAYER -> **FIND ROOMS** -> pick the room -> JOIN. Or type the host address shown in the host lobby into **JOIN BY IP ADDRESS** -> JOIN. **RECONNECT** retries the last address.
4. In the lobby every player sees the room code, host address (on the host device), mode, difficulty, field size, the player list with HOST tag, team, READY and ALIGNED state.
5. Each player sets **READY** and confirms alignment with **ALIGN BATTLEFIELD** (see section 5). In team modes **SWITCH TEAM** moves between ALPHA and BRAVO (max 4 per team).
6. The host presses **START MATCH**. Start is refused with a readable reason while any player is not ready or not aligned, or when a team is empty.
7. All devices load the battlefield and show the HUD with the objective text and timer.
8. At match end the host computes results and sends each player their own result. Rewards are claimed once through the normal reward service.

After a match, **MAIN MENU** leaves the room. A host or client can then create or join a new room without restarting the app.

## 4. Match configuration (host)
* **Modes:** Team Deathmatch, Free For All, Capture the Zone, Zombie Survival, Co-op Mission.
* **Difficulty:** Recruit, Veteran, Elite (enemy health/damage and reward multipliers follow the solo difficulty table).
* **Field size:** 5 x 5 m (small multiplayer), 8 x 8 m (large multiplayer), or CUSTOM (value from Settings > Battlefield, 2-10 m per side).
* **Room name:** up to 20 characters; the room code is a 4-character code generated by the host.

## 5. Shared AR alignment
All players must agree on one battlefield coordinate system. The first cross-platform solution is a shared printed visual marker:

1. Print the marker from `Docs/print_marker.html` (menu **OFFGRID AR > Create Marker Print Sheet**) or print `Assets/Resources/Markers/offgrid_marker.png`. The physical size must be **20 x 20 cm** (the image library stores 0.20 m per side).
2. Put the marker flat on the floor in the middle of the play area.
3. Every player presses **ALIGN BATTLEFIELD** in the lobby and points the camera at the marker from 1-2 m.
4. When the marker is tracked, the overlay shows **MARKER DETECTED** with a quality percentage. Press **ALIGN WITH MARKER**. The local field is placed at the marker position and rotation, and the alignment (ready flag + quality) is sent to the host.
5. The lobby shows each player's ALIGNED state/quality. The host can see when everyone is aligned.
6. Fallback: **PLACE IN FRONT OF ME** places the field on the floor ahead of the local player and confirms alignment. Use it when a marker is unavailable or in simulated mode (Editor/desktop). For consistent results, all players should use the same method (marker, or place in front at the same physical reference point).

Alignment is visual: tracking drift can occur after minutes of play, when the phone loses tracking, or in large or poorly lit rooms. If the field looks shifted, align again.

## 6. Network ports and permissions

| Port | Protocol | Used by | Notes |
| --- | --- | --- | --- |
| 47777 | UDP broadcast | LanDiscovery | Room announcements. Must be allowed on the local network/firewall while hosting (Editor/desktop). |
| 7777 | UDP | Unity Transport / Netcode | Game traffic. Host listens; clients connect to the host IP. |

* **Android:** `INTERNET` permission is forced on because local UDP/TCP sockets require it. No internet server is contacted. No location or nearby-devices permission is requested.
* **iOS:** camera usage text is set in Player Settings; local network usage text is added to `Info.plist` at build time. iOS 14+ shows the Local Network permission prompt on first use; if denied, re-enable it in Settings > Privacy & Security > Local Network.
* **Windows/macOS Editor hosting:** allow the Editor/game through the firewall on private networks.

## 7. Hotspots, routers and known limits
* **Phone hotspot:** the host phone can share its mobile data as a hotspot, but the game itself does not use the internet. Some Android hotspots and some iOS hotspots block **client-to-client** traffic or **UDP broadcast**.
  * If discovery fails but client-to-client traffic works: join by **IP address** (shown in the host lobby).
  * If the hotspot blocks client-to-client traffic completely: no local game can work on it. Use a normal Wi-Fi router **without internet** instead.
  * On iPhone Personal Hotspot, enable **Maximize Compatibility** if other phones cannot see or join the network.
* **Wi-Fi router without internet:** recommended for 4-8 players. All phones must be on the same subnet and the router must not have "AP isolation" / "guest network isolation" enabled.
* **Discovery is best-effort:** it relies on UDP broadcast. It is never required: manual IP join works without it.
* **No mid-match reconnection state:** RECONNECT rejoins the room by address (new connection). If the host leaves, the room closes and clients return to the offline/failed state. A client that disconnects during a match is removed from the active simulation.
* **Host device performance:** the host runs the full simulation for all players and AI; choose the fastest phone as host for 8-player co-op.
* **Network quality:** snapshots and pose updates are rate-limited (battery/bandwidth conscious). On congested 2.4 GHz networks expect some smoothing/lag.
* **Testing status:** the code supports 8 players and mixed platforms, but **8-player and cross-platform play must be tested on physical devices** (2 -> 4 -> 8) before it is declared complete. See [TESTING.md](TESTING.md).

## 8. Troubleshooting

| Symptom | Cause / fix |
| --- | --- |
| Room list is empty | Different networks, AP isolation, blocked broadcast. Use manual IP; check all phones show the same subnet (for example 192.168.43.x). |
| "Connecting..." then failure | Wrong IP, firewall blocking UDP 7777, host left, or client-to-client traffic is blocked by the hotspot. |
| Lobby shows a player as NOT ALIGNED | That player must press ALIGN BATTLEFIELD and confirm. |
| START MATCH does nothing | Host gets a toast reason: someone is not ready/aligned, a team is empty, or a team exceeds 4 players. |
| Players see each other in different places | Each player aligned to a different reference. Everyone should scan the same marker; align again if needed. |
| Game stutters on 8 players | Use a 5 GHz router, pick the fastest phone as host, keep 5 x 5 m field, reduce graphics quality in Settings. |
