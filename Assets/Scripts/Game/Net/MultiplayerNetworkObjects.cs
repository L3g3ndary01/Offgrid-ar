using Offgrid.Core;
using Unity.Netcode;
using UnityEngine;

namespace Offgrid.Game
{
    /// <summary>
    /// Lobby and match-event channel. Lives on one host-spawned NetworkObject. Clients send JSON requests
    /// through one ServerRpc; the host pushes lobby snapshots, match events and results through ClientRpcs.
    /// </summary>
    public sealed class LobbyNet : NetworkBehaviour
    {
        public event System.Action<string> LobbySnapshotReceived;
        public event System.Action<NetEvent> MatchEventReceived;
        public event System.Action<string> MatchStartedReceived;
        public event System.Action<string> MatchEndedReceived;

        [ServerRpc(RequireOwnership = false)]
        public void ClientRequestServerRpc(string request, ServerRpcParams rpcParams = default)
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.HandleClientRequest(rpcParams.Receive.SenderClientId, request);
        }

        [ClientRpc]
        public void LobbySnapshotClientRpc(string json)
        {
            if (LobbySnapshotReceived != null) LobbySnapshotReceived(json);
        }

        [ClientRpc]
        public void MatchEventClientRpc(string json, ClientRpcParams rpcParams = default)
        {
            if (MatchEventReceived != null && MultiplayerSession.I != null)
            {
                NetEvent ev = null;
                try { ev = Json.FromJson<NetEvent>(json); } catch (System.Exception) { }
                if (ev != null) MatchEventReceived(ev);
            }
        }

        [ClientRpc]
        public void MatchStartedClientRpc(string json, ClientRpcParams rpcParams = default)
        {
            if (MatchStartedReceived != null) MatchStartedReceived(json);
        }

        [ClientRpc]
        public void MatchEndedClientRpc(string json)
        {
            if (MatchEndedReceived != null) MatchEndedReceived(json);
        }

