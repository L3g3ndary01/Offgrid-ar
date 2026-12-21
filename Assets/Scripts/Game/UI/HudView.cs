using Offgrid.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Offgrid.Game
{
    /// <summary>
    /// Combat HUD: health, objective, score, ammo, weapon panel, four equipment buttons, fire trigger,
    /// crosshair, target name label, hit marker, banners, countdown, warnings and the pause button. Uses unscaled time so it
    /// stays readable while the game is paused.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        private GameApp _app;
        private UIRoot _ui;
        private bool _visible;

        private Image _healthFill;
        private Text _healthText;
        private Text _scoreText;
        private Text _objectiveText;
        private Text _statusText;
        private Text _bannerText;
        private Text _countdownText;
        private Text _weaponNameText;
        private Text _ammoText;
        private Text _reloadText;
        private Text _hitMarker;
        private Image _targetPill;
        private Text _targetName;
        private Text _feedText;
        private Image _damageOverlay;
        private Image _fireInner;
        private HoldButton _fireHold;
        private readonly Button[] _equipButtons = new Button[EquipmentController.SlotCount];
        private readonly UiButtonRef[] _equipRefs = new UiButtonRef[EquipmentController.SlotCount];
        private readonly Text[] _equipGlyph = new Text[EquipmentController.SlotCount];
        private readonly Text[] _equipCount = new Text[EquipmentController.SlotCount];

        private float _refreshTimer;
        private float _hitTimer;
        private bool _hitKill;
        private float _damageAlpha;
        private float _mpBannerTime;
        private string _mpBanner = "";
        private float _feedTimer;
        private float _bannerPulse;
        private string _cachedObjective = "\u0000";
        private string _cachedAmmo = "\u0000";
        private string _cachedWeaponName = "\u0000";
        private string _cachedHealth = "\u0000";
        private string _cachedScore = "\u0000";
        private string _cachedTargetName = "\u0000";

        public bool FireHeld { get { return _fireHold != null && _fireHold.Held; } }

        public void Init(GameApp app, UIRoot ui)
        {
            _app = app;
            _ui = ui;
            RectTransform root = GetComponent<RectTransform>();
            if (root == null) root = gameObject.GetComponent<RectTransform>();
            Build(root);
            SetVisible(false);
        }

        private static RectTransform RectOf(Component c)
        {
            return c.gameObject.GetComponent<RectTransform>();
        }

        private void Build(RectTransform root)
        {
            // Damage flash overlay
            _damageOverlay = UIKit.Box(root, "DamageOverlay", ProceduralTextures.RoundedRect(48, 4, Color.white, Color.white, 0), new Color(1f, 0.15f, 0.2f, 0f));
            UIKit.Stretch(RectOf(_damageOverlay), 0f, 0f, 0f, 0f);
            _damageOverlay.raycastTarget = false;

            // Crosshair
            RectTransform cross = UIKit.Node(root, "Crosshair");
            UIKit.Center(cross, 0f, 0f, 60f, 60f);
            Image dot = UIKit.Circle(cross, "Dot", new Color(1f, 1f, 1f, 0.9f));
            UIKit.Center(RectOf(dot), 0f, 0f, 7f, 7f);
            Image up = UIKit.Box(cross, "Up", UIKit.BoxSprite(Color.white, 2), new Color(1f, 1f, 1f, 0.8f));
            UIKit.Center(RectOf(up), 0f, 18f, 3f, 14f);
            Image down = UIKit.Box(cross, "Down", UIKit.BoxSprite(Color.white, 2), new Color(1f, 1f, 1f, 0.8f));
            UIKit.Center(RectOf(down), 0f, -18f, 3f, 14f);
            Image left = UIKit.Box(cross, "Left", UIKit.BoxSprite(Color.white, 2), new Color(1f, 1f, 1f, 0.8f));
            UIKit.Center(RectOf(left), -18f, 0f, 14f, 3f);
            Image right = UIKit.Box(cross, "Right", UIKit.BoxSprite(Color.white, 2), new Color(1f, 1f, 1f, 0.8f));
            UIKit.Center(RectOf(right), 18f, 0f, 14f, 3f);

            // Target name label: shows the name of the enemy under the crosshair.
            _targetPill = UIKit.Panel(root, "TargetName", new Color(0.055f, 0.078f, 0.114f, 0.82f), 14, UIKit.Orange, 2);
            UIKit.Center(RectOf(_targetPill), 0f, -62f, 420f, 36f);
            _targetPill.raycastTarget = false;
            _targetName = UIKit.Label(_targetPill.transform, "Name", "", 22, UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(RectOf(_targetName), 12f, 12f, 2f, 2f);
            _targetPill.gameObject.SetActive(false);

            _hitMarker = UIKit.Label(root, "HitMarker", "X", 46, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Center(RectOf(_hitMarker), 0f, 0f, 120f, 80f);
            _hitMarker.color = new Color(1f, 1f, 1f, 0f);

            // Health panel (top-left)
            Image healthPanel = UIKit.Panel(root, "HealthPanel", new Color(0.055f, 0.078f, 0.114f, 0.88f), 18, UIKit.Line, 2);
            UIKit.TopLeft(RectOf(healthPanel), 28f, 22f, 440f, 92f);
            Text hull = UIKit.Label(healthPanel.transform, "HullLabel", "HULL", 20, UIKit.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.TopLeft(RectOf(hull), 22f, 10f, 120f, 26f);
            _healthText = UIKit.Label(healthPanel.transform, "HealthText", "100", 32, UIKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.TopRight(RectOf(_healthText), 20f, 8f, 130f, 38f);
            Image barBg = UIKit.Box(healthPanel.transform, "BarBg", UIKit.BoxSprite(UIKit.Panel3, 8), Color.white);
            UIKit.BottomLeft(RectOf(barBg), 22f, 20f, 396f, 20f);
            _healthFill = UIKit.Box(barBg.transform, "Fill", UIKit.BoxSprite(UIKit.Green, 8), Color.white);
            UIKit.Stretch(RectOf(_healthFill), 2f, 2f, 2f, 2f);
            RectOf(_healthFill).pivot = new Vector2(0f, 0.5f);

            _scoreText = UIKit.Label(root, "ScoreText", "SCORE 0   KILLS 0", 26, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(RectOf(_scoreText), 36f, 124f, 600f, 36f);

            // Objective + banner
            _objectiveText = UIKit.Label(root, "Objective", "", 26, UIKit.Dim, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.TopCenter(RectOf(_objectiveText), 0f, 20f, 1100f, 38f);
            _statusText = UIKit.Label(root, "Status", "", 28, UIKit.Orange, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.TopCenter(RectOf(_statusText), 0f, 60f, 1100f, 38f);
            _bannerText = UIKit.Label(root, "Banner", "", 60, UIKit.Orange, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.TopCenter(RectOf(_bannerText), 0f, 112f, 1200f, 80f);
            _bannerText.color = new Color(1f, 1f, 1f, 0f);

            _countdownText = UIKit.Label(root, "Countdown", "", 160, UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Center(RectOf(_countdownText), 0f, 120f, 500f, 200f);

            _feedText = UIKit.Label(root, "Feed", "", 24, UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.TopCenter(RectOf(_feedText), 0f, 196f, 1100f, 34f);
            _feedText.color = new Color(1f, 1f, 1f, 0f);

            // Pause button (top-right)
            Button pauseBtn = UIKit.Button(root, "PauseButton", "II", new Color(0.055f, 0.078f, 0.114f, 0.88f), UIKit.Ink, delegate { _ui.TogglePause(); }, 34, UIKit.Line);
            UIKit.TopRight(RectOf(pauseBtn), 24f, 22f, 96f, 84f);

            // Weapon panel (bottom-left)
            Image weaponPanel = UIKit.Panel(root, "WeaponPanel", new Color(0.055f, 0.078f, 0.114f, 0.88f), 18, UIKit.Line, 2);
            UIKit.BottomLeft(RectOf(weaponPanel), 24f, 24f, 600f, 160f);
            _weaponNameText = UIKit.Label(weaponPanel.transform, "WeaponName", "NO WEAPON", 28, UIKit.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.TopLeft(RectOf(_weaponNameText), 22f, 14f, 420f, 36f);
            _ammoText = UIKit.Label(weaponPanel.transform, "Ammo", "0 / 0", 50, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.BottomLeft(RectOf(_ammoText), 22f, 16f, 290f, 62f);
            _reloadText = UIKit.Label(weaponPanel.transform, "ReloadText", "", 22, UIKit.Orange, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.BottomLeft(RectOf(_reloadText), 24f, 86f, 300f, 28f);

            Button reloadBtn = UIKit.Button(weaponPanel.transform, "ReloadButton", "RELOAD", UIKit.BlueDark, UIKit.Ink, delegate
            {
                if (_app != null && _app.Weapons != null) _app.Weapons.StartReload();
            }, 24, UIKit.Blue);
            UIKit.TopRight(RectOf(reloadBtn), 16f, 14f, 150f, 66f);

            Button switchBtn = UIKit.Button(weaponPanel.transform, "SwitchButton", "SWAP", UIKit.Panel3, UIKit.Ink, delegate
            {
                if (_app != null && _ui != null) _app.SwitchWeapon();
            }, 22, UIKit.Line);
            UIKit.BottomRight(RectOf(switchBtn), 16f, 14f, 150f, 56f);

            // Equipment buttons (bottom-right row)
            float slotSize = 136f;
            for (int i = 0; i < EquipmentController.SlotCount; i++)
            {
                int slot = i;
                Button b = UIKit.Button(root, "EquipSlot" + i, "", UIKit.Panel2, UIKit.Ink, delegate
                {
                    if (_app != null && _app.Equipment != null) _app.Equipment.TryUse(slot);
                }, 22, UIKit.Line);
                UIKit.BottomRight(RectOf(b), 24f + (EquipmentController.SlotCount - 1 - i) * (slotSize + 12f), 24f, slotSize, slotSize);
                _equipButtons[i] = b;
                _equipRefs[i] = UIKit.Ref(b);
                _equipGlyph[i] = UIKit.Label(b.transform, "Glyph", "--", 34, UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Center(RectOf(_equipGlyph[i]), 0f, 14f, slotSize, 44f);
                _equipCount[i] = UIKit.Label(b.transform, "Count", "x0", 22, UIKit.Dim, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Center(RectOf(_equipCount[i]), 0f, -30f, slotSize, 30f);
                Text key = UIKit.Label(b.transform, "Key", (i + 1).ToString(), 18, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.TopLeft(RectOf(key), 12f, 6f, 30f, 24f);
                if (_equipRefs[i] != null) _equipRefs[i].Label = _equipGlyph[i];
            }

            // Fire button (big circle, bottom-right above equipment)
            RectTransform fireRoot = UIKit.Node(root, "FireButton");
            UIKit.BottomRight(fireRoot, 44f, 200f, 190f, 190f);
            Image fireOuter = fireRoot.gameObject.AddComponent<Image>();
            fireOuter.sprite = ProceduralTextures.Circle(128);
            fireOuter.color = new Color(0.09f, 0.24f, 0.45f, 0.92f);
            fireOuter.raycastTarget = true;
            _fireHold = fireRoot.gameObject.AddComponent<HoldButton>();
            _fireInner = UIKit.Circle(fireRoot, "Inner", UIKit.Blue, false);
            UIKit.Center(RectOf(_fireInner), 0f, 0f, 148f, 148f);
            Text fireLabel = UIKit.Label(fireRoot, "Label", "FIRE", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Center(RectOf(fireLabel), 0f, 0f, 148f, 50f);

            // Bottom-center hints (simulated controls)
            Text hints = UIKit.Label(root, "Hints", "WASD move  |  hold RIGHT MOUSE + drag to look  |  SPACE fire  |  R reload  |  TAB swap weapon  |  1-4 equipment", 20, new Color(0.6f, 0.68f, 0.8f, 0.75f), TextAnchor.LowerCenter, FontStyle.Normal);
            UIKit.BottomCenter(RectOf(hints), 0f, 8f, 1300f, 28f);
            hints.name = "SimHints";
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        public void ShowHitMarker(bool killed)
        {
            _hitTimer = 0.3f;
            _hitKill = killed;
            if (killed && _app != null) _app.PlayUiSound(SoundId.Kill, 0.7f);
        }

        public void FlashDamage()
        {
            _damageAlpha = 0.5f;
        }

        public void ShowBanner(string text, float seconds)
        {
            _mpBanner = text ?? "";
            _mpBannerTime = seconds;
        }

        public void ShowFeed(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _feedText.text = text;
            _feedTimer = 2.4f;
        }

        private void Update()
        {
            if (!_visible || _app == null) return;
            float dt = Time.unscaledDeltaTime;

            // ---- smooth elements every frame
            if (_hitTimer > 0f)
            {
                _hitTimer -= dt;
                float a = Mathf.Clamp01(_hitTimer / 0.3f);
                _hitMarker.color = _hitKill ? new Color(1f, 0.42f, 0.2f, a) : new Color(1f, 1f, 1f, a);
                RectOf(_hitMarker).localScale = Vector3.one * (1f + (1f - a) * 0.35f);
            }
            else
            {
                _hitMarker.color = new Color(1f, 1f, 1f, 0f);
            }

            if (_damageAlpha > 0f)
            {
                _damageAlpha = Mathf.Max(0f, _damageAlpha - dt * 0.9f);
                Color c = _damageOverlay.color;
                _damageOverlay.color = new Color(c.r, c.g, c.b, _damageAlpha);
            }

            if (_mpBannerTime > 0f) _mpBannerTime -= dt;
            if (_feedTimer > 0f) _feedTimer -= dt;
            _feedText.color = new Color(1f, 0.92f, 0.8f, Mathf.Clamp01(_feedTimer / 0.5f));

            if (_fireInner != null)
            {
                _fireInner.color = FireHeld ? UIKit.Orange : UIKit.Blue;
            }

            // ---- banner and countdown
            string banner = "";
            float bannerTime = 0f;
            bool inMultiplayer = _app.Mp != null && _app.Mp.InMatch;
            SoloMatchDirector solo = _app.Solo;
            if (_mpBannerTime > 0f)
            {
                banner = _mpBanner;
                bannerTime = _mpBannerTime;
            }
            else if (!inMultiplayer && solo != null && solo.BannerTime > 0f)
            {
                banner = solo.BannerText;
                bannerTime = solo.BannerTime;
            }
            _bannerPulse += dt * 5f;
            if (!string.IsNullOrEmpty(banner) && bannerTime > 0f)
            {
                _bannerText.text = banner;
                float a = Mathf.Clamp01(bannerTime * 2.5f);
                _bannerText.color = new Color(1f, 0.62f, 0.22f, a);
                RectOf(_bannerText).localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(_bannerPulse));
            }
            else
            {
                _bannerText.color = new Color(1f, 1f, 1f, 0f);
            }

            string countdown = "";
            if (!inMultiplayer && solo != null && solo.State == SoloMatchState.Countdown)
            {
                countdown = solo.CountdownValue > 0 ? solo.CountdownValue.ToString() : "GO";
            }
            _countdownText.text = countdown;

            // ---- throttled text refresh (avoids per-frame string garbage)
            _refreshTimer -= dt;
            if (_refreshTimer > 0f) return;
            _refreshTimer = 0.07f;

            // Target name under the crosshair: shows who the next shot will hit.
            string targetName = "";
            if (_app.Rig != null && _app.Weapons != null && _app.Weapons.Def != null)
            {
                float aimRange = _app.Weapons.Def.Range;
                if (inMultiplayer)
                {
                    if (_app.Mp.LocalCombatActive)
                    {
                        // PvP modes: hostile player under the crosshair. Co-op modes: enemy drone or zombie under the crosshair.
                        string name = _app.Mp.AimedPlayerName(_app.Rig.AimOrigin, _app.Rig.AimDirection, aimRange);
                        if (string.IsNullOrEmpty(name)) name = _app.Mp.AimedDroneName(_app.Rig.AimOrigin, _app.Rig.AimDirection, aimRange);
                        if (!string.IsNullOrEmpty(name)) targetName = name;
                    }
                }
                else if (solo != null && solo.State == SoloMatchState.Playing && _app.Enemies != null)
                {
                    EnemyController aimed = _app.Enemies.FindAimedEnemy(_app.Rig.AimOrigin, _app.Rig.AimDirection, aimRange);
                    if (aimed != null && aimed.Def != null) targetName = aimed.Def.DisplayName ?? "";
                }
            }
            if (targetName != _cachedTargetName)
            {
                _cachedTargetName = targetName;
                if (string.IsNullOrEmpty(targetName)) _targetPill.gameObject.SetActive(false);
                else
                {
                    _targetName.text = targetName;
                    _targetPill.gameObject.SetActive(true);
                }
            }

            // Health
            PlayerCombatState combat = _app.PlayerCombat;
            if (combat != null)
            {
                float frac = combat.HealthFraction;
                RectOf(_healthFill).localScale = new Vector3(Mathf.Clamp01(frac), 1f, 1f);
                Color hc = frac > 0.5f ? UIKit.Green : (frac > 0.25f ? UIKit.Orange : UIKit.Red);
                _healthFill.color = hc;
                string hp = Mathf.CeilToInt(combat.Health).ToString();
                if (hp != _cachedHealth) { _cachedHealth = hp; _healthText.text = hp; }
            }

            // Objective, score, warnings
            string objective = "";
            string score = "";
            string status = "";
            if (inMultiplayer)
            {
                objective = _app.Mp.MatchObjectiveText ?? "";
                if (!_app.Mp.LocalCombatActive && _app.Mp.InMatch)
                {
                    status = combat != null && combat.IsAlive ? "RESPAWNING..." : "YOU ARE DOWN";
                }
            }
            else if (solo != null)
            {
                objective = solo.State == SoloMatchState.Playing || solo.State == SoloMatchState.Countdown ? solo.ObjectiveText : "";
                score = "SCORE " + solo.Score + "   KILLS " + solo.Eliminations;
            }
            if (objective != _cachedObjective) { _cachedObjective = objective; _objectiveText.text = objective; }
            if (score != _cachedScore) { _cachedScore = score; _scoreText.text = score; }

            // AR warnings and boundary warning
            if (_app.AR != null && _app.AR.ArActive)
            {
                if (_app.AR.TrackingLost) status = "TRACKING LOST - point at the floor and move slowly";
                else if (_app.AR.LowLight || _app.AR.IsLightTooLow()) status = "LOW LIGHT - move to a brighter place";
                else if (_app.AR.SessionStarting) status = _app.AR.StateText;
            }
            if (_app.Field != null && _app.Field.IsPlaced && _app.Rig != null)
            {
                float dist = _app.Field.SignedDistanceToBoundary(_app.Rig.GroundPosition);
                if (dist < 0f) status = "OUTSIDE THE BOUNDARY - step back inside";
                else if (dist < 0.6f && string.IsNullOrEmpty(status)) status = "BOUNDARY AHEAD";
            }
            _statusText.text = status;
            _statusText.color = status.StartsWith("BOUNDARY") || status.StartsWith("LOW LIGHT") ? UIKit.Orange : UIKit.Red;

            // Weapon
            WeaponController weapons = _app.Weapons;
            if (weapons != null && weapons.Def != null)
            {
                string name = weapons.Def.DisplayName;
                if (name != _cachedWeaponName) { _cachedWeaponName = name; _weaponNameText.text = name; }
                string ammo = weapons.AmmoInMag + " / " + weapons.AmmoReserve;
                if (ammo != _cachedAmmo)
                {
                    _cachedAmmo = ammo;
                    _ammoText.text = ammo;
                    _ammoText.color = weapons.AmmoInMag <= Mathf.Max(1, weapons.Def.MagazineSize / 5) ? UIKit.Orange : UIKit.Ink;
                }
                _reloadText.text = weapons.IsReloading ? "RELOADING..." : (weapons.AmmoInMag == 0 && weapons.AmmoReserve == 0 ? "NO AMMO" : "");
            }
            else
            {
                if (_cachedWeaponName != "NO WEAPON") { _cachedWeaponName = "NO WEAPON"; _weaponNameText.text = "NO WEAPON"; _ammoText.text = "0 / 0"; _reloadText.text = ""; }
            }

            // Equipment slots
            EquipmentController eq = _app.Equipment;
            if (eq != null)
            {
                for (int i = 0; i < EquipmentController.SlotCount; i++)
                {
                    EquipmentDef def = eq.SlotDef(i);
                    int count = eq.CountForSlot(i);
                    float cd = eq.CooldownRemaining(i);
                    _equipGlyph[i].text = def != null ? def.IconGlyph : "--";
                    if (def == null) _equipCount[i].text = "EMPTY";
                    else if (cd > 0f) _equipCount[i].text = Mathf.CeilToInt(cd) + "s";
                    else _equipCount[i].text = "x" + count;
                    _equipCount[i].color = def == null ? UIKit.Muted : (count <= 0 ? UIKit.Red : (cd > 0f ? UIKit.Orange : UIKit.Dim));
                    if (_equipRefs[i] != null)
                    {
                        Color fill = def == null ? UIKit.Surface : (count > 0 && cd <= 0f ? UIKit.BlueDark : UIKit.Panel2);
                        if (_equipButtons[i] != null)
                        {
                            Image bg = _equipButtons[i].GetComponent<Image>();
                            if (bg != null) bg.sprite = UIKit.BoxSpriteBordered(fill, UIKit.Line, 14, 2);
                        }
                    }
                }
            }
        }
    }
}
