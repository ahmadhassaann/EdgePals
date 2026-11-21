using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Visuals
{
    /// <summary>
    /// Tools > EdgePals > Visuals > Build Meadow Dressing.
    ///
    /// Turns the grey-box meadow into the "Sunny Toybox" look without downloading anything:
    /// generates rounded meshes, the world palette and the toon materials; switches every
    /// placeholder material to the EdgePals toon shader; dresses each track segment; reshapes
    /// obstacles and collectibles; and merges each pet into two vertex-coloured draws.
    ///
    /// Visual only - no collider is touched, so the track validator's guarantees are unchanged.
    /// Safe to run repeatedly: generated meshes are overwritten in place (same GUIDs), and
    /// materials and the palette are only created when missing, so hand-tuned values survive.
    /// </summary>
    public static class EdgePalsVisualsContent
    {
        private const string Root = "Assets/EdgePals";
        public const string ShaderFolder = Root + "/Art/Shaders";
        public const string GeneratedModels = Root + "/Art/Models/Generated";
        public const string ToonMaterials = Root + "/Art/Materials/Toon";
        public const string GeneratedTextures = Root + "/Art/Textures/Generated";
        public const string WorldsFolder = Root + "/Data/Worlds";
        public const string MeadowPalettePath = WorldsFolder + "/Palette_Meadow.asset";
        public const string MeadowPropSetPath = WorldsFolder + "/PropSet_Meadow.asset";

        private const string LegacyMaterials = Root + "/Art/Materials";
        private const string EnvironmentPrefabs = Root + "/Prefabs/Environment";
        private const string GameplayPrefabs = Root + "/Prefabs/Gameplay";

        public const float BackdropPeriod = 120f;
        public const float SkyDomeRadius = 120f;

        // Material names used by the scene setup.
        public const string VertexColorMaterial = "M_Toon_VertexColor";
        public const string GroundMaterial = "M_Toon_Ground";
        public const string FoliageMaterial = "M_Toon_Foliage";
        public const string PetMaterial = "M_Toon_Pet";
        public const string HillsMaterial = "M_Toon_Hills";
        public const string CloudMaterial = "M_Toon_Cloud";
        public const string SkyMaterial = "M_Sky_Meadow";
        public const string BlobMaterial = "M_BlobShadow";
        public const string DustMaterial = "M_Particle_Dust";
        public const string CoinMaterial = "M_Toon_PawCoin";
        public const string StarMaterial = "M_Glow_Star";

        [MenuItem("Tools/EdgePals/Visuals/Build Meadow Dressing", priority = 50)]
        public static void BuildMeadowDressingMenu()
        {
            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Build Meadow Dressing",
                "Restyles the Sunny Meadow: toon materials, rounded meshes, roadside trees and " +
                "flowers, new obstacle, coin, star and pet looks, then rebuilds Race01.\n\n" +
                "Placeholder materials are switched to the EdgePals toon shader (colours kept). " +
                "Colliders are not touched.",
                "Build",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            if (BuildMeadowDressing())
            {
                EdgePalsRaceScene.BuildRaceScene();
            }
        }

        /// <summary>Generates and applies everything. Returns false if the shaders are missing.</summary>
        public static bool BuildMeadowDressing()
        {
            if (Shader.Find("EdgePals/Toon") == null)
            {
                Debug.LogError("[EdgePals] Shader 'EdgePals/Toon' not found in " + ShaderFolder + ". Nothing was changed.");
                return false;
            }

            EnsureFolder(GeneratedModels + "/Segments");
            EnsureFolder(GeneratedModels + "/Pets");
            EnsureFolder(ToonMaterials);
            EnsureFolder(GeneratedTextures);
            EnsureFolder(WorldsFolder);

            GetOrCreatePalette();
            CreateMaterials();
            int converted = ConvertLegacyMaterials();

            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            int lanes = config != null ? config.LaneCount : 3;
            float laneWidth = config != null ? config.LaneWidth : 2.5f;

            int segments = RestyleSegments(lanes, laneWidth);
            RestyleObstacles();
            RestyleCollectibles();
            int pets = EdgePalsPetMerge.MergeAllPets(GetMaterial(PetMaterial), GeneratedModels + "/Pets");

            SaveMesh(EdgePalsMeadowMeshes.Hills(BackdropPeriod, -40f, 320f), GeneratedModels + "/Meadow_Hills.asset");
            SaveMesh(EdgePalsMeadowMeshes.Clouds(73, BackdropPeriod), GeneratedModels + "/Meadow_Clouds.asset");
            SaveMesh(EdgePalsMeadowMeshes.SkyDome(SkyDomeRadius), GeneratedModels + "/Sky_Dome.asset");
            SaveMesh(EdgePalsMeadowMeshes.BlobQuad(), GeneratedModels + "/Blob_Quad.asset");

            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Meadow dressing built: " + converted + " materials switched to toon, " +
                      segments + " segments dressed, obstacles and collectibles reshaped, " + pets + " pets merged.");
            return true;
        }

        // -----------------------------------------------------------------
        // Palette, textures, materials
        // -----------------------------------------------------------------

        public static WorldPalette GetOrCreatePalette()
        {
            var palette = AssetDatabase.LoadAssetAtPath<WorldPalette>(MeadowPalettePath);
            if (palette == null)
            {
                // The class defaults are the Sunny Toybox meadow.
                palette = ScriptableObject.CreateInstance<WorldPalette>();
                AssetDatabase.CreateAsset(palette, MeadowPalettePath);
            }

            return palette;
        }

        private static void CreateMaterials()
        {
            Texture2D pawTexture = GetOrCreatePawTexture();

            GetOrCreateMaterial(VertexColorMaterial, "EdgePals/Toon", m => m.SetFloat("_UseVertexColor", 1f));
            GetOrCreateMaterial(GroundMaterial, "EdgePals/Toon", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetFloat("_RimStrength", 0.05f);
                m.SetColor("_ShadowTint", new Color(0.86f, 0.86f, 0.95f));
            });
            GetOrCreateMaterial(FoliageMaterial, "EdgePals/ToonFoliage", m => m.SetFloat("_UseVertexColor", 1f));
            GetOrCreateMaterial(PetMaterial, "EdgePals/Toon", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetFloat("_RimStrength", 0.45f);
                m.SetFloat("_RimPower", 2.5f);
                m.SetFloat("_RampSoftness", 0.12f);
            });
            GetOrCreateMaterial(HillsMaterial, "EdgePals/Toon", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetFloat("_RimStrength", 0f);
                m.SetFloat("_RampSoftness", 0.4f);
            });
            GetOrCreateMaterial(CloudMaterial, "EdgePals/Toon", m =>
            {
                m.SetColor("_ShadowTint", new Color(0.86f, 0.90f, 1.0f));
                m.SetFloat("_LitBoost", 1.1f);
                m.SetFloat("_RimStrength", 0.4f);
                m.SetFloat("_RampSoftness", 0.35f);
            });
            GetOrCreateMaterial(SkyMaterial, "EdgePals/SkyGradient", null);
            GetOrCreateMaterial(BlobMaterial, "EdgePals/BlobShadow", null);
            GetOrCreateMaterial(DustMaterial, "EdgePals/Particle", m => m.SetColor("_BaseColor", new Color(1f, 0.97f, 0.9f, 0.85f)));
            GetOrCreateMaterial(CoinMaterial, "EdgePals/Toon", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 0.82f, 0.25f));
                m.SetTexture("_BaseMap", pawTexture);
                m.SetFloat("_RimStrength", 0.55f);
                m.SetFloat("_RimPower", 2f);
            });
            GetOrCreateMaterial(StarMaterial, "EdgePals/ToonGlow", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 0.86f, 0.3f));
                m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.2f));
                m.SetFloat("_EmissionStrength", 0.55f);
            });
        }

        public static Material GetMaterial(string materialName)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(ToonMaterials + "/" + materialName + ".mat");
        }

        private static Material GetOrCreateMaterial(string materialName, string shaderName, System.Action<Material> initialise)
        {
            string path = ToonMaterials + "/" + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            material = new Material(Shader.Find(shaderName));
            initialise?.Invoke(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// Every Module 2-4 placeholder material uses URP Lit with _BaseColor. Swapping the shader
        /// keeps the colour, so pets, rails and markers all turn toon at once.
        /// </summary>
        private static int ConvertLegacyMaterials()
        {
            Shader toon = Shader.Find("EdgePals/Toon");
            int converted = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { LegacyMaterials }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(ToonMaterials))
                {
                    continue;
                }

                // Only placeholder materials still on a non-EdgePals shader (URP Lit). Never touch
                // an EdgePals material - e.g. the pets' FluffShell materials in Art/Materials/Pets.
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || material.shader == null || material.shader.name.StartsWith("EdgePals/"))
                {
                    continue;
                }

                Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                material.shader = toon;
                material.shaderKeywords = new string[0];
                material.SetColor("_BaseColor", color);
                material.SetFloat("_UseVertexColor", 0f);
                EditorUtility.SetDirty(material);
                converted++;
            }

            return converted;
        }

        /// <summary>A 128px paw print with a ring, drawn in code. The coin material multiplies its gold by it.</summary>
        private static Texture2D GetOrCreatePawTexture()
        {
            string path = GeneratedTextures + "/T_PawCoin.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
            {
                return existing;
            }

            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var ink = new Color(0.82f, 0.56f, 0.20f);
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float coverage = 0f;

                    float ring = Mathf.Abs(Vector2.Distance(p, new Vector2(0.5f, 0.5f)) - 0.43f);
                    coverage = Mathf.Max(coverage, Edge(0.025f - ring));

                    // Main pad (an ellipse) and four toes.
                    Vector2 pad = (p - new Vector2(0.5f, 0.41f)) / new Vector2(0.15f, 0.12f);
                    coverage = Mathf.Max(coverage, Edge((1f - pad.magnitude) * 0.12f));
                    coverage = Mathf.Max(coverage, Toe(p, new Vector2(0.34f, 0.57f)));
                    coverage = Mathf.Max(coverage, Toe(p, new Vector2(0.44f, 0.65f)));
                    coverage = Mathf.Max(coverage, Toe(p, new Vector2(0.56f, 0.65f)));
                    coverage = Mathf.Max(coverage, Toe(p, new Vector2(0.66f, 0.57f)));

                    pixels[y * size + x] = Color.Lerp(Color.white, ink, coverage);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 128;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Toe(Vector2 p, Vector2 centre)
        {
            return Edge(0.055f - Vector2.Distance(p, centre));
        }

        /// <summary>Anti-aliased coverage from a signed distance (positive inside).</summary>
        private static float Edge(float signedDistance)
        {
            return Mathf.Clamp01(signedDistance / 0.008f + 0.5f);
        }

        // -----------------------------------------------------------------
        // Prefabs
        // -----------------------------------------------------------------

        private static int RestyleSegments(int lanes, float laneWidth)
        {
            Mesh ground = SaveMesh(EdgePalsMeadowMeshes.Ground(lanes, laneWidth, 0.75f), GeneratedModels + "/Meadow_Ground.asset");
            Mesh fence = SaveMesh(EdgePalsMeadowMeshes.Fence(), GeneratedModels + "/Meadow_Fence.asset");
            Material groundMaterial = GetMaterial(GroundMaterial);
            Material solidMaterial = GetMaterial(VertexColorMaterial);
            Material foliageMaterial = GetMaterial(FoliageMaterial);
            var props = AssetDatabase.LoadAssetAtPath<PropSet>(MeadowPropSetPath);
            int count = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { EnvironmentPrefabs }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (root.GetComponent<TrackSegmentAuthoring>() == null)
                    {
                        continue;
                    }

                    Transform groundObject = root.transform.Find("Ground");
                    if (groundObject != null)
                    {
                        groundObject.localPosition = Vector3.zero;
                        groundObject.localScale = Vector3.one;
                        SetVisual(groundObject.gameObject, ground, groundMaterial, true);
                    }

                    float railX = lanes * laneWidth * 0.5f + 0.75f;
                    foreach (string railName in new[] { "RailLeft", "RailRight" })
                    {
                        Transform rail = root.transform.Find(railName);
                        if (rail == null)
                        {
                            continue;
                        }

                        float side = rail.localPosition.x < 0f ? -1f : 1f;
                        railX = Mathf.Abs(rail.localPosition.x);
                        rail.localPosition = new Vector3(side * railX, 0f, 0f);
                        rail.localScale = Vector3.one;
                        SetVisual(rail.gameObject, fence, solidMaterial, true);
                    }

                    Transform oldDressing = root.transform.Find("Dressing");
                    if (oldDressing != null)
                    {
                        Object.DestroyImmediate(oldDressing.gameObject);
                    }

                    string segmentName = System.IO.Path.GetFileNameWithoutExtension(path);
                    EdgePalsMeadowMeshes.SegmentDressing(StableHash(segmentName), railX, props,
                        out Mesh solid, out Mesh foliage, segmentName);
                    solid = SaveMesh(solid, GeneratedModels + "/Segments/" + segmentName + "_Solid.asset");
                    foliage = SaveMesh(foliage, GeneratedModels + "/Segments/" + segmentName + "_Foliage.asset");

                    var dressing = new GameObject("Dressing");
                    dressing.transform.SetParent(root.transform, false);
                    var solidObject = new GameObject("Solid");
                    solidObject.transform.SetParent(dressing.transform, false);
                    SetVisual(solidObject, solid, solidMaterial, true);
                    var foliageObject = new GameObject("Foliage");
                    foliageObject.transform.SetParent(dressing.transform, false);
                    SetVisual(foliageObject, foliage, foliageMaterial, true);

                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    count++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return count;
        }

        private static void RestyleObstacles()
        {
            Material material = GetMaterial(VertexColorMaterial);
            ReplaceObstacleVisual("SmallBarrier", EdgePalsMeadowMeshes.ToyFence(), Vector3.zero, material);
            ReplaceObstacleVisual("LowTunnel", EdgePalsMeadowMeshes.FlowerArch(), Vector3.zero, material);
            ReplaceObstacleVisual("Crate", EdgePalsMeadowMeshes.Crate(), Vector3.zero, material);
            ReplaceObstacleVisual("BouncyToy", EdgePalsMeadowMeshes.BeachBall(0.65f), new Vector3(0f, 0.65f, 0f), material);
        }

        /// <summary>Replaces an obstacle's primitive children with one merged mesh. The trigger collider on the root is kept.</summary>
        private static void ReplaceObstacleVisual(string id, Mesh mesh, Vector3 position, Material material)
        {
            string path = GameplayPrefabs + "/Obstacle_" + id + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning("[EdgePals] Obstacle prefab missing, skipped: " + path);
                return;
            }

            mesh = SaveMesh(mesh, GeneratedModels + "/Obstacle_" + id + ".asset");
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                }

                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = position;
                SetVisual(visual, mesh, material, false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void RestyleCollectibles()
        {
            ReplaceCollectibleVisual("PawCoin", "Coin",
                SaveMesh(EdgePalsMeadowMeshes.Coin(0.3f, 0.1f, 0.03f), GeneratedModels + "/Collectible_Coin.asset"),
                GetMaterial(CoinMaterial));
            ReplaceCollectibleVisual("Star", "Star",
                SaveMesh(EdgePalsMeadowMeshes.Star(0.45f, 0.21f, 0.16f), GeneratedModels + "/Collectible_Star.asset"),
                GetMaterial(StarMaterial));
        }

        /// <summary>Swaps the mesh on the collectible's existing visual child, which the Collectible spins.</summary>
        private static void ReplaceCollectibleVisual(string id, string childName, Mesh mesh, Material material)
        {
            string path = GameplayPrefabs + "/Collectible_" + id + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning("[EdgePals] Collectible prefab missing, skipped: " + path);
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform visual = root.transform.Find(childName);
                if (visual == null)
                {
                    Debug.LogWarning("[EdgePals] Collectible " + id + " has no child '" + childName + "'. Skipped.");
                    return;
                }

                visual.localScale = Vector3.one;
                visual.localRotation = Quaternion.identity;
                SetVisual(visual.gameObject, mesh, material, false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        /// <summary>Gives an object a mesh and material with mobile-friendly renderer settings.</summary>
        public static void SetVisual(GameObject target, Mesh mesh, Material material, bool receiveShadows)
        {
            var filter = target.GetComponent<MeshFilter>();
            if (filter == null)
            {
                filter = target.AddComponent<MeshFilter>();
            }

            filter.sharedMesh = mesh;

            var renderer = target.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                renderer = target.AddComponent<MeshRenderer>();
            }

            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = receiveShadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        /// <summary>Writes a generated mesh, reusing the existing asset (and its GUID) when there is one.</summary>
        public static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            EditorUtility.CopySerialized(mesh, existing);
            existing.name = System.IO.Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        /// <summary>Per-segment scenery seed. Same function the runtime PropScatterer uses.</summary>
        public static int StableHash(string text)
        {
            return EdgePals.Utilities.SeedUtility.StableHash(text);
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        /// <summary>Generated meshes for the scene setup.</summary>
        public static Mesh LoadGeneratedMesh(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedModels + "/" + fileName);
        }

        internal static List<GameObject> LoadPetPrefabs()
        {
            var result = new List<GameObject>(4);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(EdgePalsPetContent.PetPrefabPath);
            if (player != null)
            {
                result.Add(player);
            }

            foreach (string path in EdgePalsRaceField.RivalPrefabPaths)
            {
                var rival = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (rival != null)
                {
                    result.Add(rival);
                }
            }

            return result;
        }
    }
}
