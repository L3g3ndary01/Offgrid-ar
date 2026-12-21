using System;
using Offgrid.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Offgrid.Game
{
    public enum AppFlow
    {
        Menu = 0,
        SoloSetup = 1,
        Placement = 2,
        Playing = 3,
        Results = 4,
        Multiplayer = 5
    }

    /// <summary>
    /// The root of the running game. Creates every subsystem in code, owns the save data and drives the
    /// menu -> placement -> combat -> results flow.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp I { get; private set; }

        public GameDatabase Database { get; private set; }
        public GameCatalog Catalog { get; private set; }
        public SaveData Save { get; private set; }
        public IRandomSource Rng { get; private set; }
        public SaveStore Store { get; private set; }
        public AudioService Audio { get; private set; }
        public ARService AR { get; private set; }
        public Battlefield Field { get; private set; }
        public PlayerRig Rig { get; private set; }
        public PlayerCombatState PlayerCombat { get; private set; }
        public FxManager Fx { get; private set; }
        public EnemyRegistry Enemies { get; private set; }
        public WeaponController Weapons { get; private set; }
        public EquipmentController Equipment { get; private set; }
        public SoloMatchDirector Solo { get; private set; }
        public MultiplayerSession Mp { get; private set; }
        public UIRoot UI { get; private set; }
        public AppFlow Flow { get; private set; }
        public bool UsingPrimary { get; private set; }
        public WeaponDef PrimaryWeaponDef { get; private set; }
        public WeaponDef SecondaryWeaponDef { get; private set; }
        public bool IsPaused { get; private set; }

        public long NowUnix { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }
        public event Action OnSaveChanged;

        private bool _initialized;
        private bool _dirty;
        private float _autosaveTimer;
        private SoloMatchSetup _pendingSetup;
        private SoloMatchSetup _lastSetup;

        public static GameApp EnsureExists()
        {
            if (I != null) return I;
            var go = new GameObject("OffgridApp");
            return go.AddComponent<GameApp>();
        }

        private void Awake()
        {
            if (I != null && I != this)
            {
                Destroy(gameObject);
                return;
            }
            I = this;
            DontDestroyOnLoad(gameObject);
            Initialize();
        }

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            Database = GameDatabase.LoadOrCreateDefault();
            Catalog = Database.BuildCatalog();
            Store = new SaveStore(Application.persistentDataPath);
            SaveLoadResult load = Store.Load(Catalog, NowUnix);
            Save = load.Data;
            Rng = new SystemRandomSource();

            // --- core services
            var audioGo = new GameObject("AudioService");
            audioGo.transform.SetParent(transform, false);
            Audio = audioGo.AddComponent<AudioService>();
            Audio.Init();
            Audio.ApplySettings(Save.Settings);

            var fxGo = new GameObject("FxManager");
            fxGo.transform.SetParent(transform, false);
            Fx = fxGo.AddComponent<FxManager>();
            Fx.Init();

            AR = ARService.Create(transform);
            AR.Init(false);
            Field = Battlefield.Create(transform);
            Rig = PlayerRig.Create(transform, AR, Field);

            // --- combat
            PlayerCombat = Rig.gameObject.AddComponent<PlayerCombatState>();
            Enemies = new GameObject("Enemies").AddComponent<EnemyRegistry>();
            Enemies.transform.SetParent(transform, false);
            Enemies.Init(this);

            Weapons = Rig.gameObject.AddComponent<WeaponController>();
            Weapons.Init(Rig.Cam, Rig, Fx, Audio);

            Equipment = Rig.gameObject.AddComponent<EquipmentController>();
            Equipment.Init(this);

            var soloGo = new GameObject("SoloMatch");
            soloGo.transform.SetParent(transform, false);
            Solo = soloGo.AddComponent<SoloMatchDirector>();
            Solo.Init(this);

            var mpGo = new GameObject("MultiplayerSession");
            mpGo.transform.SetParent(transform, false);
            Mp = mpGo.AddComponent<MultiplayerSession>();
            Mp.Init(this);

            // --- UI
            UI = UIRoot.Create(this);

            DailyChallengeService.EnsureToday(Save, Catalog, NowUnix);
            RefreshLoadout();
            Flow = AppFlow.Menu;
            UI.ShowMainMenu();
            ApplyQuality(Save.Settings.GraphicsQuality);
            SaveNow();

            if (load.LoadedFromBackup && UI != null) UI.Toast("Save data was damaged. Backup restored.");
            else if (!load.CreatedNew && !string.IsNullOrEmpty(load.Error) && UI != null) UI.Toast(load.Error);
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            if (!_initialized) return;

            if (_dirty)
            {
                _autosaveTimer += Time.unscaledDeltaTime;
                if (_autosaveTimer >= 3f) SaveNow();
            }

            if (Flow == AppFlow.Placement) UpdatePlacement();
            if (Flow == AppFlow.Playing) UpdatePlaying();

            if (Field != null && Field.IsPlaced && Rig != null)
            {
                float distance = Field.SignedDistanceToBoundary(Rig.GroundPosition);
                if (distance < 0f) Field.SetWarningLevel(2);
                else if (distance < 0.6f) Field.SetWarningLevel(1);
                else Field.SetWarningLevel(0);
            }

            if (!Rig.IsAr)
            {
                Rig.ControlEnabled = !IsPaused && (Flow == AppFlow.Playing || Flow == AppFlow.Placement);
            }

            if (Flow == AppFlow.Playing && Input.GetKeyDown(KeyCode.Escape) && UI != null && !IsPaused)
            {
                bool multiplayerMatch = Mp != null && Mp.InMatch;
                if (!multiplayerMatch) UI.TogglePause();
                else UI.TogglePause();
            }
            if (IsPaused && Input.GetKeyDown(KeyCode.Escape) && UI != null)
            {
                UI.TogglePause();
            }
        }

        private void UpdatePlaying()
        {
            float dt = Time.deltaTime;
            if (Weapons != null) Weapons.Tick(dt);
            if (IsPaused) return;

            bool combatActive = Solo != null && Solo.State == SoloMatchState.Playing;
            if (Mp != null && Mp.InMatch) combatActive = Mp.LocalCombatActive;
            if (!combatActive) return;

            bool trigger = UI != null && UI.Hud != null && UI.Hud.FireHeld;
            if (!Rig.IsAr)
            {
                if (Input.GetKey(KeyCode.Space)) trigger = true;
            }
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.X)) Weapons.StartReload();
            if (Input.GetKeyDown(KeyCode.Tab)) SwitchWeapon();
            if (Input.GetKeyDown(KeyCode.Alpha1)) Equipment.TryUse(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Equipment.TryUse(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Equipment.TryUse(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) Equipment.TryUse(3);
            Weapons.HandleTrigger(trigger);
        }

        // ------------------------------------------------------------------ solo flow

        public void RequestSoloStart(SoloMatchSetup setup)
        {
            if (setup == null) return;
            if (Mp != null) Mp.Leave();
            _pendingSetup = setup;
            if (!Save.Settings.TutorialAccepted)
            {
                Flow = AppFlow.SoloSetup;
                UI.ShowSafetyTutorial();
                return;
            }
            BeginPlacement();
        }

        /// <summary>Called by the safety tutorial when the player confirms they understand the rules.</summary>
        public void AcceptSafetyTutorial()
        {
            Save.Settings.TutorialAccepted = true;
            SaveNow();
            if (OnSaveChanged != null) OnSaveChanged();
            if (_pendingSetup != null) BeginPlacement();
            else UI.ShowMainMenu();
        }

        public void DeclineSafetyTutorial()
        {
            _pendingSetup = null;
            Flow = AppFlow.Menu;
            UI.ShowMainMenu();
        }

        private void BeginPlacement()
        {
            if (_pendingSetup == null) return;
            Flow = AppFlow.Placement;
            Solo.Cancel();
            Enemies.DespawnAll();
            Equipment.ClearDeployed();
            Field.Clear();
            AR.SetPlaneDetection(true);
            if (!Rig.IsAr)
            {
                Rig.ResetForMatch();
                Rig.ControlEnabled = true;
            }
            UI.ShowPlacement(_pendingSetup);
        }

        public void CancelPlacement()
        {
            if (AR != null)
            {
                AR.SetPlaneDetection(false);
                AR.ClearPlaneVisuals();
            }
            if (Field != null) Field.Clear();
            if (Rig != null && !Rig.IsAr) Rig.ControlEnabled = false;
            _pendingSetup = null;
            Flow = AppFlow.SoloSetup;
            if (UI != null) UI.ShowSoloSetup();
        }

        private void UpdatePlacement()
        {
            if (_pendingSetup == null) return;
            if (Rig.IsAr)
            {
                if (Input.touchCount > 0)
                {
                    for (int i = 0; i < Input.touchCount; i++)
                    {
                        Touch touch = Input.GetTouch(i);
                        if (touch.phase != TouchPhase.Began) continue;
                        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId)) continue;
                        TryPlaceAtScreenPoint(touch.position);
                        break;
                    }
                }
                return;
            }
            Vector3 screenPoint;
            if (Rig.ConsumePlacementTap(out screenPoint))
            {
                TryPlaceAtScreenPoint(new Vector2(screenPoint.x, screenPoint.y));
            }
        }

        /// <summary>Raycasts from a screen point to the floor and places the field around that point.</summary>
        public bool TryPlaceAtScreenPoint(Vector2 screenPoint)
        {
            if (Flow != AppFlow.Placement || _pendingSetup == null) return false;
            Pose pose;
            if (!AR.TryRaycastFloor(screenPoint, out pose))
            {
                if (UI != null) UI.Toast("Aim at the floor (a flat surface) and tap again.");
                return false;
            }
            PlaceFieldAt(pose.position, Rig.Yaw);
            return true;
        }

        /// <summary>Places the field using the centre of the screen. Used by the "PLACE HERE" button.</summary>
        public bool PlaceAtScreenCenter()
        {
            return TryPlaceAtScreenPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
        }

        private void PlaceFieldAt(Vector3 floorPoint, float yawDegrees)
        {
            SoloMatchSetup setup = _pendingSetup;
            if (setup == null) return;
            float width = Mathf.Clamp(setup.FieldWidth, Battlefield.MinSize, Battlefield.MaxSize);
            float depth = Mathf.Clamp(setup.FieldDepth, Battlefield.MinSize, Battlefield.MaxSize);
            float halfW = width * 0.5f;
            float halfD = depth * 0.5f;

            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 forward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            Vector3 playerGround = Rig.GroundPosition;

            // Start slightly in front of the tap point, then shift the field so the player begins inside it.
            Vector3 center = floorPoint - forward * (halfD * 0.45f);
            float margin = Mathf.Min(0.45f, Mathf.Min(halfW, halfD) * 0.4f);
            Vector3 rel = playerGround - center;
            float localZ = Vector3.Dot(rel, forward);
            float localX = Vector3.Dot(rel, right);
            float shiftZ = 0f, shiftX = 0f;
            if (localZ < -halfD + margin) shiftZ = localZ - (-halfD + margin);
            else if (localZ > halfD - margin) shiftZ = localZ - (halfD - margin);
            if (localX < -halfW + margin) shiftX = localX - (-halfW + margin);
            else if (localX > halfW - margin) shiftX = localX - (halfW - margin);
            center += forward * shiftZ + right * shiftX;
            center.y = floorPoint.y;

            Field.Place(center, yawDegrees, width, depth);
            if (!Rig.IsAr) Rig.PlaceAtFieldEntry();
            FinishPlacement();
        }

        private void FinishPlacement()
        {
            AR.SetPlaneDetection(false);
            AR.ClearPlaneVisuals();
            _lastSetup = _pendingSetup;
            _pendingSetup = null;
            Flow = AppFlow.Playing;
            SetPaused(false);
            Rig.ResetForMatch();
            if (!Rig.IsAr) Rig.ControlEnabled = true;
            RefreshLoadout();
            if (!UsingPrimary || Weapons.Def == null) EquipCurrentWeapon();
            UI.ShowHUD();
            Solo.Begin(_lastSetup);
            Audio.Play(SoundId.UiConfirm, 0.6f);
        }

        public void RestartSolo()
        {
            if (_lastSetup == null)
            {
                ReturnToMenu();
                return;
            }
            SetPaused(false);
            Enemies.DespawnAll();
            Equipment.ClearDeployed();
            if (!Field.IsPlaced)
            {
                _pendingSetup = _lastSetup;
                if (!Save.Settings.TutorialAccepted) { Flow = AppFlow.SoloSetup; UI.ShowSafetyTutorial(); }
                else BeginPlacement();
                return;
            }
            if (!Rig.IsAr) Rig.PlaceAtFieldEntry();
            Rig.ResetForMatch();
            Flow = AppFlow.Playing;
            if (!Rig.IsAr) Rig.ControlEnabled = true;
            RefreshLoadout();
            EquipCurrentWeapon();
            UI.ShowHUD();
            Solo.Begin(_lastSetup);
        }

        public void ReturnToMenu()
        {
            SetPaused(false);
            if (UI != null) UI.HidePause();
            if (Mp != null) Mp.Leave();
            if (Solo != null) Solo.Cancel();
            if (Enemies != null) Enemies.DespawnAll();
            if (Equipment != null) Equipment.ClearDeployed();
            if (AR != null)
            {
                AR.SetPlaneDetection(false);
                AR.ClearPlaneVisuals();
            }
            if (Field != null) Field.Clear();
            if (Rig != null)
            {
                Rig.ResetForMatch();
                if (!Rig.IsAr) Rig.ControlEnabled = false;
            }
            if (Weapons != null) Weapons.Equip(null, true);
            _pendingSetup = null;
            DailyChallengeService.EnsureToday(Save, Catalog, NowUnix);
            Flow = AppFlow.Menu;
            RefreshLoadout();
            if (UI != null) UI.ShowMainMenu();
        }

        // ------------------------------------------------------------------ multiplayer flow

        /// <summary>Called by the multiplayer session when the host starts a match on this device.</summary>
        public void BeginMultiplayerMatch(MultiplayerMatchConfig cfg)
        {
            if (cfg == null) return;
            SetPaused(false);
            if (UI != null) UI.HidePause();
            if (Solo != null) Solo.Cancel();
            if (Enemies != null) Enemies.DespawnAll();
            if (Equipment != null) Equipment.ClearDeployed();
            AR.SetPlaneDetection(false);
            AR.ClearPlaneVisuals();

            float width = Mathf.Clamp(cfg.FieldWidth, Battlefield.MinSize, Battlefield.MaxSize);
            float depth = Mathf.Clamp(cfg.FieldDepth, Battlefield.MinSize, Battlefield.MaxSize);
            if (Field.IsPlaced)
            {
                float yaw = Field.Root.eulerAngles.y;
                Field.Place(Field.Center, yaw, width, depth);
            }
            else
            {
                // Fallback when the player skipped marker alignment: the field starts in front of the player.
                float halfD = depth * 0.5f;
                Vector3 forward = Rig.FlatForward;
                Vector3 center = Rig.GroundPosition + forward * (halfD - 0.55f);
                center.y = 0f;
                Field.Place(center, Rig.Yaw, width, depth);
            }

            Flow = AppFlow.Playing;
            Rig.ResetForMatch();
            if (!Rig.IsAr) Rig.ControlEnabled = true;
            PlayerCombat.ResetForMatch(100f);
            RefreshLoadout();
            EquipCurrentWeapon();
            if (UI != null) UI.ShowHUD();
            Audio.Play(SoundId.UiConfirm, 0.6f);
        }

        /// <summary>Returns the room to the lobby after a multiplayer match (rematch without hosting, joining or aligning again).</summary>
        public void RequestReturnToLobby()
        {
            if (Mp != null) Mp.RequestReturnToLobby();
        }

        /// <summary>
        /// Called when the multiplayer room moves from the results screen back to the lobby. The connection
        /// and the placed battlefield stay, so the group keeps its alignment.
        /// </summary>
        public void OnReturnedToLobby()
        {
            SetPaused(false);
            if (UI != null) UI.HidePause();
            if (Solo != null) Solo.Cancel();
            if (Enemies != null) Enemies.DespawnAll();
            if (Equipment != null) Equipment.ClearDeployed();
            if (AR != null)
            {
                AR.SetPlaneDetection(false);
                AR.ClearPlaneVisuals();
            }
            if (Weapons != null) Weapons.Equip(null, true);
            if (Rig != null && !Rig.IsAr) Rig.ControlEnabled = false;
            Flow = AppFlow.Multiplayer;
            if (UI != null) UI.ShowMultiplayer();
        }

        /// <summary>Opens the multiplayer lobby / browser screen from anywhere in the menu.</summary>
        public void OpenMultiplayerView()
        {
            SetPaused(false);
            if (UI != null) UI.HidePause();
            if (Solo != null) Solo.Cancel();
            if (Enemies != null) Enemies.DespawnAll();
            if (Equipment != null) Equipment.ClearDeployed();
            if (AR != null)
            {
                AR.SetPlaneDetection(false);
                AR.ClearPlaneVisuals();
            }
            if (Field != null) Field.Clear();
            if (Weapons != null) Weapons.Equip(null, true);
            Flow = AppFlow.Multiplayer;
            if (UI != null) UI.ShowMultiplayer();
        }

        /// <summary>Called by the lobby UI when the local player confirms alignment (marker placed the field).</summary>
        public void OnLobbyAlignmentPlaced()
        {
            if (Field == null || !Field.IsPlaced) return;
            float quality = 0.85f;
            if (AR != null && AR.Mode == ArMode.Ar && AR.TrackingLimited) quality = 0.5f;
            if (Mp != null) Mp.ConfirmAlignmentFromField(quality);
            SaveNow();
        }

        /// <summary>
        /// Called when this phone loses the connection to the host during a multiplayer match. The player can
        /// press RECONNECT on the multiplayer screen within the rejoin window. The placed battlefield is kept,
        /// so a rejoin does not need a new alignment.
        /// </summary>
        public void OnDisconnectedFromMatch(string message)
        {
            SetPaused(false);
            if (UI != null) UI.HidePause();
            if (Enemies != null) Enemies.DespawnAll();
            if (Equipment != null) Equipment.ClearDeployed();
            if (AR != null)
            {
                AR.SetPlaneDetection(false);
                AR.ClearPlaneVisuals();
            }
            if (Weapons != null) Weapons.Equip(null, true);
            if (Rig != null && !Rig.IsAr) Rig.ControlEnabled = false;
            Flow = AppFlow.Multiplayer;
            if (UI != null)
            {
                UI.ShowMultiplayer();
                if (!string.IsNullOrEmpty(message)) UI.Toast(message);
            }
        }

        // ------------------------------------------------------------------ match results

        /// <summary>Called by the solo director or the multiplayer session when a match ends.</summary>
        public void OnMatchFinished(MatchResultInput input, string reason)
        {
            if (input == null) return;
            SetPaused(false);
            if (UI != null) UI.HidePause();
            Enemies.DespawnAll();
            Equipment.ClearDeployed();
            AR.SetPlaneDetection(false);
            AR.ClearPlaneVisuals();
            Flow = AppFlow.Results;

            MatchClaimResult claim = RewardService.ClaimMatchRewards(Save, input, Catalog, NowUnix);
            SaveNow();
            if (OnSaveChanged != null) OnSaveChanged();
            if (UI != null) UI.ShowResults(claim, input, reason ?? "");
        }

        // ------------------------------------------------------------------ loadout and weapons

        public void RefreshLoadout()
        {
            if (Save == null || Catalog == null) return;
            PrimaryWeaponDef = !string.IsNullOrEmpty(Save.Loadout.PrimaryWeaponId) ? Catalog.FindWeapon(Save.Loadout.PrimaryWeaponId) : null;
            SecondaryWeaponDef = !string.IsNullOrEmpty(Save.Loadout.SecondaryWeaponId) ? Catalog.FindWeapon(Save.Loadout.SecondaryWeaponId) : null;
            if (SecondaryWeaponDef == null) SecondaryWeaponDef = Catalog.FindWeapon(GameDefaults.DefaultPistolId);
            if (PrimaryWeaponDef == SecondaryWeaponDef) PrimaryWeaponDef = null;
            if (UsingPrimary && PrimaryWeaponDef == null) UsingPrimary = false;
            if (!UsingPrimary && SecondaryWeaponDef == null) UsingPrimary = PrimaryWeaponDef != null;
            if (Equipment != null) Equipment.RefreshLoadout();
            if (Flow == AppFlow.Playing && Weapons != null) EquipCurrentWeapon();
        }

        public void EquipCurrentWeapon()
        {
            WeaponDef def = UsingPrimary && PrimaryWeaponDef != null ? PrimaryWeaponDef : SecondaryWeaponDef;
            if (Weapons != null) Weapons.Equip(def, true);
            if (Equipment != null) Equipment.RefreshLoadout();
        }

        public void SwitchWeapon()
        {
            if (PrimaryWeaponDef == null && SecondaryWeaponDef == null) return;
            if (PrimaryWeaponDef != null && SecondaryWeaponDef != null) UsingPrimary = !UsingPrimary;
            EquipCurrentWeapon();
            if (Audio != null) Audio.PlayUi(SoundId.UiClick, 0.6f);
        }

        // ------------------------------------------------------------------ save and settings

        public void NotifySaveChanged()
        {
            _dirty = true;
            _autosaveTimer = 0f;
            if (OnSaveChanged != null) OnSaveChanged();
        }

        public bool SaveNow()
        {
            if (Store == null || Save == null) return false;
            _dirty = false;
            return Store.Save(Save);
        }

        public void PlayUiSound(SoundId id, float volume = 0.7f)
        {
            if (Audio != null) Audio.PlayUi(id, volume);
        }

        /// <summary>Deletes the local save and starts a fresh profile. Used by Settings -> Reset progress.</summary>
        public void ResetProgress()
        {
            if (Mp != null) Mp.Leave();
            if (Solo != null) Solo.Cancel();
            if (Enemies != null) Enemies.DespawnAll();
            if (Equipment != null) Equipment.ClearDeployed();
            if (Field != null) Field.Clear();
            if (Weapons != null) Weapons.Equip(null, true);
            Store.DeleteAll();
            Save = SaveCodec.CreateNew(Catalog, NowUnix);
            DailyChallengeService.EnsureToday(Save, Catalog, NowUnix);
            UsingPrimary = false;
            RefreshLoadout();
            if (Audio != null) Audio.ApplySettings(Save.Settings);
            ApplyQuality(Save.Settings.GraphicsQuality);
            _dirty = false;
            SaveNow();
            if (OnSaveChanged != null) OnSaveChanged();
        }

        public void ApplySettings()
        {
            if (Audio != null) Audio.ApplySettings(Save.Settings);
            ApplyQuality(Save.Settings.GraphicsQuality);
            RefreshLoadout();
            SaveNow();
            if (OnSaveChanged != null) OnSaveChanged();
        }

        private static void ApplyQuality(int quality)
        {
            int level = Mathf.Clamp(quality, 0, 2);
            if (QualitySettings.names != null && QualitySettings.names.Length > 0)
            {
                level = Mathf.Min(level, QualitySettings.names.Length - 1);
            }
            QualitySettings.SetQualityLevel(level, true);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        private void OnApplicationQuit()
        {
            SaveNow();
        }

        private void OnDestroy()
        {
            if (I == this)
            {
                SaveNow();
                Time.timeScale = 1f;
                AudioListener.pause = false;
                I = null;
            }
        }
    }
}
