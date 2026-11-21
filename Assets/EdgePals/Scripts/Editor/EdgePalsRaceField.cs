using System.Collections.Generic;
using EdgePals.AI;
using EdgePals.Data;
using EdgePals.Player;
using EdgePals.Race;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Generates the Module 4 race field: the three AI profiles and the three rival pet
    /// prefabs the player races against.
    ///
    /// The rivals are built from the same pet prefab as the player, with the swipe and
    /// keyboard components swapped for an <see cref="AiRunnerInput"/> and a new coat of
    /// paint. That is not a shortcut - it is the guarantee. A rival that shares the player's
    /// prefab necessarily shares the player's collider, timings and rules, so there is no
    /// place for a hidden advantage to creep in later.
    ///
    /// Idempotent: anything that already exists is left alone.
    /// </summary>
    public static class EdgePalsRaceField
    {
        private const string Root = "Assets/EdgePals";
        private const string CharacterPrefabs = Root + "/Prefabs/Characters";
        private const string RaceDataFolder = Root + "/Data/Race";
        private const string MaterialsFolder = Root + "/Art/Materials";

        public const string EasyProfilePath = RaceDataFolder + "/AI_Easy.asset";
        public const string NormalProfilePath = RaceDataFolder + "/AI_Normal.asset";
        public const string SkilledProfilePath = RaceDataFolder + "/AI_Skilled.asset";

        /// <summary>The three rivals, in the order they are placed on the starting grid.</summary>
        public static readonly string[] RivalPrefabPaths =
        {
            CharacterPrefabs + "/Pet_Rival_Cat.prefab",
            CharacterPrefabs + "/Pet_Rival_Bunny.prefab",
            CharacterPrefabs + "/Pet_Rival_Puppy.prefab"
        };

        // "Sunny Toybox Adventure" palette, one recognisable colour per rival.
        private static readonly Color Mint = new Color(0.60f, 0.93f, 0.78f);
        private static readonly Color Lavender = new Color(0.78f, 0.70f, 0.95f);
        private static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);

        [MenuItem("Tools/EdgePals/Race/Build Module 4 Content", priority = 80)]
        public static void BuildAll()
        {
            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Build Race Field",
                "This creates the three AI profiles (Easy, Normal, Skilled) and the three " +
                "rival pet prefabs, built from the player pet prefab.\n\n" +
                "Anything that already exists is left untouched. Nothing is deleted.",
                "Build",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            var playerPet = AssetDatabase.LoadAssetAtPath<GameObject>(EdgePalsPetContent.PetPrefabPath);
            if (playerPet == null)
            {
                EditorUtility.DisplayDialog(
                    "EdgePals - Missing Pet",
                    "The player pet prefab does not exist yet.\n\n" +
                    "Run Tools > EdgePals > Pet > Build Module 2 Content first.",
                    "OK");
                return;
            }

            EnsureFolder(RaceDataFolder);

            AiProfile easy = BuildProfile(
                EasyProfilePath, "Pip", AiSkillTier.Easy,
                speed: 0.995f, planAhead: 0.55f, mistakeChance: 0.44f, graceRows: 4);

            AiProfile normal = BuildProfile(
                NormalProfilePath, "Mimi", AiSkillTier.Normal,
                speed: 1.001f, planAhead: 0.80f, mistakeChance: 0.20f, graceRows: 3);

            AiProfile skilled = BuildProfile(
                SkilledProfilePath, "Dash", AiSkillTier.Skilled,
                speed: 1.004f, planAhead: 1.05f, mistakeChance: 0.07f, graceRows: 2);

            BuildRival(playerPet, RivalPrefabPaths[0], easy, "M_Placeholder_RivalCat", Mint);
            BuildRival(playerPet, RivalPrefabPaths[1], normal, "M_Placeholder_RivalBunny", Lavender);
            BuildRival(playerPet, RivalPrefabPaths[2], skilled, "M_Placeholder_RivalPuppy", Coral);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[EdgePals] Module 4 race field built: 3 AI profiles, 3 rival pets.\n" +
                      "Next: Tools > EdgePals > Track > Build Race01 Scene.");
        }

        // -----------------------------------------------------------------
        // Profiles
        // -----------------------------------------------------------------

        /// <summary>
        /// The shipped difficulty curve.
        ///
        /// Note how little the speed changes across the three tiers - under one percent from
        /// Easy to Skilled. Practically the whole difference is in how far ahead the pet reads
        /// the track and how often it fluffs a row, because that is the kind of gap a child
        /// can close by playing better. A rival that was simply faster could not be beaten at
        /// all, however well the child played.
        ///
        /// These numbers are not guesses. An earlier set used an eight percent speed spread,
        /// and it made the finishing order almost fixed - the rivals came home in profile
        /// order every time, and the child was locked into second whatever they did, because
        /// a stumble costs about 0.25s and the pace gap was worth nearly three seconds. The
        /// spread was cut until mistakes decided races instead of pace. See section 10 of
        /// DEVELOPMENT.md for the resulting distribution.
        /// </summary>
        private static AiProfile BuildProfile(
            string path, string displayName, AiSkillTier tier,
            float speed, float planAhead, float mistakeChance, int graceRows)
        {
            var profile = AssetDatabase.LoadAssetAtPath<AiProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<AiProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            profile.SetValues(displayName, tier, speed, planAhead, mistakeChance, graceRows);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        // -----------------------------------------------------------------
        // Rival pets
        // -----------------------------------------------------------------

        /// <summary>
        /// Builds one rival from the player's pet prefab.
        ///
        /// The swipe and keyboard inputs are removed rather than disabled, because
        /// <see cref="RunnerController"/> subscribes to every IRunnerInput on the object -
        /// leaving a keyboard listener on a rival would let the child steer all four pets at
        /// once with the arrow keys.
        /// </summary>
        private static void BuildRival(
            GameObject playerPet, string prefabPath, AiProfile profile, string materialName, Color colour)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            {
                return;
            }

            var root = (GameObject)PrefabUtility.InstantiatePrefab(playerPet);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);

            RemoveComponent<MobileSwipeInput>(root);
            RemoveComponent<KeyboardRunnerInput>(root);

            var runner = root.GetComponent<RunnerController>();
            if (runner != null)
            {
                runner.SetIdentity(profile.DisplayName, false);
                EditorUtility.SetDirty(runner);
            }

            var ai = root.AddComponent<AiRunnerInput>();
            ApplyProperties(ai, ("profile", (object)profile));

            var participant = root.AddComponent<RaceParticipant>();
            ApplyProperties(participant,
                ("stumbleSpeedMultiplier", (object)profile.StumbleSpeedMultiplier),
                ("stumbleRecoverySeconds", profile.StumbleRecoverySeconds));

            Recolour(root, materialName, colour);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// Gives the rival its own coat so the child can tell the four pets apart at a glance.
        /// Only the fur is swapped - the cream muzzle, dark eyes and coral collar stay, so all
        /// four still read as the same family of pet.
        /// </summary>
        private static void Recolour(GameObject root, string materialName, Color colour)
        {
            Material fur = GetOrCreateMaterial(materialName, colour);
            Material playerFur = AssetDatabase.LoadAssetAtPath<Material>(
                MaterialsFolder + "/M_Placeholder_Pet.mat");

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].sharedMaterial == playerFur)
                {
                    renderers[i].sharedMaterial = fur;
                }
            }
        }

        private static void RemoveComponent<T>(GameObject root) where T : Component
        {
            var component = root.GetComponent<T>();
            if (component != null)
            {
                Object.DestroyImmediate(component, true);
            }
        }

        private static Material GetOrCreateMaterial(string materialName, Color colour)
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
                material.SetColor("_BaseColor", colour);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", colour);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.1f);
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        /// <summary>Writes private [SerializeField] values, reporting a missing name loudly.</summary>
        internal static void ApplyProperties(Object target, params (string name, object value)[] values)
        {
            if (target == null)
            {
                Debug.LogError("[EdgePals] Race setup tried to configure a missing component.");
                return;
            }

            var serialized = new SerializedObject(target);

            foreach ((string name, object value) in values)
            {
                SerializedProperty property = serialized.FindProperty(name);
                if (property == null)
                {
                    Debug.LogError("[EdgePals] " + target.GetType().Name +
                                   " has no serialized field named '" + name + "'.", target);
                    continue;
                }

                switch (value)
                {
                    case int intValue:
                        property.intValue = intValue;
                        break;
                    case float floatValue:
                        property.floatValue = floatValue;
                        break;
                    case bool boolValue:
                        property.boolValue = boolValue;
                        break;
                    case string stringValue:
                        property.stringValue = stringValue;
                        break;
                    case Object objectValue:
                        property.objectReferenceValue = objectValue;
                        break;
                    case null:
                        property.objectReferenceValue = null;
                        break;
                    default:
                        Debug.LogError("[EdgePals] Unsupported property type for '" + name + "'.", target);
                        break;
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
