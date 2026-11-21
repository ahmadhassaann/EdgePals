using System.Collections.Generic;
using System.IO;
using EdgePals.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Lays out the RaceHUD prefab in 1920x1080 reference pixels inside a safe-area root:
    /// place, coins, stars and hearts top-left; progress, round info and callouts top-centre;
    /// pause, score and combo top-right; speedometer bottom-left; power-ups and the signature
    /// button bottom-right (under the right thumb); countdown, popups and finish in the middle.
    ///
    /// Three sub-canvases: Static (panels, labels, bar markers - built once), Dynamic
    /// (everything that changes) and Overlay (pause menu), so a changing number never
    /// rebuilds the panels behind it.
    /// </summary>
    internal static class EdgePalsHudLayout
    {
        // Number texts carry placeholders as long as their longest value: the HUD prewarm then
        // sizes TextMeshPro's buffers once, so a growing number never reallocates mid-race.
        public static void BuildPrefab(HudTheme theme, LocalizationTable strings, string path)
        {
            var f = new HudFactory(theme);
            var root = new GameObject("RaceHUD", typeof(RectTransform)) { layer = 5 };
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = false;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            RectTransform safe = HudFactory.Stretch(root.transform, "SafeArea");
            safe.gameObject.AddComponent<SafeAreaFitter>();
            Transform stat = HudFactory.SubCanvas(safe, "Static", false).transform;
            Transform dyn = HudFactory.SubCanvas(safe, "Dynamic", true).transform;
            Transform overlay = HudFactory.SubCanvas(safe, "Overlay", true, 20).transform;

            var widgets = new List<HudWidget>
            {
                Flash(f, dyn),
                Position(f, dyn),
                Coins(f, stat, dyn),
                Stars(f, dyn),
                Hearts(f, dyn),
                Progress(f, stat, dyn),
                RoundInfo(f, dyn),
                Score(f, stat, dyn),
                Combo(f, dyn),
                Speed(f, stat, dyn),
                PowerUps(f, dyn),
                Signature(f, dyn),
                Callout(f, dyn),
                Countdown(f, dyn),
                Finish(f, dyn),
                Pause(f, dyn, overlay),
                Widget<HapticsWidget>(dyn, "Haptics")
            };

            // P15: tap controls and the coach (Puppy School, first-time hints) go on top of the
            // race HUD but under the pause menu's overlay.
            widgets.Add(TapControls(f, dyn));
            widgets.Add(Coach(f, dyn, root.transform.Find("SafeArea/Dynamic/Signature/SignatureButton") as RectTransform));

            // Left-handed players get the signature button and power-ups on the left, the speedometer on the right.
            var mirrored = new List<RectTransform>();
            foreach (string partPath in new[]
                     {
                         "SafeArea/Dynamic/Signature/SignatureButton", "SafeArea/Dynamic/Signature/Ready",
                         "SafeArea/Dynamic/PowerUps/Timed", "SafeArea/Dynamic/PowerUps/Shield",
                         "SafeArea/Dynamic/Speed/ZoomiesGlow", "SafeArea/Dynamic/Speed/Dial", "SafeArea/Dynamic/Speed/Needle",
                         "SafeArea/Dynamic/Speed/Value", "SafeArea/Dynamic/Speed/Zoomies", "SafeArea/Static/Kmh",
                         "SafeArea/Dynamic/TapControls/Buttons/Left", "SafeArea/Dynamic/TapControls/Buttons/Right",
                         "SafeArea/Dynamic/TapControls/Buttons/Jump", "SafeArea/Dynamic/TapControls/Buttons/Slide"
                     })
            {
                Transform part = root.transform.Find(partPath);
                if (part != null)
                {
                    mirrored.Add((RectTransform)part);
                }
                else
                {
                    Debug.LogWarning("[EdgePals] HUD part not found for left-handed mirroring: " + partPath);
                }
            }

            var controller = root.AddComponent<HudController>();
            controller.EditorSetup(theme, strings, widgets.ToArray(), mirrored.ToArray());

            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        // -----------------------------------------------------------------
        // P15: screen flash, tap controls, coach
        // -----------------------------------------------------------------

        private static HudWidget Flash(HudFactory f, Transform dyn)
        {
            var w = Widget<ScreenFlashWidget>(dyn, "ScreenFlash");
            RectTransform flashRect = HudFactory.Stretch(w.transform, "Flash");
            Image flash = flashRect.gameObject.AddComponent<Image>();
            flash.color = new Color(1f, 1f, 1f, 0f);
            flash.raycastTarget = false;
            flash.enabled = false;

            RectTransform band = HudFactory.Rect(w.transform, "Sweep", HudFactory.Centre, Vector2.zero, new Vector2(900f, 1400f));
            Image sweep = band.gameObject.AddComponent<Image>();
            sweep.sprite = f.Theme.glow;
            sweep.color = new Color(1f, 1f, 1f, 0f);
            sweep.raycastTarget = false;
            sweep.enabled = false;

            w.EditorSetup(flash, sweep);
            return w;
        }

        /// <summary>
        /// Arrows left and right above the speedometer (left thumb), jump and slide above the
        /// power-ups (right thumb). 180 px discs: well over the 120 px minimum touch size.
        /// </summary>
        private static HudWidget TapControls(HudFactory f, Transform dyn)
        {
            var w = Widget<TapControlsWidget>(dyn, "TapControls");
            RectTransform buttons = HudFactory.Stretch(w.transform, "Buttons");
            HudButton left = Arrow(f, buttons, "Left", HudFactory.BottomLeft, new Vector2(150f, 470f), 90f, f.Theme.sky);
            HudButton right = Arrow(f, buttons, "Right", HudFactory.BottomLeft, new Vector2(360f, 470f), -90f, f.Theme.sky);
            HudButton jump = Arrow(f, buttons, "Jump", HudFactory.BottomRight, new Vector2(-180f, 520f), 0f, f.Theme.mint);
            HudButton slide = Arrow(f, buttons, "Slide", HudFactory.BottomRight, new Vector2(-400f, 520f), 180f, f.Theme.coral);
            buttons.gameObject.SetActive(false);
            w.EditorSetup(buttons.gameObject, left, right, jump, slide);
            return w;
        }

        private static HudButton Arrow(HudFactory f, Transform parent, string name, Vector2 anchor, Vector2 position, float degrees, Color color)
        {
            HudButton button = f.RoundButton(parent, name, f.Theme.arrow, anchor, position, 180f, color, out RectTransform art);
            art.Find("Icon").localRotation = Quaternion.Euler(0f, 0f, degrees);
            return button;
        }

        private static HudWidget Coach(HudFactory f, Transform dyn, RectTransform signatureButton)
        {
            var w = Widget<CoachWidget>(dyn, "Coach");

            Image panel = f.Image(w.transform, "Caption", f.Theme.panel, HudFactory.Top, new Vector2(0f, -300f), new Vector2(1100f, 150f),
                new Color(1f, 0.97f, 0.9f, 0.95f));
            TMP_Text caption = f.Text(panel.transform, "Text", "Swipe to change lane!", HudFactory.Centre, Vector2.zero,
                new Vector2(1040f, 130f), 64f, TextAlignmentOptions.Center, f.Theme.darkText);
            caption.fontSharedMaterial = f.Theme.font != null ? f.Theme.font.material : caption.fontSharedMaterial;
            caption.textWrappingMode = TextWrappingModes.Normal;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 40f;
            caption.fontSizeMax = 64f;
            panel.gameObject.SetActive(false);

            Image hand = f.Image(w.transform, "GhostHand", f.Theme.hand, HudFactory.Centre, new Vector2(0f, -140f), new Vector2(230f, 230f));
            CanvasGroup handGroup = f.Group(hand.gameObject);
            hand.gameObject.SetActive(false);

            HudButton skip = f.RoundButton(w.transform, "Skip", f.Theme.play, HudFactory.TopRight, new Vector2(-100f, -270f), 140f,
                f.Theme.coral, out RectTransform _);
            TMP_Text skipText = f.Text(skip.transform, "Label", "Skip", HudFactory.Centre, new Vector2(0f, -100f), new Vector2(220f, 60f), 44f);
            skip.gameObject.SetActive(false);

            w.EditorSetup(panel.gameObject, caption, hand.rectTransform, handGroup, signatureButton, skip, skipText);
            return w;
        }

        private static T Widget<T>(Transform parent, string name) where T : HudWidget
        {
            RectTransform rect = HudFactory.Stretch(parent, name);
            return rect.gameObject.AddComponent<T>();
        }

        // -----------------------------------------------------------------
        // Top-left: place, coins, stars, hearts
        // -----------------------------------------------------------------

        private static HudWidget Position(HudFactory f, Transform dyn)
        {
            var w = Widget<PositionWidget>(dyn, "Position");
            RectTransform bounce = HudFactory.Rect(w.transform, "Badge", HudFactory.TopLeft, new Vector2(120f, -120f), new Vector2(190f, 190f));
            Image medal = f.Image(bounce, "Medal", f.Theme.MedalFor(1), HudFactory.Centre, Vector2.zero, new Vector2(190f, 190f),
                f.Theme.PlaceColor(1));
            TMP_Text number = f.Text(bounce, "Number", "99", HudFactory.Centre, new Vector2(-10f, 6f), new Vector2(120f, 120f), 96f);
            TMP_Text suffix = f.Text(bounce, "Suffix", "st", HudFactory.Centre, new Vector2(46f, 30f), new Vector2(70f, 60f), 40f,
                TextAlignmentOptions.Left);
            w.EditorSetup(bounce, medal, number, suffix);
            return w;
        }

        private static HudWidget Coins(HudFactory f, Transform stat, Transform dyn)
        {
            f.Image(stat, "CoinsPill", f.Theme.panel, HudFactory.TopLeft, new Vector2(370f, -72f), new Vector2(240f, 92f),
                new Color(f.Theme.sky.r, f.Theme.sky.g, f.Theme.sky.b, 0.9f));
            var w = Widget<CoinWidget>(dyn, "Coins");
            Image icon = f.Image(w.transform, "CoinIcon", f.Theme.coin, HudFactory.TopLeft, new Vector2(290f, -72f), new Vector2(92f, 92f));
            TMP_Text count = f.Text(w.transform, "Count", "9999", HudFactory.TopLeft, new Vector2(422f, -72f), new Vector2(150f, 80f), 60f,
                TextAlignmentOptions.Left);
            RectTransform layer = HudFactory.Stretch(w.transform, "Flyers");
            var flyers = new RectTransform[10];
            for (int i = 0; i < flyers.Length; i++)
            {
                Image flyer = f.Image(layer, "Flyer" + i, f.Theme.coin, HudFactory.Centre, Vector2.zero, new Vector2(70f, 70f));
                flyer.gameObject.SetActive(false);
                flyers[i] = flyer.rectTransform;
            }

            w.EditorSetup(icon.rectTransform, count, layer, flyers);
            return w;
        }

        private static HudWidget Stars(HudFactory f, Transform dyn)
        {
            var w = Widget<StarWidget>(dyn, "Stars");
            RectTransform group = HudFactory.Stretch(w.transform, "Row");
            Image template = f.Image(group, "StarTemplate", f.Theme.starEmpty, HudFactory.TopLeft, new Vector2(282f, -158f),
                new Vector2(62f, 62f));
            template.gameObject.SetActive(false);
            w.EditorSetup(template, group.gameObject);
            return w;
        }

        private static HudWidget Hearts(HudFactory f, Transform dyn)
        {
            var w = Widget<HeartsWidget>(dyn, "Hearts");
            RectTransform group = HudFactory.Stretch(w.transform, "Row");
            Image template = f.Image(group, "HeartTemplate", f.Theme.heart, HudFactory.TopLeft, new Vector2(66f, -262f),
                new Vector2(70f, 70f));
            template.gameObject.SetActive(false);
            w.EditorSetup(group.gameObject, template);
            return w;
        }

        // -----------------------------------------------------------------
        // Top-centre: progress, round info, callouts
        // -----------------------------------------------------------------

        private static HudWidget Progress(HudFactory f, Transform stat, Transform dyn)
        {
            const float width = 860f;
            var barPosition = new Vector2(-width * 0.5f, -100f);
            var barSize = new Vector2(width, 26f);

            // The bar and its markers are static; the fill and the heads move.
            RectTransform staticBar = HudFactory.Rect(stat, "ProgressBar", HudFactory.Top, barPosition, barSize);
            staticBar.pivot = new Vector2(0f, 0.5f);
            Image track = staticBar.gameObject.AddComponent<Image>();
            track.sprite = f.Theme.panel;
            track.type = UnityEngine.UI.Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 5f;
            track.color = new Color(1f, 1f, 1f, 0.85f);
            track.raycastTarget = false;
            Image marker = f.Image(staticBar, "MarkerTemplate", f.Theme.flag, HudFactory.Left, new Vector2(0f, 40f), new Vector2(48f, 48f));
            marker.gameObject.SetActive(false);

            var w = Widget<ProgressWidget>(dyn, "Progress");
            RectTransform bar = HudFactory.Rect(w.transform, "Bar", HudFactory.Top, barPosition, barSize);
            bar.pivot = new Vector2(0f, 0.5f);
            Image fill = f.Image(bar, "Fill", f.Theme.panel, HudFactory.Centre, Vector2.zero, new Vector2(width - 8f, 16f), f.Theme.mint);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            RectTransform heads = HudFactory.Rect(w.transform, "Heads", HudFactory.Top, barPosition, barSize);
            heads.pivot = new Vector2(0f, 0.5f);
            Image plate = f.Image(heads, "HeadTemplate", f.Theme.circle, HudFactory.Left, Vector2.zero, new Vector2(66f, 66f));
            f.Image(plate.transform, "Head", f.Theme.fallbackHead, HudFactory.Centre, Vector2.zero, new Vector2(62f, 62f));
            plate.gameObject.SetActive(false);

            // The bar group covers both canvases' bar parts.
            GameObject barGroup = staticBar.gameObject;
            TMP_Text distance = f.Text(w.transform, "EndlessDistance", "999999 m", HudFactory.Top, new Vector2(0f, -80f),
                new Vector2(500f, 90f), 64f);
            w.EditorSetup(bar, fill, marker, plate, heads, barGroup, distance);
            return w;
        }

        private static HudWidget RoundInfo(HudFactory f, Transform dyn)
        {
            var w = Widget<RoundInfoWidget>(dyn, "RoundInfo");
            RectTransform group = HudFactory.Stretch(w.transform, "Group");
            TMP_Text round = f.Text(group, "Round", "Round 1/3", HudFactory.Top, new Vector2(0f, -180f), new Vector2(400f, 64f), 46f);
            RectTransform table = HudFactory.Stretch(group, "Table");
            var rows = new Image[4];
            for (int i = 0; i < rows.Length; i++)
            {
                var position = new Vector2(-255f + i * 170f, -250f);
                Image row = f.Image(table, "Row" + i, f.Theme.panel, HudFactory.Top, position, new Vector2(160f, 64f), f.Theme.panelColor);
                f.Text(row.transform, "Place", "1", HudFactory.Left, new Vector2(24f, 0f), new Vector2(40f, 56f), 36f);
                f.Image(row.transform, "Head", f.Theme.fallbackHead, HudFactory.Centre, new Vector2(-14f, 0f), new Vector2(52f, 52f));
                f.Text(row.transform, "Points", "999", HudFactory.Centre, new Vector2(46f, 0f), new Vector2(70f, 56f), 36f);
                rows[i] = row;
            }

            w.EditorSetup(group.gameObject, round, table.gameObject, rows);
            return w;
        }

        private static HudWidget Callout(HudFactory f, Transform dyn)
        {
            var w = Widget<CalloutWidget>(dyn, "Callout");
            CanvasGroup group = f.Group(w.gameObject, 0f);
            RectTransform slide = HudFactory.Rect(w.transform, "Toast", HudFactory.Top, new Vector2(0f, -340f), new Vector2(680f, 100f));
            f.Image(slide, "Pill", f.Theme.panel, HudFactory.Centre, Vector2.zero, new Vector2(680f, 100f),
                new Color(f.Theme.lavender.r, f.Theme.lavender.g, f.Theme.lavender.b, 0.95f));
            Image head = f.Image(slide, "Head", f.Theme.fallbackHead, HudFactory.Left, new Vector2(56f, 0f), new Vector2(84f, 84f));
            TMP_Text label = f.Text(slide, "Label", "You passed Biscuit the Brave!", HudFactory.Centre, new Vector2(40f, 0f), new Vector2(560f, 90f), 46f);
            w.EditorSetup(group, slide, label, head);
            return w;
        }

        // -----------------------------------------------------------------
        // Top-right: score and combo (the pause button is built with the menu)
        // -----------------------------------------------------------------

        private static HudWidget Score(HudFactory f, Transform stat, Transform dyn)
        {
            f.Image(stat, "ScorePill", f.Theme.panel, HudFactory.TopRight, new Vector2(-370f, -72f), new Vector2(300f, 100f),
                new Color(f.Theme.coral.r, f.Theme.coral.g, f.Theme.coral.b, 0.9f));
            var w = Widget<ScoreWidget>(dyn, "Score");
            TMP_Text score = f.Text(w.transform, "Value", "9999999", HudFactory.TopRight, new Vector2(-370f, -72f), new Vector2(280f, 90f), 64f);
            var popups = new TMP_Text[5];
            for (int i = 0; i < popups.Length; i++)
            {
                // Long placeholder: the prewarm sizes the text buffers for the longest popup.
                TMP_Text popup = f.Text(w.transform, "Popup" + i, "+99999 Power-up! Close one!", HudFactory.Centre,
                    new Vector2((i - 2) * 50f, 170f - (i % 2) * 50f), new Vector2(560f, 90f), 58f);
                f.Group(popup.gameObject);
                popup.gameObject.SetActive(false);
                popups[i] = popup;
            }

            w.EditorSetup(score, popups);
            return w;
        }

        private static HudWidget Combo(HudFactory f, Transform dyn)
        {
            var w = Widget<ComboWidget>(dyn, "Combo");
            RectTransform badge = HudFactory.Rect(w.transform, "Badge", HudFactory.TopRight, new Vector2(-370f, -190f), new Vector2(120f, 120f));
            Image glow = f.Image(badge, "Glow", f.Theme.glow, HudFactory.Centre, Vector2.zero, new Vector2(230f, 230f), f.Theme.coinColor);
            Image plate = f.Image(badge, "Plate", f.Theme.circle, HudFactory.Centre, Vector2.zero, new Vector2(116f, 116f), f.Theme.sky);
            TMP_Text label = f.Text(badge, "Label", "x99", HudFactory.Centre, new Vector2(0f, 4f), new Vector2(120f, 90f), 58f);
            w.EditorSetup(badge, glow, label, plate);
            return w;
        }

        // -----------------------------------------------------------------
        // Bottom: speedometer, power-ups, signature move
        // -----------------------------------------------------------------

        private static HudWidget Speed(HudFactory f, Transform stat, Transform dyn)
        {
            var centre = new Vector2(180f, 150f);
            f.Text(stat, "Kmh", "km/h", HudFactory.BottomLeft, centre + new Vector2(0f, -88f), new Vector2(160f, 44f), 30f);
            var w = Widget<SpeedWidget>(dyn, "Speed");
            Image glow = f.Image(w.transform, "ZoomiesGlow", f.Theme.glow, HudFactory.BottomLeft, centre + new Vector2(0f, 40f),
                new Vector2(400f, 400f));
            f.Image(w.transform, "Dial", f.Theme.dial, HudFactory.BottomLeft, centre, new Vector2(280f, 280f));
            Image needle = f.Image(w.transform, "Needle", f.Theme.needle, HudFactory.BottomLeft, centre, new Vector2(280f, 280f));
            TMP_Text speed = f.Text(w.transform, "Value", "999", HudFactory.BottomLeft, centre + new Vector2(0f, -46f),
                new Vector2(160f, 70f), 56f);
            TMP_Text zoomies = f.Text(w.transform, "Zoomies", "Zoomies!", HudFactory.BottomLeft, centre + new Vector2(0f, 168f),
                new Vector2(300f, 64f), 46f, TextAlignmentOptions.Center, f.Theme.coinColor);
            w.EditorSetup(needle.rectTransform, speed, glow, zoomies);
            return w;
        }

        private static HudWidget PowerUps(HudFactory f, Transform dyn)
        {
            var w = Widget<PowerUpWidget>(dyn, "PowerUps");
            RectTransform timed = HudFactory.Rect(w.transform, "Timed", HudFactory.BottomRight, new Vector2(-440f, 135f), new Vector2(180f, 180f));
            f.Image(timed, "Plate", f.Theme.circle, HudFactory.Centre, Vector2.zero, new Vector2(150f, 150f), new Color(1f, 1f, 1f, 0.92f));
            Image ring = f.RadialRing(timed, "Ring", HudFactory.Centre, Vector2.zero, 180f, f.Theme.coinColor);
            Image icon = f.Image(timed, "Icon", f.Theme.coin, HudFactory.Centre, Vector2.zero, new Vector2(118f, 118f));
            f.Image(timed, "SecondsDisc", f.Theme.circle, HudFactory.Centre, new Vector2(62f, -62f), new Vector2(70f, 70f), f.Theme.coral);
            TMP_Text seconds = f.Text(timed, "Seconds", "99", HudFactory.Centre, new Vector2(62f, -60f), new Vector2(70f, 60f), 44f);

            RectTransform shield = HudFactory.Rect(w.transform, "Shield", HudFactory.BottomRight, new Vector2(-440f, 315f), new Vector2(130f, 130f));
            Image shieldRing = f.RadialRing(shield, "Ring", HudFactory.Centre, Vector2.zero, 130f, f.Theme.sky);
            f.Image(shield, "Icon", f.Theme.shield, HudFactory.Centre, Vector2.zero, new Vector2(108f, 108f));
            w.EditorSetup(timed.gameObject, icon, ring, seconds, shield.gameObject, shieldRing);
            return w;
        }

        private static HudWidget Signature(HudFactory f, Transform dyn)
        {
            var w = Widget<SignatureWidget>(dyn, "Signature");
            HudButton button = f.RoundButton(w.transform, "SignatureButton", f.Theme.star, HudFactory.BottomRight,
                new Vector2(-180f, 180f), 210f, f.Theme.lavender, out RectTransform art);
            RectTransform buttonRect = (RectTransform)button.transform;
            buttonRect.sizeDelta = new Vector2(260f, 260f);
            Image glow = f.Image(art, "Glow", f.Theme.glow, HudFactory.Centre, Vector2.zero, new Vector2(380f, 380f), f.Theme.coinColor);
            glow.transform.SetAsFirstSibling();
            Image ring = f.RadialRing(art, "Charge", HudFactory.Centre, Vector2.zero, 250f, f.Theme.coinColor);
            ring.transform.SetSiblingIndex(1);
            Image icon = art.Find("Icon").GetComponent<Image>();
            TMP_Text ready = f.Text(w.transform, "Ready", "Ready!", HudFactory.BottomRight, new Vector2(-180f, 36f),
                new Vector2(260f, 64f), 46f, TextAlignmentOptions.Center, f.Theme.coinColor);
            w.EditorSetup(button, art, icon, ring, glow, ready);
            return w;
        }

        // -----------------------------------------------------------------
        // Centre: countdown and finish
        // -----------------------------------------------------------------

        private static HudWidget Countdown(HudFactory f, Transform dyn)
        {
            var w = Widget<CountdownWidget>(dyn, "Countdown");
            CanvasGroup group = f.Group(w.gameObject, 0f);
            RectTransform pop = HudFactory.Rect(w.transform, "Pop", HudFactory.Centre, new Vector2(0f, 80f), new Vector2(700f, 360f));
            TMP_Text label = f.Text(pop, "Label", "3", HudFactory.Centre, new Vector2(60f, 0f), new Vector2(560f, 340f), 300f);
            Image head = f.Image(pop, "PetHead", f.Theme.fallbackHead, HudFactory.Centre, new Vector2(-250f, -20f), new Vector2(180f, 180f));
            w.EditorSetup(group, pop, label, head);
            return w;
        }

        private static HudWidget Finish(HudFactory f, Transform dyn)
        {
            var w = Widget<FinishWidget>(dyn, "Finish");
            RectTransform bannerGroup = HudFactory.Stretch(w.transform, "Banner");
            CanvasGroup group = f.Group(bannerGroup.gameObject, 0f);
            RectTransform drop = HudFactory.Rect(bannerGroup, "Drop", HudFactory.Centre, Vector2.zero, new Vector2(900f, 420f));
            f.Image(drop, "TitlePill", f.Theme.panel, HudFactory.Centre, new Vector2(0f, 90f), new Vector2(820f, 200f), f.Theme.coral);
            TMP_Text title = f.Text(drop, "Title", "FINISH!", HudFactory.Centre, new Vector2(0f, 94f), new Vector2(800f, 190f), 140f);
            f.Image(drop, "PlacePill", f.Theme.panel, HudFactory.Centre, new Vector2(0f, -100f), new Vector2(640f, 140f), f.Theme.sky);
            Image medal = f.Image(drop, "Medal", f.Theme.MedalFor(1), HudFactory.Centre, new Vector2(-250f, -100f), new Vector2(150f, 150f));
            TMP_Text place = f.Text(drop, "Place", "1st place!", HudFactory.Centre, new Vector2(60f, -100f), new Vector2(480f, 120f), 76f);
            RectTransform confetti = HudFactory.Stretch(w.transform, "Confetti");
            var pieces = new Image[60];
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i] = f.Image(confetti, "Piece" + i, f.Theme.confetti[i % f.Theme.confetti.Length], HudFactory.Centre,
                    Vector2.zero, new Vector2(44f, 44f));
                pieces[i].gameObject.SetActive(false);
            }

            w.EditorSetup(group, drop, title, place, medal, confetti, pieces);
            return w;
        }

        // -----------------------------------------------------------------
        // Pause button and menu
        // -----------------------------------------------------------------

        private static HudWidget Pause(HudFactory f, Transform dyn, Transform overlay)
        {
            var w = Widget<PauseWidget>(dyn, "Pause");
            HudButton pause = f.RoundButton(w.transform, "PauseButton", f.Theme.pause, HudFactory.TopRight, new Vector2(-100f, -100f),
                130f, f.Theme.sky, out _);

            RectTransform menu = HudFactory.Stretch(overlay, "PauseMenu");
            Image dim = menu.gameObject.AddComponent<Image>();
            dim.color = new Color(0.12f, 0.08f, 0.2f, 0.55f);
            dim.raycastTarget = true;
            f.Image(menu, "Panel", f.Theme.panel, HudFactory.Centre, Vector2.zero, new Vector2(780f, 860f), new Color(1f, 0.97f, 0.9f));
            TMP_Text title = f.Text(menu, "Title", "Paused", HudFactory.Centre, new Vector2(0f, 330f), new Vector2(700f, 110f), 86f,
                TextAlignmentOptions.Center, f.Theme.coinColor);

            RectTransform main = HudFactory.Stretch(menu, "Main");
            HudButton[] mainButtons =
            {
                f.MenuButton(main, "Resume", f.Theme.play, "Play", new Vector2(0f, 175f), f.Theme.mint),
                f.MenuButton(main, "Restart", f.Theme.restart, "Restart", new Vector2(0f, 25f), f.Theme.sky),
                f.MenuButton(main, "Settings", f.Theme.gear, "Settings", new Vector2(0f, -125f), f.Theme.lavender),
                f.MenuButton(main, "Quit", f.Theme.home, "Home", new Vector2(0f, -275f), f.Theme.coral)
            };

            RectTransform settings = HudFactory.Stretch(menu, "SettingsPage");
            HudButton[] settingsButtons =
            {
                f.MenuButton(settings, "Music", f.Theme.music, "Music: On", new Vector2(0f, 175f), f.Theme.lavender),
                f.MenuButton(settings, "Sounds", f.Theme.sound, "Sounds: On", new Vector2(0f, 25f), f.Theme.sky),
                f.MenuButton(settings, "Graphics", f.Theme.sparkle, "Graphics: Auto", new Vector2(0f, -125f), f.Theme.mint),
                f.MenuButton(settings, "Back", f.Theme.back, "Back", new Vector2(0f, -275f), f.Theme.coral)
            };
            settings.gameObject.SetActive(false);

            // P10: Quit asks first, with a tick and a cross.
            var menuTheme = AssetDatabase.LoadAssetAtPath<MenuTheme>(EdgePalsCosmeticsContent.MenuThemePath);
            RectTransform confirm = HudFactory.Stretch(menu, "ConfirmPage");
            HudButton yes = f.RoundButton(confirm, "Yes", menuTheme != null ? menuTheme.check : f.Theme.home, HudFactory.Centre,
                new Vector2(-150f, -40f), 200f, f.Theme.mint, out _);
            HudButton no = f.RoundButton(confirm, "No", menuTheme != null ? menuTheme.cross : f.Theme.back, HudFactory.Centre,
                new Vector2(150f, -40f), 200f, f.Theme.coral, out _);
            confirm.gameObject.SetActive(false);
            menu.gameObject.SetActive(false);

            w.EditorSetup(pause, menu.gameObject, main.gameObject, settings.gameObject, title, mainButtons, settingsButtons,
                confirm.gameObject, yes, no);
            return w;
        }
    }
}
