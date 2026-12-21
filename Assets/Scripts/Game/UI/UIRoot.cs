using Offgrid.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Offgrid.Game
{
    /// <summary>Base class for full-screen menu views built in code.</summary>
    public abstract class UiView
    {
        public RectTransform Root { get; protected set; }
        protected GameApp App;
        protected UIRoot UI;

        public bool IsVisible { get { return Root != null && Root.gameObject.activeSelf; } }

        public virtual void Show()
        {
            if (Root != null) Root.gameObject.SetActive(true);
            Refresh();
        }

        public virtual void Hide()
        {
            if (Root != null) Root.gameObject.SetActive(false);
        }

        public virtual void Refresh() { }
        public virtual void Tick(float dt) { }
    }

    /// <summary>
    /// Owns the canvas, all menu views, the combat HUD, toasts, flash banners and the pause overlay.
    /// Views are built once on first use and then only shown, hidden and refreshed.
    /// </summary>
    public sealed class UIRoot : MonoBehaviour
    {
        public HudView Hud { get; private set; }
        public Canvas Canvas { get; private set; }
        public RectTransform SafeRoot { get; private set; }
        public bool PauseOpen { get; private set; }

        private GameApp _app;
        private RectTransform _screenLayer;
        private RectTransform _overlayLayer;
        private RectTransform _toastLayer;
        private UiView _current;

        private MainMenuView _mainMenu;
        private SoloSetupView _soloSetup;
        private SafetyTutorialView _safety;
        private PlacementView _placement;
        private ArmoryView _armory;
        private MarketplaceView _marketplace;
        private InventoryView _inventory;
        private CasesView _cases;
        private ProfileView _profile;
        private SettingsView _settings;
        private ResultsView _results;
        private MultiplayerView _multiplayer;
        private PauseView _pause;

        private CanvasGroup _toastGroup;
        private Text _toastText;
        private float _toastTimer;
        private const float ToastDuration = 2.6f;

        private CanvasGroup _flashGroup;
        private Text _flashText;
        private float _flashTimer;
        private float _flashDuration = 1.6f;

        public static UIRoot Create(GameApp app)
        {
            var go = new GameObject("UIRoot");
            RectTransform rootRt = go.AddComponent<RectTransform>();
            go.transform.SetParent(app.transform, false);
            var ui = go.AddComponent<UIRoot>();
            ui.Build(app, rootRt);
            return ui;
        }

        private void Build(GameApp app, RectTransform rootRt)
        {
            _app = app;
            Canvas = gameObject.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100f;
            gameObject.AddComponent<GraphicRaycaster>();

            if (EventSystem.current == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.transform.SetParent(transform, false);
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
            }

            // Layers
            RectTransform layerRoot = UIKit.Node(transform, "CanvasRoot");
            UIKit.Stretch(layerRoot, 0f, 0f, 0f, 0f);
            SafeRoot = UIKit.Node(layerRoot, "SafeArea");
            SafeRoot.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform hudNode = UIKit.Node(SafeRoot, "HUD");
            Hud = hudNode.gameObject.AddComponent<HudView>();
            Hud.Init(_app, this);

            _screenLayer = UIKit.Node(SafeRoot, "Screens");
            _overlayLayer = UIKit.Node(SafeRoot, "Overlays");
            _toastLayer = UIKit.Node(SafeRoot, "Toasts");
        }

        // ------------------------------------------------------------------ navigation

        private void ShowView(UiView view)
        {
            if (_current != null) _current.Hide();
            _current = view;
            if (_current != null) _current.Show();
            if (PauseOpen)
            {
                PauseOpen = false;
                if (_pause != null) _pause.Hide();
            }
        }

        public void ShowMainMenu()
        {
            if (_mainMenu == null)
            {
                _mainMenu = new MainMenuView();
                _mainMenu.Build(_app, this, _screenLayer);
            }
            ShowView(_mainMenu);
            Hud.SetVisible(false);
        }

        public void ShowSoloSetup()
        {
            if (_soloSetup == null)
            {
                _soloSetup = new SoloSetupView();
                _soloSetup.Build(_app, this, _screenLayer);
            }
            ShowView(_soloSetup);
            Hud.SetVisible(false);
        }

        public void ShowSafetyTutorial()
        {
            if (_safety == null)
            {
                _safety = new SafetyTutorialView();
                _safety.Build(_app, this, _screenLayer);
            }
            ShowView(_safety);
            Hud.SetVisible(false);
        }

        public void ShowPlacement(SoloMatchSetup setup)
        {
            if (_placement == null)
            {
                _placement = new PlacementView();
                _placement.Build(_app, this, _screenLayer);
            }
            _placement.Setup(setup);
            ShowView(_placement);
            Hud.SetVisible(false);
        }

        public void ShowHUD()
        {
            ShowView(null);
            Hud.SetVisible(true);
        }

        public void ShowResults(MatchClaimResult claim, MatchResultInput input, string reason)
        {
            if (_results == null)
            {
                _results = new ResultsView();
                _results.Build(_app, this, _screenLayer);
            }
            _results.SetData(claim, input, reason);
            ShowView(_results);
            Hud.SetVisible(false);
        }

        public void ShowMultiplayer()
        {
            if (_multiplayer == null)
            {
                _multiplayer = new MultiplayerView();
                _multiplayer.Build(_app, this, _screenLayer);
            }
            ShowView(_multiplayer);
            Hud.SetVisible(false);
        }

        public void ShowArmory()
        {
            if (_armory == null)
            {
                _armory = new ArmoryView();
                _armory.Build(_app, this, _screenLayer);
            }
            ShowView(_armory);
            Hud.SetVisible(false);
        }

        public void ShowMarketplace()
        {
            if (_marketplace == null)
            {
                _marketplace = new MarketplaceView();
                _marketplace.Build(_app, this, _screenLayer);
            }
            ShowView(_marketplace);
            Hud.SetVisible(false);
        }

        public void ShowInventory()
        {
            if (_inventory == null)
            {
                _inventory = new InventoryView();
                _inventory.Build(_app, this, _screenLayer);
            }
            ShowView(_inventory);
            Hud.SetVisible(false);
        }

        public void ShowCases()
        {
            if (_cases == null)
            {
                _cases = new CasesView();
                _cases.Build(_app, this, _screenLayer);
            }
            ShowView(_cases);
            Hud.SetVisible(false);
        }

        public void ShowProfile()
        {
            if (_profile == null)
            {
                _profile = new ProfileView();
                _profile.Build(_app, this, _screenLayer);
            }
            ShowView(_profile);
            Hud.SetVisible(false);
        }

        public void ShowSettings()
        {
            if (_settings == null)
            {
                _settings = new SettingsView();
                _settings.Build(_app, this, _screenLayer);
            }
            ShowView(_settings);
            Hud.SetVisible(false);
        }

        // ------------------------------------------------------------------ pause

        public void TogglePause()
        {
            if (_app == null || _app.Flow != AppFlow.Playing) return;
            if (PauseOpen)
            {
                ResumeFromPause();
                return;
            }
            if (_pause == null)
            {
                _pause = new PauseView();
                _pause.Build(_app, this, _overlayLayer);
            }
            _pause.Open();
            PauseOpen = true;
            _app.SetPaused(true);
            if (_app.Audio != null) _app.Audio.PlayUi(SoundId.UiClick, 0.6f);
        }

        public void ResumeFromPause()
        {
            if (_pause != null) _pause.Hide();
            if (PauseOpen)
            {
                PauseOpen = false;
                if (_app != null) _app.SetPaused(false);
            }
        }

        /// <summary>Closes the pause overlay without touching timeScale (used when leaving a match).</summary>
        public void HidePause()
        {
            if (_pause != null) _pause.Hide();
            PauseOpen = false;
            if (_app != null && _app.IsPaused) _app.SetPaused(false);
        }

        // ------------------------------------------------------------------ toast and flash

        public void Toast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            EnsureToast();
            _toastText.text = message;
            _toastTimer = ToastDuration;
            _toastGroup.alpha = 1f;
        }

        private void EnsureToast()
        {
            if (_toastGroup != null) return;
            RectTransform root = UIKit.Node(_toastLayer, "Toast");
            UIKit.BottomStretch(root, 150f, 88f, 260f, 260f);
            _toastGroup = root.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.interactable = false;
            _toastGroup.blocksRaycasts = false;
            Image bg = root.gameObject.AddComponent<Image>();
            bg.sprite = UIKit.BoxSpriteBordered(UIKit.Panel2, UIKit.Blue, 18, 2);
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
            bg.raycastTarget = false;
            _toastText = UIKit.Label(root, "Text", "", 28, UIKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_toastText.gameObject.GetComponent<RectTransform>(), 26f, 26f, 6f, 6f);
            _toastGroup.alpha = 0f;
        }

        public void Flash(string text, Color color, float duration = 1.6f)
        {
            EnsureFlash();
            _flashText.text = text ?? "";
            _flashText.color = color;
            _flashTimer = duration;
            _flashDuration = Mathf.Max(0.1f, duration);
            _flashGroup.alpha = 1f;
            _flashText.gameObject.GetComponent<RectTransform>().localScale = Vector3.one * 1.25f;
        }

        private void EnsureFlash()
        {
            if (_flashGroup != null) return;
            RectTransform root = UIKit.Node(_overlayLayer, "Flash");
            UIKit.Center(root, 0f, 110f, 1600f, 220f);
            _flashGroup = root.gameObject.AddComponent<CanvasGroup>();
            _flashGroup.interactable = false;
            _flashGroup.blocksRaycasts = false;
            _flashGroup.alpha = 0f;
            _flashText = UIKit.Label(root, "Text", "", 110, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(_flashText.gameObject.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_toastGroup != null && _toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastTimer < 0.5f) _toastGroup.alpha = Mathf.Clamp01(_toastTimer / 0.5f);
                if (_toastTimer <= 0f) _toastGroup.alpha = 0f;
            }
            if (_flashGroup != null && _flashTimer > 0f)
            {
                _flashTimer -= dt;
                float t = 1f - Mathf.Clamp01(_flashTimer / _flashDuration);
                float scale = 1f + 0.25f * (1f - Mathf.Clamp01(t * 5f));
                if (_flashText != null) _flashText.gameObject.GetComponent<RectTransform>().localScale = Vector3.one * scale;
                _flashGroup.alpha = t < 0.7f ? 1f : Mathf.Clamp01((1f - t) / 0.3f);
                if (_flashTimer <= 0f) _flashGroup.alpha = 0f;
            }
            if (_current != null && _current.IsVisible) _current.Tick(dt);
        }
    }
}
