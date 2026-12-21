using System;
using System.Globalization;
using Offgrid.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Offgrid.Game
{
    /// <summary>Extra per-button references so views can restyle buttons and change labels.</summary>
    public sealed class UiButtonRef : MonoBehaviour
    {
        public Image Background;
        public Text Label;
        public Color FillColor;
        public Color DisabledColor = new Color(0.13f, 0.16f, 0.21f, 1f);

        public void SetFill(Color color)
        {
            FillColor = color;
            if (Background != null) Background.sprite = UIKit.BoxSprite(color, 14);
        }

        public void SetEnabled(bool enabled)
        {
            if (Background != null) Background.sprite = UIKit.BoxSprite(enabled ? FillColor : DisabledColor, 14);
            Button button = GetComponent<Button>();
            if (button != null) button.interactable = enabled;
            if (Label != null) Label.color = enabled ? UIKit.Ink : UIKit.Muted;
        }

        public void SetLabel(string text)
        {
            if (Label != null) Label.text = text;
        }
    }

    /// <summary>Button that reports whether it is being held (used for the fire trigger and touch look area).</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool Held { get; private set; }
        public void OnPointerDown(PointerEventData eventData) { Held = true; }
        public void OnPointerUp(PointerEventData eventData) { Held = false; }
        public void OnPointerExit(PointerEventData eventData) { Held = false; }
        private void OnDisable() { Held = false; }
    }

    /// <summary>Keeps a full-screen rect inside the device safe area (notches, rounded corners, home bar).</summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rt;
        private int _w, _h;

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (Screen.width != _w || Screen.height != _h) Apply();
        }

        private void Apply()
        {
            if (_rt == null) return;
            _w = Screen.width;
            _h = Screen.height;
            if (_w <= 0 || _h <= 0) return;
            Rect sa = Screen.safeArea;
            float xMin = Mathf.Clamp01(sa.xMin / _w);
            float yMin = Mathf.Clamp01(sa.yMin / _h);
            float xMax = Mathf.Clamp01(sa.xMax / _w);
            float yMax = Mathf.Clamp01(sa.yMax / _h);
            if (xMax - xMin < 0.2f) { xMin = 0f; xMax = 1f; }
            if (yMax - yMin < 0.2f) { yMin = 0f; yMax = 1f; }
            _rt.anchorMin = new Vector2(xMin, yMin);
            _rt.anchorMax = new Vector2(xMax, yMax);
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Theme, colours, fonts and builders for the runtime uGUI interface.</summary>
    public static class UIKit
    {
        public static readonly Color Bg = Hex("#070A0F");
        public static readonly Color Surface = Hex("#0E141D");
        public static readonly Color Panel2 = Hex("#161E2B");
        public static readonly Color Panel3 = Hex("#1F2B3C");
        public static readonly Color Line = Hex("#27374D");
        public static readonly Color Blue = Hex("#2F8CFF");
        public static readonly Color BlueDark = Hex("#173A66");
        public static readonly Color Orange = Hex("#FF7A1A");
        public static readonly Color OrangeDark = Hex("#66330F");
        public static readonly Color Gold = Hex("#D9A441");
        public static readonly Color Ink = Hex("#EAF1FA");
        public static readonly Color Dim = Hex("#93A4BC");
        public static readonly Color Muted = Hex("#61738C");
        public static readonly Color Green = Hex("#39D98A");
        public static readonly Color Red = Hex("#FF4D5E");
        public static readonly Color Purple = Hex("#9B6BFF");

        private static Font _font;
        private static Sprite _bgGradient;

        public static Color Hex(string hex)
        {
            return MaterialFactory.ParseHex(hex, Color.white);
        }

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        // ------------------------------------------------------------------ layout primitives

        /// <summary>Creates a RectTransform node. Stretches to its parent by default.</summary>
        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        /// <summary>Anchors a node with anchorMin = anchorMax and sets position and size.</summary>
        public static void Pos(RectTransform rt, float anchorX, float anchorY, float pivotX, float pivotY, float x, float y, float width, float height)
        {
            rt.anchorMin = new Vector2(anchorX, anchorY);
            rt.anchorMax = new Vector2(anchorX, anchorY);
            rt.pivot = new Vector2(pivotX, pivotY);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
        }

        public static void TopLeft(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 0f, 1f, 0f, 1f, x, -y, w, h); }
        public static void TopRight(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 1f, 1f, 1f, 1f, -x, -y, w, h); }
        public static void TopCenter(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 0.5f, 1f, 0.5f, 1f, x, -y, w, h); }
        public static void BottomLeft(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 0f, 0f, 0f, 0f, x, y, w, h); }
        public static void BottomRight(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 1f, 0f, 1f, 0f, -x, y, w, h); }
        public static void BottomCenter(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 0.5f, 0f, 0.5f, 0f, x, y, w, h); }
        public static void Center(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 0.5f, 0.5f, 0.5f, 0.5f, x, y, w, h); }
        public static void LeftCenter(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 0f, 0.5f, 0f, 0.5f, x, y, w, h); }
        public static void RightCenter(RectTransform rt, float x, float y, float w, float h) { Pos(rt, 1f, 0.5f, 1f, 0.5f, -x, y, w, h); }

        public static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void TopStretch(RectTransform rt, float top, float height, float left = 0f, float right = 0f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(-(left + right), height);
            rt.anchoredPosition = new Vector2((left - right) * 0.5f, -top);
        }

        public static void BottomStretch(RectTransform rt, float bottom, float height, float left = 0f, float right = 0f)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(-(left + right), height);
            rt.anchoredPosition = new Vector2((left - right) * 0.5f, bottom);
        }

        /// <summary>Horizontal stretch between two margins, centered vertically at y from the parent center.</summary>
        public static void MidStretch(RectTransform rt, float top, float height, float left, float right)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(-(left + right), height);
            rt.anchoredPosition = new Vector2((left - right) * 0.5f, -top);
        }

        // ------------------------------------------------------------------ sprites and graphics

        public static Sprite BoxSprite(Color fill, int radius = 14)
        {
            return ProceduralTextures.RoundedRect(48, radius, fill, fill, 0);
        }

        public static Sprite BoxSpriteBordered(Color fill, Color border, int radius = 14, int borderWidth = 2)
        {
            return ProceduralTextures.RoundedRect(48, radius, fill, border, borderWidth);
        }

        /// <summary>Full-screen dark background with a subtle vertical gradient and scan-line overlay.</summary>
        public static RectTransform Background(Transform parent)
        {
            RectTransform root = Node(parent, "Background");
            if (_bgGradient == null) _bgGradient = ProceduralTextures.VerticalGradient(8, 64, Hex("#06090E"), Hex("#0E1724"));
            Image img = root.gameObject.AddComponent<Image>();
            img.sprite = _bgGradient;
            img.color = Color.white;
            img.raycastTarget = false;
            RectTransform lines = Node(root, "ScanLines");
            Image lineImg = lines.gameObject.AddComponent<Image>();
            lineImg.sprite = ProceduralTextures.ScanLines(32);
            lineImg.color = new Color(1f, 1f, 1f, 0.5f);
            lineImg.raycastTarget = false;
            Image accent = Box(root, "TopGlow", ProceduralTextures.VerticalGradient(8, 32, new Color(0.18f, 0.55f, 1f, 0f), new Color(0.18f, 0.55f, 1f, 0.10f)), Color.white);
            TopStretch(accent.rectTransform, 0f, 260f);
            accent.raycastTarget = false;
            return root;
        }

        public static Image Box(Transform parent, string name, Sprite sprite, Color tint, bool raycast = false)
        {
            RectTransform rt = Node(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border.x > 0f) img.type = Image.Type.Sliced;
            return img;
        }

        public static Image Panel(Transform parent, string name, Color fill, int radius = 18, Color? border = null, int borderWidth = 0)
        {
            Sprite sprite = border.HasValue && borderWidth > 0
                ? ProceduralTextures.RoundedRect(48, radius, fill, border.Value, borderWidth)
                : ProceduralTextures.RoundedRect(48, radius, fill, fill, 0);
            Image img = Box(parent, name, sprite, Color.white, false);
            return img;
        }

        public static Image Circle(Transform parent, string name, Color tint, bool raycast = false)
        {
            Image img = Box(parent, name, ProceduralTextures.Circle(64), tint, raycast);
            img.type = Image.Type.Simple;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int fontSize, Color color, TextAnchor anchor, FontStyle style = FontStyle.Normal, bool wrap = false)
        {
            RectTransform rt = Node(parent, name);
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text ?? "";
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static Button Button(Transform parent, string name, string label, Color fill, Color textColor, UnityAction onClick, int fontSize = 28, Color? border = null)
        {
            RectTransform rt = Node(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = border.HasValue ? BoxSpriteBordered(fill, border.Value, 14, 2) : BoxSprite(fill, 14);
            img.color = Color.white;
            img.raycastTarget = true;
            img.type = Image.Type.Sliced;
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.interactable = true;
            var reff = rt.gameObject.AddComponent<UiButtonRef>();
            reff.Background = img;
            reff.FillColor = fill;
            Text t = Label(rt, "Label", label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.gameObject.GetComponent<RectTransform>(), 12f, 12f, 2f, 2f);
            reff.Label = t;
            if (onClick != null) button.onClick.AddListener(onClick);
            return button;
        }

        public static UiButtonRef Ref(Button button)
        {
            return button != null ? button.GetComponent<UiButtonRef>() : null;
        }

        public static void SetButton(Button button, string label, bool enabled, Color? fill = null)
        {
            UiButtonRef reff = Ref(button);
            if (reff == null) return;
            if (fill.HasValue) reff.FillColor = fill.Value;
            if (label != null) reff.Label.text = label;
            reff.SetEnabled(enabled);
        }

        public static InputField Input(Transform parent, string name, string placeholderText, string initialText, int fontSize, int characterLimit = 32, InputField.ContentType contentType = InputField.ContentType.Standard)
        {
            RectTransform rt = Node(parent, name);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = BoxSpriteBordered(Panel2, Line, 12, 2);
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = true;
            InputField field = rt.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.interactable = true;
            field.characterLimit = characterLimit;
            field.contentType = contentType;
            field.lineType = InputField.LineType.SingleLine;
            Text text = Label(rt, "Text", initialText ?? "", fontSize, Ink, TextAnchor.MiddleLeft);
            Stretch(text.gameObject.GetComponent<RectTransform>(), 18f, 18f, 4f, 4f);
            text.supportRichText = false;
            Text placeholder = Label(rt, "Placeholder", placeholderText ?? "", fontSize, Muted, TextAnchor.MiddleLeft);
            Stretch(placeholder.gameObject.GetComponent<RectTransform>(), 18f, 18f, 4f, 4f);
            placeholder.fontStyle = FontStyle.Italic;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.text = initialText ?? "";
            return field;
        }

        public static Slider Slider(Transform parent, string name, float min, float max, float value, UnityAction<float> onChanged)
        {
            RectTransform rt = Node(parent, name);
            Slider slider = rt.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = false;
            slider.interactable = true;
            RectTransform bg = Node(rt, "Background");
            bg.anchorMin = new Vector2(0f, 0.3f);
            bg.anchorMax = new Vector2(1f, 0.7f);
            bg.offsetMin = Vector2.zero;
            bg.offsetMax = Vector2.zero;
            Image bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.sprite = BoxSprite(Panel3, 10);
            bgImg.type = Image.Type.Sliced;
            bgImg.raycastTarget = true;
            RectTransform fillArea = Node(rt, "FillArea");
            fillArea.anchorMin = new Vector2(0f, 0.3f);
            fillArea.anchorMax = new Vector2(1f, 0.7f);
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;
            RectTransform fill = Node(fillArea, "Fill");
            Image fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = BoxSprite(Blue, 10);
            fillImg.type = Image.Type.Sliced;
            fillImg.raycastTarget = false;
            RectTransform handleArea = Node(rt, "HandleArea");
            RectTransform handle = Node(handleArea, "Handle");
            Pos(handle, 0f, 0.5f, 0.5f, 0.5f, 0f, 0f, 34f, 34f);
            Image handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = BoxSprite(Ink, 10);
            handleImg.type = Image.Type.Sliced;
            handleImg.raycastTarget = true;
            slider.targetGraphic = handleImg;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.value = value;
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        // ------------------------------------------------------------------ formatting

        public static string Coins(long amount)
        {
            return amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static string Time(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            if (total >= 3600) return (total / 3600) + "h " + ((total % 3600) / 60) + "m";
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        public static Color RarityColor(WeaponRarity rarity)
        {
            switch (rarity)
            {
                case WeaponRarity.Common: return Dim;
                case WeaponRarity.Uncommon: return Green;
                case WeaponRarity.Rare: return Blue;
                case WeaponRarity.Epic: return Purple;
                case WeaponRarity.Legendary: return Gold;
            }
            return Dim;
        }

        public static Color RarityColor(CaseRarity rarity)
        {
            switch (rarity)
            {
                case CaseRarity.Standard: return Dim;
                case CaseRarity.Advanced: return Blue;
                case CaseRarity.Elite: return Gold;
            }
            return Dim;
        }

        public static string ModeName(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.Training: return "TRAINING";
                case GameMode.Survival: return "SURVIVAL";
                case GameMode.Elimination: return "ELIMINATION";
                case GameMode.Missions: return "MISSIONS";
                case GameMode.DroneSurvival: return "DRONE SURVIVAL";
                case GameMode.TeamDeathmatch: return "TEAM DEATHMATCH";
                case GameMode.FreeForAll: return "FREE FOR ALL";
                case GameMode.CoopZombieSurvival: return "ZOMBIE SURVIVAL";
                case GameMode.CoopZombieHorde: return "ZOMBIE HORDE";
                case GameMode.SoloZombieHorde: return "ZOMBIE HORDE";
                case GameMode.CoopMission: return "COOP MISSION";
                case GameMode.CaptureTheZone: return "CAPTURE THE ZONE";
            }
            return mode.ToString();
        }

        public static void Clear(Transform container)
        {
            if (container == null) return;
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                GameObject child = container.GetChild(i).gameObject;
                if (child != null) UnityEngine.Object.Destroy(child);
            }
        }

        public static string CategoryName(WeaponCategory category)
        {
            switch (category)
            {
                case WeaponCategory.AssaultRifle: return "ASSAULT RIFLE";
                case WeaponCategory.Pistol: return "PISTOL";
                case WeaponCategory.Sniper: return "SNIPER";
                case WeaponCategory.Shotgun: return "SHOTGUN";
                case WeaponCategory.Heavy: return "HEAVY";
            }
            return "";
        }
    }
}
