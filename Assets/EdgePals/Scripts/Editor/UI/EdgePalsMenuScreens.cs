using System.Collections.Generic;
using EdgePals.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Lays out every menu screen (P10) in 1920x1080 reference pixels and saves each as its own
    /// prefab in Prefabs/UI/Menus. Parts are named the way the screens look them up
    /// (<c>Part("Buttons/Play")</c>). Big icon tiles with short words, the pet on its podium
    /// in the open middle-left, back buttons top-left, counters top-right.
    /// </summary>
    internal static class EdgePalsMenuScreens
    {
        public const string Folder = "Assets/EdgePals/Prefabs/UI/Menus";

        /// <summary>Builds every screen prefab; returns them in router order (home first).</summary>
        public static List<GameObject> BuildAll(MenuFactory m)
        {
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Folder);
            var prefabs = new List<GameObject>
            {
                Save(Main(m)),
                Save(PetSelect(m)),
                Save(RaceSetup(m)),
                Save(Wardrobe(m)),
                Save(Settings(m)),
                Save(HowTo(m)),
                Save(Credits(m)),
                Save(ParentGate(m)),
                Save(ParentArea(m)),
                Save(Online(m)),
                Save(Join(m)),
                Save(Lobby(m)),
                Save(EdgePalsProgressionScreens.Album(m, id => Screen<AlbumScreen>(id))),
                Save(EdgePalsProgressionScreens.Trophies(m, id => Screen<TrophiesScreen>(id))),
                Save(Confirm(m)),
                Save(Message(m))
            };
            return prefabs;
        }

        private static GameObject Save(GameObject root)
        {
            try
            {
                return PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + root.name + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static T Screen<T>(string id, bool popup = false) where T : MenuScreen
        {
            var go = new GameObject("Screen_" + id, typeof(RectTransform), typeof(CanvasGroup)) { layer = 5 };
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var screen = go.AddComponent<T>();
            screen.EditorSetup(id, popup);
            return screen;
        }

        // -----------------------------------------------------------------
        // Home
        // -----------------------------------------------------------------

        private static GameObject Main(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<MainMenuScreen>("main");
            Transform root = screen.transform;
            Sprite logo = EdgePals.EditorTools.Build.EdgePalsAppIcons.LogoSprite();
            if (logo != null)
            {
                // P17: the game's logo artwork (wordmark with Biscuit), about 2:1.
                float height = 250f;
                float width = height * logo.rect.width / logo.rect.height;
                m.H.Image(root, "Logo", logo, HudFactory.TopLeft, new Vector2(30f + width * 0.5f, -20f - height * 0.5f), new Vector2(width, height));
            }
            else
            {
                m.H.Image(root, "LogoPaw", t.coin, HudFactory.TopLeft, new Vector2(110f, -110f), new Vector2(130f, 130f));
                m.Label(root, "Logo", "menu.title", HudFactory.TopLeft, new Vector2(470f, -110f), new Vector2(620f, 160f), 128f,
                    TextAlignmentOptions.Left, t.coinColor);
            }
            m.Currency(root, 190f);

            RectTransform buttons = HudFactory.Stretch(root, "Buttons");
            m.Tile(buttons, "Play", m.Menu.trophy, "menu.play", HudFactory.Centre, new Vector2(470f, 200f), new Vector2(580f, 240f), t.mint);
            m.Tile(buttons, "QuickRace", t.finishFlag, "menu.quickrace", HudFactory.Centre, new Vector2(470f, -40f), new Vector2(580f, 180f), t.sky);
            m.Tile(buttons, "Endless", m.Menu.infinity, "menu.endless", HudFactory.Centre, new Vector2(470f, -240f), new Vector2(580f, 180f), t.lavender);
            m.Tile(buttons, "Friends", m.Menu.friends, "menu.friends", HudFactory.BottomLeft, new Vector2(130f, 130f), new Vector2(190f, 190f), t.sky);
            m.Tile(buttons, "Wardrobe", m.Menu.hanger, "menu.wardrobe", HudFactory.BottomLeft, new Vector2(340f, 130f), new Vector2(190f, 190f), t.coral);
            m.Tile(buttons, "Stickers", m.Menu.sticker, "menu.stickers", HudFactory.BottomLeft, new Vector2(550f, 130f), new Vector2(190f, 190f), t.coinColor);
            m.Tile(buttons, "Trophies", m.Menu.trophy, "menu.trophies", HudFactory.BottomLeft, new Vector2(760f, 130f), new Vector2(190f, 190f), t.mint);
            HudButton settings = m.H.RoundButton(buttons, "Settings", t.gear, HudFactory.TopRight, new Vector2(-100f, -100f), 130f, t.lavender, out _);
            settings.name = "Settings";
            EdgePalsProgressionScreens.MissionPanel(m, root);
            return screen.gameObject;
        }

        // -----------------------------------------------------------------
        // Pet select
        // -----------------------------------------------------------------

        private static GameObject PetSelect(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<PetSelectScreen>("petselect");
            Transform root = screen.transform;
            RectTransform swipe = HudFactory.Rect(root, "Swipe", HudFactory.Centre, new Vector2(-330f, -40f), new Vector2(1000f, 760f));
            swipe.gameObject.AddComponent<TouchArea>();
            swipe.gameObject.AddComponent<SwipeArea>();
            m.Title(root, "menu.choose.pet");
            m.Back(root);
            m.H.RoundButton(root, "Prev", t.back, HudFactory.Centre, new Vector2(-820f, -40f), 140f, t.sky, out _);
            HudButton next = m.H.RoundButton(root, "Next", t.play, HudFactory.Centre, new Vector2(160f, -40f), 140f, t.sky, out _);
            next.name = "Next";

            m.Value(root, "Name", "Biscuit", HudFactory.Centre, new Vector2(600f, 320f), new Vector2(640f, 120f), 88f,
                TextAlignmentOptions.Center, t.coinColor);

            RectTransform info = HudFactory.Rect(root, "Info", HudFactory.Centre, new Vector2(600f, 10f), new Vector2(720f, 470f));
            m.Panel(info, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(720f, 470f));
            string[] statKeys = { "menu.stat.speed", "menu.stat.agility", "menu.stat.jump" };
            for (int stat = 0; stat < 3; stat++)
            {
                RectTransform row = HudFactory.Rect(info, "Stat" + stat, HudFactory.Centre, new Vector2(0f, 160f - stat * 95f), new Vector2(680f, 90f));
                m.H.Image(row, "Icon", m.Menu.stats[stat], HudFactory.Centre, new Vector2(-290f, 0f), new Vector2(80f, 80f));
                m.Label(row, "Label", statKeys[stat], HudFactory.Centre, new Vector2(-150f, 0f), new Vector2(190f, 70f), 40f,
                    TextAlignmentOptions.Left, t.darkText).fontSharedMaterial = t.font.material;
                for (int p = 0; p < 5; p++)
                {
                    m.H.Image(row, "Paw" + p, m.Menu.difficulty[0], HudFactory.Centre, new Vector2(20f + p * 66f, 0f), new Vector2(62f, 62f), t.lavender);
                }
            }

            RectTransform signature = HudFactory.Rect(info, "Signature", HudFactory.Centre, new Vector2(0f, -150f), new Vector2(680f, 130f));
            m.H.Image(signature, "Icon", t.star, HudFactory.Centre, new Vector2(-270f, 0f), new Vector2(120f, 120f));
            TextMeshProUGUI sigText = m.Value(signature, "Text", "Happy Bark", HudFactory.Centre, new Vector2(70f, 0f), new Vector2(520f, 120f), 36f,
                TextAlignmentOptions.Left, t.darkText);
            sigText.fontSharedMaterial = t.font.material;
            sigText.textWrappingMode = TextWrappingModes.Normal;

            RectTransform locked = HudFactory.Rect(root, "Locked", HudFactory.Centre, new Vector2(600f, 10f), new Vector2(720f, 470f));
            m.Panel(locked, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(720f, 470f));
            m.H.Image(locked, "Lock", m.Menu.lockIcon, HudFactory.Centre, new Vector2(0f, 100f), new Vector2(170f, 170f), t.darkText);
            RectTransform requirement = HudFactory.Rect(locked, "Requirement", HudFactory.Centre, new Vector2(0f, -110f), new Vector2(680f, 120f));
            m.H.Image(requirement, "Icon", t.star, HudFactory.Centre, new Vector2(-260f, 0f), new Vector2(100f, 100f));
            TextMeshProUGUI reqText = m.Value(requirement, "Text", "Collect stars: 3/10", HudFactory.Centre, new Vector2(60f, 0f),
                new Vector2(540f, 110f), 44f, TextAlignmentOptions.Left, t.darkText);
            reqText.fontSharedMaterial = t.font.material;

            m.Tile(root, "Go", t.play, "menu.next", HudFactory.BottomRight, new Vector2(-260f, 120f), new Vector2(420f, 170f), t.mint, false, false);
            return screen.gameObject;
        }

        // -----------------------------------------------------------------
        // Cup / track select
        // -----------------------------------------------------------------

        private static GameObject RaceSetup(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<RaceSetupScreen>("racesetup");
            Transform root = screen.transform;
            m.Value(root, "Title", "Choose a cup", HudFactory.Top, new Vector2(0f, -95f), new Vector2(1000f, 120f), 84f,
                TextAlignmentOptions.Center, t.coinColor);
            m.Back(root);
            m.Scroll(root, "List", HudFactory.Centre, new Vector2(250f, 90f), new Vector2(1380f, 470f), true, out RectTransform content);
            Card(m, content);

            RectTransform difficulty = HudFactory.Stretch(root, "Difficulty");
            m.Label(difficulty, "Label", "menu.bots", HudFactory.BottomLeft, new Vector2(430f, 250f), new Vector2(400f, 70f), 44f);
            Color[] colours = { t.mint, t.sky, t.coral };
            string[] names = { "Easy", "Normal", "Hard" };
            string[] keys = { "menu.easy", "menu.normal", "menu.hard" };
            for (int i = 0; i < 3; i++)
            {
                m.Tile(difficulty, names[i], m.Menu.difficulty[i], keys[i], HudFactory.BottomLeft, new Vector2(190f + i * 240f, 120f),
                    new Vector2(220f, 170f), colours[i], true);
            }

            m.Tile(root, "Go", t.play, "menu.go", HudFactory.BottomRight, new Vector2(-260f, 120f), new Vector2(420f, 170f), t.mint);
            return screen.gameObject;
        }

        /// <summary>The cup / track card template (inactive): title, world icons, badge, lock, selection ring.</summary>
        private static void Card(MenuFactory m, Transform content)
        {
            HudTheme t = m.Theme;
            var size = new Vector2(300f, 420f);
            RectTransform root = HudFactory.Rect(content, "CardTemplate", HudFactory.Centre, Vector2.zero, size);
            root.gameObject.AddComponent<TouchArea>();
            RectTransform art = HudFactory.Rect(root, "Art", HudFactory.Centre, Vector2.zero, size);
            Image selected = m.H.Image(art, "Selected", t.panel, HudFactory.Centre, Vector2.zero, size + new Vector2(24f, 24f), t.coinColor);
            selected.gameObject.SetActive(false);
            m.Panel(art, "Pill", HudFactory.Centre, Vector2.zero, size, new Color(1f, 1f, 1f, 0.95f));
            m.Value(art, "Title", "Sunny Cup", HudFactory.Centre, new Vector2(0f, 145f), new Vector2(270f, 100f), 44f,
                TextAlignmentOptions.Center, t.sky).textWrappingMode = TextWrappingModes.Normal;
            RectTransform worlds = HudFactory.Rect(art, "Worlds", HudFactory.Centre, new Vector2(0f, 30f), new Vector2(280f, 80f));
            for (int i = 0; i < 4; i++)
            {
                m.H.Image(worlds, "W" + i, t.circle, HudFactory.Centre, new Vector2(-102f + i * 68f, 0f), new Vector2(66f, 66f));
            }

            RectTransform badge = HudFactory.Rect(art, "Badge", HudFactory.Centre, new Vector2(0f, -95f), new Vector2(280f, 110f));
            m.H.Image(badge, "Icon", m.Menu.trophy, HudFactory.Centre, new Vector2(-75f, 0f), new Vector2(100f, 100f));
            m.Value(badge, "Text", "Gold", HudFactory.Centre, new Vector2(55f, 0f), new Vector2(160f, 80f), 40f, TextAlignmentOptions.Left, t.coral);
            RectTransform lockGroup = HudFactory.Stretch(art, "Lock");
            Image dim = lockGroup.gameObject.AddComponent<Image>();
            dim.sprite = t.panel;
            dim.type = Image.Type.Sliced;
            dim.pixelsPerUnitMultiplier = 2f;
            dim.color = new Color(0.62f, 0.56f, 0.78f, 0.96f);
            dim.raycastTarget = false;
            m.H.Image(lockGroup, "Icon", m.Menu.lockIcon, HudFactory.Centre, new Vector2(0f, 40f), new Vector2(140f, 140f));
            m.Value(lockGroup, "Text", "Finish the Sunny Cup", HudFactory.Centre, new Vector2(0f, -110f), new Vector2(270f, 120f), 34f)
                .textWrappingMode = TextWrappingModes.Normal;
            var button = root.gameObject.AddComponent<HudButton>();
            button.EditorSetup(art, m.H.Group(root.gameObject));
        }

        // -----------------------------------------------------------------
        // Wardrobe
        // -----------------------------------------------------------------

        private static GameObject Wardrobe(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<WardrobeScreen>("wardrobe");
            Transform root = screen.transform;
            RectTransform swipe = HudFactory.Rect(root, "Swipe", HudFactory.Centre, new Vector2(-280f, -40f), new Vector2(680f, 760f));
            swipe.gameObject.AddComponent<TouchArea>();
            swipe.gameObject.AddComponent<SwipeArea>();
            m.Back(root);
            m.Currency(root, 20f);

            RectTransform pets = HudFactory.Rect(root, "Pets", HudFactory.Top, new Vector2(-330f, -100f), new Vector2(560f, 140f));
            var row = pets.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 14f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            RectTransform petTemplate = HudFactory.Rect(pets, "PetTemplate", HudFactory.Centre, Vector2.zero, new Vector2(124f, 124f));
            petTemplate.gameObject.AddComponent<TouchArea>();
            RectTransform petArt = HudFactory.Rect(petTemplate, "Art", HudFactory.Centre, Vector2.zero, new Vector2(124f, 124f));
            Image petRing = m.H.Image(petArt, "Selected", t.circle, HudFactory.Centre, Vector2.zero, new Vector2(140f, 140f), t.coinColor);
            petRing.gameObject.SetActive(false);
            m.H.Image(petArt, "Disc", t.circle, HudFactory.Centre, Vector2.zero, new Vector2(120f, 120f));
            m.H.Image(petArt, "Head", t.fallbackHead, HudFactory.Centre, Vector2.zero, new Vector2(112f, 112f));
            petTemplate.gameObject.AddComponent<HudButton>().EditorSetup(petArt, m.H.Group(petTemplate.gameObject));

            RectTransform tabs = HudFactory.Stretch(root, "Tabs");
            Color[] colours = { t.coral, t.sky, t.mint, t.lavender, t.coinColor, t.coral };
            for (int i = 0; i < 6; i++)
            {
                m.Tile(tabs, "Tab" + i, m.Menu.wardrobeTabs[i], "menu.tab." + i, HudFactory.Left, new Vector2(175f, 300f - i * 125f),
                    new Vector2(310f, 112f), colours[i], true);
            }

            m.Scroll(root, "Items", HudFactory.Centre, new Vector2(590f, -20f), new Vector2(640f, 560f), false, out RectTransform content);
            ItemCard(m, content);

            RectTransform detail = HudFactory.Rect(root, "Detail", HudFactory.Centre, new Vector2(590f, -405f), new Vector2(660f, 200f));
            m.Value(detail, "Name", "Party Hat", HudFactory.Centre, new Vector2(-170f, 20f), new Vector2(330f, 90f), 46f, TextAlignmentOptions.Left,
                t.coinColor);
            m.Value(detail, "Hint", "Needs 5 stars", HudFactory.Centre, new Vector2(-170f, -55f), new Vector2(330f, 60f), 32f, TextAlignmentOptions.Left,
                t.coral);
            m.Tile(detail, "Action", t.coin, "menu.wear", HudFactory.Centre, new Vector2(170f, 0f), new Vector2(310f, 140f), t.mint, false, false);
            return screen.gameObject;
        }

        private static void ItemCard(MenuFactory m, Transform content)
        {
            HudTheme t = m.Theme;
            var size = new Vector2(190f, 190f);
            RectTransform root = HudFactory.Rect(content, "ItemTemplate", HudFactory.Centre, Vector2.zero, size);
            root.gameObject.AddComponent<TouchArea>();
            RectTransform art = HudFactory.Rect(root, "Art", HudFactory.Centre, Vector2.zero, size);
            Image selected = m.H.Image(art, "Selected", t.panel, HudFactory.Centre, Vector2.zero, size + new Vector2(16f, 16f), t.coinColor);
            selected.gameObject.SetActive(false);
            m.Panel(art, "Pill", HudFactory.Centre, Vector2.zero, size, new Color(1f, 1f, 1f, 0.95f));
            m.H.Image(art, "Icon", t.star, HudFactory.Centre, new Vector2(0f, 14f), new Vector2(130f, 130f));
            RectTransform price = HudFactory.Rect(art, "Price", HudFactory.Centre, new Vector2(0f, -66f), new Vector2(170f, 50f));
            m.Panel(price, "Pill", HudFactory.Centre, Vector2.zero, new Vector2(170f, 50f), new Color(t.sky.r, t.sky.g, t.sky.b, 0.95f));
            m.H.Image(price, "Coin", t.coin, HudFactory.Centre, new Vector2(-55f, 0f), new Vector2(46f, 46f));
            m.Value(price, "Text", "120", HudFactory.Centre, new Vector2(20f, 0f), new Vector2(110f, 46f), 36f);
            Image owned = m.H.Image(art, "Owned", m.Menu.check, HudFactory.Centre, new Vector2(62f, 62f), new Vector2(56f, 56f), t.mint);
            owned.gameObject.SetActive(false);
            RectTransform worn = HudFactory.Rect(art, "Worn", HudFactory.Centre, new Vector2(58f, 58f), new Vector2(70f, 70f));
            m.H.Image(worn, "Disc", t.circle, HudFactory.Centre, Vector2.zero, new Vector2(70f, 70f), t.mint);
            m.H.Image(worn, "Icon", m.Menu.hanger, HudFactory.Centre, Vector2.zero, new Vector2(52f, 52f));
            worn.gameObject.SetActive(false);
            RectTransform lockGroup = HudFactory.Rect(art, "Lock", HudFactory.Centre, new Vector2(0f, -66f), new Vector2(150f, 50f));
            m.Panel(lockGroup, "Pill", HudFactory.Centre, Vector2.zero, new Vector2(150f, 50f), new Color(t.lavender.r, t.lavender.g, t.lavender.b, 0.95f));
            m.H.Image(lockGroup, "Star", t.star, HudFactory.Centre, new Vector2(-40f, 0f), new Vector2(44f, 44f));
            m.Value(lockGroup, "Text", "20", HudFactory.Centre, new Vector2(25f, 0f), new Vector2(80f, 46f), 36f);
            lockGroup.gameObject.SetActive(false);
            m.Badge(art, size);
            root.gameObject.AddComponent<HudButton>().EditorSetup(art, m.H.Group(root.gameObject));
        }

        // -----------------------------------------------------------------
        // Settings, how to play, credits
        // -----------------------------------------------------------------

        private static GameObject Settings(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<SettingsScreen>("settings");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Title(root, "menu.settings");
            m.Back(root);
            RectTransform grid = HudFactory.Stretch(root, "Grid");
            var tiles = new (string name, Sprite icon, string key, Color colour, bool dynamic)[]
            {
                ("Music", t.music, "hud.music.on", t.lavender, true),
                ("Sounds", t.sound, "hud.sound.on", t.sky, true),
                ("Vibration", m.Menu.vibration, "menu.vibration.on", t.mint, true),
                ("Language", m.Menu.globe, "English", t.coral, true),
                ("Graphics", t.sparkle, "hud.graphics.auto", t.coinColor, true),
                ("LeftHanded", m.Menu.hand, "menu.lefthanded.off", t.lavender, true),
                ("ReduceMotion", t.pause, "menu.reducemotion.off", t.mint, true),
                ("LargeHud", m.Menu.info, "menu.largehud.off", t.coral, true),
                ("TapControls", m.Menu.gestures[0], "menu.tapcontrols.off", t.sky, true),
                ("Tutorial", m.Menu.goldenPaw, "menu.tutorial", t.coinColor, false),
                ("HowTo", m.Menu.question, "menu.howto", t.sky, false),
                ("Credits", m.Menu.info, "menu.credits", t.mint, false),
                ("Parents", m.Menu.parent, "menu.parents", t.coral, false)
            };
            for (int i = 0; i < tiles.Length; i++)
            {
                // P15: four columns, so the accessibility tiles fit with large touch targets.
                var position = new Vector2(-690f + (i % 4) * 460f, 230f - (i / 4) * 175f);
                m.Tile(grid, tiles[i].name, tiles[i].icon, tiles[i].key, HudFactory.Centre, position, new Vector2(430f, 155f), tiles[i].colour,
                    false, !tiles[i].dynamic);
            }

            return screen.gameObject;
        }

        private static GameObject HowTo(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<InfoScreen>("howto");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Title(root, "menu.howto");
            m.Back(root);
            m.Panel(root, "Panel", HudFactory.Centre, new Vector2(0f, -60f), new Vector2(1400f, 760f));
            for (int i = 0; i < 4; i++)
            {
                float y = 210f - i * 180f;
                m.H.Image(root, "Gesture" + i, m.Menu.gestures[i], HudFactory.Centre, new Vector2(-560f, y), new Vector2(160f, 160f));
                TextMeshProUGUI line = m.Label(root, "Line" + i, "menu.howto." + i, HudFactory.Centre, new Vector2(110f, y), new Vector2(1100f, 150f), 52f,
                    TextAlignmentOptions.Left, t.darkText);
                line.fontSharedMaterial = t.font.material;
            }

            return screen.gameObject;
        }

        private static GameObject Credits(MenuFactory m)
        {
            var screen = Screen<InfoScreen>("credits");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Title(root, "menu.credits");
            m.Back(root);
            m.ScrollText(root, "Scroll", new Vector2(0f, -60f), new Vector2(1500f, 780f), 34f);
            return screen.gameObject;
        }

        // -----------------------------------------------------------------
        // Parents
        // -----------------------------------------------------------------

        private static GameObject ParentGate(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<ParentGateScreen>("parentgate");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Title(root, "menu.parent.title");
            m.Back(root);

            RectTransform hold = HudFactory.Stretch(root, "Hold");
            m.Label(hold, "Label", "menu.parent.hold", HudFactory.Centre, new Vector2(0f, 250f), new Vector2(1000f, 100f), 60f);
            RectTransform button = HudFactory.Rect(hold, "Button", HudFactory.Centre, new Vector2(0f, -40f), new Vector2(340f, 340f));
            button.gameObject.AddComponent<TouchArea>();
            button.gameObject.AddComponent<HoldButton>();
            Image ring = m.H.RadialRing(button, "Ring", HudFactory.Centre, Vector2.zero, 340f, t.coinColor);
            ring.fillAmount = 0f;
            m.H.Image(button, "Disc", t.circle, HudFactory.Centre, Vector2.zero, new Vector2(270f, 270f), t.sky);
            m.H.Image(button, "Icon", m.Menu.parent, HudFactory.Centre, Vector2.zero, new Vector2(170f, 170f));

            RectTransform question = HudFactory.Stretch(root, "Question");
            m.Label(question, "Label", "menu.parent.question", HudFactory.Centre, new Vector2(-420f, 250f), new Vector2(700f, 90f), 52f);
            m.Value(question, "Text", "7 x 8 = ?", HudFactory.Centre, new Vector2(-420f, 110f), new Vector2(700f, 150f), 110f,
                TextAlignmentOptions.Center, t.coinColor);
            RectTransform answer = HudFactory.Rect(question, "Answer", HudFactory.Centre, new Vector2(-420f, -60f), new Vector2(380f, 140f));
            m.Panel(answer, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(380f, 140f));
            TextMeshProUGUI typed = m.Value(answer, "Text", "56", HudFactory.Centre, Vector2.zero, new Vector2(360f, 130f), 96f,
                TextAlignmentOptions.Center, t.darkText);
            typed.fontSharedMaterial = t.font.material;

            RectTransform pad = HudFactory.Stretch(question, "Pad");
            for (int digit = 1; digit <= 9; digit++)
            {
                int column = (digit - 1) % 3;
                int rowIndex = (digit - 1) / 3;
                m.TextButton(pad, "D" + digit, digit.ToString(), new Vector2(330f + column * 175f, 240f - rowIndex * 160f), new Vector2(155f, 140f), t.sky);
            }

            m.H.RoundButton(pad, "Delete", t.back, HudFactory.Centre, new Vector2(330f, -240f), 140f, t.coral, out _);
            m.TextButton(pad, "D0", "0", new Vector2(505f, -240f), new Vector2(155f, 140f), t.sky);
            m.H.RoundButton(pad, "Ok", m.Menu.check, HudFactory.Centre, new Vector2(680f, -240f), 140f, t.mint, out _);
            question.gameObject.SetActive(false);
            return screen.gameObject;
        }

        private static GameObject ParentArea(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<ParentAreaScreen>("parents");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Title(root, "menu.parent.title");
            m.Back(root);
            m.Tile(root, "Online", m.Menu.friends, "menu.parent.online.off", HudFactory.Centre, new Vector2(-450f, 140f), new Vector2(680f, 180f),
                t.mint, false, false);
            m.Tile(root, "Reset", m.Menu.cross, "menu.parent.reset", HudFactory.Centre, new Vector2(-450f, -110f), new Vector2(680f, 180f), t.coral);
            m.Panel(root, "PrivacyPanel", HudFactory.Centre, new Vector2(470f, 20f), new Vector2(800f, 600f));
            TextMeshProUGUI privacy = m.Label(root, "Privacy", "menu.parent.privacy", HudFactory.Centre, new Vector2(470f, 20f), new Vector2(720f, 540f),
                40f, TextAlignmentOptions.TopLeft, t.darkText);
            privacy.fontSharedMaterial = t.font.material;
            return screen.gameObject;
        }

        // -----------------------------------------------------------------
        // Popups
        // -----------------------------------------------------------------

        private static GameObject Confirm(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<ConfirmPopup>("confirm", true);
            Transform root = screen.transform;
            m.Dim(root);
            m.Panel(root, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(920f, 600f));
            Image icon = m.H.Image(root, "Icon", m.Menu.question, HudFactory.Centre, new Vector2(0f, 170f), new Vector2(150f, 150f));
            TextMeshProUGUI text = m.Value(root, "Message", "Leave the game?", HudFactory.Centre, new Vector2(0f, 10f), new Vector2(820f, 150f), 60f,
                TextAlignmentOptions.Center, t.darkText);
            text.fontSharedMaterial = t.font.material;
            text.textWrappingMode = TextWrappingModes.Normal;
            HudButton yes = m.H.RoundButton(root, "Yes", m.Menu.check, HudFactory.Centre, new Vector2(-160f, -180f), 200f, t.mint, out _);
            HudButton no = m.H.RoundButton(root, "No", m.Menu.cross, HudFactory.Centre, new Vector2(160f, -180f), 200f, t.coral, out _);
            screen.EditorSetup(text, icon, yes, no);
            return screen.gameObject;
        }

        private static GameObject Message(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<MessagePopup>("message", true);
            Transform root = screen.transform;
            m.Dim(root);
            m.Panel(root, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(920f, 600f));
            Image icon = m.H.Image(root, "Icon", m.Menu.friends, HudFactory.Centre, new Vector2(0f, 150f), new Vector2(180f, 180f));
            TextMeshProUGUI text = m.Value(root, "Message", "Coming soon!", HudFactory.Centre, new Vector2(0f, -20f), new Vector2(820f, 170f), 56f,
                TextAlignmentOptions.Center, t.darkText);
            text.fontSharedMaterial = t.font.material;
            text.textWrappingMode = TextWrappingModes.Normal;
            HudButton ok = m.Tile(root, "Ok", m.Menu.check, "menu.ok", HudFactory.Centre, new Vector2(0f, -200f), new Vector2(320f, 140f), t.mint);
            screen.EditorSetup(text, icon, ok);
            return screen.gameObject;
        }

        // -----------------------------------------------------------------
        // Multiplayer (P11)
        // -----------------------------------------------------------------

        private static GameObject Online(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<OnlineScreen>("online");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Title(root, "net.title");
            m.Back(root);
            RectTransform buttons = HudFactory.Stretch(root, "Buttons");
            m.Tile(buttons, "Host", m.Menu.friends, "net.host", HudFactory.Centre, new Vector2(-560f, 60f), new Vector2(480f, 380f), t.mint);
            m.Tile(buttons, "Join", t.play, "net.join", HudFactory.Centre, new Vector2(0f, 60f), new Vector2(480f, 380f), t.sky);
            m.Tile(buttons, "Quick", t.finishFlag, "net.quick", HudFactory.Centre, new Vector2(560f, 60f), new Vector2(480f, 380f), t.coral);
            m.Value(root, "Status", "", HudFactory.Centre, new Vector2(0f, -280f), new Vector2(1500f, 110f), 52f, TextAlignmentOptions.Center, t.textColor);
            m.Label(root, "Safety", "net.safety", HudFactory.Centre, new Vector2(0f, -400f), new Vector2(1500f, 90f), 36f, TextAlignmentOptions.Center, t.textColor);
            return screen.gameObject;
        }

        private static GameObject Join(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<JoinScreen>("join");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Title(root, "net.join");
            m.Back(root);
            m.Panel(root, "CodePanel", HudFactory.Centre, new Vector2(0f, 300f), new Vector2(1100f, 140f));
            m.Value(root, "Code", "? - ? - ??", HudFactory.Centre, new Vector2(0f, 300f), new Vector2(1060f, 130f), 80f, TextAlignmentOptions.Center, t.darkText)
                .fontSharedMaterial = t.font.material;
            m.Value(root, "Hint", "Pick the first word", HudFactory.Centre, new Vector2(0f, 190f), new Vector2(1100f, 80f), 48f, TextAlignmentOptions.Center, t.textColor);
            RectTransform grid = HudFactory.Stretch(root, "Grid");
            Color[] colours = { t.sky, t.mint, t.lavender, t.coral };
            for (int i = 0; i < 16; i++)
            {
                int column = i % 4;
                int row = i / 4;
                m.TextButton(grid, "K" + i, "Sunny", new Vector2(-640f + column * 360f, 60f - row * 150f), new Vector2(330f, 130f), colours[row]);
            }

            m.H.RoundButton(root, "Delete", t.back, HudFactory.Centre, new Vector2(800f, 60f), 150f, t.coral, out _);
            m.Tile(root, "Go", m.Menu.check, "net.join.go", HudFactory.Centre, new Vector2(760f, -300f), new Vector2(300f, 170f), t.mint);
            return screen.gameObject;
        }

        private static GameObject Lobby(MenuFactory m)
        {
            HudTheme t = m.Theme;
            var screen = Screen<LobbyScreen>("lobby");
            Transform root = screen.transform;
            m.Backdrop(root);
            m.Back(root);
            m.Label(root, "CodeLabel", "net.code", HudFactory.Top, new Vector2(0f, -60f), new Vector2(700f, 60f), 40f, TextAlignmentOptions.Center, t.textColor);
            m.Value(root, "Code", "SUNNY-CAT-42", HudFactory.Top, new Vector2(0f, -135f), new Vector2(1100f, 110f), 88f, TextAlignmentOptions.Center, t.coinColor);
            m.Value(root, "Countdown", "20", HudFactory.TopRight, new Vector2(-130f, -110f), new Vector2(180f, 140f), 96f, TextAlignmentOptions.Center, t.coral);

            // Four places.
            RectTransform cards = HudFactory.Stretch(root, "Cards");
            for (int i = 0; i < 4; i++)
            {
                RectTransform card = HudFactory.Rect(cards, "Card" + i, HudFactory.Centre, new Vector2(-645f + i * 430f, 150f), new Vector2(400f, 330f));
                Image you = m.H.Image(card, "You", t.panel, HudFactory.Centre, Vector2.zero, new Vector2(420f, 350f), t.coinColor);
                you.gameObject.SetActive(false);
                m.Panel(card, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(400f, 330f));
                m.H.Image(card, "Disc", t.circle, HudFactory.Centre, new Vector2(0f, 45f), new Vector2(190f, 190f), t.sky);
                m.H.Image(card, "Head", t.fallbackHead, HudFactory.Centre, new Vector2(0f, 45f), new Vector2(170f, 170f));
                TextMeshProUGUI nick = m.Value(card, "Name", "Brave Bunny 12", HudFactory.Centre, new Vector2(0f, -110f), new Vector2(380f, 80f), 40f,
                    TextAlignmentOptions.Center, t.darkText);
                nick.fontSharedMaterial = t.font.material;
                Image ready = m.H.Image(card, "Ready", t.circle, HudFactory.Centre, new Vector2(-150f, 130f), new Vector2(80f, 80f), t.mint);
                m.H.Image(ready.transform, "Tick", m.Menu.check, HudFactory.Centre, Vector2.zero, new Vector2(60f, 60f));
                ready.gameObject.SetActive(false);
                Image emote = m.H.Image(card, "Emote", t.heart, HudFactory.Centre, new Vector2(150f, 130f), new Vector2(100f, 100f));
                emote.gameObject.SetActive(false);
            }

            // The host's choices.
            RectTransform host = HudFactory.Stretch(root, "Host");
            m.Tile(host, "Mode", m.Menu.trophy, "net.mode.cup", HudFactory.Centre, new Vector2(-600f, -110f), new Vector2(420f, 140f), t.mint, false, false);
            HudButton prev = m.H.RoundButton(host, "Prev", t.back, HudFactory.Centre, new Vector2(-260f, -110f), 120f, t.sky, out _);
            prev.name = "Prev";
            m.Panel(host, "ChoicePanel", HudFactory.Centre, new Vector2(0f, -110f), new Vector2(380f, 120f));
            m.Value(host, "Choice", "Sunny Cup", HudFactory.Centre, new Vector2(0f, -110f), new Vector2(360f, 110f), 46f, TextAlignmentOptions.Center, t.darkText)
                .fontSharedMaterial = t.font.material;
            HudButton next = m.H.RoundButton(host, "Next", t.play, HudFactory.Centre, new Vector2(260f, -110f), 120f, t.sky, out _);
            next.name = "Next";
            m.Tile(host, "Difficulty", m.Menu.difficulty[1], "menu.normal", HudFactory.Centre, new Vector2(600f, -110f), new Vector2(420f, 140f), t.lavender,
                false, false);

            // This child's pet and Ready.
            RectTransform pet = HudFactory.Stretch(root, "Pet");
            HudButton petPrev = m.H.RoundButton(pet, "Prev", t.back, HudFactory.Centre, new Vector2(-840f, -360f), 130f, t.sky, out _);
            petPrev.name = "Prev";
            HudButton petNext = m.H.RoundButton(pet, "Next", t.play, HudFactory.Centre, new Vector2(-660f, -360f), 130f, t.sky, out _);
            petNext.name = "Next";
            m.Tile(root, "ReadyButton", m.Menu.check, "net.ready.off", HudFactory.Centre, new Vector2(-370f, -360f), new Vector2(340f, 150f), t.mint, false, false);

            // Preset emotes: the only way to "talk".
            RectTransform emotes = HudFactory.Stretch(root, "Emotes");
            string[] names = { "Wave", "Heart", "ThumbsUp", "Laugh" };
            Sprite[] icons = { m.Menu.hand, t.heart, m.Menu.check, t.sparkle };
            Color[] tints = { t.sky, t.coral, t.mint, t.lavender };
            for (int i = 0; i < names.Length; i++)
            {
                HudButton emote = m.H.RoundButton(emotes, names[i], icons[i], HudFactory.Centre, new Vector2(-90f + i * 150f, -360f), 130f, tints[i], out _);
                emote.name = names[i];
            }

            m.Tile(root, "Start", t.play, "menu.go", HudFactory.Centre, new Vector2(700f, -360f), new Vector2(420f, 170f), t.mint);
            m.Value(root, "Waiting", "Waiting for the host", HudFactory.Centre, new Vector2(700f, -230f), new Vector2(560f, 80f), 40f,
                TextAlignmentOptions.Center, t.textColor);
            return screen.gameObject;
        }
    }
}
