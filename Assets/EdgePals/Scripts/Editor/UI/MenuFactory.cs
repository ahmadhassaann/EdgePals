using EdgePals.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Menu building blocks on top of <see cref="HudFactory"/> (P10): icon tiles with a short
    /// localized label, back buttons, scroll lists, panels and badges. Every button's touch area
    /// is at least 120 reference pixels; every label has an icon beside it.
    /// </summary>
    internal sealed class MenuFactory
    {
        public readonly HudFactory H;
        public readonly MenuTheme Menu;

        public MenuFactory(HudFactory hud, MenuTheme menu)
        {
            H = hud;
            Menu = menu;
        }

        public HudTheme Theme => H.Theme;

        /// <summary>A localized label (updates when the language changes).</summary>
        public TextMeshProUGUI Label(Transform parent, string name, string key, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.Center, Color? color = null)
        {
            TextMeshProUGUI text = H.Text(parent, name, key, anchor, position, size, fontSize, alignment, color);
            text.gameObject.AddComponent<LocalizedText>().EditorSetup(key);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * 0.55f;
            text.fontSizeMax = fontSize;
            return text;
        }

        /// <summary>A plain text that the screen fills in (numbers, names).</summary>
        public TextMeshProUGUI Value(Transform parent, string name, string placeholder, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, TextAlignmentOptions alignment = TextAlignmentOptions.Center, Color? color = null)
        {
            TextMeshProUGUI text = H.Text(parent, name, placeholder, anchor, position, size, fontSize, alignment, color);
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * 0.5f;
            text.fontSizeMax = fontSize;
            return text;
        }

        /// <summary>
        /// A big rounded tile: icon on the left (wide tiles) or on top (square tiles) and a
        /// short localized word. Parts: Art/Pill, Art/Icon, Art/Selected, Art/New, Label.
        /// </summary>
        public HudButton Tile(Transform parent, string name, Sprite icon, string labelKey, Vector2 anchor, Vector2 position, Vector2 size,
            Color color, bool selectable = false, bool localizedLabel = true)
        {
            Vector2 touch = new Vector2(Mathf.Max(size.x, HudButton.MinTouchSize), Mathf.Max(size.y, HudButton.MinTouchSize));
            RectTransform root = HudFactory.Rect(parent, name, anchor, position, touch);
            root.gameObject.AddComponent<TouchArea>();
            RectTransform art = HudFactory.Rect(root, "Art", HudFactory.Centre, Vector2.zero, size);
            if (selectable)
            {
                Image ring = H.Image(art, "Selected", Theme.panel, HudFactory.Centre, Vector2.zero, size + new Vector2(22f, 22f), Theme.coinColor);
                ring.gameObject.SetActive(false);
            }

            H.Image(art, "Pill", Theme.panel, HudFactory.Centre, Vector2.zero, size, color);
            bool wide = size.x > size.y * 1.6f;
            if (wide)
            {
                float iconSize = Mathf.Min(size.y * 0.72f, 140f);
                H.Image(art, "Icon", icon, HudFactory.Left, new Vector2(iconSize * 0.5f + 24f, 0f), new Vector2(iconSize, iconSize));
                TileLabel(root, labelKey, new Vector2(iconSize * 0.5f + 12f, 0f), new Vector2(size.x - iconSize - 70f, size.y - 20f),
                    Mathf.Min(58f, size.y * 0.42f), localizedLabel);
            }
            else
            {
                float iconSize = Mathf.Min(size.x, size.y) * 0.55f;
                H.Image(art, "Icon", icon, HudFactory.Centre, new Vector2(0f, size.y * 0.12f), new Vector2(iconSize, iconSize));
                TileLabel(root, labelKey, new Vector2(0f, -size.y * 0.33f), new Vector2(size.x - 16f, size.y * 0.3f),
                    Mathf.Min(40f, size.y * 0.22f), localizedLabel);
            }

            Badge(art, size);
            var button = root.gameObject.AddComponent<HudButton>();
            button.EditorSetup(art, H.Group(root.gameObject));
            return button;
        }

        /// <summary>The tile's label: localized, or (for labels showing a state) filled in by the screen.</summary>
        private void TileLabel(Transform root, string key, Vector2 position, Vector2 size, float fontSize, bool localized)
        {
            if (localized)
            {
                Label(root, "Label", key, HudFactory.Centre, position, size, fontSize);
            }
            else
            {
                Value(root, "Label", key, HudFactory.Centre, position, size, fontSize);
            }
        }

        /// <summary>A small "NEW" badge in a tile's corner, hidden by default.</summary>
        public void Badge(Transform art, Vector2 size)
        {
            Image badge = H.Image(art, "New", Theme.panel, HudFactory.Centre, new Vector2(size.x * 0.5f - 34f, size.y * 0.5f - 18f),
                new Vector2(96f, 46f), Theme.coral);
            Label(badge.transform, "Text", "menu.new", HudFactory.Centre, Vector2.zero, new Vector2(90f, 42f), 30f);
            badge.gameObject.SetActive(false);
        }

        public HudButton Back(Transform parent)
        {
            return H.RoundButton(parent, "Back", Theme.back, HudFactory.TopLeft, new Vector2(100f, -100f), 130f, Theme.coral, out _);
        }

        public TextMeshProUGUI Title(Transform parent, string key)
        {
            return Label(parent, "Title", key, HudFactory.Top, new Vector2(0f, -95f), new Vector2(1000f, 120f), 84f, TextAlignmentOptions.Center,
                Theme.coinColor);
        }

        public Image Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color? color = null)
        {
            return H.Image(parent, name, Theme.panel, anchor, position, size, color ?? new Color(1f, 0.97f, 0.9f, 0.94f));
        }

        /// <summary>A scroll view; cards are laid out in <paramref name="content"/> by a layout group.</summary>
        public ScrollRect Scroll(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, bool horizontal,
            out RectTransform content)
        {
            RectTransform root = HudFactory.Rect(parent, name, anchor, position, size);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = HudFactory.Stretch(root, "Viewport");
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<TouchArea>();
            content = HudFactory.Rect(viewport, "Content", horizontal ? HudFactory.Left : HudFactory.Top, Vector2.zero, size);
            content.pivot = horizontal ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 1f);
            if (horizontal)
            {
                content.anchorMin = new Vector2(0f, 0f);
                content.anchorMax = new Vector2(0f, 1f);
                var row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
                row.spacing = 26f;
                row.padding = new RectOffset(20, 20, 0, 0);
                row.childAlignment = TextAnchor.MiddleLeft;
                row.childControlWidth = false;
                row.childControlHeight = false;
                row.childForceExpandWidth = false;
                row.childForceExpandHeight = false;
            }
            else
            {
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = new Vector2(1f, 1f);
                content.sizeDelta = new Vector2(0f, size.y);
                var grid = content.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(190f, 190f);
                grid.spacing = new Vector2(18f, 18f);
                grid.padding = new RectOffset(12, 12, 12, 12);
                grid.childAlignment = TextAnchor.UpperCenter;
            }

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = horizontal ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = horizontal ? ContentSizeFitter.FitMode.Unconstrained : ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            return scroll;
        }

        /// <summary>A button that is a rounded pill with one big text (number pad keys).</summary>
        public HudButton TextButton(Transform parent, string name, string text, Vector2 position, Vector2 size, Color color)
        {
            RectTransform root = HudFactory.Rect(parent, name, HudFactory.Centre, position,
                new Vector2(Mathf.Max(size.x, HudButton.MinTouchSize), Mathf.Max(size.y, HudButton.MinTouchSize)));
            root.gameObject.AddComponent<TouchArea>();
            RectTransform art = HudFactory.Rect(root, "Art", HudFactory.Centre, Vector2.zero, size);
            H.Image(art, "Pill", Theme.panel, HudFactory.Centre, Vector2.zero, size, color);
            Value(root, "Label", text, HudFactory.Centre, Vector2.zero, size, size.y * 0.55f);
            var button = root.gameObject.AddComponent<HudButton>();
            button.EditorSetup(art, H.Group(root.gameObject));
            return button;
        }

        /// <summary>A vertical scroll view holding one long text ("Body").</summary>
        public TextMeshProUGUI ScrollText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize)
        {
            RectTransform root = HudFactory.Rect(parent, name, HudFactory.Centre, position, size);
            Panel(root, "Back", HudFactory.Centre, Vector2.zero, size, new Color(1f, 0.97f, 0.9f, 0.9f));
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = HudFactory.Stretch(root, "Viewport");
            viewport.offsetMin = new Vector2(30f, 30f);
            viewport.offsetMax = new Vector2(-30f, -30f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<TouchArea>();
            RectTransform content = HudFactory.Rect(viewport, "Content", HudFactory.Top, Vector2.zero, new Vector2(0f, 100f));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, 100f);
            var column = content.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childControlHeight = true;
            column.childControlWidth = true;
            column.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            TextMeshProUGUI body = H.Text(content, "Body", "...", HudFactory.Top, Vector2.zero, new Vector2(size.x - 60f, 100f), fontSize,
                TextAlignmentOptions.TopLeft, Theme.darkText);
            body.fontSharedMaterial = Theme.font.material;
            body.textWrappingMode = TextWrappingModes.Normal;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 30f;
            return body;
        }

        /// <summary>Coin and star counters, top-right (<see cref="CurrencyBar"/>).</summary>
        public CurrencyBar Currency(Transform parent, float rightOffset)
        {
            RectTransform root = HudFactory.Rect(parent, "Currency", HudFactory.TopRight, new Vector2(-rightOffset - 280f, -95f), new Vector2(560f, 110f));
            Panel(root, "CoinPill", HudFactory.Centre, new Vector2(-140f, 0f), new Vector2(260f, 96f), new Color(Theme.sky.r, Theme.sky.g, Theme.sky.b, 0.92f));
            Image coin = H.Image(root, "CoinIcon", Theme.coin, HudFactory.Centre, new Vector2(-230f, 0f), new Vector2(96f, 96f));
            TextMeshProUGUI coins = Value(root, "Coins", "99999", HudFactory.Centre, new Vector2(-110f, 0f), new Vector2(170f, 80f), 56f,
                TextAlignmentOptions.Left);
            Panel(root, "StarPill", HudFactory.Centre, new Vector2(150f, 0f), new Vector2(240f, 96f), new Color(Theme.coral.r, Theme.coral.g, Theme.coral.b, 0.92f));
            H.Image(root, "StarIcon", Theme.star, HudFactory.Centre, new Vector2(65f, 0f), new Vector2(92f, 92f));
            TextMeshProUGUI stars = Value(root, "Stars", "9999", HudFactory.Centre, new Vector2(180f, 0f), new Vector2(150f, 80f), 56f,
                TextAlignmentOptions.Left);
            var bar = root.gameObject.AddComponent<CurrencyBar>();
            bar.EditorSetup(coins, stars, coin.rectTransform);
            return bar;
        }

        /// <summary>A soft full-screen veil over the 3D stage, so busy screens stay easy to read.</summary>
        public void Backdrop(Transform parent)
        {
            RectTransform veil = HudFactory.Stretch(parent, "Backdrop");
            Image image = veil.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 0.97f, 0.92f, 0.82f);
            image.raycastTarget = false;
            veil.SetAsFirstSibling();
        }

        /// <summary>Dims the screen behind a popup and catches stray taps.</summary>
        public void Dim(Transform parent)
        {
            RectTransform dim = HudFactory.Stretch(parent, "Dim");
            Image image = dim.gameObject.AddComponent<Image>();
            image.color = new Color(0.12f, 0.08f, 0.2f, 0.55f);
            image.raycastTarget = true;
        }
    }
}
