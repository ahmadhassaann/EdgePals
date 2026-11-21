using System.Collections.Generic;
using System.IO;
using System.Text;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.EditorTools.Visuals;
using EdgePals.Session;
using EdgePals.UI;
using EdgePals.Visuals;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Builds the P10 scenes and shared pieces: the MainMenu scene (a little meadow diorama with
    /// a toy podium, the pet stage, the menu canvas with every screen), the Results scene (a
    /// three-step podium and the results canvas), the loading overlay prefab used by the
    /// bootstrap, and the credits text made from Assets/ThirdParty/LICENSES.md.
    /// </summary>
    internal static class EdgePalsMenuScenes
    {
        private const string Root = "Assets/EdgePals";
        public const string MainMenuPath = Root + "/Scenes/MainMenu.unity";
        public const string ResultsPath = Root + "/Scenes/Results.unity";
        public const string LoadingPrefabPath = Root + "/Prefabs/UI/LoadingOverlay.prefab";
        public const string CreditsPath = Root + "/UI/Menus/Credits.txt";
        private const string MeshFolder = Root + "/Art/Models/Generated/Menu";
        private static readonly Color SkyBlue = new Color(0.55f, 0.8f, 0.98f);

        // -----------------------------------------------------------------
        // Credits
        // -----------------------------------------------------------------

        /// <summary>One line per row of the licences table: pack, author and licence.</summary>
        public static TextAsset BuildCredits()
        {
            var text = new StringBuilder();
            string source = "Assets/ThirdParty/LICENSES.md";
            if (File.Exists(source))
            {
                foreach (string line in File.ReadAllLines(source))
                {
                    if (!line.StartsWith("|") || line.StartsWith("| Pack") || line.StartsWith("|---"))
                    {
                        continue;
                    }

                    string[] cells = line.Split('|');
                    if (cells.Length > 4)
                    {
                        // P17: rows whose author cell says "as listed" name each author in the pack cell.
                        string author = cells[2].Trim();
                        text.Append("- ").Append(cells[1].Trim());
                        if (!author.StartsWith("as listed"))
                        {
                            text.Append(" by ").Append(author);
                        }

                        text.Append(" (").Append(cells[4].Trim()).Append(")\n");
                    }
                }
            }

            // P17: the SIL Open Font License asks for each font's copyright notice and licence
            // to travel with the game. Both fonts are inside the build.
            text.Append("\nFonts\n")
                .Append("- Fredoka: Copyright 2016 The Fredoka Project Authors (https://github.com/hafontia/Fredoka-One).\n")
                .Append("- Liberation Sans: Digitized data copyright (c) 2010 Google Corporation with Reserved Font Arimo, ")
                .Append("Tinos and Cousine. Copyright (c) 2012 Red Hat, Inc. with Reserved Font Name Liberation.\n")
                .Append("Both fonts are licensed under the SIL Open Font License, Version 1.1 (https://openfontlicense.org).\n")
                .Append("\nMade with Unity. Pets, worlds, icons and game design: made for EdgePals.\n")
                .Append("Thank you to every artist who shares their work for free.\n");
            File.WriteAllText(CreditsPath, text.ToString());
            AssetDatabase.ImportAsset(CreditsPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<TextAsset>(CreditsPath);
        }

        // -----------------------------------------------------------------
        // Loading overlay
        // -----------------------------------------------------------------

        public static GameObject BuildLoadingOverlay(HudFactory f)
        {
            var root = new GameObject("LoadingOverlay", typeof(RectTransform)) { layer = 5 };
            try
            {
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                root.AddComponent<GraphicRaycaster>();
                CanvasGroup group = root.AddComponent<CanvasGroup>();

                RectTransform back = HudFactory.Stretch(root.transform, "Sky");
                Image sky = back.gameObject.AddComponent<Image>();
                sky.color = SkyBlue;
                Sprite logoArt = EdgePals.EditorTools.Build.EdgePalsAppIcons.LogoSprite();
                RectTransform logo;
                if (logoArt != null)
                {
                    // P17: the logo artwork; the loading overlay bounces this rect.
                    float logoHeight = 380f;
                    float logoWidth = logoHeight * logoArt.rect.width / logoArt.rect.height;
                    logo = HudFactory.Rect(root.transform, "Logo", HudFactory.Centre, new Vector2(0f, 150f), new Vector2(logoWidth, logoHeight));
                    f.Image(logo, "Art", logoArt, HudFactory.Centre, Vector2.zero, new Vector2(logoWidth, logoHeight));
                }
                else
                {
                    logo = HudFactory.Rect(root.transform, "Logo", HudFactory.Centre, new Vector2(0f, 120f), new Vector2(1000f, 260f));
                    f.Image(logo, "Paw", f.Theme.coin, HudFactory.Centre, new Vector2(-400f, 0f), new Vector2(200f, 200f));
                    f.Text(logo, "Name", "EdgePals", HudFactory.Centre, new Vector2(90f, 0f), new Vector2(780f, 240f), 190f, TextAlignmentOptions.Center,
                        f.Theme.coinColor);
                }
                RectTransform bar = HudFactory.Rect(root.transform, "Bar", HudFactory.Centre, new Vector2(0f, -220f), new Vector2(900f, 60f));
                f.Image(bar, "Track", f.Theme.panel, HudFactory.Centre, Vector2.zero, new Vector2(900f, 60f), new Color(1f, 1f, 1f, 0.9f));
                Image fill = f.Image(bar, "Fill", f.Theme.panel, HudFactory.Centre, Vector2.zero, new Vector2(880f, 40f), f.Theme.mint);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillAmount = 0f;
                Image runner = f.Image(bar, "Runner", f.Theme.fallbackHead, HudFactory.Centre, new Vector2(-450f, 40f), new Vector2(120f, 120f));
                TextMeshProUGUI label = f.Text(root.transform, "Label", "Loading...", HudFactory.Centre, new Vector2(0f, -330f), new Vector2(600f, 80f), 52f);
                var overlay = root.AddComponent<LoadingOverlay>();
                overlay.EditorSetup(group, logo, fill, bar, runner.rectTransform, label);
                EdgePalsVisualsContent.EnsureFolder(Path.GetDirectoryName(LoadingPrefabPath).Replace('\\', '/'));
                return PrefabUtility.SaveAsPrefabAsset(root, LoadingPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // -----------------------------------------------------------------
        // MainMenu scene
        // -----------------------------------------------------------------

        public static void BuildMainMenu(List<string> screenPrefabPaths, MenuData data)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            data.Reload();
            Light sun = CreateLight();
            Camera camera = CreateCamera(new Vector3(1.6f, 1.5f, -4.6f), new Vector3(1.6f, 0.75f, 0f), 40f);
            Transform world = CreateDiorama(new Vector3(0f, 0f, 0f), false);
            AddPalette(sun, camera);

            var stageObject = new GameObject("MenuStage");
            var spot = new GameObject("PodiumSpot").transform;
            spot.SetParent(stageObject.transform, false);
            spot.localPosition = new Vector3(0f, 0.36f, 0f);
            spot.localRotation = Quaternion.Euler(0f, 160f, 0f);
            var stage = stageObject.AddComponent<MenuStage>();
            stage.EditorSetup(spot);
            stage.EditorSetShelf(EdgePalsProgressionScreens.Shelf(stageObject.transform));
            world.SetParent(stageObject.transform, true);

            GameObject canvas = CreateCanvas("MenuCanvas", out Transform safe);
            var screens = new List<MenuScreen>();
            foreach (string path in screenPrefabPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, safe);
                screens.Add(instance.GetComponent<MenuScreen>());
            }

            var router = canvas.AddComponent<ScreenRouter>();
            router.EditorSetup(screens.ToArray(), "main");
            var menuRoot = canvas.AddComponent<MenuRoot>();
            menuRoot.EditorSetup(router, stage, data.Hud, data.Menu, data.Pets, data.Sessions, data.Cosmetics, data.Strings, data.Credits, data.Worlds);
            CreateEventSystem();
            EditorSceneManager.SaveScene(scene, MainMenuPath);
        }

        // -----------------------------------------------------------------
        // Results scene
        // -----------------------------------------------------------------

        public static void BuildResults(MenuData data)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            data.Reload();
            var m = new MenuFactory(new HudFactory(data.Hud), data.Menu);
            Light sun = CreateLight();
            Camera camera = CreateCamera(new Vector3(0f, 1.75f, -6.6f), new Vector3(0f, 0.95f, 0f), 38f);
            Transform world = CreateDiorama(Vector3.zero, true);
            AddPalette(sun, camera);

            var podiumObject = new GameObject("Podium");
            world.SetParent(podiumObject.transform, true);
            var spots = new Transform[4];
            Vector3[] places =
            {
                new Vector3(0f, 0.62f, 0f), new Vector3(-0.95f, 0.42f, 0.05f), new Vector3(0.95f, 0.26f, 0.05f), new Vector3(-1.2f, 0f, -0.9f)
            };
            for (int i = 0; i < 4; i++)
            {
                spots[i] = new GameObject("Place" + (i + 1)).transform;
                spots[i].SetParent(podiumObject.transform, false);
                spots[i].localPosition = places[i];
                spots[i].localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            var podium = podiumObject.AddComponent<PodiumStage>();
            podium.EditorSetup(spots);

            GameObject canvas = CreateCanvas("ResultsCanvas", out Transform safe);
            RectTransform page = HudFactory.Stretch(safe, "Results");
            EdgePalsResultsLayout.Build(m, page, out CurrencyBar currency, out RectTransform[] flyers);
            var results = page.gameObject.AddComponent<ResultsScreen>();
            results.EditorSetup(data.Hud, data.Menu, podium, currency, data.Pets, data.Strings, flyers);
            CreateEventSystem();
            EditorSceneManager.SaveScene(scene, ResultsPath);
        }

        // -----------------------------------------------------------------
        // Pieces
        // -----------------------------------------------------------------

        private static Light CreateLight()
        {
            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.9f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            lightObject.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.72f, 0.76f, 0.84f);
            return light;
        }

        private static Camera CreateCamera(Vector3 position, Vector3 lookAt, float fov)
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyBlue;
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 140f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.position = position;
            cameraObject.transform.LookAt(lookAt);

            var sky = new GameObject("SkyDome");
            sky.transform.SetParent(cameraObject.transform, false);
            EdgePalsVisualsContent.SetVisual(sky, EdgePalsVisualsContent.LoadGeneratedMesh("Sky_Dome.asset"),
                EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.SkyMaterial), false);
            return camera;
        }

        /// <summary>Shares the meadow palette with the race, so menu pets and props look the same.</summary>
        private static void AddPalette(Light sun, Camera camera)
        {
            var environment = new GameObject("[Environment]");
            var applier = environment.AddComponent<PaletteApplier>();
            EdgePalsRaceField.ApplyProperties(applier,
                ("palette", (object)EdgePalsVisualsContent.GetOrCreatePalette()),
                ("sunLight", sun),
                ("targetCamera", camera));
        }

        /// <summary>A round meadow island with a toy podium (one step, or three for the results), trees, flowers and hills.</summary>
        private static Transform CreateDiorama(Vector3 centre, bool threeSteps)
        {
            var root = new GameObject("Diorama").transform;
            root.position = centre;
            Material material = EdgePalsVisualsContent.GetMaterial("M_Toon_VertexColor");
            var b = new EdgePalsMeshBuilder();
            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, -0.05f, 2f)), 9f, 0.1f, 40, new Color(0.56f, 0.84f, 0.45f));
            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, -0.04f, 2f)), 8.4f, 0.1f, 40, new Color(0.62f, 0.88f, 0.5f));
            if (threeSteps)
            {
                Step(b, new Vector3(0f, 0f, 0f), 0.62f, new Color(1f, 0.8f, 0.25f));
                Step(b, new Vector3(-0.95f, 0f, 0.05f), 0.42f, new Color(0.8f, 0.84f, 0.92f));
                Step(b, new Vector3(0.95f, 0f, 0.05f), 0.26f, new Color(0.88f, 0.6f, 0.38f));
            }
            else
            {
                b.Cylinder(Matrix4x4.Translate(new Vector3(0f, 0.15f, 0f)), 0.85f, 0.3f, 32, new Color(1f, 0.55f, 0.55f));
                b.Cylinder(Matrix4x4.Translate(new Vector3(0f, 0.33f, 0f)), 0.78f, 0.06f, 32, new Color(1f, 0.85f, 0.35f));
            }

            // Round trees and flowers around the edge, clear of the camera's view of the podium.
            var trees = new[]
            {
                new Vector3(-3.2f, 0f, 3.2f), new Vector3(3.8f, 0f, 4.2f), new Vector3(-5.2f, 0f, 1.2f), new Vector3(5.6f, 0f, 1.8f),
                new Vector3(-1.4f, 0f, 6.2f), new Vector3(1.8f, 0f, 7f)
            };
            for (int i = 0; i < trees.Length; i++)
            {
                float h = 1.2f + (i % 3) * 0.35f;
                b.Cylinder(Matrix4x4.Translate(trees[i] + new Vector3(0f, h * 0.5f, 0f)), 0.12f, h, 8, new Color(0.65f, 0.45f, 0.32f));
                b.Sphere(Matrix4x4.Translate(trees[i] + new Vector3(0f, h + 0.45f, 0f)), new Vector3(0.75f, 0.7f, 0.75f), 12, 8,
                    i % 2 == 0 ? new Color(0.45f, 0.78f, 0.42f) : new Color(1f, 0.7f, 0.78f));
            }

            for (int i = 0; i < 14; i++)
            {
                float a = i * 0.9f;
                var p = new Vector3(Mathf.Sin(a) * (2.2f + i % 4 * 0.9f), 0.06f, 2f + Mathf.Cos(a) * (2.6f + i % 3));
                if (p.z < 0.4f && Mathf.Abs(p.x) < 2.5f)
                {
                    continue;
                }

                Color petal = i % 3 == 0 ? new Color(1f, 0.55f, 0.6f) : i % 3 == 1 ? new Color(1f, 0.85f, 0.3f) : new Color(0.72f, 0.6f, 0.96f);
                b.Sphere(Matrix4x4.Translate(p), new Vector3(0.12f, 0.08f, 0.12f), 8, 5, petal);
            }

            // Distant soft hills.
            for (int i = 0; i < 5; i++)
            {
                var p = new Vector3(-24f + i * 12f, -2f, 30f + (i % 2) * 6f);
                b.Sphere(Matrix4x4.Translate(p), new Vector3(10f, 6f, 6f), 18, 10, i % 2 == 0 ? new Color(0.5f, 0.8f, 0.5f) : new Color(0.58f, 0.86f, 0.55f));
            }

            EdgePalsVisualsContent.EnsureFolder(MeshFolder);
            string meshName = threeSteps ? "Menu_ResultsDiorama" : "Menu_Diorama";
            Mesh mesh = EdgePalsVisualsContent.SaveMesh(b.ToMesh(meshName, Vector3.zero), MeshFolder + "/" + meshName + ".asset");
            var visual = new GameObject("Ground");
            visual.transform.SetParent(root, false);
            EdgePalsVisualsContent.SetVisual(visual, mesh, material, true);
            return root;
        }

        private static void Step(EdgePalsMeshBuilder b, Vector3 position, float height, Color top)
        {
            b.RoundedBox(Matrix4x4.Translate(position + new Vector3(0f, height * 0.5f, 0f)), new Vector3(0.9f, height, 0.8f), 0.08f, 2,
                new Color(1f, 0.97f, 0.9f));
            b.RoundedBox(Matrix4x4.Translate(position + new Vector3(0f, height - 0.02f, 0f)), new Vector3(0.94f, 0.06f, 0.84f), 0.03f, 2, top);
        }

        private static GameObject CreateCanvas(string name, out Transform safeArea)
        {
            var root = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            RectTransform safe = HudFactory.Stretch(root.transform, "SafeArea");
            safe.gameObject.AddComponent<SafeAreaFitter>();
            safeArea = safe;
            return root;
        }

        private static void CreateEventSystem()
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }

        /// <summary>The data assets the menu scenes reference. Reloaded after NewScene (which unloads assets).</summary>
        internal sealed class MenuData
        {
            public HudTheme Hud;
            public MenuTheme Menu;
            public PetCatalog Pets;
            public SessionCatalog Sessions;
            public CosmeticCatalog Cosmetics;
            public LocalizationSet Strings;
            public TextAsset Credits;
            public EdgePals.Worlds.WorldCatalog Worlds;

            public void Reload()
            {
                Hud = AssetDatabase.LoadAssetAtPath<HudTheme>(EdgePalsHudContent.ThemePath);
                Menu = AssetDatabase.LoadAssetAtPath<MenuTheme>(EdgePalsCosmeticsContent.MenuThemePath);
                Pets = EdgePals.EditorTools.Pets.EdgePalsPetBuilder.LoadCatalog();
                Sessions = AssetDatabase.LoadAssetAtPath<SessionCatalog>(EdgePalsSessionContent.CatalogPath);
                Cosmetics = AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(EdgePalsCosmeticsContent.CatalogPath);
                Strings = AssetDatabase.LoadAssetAtPath<LocalizationSet>(EdgePalsStrings.SetPath);
                Credits = AssetDatabase.LoadAssetAtPath<TextAsset>(CreditsPath);
                Worlds = AssetDatabase.LoadAssetAtPath<EdgePals.Worlds.WorldCatalog>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.WorldCatalogPath);
            }
        }
    }
}
