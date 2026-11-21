using System.Collections.Generic;
using EdgePals.AI;
using EdgePals.Data;
using EdgePals.EditorTools.Visuals;
using EdgePals.Pets;
using EdgePals.Player;
using EdgePals.Race;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Pets
{
    /// <summary>
    /// Tools > EdgePals > Pets > Build Pet Prefabs.
    ///
    /// Generates the four chibi pets from <see cref="EdgePalsPetRecipes"/>: face atlas and fur
    /// noise textures, one FluffShell material per pet, a rigidly skinned mesh per shell count
    /// (2, 3, 6, 12), and a player and a rival prefab per pet with every gameplay and
    /// personality component wired. Then the PetDefinition assets and the PetCatalog.
    ///
    /// PetDefinitions and materials are created only when missing, so tuned stats and fur
    /// settings survive a rebuild; meshes, textures and prefabs are regenerated.
    /// </summary>
    public static class EdgePalsPetBuilder
    {
        private const string Root = "Assets/EdgePals";
        private const string MeshFolder = Root + "/Art/Models/Pets";
        private const string MaterialFolder = Root + "/Art/Materials/Pets";
        private const string TextureFolder = Root + "/Art/Textures/Generated";
        private const string PrefabFolder = Root + "/Prefabs/Characters/Pets";
        private const string DataFolder = Root + "/Data/Pets";
        public const string CatalogPath = DataFolder + "/PetCatalog.asset";

        private static readonly int[] ShellCounts = { 2, 3, 6, 12 };

        [MenuItem("Tools/EdgePals/Pets/Build Pet Prefabs", priority = 42)]
        public static void BuildPetPrefabsMenu()
        {
            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Build Pet Prefabs",
                "Generates Biscuit, Luna, Clover and Pepper (meshes, fur, faces, prefabs), the pet " +
                "definitions and the catalog, then rebuilds Race01 with them.\n\nExisting pet " +
                "definitions and materials keep their tuned values.",
                "Build",
                "Cancel");

            if (confirmed && BuildAll())
            {
                EdgePalsRaceScene.BuildRaceScene();
            }
        }

        public static bool BuildAll()
        {
            var runnerConfig = AssetDatabase.LoadAssetAtPath<RunnerConfig>(EdgePalsPetContent.RunnerConfigPath);
            var trackConfig = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            if (runnerConfig == null || trackConfig == null || Shader.Find("EdgePals/FluffShell") == null)
            {
                Debug.LogError("[EdgePals] Build the track and pet content first (Build Everything), and make sure " +
                               "the FluffShell shader compiled.");
                return false;
            }

            foreach (string folder in new[] { MeshFolder, MaterialFolder, TextureFolder, PrefabFolder, DataFolder })
            {
                EdgePalsVisualsContent.EnsureFolder(folder);
            }

            Texture2D face = EdgePalsPetTextures.CreateFaceAtlas(TextureFolder + "/T_PetFace.png");
            Texture2D noise = EdgePalsPetTextures.CreateFurNoise(TextureFolder + "/T_FurNoise.png");

            var definitions = new List<PetDefinition>();
            foreach (PetRecipe recipe in EdgePalsPetRecipes.All)
            {
                PetDefinition definition = GetOrCreateDefinition(recipe);
                Material material = GetOrCreateMaterial(recipe, face, noise);
                Mesh[] meshes = BuildMeshes(recipe, out int baseTriangles);

                GameObject player = BuildPrefab(recipe, definition, material, meshes, runnerConfig, trackConfig, PrefabKind.Player);
                GameObject rival = BuildPrefab(recipe, definition, material, meshes, runnerConfig, trackConfig, PrefabKind.Rival);
                GameObject display = BuildPrefab(recipe, definition, material, meshes, runnerConfig, trackConfig, PrefabKind.Display);
                definition.EditorSetPrefabs(player, rival, display);
                definition.EditorSetUnlock(recipe.UnlockRule, recipe.UnlockAmount, "sig." + recipe.Signature + ".desc");
                EditorUtility.SetDirty(definition);
                definitions.Add(definition);

                Debug.Log("[EdgePals] Pet " + recipe.Name + ": " + baseTriangles + " base triangles; with shells " +
                          ShellTriangles(meshes) + ".");
            }

            var catalog = AssetDatabase.LoadAssetAtPath<PetCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PetCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.EditorSet(definitions, definitions[0]);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>Logs each pet mesh's vertex data ranges, to diagnose colour, shell or skinning problems.</summary>
        [MenuItem("Tools/EdgePals/Pets/Log Pet Mesh Stats", priority = 43)]
        public static void LogMeshStats()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { MeshFolder }))
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
                var colors = new List<Color>();
                var uv2 = new List<Vector2>();
                mesh.GetColors(colors);
                mesh.GetUVs(2, uv2);

                Color minColor = new Color(9f, 9f, 9f, 9f);
                Color maxColor = new Color(-9f, -9f, -9f, -9f);
                foreach (Color c in colors)
                {
                    minColor = new Color(Mathf.Min(minColor.r, c.r), Mathf.Min(minColor.g, c.g), Mathf.Min(minColor.b, c.b), Mathf.Min(minColor.a, c.a));
                    maxColor = new Color(Mathf.Max(maxColor.r, c.r), Mathf.Max(maxColor.g, c.g), Mathf.Max(maxColor.b, c.b), Mathf.Max(maxColor.a, c.a));
                }

                Vector2 minUv2 = new Vector2(9f, 9f);
                Vector2 maxUv2 = new Vector2(-9f, -9f);
                foreach (Vector2 u in uv2)
                {
                    minUv2 = Vector2.Min(minUv2, u);
                    maxUv2 = Vector2.Max(maxUv2, u);
                }

                int maxBone = 0;
                foreach (BoneWeight w in mesh.boneWeights)
                {
                    maxBone = Mathf.Max(maxBone, w.boneIndex0);
                }

                Debug.Log("[EdgePals] " + mesh.name + ": " + mesh.vertexCount + " verts, " + colors.Count + " colours " +
                          minColor + ".." + maxColor + ", uv2 " + uv2.Count + " " + minUv2 + ".." + maxUv2 +
                          ", max bone " + maxBone + ", bindposes " + mesh.bindposes.Length + ", bounds " + mesh.bounds +
                          ", attributes: " + string.Join(",", System.Array.ConvertAll(mesh.GetVertexAttributes(), a => a.attribute + ":" + a.format + "x" + a.dimension + "@s" + a.stream)));
            }
        }

        public static PetCatalog LoadCatalog()
        {
            return AssetDatabase.LoadAssetAtPath<PetCatalog>(CatalogPath);
        }

        // -----------------------------------------------------------------
        // Assets
        // -----------------------------------------------------------------

        private static PetDefinition GetOrCreateDefinition(PetRecipe recipe)
        {
            string path = DataFolder + "/Pet_" + recipe.Name + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<PetDefinition>(path);
            if (definition != null)
            {
                return definition;
            }

            definition = ScriptableObject.CreateInstance<PetDefinition>();
            definition.EditorSetup(recipe.Id, recipe.Name, recipe.Species, recipe.Primary, recipe.Secondary, recipe.Accent,
                recipe.Stats, recipe.Signature, recipe.Dance, recipe.Voice);
            AssetDatabase.CreateAsset(definition, path);
            return definition;
        }

        private static Material GetOrCreateMaterial(PetRecipe recipe, Texture2D face, Texture2D noise)
        {
            string path = MaterialFolder + "/M_Pet_" + recipe.Name + ".mat";
            Shader fluff = Shader.Find("EdgePals/FluffShell");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(fluff);
                material.SetFloat("_FurLength", recipe.FurLength);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != fluff)
            {
                // Repair a material another tool switched away from the fur shader.
                material.shader = fluff;
                material.shaderKeywords = new string[0];
                material.SetFloat("_FurLength", recipe.FurLength);
                Debug.LogWarning("[EdgePals] " + path + " was not using EdgePals/FluffShell. Restored.");
            }

            material.SetTexture("_FaceAtlas", face);
            material.SetTexture("_FurNoise", noise);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh[] BuildMeshes(PetRecipe recipe, out int baseTriangles)
        {
            var builder = new EdgePalsChibiMeshBuilder();
            EdgePalsPetRecipes.Build(recipe, builder);
            baseTriangles = builder.TriangleCount;

            // Bones carry no rotation at bind pose, so each bindpose is just the inverse offset.
            Vector3[] positions = EdgePalsPetRecipes.BonePositions(recipe);
            var bindposes = new Matrix4x4[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                bindposes[i] = Matrix4x4.Translate(-positions[i]);
            }

            var meshes = new Mesh[ShellCounts.Length];
            for (int i = 0; i < ShellCounts.Length; i++)
            {
                string meshName = "Mesh_" + recipe.Name + "_S" + ShellCounts[i];
                meshes[i] = EdgePalsVisualsContent.SaveMesh(builder.Build(meshName, ShellCounts[i], bindposes),
                    MeshFolder + "/" + meshName + ".asset");
            }

            return meshes;
        }

        private static string ShellTriangles(Mesh[] meshes)
        {
            var parts = new List<string>();
            for (int i = 0; i < meshes.Length; i++)
            {
                parts.Add(ShellCounts[i] + " shells = " + (meshes[i].triangles.Length / 3));
            }

            return string.Join(", ", parts);
        }

        // -----------------------------------------------------------------
        // Prefabs
        // -----------------------------------------------------------------

        private enum PrefabKind
        {
            Player = 0,
            Rival = 1,

            /// <summary>P10: menus and podium - the look, rig and face, no racing parts.</summary>
            Display = 2
        }

        private static GameObject BuildPrefab(PetRecipe recipe, PetDefinition definition, Material material, Mesh[] meshes,
            RunnerConfig runnerConfig, TrackConfig trackConfig, PrefabKind kind)
        {
            bool isPlayer = kind == PrefabKind.Player;
            string prefabName = "Pet_" + recipe.Name + (kind == PrefabKind.Rival ? "_Rival" : kind == PrefabKind.Display ? "_Display" : string.Empty);
            var root = new GameObject(prefabName);
            try
            {
                Transform[] bones = BuildSkeleton(recipe, root.transform);

                var meshObject = new GameObject("PetMesh");
                meshObject.transform.SetParent(bones[EdgePalsPetRecipes.Body], false);
                var skinned = meshObject.AddComponent<SkinnedMeshRenderer>();
                skinned.sharedMesh = meshes[1];
                skinned.sharedMaterial = material;
                skinned.bones = bones;
                skinned.rootBone = bones[EdgePalsPetRecipes.Body];
                skinned.localBounds = meshes[1].bounds;
                skinned.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                skinned.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                skinned.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                skinned.quality = SkinQuality.Bone1;

                if (kind != PrefabKind.Display)
                {
                    AddGameplay(root, definition, runnerConfig, trackConfig, isPlayer, recipe.Name);
                    EdgePalsPowerUpContent.AddToPet(root);
                }

                // P10: where wardrobe items go.
                EdgePalsPetRecipes.AddAttachPoints(recipe, bones);

                // Ears and tail bounce. The tail follows RunnerAnimationController's wag.
                bool floppy = recipe.FloppyEars;
                bool longEars = recipe.Species == PetSpecies.Bunny;
                AddSpring(bones[EdgePalsPetRecipes.EarL], EdgePalsPetRecipes.EarTip(recipe, -1f), floppy ? 60f : longEars ? 80f : 140f,
                    floppy ? 5f : 7f, floppy ? 9f : 2f, floppy ? 55f : 35f, false);
                AddSpring(bones[EdgePalsPetRecipes.EarR], EdgePalsPetRecipes.EarTip(recipe, 1f), floppy ? 60f : longEars ? 80f : 140f,
                    floppy ? 5f : 7f, floppy ? 9f : 2f, floppy ? 55f : 35f, false);
                AddSpring(bones[EdgePalsPetRecipes.Tail], EdgePalsPetRecipes.TailTip(recipe), 90f, 6f, 1.5f, 40f, true);

                var animation = root.GetComponent<RunnerAnimationController>();
                if (animation != null)
                {
                    EdgePalsRaceField.ApplyProperties(animation,
                        ("body", (object)bones[EdgePalsPetRecipes.Body]),
                        ("tail", bones[EdgePalsPetRecipes.Tail]));
                }

                root.AddComponent<PetFur>().Configure(skinned, meshes, ShellCounts);
                root.AddComponent<PetFace>();
                root.AddComponent<PetRigAnimator>().Configure(
                    bones[EdgePalsPetRecipes.Body], bones[EdgePalsPetRecipes.Head],
                    bones[EdgePalsPetRecipes.LegFL], bones[EdgePalsPetRecipes.LegFR],
                    bones[EdgePalsPetRecipes.LegBL], bones[EdgePalsPetRecipes.LegBR], recipe.Dance);
                root.AddComponent<EdgePals.Cosmetics.PetCosmetics>().EditorSetup(
                    AssetDatabase.LoadAssetAtPath<EdgePals.Cosmetics.CosmeticCatalog>(EdgePals.EditorTools.UI.EdgePalsCosmeticsContent.CatalogPath));

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/" + prefabName + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Transform[] BuildSkeleton(PetRecipe recipe, Transform root)
        {
            Vector3[] positions = EdgePalsPetRecipes.BonePositions(recipe);
            var bones = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                bones[i] = new GameObject(EdgePalsPetRecipes.BoneNames[i]).transform;
            }

            bones[EdgePalsPetRecipes.Body].SetParent(root, false);
            for (int i = 1; i < bones.Length; i++)
            {
                bool onHead = i == EdgePalsPetRecipes.EarL || i == EdgePalsPetRecipes.EarR;
                int parent = onHead ? EdgePalsPetRecipes.Head : EdgePalsPetRecipes.Body;
                bones[i].SetParent(bones[parent], false);
                bones[i].localPosition = positions[i] - positions[parent];
            }

            return bones;
        }

        /// <summary>The same gameplay components as the Module 2 placeholder pet, plus the pet's identity.</summary>
        private static void AddGameplay(GameObject root, PetDefinition definition, RunnerConfig runnerConfig,
            TrackConfig trackConfig, bool isPlayer, string petName)
        {
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.60f, 0f);
            capsule.radius = 0.36f;
            capsule.height = 1.20f;

            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;

            root.AddComponent<LaneMovementController>();
            root.AddComponent<JumpController>();
            SlideController slide = root.AddComponent<SlideController>();
            RunnerController runner = root.AddComponent<RunnerController>();
            root.AddComponent<RunnerAnimationController>();

            EdgePalsRaceField.ApplyProperties(slide, ("bodyCollider", (object)capsule));
            EdgePalsRaceField.ApplyProperties(runner,
                ("runnerConfig", (object)runnerConfig),
                ("trackConfig", trackConfig),
                ("petDefinition", definition));
            runner.SetIdentity(isPlayer ? "You" : petName, isPlayer);

            if (isPlayer)
            {
                root.AddComponent<MobileSwipeInput>();
                root.AddComponent<KeyboardRunnerInput>();
            }
            else
            {
                // The difficulty profile is chosen per race slot by the scene builder.
                root.AddComponent<AiRunnerInput>();
                root.AddComponent<RaceParticipant>().SetPetId(definition.PetId);
            }
        }

        private static void AddSpring(Transform bone, Vector3 tip, float stiffness, float damping, float droop, float limit, bool followAnimation)
        {
            bone.gameObject.AddComponent<SpringBone>().Configure(tip, stiffness, damping, droop, limit, followAnimation);
        }
    }
}
