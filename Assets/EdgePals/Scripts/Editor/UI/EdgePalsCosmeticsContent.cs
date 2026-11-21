using System.Collections.Generic;
using EdgePals.Cosmetics;
using EdgePals.EditorTools.Visuals;
using EdgePals.UI;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// P10 wardrobe content and menu icons, all generated in code: the menu sprite sheet
    /// (menu, settings, how-to-play and wardrobe icons) and its <see cref="MenuTheme"/>, the
    /// hat / glasses / neckwear models (vertex-coloured, one shared toon material), one
    /// <see cref="CosmeticItemDefinition"/> per item and the <see cref="CosmeticCatalog"/>.
    /// Runs before the pets are built, so their prefabs can reference the catalog.
    /// </summary>
    public static class EdgePalsCosmeticsContent
    {
        private const string Root = "Assets/EdgePals";
        public const string MenuAtlasPath = Root + "/UI/Menus/MenuAtlas.png";
        public const string MenuThemePath = Root + "/UI/Menus/MenuTheme.asset";
        private const string DataFolder = Root + "/Data/Cosmetics";
        public const string CatalogPath = DataFolder + "/CosmeticCatalog.asset";
        private const string MeshFolder = Root + "/Art/Models/Generated/Cosmetics";
        private const string PrefabFolder = Root + "/Prefabs/Cosmetics";
        private const string TrailMaterialPath = Root + "/Art/Materials/PowerUps/M_Ribbon_Trail.mat";

        [MenuItem("Tools/EdgePals/UI/Build Wardrobe And Menu Icons", priority = 81)]
        public static void BuildMenu()
        {
            BuildAll();
        }

        public static bool BuildAll()
        {
            foreach (string folder in new[] { DataFolder, MeshFolder, PrefabFolder, Root + "/UI/Menus" })
            {
                EdgePalsVisualsContent.EnsureFolder(folder);
            }

            Dictionary<string, Sprite> sprites = EdgePalsHudAtlas.BakeSheet(MenuAtlasPath, DescribeSheet());
            BuildMenuTheme(sprites);

            Material material = EdgePalsVisualsContent.GetMaterial("M_Toon_VertexColor");
            var items = new List<CosmeticItemDefinition>();
            foreach (CosmeticSpec spec in CosmeticSpecs.All)
            {
                GameObject prefab = null;
                if (spec.Slot == CosmeticSlot.Hat || spec.Slot == CosmeticSlot.Glasses || spec.Slot == CosmeticSlot.Neck)
                {
                    prefab = BuildPrefab(spec, material);
                }

                string path = DataFolder + "/Cosmetic_" + spec.Id + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<CosmeticItemDefinition>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<CosmeticItemDefinition>();
                    AssetDatabase.CreateAsset(item, path);
                }

                sprites.TryGetValue("item_" + spec.Id, out Sprite icon);
                item.EditorSetup(spec.Id, spec.Slot, spec.Price, spec.Stars, icon, prefab, spec.A, spec.B, spec.Rainbow, spec.Dance);
                EditorUtility.SetDirty(item);
                items.Add(item);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CosmeticCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.EditorSet(items, AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath));
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Wardrobe built: " + items.Count + " items, menu sheet with " + sprites.Count + " sprites.");
            return true;
        }

        // -----------------------------------------------------------------
        // Menu sprite sheet
        // -----------------------------------------------------------------

        private static List<EdgePalsHudAtlas.Entry> DescribeSheet()
        {
            var list = new List<EdgePalsHudAtlas.Entry>();
            void Add(string name, System.Action<HudCell> draw) => list.Add(new EdgePalsHudAtlas.Entry { Name = name, Draw = draw });

            Add("trophy", MenuIcons.Trophy);
            Add("infinity", MenuIcons.Infinity);
            Add("friends", MenuIcons.Friends);
            Add("hanger", MenuIcons.Hanger);
            Add("sticker", MenuIcons.Sticker);
            Add("lock", MenuIcons.Lock);
            Add("check", MenuIcons.Check);
            Add("cross", MenuIcons.Cross);
            Add("question", MenuIcons.Question);
            Add("info", MenuIcons.Info);
            Add("parent", MenuIcons.Parent);
            Add("vibration", MenuIcons.Vibration);
            Add("globe", MenuIcons.Globe);
            Add("hand", MenuIcons.Hand);
            Add("gift", MenuIcons.Gift);
            Add("goldenpaw", MenuIcons.GoldenPaw);
            for (int i = 1; i <= 3; i++)
            {
                int count = i;
                Add("paws_" + i, c => MenuIcons.Paws(c, count));
            }

            Add("stat_speed", MenuIcons.StatSpeed);
            Add("stat_agility", MenuIcons.StatAgility);
            Add("stat_jump", MenuIcons.StatJump);
            for (int i = 0; i < 4; i++)
            {
                int kind = i;
                Add("gesture_" + i, c => MenuIcons.Gesture(c, kind));
            }

            for (int slot = 0; slot < 6; slot++)
            {
                var kind = (CosmeticSlot)slot;
                Add("tab_" + slot, c => MenuIcons.Tab(c, kind));
            }

            foreach (CosmeticSpec spec in CosmeticSpecs.All)
            {
                CosmeticSpec item = spec;
                Add("item_" + spec.Id, c => MenuIcons.Cosmetic(c, item));
            }

            return list;
        }

        private static void BuildMenuTheme(Dictionary<string, Sprite> s)
        {
            var theme = AssetDatabase.LoadAssetAtPath<MenuTheme>(MenuThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<MenuTheme>();
                AssetDatabase.CreateAsset(theme, MenuThemePath);
            }

            theme.hud = AssetDatabase.LoadAssetAtPath<HudTheme>(EdgePalsHudContent.ThemePath);
            theme.trophy = s["trophy"];
            theme.infinity = s["infinity"];
            theme.friends = s["friends"];
            theme.hanger = s["hanger"];
            theme.sticker = s["sticker"];
            theme.lockIcon = s["lock"];
            theme.check = s["check"];
            theme.cross = s["cross"];
            theme.question = s["question"];
            theme.info = s["info"];
            theme.parent = s["parent"];
            theme.vibration = s["vibration"];
            theme.globe = s["globe"];
            theme.hand = s["hand"];
            theme.gift = s["gift"];
            theme.goldenPaw = s["goldenpaw"];
            theme.difficulty = new[] { s["paws_1"], s["paws_2"], s["paws_3"] };
            theme.stats = new[] { s["stat_speed"], s["stat_agility"], s["stat_jump"] };
            theme.gestures = new[] { s["gesture_0"], s["gesture_1"], s["gesture_2"], s["gesture_3"] };
            theme.wardrobeTabs = new[] { s["tab_0"], s["tab_1"], s["tab_2"], s["tab_3"], s["tab_4"], s["tab_5"] };
            EditorUtility.SetDirty(theme);
        }

        // -----------------------------------------------------------------
        // Models (each faces +Z and sits on its attach point)
        // -----------------------------------------------------------------

        private static GameObject BuildPrefab(CosmeticSpec spec, Material material)
        {
            var b = new EdgePalsMeshBuilder();
            switch (spec.Slot)
            {
                case CosmeticSlot.Hat:
                    BuildHat(b, spec);
                    break;
                case CosmeticSlot.Glasses:
                    BuildGlasses(b, spec);
                    break;
                default:
                    BuildNeck(b, spec);
                    break;
            }

            Mesh mesh = EdgePalsVisualsContent.SaveMesh(b.ToMesh("Cosmetic_" + spec.Id, Vector3.zero), MeshFolder + "/Cosmetic_" + spec.Id + ".asset");
            var root = new GameObject("Cosmetic_" + spec.Id);
            try
            {
                EdgePalsVisualsContent.SetVisual(root, mesh, material, false);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/Cosmetic_" + spec.Id + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Matrix4x4 T(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));

        private static Matrix4x4 TR(float x, float y, float z, float rx, float ry, float rz) =>
            Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);

        private static readonly Color White = Color.white;
        private static readonly Color Gold = new Color(1f, 0.8f, 0.2f);

        /// <summary>Hats sit on top of the head (AP_Head is the top of the skull).</summary>
        private static void BuildHat(EdgePalsMeshBuilder b, CosmeticSpec s)
        {
            switch (s.Shape)
            {
                case 0: // party cone with a stripe and a pompom
                    b.Cylinder(T(0f, 0.13f, 0f), 0.12f, 0.28f, 16, s.A, 0f, true, 0.008f);
                    b.Cylinder(T(0f, 0.10f, 0f), 0.082f, 0.035f, 16, s.B, 0f, false, 0.072f);
                    b.Sphere(T(0f, 0.28f, 0f), new Vector3(0.05f, 0.05f, 0.05f), 10, 6, s.B);
                    break;
                case 1: // beanie
                    b.Sphere(T(0f, -0.05f, -0.01f), new Vector3(0.27f, 0.2f, 0.26f), 18, 10, s.A);
                    b.Cylinder(T(0f, -0.05f, -0.01f), 0.275f, 0.07f, 20, s.B, 0f, false);
                    b.Sphere(T(0f, 0.17f, -0.01f), new Vector3(0.07f, 0.07f, 0.07f), 10, 6, s.B);
                    break;
                case 2: // flower crown round the top of the head
                    b.Cylinder(T(0f, -0.08f, 0f), 0.245f, 0.025f, 22, s.B, 0f, false);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * Mathf.PI * 2f / 9f;
                        var p = new Vector3(Mathf.Sin(a) * 0.25f, -0.06f, Mathf.Cos(a) * 0.25f);
                        b.Sphere(T(p.x, p.y, p.z), new Vector3(0.05f, 0.04f, 0.05f), 8, 5, i % 2 == 0 ? s.A : Gold);
                        b.Sphere(T(p.x * 1.08f, p.y + 0.015f, p.z * 1.08f), new Vector3(0.02f, 0.02f, 0.02f), 6, 4, White);
                    }

                    break;
                case 3: // top hat
                    b.Cylinder(T(0f, 0.0f, 0f), 0.18f, 0.025f, 20, s.A);
                    b.Cylinder(T(0f, 0.13f, 0f), 0.115f, 0.24f, 20, s.A);
                    b.Cylinder(T(0f, 0.05f, 0f), 0.119f, 0.045f, 20, s.B, 0f, false);
                    break;
                default: // golden crown with points and gems
                    b.Cylinder(T(0f, 0.03f, 0f), 0.14f, 0.08f, 20, s.A, 0f, false);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI * 2f / 6f;
                        var p = new Vector3(Mathf.Sin(a) * 0.13f, 0.11f, Mathf.Cos(a) * 0.13f);
                        b.Cylinder(T(p.x, p.y, p.z), 0.035f, 0.08f, 6, s.A, 0f, true, 0.004f);
                        b.Sphere(T(p.x, p.y + 0.045f, p.z), new Vector3(0.018f, 0.018f, 0.018f), 6, 4, Gold);
                    }

                    b.Sphere(T(0f, 0.035f, 0.14f), new Vector3(0.03f, 0.03f, 0.02f), 8, 5, s.B);
                    break;
            }
        }

        /// <summary>Glasses sit in front of the eyes; lenses face +Z.</summary>
        private static void BuildGlasses(EdgePalsMeshBuilder b, CosmeticSpec s)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.115f;
                switch (s.Shape)
                {
                    case 1: // star-ish: five-sided lenses
                        b.Cylinder(TR(x, 0f, 0.01f, 90f, 0f, 0f), 0.1f, 0.02f, 5, s.A);
                        b.Cylinder(TR(x, 0f, 0.012f, 90f, 0f, 0f), 0.078f, 0.026f, 5, s.B);
                        break;
                    case 2: // heart-ish: tilted rounded squares
                        b.RoundedBox(TR(x, 0f, 0.01f, 0f, 0f, 45f), new Vector3(0.13f, 0.13f, 0.02f), 0.035f, 2, s.A);
                        b.RoundedBox(TR(x, 0f, 0.013f, 0f, 0f, 45f), new Vector3(0.1f, 0.1f, 0.026f), 0.03f, 2, s.B);
                        break;
                    case 3: // cool shades: wide rounded lenses
                        b.RoundedBox(T(x, 0f, 0.01f), new Vector3(0.17f, 0.1f, 0.02f), 0.04f, 2, s.A);
                        b.RoundedBox(T(x, 0f, 0.013f), new Vector3(0.145f, 0.078f, 0.026f), 0.035f, 2, s.B);
                        break;
                    default: // round specs
                        b.Cylinder(TR(x, 0f, 0.01f, 90f, 0f, 0f), 0.085f, 0.02f, 16, s.A);
                        b.Cylinder(TR(x, 0f, 0.012f, 90f, 0f, 0f), 0.068f, 0.026f, 16, s.B);
                        break;
                }

                // Arms back to the ears.
                b.RoundedBox(T(side * 0.2f, 0.01f, -0.12f), new Vector3(0.016f, 0.016f, 0.24f), 0.006f, 1, s.A);
            }

            b.RoundedBox(T(0f, 0.015f, 0.01f), new Vector3(0.07f, 0.02f, 0.02f), 0.008f, 1, s.A);
        }

        /// <summary>Neckwear wraps the neck (AP_Neck), tipped forward with the neck.</summary>
        private static void BuildNeck(EdgePalsMeshBuilder b, CosmeticSpec s)
        {
            Matrix4x4 tilt = Matrix4x4.Rotate(Quaternion.Euler(18f, 0f, 0f));
            switch (s.Shape)
            {
                case 0: // scarf with a hanging end
                    b.Cylinder(tilt * T(0f, 0f, 0f), 0.215f, 0.09f, 22, s.A, 0f, false);
                    b.Cylinder(tilt * T(0f, 0.025f, 0f), 0.218f, 0.018f, 22, s.B, 0f, false);
                    b.RoundedBox(tilt * TR(0.08f, -0.11f, 0.2f, 0f, 0f, 8f), new Vector3(0.08f, 0.2f, 0.035f), 0.02f, 2, s.A);
                    b.RoundedBox(tilt * TR(0.095f, -0.18f, 0.205f, 0f, 0f, 8f), new Vector3(0.082f, 0.025f, 0.037f), 0.01f, 1, s.B);
                    break;
                case 1: // bow tie
                    b.Cylinder(tilt * T(0f, 0f, 0f), 0.205f, 0.03f, 22, s.B, 0f, false);
                    b.RoundedBox(tilt * TR(-0.06f, -0.01f, 0.205f, 0f, 0f, 15f), new Vector3(0.1f, 0.075f, 0.035f), 0.025f, 2, s.A);
                    b.RoundedBox(tilt * TR(0.06f, -0.01f, 0.205f, 0f, 0f, -15f), new Vector3(0.1f, 0.075f, 0.035f), 0.025f, 2, s.A);
                    b.Sphere(tilt * T(0f, -0.01f, 0.215f), new Vector3(0.03f, 0.03f, 0.025f), 8, 5, s.B);
                    break;
                case 2: // bandana knotted at the back, triangle at the front
                    b.Cylinder(tilt * T(0f, 0f, 0f), 0.21f, 0.05f, 22, s.A, 0f, false);
                    b.RoundedBox(tilt * TR(0f, -0.07f, 0.195f, 0f, 0f, 45f), new Vector3(0.15f, 0.15f, 0.025f), 0.02f, 2, s.A);
                    b.Sphere(tilt * T(-0.03f, -0.08f, 0.212f), new Vector3(0.016f, 0.016f, 0.01f), 6, 4, s.B);
                    b.Sphere(tilt * T(0.03f, -0.08f, 0.212f), new Vector3(0.016f, 0.016f, 0.01f), 6, 4, s.B);
                    b.Sphere(tilt * T(0f, -0.13f, 0.21f), new Vector3(0.016f, 0.016f, 0.01f), 6, 4, s.B);
                    break;
                default: // collar with a bell
                    b.Cylinder(tilt * T(0f, 0f, 0f), 0.205f, 0.045f, 22, s.A, 0f, false);
                    b.Sphere(tilt * T(0f, -0.05f, 0.22f), new Vector3(0.05f, 0.05f, 0.05f), 12, 8, s.B);
                    b.RoundedBox(tilt * T(0f, -0.065f, 0.268f), new Vector3(0.03f, 0.01f, 0.006f), 0.003f, 1, new Color(0.35f, 0.25f, 0.2f));
                    break;
            }
        }
    }
}
