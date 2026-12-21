using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Offgrid.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>Small angle helpers shared by the multiplayer views.</summary>
    public static class NetUtil
    {
        public static float NormalizeAngle(float degrees)
        {
            while (degrees > 180f) degrees -= 360f;
            while (degrees < -180f) degrees += 360f;
            return degrees;
        }

        public static float LerpAngle(float from, float to, float t)
        {
            return from + NormalizeAngle(to - from) * Mathf.Clamp01(t);
        }
    }

    public enum MpState
    {
        Offline = 0,
        Browsing = 1,
        Connecting = 2,
        InLobby = 3,
        InMatch = 4,
        PostMatch = 5,
        Failed = 6
    }

    /// <summary>
    /// LAN multiplayer session: hosting, discovery, manual join, lobby, shared AR alignment and the
    /// host-authoritative match simulation for TDM (4v4), FFA (up to 8), Capture the Zone, Co-op Zombie
    /// Survival, the endless 4-player Zombie Horde mode and Co-op Missions. Transport is Unity Transport on port 7777. Discovery is separate.
    /// </summary>
    public sealed class MultiplayerSession : MonoBehaviour
    {
        public const int ProtocolVersion = 1;
        public const int DefaultPort = 7777;
        public const int MaxPlayers = 8;
        public const int TeamSize = 4;
        public const int TdmKillTarget = 30;
        public const int FfaKillTarget = 20;
        public const int ZonePointTarget = 150;
        public const int CoopSurvivalWaves = 10;
        public const int CoopMissionScoreTarget = 3000;
        public const float RoundSeconds = 300f;
        public const float RespawnSeconds = 3.5f;
        public const int MaxConcurrentEnemies = 10;
        /// <summary>Zombie Horde: up to 16 zombies alive at the same time (4 players share the horde).</summary>
        public const int HordeMaxConcurrentEnemies = 16;
        /// <summary>Zombie Horde: seconds between zombie spawns inside a level.</summary>
        public const float HordeSpawnSpacing = 0.3f;
        /// <summary>Seconds after a mid-match connection loss in which the player can rejoin the same slot.</summary>
        public const float RejoinWindowSeconds = 45f;
        private const ulong HostClientId = 0UL;
        private const ulong Nobody = ulong.MaxValue;

        public static MultiplayerSession I { get; private set; }

        public MpState State { get; private set; }
        public string StatusMessage { get; private set; }
        public string RoomCode { get; private set; }
        public string RoomName { get; private set; }
        public bool IsHost { get; private set; }
        public bool InMatch { get; private set; }
        public bool LocalCombatActive { get; private set; }
        public LobbySnapshot Snapshot { get; private set; }
        public List<DiscoveredRoom> Rooms { get; private set; }
        public string LocalAddressDisplay { get; private set; }
        public string LastError { get; private set; }
        public string LastJoinAddress { get; private set; }
        public float MatchTimeLeft { get; private set; }
        public string MatchObjectiveText { get; private set; }
        public bool DiscoveryUnsupported { get; private set; }
        public event Action OnStateChanged;

        private GameApp _app;
        private LanDiscovery _discovery;
        private NetworkManager _nm;
        private UnityTransport _transport;
        private LobbyNet _lobby;
        private bool _lobbySubscribed;
        private NetPlayer _localNetPlayer;
        private readonly Dictionary<ulong, NetPlayer> _netPlayers = new Dictionary<ulong, NetPlayer>();
        private readonly Dictionary<ulong, PendingJoin> _pendingJoins = new Dictionary<ulong, PendingJoin>();
        private readonly Dictionary<ulong, RemotePlayerView> _remoteViews = new Dictionary<ulong, RemotePlayerView>();
        private readonly Dictionary<NetEnemy, NetEnemyView> _enemyViews = new Dictionary<NetEnemy, NetEnemyView>();
        private Transform _viewRoot;
        private float _poseTimer;
        private float _snapTimer;
        private float _connectTimer;
        private float _objectiveTimer;
        private bool _leaving;
        private bool _suppressEnemyFx;
        private string _localName = "Operator";
        private int _hostPort = DefaultPort;

        // ---- lobby config (host authoritative)
        private GameMode _lobbyMode = GameMode.TeamDeathmatch;
        private int _lobbyDifficulty;
        private float _lobbyFieldW = Battlefield.DefaultSmallMpSize;
        private float _lobbyFieldD = Battlefield.DefaultSmallMpSize;
        private bool _postMatch;

        /// <summary>Approved connection that has not spawned its NetPlayer yet. A rejoin entry reclaims a disconnected match slot.</summary>
        private sealed class PendingJoin
        {
            public string Name = "Operator";
            public string PlayerKey = "";
            public bool Rejoin;
            public ulong RejoinSlotId;
        }

        // ---- host match simulation
        // Match state (InMatch, Alive, Health, Score, Kills, Deaths, ...) comes from the Core rules class
        // HostPlayerMatchState. The fields below are room state and stay across rematches.
        private sealed class SimPlayer : HostPlayerMatchState
        {
            public ulong ClientId;
            public string Name = "Operator";
            /// <summary>Profile id (or name when there is no profile id) used to match a reconnecting player to this slot.</summary>
            public string PlayerKey = "";
            /// <summary>True while the player is away after a connection loss inside the rejoin window.</summary>
            public bool Disconnected;
            /// <summary>Match time (seconds) until which a disconnected player can rejoin this slot.</summary>
            public float RejoinUntil;
            /// <summary>Alive state saved at disconnect and restored on rejoin.</summary>
            public bool AliveBeforeDisconnect;
            public int Team;
            public bool Ready;
            public bool AlignReady;
            public float AlignQuality;
            public Vector3 Pos;
            public float Yaw;
            public NetPlayer Net;
        }

        private sealed class SimEnemy
        {
            public NetEnemy Net;
            public EnemyDef Def;
            public Vector3 Pos;
            public float Health;
            public float MaxHealth;
            public float Speed;
            public float Damage;
            public float HitRadius;
            public bool Rusher;
            public float StunUntil;
            public float NextAttackAt;
            public int BurstLeft;
            public float NextBurstAt;
            public float OrbitDir = 1f;
            public float Phase;
            public float Age;
            public float RetreatUntil;
            public float Hover;
        }

        private sealed class SimProjectile
        {
            public Vector3 Pos;
            public Vector3 Dir;
            public float Speed;
            public float Damage;
            public float Life;
        }

        private sealed class SimDevice
        {
            public EquipmentDef Def;
            public Vector3 Pos;
            public ulong Owner;
            public int Team;
            public float DetonateAt;
            public float ArmedAt;
            public bool Mine;
        }

        private sealed class SimShield
        {
            public Vector3 Pos;
            public float Radius;
            public float Health;
            public int Team;
            public ulong Owner;
            public float ExpireAt;
        }

        private sealed class SimSmoke
        {
            public Vector3 Pos;
            public float Radius;
            public float ExpireAt;
        }

        private readonly Dictionary<ulong, SimPlayer> _sim = new Dictionary<ulong, SimPlayer>();
        private readonly List<ulong> _simOrder = new List<ulong>();
        private readonly List<SimEnemy> _simEnemies = new List<SimEnemy>();
        private readonly List<SimProjectile> _simProjectiles = new List<SimProjectile>();
        private readonly List<SimDevice> _simDevices = new List<SimDevice>();
        private readonly List<SimShield> _simShields = new List<SimShield>();
        private readonly List<SimSmoke> _simSmokes = new List<SimSmoke>();
        private readonly List<EnemyType> _spawnQueue = new List<EnemyType>();

        private bool _matchActive;
        private string _matchId = "";
        private GameMode _matchMode = GameMode.TeamDeathmatch;
        private int _matchDifficulty;
        private float _matchFieldW = 5f;
        private float _matchFieldD = 5f;
        private float _matchElapsed;
        private float _roundTimeLeft;
        private int _wave;
        private bool _waveActive;
        private float _spawnTimer;
        private float _interWaveTimer;
        private int _wavesCleared;
        private int _spawnedCounter;
        private int _zoneHolder = -1;
        private float _zoneProgress;
        private float _zonePoints0;
        private float _zonePoints1;
        private bool _coopMissionObjectiveMode;

        // ------------------------------------------------------------------ setup

        public void Init(GameApp app)
        {
            I = this;
            _app = app;
            Rooms = new List<DiscoveredRoom>();
            Snapshot = new LobbySnapshot();
            State = MpState.Offline;
            var rootGo = new GameObject("NetViews");
            rootGo.transform.SetParent(transform, false);
            _viewRoot = rootGo.transform;
        }

        private void OnDestroy()
        {
            Leave();
            if (I == this) I = null;
        }

        private void Raise()
        {
            if (OnStateChanged != null) OnStateChanged();
        }

        private void SetState(MpState state, string message)
        {
            State = state;
            StatusMessage = message ?? "";
            Raise();
        }

        private static string SafeName(string raw)
        {
            string name = SaveValidator.SanitizeUsername(raw, "0000");
            if (name.Length > 16) name = name.Substring(0, 16);
            return name;
        }

        private static bool IsPvpMode(GameMode mode)
        {
            return GameModeRules.IsPvp(mode);
        }

        private static bool IsCoopMode(GameMode mode)
        {
            return GameModeRules.IsCoop(mode);
        }

        public static bool IsMultiplayerMode(GameMode mode)
        {
            return GameModeRules.IsMultiplayer(mode);
        }

        public static bool UsesTeams(GameMode mode)
        {
            return GameModeRules.UsesTeams(mode);
        }

        /// <summary>Room capacity for a mode: 4 players in Zombie Horde (1 host + 3 clients), 8 in the other multiplayer modes.</summary>
        public static int MaxPlayersForMode(GameMode mode)
        {
            return GameModeRules.MaxPlayers(mode);
        }

        public static string ModeDisplayName(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.TeamDeathmatch: return "Team Deathmatch (4 v 4)";
                case GameMode.FreeForAll: return "Free For All";
                case GameMode.CoopZombieSurvival: return "Zombie / Drone Survival";
                case GameMode.CoopZombieHorde: return "Zombie Horde (4 players, endless)";
                case GameMode.CoopMission: return "Cooperative Mission";
                case GameMode.CaptureTheZone: return "Capture The Zone";
            }
            return mode.ToString();
        }

        private static string MakeRoomCode()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var rng = new System.Random();
            var sb = new StringBuilder();
            for (int i = 0; i < 4; i++) sb.Append(alphabet[rng.Next(alphabet.Length)]);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ discovery

        public void StartBrowsing()
        {
            if (State == MpState.InLobby || State == MpState.InMatch || State == MpState.Connecting) return;
            StopDiscovery();
            _discovery = new LanDiscovery();
            string error;
            if (_discovery.StartBrowsing(out error))
            {
                DiscoveryUnsupported = false;
                SetState(MpState.Browsing, "Searching for rooms on your local network...");
            }
            else
            {
                DiscoveryUnsupported = true;
                SetState(MpState.Browsing, "Automatic search is not available here. Join with the host IP address below. (" + error + ")");
            }
        }

        public void StopDiscovery()
        {
            if (_discovery != null)
            {
                _discovery.Stop();
                _discovery.Dispose();
                _discovery = null;
            }
            Rooms.Clear();
        }

        public DiscoveredRoom FindRoomByCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            string wanted = code.Trim().ToUpperInvariant();
            for (int i = 0; i < Rooms.Count; i++)
            {
                if ((Rooms[i].RoomCode ?? "").ToUpperInvariant() == wanted) return Rooms[i];
            }
            return null;
        }

        // ------------------------------------------------------------------ hosting

        public bool HostRoom(string roomName, GameMode mode, int difficulty, float fieldWidth, float fieldDepth, out string error)
        {
            error = "";
            Leave();
            if (_app == null || _app.Save == null) { error = "Game is not ready."; return false; }
            if (!IsMultiplayerMode(mode)) { error = "This mode is single-player only."; return false; }
            _localName = SafeName(_app.Save.Profile.Username);
            _lobbyMode = mode;
            _lobbyDifficulty = Mathf.Clamp(difficulty, 0, 2);
            _lobbyFieldW = Mathf.Clamp(fieldWidth, Battlefield.MinSize, Battlefield.MaxSize);
            _lobbyFieldD = Mathf.Clamp(fieldDepth, Battlefield.MinSize, Battlefield.MaxSize);
            RoomCode = MakeRoomCode();
            RoomName = string.IsNullOrEmpty(roomName) ? _localName + "'s Room" : roomName;
            _hostPort = DefaultPort;
            EnsureNetwork();

            _transport.SetConnectionData("127.0.0.1", (ushort)_hostPort, "0.0.0.0");
            if (!_nm.StartHost())
            {
                error = "Could not start the host on port " + _hostPort + ".";
                FailSession(error);
                return false;
            }
            IsHost = true;
            _leaving = false;
            _postMatch = false;

            var lobbyGo = new GameObject("LobbyNet");
            lobbyGo.transform.SetParent(transform, false);
            var lobbyNo = lobbyGo.AddComponent<NetworkObject>();
            _lobby = lobbyGo.AddComponent<LobbyNet>();
            lobbyNo.Spawn();
            SubscribeLobby();
            SpawnNetPlayer(HostClientId);

            LocalAddressDisplay = LanDiscovery.GetLocalIPv4();
            if (string.IsNullOrEmpty(LocalAddressDisplay)) LocalAddressDisplay = "127.0.0.1";

            // Discovery is optional: the room still works by manual IP join if the beacon fails.
            _discovery = new LanDiscovery();
            string beaconError;
            if (_discovery.StartHostBeacon(BuildAnnounce, out beaconError))
            {
                StatusMessage = "Room open. Players can find it or join " + LocalAddressDisplay + ":" + _hostPort;
            }
            else
            {
                StatusMessage = "Room open (LAN beacon off). Players join with " + LocalAddressDisplay + ":" + _hostPort;
            }
            State = MpState.InLobby;
            BroadcastSnapshot();
            Raise();
            return true;
        }

        private DiscoveredRoom BuildAnnounce()
        {
            if (_app == null || _app.Save == null) return null;
            return new DiscoveredRoom
            {
                RoomCode = RoomCode,
                RoomName = RoomName,
                HostName = _localName,
                Port = _hostPort,
                Mode = (int)_lobbyMode,
                Difficulty = _lobbyDifficulty,
                Players = _sim.Count,
                MaxPlayers = MaxPlayersForMode(_lobbyMode),
                FieldWidth = _lobbyFieldW,
                FieldDepth = _lobbyFieldD
            };
        }

        // ------------------------------------------------------------------ joining

        public bool JoinRoom(string address, ushort port, out string error)
        {
            error = "";
            if (_app == null) { error = "Game is not ready."; return false; }
            string host = (address ?? "").Trim();
            if (host.Length == 0) { error = "Enter the host IP address."; return false; }
            if (port == 0) port = (ushort)DefaultPort;
            // Allow "ip:port" in one field.
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf('.') >= 0)
            {
                string portPart = host.Substring(colon + 1);
                ushort parsedPort;
                if (ushort.TryParse(portPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedPort))
                {
                    port = parsedPort;
                    host = host.Substring(0, colon);
                }
            }
            Leave();
            _localName = SafeName(_app.Save.Profile.Username);
            LastJoinAddress = host + ":" + port;
            EnsureNetwork();
            var join = new JoinRequest { Name = _localName, PlayerId = _app.Save.Profile.PlayerId ?? "", ProtocolVersion = ProtocolVersion };
            _nm.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(Json.Serialize(join));
            _transport.SetConnectionData(host, port, null);
            IsHost = false;
            _leaving = false;
            _connectTimer = 0f;
            if (!_nm.StartClient())
            {
                error = "Could not start the network client.";
                FailSession(error);
                return false;
            }
            State = MpState.Connecting;
            StatusMessage = "Connecting to " + host + ":" + port + "...";
            Raise();
            return true;
        }

        // ------------------------------------------------------------------ leaving / failures

        public void Leave()
        {
            _leaving = true;
            StopDiscovery();
            CleanupViews();
            UnhookLobby();
            _lobby = null;
            _lobbySubscribed = false;
            if (_nm != null && _nm.IsListening)
            {
                try { _nm.Shutdown(); } catch (Exception) { }
            }
            if (_app != null)
            {
                if (_app.Weapons != null) _app.Weapons.ShotObserver = null;
                if (_app.PlayerCombat != null && _app.PlayerCombat.ExternalDamageGate != null) _app.PlayerCombat.ExternalDamageGate = null;
            }
            ResetFields();
            State = MpState.Offline;
            StatusMessage = "";
            _leaving = false;
            Raise();
        }

        private void FailSession(string error)
        {
            if (State == MpState.Failed) return;
            bool wasInMatch = State == MpState.InMatch;
            string message = error ?? "Connection failed.";
            if (wasInMatch) message = "Connection lost. Press RECONNECT within " + Mathf.RoundToInt(RejoinWindowSeconds) + " seconds to rejoin the match with your score and position.";
            LastError = message;
            _leaving = true;
            StopDiscovery();
            CleanupViews();
            UnhookLobby();
            _lobby = null;
            _lobbySubscribed = false;
            if (_nm != null && _nm.IsListening)
            {
                try { _nm.Shutdown(); } catch (Exception) { }
            }
            if (_app != null && _app.Weapons != null) _app.Weapons.ShotObserver = null;
            if (_app != null && _app.PlayerCombat != null && _app.PlayerCombat.ExternalDamageGate != null) _app.PlayerCombat.ExternalDamageGate = null;
            ResetFields();
            State = MpState.Failed;
            StatusMessage = LastError;
            _leaving = false;
            if (wasInMatch && _app != null) _app.OnDisconnectedFromMatch(message);
            Raise();
        }

        private void ResetFields()
        {
            IsHost = false;
            InMatch = false;
            LocalCombatActive = false;
            _localNetPlayer = null;
            _netPlayers.Clear();
            _pendingJoins.Clear();
            _remoteViews.Clear();
            _sim.Clear();
            _simOrder.Clear();
            _simEnemies.Clear();
            _simProjectiles.Clear();
            _simDevices.Clear();
            _simShields.Clear();
            _simSmokes.Clear();
            _spawnQueue.Clear();
            _matchActive = false;
            _postMatch = false;
            _localAligned = false;
            _localAlignQuality = 0f;
            Snapshot = new LobbySnapshot();
            RoomCode = "";
            RoomName = "";
            MatchObjectiveText = "";
            MatchTimeLeft = 0f;
        }

        private bool _localAligned;
        private float _localAlignQuality;

        // ------------------------------------------------------------------ network manager

        private void EnsureNetwork()
        {
            if (_nm != null) return;
            var go = new GameObject("OffgridNetworkManager");
            go.transform.SetParent(transform, false);
            DontDestroyOnLoad(go);
            _transport = go.AddComponent<UnityTransport>();
            _nm = go.AddComponent<NetworkManager>();
            _nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = _transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                TickRate = 30,
                ConnectionData = new byte[0]
            };
            _nm.ConnectionApprovalCallback = OnConnectionApproval;
            _nm.OnClientConnectedCallback += OnClientConnected;
            _nm.OnClientDisconnectCallback += OnClientDisconnected;
            _nm.OnTransportFailure += OnTransportFailure;
            _nm.OnClientStopped += OnClientStopped;
        }

        private void OnConnectionApproval(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Pending = false;
            if (!IsHost)
            {
                response.Approved = false;
                response.Reason = "This device is not hosting a room.";
                return;
            }
            JoinRequest join = null;
            try
            {
                if (request.Payload != null && request.Payload.Length > 0)
                    join = Json.FromJson<JoinRequest>(Encoding.UTF8.GetString(request.Payload));
            }
            catch (Exception) { join = null; }
            if (join == null) join = new JoinRequest();
            if (join.ProtocolVersion != ProtocolVersion)
            {
                response.Approved = false;
                response.Reason = "Version mismatch. Both devices need the same game version.";
                return;
            }
            string key = PlayerKeyOf(join);
            if (_matchActive || _postMatch)
            {
                // Mid-match rejoin: a player who lost connection can come back into the same slot for a short time.
                ulong slotId = Nobody;
                SimPlayer slot = null;
                if (_matchActive) slot = FindRejoinSlot(key, out slotId);
                if (slot == null)
                {
                    response.Approved = false;
                    response.Reason = _matchActive ? "A match is in progress. Try again when the room returns to the lobby." : "The match just ended. Try again when the room returns to the lobby.";
                    return;
                }
                response.Approved = true;
                _pendingJoins[request.ClientNetworkId] = new PendingJoin { Name = slot.Name, PlayerKey = slot.PlayerKey, Rejoin = true, RejoinSlotId = slotId };
                return;
            }
            // _pendingJoins counts clients that were approved but have not spawned their NetPlayer yet.
            // Without it, several clients joining at the same moment could all pass the cap check (Core rules).
            string fullReason;
            if (!HostMatchRules.CanJoin(_lobbyMode, _sim.Count, _pendingJoins.Count, _netPlayers.Count, out fullReason))
            {
                response.Approved = false;
                response.Reason = fullReason;
                return;
            }
            response.Approved = true;
            _pendingJoins[request.ClientNetworkId] = new PendingJoin { Name = SafeName(join.Name), PlayerKey = key };
        }

        private void OnClientConnected(ulong clientId)
        {
            if (IsHost)
            {
                if (clientId == HostClientId) return;
                if (!_netPlayers.ContainsKey(clientId)) SpawnNetPlayer(clientId);
            }
            else
            {
                StatusMessage = "Connected. Waiting for lobby data...";
                Raise();
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (_leaving) return;
            if (IsHost)
            {
                _pendingJoins.Remove(clientId);
                HostHandleConnectionLost(clientId);
            }
            else
            {
                LastError = "The connection to the host was lost.";
                FailSession(LastError);
            }
        }

        private void OnTransportFailure()
        {
            if (_leaving) return;
            FailSession(State == MpState.Connecting ? "Could not reach the host. Check the IP address and the Wi-Fi / hotspot." : "Network transport failed.");
        }

        private void OnClientStopped(bool wasHost)
        {
            if (_leaving || IsHost) return;
            if (State == MpState.Connecting) FailSession("Connection refused or timed out. The room may be full or a match is running.");
            else if (State == MpState.InLobby || State == MpState.InMatch) FailSession("Disconnected from the host.");
            else if (State == MpState.PostMatch) FailSession("The host closed the room.");
        }

        private void SpawnNetPlayer(ulong clientId)
        {
            var go = new GameObject("NetPlayer_" + clientId);
            go.transform.SetParent(transform, false);
            var no = go.AddComponent<NetworkObject>();
            var np = go.AddComponent<NetPlayer>();
            no.SpawnWithOwnership(clientId);
        }

        private void SubscribeLobby()
        {
            if (_lobby == null || _lobbySubscribed) return;
            _lobby.LobbySnapshotReceived += OnLobbySnapshotReceived;
            _lobby.MatchEventReceived += HandleEvent;
            _lobby.MatchStartedReceived += OnMatchStartedReceived;
            _lobby.MatchEndedReceived += OnMatchEndedReceived;
            _lobbySubscribed = true;
        }

        private void UnhookLobby()
        {
            if (_lobby == null || !_lobbySubscribed) return;
            _lobby.LobbySnapshotReceived -= OnLobbySnapshotReceived;
            _lobby.MatchEventReceived -= HandleEvent;
            _lobby.MatchStartedReceived -= OnMatchStartedReceived;
            _lobby.MatchEndedReceived -= OnMatchEndedReceived;
            _lobbySubscribed = false;
        }

        // Called by network objects
        public void RegisterLobby(LobbyNet lobby)
        {
            _lobby = lobby;
            SubscribeLobby();
        }

        public void UnregisterLobby(LobbyNet lobby)
        {
            if (_lobby == lobby) { UnhookLobby(); _lobby = null; }
        }

        public void RegisterNetPlayer(NetPlayer np)
        {
            if (np == null) return;
            ulong id = np.OwnerClientId;
            _netPlayers[id] = np;
            if (np.IsOwner) _localNetPlayer = np;
            if (IsHost)
            {
                SimPlayer sp;
                if (!_sim.TryGetValue(id, out sp))
                {
                    string name = null;
                    string key = "";
                    PendingJoin pending = null;
                    bool hasPending = id != HostClientId && _pendingJoins.TryGetValue(id, out pending);
                    if (hasPending) _pendingJoins.Remove(id);
                    if (hasPending && pending.Rejoin)
                    {
                        if (RestoreRejoinSlot(id, pending, np))
                        {
                            // Restored into the old slot: same name, team, score, health, position and alignment.
                            Raise();
                            return;
                        }
                        if (_matchActive) return;
                    }
                    if (id == HostClientId) name = _localName;
                    else if (hasPending) { name = pending.Name; key = pending.PlayerKey; }
                    if (string.IsNullOrEmpty(name)) name = "Operator-" + id;
                    if (string.IsNullOrEmpty(key)) key = "name:" + SafeName(name).ToLowerInvariant();
                    sp = new SimPlayer { ClientId = id, Name = SafeName(name), PlayerKey = key };
                    _sim[id] = sp;
                    _simOrder.Add(id);
                }
                sp.Net = np;
                sp.Team = AutoAssignTeam(sp);
                np.Team.Value = sp.Team;
                np.Ready.Value = 0;
                np.AlignmentReady.Value = 0;
                np.Health.Value = 100;
                np.MaxHealth.Value = 100;
                np.Alive.Value = 1;
                np.Score.Value = 0;
                np.Eliminations.Value = 0;
                np.Deaths.Value = 0;
                if (!_matchActive && State != MpState.InLobby && State != MpState.PostMatch) State = MpState.InLobby;
                BroadcastSnapshot();
            }
            Raise();
        }

        public void UnregisterNetPlayer(NetPlayer np)
        {
            if (np == null) return;
            ulong id = np.OwnerClientId;
            NetPlayer current;
            if (_netPlayers.TryGetValue(id, out current) && current == np) _netPlayers.Remove(id);
            if (_localNetPlayer == np) _localNetPlayer = null;
            RemotePlayerView view;
            if (_remoteViews.TryGetValue(id, out view) && view != null) Destroy(view.gameObject);
            _remoteViews.Remove(id);
            if (IsHost && !_leaving) HostHandleConnectionLost(id);
        }

        public void RegisterNetEnemy(NetEnemy net)
        {
            if (net == null || _app == null || _enemyViews.ContainsKey(net)) return;
            EnemyDef def = FindEnemyByType(net.EnemyTypeIndex.Value);
            var go = new GameObject("NetEnemyView");
            go.transform.SetParent(_viewRoot, false);
            var view = go.AddComponent<NetEnemyView>();
            view.Bind(_app, net, def, net.Pos.Value, net.Yaw.Value);
            _enemyViews[net] = view;
        }

        public void UnregisterNetEnemy(NetEnemy net)
        {
            if (net == null) return;
            NetEnemyView view;
            if (_enemyViews.TryGetValue(net, out view))
            {
                _enemyViews.Remove(net);
                if (view != null)
                {
                    if (_suppressEnemyFx) view.SuppressFx();
                    Destroy(view.gameObject);
                }
            }
        }

        private EnemyDef FindEnemyByType(int typeIndex)
        {
            if (_app == null || _app.Catalog == null) return null;
            for (int i = 0; i < _app.Catalog.Enemies.Count; i++)
            {
                if ((int)_app.Catalog.Enemies[i].Type == typeIndex) return _app.Catalog.Enemies[i];
            }
            return _app.Catalog.Enemies.Count > 0 ? _app.Catalog.Enemies[0] : null;
        }

        private void CleanupViews()
        {
            _suppressEnemyFx = true;
            foreach (KeyValuePair<NetEnemy, NetEnemyView> kv in _enemyViews)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _enemyViews.Clear();
            foreach (KeyValuePair<ulong, RemotePlayerView> kv in _remoteViews)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _remoteViews.Clear();
            _suppressEnemyFx = false;
        }

        // ------------------------------------------------------------------ lobby requests

        private void SendRequest(string request)
        {
            if (_lobby != null && !IsHost) _lobby.ClientRequestServerRpc(request);
        }

        public void RequestSetReady(bool ready)
        {
            if (IsHost) HostSetReady(HostClientId, ready);
            else SendRequest("ready:" + (ready ? "1" : "0"));
        }

        public void RequestSetTeam(int team)
        {
            if (IsHost) HostSetTeam(HostClientId, team);
            else SendRequest("team:" + team);
        }

        public void RequestAlignment(float quality, bool ready)
        {
            _localAligned = true;
            _localAlignQuality = Mathf.Clamp01(quality);
            if (IsHost) HostSetAlignment(HostClientId, _localAlignQuality, ready);
            else SendRequest("align:" + _localAlignQuality.ToString("0.###", CultureInfo.InvariantCulture) + ":" + (ready ? "1" : "0"));
        }

        public bool LocalAligned { get { return _localAligned; } }
        public float LocalAlignQuality { get { return _localAlignQuality; } }

        public void RequestStartMatch()
        {
            if (IsHost) HostStartMatch();
        }

        /// <summary>
        /// Asks the room to go back to the lobby after a match so the group can play again. The host moves
        /// every player back. The connection, READY state and battlefield alignment are kept, so nobody
        /// needs to host, join or align again.
        /// </summary>
        public void RequestReturnToLobby()
        {
            if (State != MpState.PostMatch) return;
            if (IsHost) HostReturnToLobby();
            else SendRequest("lobby");
        }

        public void RequestLeave()
        {
            Leave();
        }

        public void HandleClientRequest(ulong clientId, string request)
        {
            if (!IsHost || string.IsNullOrEmpty(request)) return;
            if (request.StartsWith("ready:", StringComparison.Ordinal)) HostSetReady(clientId, request.EndsWith("1", StringComparison.Ordinal));
            else if (request.StartsWith("team:", StringComparison.Ordinal))
            {
                int team;
                int.TryParse(request.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out team);
                HostSetTeam(clientId, team);
            }
            else if (request.StartsWith("align:", StringComparison.Ordinal))
            {
                string[] parts = request.Substring(6).Split(':');
                float quality = 0f;
                if (parts.Length > 0) float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out quality);
                bool ready = parts.Length > 1 && parts[1] == "1";
                HostSetAlignment(clientId, quality, ready);
            }
            else if (request == "lobby") HostReturnToLobby();
        }

        private int AutoAssignTeam(SimPlayer sp)
        {
            if (!UsesTeams(_lobbyMode)) return 0;
            int count0 = 0, count1 = 0;
            foreach (ulong id in _simOrder)
            {
                SimPlayer other = _sim[id];
                if (other == sp) continue;
                if (other.Team == 0) count0++; else count1++;
            }
            if (count0 < count1 && count0 < TeamSize) return 0;
            if (count1 < count0 && count1 < TeamSize) return 1;
            if (count0 <= count1) return count0 < TeamSize ? 0 : 1;
            return count1 < TeamSize ? 1 : 0;
        }

        private void HostSetReady(ulong clientId, bool ready)
        {
            SimPlayer sp;
            if (!_sim.TryGetValue(clientId, out sp) || _matchActive) return;
            sp.Ready = ready;
            if (sp.Net != null) sp.Net.Ready.Value = ready ? 1 : 0;
            BroadcastSnapshot();
        }

        private void HostSetTeam(ulong clientId, int team)
        {
            SimPlayer sp;
            if (!_sim.TryGetValue(clientId, out sp) || _matchActive) return;
            if (!UsesTeams(_lobbyMode)) return;
            if (team != 0 && team != 1) return;
            int count = 0;
            foreach (ulong id in _simOrder)
            {
                SimPlayer other = _sim[id];
                if (other != sp && other.Team == team) count++;
            }
            if (count >= TeamSize) return;
            sp.Team = team;
            if (sp.Net != null) sp.Net.Team.Value = team;
            BroadcastSnapshot();
        }

        private void HostSetAlignment(ulong clientId, float quality, bool ready)
        {
            SimPlayer sp;
            if (!_sim.TryGetValue(clientId, out sp)) return;
            sp.AlignQuality = Mathf.Clamp01(quality);
            sp.AlignReady = ready;
            if (sp.Net != null)
            {
                sp.Net.AlignmentQuality.Value = sp.AlignQuality;
                sp.Net.AlignmentReady.Value = ready ? 1 : 0;
            }
            BroadcastSnapshot();
        }

        private void RemoveSimPlayer(ulong clientId)
        {
            SimPlayer sp;
            if (!_sim.TryGetValue(clientId, out sp)) return;
            bool wasInMatch = sp.InMatch && _matchActive;
            _sim.Remove(clientId);
            _simOrder.Remove(clientId);
            if (wasInMatch)
            {
                PushEventAll(new NetEvent { Kind = "kill", Text = sp.Name + " left the match." });
                if (IsPvpMode(_matchMode) && _matchMode != GameMode.FreeForAll) CheckPvpWin();
                CheckCoopFail();
            }
            BroadcastSnapshot();
        }

        /// <summary>
        /// Host: a client connection closed. During a match the slot stays open for a short rejoin window
        /// (same name, team, score, health, position and alignment); after that the player is removed.
        /// </summary>
        private void HostHandleConnectionLost(ulong clientId)
        {
            _netPlayers.Remove(clientId);
            SimPlayer sp;
            if (!_sim.TryGetValue(clientId, out sp)) return;
            if (sp.Disconnected) return;
            if (_matchActive && sp.InMatch)
            {
                sp.Disconnected = true;
                sp.Net = null;
                sp.AliveBeforeDisconnect = sp.Alive;
                sp.Alive = false;
                sp.RejoinUntil = _matchElapsed + RejoinWindowSeconds;
                // The match keeps running. The player is not a target while away and comes back on rejoin (or is removed on expiry).
                PushEventAll(new NetEvent { Kind = "kill", Text = sp.Name + " lost connection. Rejoin window: " + Mathf.RoundToInt(RejoinWindowSeconds) + " s." });
                if (State != MpState.Offline) BroadcastSnapshot();
                return;
            }
            RemoveSimPlayer(clientId);
        }

        /// <summary>Host: removes disconnected slots whose rejoin window has ended.</summary>
        private void ExpireDisconnectedSlots()
        {
            for (int i = _simOrder.Count - 1; i >= 0; i--)
            {
                SimPlayer sp;
                if (!_sim.TryGetValue(_simOrder[i], out sp) || !sp.Disconnected) continue;
                if (_matchElapsed < sp.RejoinUntil) continue;
                ulong id = sp.ClientId;
                _sim.Remove(id);
                _simOrder.RemoveAt(i);
                if (sp.InMatch)
                {
                    PushEventAll(new NetEvent { Kind = "kill", Text = sp.Name + " left the match." });
                    if (IsPvpMode(_matchMode) && _matchMode != GameMode.FreeForAll) CheckPvpWin();
                    CheckCoopFail();
                    if (!_matchActive) return;
                }
                BroadcastSnapshot();
            }
        }

        /// <summary>Host: the disconnected slot owned by this player, if it exists and the rejoin window is still open.</summary>
        private SimPlayer FindRejoinSlot(string key, out ulong slotId)
        {
            slotId = Nobody;
            for (int i = 0; i < _simOrder.Count; i++)
            {
                SimPlayer sp;
                if (!_sim.TryGetValue(_simOrder[i], out sp)) continue;
                if (!sp.Disconnected || !sp.InMatch || _matchElapsed >= sp.RejoinUntil) continue;
                if (sp.PlayerKey != key) continue;
                if (RejoinAlreadyPending(sp.ClientId)) continue;
                slotId = sp.ClientId;
                return sp;
            }
            return null;
        }

        private bool RejoinAlreadyPending(ulong slotId)
        {
            foreach (KeyValuePair<ulong, PendingJoin> kv in _pendingJoins)
            {
                if (kv.Value != null && kv.Value.Rejoin && kv.Value.RejoinSlotId == slotId) return true;
            }
            return false;
        }

        private static string PlayerKeyOf(JoinRequest join)
        {
            if (join != null && !string.IsNullOrEmpty(join.PlayerId)) return "id:" + join.PlayerId;
            return "name:" + SafeName(join != null ? join.Name : "Operator").ToLowerInvariant();
        }

        /// <summary>
        /// Host: moves a disconnected slot to the reconnecting client's new connection. The player keeps the
        /// same name, team, score, kills, deaths, health, alive state, position, yaw and READY/ALIGN state.
        /// </summary>
        private bool RestoreRejoinSlot(ulong newClientId, PendingJoin pending, NetPlayer np)
        {
            SimPlayer sp;
            if (!_sim.TryGetValue(pending.RejoinSlotId, out sp) || !sp.Disconnected) return false;
            _sim.Remove(pending.RejoinSlotId);
            int index = _simOrder.IndexOf(pending.RejoinSlotId);
            if (index >= 0) _simOrder[index] = newClientId;
            else _simOrder.Add(newClientId);
            sp.ClientId = newClientId;
            sp.Disconnected = false;
            sp.Alive = sp.AliveBeforeDisconnect;
            sp.Net = np;
            // Devices, shields and mines placed by this player stay theirs after the reconnect.
            for (int i = 0; i < _simDevices.Count; i++) if (_simDevices[i].Owner == pending.RejoinSlotId) _simDevices[i].Owner = newClientId;
            for (int i = 0; i < _simShields.Count; i++) if (_simShields[i].Owner == pending.RejoinSlotId) _simShields[i].Owner = newClientId;
            _sim[newClientId] = sp;
            np.Team.Value = sp.Team;
            np.Ready.Value = sp.Ready ? 1 : 0;
            np.AlignmentReady.Value = sp.AlignReady ? 1 : 0;
            np.AlignmentQuality.Value = sp.AlignQuality;
            PushPlayerVars(sp);
            PushEventAll(new NetEvent { Kind = "kill", Text = sp.Name + " reconnected." });
            BroadcastSnapshot();
            SendMatchStartTo(newClientId);
            return true;
        }

        // ------------------------------------------------------------------ snapshots

        private LobbySnapshot BuildSnapshot()
        {
            var snap = new LobbySnapshot
            {
                RoomCode = RoomCode,
                RoomName = RoomName,
                HostName = _sim.ContainsKey(HostClientId) ? _sim[HostClientId].Name : _localName,
                Phase = _matchActive ? "match" : (_postMatch ? "postmatch" : "lobby"),
                Mode = _matchActive ? _matchMode : _lobbyMode,
                Difficulty = _matchActive ? _matchDifficulty : _lobbyDifficulty,
                FieldWidth = _matchActive ? _matchFieldW : _lobbyFieldW,
                FieldDepth = _matchActive ? _matchFieldD : _lobbyFieldD,
                MaxPlayers = MaxPlayersForMode(_matchActive ? _matchMode : _lobbyMode),
                Message = StatusMessage
            };
            for (int i = 0; i < _simOrder.Count; i++)
            {
                SimPlayer sp;
                if (!_sim.TryGetValue(_simOrder[i], out sp)) continue;
                snap.Players.Add(new LobbyPlayerInfo
                {
                    ClientId = sp.ClientId, Name = sp.Name, Team = sp.Team, Ready = sp.Ready, AlignReady = sp.AlignReady,
                    AlignQuality = sp.AlignQuality, Connected = !sp.Disconnected, InMatch = sp.InMatch,
                    Score = sp.Score, Eliminations = sp.Kills, Deaths = sp.Deaths
                });
            }
            return snap;
        }

        private void BroadcastSnapshot()
        {
            if (!IsHost) return;
            Snapshot = BuildSnapshot();
            string json = Json.Serialize(Snapshot);
            if (_lobby != null) _lobby.LobbySnapshotClientRpc(json);
            ApplySnapshotSideEffects();
            Raise();
        }

        private void OnLobbySnapshotReceived(string json)
        {
            LobbySnapshot snap = null;
            try { snap = Json.FromJson<LobbySnapshot>(json); } catch (Exception) { snap = null; }
            if (snap == null) return;
            Snapshot = snap;
            if (!IsHost)
            {
                if (snap.Phase == "lobby" && State == MpState.Connecting) StatusMessage = "";
                if (snap.Phase == "lobby" && State == MpState.PostMatch)
                {
                    // The host returned the room from the results screen to the lobby for a rematch.
                    State = MpState.InLobby;
                    StatusMessage = "Back in the lobby. Alignment is kept.";
                    if (_app != null) _app.OnReturnedToLobby();
                }
                else if (snap.Phase == "lobby" && State != MpState.InMatch && State != MpState.InLobby) State = MpState.InLobby;
            }
            ApplySnapshotSideEffects();
            Raise();
        }

        private void ApplySnapshotSideEffects()
        {
            if (_app == null || Snapshot == null) return;
            // Create or update remote-player bodies.
            for (int i = 0; i < Snapshot.Players.Count; i++)
            {
                LobbyPlayerInfo info = Snapshot.Players[i];
                if (info.ClientId == LocalClientId || !IsMultiplayerRunning || !info.Connected) continue;
                RemotePlayerView view;
                if (!_remoteViews.TryGetValue(info.ClientId, out view) || view == null)
                {
                    view = RemotePlayerView.Create(_app, _viewRoot, info.ClientId, info.Name);
                    _remoteViews[info.ClientId] = view;
                }
                view.SetTeam(Snapshot.Mode == GameMode.FreeForAll || !UsesTeams(Snapshot.Mode) ? -1 : info.Team, info.Name);
            }
        }

        private bool IsMultiplayerRunning
        {
            get { return State == MpState.InLobby || State == MpState.InMatch || State == MpState.PostMatch || State == MpState.Connecting; }
        }

        private ulong LocalClientId
        {
            get { return _nm != null ? _nm.LocalClientId : HostClientId; }
        }

        // ------------------------------------------------------------------ match start

        private bool CanHostStart(out string reason)
        {
            reason = "";
            if (_simOrder.Count == 0) { reason = "No players in the room."; return false; }
            for (int i = 0; i < _simOrder.Count; i++)
            {
                SimPlayer sp = _sim[_simOrder[i]];
                if (!sp.Ready) { reason = "Waiting for " + sp.Name + " to get ready."; return false; }
                if (!sp.AlignReady) { reason = "Waiting for " + sp.Name + " to align the battlefield."; return false; }
            }
            if (UsesTeams(_lobbyMode))
            {
                int count0 = 0, count1 = 0;
                for (int i = 0; i < _simOrder.Count; i++) { if (_sim[_simOrder[i]].Team == 0) count0++; else count1++; }
                if (count0 == 0 || count1 == 0) { reason = "Both teams need at least one player. Switch teams in the lobby."; return false; }
                if (count0 > TeamSize || count1 > TeamSize) { reason = "A team has more than 4 players."; return false; }
            }
            return true;
        }

        private void HostStartMatch()
        {
            if (!IsHost || _matchActive) return;
            string reason;
            if (!CanHostStart(out reason))
            {
                StatusMessage = reason;
                BroadcastSnapshot();
                return;
            }
            StatusMessage = "";
            _matchId = Guid.NewGuid().ToString("N");
            // Every match start is also a rematch reset (Core rules): the room keeps its mode, difficulty,
            // size, players, teams, READY and ALIGN state, while all match state starts fresh.
            HostMatchStart start = HostMatchRules.BeginMatch(_lobbyMode, _lobbyDifficulty, _matchId, RoundSeconds);
            _matchMode = start.Mode;
            _matchDifficulty = start.Difficulty;
            _matchFieldW = _lobbyFieldW;
            _matchFieldD = _lobbyFieldD;
            _matchActive = true;
            _matchElapsed = start.ElapsedSeconds;
            _wave = start.Wave;
            _wavesCleared = start.WavesCleared;
            _waveActive = start.WaveActive;
            _roundTimeLeft = start.RoundTimeLeft;
            _zoneHolder = start.ZoneHolder;
            _zoneProgress = start.ZoneProgress;
            _zonePoints0 = start.ZonePoints0;
            _zonePoints1 = start.ZonePoints1;
            _spawnedCounter = start.SpawnedCounter;
            _spawnQueue.Clear();
            _simEnemies.Clear();
            _simProjectiles.Clear();
            _simDevices.Clear();
            _simShields.Clear();
            _simSmokes.Clear();

            bool pvp = IsPvpMode(_matchMode);
            int[] teamSlots = new int[2];
            for (int i = 0; i < _simOrder.Count; i++)
            {
                SimPlayer sp = _sim[_simOrder[i]];
                HostMatchRules.ResetPlayerForMatch(sp);
                int slot = pvp ? teamSlots[Mathf.Clamp(sp.Team, 0, 1)]++ : i;
                sp.Pos = SpawnPoint(pvp ? sp.Team : -1, slot);
                Vector3 toCenter = (Vector3.zero - sp.Pos);
                toCenter.y = 0f;
                sp.Yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
                PushPlayerVars(sp);
            }

            if (IsCoopMode(_matchMode))
            {
                StartWave(1);
            }

            MultiplayerMatchConfig cfg = BuildMatchConfig();
            string json = Json.Serialize(cfg);
            if (_lobby != null) _lobby.MatchStartedClientRpc(json);
            BroadcastSnapshot();
            ApplyMatchStarted(cfg);
        }

        private MultiplayerMatchConfig BuildMatchConfig()
        {
            return new MultiplayerMatchConfig
            {
                MatchId = _matchId, Mode = _matchMode, Difficulty = _matchDifficulty, FieldWidth = _matchFieldW, FieldDepth = _matchFieldD,
                WaveCount = HostMatchRules.WaveCountFor(_matchMode, CoopSurvivalWaves),
                ObjectiveText = BuildObjectiveText()
            };
        }

        /// <summary>Host: sends the active match setup to one client (used for a mid-match rejoin).</summary>
        private void SendMatchStartTo(ulong clientId)
        {
            if (_lobby == null) return;
            var p = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new ulong[] { clientId } } };
            _lobby.MatchStartedClientRpc(Json.Serialize(BuildMatchConfig()), p);
        }

        private Vector3 SpawnPoint(int team, int slot)
        {
            float halfW = _matchFieldW * 0.5f;
            float halfD = _matchFieldD * 0.5f;
            float z = team == 0 ? -halfD + 0.7f : (team == 1 ? halfD - 0.7f : 0f);
            float spanX = Mathf.Max(0.5f, halfW - 0.8f);
            float x = 0f;
            if (team < 0) { float angle = slot * 1.9f; x = Mathf.Clamp(Mathf.Sin(angle) * spanX * 0.8f, -spanX, spanX); return new Vector3(x, 0f, Mathf.Clamp(Mathf.Cos(angle) * (halfD - 1.2f), -halfD + 0.7f, halfD - 0.7f)); }
            x = slot % 2 == 0 ? spanX * (0.35f + (slot / 2) * 0.55f) : -spanX * (0.35f + (slot / 2) * 0.55f);
            x = Mathf.Clamp(x, -spanX, spanX);
            return new Vector3(x, 0f, z);
        }

        private void OnMatchStartedReceived(string json)
        {
            if (IsHost) return;
            MultiplayerMatchConfig cfg = null;
            try { cfg = Json.FromJson<MultiplayerMatchConfig>(json); } catch (Exception) { cfg = null; }
            if (cfg == null) return;
            ApplyMatchStarted(cfg);
        }

        private void ApplyMatchStarted(MultiplayerMatchConfig cfg)
        {
            if (cfg == null || _app == null) return;
            _matchId = cfg.MatchId ?? "";
            _matchMode = cfg.Mode;
            _matchDifficulty = cfg.Difficulty;
            _matchFieldW = Mathf.Clamp(cfg.FieldWidth, Battlefield.MinSize, Battlefield.MaxSize);
            _matchFieldD = Mathf.Clamp(cfg.FieldDepth, Battlefield.MinSize, Battlefield.MaxSize);
            InMatch = true;
            LocalCombatActive = false;
            State = MpState.InMatch;
            MatchObjectiveText = cfg.ObjectiveText ?? "";
            MatchTimeLeft = HostMatchRules.RoundTimeFor(cfg.Mode, RoundSeconds);
            // A rejoining player already aligned the battlefield; the placed field is kept as it is.
            if (_app.Field != null && _app.Field.IsPlaced && !_localAligned)
            {
                _localAligned = true;
                _localAlignQuality = 0.5f;
            }
            _app.BeginMultiplayerMatch(cfg);
            if (_app.Weapons != null) _app.Weapons.ShotObserver = OnLocalShot;
            if (_app.PlayerCombat != null)
            {
                _app.PlayerCombat.ResetForMatch(100f);
                _app.PlayerCombat.ExternalDamageGate = delegate(float amount, DamageInfo info) { return InMatch; };
            }
            _objectiveTimer = 0f;
            Raise();
        }

        // ------------------------------------------------------------------ per-frame client side

        private void Update()
        {
            if (_discovery != null && State == MpState.Browsing) _discovery.CollectRooms(Rooms);
            if (State == MpState.Connecting)
            {
                _connectTimer += Time.unscaledDeltaTime;
                if (_connectTimer > 10f) FailSession("Connection timed out. Check that both devices are on the same network and the IP address is correct.");
                return;
            }
            if (IsHost) HostUpdate(Time.deltaTime);
            else ClientUpdate(Time.deltaTime);
        }

        private void SubmitLocalPose()
        {
            if (_app == null || _app.Field == null || !_app.Field.IsPlaced || _app.Rig == null) return;
            Vector3 local = _app.Field.WorldToLocal(_app.Rig.GroundPosition);
            float fieldYaw = _app.Field.Root != null ? _app.Field.Root.eulerAngles.y : 0f;
            float yaw = NetUtil.NormalizeAngle(_app.Rig.Yaw - fieldYaw);
            if (IsHost)
            {
                ServerHandlePose(LocalClientId, new Vector3(local.x, 0f, local.z), yaw);
            }
            else if (_localNetPlayer != null)
            {
                _localNetPlayer.SubmitPoseServerRpc(new Vector3(local.x, 0f, local.z), yaw);
            }
        }

        private void SyncLocalHealthFromNet()
        {
            if (_app == null || _app.PlayerCombat == null) return;
            if (_localNetPlayer == null) { LocalCombatActive = false; return; }
            float maxHp = Mathf.Max(1f, _localNetPlayer.MaxHealth.Value);
            float hp = _localNetPlayer.Health.Value;
            _app.PlayerCombat.SetHealthFromHost(hp, maxHp);
            LocalCombatActive = InMatch && _localNetPlayer.Alive.Value == 1 && hp > 0.01f;
        }

        private void UpdateRemoteViews()
        {
            foreach (KeyValuePair<ulong, RemotePlayerView> kv in _remoteViews)
            {
                NetPlayer np;
                if (kv.Value == null) continue;
                if (!_netPlayers.TryGetValue(kv.Key, out np) || np == null) { kv.Value.SetState(Vector3.zero, 0f, false, false); continue; }
                kv.Value.SetState(np.Pos.Value, np.Yaw.Value, np.Alive.Value == 1 && np.Health.Value > 0, false);
            }
        }

        private void ClientUpdate(float dt)
        {
            if (!InMatch) return;
            _poseTimer -= dt;
            if (_poseTimer <= 0f)
            {
                _poseTimer = 0.1f;
                SubmitLocalPose();
            }
            if (_localNetPlayer != null) SyncLocalHealthFromNet();
            UpdateRemoteViews();
        }

        private void HostUpdate(float dt)
        {
            if (State == MpState.Offline) return;
            _snapTimer -= dt;
            if (_snapTimer <= 0f && (State == MpState.InLobby || State == MpState.InMatch))
            {
                _snapTimer = 2f;
                BroadcastSnapshot();
            }
            if (!_matchActive)
            {
                if (InMatch || _localNetPlayer != null) UpdateRemoteViews();
                return;
            }
            _matchElapsed += dt;
            _poseTimer -= dt;
            if (_poseTimer <= 0f)
            {
                _poseTimer = 0.1f;
                SubmitLocalPose();
            }
            SimTick(dt);
            if (_localNetPlayer != null) SyncLocalHealthFromNet();
            UpdateRemoteViews();
        }

        // ------------------------------------------------------------------ host: pose and shooting

        public void ServerHandlePose(ulong clientId, Vector3 pos, float yaw)
        {
            if (!IsHost) return;
            SimPlayer sp;
            if (!_sim.TryGetValue(clientId, out sp)) return;
            float halfW = _matchFieldW * 0.5f;
            float halfD = _matchFieldD * 0.5f;
            pos.x = Mathf.Clamp(pos.x, -halfW + 0.25f, halfW - 0.25f);
            pos.z = Mathf.Clamp(pos.z, -halfD + 0.25f, halfD - 0.25f);
            sp.Pos = new Vector3(pos.x, 0f, pos.z);
            sp.Yaw = NetUtil.NormalizeAngle(yaw);
            if (sp.Net != null)
            {
                sp.Net.Pos.Value = sp.Pos;
                sp.Net.Yaw.Value = sp.Yaw;
            }
        }

        private void OnLocalShot(WeaponDef def, Vector3 worldOrigin, Vector3 worldDir)
        {
            if (!InMatch || def == null || _app == null || _app.Field == null || !_app.Field.IsPlaced) return;
            if (_localNetPlayer == null) return;
            Vector3 localOrigin = _app.Field.WorldToLocal(worldOrigin);
            Vector3 localDir = _app.Field.Root.InverseTransformDirection(worldDir).normalized;
            Vector3 origin = new Vector3(localOrigin.x, localOrigin.y, localOrigin.z);
            long hint = FindAimHint(LocalClientId, origin, localDir, def.Range);
            _localNetPlayer.FireServerRpc(origin, localDir, def.Id, hint);
        }

        /// <summary>Returns the hostile player nearest to the crosshair, or -1. Sent with each shot as a target hint.</summary>
        private long FindAimHint(ulong selfId, Vector3 origin, Vector3 dir, float range)
        {
            if (!IsPvpMode(_matchMode)) return -1;
            List<AimCandidate> candidates = BuildNetAimCandidates(selfId);
            if (candidates.Count == 0) return -1;
            TargetPick pick = TargetingMath.Pick(origin.x, origin.y, origin.z, dir.x, dir.y, dir.z, range, TargetingMath.LockRadius, candidates, -1);
            return pick.Hit ? pick.Id : -1;
        }

        /// <summary>
        /// Name of the hostile player under the crosshair that the next shot will hit, or "" when none.
        /// Uses the same aim test, lock radius and candidate list as the shot hint, so the HUD label matches
        /// the player that the host damages. Returns "" in solo and co-op modes.
        /// </summary>
        public string AimedPlayerName(Vector3 worldOrigin, Vector3 worldDir, float range)
        {
            if (!InMatch || !IsPvpMode(_matchMode) || _app == null || _app.Field == null || !_app.Field.IsPlaced) return "";
            if (_localNetPlayer == null || _app.Field.Root == null) return "";
            Vector3 localOrigin = _app.Field.WorldToLocal(worldOrigin);
            Vector3 localDir = _app.Field.Root.InverseTransformDirection(worldDir).normalized;
            Vector3 origin = new Vector3(localOrigin.x, localOrigin.y, localOrigin.z);
            long hint = FindAimHint(LocalClientId, origin, localDir, range);
            if (hint < 0) return "";
            return PlayerNameById((ulong)hint);
        }

        /// <summary>
        /// Name of the cooperative enemy drone under the crosshair that the next shot will hit, or "" when none.
        /// Uses the same sphere test, hit radius, range and match-local coordinates as the host co-op shot test,
        /// so the HUD label matches the drone that the host damages. Returns "" outside co-op matches.
        /// </summary>
        public string AimedDroneName(Vector3 worldOrigin, Vector3 worldDir, float range)
        {
            if (!InMatch || !IsCoopMode(_matchMode) || _app == null || _app.Field == null || !_app.Field.IsPlaced) return "";
            if (_app.Field.Root == null) return "";
            Vector3 localOrigin = _app.Field.WorldToLocal(worldOrigin);
            Vector3 localDir = _app.Field.Root.InverseTransformDirection(worldDir);
            float len = localDir.magnitude;
            if (len < 0.0001f) return "";
            Vector3 origin = new Vector3(localOrigin.x, localOrigin.y, localOrigin.z);
            Vector3 dir = localDir / len;

            EnemyDef bestDef = null;
            float bestT = range;
            float t;
            if (IsHost)
            {
                // Host: the same enemy list and sphere test that ServerHandleFire uses for co-op pellets.
                for (int i = 0; i < _simEnemies.Count; i++)
                {
                    SimEnemy e = _simEnemies[i];
                    if (e == null || e.Def == null || e.Health <= 0.01f) continue;
                    if (RaySphere(origin, dir, e.Pos, e.HitRadius, bestT, out t)) { bestT = t; bestDef = e.Def; }
                }
            }
            else
            {
                // Client: the latest replicated host state of each living drone.
                foreach (KeyValuePair<NetEnemy, NetEnemyView> kv in _enemyViews)
                {
                    NetEnemy ne = kv.Key;
                    if (ne == null || !ne.IsSpawned || ne.Health.Value <= 0.01f) continue;
                    EnemyDef def = FindEnemyByType(ne.EnemyTypeIndex.Value);
                    if (def == null) continue;
                    if (RaySphere(origin, dir, ne.Pos.Value, CoopEnemyHitRadius(def), bestT, out t)) { bestT = t; bestDef = def; }
                }
            }
            return bestDef != null ? (bestDef.DisplayName ?? "") : "";
        }

        private string PlayerNameById(ulong id)
        {
            RemotePlayerView view;
            if (_remoteViews.TryGetValue(id, out view) && view != null && !string.IsNullOrEmpty(view.PlayerName)) return view.PlayerName;
            if (Snapshot != null && Snapshot.Players != null)
            {
                for (int i = 0; i < Snapshot.Players.Count; i++)
                {
                    LobbyPlayerInfo info = Snapshot.Players[i];
                    if (info != null && info.ClientId == id) return info.Name ?? "";
                }
            }
            SimPlayer sp;
            if (_sim.TryGetValue(id, out sp) && sp != null) return sp.Name ?? "";
            return "";
        }

        /// <summary>Hostile players from the replicated NetPlayer state. Works on the host and on every client.</summary>
        private List<AimCandidate> BuildNetAimCandidates(ulong selfId)
        {
            var list = new List<AimCandidate>();
            NetPlayer self = null;
            if (_localNetPlayer != null && _localNetPlayer.OwnerClientId == selfId) self = _localNetPlayer;
            else _netPlayers.TryGetValue(selfId, out self);
            int selfTeam = self != null ? self.Team.Value : 0;
            foreach (KeyValuePair<ulong, NetPlayer> kv in _netPlayers)
            {
                if (kv.Key == selfId || kv.Value == null) continue;
                NetPlayer np = kv.Value;
                if (np.Alive.Value != 1 || np.Health.Value <= 0) continue;
                if (_matchMode != GameMode.FreeForAll && np.Team.Value == selfTeam) continue;
                list.Add(new AimCandidate { Id = (long)kv.Key, X = np.Pos.Value.x, Y = 0f, Z = np.Pos.Value.z });
            }
            return list;
        }

        /// <summary>Hostile players from the authoritative host simulation.</summary>
        private List<AimCandidate> BuildSimAimCandidates(ulong selfId, SimPlayer shooter)
        {
            var list = new List<AimCandidate>();
            for (int i = 0; i < _simOrder.Count; i++)
            {
                SimPlayer sp;
                if (!_sim.TryGetValue(_simOrder[i], out sp)) continue;
                if (sp.ClientId == selfId || !sp.InMatch || !sp.Alive) continue;
                if (_matchMode != GameMode.FreeForAll && sp.Team == shooter.Team) continue;
                list.Add(new AimCandidate { Id = (long)sp.ClientId, X = sp.Pos.x, Y = 0f, Z = sp.Pos.z });
            }
            return list;
        }

        public void ServerHandleFire(ulong clientId, Vector3 origin, Vector3 direction, string weaponId, long targetHint)
        {
            if (!IsHost || !_matchActive) return;
            SimPlayer shooter;
            if (!_sim.TryGetValue(clientId, out shooter) || !shooter.Alive || !shooter.InMatch) return;
            if (_matchElapsed - shooter.LastFireAt < 0.045f) return;
            shooter.LastFireAt = _matchElapsed;
            WeaponDef def = _app != null && _app.Catalog != null ? _app.Catalog.FindWeapon(weaponId) : null;
            if (def == null && _app != null && _app.Catalog != null) def = _app.Catalog.FindWeapon(GameDefaults.DefaultPistolId);
            if (def == null) return;
            Vector3 aimDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            int pellets = Mathf.Max(1, def.Pellets);
            bool anyHit = false, anyKill = false;
            SimPlayer lastHitPlayer = null;

            // Choose the player under the crosshair once per shot (body axis test with the client hint).
            // All pellets of this shot go to that player, so two players close together never split the damage
            // and a pellet never hits a bystander instead of the aimed player.
            List<AimCandidate> pvpCandidates = null;
            SimPlayer lockedPlayer = null;
            float lockedAlong = 0f;
            if (IsPvpMode(_matchMode))
            {
                pvpCandidates = BuildSimAimCandidates(clientId, shooter);
                if (pvpCandidates.Count > 0)
                {
                    TargetPick lockPick = TargetingMath.Pick(origin.x, origin.y, origin.z, aimDir.x, aimDir.y, aimDir.z, def.Range, TargetingMath.LockRadius, pvpCandidates, targetHint);
                    SimPlayer found;
                    if (lockPick.Hit && lockPick.Id >= 0 && _sim.TryGetValue((ulong)lockPick.Id, out found) && found.Alive && found.InMatch)
                    {
                        lockedPlayer = found;
                        lockedAlong = Mathf.Clamp(lockPick.Along, 0f, def.Range);
                    }
                }
            }

            for (int p = 0; p < pellets; p++)
            {
                Vector3 pelletDir = aimDir;
                if (def.SpreadDegrees > 0.001f)
                {
                    float radius = Mathf.Tan(def.SpreadDegrees * Mathf.Deg2Rad);
                    Vector3 right = Vector3.Cross(Vector3.up, aimDir);
                    if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                    right = right.normalized;
                    Vector3 up = Vector3.Cross(aimDir, right);
                    pelletDir = (aimDir + right * UnityEngine.Random.Range(-radius, radius) + up * UnityEngine.Random.Range(-radius, radius)).normalized;
                }
                float bestT = def.Range;
                SimEnemy bestEnemy = null;
                SimPlayer bestPlayer = null;
                if (IsCoopMode(_matchMode))
                {
                    for (int i = 0; i < _simEnemies.Count; i++)
                    {
                        SimEnemy e = _simEnemies[i];
                        float t;
                        if (RaySphere(origin, pelletDir, e.Pos, e.HitRadius, bestT, out t)) { bestT = t; bestEnemy = e; }
                    }
                }
                if (pvpCandidates != null)
                {
                    if (lockedPlayer != null)
                    {
                        // Locked shot: every pellet hits the chosen player while that player is alive.
                        if (lockedPlayer.Alive) { bestPlayer = lockedPlayer; bestT = lockedAlong; }
                    }
                    else
                    {
                        // No player within the lock radius: each pellet picks the body nearest to its own line.
                        TargetPick pick = TargetingMath.Pick(origin.x, origin.y, origin.z, pelletDir.x, pelletDir.y, pelletDir.z, def.Range, TargetingMath.BodyRadius, pvpCandidates, -1);
                        SimPlayer found;
                        if (pick.Hit && pick.Id >= 0 && _sim.TryGetValue((ulong)pick.Id, out found) && found.Alive && found.InMatch)
                        {
                            bestPlayer = found;
                            bestT = Mathf.Clamp(pick.Along, 0f, def.Range);
                        }
                    }
                }
                Vector3 end = origin + pelletDir * bestT;
                if (bestEnemy != null)
                {
                    float dmg = CombatMath.EffectiveDamage(def, bestT);
                    bool wasAlive = bestEnemy.Health > 0.01f;
                    ApplyDamageToEnemy(bestEnemy, dmg, shooter);
                    anyHit = true;
                    if (wasAlive && bestEnemy.Health <= 0.01f) anyKill = true;
                }
                else if (bestPlayer != null)
                {
                    float dmg = CombatMath.EffectiveDamage(def, bestT);
                    ApplyDamageToPlayer(bestPlayer, dmg, shooter, true);
                    anyHit = true;
                    lastHitPlayer = bestPlayer;
                    if (!bestPlayer.Alive) anyKill = true;
                }
                if (p < 6)
                {
                    var shotEvent = new NetEvent { Kind = "shot", ClientId = clientId, Text = def.Id, X = origin.x, Y = origin.y, Z = origin.z, X2 = end.x, Y2 = end.y, Z2 = end.z };
                    SendEventExcept(shotEvent, clientId, clientId != HostClientId);
                }
                if (!_matchActive) break;
            }

            if (anyHit)
            {
                string victimName = lastHitPlayer != null ? lastHitPlayer.Name : "";
                if (clientId == HostClientId)
                {
                    if (_app != null && _app.Audio != null) _app.Audio.Play(anyKill ? SoundId.Kill : SoundId.Hit, anyKill ? 0.75f : 0.5f);
                    if (_app != null && _app.UI != null && _app.UI.Hud != null)
                    {
                        _app.UI.Hud.ShowHitMarker(anyKill);
                        if (victimName.Length > 0) _app.UI.Hud.ShowFeed((anyKill ? "ELIMINATED " : "HIT ") + victimName);
                    }
                }
                else if (shooter.Net != null)
                {
                    var target = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new ulong[] { clientId } } };
                    shooter.Net.HitFeedbackClientRpc(anyKill ? 1 : 0, victimName, target);
                }
            }
        }

        private static bool RaySphere(Vector3 origin, Vector3 dir, Vector3 center, float radius, float maxDist, out float t)
        {
            t = 0f;
            Vector3 oc = center - origin;
            float proj = Vector3.Dot(oc, dir);
            if (proj < 0f) return false;
            float d2 = oc.sqrMagnitude - proj * proj;
            float r2 = radius * radius;
            if (d2 > r2) return false;
            float thc = Mathf.Sqrt(r2 - d2);
            float tHit = proj - thc;
            if (tHit < 0f) tHit = proj + thc;
            if (tHit < 0f || tHit > maxDist) return false;
            t = tHit;
            return true;
        }

        /// <summary>Hit sphere radius used for co-op enemies in SpawnSimEnemy, ServerHandleFire and AimedDroneName.</summary>
        private static float CoopEnemyHitRadius(EnemyDef def)
        {
            if (def == null) return 0.36f;
            // Uses the shared Core rule: zombies get a sphere that also covers the head and legs, drones keep body radius.
            return Mathf.Max(0.36f, CombatMath.EnemyHitRadius(def));
        }

        /// <summary>Height of an enemy's body centre. Rusher drones fly low; zombies stand on the ground at torso height.</summary>
        private static float EnemyHover(EnemyDef def, bool rusher)
        {
            if (def == null) return 1f;
            if (CombatMath.IsZombieType(def.Type)) return def.HoverHeight;
            return rusher ? def.HoverHeight * 0.55f : def.HoverHeight;
        }

        private void PushPlayerVars(SimPlayer sp)
        {
            if (sp == null || sp.Net == null) return;
            sp.Net.Health.Value = Mathf.RoundToInt(Mathf.Max(0f, sp.Health));
            sp.Net.MaxHealth.Value = Mathf.RoundToInt(sp.MaxHealth);
            sp.Net.Alive.Value = sp.Alive ? 1 : 0;
            sp.Net.Score.Value = sp.Score;
            sp.Net.Eliminations.Value = sp.Kills;
            sp.Net.Deaths.Value = sp.Deaths;
            sp.Net.Pos.Value = sp.Pos;
            sp.Net.Yaw.Value = sp.Yaw;
        }

        // ------------------------------------------------------------------ host: simulation

        private void SimTick(float dt)
        {
            ExpireDisconnectedSlots();
            if (!_matchActive) return;
            bool pvp = IsPvpMode(_matchMode);
            bool coop = IsCoopMode(_matchMode);

            if (pvp)
            {
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    SimPlayer sp = kv.Value;
                    if (!sp.InMatch || sp.Disconnected) continue;
                    if (sp.HealPending > 0f && sp.Alive)
                    {
                        float step = Mathf.Min(sp.HealPending, sp.HealRate * dt);
                        sp.Health = Mathf.Min(sp.MaxHealth, sp.Health + step);
                        sp.HealPending -= step;
                        PushPlayerVars(sp);
                    }
                    if (!sp.Alive && _matchElapsed >= sp.RespawnAt)
                    {
                        sp.Alive = true;
                        sp.Health = sp.MaxHealth;
                        sp.Pos = SpawnPoint(sp.Team, (int)(sp.ClientId % 4));
                        Vector3 toCenter = Vector3.zero - sp.Pos; toCenter.y = 0f;
                        sp.Yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
                        PushPlayerVars(sp);
                    }
                }
            }
            else
            {
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    SimPlayer sp = kv.Value;
                    if (!sp.InMatch || !sp.Alive || sp.HealPending <= 0f) continue;
                    float step = Mathf.Min(sp.HealPending, sp.HealRate * dt);
                    sp.Health = Mathf.Min(sp.MaxHealth, sp.Health + step);
                    sp.HealPending -= step;
                    PushPlayerVars(sp);
                }
            }

            if (coop) SimEnemies(dt);
            SimProjectiles(dt);
            SimDevices(dt);
            if (_matchMode == GameMode.CaptureTheZone) SimZone(dt);

            if (!_matchActive) return;
            if (_roundTimeLeft > 0f)
            {
                _roundTimeLeft -= dt;
                if (_roundTimeLeft <= 0f)
                {
                    _roundTimeLeft = 0f;
                    if (coop) EndMatch(false, -1, "Time expired. The mission failed.");
                    else EndMatch(false, ResolveLeaderByKills(), "Time expired.");
                    return;
                }
            }

            _objectiveTimer -= dt;
            if (_objectiveTimer <= 0f)
            {
                _objectiveTimer = 0.5f;
                PushEventAll(new NetEvent { Kind = "objective", Text = BuildObjectiveText(), X = Mathf.Max(0f, _roundTimeLeft) });
            }
        }

        private int ResolveLeaderByKills()
        {
            if (_matchMode == GameMode.FreeForAll)
            {
                int best = -1, bestScore = -1;
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    if (!kv.Value.InMatch) continue;
                    if (kv.Value.Score > bestScore) { bestScore = kv.Value.Score; best = kv.Value.Team; }
                }
                return -1; // FFA resolves the winner by score in EndMatch
            }
            int k0 = 0, k1 = 0;
            foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
            {
                if (!kv.Value.InMatch) continue;
                if (kv.Value.Team == 0) k0 += kv.Value.Kills; else k1 += kv.Value.Kills;
            }
            if (k0 == k1) return -1;
            return k0 > k1 ? 0 : 1;
        }

        private string BuildObjectiveText()
        {
            float halfW = _matchFieldW * 0.5f, halfD = _matchFieldD * 0.5f;
            switch (_matchMode)
            {
                case GameMode.TeamDeathmatch:
                {
                    int k0 = 0, k1 = 0;
                    foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                    {
                        if (!kv.Value.InMatch) continue;
                        if (kv.Value.Team == 0) k0 += kv.Value.Kills; else k1 += kv.Value.Kills;
                    }
                    return "TEAM DEATHMATCH  |  BLUE " + k0 + "/" + TdmKillTarget + "   ORANGE " + k1 + "/" + TdmKillTarget + "  |  " + TimeText();
                }
                case GameMode.FreeForAll:
                {
                    int top = 0;
                    foreach (KeyValuePair<ulong, SimPlayer> kv in _sim) if (kv.Value.InMatch && kv.Value.Kills > top) top = kv.Value.Kills;
                    return "FREE FOR ALL  |  First to " + FfaKillTarget + " eliminations (best " + top + ")  |  " + TimeText();
                }
                case GameMode.CaptureTheZone:
                    return "CAPTURE THE ZONE  |  BLUE " + Mathf.FloorToInt(_zonePoints0) + "/" + ZonePointTarget + "   ORANGE " + Mathf.FloorToInt(_zonePoints1) + "/" + ZonePointTarget + "  |  Zone: " + ZoneStateText() + "  |  " + TimeText();
                case GameMode.CoopZombieSurvival:
                    return "ZOMBIE SURVIVAL  |  Wave " + Mathf.Max(1, _wave) + "/" + CoopSurvivalWaves + "  |  Drones " + _simEnemies.Count + "  |  " + TimeText();
                case GameMode.CoopZombieHorde:
                {
                    int alive = 0, players = 0;
                    foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                    {
                        if (!kv.Value.InMatch || kv.Value.Disconnected) continue;
                        players++;
                        if (kv.Value.Alive) alive++;
                    }
                    return "ZOMBIE HORDE  |  LEVEL " + Mathf.Max(1, _wave) + "  |  Zombies left " + (_simEnemies.Count + _spawnQueue.Count) + "  |  Alive " + alive + "/" + players;
                }
                case GameMode.CoopMission:
                    return "COOPERATIVE MISSION  |  Team score " + CoopTeamScore() + "/" + CoopMissionScoreTarget + "  |  Wave " + Mathf.Max(1, _wave) + "  |  " + TimeText();
            }
            return "";
        }

        private string TimeText()
        {
            if (_roundTimeLeft <= 0f) return "No time limit";
            int total = Mathf.CeilToInt(_roundTimeLeft);
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        private string ZoneStateText()
        {
            if (_zoneHolder == 0) return "BLUE controls";
            if (_zoneHolder == 1) return "ORANGE controls";
            if (_zoneProgress > 5f) return "BLUE capturing " + Mathf.RoundToInt(_zoneProgress) + "%";
            if (_zoneProgress < -5f) return "ORANGE capturing " + Mathf.RoundToInt(-_zoneProgress) + "%";
            return "Neutral";
        }

        private int CoopTeamScore()
        {
            int total = 0;
            foreach (KeyValuePair<ulong, SimPlayer> kv in _sim) if (kv.Value.InMatch) total += kv.Value.Score;
            return total;
        }

        // ---- cooperative enemy waves

        private void StartWave(int wave)
        {
            _wave = wave;
            _spawnQueue.Clear();
            bool horde = _matchMode == GameMode.CoopZombieHorde;
            GameMode waveMode = horde ? GameMode.CoopZombieHorde : (_matchMode == GameMode.CoopZombieSurvival ? GameMode.DroneSurvival : GameMode.Survival);
            _spawnQueue.AddRange(CombatMath.BuildWave(waveMode, wave));
            _waveActive = true;
            _spawnTimer = horde ? HordeSpawnSpacing : 0.6f;
            PushEventAll(new NetEvent { Kind = "banner", Text = (horde ? "LEVEL " : "WAVE ") + wave });
        }

        private void SimEnemies(float dt)
        {
            bool horde = _matchMode == GameMode.CoopZombieHorde;
            if (!_waveActive)
            {
                _interWaveTimer -= dt;
                if (_interWaveTimer <= 0f) StartWave(_wave + 1);
                return;
            }

            // spawn from the queue. Zombie Horde allows more zombies alive at once and spawns them faster.
            int maxConcurrent = horde ? HordeMaxConcurrentEnemies : MaxConcurrentEnemies;
            float spacing = horde ? HordeSpawnSpacing : 0.55f;
            if (_spawnQueue.Count > 0 && _simEnemies.Count < maxConcurrent)
            {
                _spawnTimer -= dt;
                int guard = 0;
                while (_spawnTimer <= 0f && _spawnQueue.Count > 0 && _simEnemies.Count < maxConcurrent && guard < 3)
                {
                    SpawnSimEnemy(_spawnQueue[0]);
                    _spawnQueue.RemoveAt(0);
                    _spawnTimer += spacing;
                    guard++;
                }
            }

            float halfW = _matchFieldW * 0.5f, halfD = _matchFieldD * 0.5f;
            for (int i = _simEnemies.Count - 1; i >= 0; i--)
            {
                SimEnemy e = _simEnemies[i];
                if (e.Net == null) { _simEnemies.RemoveAt(i); continue; }
                e.Age += dt;
                if (_matchElapsed < e.StunUntil)
                {
                    e.Net.Stunned.Value = 1;
                    e.Net.Pos.Value = e.Pos;
                    continue;
                }
                e.Net.Stunned.Value = 0;

                SimPlayer target = NearestAlivePlayer(e.Pos);
                Vector3 yawDir = Vector3.forward;
                if (target != null)
                {
                    Vector3 flat = new Vector3(target.Pos.x - e.Pos.x, 0f, target.Pos.z - e.Pos.z);
                    float dist = flat.magnitude;
                    Vector3 dir = dist > 0.01f ? flat / dist : Vector3.forward;
                    yawDir = dir;
                    Vector3 tangent = new Vector3(-dir.z, 0f, dir.x) * e.OrbitDir;

                    bool blind = SmokeBlocks(e.Pos, target.Pos + Vector3.up * 1.1f);
                    if (!blind)
                    {
                        if (e.Rusher)
                        {
                            float melee = e.Def.MeleeRange;
                            if (_matchElapsed < e.RetreatUntil) e.Pos -= dir * e.Speed * 0.8f * dt;
                            else if (dist > melee * 0.85f) e.Pos += (dir + tangent * (Mathf.Sin(e.Age * 3.2f + e.Phase) * 0.45f)).normalized * e.Speed * 1.1f * dt;
                            if (dist <= melee && _matchElapsed >= e.NextAttackAt)
                            {
                                e.NextAttackAt = _matchElapsed + e.Def.AttackInterval;
                                e.RetreatUntil = _matchElapsed + 0.5f;
                                ApplyDamageToPlayer(target, e.Damage, null, false);
                                if (!_matchActive) return;
                            }
                        }
                        else
                        {
                            float preferred = Mathf.Max(2.2f, e.Def.PreferredRange);
                            float radial = dist > preferred + 0.8f ? 1f : (dist < preferred - 0.8f ? -1f : 0f);
                            float strafe = e.Def.Strafes ? 0.85f : 0f;
                            Vector3 moveDir = dir * radial + tangent * strafe;
                            if (moveDir.sqrMagnitude > 0.001f) e.Pos += moveDir.normalized * e.Speed * dt;
                            if (dist <= e.Def.AttackRange)
                            {
                                if (e.BurstLeft <= 0 && _matchElapsed >= e.NextAttackAt)
                                {
                                    e.BurstLeft = Mathf.Max(1, e.Def.BurstCount);
                                    e.NextAttackAt = _matchElapsed + e.Def.AttackInterval;
                                    e.NextBurstAt = _matchElapsed;
                                }
                                if (e.BurstLeft > 0 && _matchElapsed >= e.NextBurstAt)
                                {
                                    e.BurstLeft--;
                                    e.NextBurstAt = _matchElapsed + 0.14f;
                                    Vector3 origin = e.Pos + Vector3.up * 0.1f;
                                    Vector3 aim = target.Pos + Vector3.up * 1.05f;
                                    Vector3 pdir = (aim - origin).normalized;
                                    Vector3 pright = Vector3.Cross(Vector3.up, pdir).normalized;
                                    pdir = (pdir + pright * UnityEngine.Random.Range(-0.035f, 0.035f) + Vector3.up * UnityEngine.Random.Range(-0.025f, 0.025f)).normalized;
                                    _simProjectiles.Add(new SimProjectile { Pos = origin, Dir = pdir, Speed = e.Def.ProjectileSpeed, Damage = e.Damage, Life = 5f });
                                }
                            }
                        }
                    }
                    e.Hover = EnemyHover(e.Def, e.Rusher);
                }
                e.Pos.x = Mathf.Clamp(e.Pos.x, -halfW + 0.45f, halfW - 0.45f);
                e.Pos.z = Mathf.Clamp(e.Pos.z, -halfD + 0.45f, halfD - 0.45f);
                float bob = e.Def != null && CombatMath.IsZombieType(e.Def.Type) ? 0.03f : 0.1f;
                e.Pos.y = e.Hover + Mathf.Sin(e.Age * 2.1f + e.Phase) * bob;
                e.Net.Pos.Value = e.Pos;
                e.Net.Yaw.Value = Mathf.Atan2(yawDir.x, yawDir.z) * Mathf.Rad2Deg;
                e.Net.Health.Value = Mathf.Max(0f, e.Health);
            }

            if (_spawnQueue.Count == 0 && _simEnemies.Count == 0 && _matchActive)
            {
                _waveActive = false;
                _wavesCleared++;
                PushEventAll(new NetEvent { Kind = "banner", Text = (horde ? "LEVEL " : "WAVE ") + _wave + " CLEARED" });
                if (HostMatchRules.RevivesDownedOnWaveClear(_matchMode))
                {
                    // Downed players come back when the wave / level is cleared (Core rule). In Zombie Horde this repeats with no final level.
                    foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                    {
                        SimPlayer sp = kv.Value;
                        if (!sp.InMatch || sp.Disconnected) continue;
                        if (!sp.Alive)
                        {
                            sp.Alive = true;
                            sp.Health = sp.MaxHealth;
                            sp.Pos = SpawnPoint(-1, (int)(sp.ClientId % 5));
                            PushPlayerVars(sp);
                        }
                    }
                    if (HostMatchRules.SurvivalWon(_matchMode, _wave, CoopSurvivalWaves))
                    {
                        EndMatch(true, -1, "All " + CoopSurvivalWaves + " waves survived.");
                        return;
                    }
                }
                _interWaveTimer = 2.4f;
                BroadcastSnapshot();
            }
        }

        private SimPlayer NearestAlivePlayer(Vector3 pos)
        {
            SimPlayer best = null;
            float bestSq = float.MaxValue;
            foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
            {
                SimPlayer sp = kv.Value;
                if (!sp.InMatch || !sp.Alive) continue;
                float sq = (sp.Pos - pos).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = sp; }
            }
            return best;
        }

        private void SpawnSimEnemy(EnemyType type)
        {
            EnemyDef def = FindEnemyByType((int)type);
            if (def == null) return;
            bool horde = _matchMode == GameMode.CoopZombieHorde;
            // Co-op survival: scout drones rush the players. Zombie Horde: every zombie except the spitter is a melee rusher.
            bool rusher = (_matchMode == GameMode.CoopZombieSurvival && type == EnemyType.ScoutDrone)
                || (horde && CombatMath.IsZombieType(type) && type != EnemyType.ZombieSpitter);
            float halfW = _matchFieldW * 0.5f, halfD = _matchFieldD * 0.5f;
            float margin = Mathf.Min(0.8f, Mathf.Min(halfW, halfD) * 0.4f);
            Vector3 pos = Vector3.zero;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                pos = new Vector3(UnityEngine.Random.Range(-halfW + margin, halfW - margin), 0f, UnityEngine.Random.Range(-halfD + margin, halfD - margin));
                SimPlayer nearest = null; float best = float.MaxValue;
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    if (!kv.Value.InMatch || !kv.Value.Alive) continue;
                    float d = (kv.Value.Pos - pos).sqrMagnitude;
                    if (d < best) { best = d; nearest = kv.Value; }
                }
                if (nearest == null || best >= 9f) break;
            }

            float maxHealth, damage, speed;
            if (horde)
            {
                // Endless scaling: health and damage have no cap, so every level is harder than the last.
                maxHealth = CombatMath.HordeScaledHealth(def, _wave, _matchDifficulty, _app.Catalog.Config);
                damage = CombatMath.HordeScaledDamage(def, _wave, _matchDifficulty, _app.Catalog.Config);
                speed = CombatMath.HordeScaledSpeed(def, _wave);
            }
            else
            {
                maxHealth = CombatMath.ScaledEnemyHealth(def, _wave, _matchDifficulty, _app.Catalog.Config);
                damage = CombatMath.ScaledEnemyDamage(def, _wave, _matchDifficulty, _app.Catalog.Config);
                speed = CombatMath.ScaledEnemySpeed(def, _wave);
            }
            pos.y = def.HoverHeight;
            _spawnedCounter++;

            var go = new GameObject("NetEnemy_" + _spawnedCounter);
            go.transform.SetParent(transform, false);
            var no = go.AddComponent<NetworkObject>();
            var ne = go.AddComponent<NetEnemy>();
            ne.EnemyTypeIndex.Value = (int)type;
            ne.Rusher.Value = rusher ? 1 : 0;
            ne.Health.Value = maxHealth;
            ne.MaxHealth.Value = maxHealth;
            ne.Pos.Value = pos;
            ne.Stunned.Value = 0;
            no.Spawn();

            _simEnemies.Add(new SimEnemy
            {
                Net = ne, Def = def, Pos = pos, Health = maxHealth, MaxHealth = maxHealth, Speed = speed, Damage = damage,
                HitRadius = CoopEnemyHitRadius(def), Rusher = rusher,
                NextAttackAt = _matchElapsed + 0.9f, OrbitDir = (_spawnedCounter % 2 == 0) ? 1f : -1f, Phase = (_spawnedCounter % 7) * 0.45f,
                Hover = EnemyHover(def, rusher)
            });
        }

        private void ApplyDamageToEnemy(SimEnemy e, float damage, SimPlayer attacker)
        {
            if (e == null || damage <= 0f || e.Health <= 0f) return;
            e.Health -= damage;
            if (e.Net != null) e.Net.Health.Value = Mathf.Max(0f, e.Health);
            if (e.Health > 0.01f) return;

            // killed
            _simEnemies.Remove(e);
            if (e.Net != null && e.Net.NetworkObject != null) e.Net.NetworkObject.Despawn(true);
            PushEventAll(new NetEvent { Kind = "explosion", A = 0, B = Mathf.RoundToInt((0.45f + e.Def.Radius) * 100f), X = e.Pos.x, Y = e.Pos.y, Z = e.Pos.z });
            if (attacker != null)
            {
                attacker.Kills++;
                attacker.Score += e.Def.Score;
                PushPlayerVars(attacker);
                HashProvider.PushIfChanged(this, attacker.Name, e.Def.DisplayName);
            }
            if (_matchMode == GameMode.CoopMission && CoopTeamScore() >= CoopMissionScoreTarget)
            {
                EndMatch(true, -1, "Team score target reached.");
                return;
            }
            BroadcastSnapshot();
        }

        private void ApplyDamageToPlayer(SimPlayer victim, float damage, SimPlayer attacker, bool creditKill)
        {
            if (victim == null || !victim.Alive || !_matchActive || damage <= 0f) return;
            victim.Health -= damage;
            if (victim.Health < 0f) victim.Health = 0f;
            PushPlayerVars(victim);
            if (victim.ClientId != HostClientId && victim.Net != null)
            {
                var target = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new ulong[] { victim.ClientId } } };
                victim.Net.DamageFeedbackClientRpc(damage, target);
            }
            else if (_app != null && _app.Audio != null)
            {
                _app.Audio.Play(SoundId.PlayerHurt, 0.65f);
            }
            if (victim.Health > 0.01f) return;

            victim.Alive = false;
            victim.Deaths++;
            if (IsPvpMode(_matchMode)) victim.RespawnAt = _matchElapsed + RespawnSeconds;
            if (attacker != null && creditKill)
            {
                attacker.Kills++;
                attacker.Score += 100;
                PushPlayerVars(attacker);
            }
            PushPlayerVars(victim);
            string source = attacker != null ? attacker.Name : (_matchMode == GameMode.CoopZombieHorde ? "Zombie" : "Drone");
            HashProvider.PushIfChanged(this, source, victim.Name);
            if (!victim.InMatch) return;

            // Every co-op mode ends when all players are down at the same time. In Zombie Horde, downed players
            // revive when a level is cleared, so the run only ends when nobody is left alive.
            if (IsCoopMode(_matchMode))
            {
                CheckCoopFail();
            }
            else
            {
                CheckPvpWin();
            }
            BroadcastSnapshot();
        }

        private void CheckCoopFail()
        {
            if (!_matchActive || !IsCoopMode(_matchMode)) return;
            // Host rule (Core): the run ends when every player still in the match is down. Disconnected
            // players are marked not alive while away, so they do not count as standing.
            int standing = HostMatchRules.StandingPlayers(_sim.Values);
            if (HostMatchRules.CoopRunEnds(_matchMode, standing)) EndMatch(false, -1, HostMatchRules.AllPlayersDownReason);
        }

        private void CheckPvpWin()
        {
            if (!_matchActive || !IsPvpMode(_matchMode)) return;
            if (_matchMode == GameMode.TeamDeathmatch)
            {
                int k0 = 0, k1 = 0;
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    if (!kv.Value.InMatch) continue;
                    if (kv.Value.Team == 0) k0 += kv.Value.Kills; else k1 += kv.Value.Kills;
                }
                if (k0 >= TdmKillTarget || k1 >= TdmKillTarget)
                {
                    EndMatch(false, k0 >= TdmKillTarget && k0 >= k1 ? 0 : 1, "Kill target reached.");
                }
            }
            else if (_matchMode == GameMode.FreeForAll)
            {
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    if (kv.Value.InMatch && kv.Value.Kills >= FfaKillTarget)
                    {
                        EndMatch(false, -1, "Elimination target reached.");
                        return;
                    }
                }
            }
        }

        // ---- projectiles, devices, zone

        private void SimProjectiles(float dt)
        {
            for (int i = _simProjectiles.Count - 1; i >= 0; i--)
            {
                SimProjectile p = _simProjectiles[i];
                p.Pos += p.Dir * p.Speed * dt;
                p.Life -= dt;
                bool remove = false;
                if (p.Life <= 0f || p.Pos.y <= 0.04f) remove = true;

                if (!remove)
                {
                    for (int s = 0; s < _simShields.Count; s++)
                    {
                        SimShield shield = _simShields[s];
                        if ((p.Pos - shield.Pos).magnitude <= shield.Radius + 0.1f)
                        {
                            shield.Health -= p.Damage;
                            remove = true;
                            if (shield.Health <= 0f)
                            {
                                PushEventAll(new NetEvent { Kind = "explosion", A = 1, B = Mathf.RoundToInt(shield.Radius * 100f), X = shield.Pos.x, Y = shield.Pos.y, Z = shield.Pos.z });
                                _simShields.RemoveAt(s);
                            }
                            break;
                        }
                    }
                }
                if (!remove)
                {
                    foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                    {
                        SimPlayer sp = kv.Value;
                        if (!sp.InMatch || !sp.Alive) continue;
                        Vector3 center = sp.Pos + Vector3.up * 1.05f;
                        if ((p.Pos - center).sqrMagnitude <= 0.25f)
                        {
                            ApplyDamageToPlayer(sp, p.Damage, null, false);
                            remove = true;
                            break;
                        }
                    }
                }
                if (!_matchActive) return;
                if (remove) _simProjectiles.RemoveAt(i);
            }
        }

        private bool SmokeBlocks(Vector3 from, Vector3 to)
        {
            for (int i = _simSmokes.Count - 1; i >= 0; i--)
            {
                SimSmoke smoke = _simSmokes[i];
                if (_matchElapsed >= smoke.ExpireAt) { _simSmokes.RemoveAt(i); continue; }
                float ax = from.x, az = from.z, bx = to.x, bz = to.z, cx = smoke.Pos.x, cz = smoke.Pos.z;
                float dx = bx - ax, dz = bz - az;
                float lengthSq = dx * dx + dz * dz;
                float t = lengthSq > 0.0001f ? Mathf.Clamp01(((cx - ax) * dx + (cz - az) * dz) / lengthSq) : 0f;
                float px = ax + dx * t, pz = az + dz * t;
                float distSq = (cx - px) * (cx - px) + (cz - pz) * (cz - pz);
                if (distSq <= smoke.Radius * smoke.Radius) return true;
            }
            return false;
        }

        public void ReportLocalEquipmentUsed(string equipmentId, Vector3 worldTarget)
        {
            if (!InMatch || string.IsNullOrEmpty(equipmentId) || _localNetPlayer == null || _app == null || _app.Field == null) return;
            Vector3 local = _app.Field.WorldToLocal(worldTarget);
            _localNetPlayer.UseEquipmentServerRpc(equipmentId, new Vector3(local.x, 0f, local.z));
        }

        public void ServerHandleEquipment(ulong clientId, string equipmentId, Vector3 target)
        {
            if (!IsHost || !_matchActive) return;
            SimPlayer sp;
            if (!_sim.TryGetValue(clientId, out sp) || !sp.Alive || !sp.InMatch) return;
            if (_matchElapsed - sp.LastEquipAt < 0.4f) return;
            EquipmentDef def = _app != null && _app.Catalog != null ? _app.Catalog.FindEquipment(equipmentId) : null;
            if (def == null) return;
            sp.LastEquipAt = _matchElapsed;
            float halfW = _matchFieldW * 0.5f, halfD = _matchFieldD * 0.5f;
            target.x = Mathf.Clamp(target.x, -halfW - 0.5f, halfW + 0.5f);
            target.z = Mathf.Clamp(target.z, -halfD - 0.5f, halfD + 0.5f);
            target.y = 0f;

            switch (def.Type)
            {
                case EquipmentType.FragGrenade:
                    _simDevices.Add(new SimDevice { Def = def, Pos = target, Owner = clientId, Team = sp.Team, DetonateAt = _matchElapsed + 2.0f });
                    break;
                case EquipmentType.EmpGrenade:
                    _simDevices.Add(new SimDevice { Def = def, Pos = target, Owner = clientId, Team = sp.Team, DetonateAt = _matchElapsed + 1.3f });
                    break;
                case EquipmentType.ProximityMine:
                    _simDevices.Add(new SimDevice { Def = def, Pos = target, Owner = clientId, Team = sp.Team, DetonateAt = _matchElapsed + def.Duration, ArmedAt = _matchElapsed + 1.2f, Mine = true });
                    break;
                case EquipmentType.SmokeGrenade:
                    _simSmokes.Add(new SimSmoke { Pos = target, Radius = def.Radius, ExpireAt = _matchElapsed + def.Duration });
                    break;
                case EquipmentType.EnergyShield:
                    _simShields.Add(new SimShield { Pos = target + Vector3.up * 1.15f, Radius = Mathf.Max(0.9f, def.Radius * 0.55f), Health = def.Power, Team = sp.Team, Owner = clientId, ExpireAt = _matchElapsed + def.Duration });
                    break;
                case EquipmentType.HealingDevice:
                    sp.HealPending += def.Power;
                    sp.HealRate = def.Power / Mathf.Max(0.2f, def.Duration);
                    break;
            }
            var ev = new NetEvent { Kind = "device", ClientId = clientId, Text = def.Id, X = target.x, Y = target.y, Z = target.z };
            SendEventExcept(ev, clientId, clientId != HostClientId);
        }

        private void SimDevices(float dt)
        {
            for (int i = _simDevices.Count - 1; i >= 0; i--)
            {
                SimDevice dev = _simDevices[i];
                bool trigger = _matchElapsed >= dev.DetonateAt;
                if (!trigger && dev.Mine && _matchElapsed >= dev.ArmedAt)
                {
                    trigger = NearestEnemyTo(dev.Pos, 1.45f) != null || NearestHostilePlayerTo(dev.Pos, dev.Team, 1.45f) != null;
                }
                if (!trigger) continue;
                _simDevices.RemoveAt(i);
                DetonateSimDevice(dev);
                if (!_matchActive) return;
            }
            for (int i = _simShields.Count - 1; i >= 0; i--)
            {
                SimShield shield = _simShields[i];
                if (_matchElapsed < shield.ExpireAt) continue;
                PushEventAll(new NetEvent { Kind = "explosion", A = 1, B = Mathf.RoundToInt(shield.Radius * 100f), X = shield.Pos.x, Y = shield.Pos.y, Z = shield.Pos.z });
                _simShields.RemoveAt(i);
            }
            for (int i = _simSmokes.Count - 1; i >= 0; i--)
            {
                if (_matchElapsed >= _simSmokes[i].ExpireAt) _simSmokes.RemoveAt(i);
            }
        }

        private SimEnemy NearestEnemyTo(Vector3 pos, float maxDist)
        {
            SimEnemy best = null;
            float bestSq = maxDist * maxDist;
            for (int i = 0; i < _simEnemies.Count; i++)
            {
                float sq = (_simEnemies[i].Pos - pos).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = _simEnemies[i]; }
            }
            return best;
        }

        private SimPlayer NearestHostilePlayerTo(Vector3 pos, int team, float maxDist)
        {
            SimPlayer best = null;
            float bestSq = maxDist * maxDist;
            foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
            {
                SimPlayer sp = kv.Value;
                if (!sp.InMatch || !sp.Alive || sp.Team == team) continue;
                float sq = (sp.Pos - pos).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = sp; }
            }
            return best;
        }

        private void DetonateSimDevice(SimDevice dev)
        {
            SimPlayer owner = null;
            _sim.TryGetValue(dev.Owner, out owner);
            if (dev.Def.Type == EquipmentType.EmpGrenade)
            {
                Vector3 center = dev.Pos + Vector3.up * 0.3f;
                PushEventAll(new NetEvent { Kind = "explosion", A = 1, B = Mathf.RoundToInt(dev.Def.Radius * 100f), X = center.x, Y = center.y, Z = center.z });
                for (int i = _simEnemies.Count - 1; i >= 0; i--)
                {
                    SimEnemy e = _simEnemies[i];
                    if ((e.Pos - center).magnitude > dev.Def.Radius) continue;
                    e.StunUntil = Mathf.Max(e.StunUntil, _matchElapsed + dev.Def.Duration);
                    ApplyDamageToEnemy(e, dev.Def.Power * 0.5f, owner);
                    if (!_matchActive) return;
                }
                return;
            }

            // Frag grenade or proximity mine
            Vector3 blast = dev.Pos + Vector3.up * 0.35f;
            PushEventAll(new NetEvent { Kind = "explosion", A = 0, B = Mathf.RoundToInt(dev.Def.Radius * 100f), X = blast.x, Y = blast.y, Z = blast.z });
            for (int i = _simEnemies.Count - 1; i >= 0; i--)
            {
                SimEnemy e = _simEnemies[i];
                float dist = (e.Pos - blast).magnitude;
                if (dist > dev.Def.Radius) continue;
                float dmg = dev.Def.Power * Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(dist / dev.Def.Radius));
                ApplyDamageToEnemy(e, dmg, owner);
                if (!_matchActive) return;
            }
            if (IsPvpMode(_matchMode))
            {
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    SimPlayer other = kv.Value;
                    if (!other.InMatch || !other.Alive || other.ClientId == dev.Owner) continue;
                    if (owner != null && other.Team == dev.Team && _matchMode != GameMode.FreeForAll) continue;
                    float dist = (other.Pos - blast).magnitude;
                    if (dist > dev.Def.Radius) continue;
                    float dmg = dev.Def.Power * 0.6f * Mathf.Lerp(1f, 0.4f, Mathf.Clamp01(dist / dev.Def.Radius));
                    ApplyDamageToPlayer(other, dmg, owner, true);
                    if (!_matchActive) return;
                }
            }
        }

        private void SimZone(float dt)
        {
            int in0 = 0, in1 = 0;
            foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
            {
                SimPlayer sp = kv.Value;
                if (!sp.InMatch || !sp.Alive) continue;
                if (new Vector3(sp.Pos.x, 0f, sp.Pos.z).sqrMagnitude <= 1.6f * 1.6f)
                {
                    if (sp.Team == 0) in0++; else in1++;
                }
            }
            if (in0 > 0 && in1 == 0)
            {
                _zoneProgress = Mathf.Min(100f, _zoneProgress + 20f * dt);
            }
            else if (in1 > 0 && in0 == 0)
            {
                _zoneProgress = Mathf.Max(-100f, _zoneProgress - 20f * dt);
            }
            if (_zoneProgress >= 100f) _zoneHolder = 0;
            else if (_zoneProgress <= -100f) _zoneHolder = 1;
            else if (Mathf.Abs(_zoneProgress) < 1f) _zoneHolder = -1;

            if (_zoneHolder == 0) _zonePoints0 += 7f * dt;
            else if (_zoneHolder == 1) _zonePoints1 += 7f * dt;

            if (_zonePoints0 >= ZonePointTarget || _zonePoints1 >= ZonePointTarget)
            {
                EndMatch(false, _zonePoints0 >= ZonePointTarget && _zonePoints0 >= _zonePoints1 ? 0 : 1, "Zone score reached.");
            }
        }

        // ------------------------------------------------------------------ match end

        private void EndMatch(bool coopWon, int winningTeam, string reason)
        {
            if (!_matchActive) return;
            _matchActive = false;
            _waveActive = false;
            _spawnQueue.Clear();

            // FFA: find the top scorer.
            bool ffa = _matchMode == GameMode.FreeForAll;
            int topScore = -1;
            if (ffa)
            {
                foreach (KeyValuePair<ulong, SimPlayer> kv in _sim)
                {
                    if (kv.Value.InMatch && kv.Value.Score > topScore) topScore = kv.Value.Score;
                }
            }
            bool coop = IsCoopMode(_matchMode);
            var envelope = new MatchResultsEnvelope { Reason = reason ?? "" };
            for (int i = 0; i < _simOrder.Count; i++)
            {
                SimPlayer sp;
                if (!_sim.TryGetValue(_simOrder[i], out sp) || !sp.InMatch || sp.Disconnected) continue;
                bool won;
                if (coop) won = coopWon;
                else if (ffa) won = sp.Score == topScore && topScore > 0;
                else won = winningTeam >= 0 && sp.Team == winningTeam;
                envelope.Entries.Add(new PlayerResultEntry
                {
                    ClientId = sp.ClientId,
                    Result = new MatchResultInput
                    {
                        MatchId = _matchId,
                        Mode = _matchMode,
                        Difficulty = _matchDifficulty,
                        Completed = true,
                        Won = won,
                        Eliminations = sp.Kills,
                        Deaths = sp.Deaths,
                        WavesCleared = _wavesCleared,
                        DurationSeconds = _matchElapsed,
                        Score = sp.Score,
                        MissionId = ""
                    }
                });
            }

            // Players who are still disconnected cannot receive results; free their slots now.
            for (int i = _simOrder.Count - 1; i >= 0; i--)
            {
                SimPlayer sp;
                if (!_sim.TryGetValue(_simOrder[i], out sp) || !sp.Disconnected) continue;
                _sim.Remove(_simOrder[i]);
                _simOrder.RemoveAt(i);
            }

            // Despawn enemies immediately (explosions are suppressed because the match already ended).
            _suppressEnemyFx = true;
            for (int i = 0; i < _simEnemies.Count; i++)
            {
                NetEnemy ne = _simEnemies[i].Net;
                if (ne != null && ne.NetworkObject != null) ne.NetworkObject.Despawn(true);
            }
            _simEnemies.Clear();
            _simProjectiles.Clear();
            _simDevices.Clear();
            _simShields.Clear();
            _simSmokes.Clear();
            _suppressEnemyFx = false;

            string json = Json.Serialize(envelope);
            if (_lobby != null) _lobby.MatchEndedClientRpc(json);
            ApplyMatchEnded(envelope);
        }

        private void OnMatchEndedReceived(string json)
        {
            if (IsHost) return;
            MatchResultsEnvelope envelope = null;
            try { envelope = Json.FromJson<MatchResultsEnvelope>(json); } catch (Exception) { envelope = null; }
            if (envelope != null) ApplyMatchEnded(envelope);
        }

        private void ApplyMatchEnded(MatchResultsEnvelope envelope)
        {
            if (envelope == null || _app == null) return;
            InMatch = false;
            LocalCombatActive = false;
            _postMatch = true;
            State = MpState.PostMatch;
            if (_app.Weapons != null) _app.Weapons.ShotObserver = null;
            if (_app.PlayerCombat != null) _app.PlayerCombat.ExternalDamageGate = null;
            CleanupViews();
            foreach (KeyValuePair<ulong, SimPlayer> kv in _sim) kv.Value.InMatch = false;

            ulong self = LocalClientId;
            MatchResultInput mine = null;
            for (int i = 0; i < envelope.Entries.Count; i++)
            {
                if (envelope.Entries[i] != null && envelope.Entries[i].ClientId == self) { mine = envelope.Entries[i].Result; break; }
            }
            if (mine == null && envelope.Entries.Count > 0 && envelope.Entries[0] != null) mine = envelope.Entries[0].Result;
            if (mine != null) _app.OnMatchFinished(mine, envelope.Reason ?? "Match complete.");
            Raise();
        }

        /// <summary>
        /// Host: moves the room from the results screen back to the lobby after a match. Players stay
        /// connected, keep their READY state and stay aligned to the placed battlefield, so the host can
        /// press START MATCH again for a rematch.
        /// </summary>
        private void HostReturnToLobby()
        {
            if (!IsHost || !_postMatch || _matchActive) return;
            _postMatch = false;
            State = MpState.InLobby;
            StatusMessage = "Back in the lobby. Alignment is kept. Press START MATCH to play again.";
            BroadcastSnapshot();
            if (_app != null) _app.OnReturnedToLobby();
            Raise();
        }

        // ------------------------------------------------------------------ events

        private void SendEventExcept(NetEvent ev, ulong exceptClient, bool applyOnHost)
        {
            if (ev == null) return;
            if (applyOnHost && exceptClient != HostClientId) HandleEvent(ev);
            if (_lobby == null) return;
            var targets = new List<ulong>();
            foreach (ulong id in _netPlayers.Keys)
            {
                if (id == exceptClient || id == HostClientId) continue;
                targets.Add(id);
            }
            if (targets.Count == 0) return;
            var p = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = targets } };
            _lobby.MatchEventClientRpc(Json.Serialize(ev), p);
        }

        private void PushEventAll(NetEvent ev)
        {
            SendEventExcept(ev, Nobody, true);
        }

        private void HandleEvent(NetEvent ev)
        {
            if (ev == null || _app == null) return;
            switch (ev.Kind)
            {
                case "objective":
                    MatchObjectiveText = ev.Text ?? "";
                    MatchTimeLeft = ev.X;
                    break;
                case "banner":
                    if (_app.UI != null && _app.UI.Hud != null) _app.UI.Hud.ShowBanner(ev.Text ?? "", 1.7f);
                    if (_app.Audio != null) _app.Audio.Play(SoundId.WaveStart, 0.5f);
                    break;
                case "shot":
                    if (_app.Field == null || !_app.Field.IsPlaced || _app.Fx == null) break;
                    {
                        Vector3 from = _app.Field.LocalToWorld(new Vector3(ev.X, ev.Y, ev.Z));
                        Vector3 to = _app.Field.LocalToWorld(new Vector3(ev.X2, ev.Y2, ev.Z2));
                        WeaponDef wd = _app.Catalog != null ? _app.Catalog.FindWeapon(ev.Text) : null;
                        Color c = MaterialFactory.ParseHex(wd != null ? wd.AccentColorHex : "#2F8CFF", Color.cyan);
                        _app.Fx.Tracer(from, to, c, 0.03f, 0.075f);
                    }
                    break;
                case "explosion":
                    if (_app.Field == null || !_app.Field.IsPlaced || _app.Fx == null) break;
                    {
                        Vector3 pos = _app.Field.LocalToWorld(new Vector3(ev.X, ev.Y, ev.Z));
                        float radius = Mathf.Max(0.3f, ev.B / 100f);
                        if (ev.A == 1)
                        {
                            _app.Fx.ElectricPulse(pos, radius, new Color(0.25f, 0.75f, 1f, 1f));
                            if (_app.Audio != null) _app.Audio.PlayAt(SoundId.Emp, pos, 0.85f);
                        }
                        else
                        {
                            _app.Fx.Explosion(pos, radius, new Color(1f, 0.48f, 0.1f, 1f));
                            if (_app.Audio != null) _app.Audio.PlayAt(SoundId.Explosion, pos, 0.85f);
                        }
                    }
                    break;
                case "device":
                    if (_app.Equipment != null && _app.Field != null && _app.Field.IsPlaced)
                    {
                        _app.Equipment.SpawnRemote(ev.Text, _app.Field.LocalToWorld(new Vector3(ev.X, ev.Y, ev.Z)));
                    }
                    break;
                case "kill":
                    if (_app.UI != null) _app.UI.Toast(ev.Text ?? "");
                    break;
            }
        }

        // ------------------------------------------------------------------ client feedback

        public void ClientHandleHitFeedback(bool killed, string victimName)
        {
            if (_app == null) return;
            if (_app.Audio != null) _app.Audio.Play(killed ? SoundId.Kill : SoundId.Hit, killed ? 0.75f : 0.5f);
            if (_app.UI != null && _app.UI.Hud != null)
            {
                _app.UI.Hud.ShowHitMarker(killed);
                if (!string.IsNullOrEmpty(victimName)) _app.UI.Hud.ShowFeed((killed ? "ELIMINATED " : "HIT ") + victimName);
            }
        }

        public void ClientHandleDamageFeedback(float amount)
        {
            if (_app == null) return;
            if (_app.Audio != null) _app.Audio.Play(SoundId.PlayerHurt, 0.7f);
            if (_app.UI != null && _app.UI.Hud != null) _app.UI.Hud.FlashDamage();
        }

        /// <summary>Returns the local client's lobby entry from the latest snapshot, if any.</summary>
        public LobbyPlayerInfo LocalLobbyInfo
        {
            get
            {
                if (Snapshot == null || Snapshot.Players == null) return null;
                ulong self = LocalClientId;
                for (int i = 0; i < Snapshot.Players.Count; i++)
                {
                    if (Snapshot.Players[i] != null && Snapshot.Players[i].ClientId == self) return Snapshot.Players[i];
                }
                return null;
            }
        }

        /// <summary>Called by the lobby UI to push local alignment results from the current field placement.</summary>
        public void ConfirmAlignmentFromField(float quality)
        {
            if (_app == null || _app.Field == null || !_app.Field.IsPlaced) return;
            RequestAlignment(quality, true);
        }

        /// <summary>Broadcasts a short kill-feed line to every client. The host calls this from its simulation.</summary>
        public void PushKillFeed(string text)
        {
            if (!IsHost) return;
            PushEventAll(new NetEvent { Kind = "kill", Text = text ?? "" });
        }
    }

    /// <summary>Builds kill-feed lines for host-side elimination events.</summary>
    internal static class HashProvider
    {
        public static void PushIfChanged(MultiplayerSession session, string attackerName, string victimName)
        {
            if (session == null) return;
            string text = string.IsNullOrEmpty(victimName) ? (attackerName + " scored") : (attackerName + " eliminated " + victimName);
            session.PushKillFeed(text);
        }
    }
}
