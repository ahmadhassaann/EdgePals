using System.Collections.Generic;
using EdgePals.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// P12 menu layouts, in 1920x1080 reference pixels: the main menu's "Today" panel, the
    /// sticker album, the trophies screen, the 3D trophy shelf on the menu stage and the
    /// results screen's reward panel. Called by the P10 builders.
    /// </summary>
    internal static class EdgePalsProgressionScreens
    {
        /// <summary>Daily missions, Paw Level, letters and the gift, between the pet and the big buttons.</summary>
        public static void MissionPanel(MenuFactory m, Transform root)
        {
            HudTheme t = m.Theme;
            RectTransform panel = HudFactory.Rect(root, "Missions", HudFactory.Centre, new Vector2(-25f, 20f), new Vector2(400f, 640f));
            panel.gameObject.AddComponent<EdgePals.UI.MissionPanel>();
            m.Panel(panel, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(400f, 640f));
            Dark(m.Label(panel, "Title", "prog.today", HudFactory.Centre, new Vector2(-55f, 268f), new Vector2(260f, 70f), 46f, TextAlignmentOptions.Left, t.darkText), t);
            m.Tile(panel, "Gift", m.Menu.gift, "prog.gift", HudFactory.Centre, new Vector2(122f, 262f), new Vector2(130f, 130f), t.coral);
            for (int i = 0; i < 3; i++)
            {
                RectTransform row = HudFactory.Rect(panel, "Row" + i, HudFactory.Centre, new Vector2(0f, 135f - i * 125f), new Vector2(370f, 115f));
                m.H.Image(row, "Icon", t.coin, HudFactory.Centre, new Vector2(-145f, 0f), new Vector2(76f, 76f));
                TextMeshProUGUI text = m.Value(row, "Text", "Jump 20 times", HudFactory.Centre, new Vector2(20f, 14f), new Vector2(240f, 80f), 30f,
                    TextAlignmentOptions.Left, t.darkText);
                text.textWrappingMode = TextWrappingModes.Normal;
                Dark(text, t);
                Dark(m.Value(row, "Progress", "0/20", HudFactory.Centre, new Vector2(20f, -38f), new Vector2(240f, 34f), 28f, TextAlignmentOptions.Left, t.coral), t);
                Image tick = m.H.Image(row, "Tick", m.Menu.check, HudFactory.Centre, new Vector2(150f, -30f), new Vector2(60f, 60f), t.mint);
                tick.gameObject.SetActive(false);
            }

            RectTransform letters = HudFactory.Rect(panel, "Letters", HudFactory.Centre, new Vector2(0f, -232f), new Vector2(370f, 80f));
            string[] word = { "P", "A", "W", "S" };
            for (int i = 0; i < 4; i++)
            {
                Image disc = m.H.Image(letters, "L" + i, t.circle, HudFactory.Centre, new Vector2(-120f + i * 80f, 0f), new Vector2(70f, 70f));
                Dark(m.Value(disc.transform, "Text", word[i], HudFactory.Centre, Vector2.zero, new Vector2(70f, 70f), 44f, TextAlignmentOptions.Center, t.darkText), t);
            }

            Dark(m.Value(panel, "PawLevel", "Paw Level 0", HudFactory.Centre, new Vector2(0f, -292f), new Vector2(370f, 44f), 28f,
                TextAlignmentOptions.Center, t.darkText), t);
        }

        private static void Dark(TMP_Text text, HudTheme t)
        {
            text.fontSharedMaterial = t.font.material;
        }

        // -----------------------------------------------------------------
        // Album
        // -----------------------------------------------------------------

        public static GameObject Album(MenuFactory m, System.Func<string, AlbumScreen> screen)
        {
            HudTheme t = m.Theme;
            AlbumScreen album = screen("album");
            Transform root = album.transform;
            m.Backdrop(root);
            m.Title(root, "album.title");
            m.Back(root);
            RectTransform tabs = HudFactory.Stretch(root, "Tabs");
            for (int i = 0; i < 8; i++)
            {
                m.Tile(tabs, "Tab" + i, m.Menu.sticker, string.Empty, HudFactory.Left, new Vector2(150f, 330f - i * 108f), new Vector2(200f, 98f), t.sky, true, false);
            }

            RectTransform page = HudFactory.Rect(root, "Page", HudFactory.Centre, new Vector2(150f, -50f), new Vector2(1320f, 800f));
            m.Panel(page, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(1320f, 800f));
            Dark(m.Value(page, "Title", "Sunny Meadow", HudFactory.Centre, new Vector2(-150f, 340f), new Vector2(800f, 90f), 60f, TextAlignmentOptions.Center, t.darkText), t);
            Dark(m.Value(page, "Count", "0/8", HudFactory.Centre, new Vector2(520f, 340f), new Vector2(200f, 80f), 52f, TextAlignmentOptions.Center, t.coral), t);
            RectTransform slots = HudFactory.Stretch(page, "Slots");
            for (int i = 0; i < 12; i++)
            {
                int column = i % 4;
                int row = i / 4;
                RectTransform slot = HudFactory.Rect(slots, "S" + i, HudFactory.Centre, new Vector2(-500f + column * 250f, 175f - row * 235f), new Vector2(220f, 220f));
                RectTransform sticker = HudFactory.Rect(slot, "Sticker", HudFactory.Centre, Vector2.zero, new Vector2(220f, 220f));
                m.H.Image(sticker, "Edge", t.circle, HudFactory.Centre, Vector2.zero, new Vector2(212f, 212f), Color.white);
                m.H.Image(sticker, "Disc", t.circle, HudFactory.Centre, Vector2.zero, new Vector2(196f, 196f), t.mint);
                m.H.Image(sticker, "Icon", m.Menu.goldenPaw, HudFactory.Centre, Vector2.zero, new Vector2(140f, 140f));
                RectTransform missing = HudFactory.Rect(slot, "Missing", HudFactory.Centre, Vector2.zero, new Vector2(220f, 220f));
                m.H.Image(missing, "Disc", t.circle, HudFactory.Centre, Vector2.zero, new Vector2(196f, 196f), new Color(0.55f, 0.5f, 0.62f, 0.35f));
                m.H.Image(missing, "Hint", m.Menu.goldenPaw, HudFactory.Centre, Vector2.zero, new Vector2(100f, 100f), new Color(1f, 1f, 1f, 0.55f));
            }

            RectTransform reward = HudFactory.Rect(page, "Reward", HudFactory.Centre, new Vector2(520f, -60f), new Vector2(230f, 420f));
            m.Panel(reward, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(230f, 420f), new Color(1f, 0.92f, 0.7f, 0.95f));
            m.H.Image(reward, "Icon", m.Menu.hanger, HudFactory.Centre, new Vector2(0f, 70f), new Vector2(150f, 150f));
            TextMeshProUGUI text = m.Value(reward, "Text", "Fill the page to win this!", HudFactory.Centre, new Vector2(0f, -100f), new Vector2(210f, 160f), 32f,
                TextAlignmentOptions.Center, t.darkText);
            text.textWrappingMode = TextWrappingModes.Normal;
            Dark(text, t);
            Image tick = m.H.Image(reward, "Tick", m.Menu.check, HudFactory.Centre, new Vector2(75f, 150f), new Vector2(70f, 70f), t.mint);
            tick.gameObject.SetActive(false);
            return album.gameObject;
        }

        // -----------------------------------------------------------------
        // Trophies
        // -----------------------------------------------------------------

        public static GameObject Trophies(MenuFactory m, System.Func<string, TrophiesScreen> screen)
        {
            HudTheme t = m.Theme;
            TrophiesScreen trophies = screen("trophies");
            Transform root = trophies.transform;
            m.Title(root, "prog.trophies");
            m.Back(root);
            RectTransform cards = HudFactory.Stretch(root, "Cards");
            for (int i = 0; i < 5; i++)
            {
                RectTransform card = HudFactory.Rect(cards, "Card" + i, HudFactory.Bottom, new Vector2(-740f + i * 370f, 120f), new Vector2(340f, 180f));
                m.Panel(card, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(340f, 180f));
                m.H.Image(card, "Icon", m.Menu.trophy, HudFactory.Centre, new Vector2(-115f, -10f), new Vector2(90f, 90f));
                TextMeshProUGUI name = m.Value(card, "Name", "Sunny Cup", HudFactory.Centre, new Vector2(40f, 35f), new Vector2(240f, 70f), 36f,
                    TextAlignmentOptions.Left, t.darkText);
                name.textWrappingMode = TextWrappingModes.Normal;
                Dark(name, t);
                Dark(m.Value(card, "Tier", "Gold", HudFactory.Centre, new Vector2(40f, -40f), new Vector2(240f, 60f), 36f, TextAlignmentOptions.Left, t.coral), t);
            }

            return trophies.gameObject;
        }

        /// <summary>A wooden shelf with five trophy spots, beside the podium (hidden until the Trophies screen).</summary>
        public static TrophyShelf Shelf(Transform stage)
        {
            Material wood = Toon("M_Shelf", new Color(0.78f, 0.55f, 0.36f));
            Material trophy = Toon("M_Trophy", Color.white);
            Material stand = Toon("M_TrophyStand", new Color(0.92f, 0.9f, 0.96f));
            var root = new GameObject("TrophyShelf");
            root.transform.SetParent(stage, false);
            root.transform.localPosition = new Vector3(2.25f, 0f, 0.4f);
            Part(PrimitiveType.Cube, root.transform, "Board", new Vector3(0f, 0.48f, 0f), new Vector3(3.2f, 0.1f, 0.6f), wood);
            Part(PrimitiveType.Cube, root.transform, "Back", new Vector3(0f, 0.86f, 0.28f), new Vector3(3.2f, 0.72f, 0.06f), wood);
            Part(PrimitiveType.Cube, root.transform, "LegL", new Vector3(-1.5f, 0.24f, 0f), new Vector3(0.1f, 0.48f, 0.5f), wood);
            Part(PrimitiveType.Cube, root.transform, "LegR", new Vector3(1.5f, 0.24f, 0f), new Vector3(0.1f, 0.48f, 0.5f), wood);
            var spots = new List<Transform>();
            for (int i = 0; i < 5; i++)
            {
                var spot = new GameObject("Spot" + i).transform;
                spot.SetParent(root.transform, false);
                spot.localPosition = new Vector3(-1.24f + i * 0.62f, 0.53f, -0.05f);
                Part(PrimitiveType.Cube, spot, "Stand", new Vector3(0f, 0.03f, 0f), new Vector3(0.36f, 0.06f, 0.36f), stand);
                var cup = new GameObject("Trophy").transform;
                cup.SetParent(spot, false);
                Part(PrimitiveType.Cube, cup, "Base", new Vector3(0f, 0.1f, 0f), new Vector3(0.24f, 0.08f, 0.24f), trophy);
                Part(PrimitiveType.Cylinder, cup, "Stem", new Vector3(0f, 0.2f, 0f), new Vector3(0.06f, 0.06f, 0.06f), trophy);
                Part(PrimitiveType.Sphere, cup, "Bowl", new Vector3(0f, 0.38f, 0f), new Vector3(0.3f, 0.26f, 0.3f), trophy);
                Part(PrimitiveType.Cylinder, cup, "Rim", new Vector3(0f, 0.48f, 0f), new Vector3(0.3f, 0.015f, 0.3f), trophy);
                Part(PrimitiveType.Sphere, cup, "HandleL", new Vector3(-0.17f, 0.4f, 0f), new Vector3(0.08f, 0.14f, 0.05f), trophy);
                Part(PrimitiveType.Sphere, cup, "HandleR", new Vector3(0.17f, 0.4f, 0f), new Vector3(0.08f, 0.14f, 0.05f), trophy);
                var ribbon = new GameObject("Ribbon").transform;
                ribbon.SetParent(spot, false);
                GameObject rosette = Part(PrimitiveType.Cylinder, ribbon, "Rosette", new Vector3(0f, 0.36f, 0f), new Vector3(0.28f, 0.02f, 0.28f), trophy);
                rosette.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                GameObject tailL = Part(PrimitiveType.Cube, ribbon, "TailL", new Vector3(-0.06f, 0.16f, 0f), new Vector3(0.08f, 0.24f, 0.02f), trophy);
                tailL.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                GameObject tailR = Part(PrimitiveType.Cube, ribbon, "TailR", new Vector3(0.06f, 0.16f, 0f), new Vector3(0.08f, 0.24f, 0.02f), trophy);
                tailR.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
                cup.gameObject.SetActive(false);
                ribbon.gameObject.SetActive(false);
                spots.Add(spot);
            }

            var shelf = root.AddComponent<TrophyShelf>();
            shelf.EditorSetup(spots);
            root.SetActive(false);
            return shelf;
        }

        private static Material Toon(string name, Color colour)
        {
            const string folder = "Assets/EdgePals/Art/Materials/Progression";
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(folder);
            string path = folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("EdgePals/Toon") ?? Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", colour);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        // -----------------------------------------------------------------
        // Results
        // -----------------------------------------------------------------

        /// <summary>Coins with bonuses, the race's stars, pet level and XP, "New best!".</summary>
        public static void RewardPanel(MenuFactory m, Transform race)
        {
            HudTheme t = m.Theme;
            RectTransform rewards = HudFactory.Rect(race, "Rewards", HudFactory.Centre, new Vector2(670f, -385f), new Vector2(540f, 250f));
            m.Panel(rewards, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(540f, 250f));
            RectTransform coins = HudFactory.Rect(rewards, "Coins", HudFactory.Centre, new Vector2(0f, 78f), new Vector2(510f, 80f));
            m.H.Image(coins, "Icon", t.coin, HudFactory.Centre, new Vector2(-210f, 0f), new Vector2(66f, 66f));
            Dark(m.Value(coins, "Value", "+0", HudFactory.Centre, new Vector2(-95f, 0f), new Vector2(150f, 70f), 50f, TextAlignmentOptions.Left, t.coral), t);
            TextMeshProUGUI detail = m.Value(coins, "Detail", "+0 place, +0 score", HudFactory.Centre, new Vector2(125f, 0f), new Vector2(260f, 70f), 26f,
                TextAlignmentOptions.Left, t.darkText);
            detail.textWrappingMode = TextWrappingModes.Normal;
            Dark(detail, t);

            RectTransform stars = HudFactory.Rect(rewards, "Stars", HudFactory.Centre, new Vector2(-120f, 2f), new Vector2(270f, 70f));
            for (int i = 0; i < 3; i++)
            {
                m.H.Image(stars, "S" + i, t.star, HudFactory.Centre, new Vector2(-85f + i * 85f, 0f), new Vector2(66f, 66f));
            }

            Image best = m.Panel(rewards, "Best", HudFactory.Centre, new Vector2(130f, 2f), new Vector2(240f, 60f), t.coral);
            m.Label(best.transform, "Text", "prog.newbest", HudFactory.Centre, Vector2.zero, new Vector2(230f, 56f), 34f);
            best.gameObject.SetActive(false);

            RectTransform level = HudFactory.Rect(rewards, "Level", HudFactory.Centre, new Vector2(0f, -78f), new Vector2(510f, 80f));
            m.H.Image(level, "Head", t.fallbackHead, HudFactory.Centre, new Vector2(-210f, 0f), new Vector2(72f, 72f));
            Dark(m.Value(level, "Text", "Level 1  +0 XP", HudFactory.Centre, new Vector2(-40f, 16f), new Vector2(260f, 40f), 28f, TextAlignmentOptions.Left, t.darkText), t);
            RectTransform bar = HudFactory.Rect(level, "Bar", HudFactory.Centre, new Vector2(-40f, -20f), new Vector2(260f, 22f));
            m.H.Image(bar, "Back", t.panel, HudFactory.Centre, Vector2.zero, new Vector2(260f, 22f), new Color(0.6f, 0.55f, 0.65f, 0.4f));
            Image fill = m.H.Image(bar, "Fill", t.panel, HudFactory.Centre, Vector2.zero, new Vector2(260f, 22f), t.mint);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0.5f;
            Image up = m.Panel(level, "Up", HudFactory.Centre, new Vector2(175f, 0f), new Vector2(150f, 56f), t.coinColor);
            m.Label(up.transform, "Text", "prog.levelup.short", HudFactory.Centre, Vector2.zero, new Vector2(144f, 52f), 30f);
            up.gameObject.SetActive(false);
        }
    }
}
