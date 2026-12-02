using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeathWish.Client
{
    internal sealed class MenuLayout
    {
        internal static readonly Color32 Slate = new Color32(20, 36, 58, 255);
        internal static readonly Color32 White = new Color32(245, 249, 255, 255);
        internal static readonly Color32 Amber = new Color32(255, 174, 70, 255);
        internal static readonly Color32 Cyan = new Color32(132, 225, 231, 255);
        private static readonly Color32 Quiet = new Color32(212, 228, 241, 255);
        private readonly Font _textFont;
        private readonly Font _displayFont;
        internal RectTransform Root { get; }

        internal MenuLayout(Transform owner)
        {
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _textFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial Unicode MS", "Arial" }, 28) ?? fallback;
            _displayFont = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Arial Narrow", "Arial" }, 72) ?? fallback;
            var canvasObject = new GameObject("Match menu canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(owner, false);
            Root = (RectTransform)canvasObject.transform;
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1f;
            if (EventSystem.current == null && Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("Menu event system", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(owner, false);
            }
        }

        internal void Dispose()
        {
            if (_textFont != null && _textFont != Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"))
            {
                Object.Destroy(_textFont);
            }
            if (_displayFont != null && _displayFont != _textFont && _displayFont != Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"))
            {
                Object.Destroy(_displayFont);
            }
        }

        internal static RectTransform Node(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        // All menu geometry uses top-left offsets measured in reference-resolution pixels.
        internal static void Place(RectTransform rect, Vector2 anchor, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static MenuSurface Surface(Transform parent, string name, Color left, Color right, float slant = 0)
        {
            RectTransform rect = Node(parent, name);
            var surface = rect.gameObject.AddComponent<MenuSurface>();
            surface.LeftColor = left;
            surface.RightColor = right;
            surface.Slant = slant;
            surface.raycastTarget = false;
            return surface;
        }

        internal Text Label(Transform parent, string value, int size, Color color, bool display = false)
        {
            RectTransform rect = Node(parent, value.Length > 0 ? value : "Status");
            var text = rect.gameObject.AddComponent<Text>();
            text.font = display ? _displayFont : _textFont;
            text.fontStyle = display ? FontStyle.BoldAndItalic : FontStyle.Bold;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        internal Button Button(Transform parent, string label, float x, float y, float width, float height,
            UnityAction action, bool primary = false, bool compact = false)
        {
            MenuSurface surface = Surface(parent, label, Color.white, Color.white, compact ? 3f : 8f);
            Place(surface.rectTransform, Vector2.up, x, y, width, height);
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            ColorBlock colors = button.colors;
            colors.normalColor = primary ? Amber : new Color32(41, 62, 83, 244);
            colors.highlightedColor = primary ? new Color32(255, 208, 125, 255) : new Color32(69, 103, 123, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = primary ? new Color32(246, 154, 52, 255) : new Color32(59, 122, 133, 255);
            colors.fadeDuration = 0.09f;
            button.colors = colors;
            Text name = Label(surface.transform, label, compact ? 18 : primary ? 29 : 22, primary ? Slate : White);
            Stretch(name.rectTransform);
            name.rectTransform.offsetMin = new Vector2(compact ? 0f : 24f, 0f);
            name.alignment = compact ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            button.onClick.AddListener(action);
            return button;
        }

        internal InputField Field(Transform parent, string label, float x, float y, float width, string value, int limit)
        {
            Text caption = Label(parent, label, 16, Quiet);
            Place(caption.rectTransform, Vector2.up, x, y, width, 26);
            MenuSurface background = Surface(parent, label + " 입력", Color.white, Color.white);
            Place(background.rectTransform, Vector2.up, x, y + 30, width, 38);
            background.raycastTarget = true;
            var input = background.gameObject.AddComponent<InputField>();
            input.targetGraphic = background;
            input.characterLimit = limit;
            ColorBlock colors = input.colors;
            colors.normalColor = new Color32(38, 55, 76, 255);
            colors.highlightedColor = new Color32(47, 72, 92, 255);
            colors.selectedColor = new Color32(52, 83, 99, 255);
            input.colors = colors;
            Text text = Label(background.transform, "", 18, White, false);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(10f, 0f);
            text.rectTransform.offsetMax = new Vector2(-8f, 0f);
            text.supportRichText = false;
            input.textComponent = text;
            input.text = value;
            input.selectionColor = new Color(0.38f, 0.72f, 0.77f, 0.6f);
            return input;
        }
    }
}
