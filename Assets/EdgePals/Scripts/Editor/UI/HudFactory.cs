using EdgePals.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Small helpers that build uGUI objects for the HUD prefab: rect transforms placed by
    /// anchor + position + size in 1920x1080 reference pixels, images and outlined TMP texts
    /// that never take raycasts, and big rounded buttons with a 120 px minimum touch area.
    /// </summary>
    internal sealed class HudFactory
    {
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 Top = new Vector2(0.5f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        public static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        public static readonly Vector2 Left = new Vector2(0f, 0.5f);

        private readonly HudTheme _theme;

        public HudFactory(HudTheme theme)
        {
            _theme = theme;
        }

        public HudTheme Theme => _theme;

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>A rect filling its parent.</summary>
        public static RectTransform Stretch(Transform parent, string name)
        {
            RectTransform rect = Rect(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>A sub-canvas: its own batch, so changes in one never rebuild the others.</summary>
        public static Canvas SubCanvas(Transform parent, string name, bool raycasts, int sortingOffset = 0)
        {
            RectTransform rect = Stretch(parent, name);
            var canvas = rect.gameObject.AddComponent<Canvas>();
            if (sortingOffset != 0)
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = sortingOffset;
            }

            if (raycasts)
            {
                rect.gameObject.AddComponent<GraphicRaycaster>();
            }

            return canvas;
        }

        public Image Image(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size,
            Color? color = null)
        {
            RectTransform rect = Rect(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color ?? Color.white;
            image.raycastTarget = false;
            if (sprite == _theme.panel)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 2f;
            }

            return image;
        }

        /// <summary>A radial timer/meter: fills clockwise from the top.</summary>
        public Image RadialRing(Transform parent, string name, Vector2 anchor, Vector2 position, float size, Color color)
        {
            Image ring = Image(parent, name, _theme.ring, anchor, position, new Vector2(size, size), color);
            ring.type = UnityEngine.UI.Image.Type.Filled;
            ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            ring.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            ring.fillClockwise = false;
            ring.fillAmount = 1f;
            return ring;
        }

        public TextMeshProUGUI Text(Transform parent, string name, string text, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.Center, Color? color = null)
        {
            RectTransform rect = Rect(parent, name, anchor, position, size);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _theme.font;
            label.fontSharedMaterial = _theme.outlinedMaterial;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = color ?? _theme.textColor;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = false;
            return label;
        }

        public CanvasGroup Group(GameObject target, float alpha = 1f)
        {
            var group = target.AddComponent<CanvasGroup>();
            group.alpha = alpha;
            group.blocksRaycasts = false;
            group.interactable = false;
            return group;
        }

        /// <summary>
        /// A round icon button: coloured disc, white icon, touch area at least 120 px.
        /// Returns the button; <paramref name="art"/> is the part that squishes.
        /// </summary>
        public HudButton RoundButton(Transform parent, string name, Sprite icon, Vector2 anchor, Vector2 position, float size,
            Color color, out RectTransform art)
        {
            float touch = Mathf.Max(size, HudButton.MinTouchSize);
            RectTransform root = Rect(parent, name, anchor, position, new Vector2(touch, touch));
            root.gameObject.AddComponent<TouchArea>();
            art = Rect(root, "Art", Centre, Vector2.zero, new Vector2(size, size));
            Image(art, "Disc", _theme.circle, Centre, Vector2.zero, new Vector2(size, size), color);
            Image(art, "Icon", icon, Centre, Vector2.zero, new Vector2(size * 0.72f, size * 0.72f));
            var button = root.gameObject.AddComponent<HudButton>();
            button.EditorSetup(art, Group(root.gameObject));
            return button;
        }

        /// <summary>A wide menu button: rounded pill, icon on the left, a short word on the right.</summary>
        public HudButton MenuButton(Transform parent, string name, Sprite icon, string label, Vector2 position, Color color)
        {
            var size = new Vector2(600f, 132f);
            RectTransform root = Rect(parent, name, Centre, position, size);
            root.gameObject.AddComponent<TouchArea>();
            RectTransform art = Rect(root, "Art", Centre, Vector2.zero, size);
            Image(art, "Pill", _theme.panel, Centre, Vector2.zero, size, color);
            Image(art, "Icon", icon, Centre, new Vector2(-220f, 0f), new Vector2(104f, 104f));
            Text(art, "Label", label, Centre, new Vector2(50f, 0f), new Vector2(440f, 110f), 58f, TextAlignmentOptions.Left);
            var button = root.gameObject.AddComponent<HudButton>();
            button.EditorSetup(art, Group(root.gameObject));
            return button;
        }
    }
}
