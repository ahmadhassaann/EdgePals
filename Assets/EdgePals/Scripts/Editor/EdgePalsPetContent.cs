using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Generates all Module 2 content: the RunnerConfig asset, the placeholder puppy prefab
    /// built from primitives, and a standalone scene for testing the controller on its own.
    ///
    /// The pet is primitives because Module 2 is about how the controller feels, not about
    /// art. Every reference the controller needs is wired here rather than by hand, because a
    /// single unassigned field is the difference between a pet that runs and a silent console
    /// error, and that is a bad way to spend an afternoon.
    ///
    /// Idempotent: anything that already exists is left alone. The only exception is the
    /// RunnerTest scene, which is rebuilt on request and asks first.
    /// </summary>
    public static class EdgePalsPetContent
    {
        private const string Root = "Assets/EdgePals";
        private const string MaterialsFolder = Root + "/Art/Materials";
        private const string CharacterPrefabs = Root + "/Prefabs/Characters";
        private const string PetsFolder = Root + "/Data/Pets";

        public const string RunnerConfigPath = PetsFolder + "/RunnerConfig.asset";
        public const string PetPrefabPath = CharacterPrefabs + "/Pet_Puppy_Placeholder.prefab";

        private const string TestScenePath = Root + "/Scenes/RunnerTest.unity";

        // "Sunny Toybox Adventure" palette, matching the Module 3 placeholders.
        private static readonly Color SkyBlue = new Color(0.53f, 0.81f, 0.92f);
        private static readonly Color Mint = new Color(0.60f, 0.93f, 0.78f);
        private static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);
        private static readonly Color CaramelBrown = new Color(0.76f, 0.56f, 0.34f);
        private static readonly Color Cream = new Color(0.98f, 0.93f, 0.82f);
        private static readonly Color GrassGreen = new Color(0.52f, 0.80f, 0.45f);
        private static readonly Color OffWhite = new Color(0.96f, 0.96f, 0.93f);
        private static readonly Color CocoaDark = new Color(0.20f, 0.15f, 0.13f);

        // -----------------------------------------------------------------
        // Content
        // -----------------------------------------------------------------

        [MenuItem("Tools/EdgePals/Pet/Build Module 2 Content", priority = 40)]
        public static void BuildAll()
        {
            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Build Pet Content",
                "This creates the RunnerConfig asset and the placeholder puppy prefab under " +
                "Assets/EdgePals.\n\nAnything that already exists is left untouched. " +
                "Nothing is deleted.",
                "Build",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            EdgePalsSetup.CreateFolders();

            RunnerConfig config = GetOrCreateRunnerConfig();
            CreatePetPrefab(config);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[EdgePals] Module 2 pet content built.\n" +
                      "Next: Tools > EdgePals > Pet > Build Runner Test Scene to try the " +
                      "controller on its own, or Tools > EdgePals > Track > Build Race01 Scene " +
                      "to race it on the real track.");
        }

        private static RunnerConfig GetOrCreateRunnerConfig()
        {
            var existing = AssetDatabase.LoadAssetAtPath<RunnerConfig>(RunnerConfigPath);
            if (existing != null)
            {
                return existing;
            }

            // The defaults on the class are already the tuned values; creating the asset is
            // enough. They are left editable rather than hard-coded so feel can be tuned
            // without a recompile, including while the game is playing.
            var config = ScriptableObject.CreateInstance<RunnerConfig>();
            AssetDatabase.CreateAsset(config, RunnerConfigPath);
            return config;
        }

        /// <summary>
        /// Builds the placeholder puppy: a caramel body, floppy ears, a waggable tail and a
        /// coral collar, all from primitives and all with their colliders removed. The only
        /// collider on the pet is the capsule on the root, which is what the track's triggers
        /// test against.
        /// </summary>
        private static void CreatePetPrefab(RunnerConfig config)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PetPrefabPath) != null)
            {
                return;
            }

            Material fur = GetOrCreateMaterial("M_Placeholder_Pet", CaramelBrown);
            Material cream = GetOrCreateMaterial("M_Placeholder_PetCream", Cream);
            Material dark = GetOrCreateMaterial("M_Placeholder_PetDark", CocoaDark);
            Material collar = GetOrCreateMaterial("M_Placeholder_PetCollar", Coral);

            var root = new GameObject("Pet_Puppy_Placeholder");

            // Pivoted at the feet, so the controller's height is the height of the ground and
            // the animation can squash the pet without it sinking into the track.
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);

            AddCapsule(body, "Torso", fur,
                new Vector3(0f, 0.62f, 0.02f), new Vector3(90f, 0f, 0f), new Vector3(0.62f, 0.45f, 0.62f));

            AddSphere(body, "Head", fur, new Vector3(0f, 0.98f, 0.40f), 0.60f);
            AddSphere(body, "Muzzle", cream, new Vector3(0f, 0.90f, 0.66f), 0.34f);
            AddSphere(body, "Nose", dark, new Vector3(0f, 0.95f, 0.79f), 0.14f);

            AddSphere(body, "Eye_L", dark, new Vector3(-0.15f, 1.08f, 0.60f), 0.12f);
            AddSphere(body, "Eye_R", dark, new Vector3(0.15f, 1.08f, 0.60f), 0.12f);

            AddSquashedSphere(body, "Ear_L", fur,
                new Vector3(-0.26f, 1.10f, 0.32f), new Vector3(0f, 0f, 18f), new Vector3(0.16f, 0.36f, 0.20f));
            AddSquashedSphere(body, "Ear_R", fur,
                new Vector3(0.26f, 1.10f, 0.32f), new Vector3(0f, 0f, -18f), new Vector3(0.16f, 0.36f, 0.20f));

            AddCapsule(body, "Leg_FL", cream,
                new Vector3(-0.21f, 0.24f, 0.26f), Vector3.zero, new Vector3(0.17f, 0.24f, 0.17f));
            AddCapsule(body, "Leg_FR", cream,
                new Vector3(0.21f, 0.24f, 0.26f), Vector3.zero, new Vector3(0.17f, 0.24f, 0.17f));
            AddCapsule(body, "Leg_BL", cream,
                new Vector3(-0.21f, 0.24f, -0.26f), Vector3.zero, new Vector3(0.17f, 0.24f, 0.17f));
            AddCapsule(body, "Leg_BR", cream,
                new Vector3(0.21f, 0.24f, -0.26f), Vector3.zero, new Vector3(0.17f, 0.24f, 0.17f));

            AddCylinder(body, "Collar", collar,
                new Vector3(0f, 0.86f, 0.26f), new Vector3(90f, 0f, 0f), new Vector3(0.50f, 0.04f, 0.50f));

            // The tail is its own child of the body so the animation can wag it around its own
            // base without touching the rest of the pet.
            var tailRoot = new GameObject("Tail");
            tailRoot.transform.SetParent(body.transform, false);
            tailRoot.transform.localPosition = new Vector3(0f, 0.78f, -0.42f);
            AddCapsule(tailRoot, "TailVisual", fur,
                new Vector3(0f, 0.10f, -0.10f), new Vector3(-45f, 0f, 0f), new Vector3(0.13f, 0.22f, 0.13f));

            // Trigger volume. Height and radius are what the slide shrinks, and the standing
            // height is deliberately just over a metre so a low arch clips it and a jump does not.
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.60f, 0f);
            capsule.radius = 0.36f;
            capsule.height = 1.20f;

            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
            rigidbody.interpolation = RigidbodyInterpolation.None;

            // Order matters only for readability here; RequireComponent would add the missing
            // ones anyway, but then they would not be wired up.
            root.AddComponent<LaneMovementController>();
            root.AddComponent<JumpController>();
            SlideController slide = root.AddComponent<SlideController>();
            RunnerController runner = root.AddComponent<RunnerController>();
            RunnerAnimationController petAnimation = root.AddComponent<RunnerAnimationController>();
            root.AddComponent<MobileSwipeInput>();
            root.AddComponent<KeyboardRunnerInput>();

            var trackConfig = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);

            ApplyProperties(slide, ("bodyCollider", (object)capsule));
            ApplyProperties(runner,
                ("runnerConfig", (object)config),
                ("trackConfig", trackConfig));
            ApplyProperties(petAnimation,
                ("body", (object)body.transform),
                ("tail", tailRoot.transform));

            PrefabUtility.SaveAsPrefabAsset(root, PetPrefabPath);
            Object.DestroyImmediate(root);
        }

        // -----------------------------------------------------------------
        // Standalone test scene
        // -----------------------------------------------------------------

        [MenuItem("Tools/EdgePals/Pet/Build Runner Test Scene", priority = 41)]
        public static void BuildTestScene()
        {
            var petPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PetPrefabPath);
            if (petPrefab == null)
            {
                EditorUtility.DisplayDialog(
                    "EdgePals - Missing Content",
                    "The pet prefab has not been generated yet.\n\n" +
                    "Run Tools > EdgePals > Pet > Build Module 2 Content first.",
                    "OK");
                return;
            }

            bool sceneExists = System.IO.File.Exists(TestScenePath);
            bool confirmed = EditorUtility.DisplayDialog(
                "EdgePals - Build Runner Test Scene",
                sceneExists
                    ? "RunnerTest.unity already exists and will be REPLACED.\n\n" +
                      "Any manual changes you made to that scene will be lost."
                    : "This creates Assets/EdgePals/Scenes/RunnerTest.unity: a flat straight " +
                      "track with lane markings and a few visual gates, for testing the pet " +
                      "controller with no race systems involved.",
                sceneExists ? "Replace scene" : "Create scene",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLighting();

            var trackConfig = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            float laneWidth = trackConfig != null ? trackConfig.LaneWidth : 2.5f;
            int laneCount = trackConfig != null ? trackConfig.LaneCount : 3;

            CreateTestGround(laneCount, laneWidth);
            CreateTestGates(laneWidth);

            var pet = (GameObject)PrefabUtility.InstantiatePrefab(petPrefab);
            pet.name = "Pet";
            pet.transform.position = Vector3.zero;

            CreateCamera(pet.transform);

            EditorSceneManager.SaveScene(scene, TestScenePath);

            // Deliberately not added to Build Settings: this is a development scene, not a
            // part of the game.
            Debug.Log("[EdgePals] RunnerTest scene built. Press Play.\n" +
                      "Keyboard: A/D or left/right change lane, Space/W/Up jumps, S/Down slides.\n" +
                      "Mouse: click-drag in the Game view to swipe. Touch works on device.");
        }

        private static void CreateLighting()
        {
            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.9f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48f, -25f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.68f, 0.74f, 0.8f);
        }

        /// <summary>
        /// A flat 400m run with a stripe down each lane centre, so a lane change is something
        /// you can see landing rather than something you have to feel.
        /// </summary>
        private static void CreateTestGround(int laneCount, float laneWidth)
        {
            Material grass = GetOrCreateMaterial("M_Placeholder_Grass", GrassGreen);
            Material stripe = GetOrCreateMaterial("M_Placeholder_Rail", OffWhite);

            var ground = new GameObject("Ground");
            float width = laneCount * laneWidth + 2f;

            // Split into 60m pieces rather than one enormous box, so the frustum culls most of
            // it and the scene behaves like the streamed track it stands in for.
            for (int i = 0; i < 7; i++)
            {
                AddBox(ground, "Ground_" + i, grass,
                    new Vector3(0f, -0.1f, 30f + i * 60f), Vector3.zero, new Vector3(width, 0.2f, 60f));
            }

            for (int lane = 0; lane < laneCount; lane++)
            {
                float x = (lane - (laneCount - 1) * 0.5f) * laneWidth;
                AddBox(ground, "LaneStripe_" + lane, stripe,
                    new Vector3(x, 0.005f, 200f), Vector3.zero, new Vector3(0.10f, 0.02f, 400f));
            }
        }

        /// <summary>
        /// Visual-only gates. They have no colliders and no Obstacle components: this scene
        /// exists to test the controller, so nothing here can score, stumble or block. They
        /// are simply something to aim a jump or a slide at.
        /// </summary>
        private static void CreateTestGates(float laneWidth)
        {
            Material barrier = GetOrCreateMaterial("M_Placeholder_Barrier", Coral);
            Material tunnel = GetOrCreateMaterial("M_Placeholder_Tunnel", Mint);

            var gates = new GameObject("VisualGates");

            // Jump markers: low fences in the centre lane, at the pet's shin height.
            for (int i = 0; i < 4; i++)
            {
                AddBox(gates, "JumpGate_" + i, barrier,
                    new Vector3(0f, 0.45f, 30f + i * 60f), Vector3.zero, new Vector3(laneWidth * 0.9f, 0.9f, 0.4f));
            }

            // Slide markers: a bar hung at chest height, which a standing pet passes through
            // and a sliding one passes under.
            for (int i = 0; i < 4; i++)
            {
                AddBox(gates, "SlideGate_" + i, tunnel,
                    new Vector3(0f, 1.6f, 60f + i * 60f), Vector3.zero, new Vector3(laneWidth * 0.9f, 0.7f, 0.4f));
            }
        }

        private static void CreateCamera(Transform petTransform)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyBlue;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 140f;

            cameraObject.AddComponent<AudioListener>();

            var follow = cameraObject.AddComponent<RaceCameraFollow>();
            follow.SetTarget(petTransform);

            cameraObject.transform.position = new Vector3(0f, 4.2f, -7.5f);
        }

        // -----------------------------------------------------------------
        // Primitive helpers
        // -----------------------------------------------------------------

        private static GameObject AddPrimitive(
            GameObject parent,
            PrimitiveType type,
            string childName,
            Material material,
            Vector3 position,
            Vector3 eulerAngles,
            Vector3 scale)
        {
            GameObject instance = GameObject.CreatePrimitive(type);
            instance.name = childName;
            instance.transform.SetParent(parent.transform, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.Euler(eulerAngles);
            instance.transform.localScale = scale;

            // Primitives arrive with a collider. The pet must present exactly one collider to
            // the track's triggers, and scenery here must present none at all.
            Object.DestroyImmediate(instance.GetComponent<Collider>());

            var renderer = instance.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            return instance;
        }

        private static GameObject AddBox(
            GameObject parent, string childName, Material material,
            Vector3 position, Vector3 eulerAngles, Vector3 scale)
        {
            return AddPrimitive(parent, PrimitiveType.Cube, childName, material, position, eulerAngles, scale);
        }

        private static GameObject AddCapsule(
            GameObject parent, string childName, Material material,
            Vector3 position, Vector3 eulerAngles, Vector3 scale)
        {
            return AddPrimitive(parent, PrimitiveType.Capsule, childName, material, position, eulerAngles, scale);
        }

        private static GameObject AddCylinder(
            GameObject parent, string childName, Material material,
            Vector3 position, Vector3 eulerAngles, Vector3 scale)
        {
            return AddPrimitive(parent, PrimitiveType.Cylinder, childName, material, position, eulerAngles, scale);
        }

        private static GameObject AddSphere(
            GameObject parent, string childName, Material material, Vector3 position, float diameter)
        {
            return AddPrimitive(
                parent, PrimitiveType.Sphere, childName, material, position, Vector3.zero, Vector3.one * diameter);
        }

        private static GameObject AddSquashedSphere(
            GameObject parent, string childName, Material material,
            Vector3 position, Vector3 eulerAngles, Vector3 scale)
        {
            return AddPrimitive(parent, PrimitiveType.Sphere, childName, material, position, eulerAngles, scale);
        }

        private static Material GetOrCreateMaterial(string materialName, Color color)
        {
            string path = MaterialsFolder + "/" + materialName + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("EdgePals/Toon") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader);

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.1f);
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Writes private [SerializeField] values, reporting a missing name loudly.</summary>
        private static void ApplyProperties(Object target, params (string name, object value)[] values)
        {
            if (target == null)
            {
                Debug.LogError("[EdgePals] Pet setup tried to configure a missing component.");
                return;
            }

            var serialized = new SerializedObject(target);

            foreach ((string name, object value) in values)
            {
                SerializedProperty property = serialized.FindProperty(name);
                if (property == null)
                {
                    Debug.LogError("[EdgePals] " + target.GetType().Name +
                                   " has no serialized field named '" + name +
                                   "'. Setup code needs updating after a rename.", target);
                    continue;
                }

                if (value is Object objectValue)
                {
                    property.objectReferenceValue = objectValue;
                }
                else if (value == null)
                {
                    property.objectReferenceValue = null;
                }
                else
                {
                    Debug.LogError("[EdgePals] Unsupported value for '" + name + "'.", target);
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
