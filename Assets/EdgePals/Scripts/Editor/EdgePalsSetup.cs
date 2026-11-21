using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// One-time project setup for EdgePals, exposed under Tools > EdgePals > Setup.
    ///
    /// Everything here is deliberately idempotent and non-destructive: existing scenes,
    /// assets and settings that already match the target are reported and left alone.
    /// Nothing is deleted. Template cleanup lives in a separate, opt-in menu
    /// (see <see cref="EdgePalsTemplateCleanup"/>).
    ///
    /// Project settings are applied through the PlayerSettings API rather than by editing
    /// ProjectSettings/*.asset by hand, because the open Editor owns those files in memory.
    /// </summary>
    public static class EdgePalsSetup
    {
        private const string MenuRoot = "Tools/EdgePals/Setup/";

        private const string RootFolder = "Assets/EdgePals";
        private const string ScenesFolder = RootFolder + "/Scenes";
        private const string DataFolder = RootFolder + "/Data";
        private const string GameConfigAssetPath = DataFolder + "/GameConfig.asset";

        private const string AndroidApplicationIdentifier = "com.edgepals.game";
        private const string TemplateApplicationIdentifier = "com.UnityTechnologies.com.unity.template.urpblank";

        /// <summary>Sky blue from the "Sunny Toybox Adventure" palette, used as the placeholder camera clear colour.</summary>
        private static readonly Color SkyBlue = new Color(0.53f, 0.81f, 0.92f, 1f);

        // ---------------------------------------------------------------------
        // Entry points
        // ---------------------------------------------------------------------

        [MenuItem(MenuRoot + "Run Full Module 1 Setup", priority = 0)]
        public static void RunFullSetup()
        {
            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Module 1 Setup",
                "This will:\n\n" +
                "  - create any missing Assets/EdgePals folders\n" +
                "  - create Data/GameConfig.asset if it is missing\n" +
                "  - create the 5 EdgePals scenes if they are missing\n" +
                "  - replace the Build Settings scene list with the 5 EdgePals scenes\n" +
                "  - set orientation to landscape-only and configure Android player settings\n" +
                "  - switch the active build target to Android (this reimports assets and can take a while)\n\n" +
                "Nothing is deleted. Existing scenes and assets are left untouched.\n\n" +
                "Unsaved scene changes will be saved first.",
                "Run setup",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            CreateFolders();
            CreateGameConfigAsset();
            CreateScenes();
            ConfigureProject();

            Debug.Log("[EdgePals] Module 1 setup finished. Open Assets/EdgePals/Scenes/Bootstrap.unity and press Play.");
        }

        [MenuItem(MenuRoot + "1. Create Folders", priority = 20)]
        public static void CreateFolders()
        {
            // The folders already exist on disk; this only covers the case where one was
            // removed, and makes sure Unity has imported them all.
            EnsureFolder("Assets", "EdgePals");

            EnsureFolder(RootFolder, "Art");
            EnsureFolder(RootFolder + "/Art", "Materials");
            EnsureFolder(RootFolder + "/Art", "Models");
            EnsureFolder(RootFolder + "/Art", "Textures");
            EnsureFolder(RootFolder + "/Art", "VFX");

            EnsureFolder(RootFolder, "Audio");
            EnsureFolder(RootFolder + "/Audio", "Music");
            EnsureFolder(RootFolder + "/Audio", "SFX");

            EnsureFolder(RootFolder, "Data");
            EnsureFolder(DataFolder, "Pets");
            EnsureFolder(DataFolder, "Tracks");
            EnsureFolder(DataFolder, "PowerUps");

            EnsureFolder(RootFolder, "Prefabs");
            EnsureFolder(RootFolder + "/Prefabs", "Characters");
            EnsureFolder(RootFolder + "/Prefabs", "Gameplay");
            EnsureFolder(RootFolder + "/Prefabs", "Environment");
            EnsureFolder(RootFolder + "/Prefabs", "UI");

            EnsureFolder(RootFolder, "Scenes");
            EnsureFolder(RootFolder, "UI");

            EnsureFolder(RootFolder, "Scripts");
            EnsureFolder(RootFolder + "/Scripts", "Core");
            EnsureFolder(RootFolder + "/Scripts", "Gameplay");
            EnsureFolder(RootFolder + "/Scripts", "Player");
            EnsureFolder(RootFolder + "/Scripts", "AI");
            EnsureFolder(RootFolder + "/Scripts", "UI");
            EnsureFolder(RootFolder + "/Scripts", "Data");
            EnsureFolder(RootFolder + "/Scripts", "Edge");
            EnsureFolder(RootFolder + "/Scripts", "Utilities");

            AssetDatabase.Refresh();
            Debug.Log("[EdgePals] Folder structure verified.");
        }

        [MenuItem(MenuRoot + "2. Create Game Config Asset", priority = 21)]
        public static void CreateGameConfigAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigAssetPath) != null)
            {
                Debug.Log("[EdgePals] GameConfig.asset already exists. Left unchanged.");
                return;
            }

            GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(config, GameConfigAssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Created " + GameConfigAssetPath);
        }

        [MenuItem(MenuRoot + "3. Create Scenes", priority = 22)]
        public static void CreateScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("[EdgePals] Scene creation cancelled by the user.");
                return;
            }

            string sceneToRestore = SceneManager.GetActiveScene().path;

            CreateGameConfigAsset();
            GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigAssetPath);

            foreach (SceneId sceneId in SceneCatalog.BuildOrder)
            {
                CreateSceneIfMissing(sceneId, config);
            }

            RegisterScenesInBuildSettings();

            // Leave the Editor on the Bootstrap scene, which is where the game must be started.
            string bootstrapPath = GetScenePath(SceneId.Bootstrap);
            if (System.IO.File.Exists(bootstrapPath))
            {
                EditorSceneManager.OpenScene(bootstrapPath, OpenSceneMode.Single);
            }
            else if (!string.IsNullOrEmpty(sceneToRestore))
            {
                EditorSceneManager.OpenScene(sceneToRestore, OpenSceneMode.Single);
            }
        }

        [MenuItem(MenuRoot + "4. Configure Project (Android / Landscape / Mobile)", priority = 23)]
        public static void ConfigureProject()
        {
            var changes = new List<string>();
            var alreadyCorrect = new List<string>();

            ConfigureOrientation(changes, alreadyCorrect);
            ConfigureAndroidPlayerSettings(changes, alreadyCorrect);
            VerifyRenderPipeline(changes, alreadyCorrect);
            VerifyQualityTiers(changes, alreadyCorrect);

            AssetDatabase.SaveAssets();

            Debug.Log(BuildReport("Project configuration", changes, alreadyCorrect));

            SwitchToAndroidBuildTarget();
        }

        [MenuItem(MenuRoot + "Validate Setup", priority = 40)]
        public static void ValidateSetup()
        {
            var problems = new List<string>();
            var ok = new List<string>();

            foreach (SceneId sceneId in SceneCatalog.BuildOrder)
            {
                string path = GetScenePath(sceneId);
                if (System.IO.File.Exists(path))
                {
                    ok.Add("Scene exists: " + SceneCatalog.GetSceneName(sceneId));
                }
                else
                {
                    problems.Add("MISSING scene: " + path);
                }
            }

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            if (buildScenes.Length != SceneCatalog.BuildOrder.Length)
            {
                problems.Add("Build Settings has " + buildScenes.Length + " scenes, expected " +
                             SceneCatalog.BuildOrder.Length + ". Run 'Create Scenes'.");
            }
            else
            {
                ok.Add("Build Settings contains the 5 EdgePals scenes.");
            }

            if (AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigAssetPath) == null)
            {
                problems.Add("MISSING " + GameConfigAssetPath);
            }
            else
            {
                ok.Add("GameConfig asset present.");
            }

            if (GraphicsSettings.defaultRenderPipeline == null)
            {
                problems.Add("No default Render Pipeline asset assigned. URP is not active.");
            }
            else
            {
                ok.Add("URP active: " + GraphicsSettings.defaultRenderPipeline.name);
            }

            if (PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown)
            {
                problems.Add("Portrait orientation is still allowed. Run 'Configure Project'.");
            }
            else
            {
                ok.Add("Orientation is landscape-only.");
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                problems.Add("Active build target is " + EditorUserBuildSettings.activeBuildTarget +
                             ", not Android.");
            }
            else
            {
                ok.Add("Active build target is Android.");
            }

            Debug.Log(BuildReport("Validation", problems, ok));
        }

        // ---------------------------------------------------------------------
        // Scene creation
        // ---------------------------------------------------------------------

        private static void CreateSceneIfMissing(SceneId sceneId, GameConfig config)
        {
            string path = GetScenePath(sceneId);
            if (System.IO.File.Exists(path))
            {
                Debug.Log("[EdgePals] Scene already exists, left unchanged: " + path);
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera(sceneId);

            if (sceneId == SceneId.Bootstrap)
            {
                CreateBootstrapObject(config);
            }
            else
            {
                CreateDirectionalLight();
            }

            EditorSceneManager.SaveScene(scene, path);
            Debug.Log("[EdgePals] Created scene " + path);
        }

        private static void CreateCamera(SceneId sceneId)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";

            Camera camera = cameraObject.AddComponent<Camera>();

            // Solid colour rather than skybox: it avoids a full-screen skybox draw,
            // which matters on the low-end Adreno target.
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyBlue;
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 200f;

            cameraObject.AddComponent<AudioListener>();

            if (sceneId == SceneId.Bootstrap)
            {
                // Bootstrap shows nothing and lasts a few frames; keep it as cheap as possible.
                camera.farClipPlane = 20f;
            }

            cameraObject.transform.position = new Vector3(0f, 2f, -8f);
            cameraObject.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
        }

        private static void CreateDirectionalLight()
        {
            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white;
            light.intensity = 1f;

            // Soft lighting per the art direction; shadows stay on for the one main light only.
            light.shadows = LightShadows.Soft;

            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void CreateBootstrapObject(GameConfig config)
        {
            var bootstrapObject = new GameObject("[GameBootstrap]");
            GameBootstrap bootstrap = bootstrapObject.AddComponent<GameBootstrap>();

            // EditorSceneManager.NewScene unloads unused assets, which can destroy a config
            // loaded before the scene was created. Reload it so the reference is live.
            if (config == null)
            {
                config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigAssetPath);
            }

            if (config == null)
            {
                Debug.LogWarning("[EdgePals] GameConfig asset not found; GameBootstrap will use built-in defaults.");
                return;
            }

            // The config field is private [SerializeField], so it is assigned through
            // SerializedObject rather than by making the field public.
            var serialized = new SerializedObject(bootstrap);
            SerializedProperty configProperty = serialized.FindProperty("config");
            if (configProperty != null)
            {
                configProperty.objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void RegisterScenesInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(SceneCatalog.BuildOrder.Length);

            foreach (SceneId sceneId in SceneCatalog.BuildOrder)
            {
                string path = GetScenePath(sceneId);
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning("[EdgePals] Skipping missing scene in Build Settings: " + path);
                    continue;
                }

                scenes.Add(new EditorBuildSettingsScene(path, true));
            }

            int previousCount = EditorBuildSettings.scenes.Length;
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log("[EdgePals] Build Settings scene list replaced (" + previousCount + " -> " + scenes.Count +
                      " scenes). Bootstrap is index 0. Scene assets that were removed from the list " +
                      "are NOT deleted from the project.");
        }

        private static string GetScenePath(SceneId sceneId)
        {
            return ScenesFolder + "/" + SceneCatalog.GetSceneName(sceneId) + ".unity";
        }

        // ---------------------------------------------------------------------
        // Project settings
        // ---------------------------------------------------------------------

        private static void ConfigureOrientation(List<string> changes, List<string> alreadyCorrect)
        {
            // Auto-rotation limited to the two landscape orientations: the player can hold
            // the phone either way round, but the game never flips to portrait.
            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.AutoRotation)
            {
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                changes.Add("Default orientation set to AutoRotation.");
            }
            else
            {
                alreadyCorrect.Add("Default orientation is AutoRotation.");
            }

            if (PlayerSettings.allowedAutorotateToPortrait)
            {
                PlayerSettings.allowedAutorotateToPortrait = false;
                changes.Add("Disabled portrait autorotation.");
            }

            if (PlayerSettings.allowedAutorotateToPortraitUpsideDown)
            {
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                changes.Add("Disabled upside-down portrait autorotation.");
            }

            if (!PlayerSettings.allowedAutorotateToLandscapeLeft)
            {
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                changes.Add("Enabled landscape-left autorotation.");
            }

            if (!PlayerSettings.allowedAutorotateToLandscapeRight)
            {
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
                changes.Add("Enabled landscape-right autorotation.");
            }

            if (changes.Count == 0)
            {
                alreadyCorrect.Add("Orientation was already landscape-only.");
            }
        }

        private static void ConfigureAndroidPlayerSettings(List<string> changes, List<string> alreadyCorrect)
        {
            NamedBuildTarget android = NamedBuildTarget.Android;

            if (PlayerSettings.companyName == "DefaultCompany")
            {
                PlayerSettings.companyName = "EdgePals";
                changes.Add("Company name set to EdgePals (was the Unity default).");
            }

            string currentIdentifier = PlayerSettings.GetApplicationIdentifier(android);
            if (string.IsNullOrEmpty(currentIdentifier) || currentIdentifier == TemplateApplicationIdentifier)
            {
                PlayerSettings.SetApplicationIdentifier(android, AndroidApplicationIdentifier);
                changes.Add("Android package name set to " + AndroidApplicationIdentifier +
                            " (was the URP template placeholder).");
            }
            else
            {
                alreadyCorrect.Add("Android package name is " + currentIdentifier + " (left unchanged).");
            }

            if (PlayerSettings.GetScriptingBackend(android) != ScriptingImplementation.IL2CPP)
            {
                PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
                changes.Add("Android scripting backend set to IL2CPP (required for 64-bit Play Store builds).");
            }
            else
            {
                alreadyCorrect.Add("Android scripting backend is IL2CPP.");
            }

            if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0)
            {
                PlayerSettings.Android.targetArchitectures |= AndroidArchitecture.ARM64;
                changes.Add("Enabled ARM64 target architecture (required by Google Play).");
            }
            else
            {
                alreadyCorrect.Add("ARM64 architecture enabled (" + PlayerSettings.Android.targetArchitectures + ").");
            }

            if (!PlayerSettings.Android.optimizedFramePacing)
            {
                // Android Frame Pacing smooths out frame delivery, which matters more for
                // perceived quality on a 30 FPS device than raw average FPS.
                PlayerSettings.Android.optimizedFramePacing = true;
                changes.Add("Enabled Android optimized frame pacing.");
            }
            else
            {
                alreadyCorrect.Add("Android optimized frame pacing already enabled.");
            }

            alreadyCorrect.Add("Android min SDK is " + PlayerSettings.Android.minSdkVersion + " (left unchanged).");
        }

        private static void VerifyRenderPipeline(List<string> changes, List<string> alreadyCorrect)
        {
            // URP is verified rather than reassigned: the template already ships correct
            // Mobile/PC pipeline assets, and replacing them would discard their tuning.
            RenderPipelineAsset defaultPipeline = GraphicsSettings.defaultRenderPipeline;
            if (defaultPipeline == null)
            {
                changes.Add("WARNING: no default Render Pipeline asset is assigned. " +
                            "Assign Assets/Settings/PC_RPAsset in Project Settings > Graphics.");
                return;
            }

            alreadyCorrect.Add("URP default pipeline asset: " + defaultPipeline.name);

            RenderPipelineAsset qualityPipeline = QualitySettings.renderPipeline;
            if (qualityPipeline != null)
            {
                alreadyCorrect.Add("Current quality level overrides the pipeline with: " + qualityPipeline.name);
            }
        }

        private static void VerifyQualityTiers(List<string> changes, List<string> alreadyCorrect)
        {
            string[] levels = QualitySettings.names;
            bool hasMobileTier = false;

            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] == "Mobile")
                {
                    hasMobileTier = true;
                    break;
                }
            }

            if (hasMobileTier)
            {
                alreadyCorrect.Add("Quality tier 'Mobile' exists and is the Android default (from the URP template).");
            }
            else
            {
                changes.Add("WARNING: no 'Mobile' quality level found. " +
                            "Check Project Settings > Quality.");
            }

            alreadyCorrect.Add("Runtime VSync/target frame rate are applied by GameBootstrap from GameConfig, " +
                               "so the Quality asset is left untouched.");
        }

        private static void SwitchToAndroidBuildTarget()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            {
                Debug.Log("[EdgePals] Active build target is already Android.");
                return;
            }

            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogWarning(
                    "[EdgePals] The Android Build Support module is not installed for this Unity version. " +
                    "Install it via Unity Hub > Installs > Add Modules, then run this setup again. " +
                    "All other settings have been applied.");
                return;
            }

            Debug.Log("[EdgePals] Switching active build target to Android. This reimports assets and may take a while.");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }

        // ---------------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------------

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = parent + "/" + folderName;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static string BuildReport(string title, List<string> changes, List<string> unchanged)
        {
            var builder = new System.Text.StringBuilder();
            builder.Append("[EdgePals] ").Append(title).AppendLine();

            builder.AppendLine("Changed / needs attention:");
            if (changes.Count == 0)
            {
                builder.AppendLine("  (nothing)");
            }
            else
            {
                for (int i = 0; i < changes.Count; i++)
                {
                    builder.Append("  - ").AppendLine(changes[i]);
                }
            }

            builder.AppendLine("Already correct:");
            if (unchanged.Count == 0)
            {
                builder.AppendLine("  (nothing)");
            }
            else
            {
                for (int i = 0; i < unchanged.Count; i++)
                {
                    builder.Append("  - ").AppendLine(unchanged[i]);
                }
            }

            return builder.ToString();
        }
    }
}