        public override void OnNetworkSpawn()
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.RegisterLobby(this);
        }

        public override void OnNetworkDespawn()
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.UnregisterLobby(this);
        }
    }

    /// <summary>
    /// One connected player. The host owns all gameplay variables (health, score, position, alignment).
    /// Each client's own object sends its pose, shots and equipment use to the host.
    /// </summary>
    public sealed class NetPlayer : NetworkBehaviour
    {
        public NetworkVariable<int> Team = new NetworkVariable<int>(0);
        public NetworkVariable<int> Ready = new NetworkVariable<int>(0);
        public NetworkVariable<int> AlignmentReady = new NetworkVariable<int>(0);
        public NetworkVariable<float> AlignmentQuality = new NetworkVariable<float>(0f);
        public NetworkVariable<int> Score = new NetworkVariable<int>(0);
        public NetworkVariable<int> Eliminations = new NetworkVariable<int>(0);
        public NetworkVariable<int> Deaths = new NetworkVariable<int>(0);
        public NetworkVariable<int> Health = new NetworkVariable<int>(100);
        public NetworkVariable<int> MaxHealth = new NetworkVariable<int>(100);
        public NetworkVariable<int> Alive = new NetworkVariable<int>(1);
        public NetworkVariable<Vector3> Pos = new NetworkVariable<Vector3>(Vector3.zero);
        public NetworkVariable<float> Yaw = new NetworkVariable<float>(0f);

        [ServerRpc]
        public void SubmitPoseServerRpc(Vector3 pos, float yaw)
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.ServerHandlePose(OwnerClientId, pos, yaw);
        }

        [ServerRpc]
        public void FireServerRpc(Vector3 origin, Vector3 direction, string weaponId, long targetHint)
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.ServerHandleFire(OwnerClientId, origin, direction, weaponId, targetHint);
        }

        [ServerRpc]
        public void UseEquipmentServerRpc(string equipmentId, Vector3 target)
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.ServerHandleEquipment(OwnerClientId, equipmentId, target);
        }

        [ClientRpc]
        public void HitFeedbackClientRpc(int killed, string victimName, ClientRpcParams rpcParams = default)
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.ClientHandleHitFeedback(killed == 1, victimName);
        }

        [ClientRpc]
        public void DamageFeedbackClientRpc(float amount, ClientRpcParams rpcParams = default)
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.ClientHandleDamageFeedback(amount);
        }

        public override void OnNetworkSpawn()
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.RegisterNetPlayer(this);
        }

        public override void OnNetworkDespawn()
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.UnregisterNetPlayer(this);
        }
    }

    /// <summary>Host-spawned enemy for cooperative modes. Clients render it from network variables only.</summary>
    public sealed class NetEnemy : NetworkBehaviour
    {
        public NetworkVariable<int> EnemyTypeIndex = new NetworkVariable<int>(0);
        public NetworkVariable<int> Rusher = new NetworkVariable<int>(0);
        public NetworkVariable<int> Stunned = new NetworkVariable<int>(0);
        public NetworkVariable<float> Health = new NetworkVariable<float>(50f);
        public NetworkVariable<float> MaxHealth = new NetworkVariable<float>(50f);
        public NetworkVariable<Vector3> Pos = new NetworkVariable<Vector3>(Vector3.zero);
        public NetworkVariable<float> Yaw = new NetworkVariable<float>(0f);

        public override void OnNetworkSpawn()
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.RegisterNetEnemy(this);
        }

        public override void OnNetworkDespawn()
        {
            if (MultiplayerSession.I != null) MultiplayerSession.I.UnregisterNetEnemy(this);
        }
    }

    /// <summary>Client-side renderer for a NetEnemy. Interpolates position and plays local effects.</summary>
    public sealed class NetEnemyView : MonoBehaviour
    {
        public NetEnemy Net;
        private EnemyDef _def;
        private GameObject _model;
        private Vector3 _renderPos;
        private float _renderYaw;
        private bool _built;
        private float _lastHealth = -1f;
        private float _sparkTimer;
        private bool _suppressFx;
        private GameApp _app;

        /// <summary>Stops the death explosion when the view is removed because the match ended or the player left.</summary>
        public void SuppressFx()
        {
            _suppressFx = true;
        }

        public void Bind(GameApp app, NetEnemy net, EnemyDef def, Vector3 startMatchPos, float startYaw)
        {
            _app = app;
            Net = net;
            _def = def;
            _renderPos = startMatchPos;
            _renderYaw = startYaw;
            if (def != null && !_built)
            {
                _built = true;
                _model = ProceduralModels.BuildEnemy(def, transform);
                _lastHealth = def.MaxHealth;
            }
            ApplyTransform();
        }

        private void ApplyTransform()
        {
            if (_app == null || _app.Field == null) return;
            Vector3 world = _app.Field.LocalToWorld(_renderPos);
            transform.position = world;
            float fieldYaw = _app.Field.Root != null ? _app.Field.Root.eulerAngles.y : 0f;
            transform.rotation = Quaternion.Euler(0f, fieldYaw + _renderYaw, 0f);
        }

        private void Update()
        {
            if (Net == null || !Net.IsSpawned || _app == null) return;
            float dt = Time.deltaTime;
            Vector3 target = Net.Pos.Value;
            float targetYaw = Net.Yaw.Value;
            _renderPos = Vector3.Lerp(_renderPos, target, Mathf.Clamp01(dt * 14f));
            _renderYaw = NetUtil.LerpAngle(_renderYaw, targetYaw, Mathf.Clamp01(dt * 10f));
            ApplyTransform();

            float hp = Net.Health.Value;
            if (_lastHealth >= 0f && hp < _lastHealth - 0.01f)
            {
                if (_app.Fx != null) _app.Fx.Impact(transform.position, _def != null ? MaterialFactory.ParseHex(_def.ColorHex, Color.cyan) : Color.cyan);
            }
            _lastHealth = hp;

            if (Net.Stunned.Value == 1)
            {
                _sparkTimer -= dt;
                if (_sparkTimer <= 0f && _app.Fx != null)
                {
                    _sparkTimer = 0.2f;
                    _app.Fx.Burst(transform.position + Random.insideUnitSphere * 0.25f, new Color(0.4f, 0.8f, 1f, 0.9f), 0.07f, 0.3f, 0.2f);
                }
            }
        }

        private void OnDestroy()
        {
            if (!_suppressFx && _app != null && _app.Fx != null && _def != null)
            {
                _app.Fx.Explosion(transform.position, 0.45f + _def.Radius, MaterialFactory.ParseHex(_def.ColorHex, Color.cyan));
                if (_app.Audio != null) _app.Audio.PlayAt(SoundId.Explosion, transform.position, 0.5f, 1.15f);
            }
        }
    }

    /// <summary>Client-side body for another player. Built from primitives with a glowing visor and team colour.</summary>
    public sealed class RemotePlayerView : MonoBehaviour
    {
        public ulong ClientId;
        public string PlayerName = "Operator";
        private Transform _visual;
        private GameApp _app;
        private Vector3 _renderPos;
        private float _renderYaw;
        private float _targetYaw;
        private bool _renderAlive = true;
        private Material _bodyMat;
        private Material _accentMat;
        private int _team = -2;

        public static RemotePlayerView Create(GameApp app, Transform parent, ulong clientId, string name)
        {
            var go = new GameObject("RemotePlayer_" + clientId);
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<RemotePlayerView>();
            view.ClientId = clientId;
            view.PlayerName = name ?? "Operator";
            view._app = app;
            view.Build();
            return view;
        }

        private void Build()
        {
            _visual = transform;
            _bodyMat = MaterialFactory.Lit(new Color(0.16f, 0.2f, 0.27f, 1f), 0.3f);
            _accentMat = MaterialFactory.Lit(new Color(0.18f, 0.55f, 1f, 1f), 2.4f);
            // Base ring
            ProceduralModels.CreatePart(PrimitiveType.Cylinder, "Base", _visual, new Vector3(0f, 0.03f, 0f), new Vector3(0.62f, 0.02f, 0.62f), Vector3.zero, _accentMat);
            // Legs
            ProceduralModels.CreatePart(PrimitiveType.Cube, "LegL", _visual, new Vector3(-0.11f, 0.42f, 0f), new Vector3(0.14f, 0.78f, 0.16f), Vector3.zero, _bodyMat);
            ProceduralModels.CreatePart(PrimitiveType.Cube, "LegR", _visual, new Vector3(0.11f, 0.42f, 0f), new Vector3(0.14f, 0.78f, 0.16f), Vector3.zero, _bodyMat);
            // Torso and shoulders
            ProceduralModels.CreatePart(PrimitiveType.Cube, "Torso", _visual, new Vector3(0f, 1.12f, 0f), new Vector3(0.44f, 0.58f, 0.26f), Vector3.zero, _bodyMat);
            ProceduralModels.CreatePart(PrimitiveType.Cube, "Chest", _visual, new Vector3(0f, 1.2f, 0.135f), new Vector3(0.26f, 0.14f, 0.03f), Vector3.zero, _accentMat);
            ProceduralModels.CreatePart(PrimitiveType.Cube, "ShoulderL", _visual, new Vector3(-0.29f, 1.34f, 0f), new Vector3(0.16f, 0.14f, 0.2f), Vector3.zero, _bodyMat);
            ProceduralModels.CreatePart(PrimitiveType.Cube, "ShoulderR", _visual, new Vector3(0.29f, 1.34f, 0f), new Vector3(0.16f, 0.14f, 0.2f), Vector3.zero, _bodyMat);
            // Head and visor
            ProceduralModels.CreatePart(PrimitiveType.Sphere, "Head", _visual, new Vector3(0f, 1.62f, 0f), new Vector3(0.26f, 0.28f, 0.26f), Vector3.zero, _bodyMat);
            ProceduralModels.CreatePart(PrimitiveType.Cube, "Visor", _visual, new Vector3(0f, 1.64f, 0.12f), new Vector3(0.2f, 0.06f, 0.04f), Vector3.zero, _accentMat);
            // Holo rifle
            ProceduralModels.CreatePart(PrimitiveType.Cube, "Rifle", _visual, new Vector3(0.3f, 1.12f, 0.22f), new Vector3(0.06f, 0.1f, 0.56f), Vector3.zero, _accentMat);
        }

        public void SetTeam(int team, string name)
        {
            PlayerName = string.IsNullOrEmpty(name) ? "Operator" : name;
            if (team == _team) return;
            _team = team;
            Color c = team == 0 ? new Color(0.18f, 0.55f, 1f, 1f) : (team == 1 ? new Color(1f, 0.48f, 0.1f, 1f) : new Color(0.72f, 0.78f, 0.86f, 1f));
            if (team < 0) c = new Color(0.62f, 0.4f, 1f, 1f);
            if (_accentMat != null) _accentMat.color = c;
        }

        public void SetState(Vector3 matchPos, float yaw, bool alive, bool snap)
        {
            if (snap) _renderPos = matchPos;
            Vector3 target = matchPos;
            float dt = Time.deltaTime;
            _renderPos = snap ? matchPos : Vector3.Lerp(_renderPos, target, Mathf.Clamp01(dt * 12f));
            _targetYaw = yaw;
            _renderYaw = snap ? yaw : NetUtil.LerpAngle(_renderYaw, _targetYaw, Mathf.Clamp01(dt * 10f));
            if (_renderAlive != alive)
            {
                _renderAlive = alive;
                if (_visual != null) _visual.gameObject.SetActive(alive);
            }
            if (!alive || _app == null || _app.Field == null) return;
            transform.position = _app.Field.LocalToWorld(_renderPos);
            float fieldYaw = _app.Field.Root != null ? _app.Field.Root.eulerAngles.y : 0f;
            transform.rotation = Quaternion.Euler(0f, fieldYaw + _renderYaw, 0f);
        }
    }
}
