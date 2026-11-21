using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.EditorTools.ThirdParty;
using EdgePals.EditorTools.Visuals;
using EdgePals.Gameplay;
using EdgePals.Visuals;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Worlds
{
    /// <summary>
    /// Tools > EdgePals > Worlds > Build World Content (P06).
    ///
    /// Generates the world system's data and the Splashy River world: the river palette, prop
    /// set and segment library (river copies of every meadow segment), obstacle skins, the two
    /// gateways, backdrops, weather, the waterfall curtain, the Meadow and River WorldThemes,
    /// and Track02 Sunny Splash (Meadow -> River -> Meadow). Runs after the meadow dressing.
    ///
    /// Palettes, prop sets and themes are refreshed in place (same GUIDs); hand-tuned palette
    /// colours survive because the palette is only written when it is first created.
    /// </summary>
    public static class EdgePalsWorldContent
    {
        private const string Root = "Assets/EdgePals";
        public const string WorldsFolder = Root + "/Data/Worlds";
        public const string MeadowWorldPath = WorldsFolder + "/World_Meadow.asset";
        public const string RiverWorldPath = WorldsFolder + "/World_River.asset";
        public const string RiverPalettePath = WorldsFolder + "/Palette_River.asset";
        public const string RiverPropSetPath = WorldsFolder + "/PropSet_River.asset";
        public const string RiverLibraryPath = WorldsFolder + "/TrackSegmentLibrary_River.asset";
        public const string ToRiverGatewayPath = WorldsFolder + "/Gateway_ToRiver.asset";
        public const string ToMeadowGatewayPath = WorldsFolder + "/Gateway_ToMeadow.asset";
        public const string Track02Path = Root + "/Data/Tracks/Track02_SunnySplash.asset";
        private const string CoinDefinitionPath = Root + "/Data/Tracks/Collectible_PawCoin.asset";

        [MenuItem("Tools/EdgePals/Worlds/Build World Content", priority = 55)]
        public static void BuildMenu()
        {
            if (BuildAll())
            {
                EdgePalsRaceScene.BuildRaceScene();
            }
        }

        public static bool BuildAll()
        {
            foreach (string shader in new[] { "EdgePals/ToonWater", "EdgePals/Ribbon", "EdgePals/Particle", "EdgePals/Toon", "EdgePals/ToonFoliage" })
            {
                if (Shader.Find(shader) == null)
                {
                    Debug.LogError("[EdgePals] Shader '" + shader + "' not found. World content not built.");
                    return false;
                }
            }

            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            var meadowLibrary = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(EdgePalsTrackContent.SegmentLibraryPath);
            var meadowProps = AssetDatabase.LoadAssetAtPath<PropSet>(EdgePalsVisualsContent.MeadowPropSetPath);
            WorldPalette meadowPalette = EdgePalsVisualsContent.GetOrCreatePalette();
            var coin = AssetDatabase.LoadAssetAtPath<CollectibleDefinition>(CoinDefinitionPath);
            if (config == null || meadowLibrary == null || meadowProps == null || EdgePalsVisualsContent.LoadGeneratedMesh("Meadow_Ground.asset") == null)
            {
                Debug.LogError("[EdgePals] Build the track content and the meadow dressing first (Build Everything).");
                return false;
            }

            foreach (string folder in new[]
                     {
                         WorldsFolder, EdgePalsWorldPrefabs.RiverSegmentFolder, EdgePalsWorldPrefabs.WorldPrefabFolder,
                         EdgePalsWorldPrefabs.MeshFolder + "/River", EdgePalsWorldPrefabs.MaterialFolder
                     })
            {
                EdgePalsVisualsContent.EnsureFolder(folder);
            }

            Materials m = CreateMaterials();
            WorldPalette riverPalette = GetOrCreateRiverPalette();
            PropSet riverProps = BuildRiverPropSet(meadowProps);

            // Themes first (prefabs point back at them), then the prefabs, then the themes' references.
            WorldTheme meadow = GetOrCreate<WorldTheme>(MeadowWorldPath);
            WorldTheme river = GetOrCreate<WorldTheme>(RiverWorldPath);

            var riverLibrary = GetOrCreate<TrackSegmentLibrary>(RiverLibraryPath);
            riverLibrary.SetSegments(EdgePalsWorldPrefabs.BuildRiverSegments(meadowLibrary, config, riverProps, m.RiverWater));
            EditorUtility.SetDirty(riverLibrary);

            List<ObstacleSkin> riverSkins = EdgePalsWorldPrefabs.BuildRiverObstacleSkins();
            GameObject bridge = EdgePalsWorldPrefabs.BuildBridgeGateway(config, coin, m.RiverWater);
            GameObject flowerGate = EdgePalsWorldPrefabs.BuildMeadowGateway(config, coin);

            var toRiver = GetOrCreate<GatewayDefinition>(ToRiverGatewayPath);
            toRiver.EditorSetup("bridge_to_river", bridge, null, river);
            EditorUtility.SetDirty(toRiver);
            var toMeadow = GetOrCreate<GatewayDefinition>(ToMeadowGatewayPath);
            toMeadow.EditorSetup("flowergate_to_meadow", flowerGate, null, meadow);
            EditorUtility.SetDirty(toMeadow);

            GameObject meadowBackdrop = EdgePalsWorldPrefabs.BuildMeadowBackdrop(meadow);
            GameObject riverBackdrop = EdgePalsWorldPrefabs.BuildRiverBackdrop(river, m.Fall, m.Foam);
            GameObject petals = EdgePalsWorldPrefabs.BuildWeather("Weather_Meadow", meadow, m.Petal, 30, 6f, new Vector2(0.1f, 0.18f),
                new Color(1f, 0.78f, 0.86f, 1f), new Color(1f, 1f, 1f, 1f), 0.02f);
            GameObject spray = EdgePalsWorldPrefabs.BuildWeather("Weather_River", river, m.Spray, 30, 8f, new Vector2(0.05f, 0.12f),
                new Color(0.85f, 0.97f, 1f, 0.9f), new Color(0.65f, 0.9f, 1f, 0.8f), -0.02f);
            GameObject curtain = EdgePalsWorldPrefabs.BuildCurtain(m.Curtain, m.Mist);

            meadow.EditorSetup("meadow", "Sunny Meadow", meadowPalette, meadowProps, meadowLibrary, new List<ObstacleSkin>(),
                meadowBackdrop, petals, null, new List<GatewayDefinition> { toMeadow }, "music_meadow", "amb_meadow_birds");
            river.EditorSetup("river", "Splashy River", riverPalette, riverProps, riverLibrary, riverSkins,
                riverBackdrop, spray, curtain, new List<GatewayDefinition> { toRiver }, "music_river", "amb_river_water");
            EditorUtility.SetDirty(meadow);
            EditorUtility.SetDirty(river);

            TrackDefinition track = BuildTrack02(meadow, river);
            AssetDatabase.SaveAssets();

            TrackPlan plan = TrackPlan.Build(track, meadowLibrary);
            Debug.Log("[EdgePals] P06 world content built: Splashy River with " + riverLibrary.Segments.Count + " segments, " +
                      riverSkins.Count + " obstacle skins, 2 gateways. " + DescribeTrack(track, plan, config));

            // P07: Frosty Peaks, Golden Desert, Glow Volcano, the world catalog and every cup track.
            var context = WorldBuildContext.Create(config, meadowLibrary, coin);
            WorldTheme snow = EdgePalsSnowWorld.Build(context, GetOrCreate<WorldTheme>(SnowWorldPath));
            WorldTheme desert = EdgePalsDesertWorld.Build(context, GetOrCreate<WorldTheme>(DesertWorldPath));
            WorldTheme volcano = EdgePalsVolcanoWorld.Build(context, GetOrCreate<WorldTheme>(VolcanoWorldPath));

            var worlds = GetOrCreate<WorldCatalog>(WorldCatalogPath);
            worlds.EditorSet(new List<WorldTheme> { meadow, river, snow, desert, volcano });
            EditorUtility.SetDirty(worlds);

            var track01 = AssetDatabase.LoadAssetAtPath<TrackDefinition>(EdgePalsTrackContent.TrackDefinitionPath);
            List<TrackDefinition> tracks = EdgePalsWorldTracks.BuildAll(meadow, river, snow, desert, volcano, track01, track);
            AssetDatabase.SaveAssets();

            var issues = new List<ValidationIssue>();
            int failing = EdgePalsWorldTracks.ValidateAndLog(tracks, config, meadowLibrary, issues);
            if (failing > 0)
            {
                foreach (ValidationIssue issue in issues)
                {
                    if (issue.Severity == ValidationSeverity.Error)
                    {
                        Debug.LogError("[EdgePals] " + issue);
                    }
                }
            }

            Debug.Log("[EdgePals] P07 world content built: 5 worlds, " + tracks.Count + " tracks, " + failing + " failing validation.");
            return failing == 0;
        }

        public const string SnowWorldPath = WorldsFolder + "/World_Snow.asset";
        public const string DesertWorldPath = WorldsFolder + "/World_Desert.asset";
        public const string VolcanoWorldPath = WorldsFolder + "/World_Volcano.asset";
        public const string WorldCatalogPath = WorldsFolder + "/WorldCatalog.asset";

        /// <summary>Plan summary and the duration estimate along the TrackConfig speed curve.</summary>
        public static string DescribeTrack(TrackDefinition track, TrackPlan plan, TrackConfig config)
        {
            float seconds = EstimateSeconds(plan.FinishDistance, config);
            return "'" + track.DisplayName + "': " + plan.Segments.Count + " segments, " + plan.WorldTransitions.Count +
                   " gateways, finish at " + plan.FinishDistance.ToString("0") + "m, about " + seconds.ToString("0") +
                   "s at the validated speed curve.";
        }

        /// <summary>Race time along the TrackConfig speed curve (capped at the validated top speed), plus the launch.</summary>
        public static float EstimateSeconds(float finishDistance, TrackConfig config)
        {
            double time = 0.2;
            for (float d = 0f; d < finishDistance; d += 1f)
            {
                double speed = Mathf.Min(config.GetSpeedAtProgress(d / finishDistance), config.MaxForwardSpeed);
                time += 1.0 / Mathf.Max(0.1f, (float)speed);
            }

            return (float)time;
        }

        // -----------------------------------------------------------------
        // Track
        // -----------------------------------------------------------------

        private static TrackDefinition BuildTrack02(WorldTheme meadow, WorldTheme river)
        {
            var track = GetOrCreate<TrackDefinition>(Track02Path);
            var legs = new List<WorldLeg>
            {
                new WorldLeg
                {
                    world = meadow,
                    phases = new List<RacePhase>
                    {
                        Phase("Warm-up", SegmentDifficulty.VeryEasy, 3, true),
                        Phase("Meadow Run", SegmentDifficulty.Easy, 7, true)
                    }
                },
                new WorldLeg
                {
                    world = river,
                    phases = new List<RacePhase>
                    {
                        Phase("River Welcome", SegmentDifficulty.Easy, 2, true),
                        Phase("Splashy River", SegmentDifficulty.Moderate, 10, true)
                    }
                },
                new WorldLeg
                {
                    world = meadow,
                    phases = new List<RacePhase>
                    {
                        Phase("Home Stretch", SegmentDifficulty.Exciting, 7, true)
                    }
                }
            };

            track.SetLegs("track02_sunny_splash", "Sunny Splash", 20261007, legs);
            EditorUtility.SetDirty(track);
            return track;
        }

        private static RacePhase Phase(string name, SegmentDifficulty difficulty, int segments, bool checkpoint)
        {
            return new RacePhase { phaseName = name, difficulty = difficulty, segmentCount = segments, checkpointAtStart = checkpoint };
        }

        // -----------------------------------------------------------------
        // Palette, materials, props
        // -----------------------------------------------------------------

        private sealed class Materials
        {
            public Material RiverWater;
            public Material Fall;
            public Material Curtain;
            public Material Petal;
            public Material Spray;
            public Material Foam;
            public Material Mist;
        }

        private static Materials CreateMaterials()
        {
            return new Materials
            {
                RiverWater = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Water_River", "EdgePals/ToonWater", mat =>
                {
                    mat.SetColor("_ShallowColor", new Color(0.55f, 0.90f, 0.92f));
                    mat.SetColor("_DeepColor", new Color(0.30f, 0.70f, 0.86f));
                    mat.SetVector("_FlowDirection", new Vector4(0f, -1f, 0f, 0f));
                    mat.SetFloat("_FlowSpeed", 0.6f);
                    mat.SetFloat("_WaveScale", 0.35f);
                }),
                Fall = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Water_Fall", "EdgePals/ToonWater", mat =>
                {
                    mat.SetColor("_ShallowColor", new Color(0.80f, 0.96f, 1.00f));
                    mat.SetColor("_DeepColor", new Color(0.45f, 0.80f, 0.92f));
                    mat.SetFloat("_UseMeshUV", 1f);
                    mat.SetVector("_FlowDirection", new Vector4(0f, -1f, 0f, 0f));
                    mat.SetFloat("_FlowSpeed", 1.8f);
                    mat.SetFloat("_WaveScale", 0.6f);
                    mat.SetFloat("_HighlightStrength", 0.8f);
                }),
                Curtain = CurtainMaterial(),
                Petal = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Particle_Petal", "EdgePals/Particle", mat =>
                {
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_Softness", 0.35f);
                }),
                Spray = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Particle_Spray", "EdgePals/Particle", mat =>
                {
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_Softness", 0.6f);
                }),
                Foam = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Particle_Foam", "EdgePals/Particle", mat =>
                {
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_Softness", 0.8f);
                }),
                Mist = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Particle_Mist", "EdgePals/Particle", mat =>
                {
                    mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.7f));
                    mat.SetFloat("_Softness", 1f);
                })
            };
        }

        /// <summary>The curtain's streaks are tuned together with its mesh, so its settings are always re-applied.</summary>
        private static Material CurtainMaterial()
        {
            Material mat = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Ribbon_Curtain", "EdgePals/Ribbon", null);
            mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.85f));
            mat.SetFloat("_TailFade", 0f);
            mat.SetFloat("_DashCount", 2f);
            mat.SetFloat("_ScrollSpeed", 1.1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Aqua sky, soft teal fog, sunshine highlights. Created once; hand tuning survives rebuilds.</summary>
        private static WorldPalette GetOrCreateRiverPalette()
        {
            var palette = AssetDatabase.LoadAssetAtPath<WorldPalette>(RiverPalettePath);
            if (palette != null)
            {
                return palette;
            }

            palette = ScriptableObject.CreateInstance<WorldPalette>();
            palette.EditorSetup(
                new Color(0.36f, 0.74f, 0.94f), new Color(0.78f, 0.96f, 0.96f), new Color(0.52f, 0.82f, 0.76f),
                new Color(0.72f, 0.92f, 0.92f), 40f, 130f, 0.95f,
                new Color(1.00f, 0.96f, 0.84f), 1.08f, 52f, -20f,
                new Color(0.80f, 0.92f, 0.98f), new Color(0.60f, 0.84f, 0.80f), new Color(0.90f, 1.00f, 1.00f),
                new[]
                {
                    new Color(0.45f, 0.82f, 0.90f), new Color(0.60f, 0.93f, 0.78f), new Color(1.00f, 0.84f, 0.25f),
                    new Color(1.00f, 0.52f, 0.45f)
                },
                0.0016f);
            AssetDatabase.CreateAsset(palette, RiverPalettePath);
            return palette;
        }

        /// <summary>
        /// River scenery. Left bank: the meadow's trees, bushes and flowers. Right: reeds on the
        /// shore, lily pads, ducks, frogs on pads, rocks and a canoe in the water, and a jetty.
        /// </summary>
        private static PropSet BuildRiverPropSet(PropSet meadowProps)
        {
            var set = GetOrCreate<PropSet>(RiverPropSetPath);
            var entries = new List<PropEntry>();

            foreach (PropEntry entry in meadowProps.Entries)
            {
                if (entry == null || entry.prefab == null)
                {
                    continue;
                }

                entries.Add(Copy(entry, PropSide.Left, entry.weight));
            }

            string props = EdgePalsAssetImporter.PropPrefabFolder;
            Material foliage = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.FoliageMaterial);
            Material solid = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial);
            GameObject duck = GeneratedProp("P_Gen_Duck", EdgePalsRiverMeshes.Duck(), foliage);
            GameObject frog = GeneratedProp("P_Gen_Frog", EdgePalsRiverMeshes.Frog(), foliage);
            GameObject reeds = GeneratedProp("P_Gen_Reeds", EdgePalsRiverMeshes.Reeds(7), foliage);
            GameObject jetty = GeneratedProp("P_Gen_Jetty", EdgePalsRiverMeshes.Jetty(), solid);

            float shore = WorldGround.RiverNearShore - WorldGround.TrackEdge;
            AddIfPresent(entries, Load(props + "/P_KenneyNatureKit_lily_large.prefab"), PropSide.Right, 1.6f, shore + 1.2f, shore + 14f, 0.9f, true);
            AddIfPresent(entries, Load(props + "/P_KenneyNatureKit_lily_small.prefab"), PropSide.Right, 1.4f, shore + 1f, shore + 14f, 0.6f, true);
            AddIfPresent(entries, duck, PropSide.Right, 0.9f, shore + 2.5f, shore + 13f, 0.7f, true);
            AddIfPresent(entries, frog, PropSide.Right, 0.6f, shore + 1.5f, shore + 9f, 0.6f, true);
            AddIfPresent(entries, reeds, PropSide.Right, 1.4f, shore - 0.9f, shore + 0.3f, 0.5f, true);
            AddIfPresent(entries, Load(props + "/P_KenneyNatureKit_rock_tallA.prefab"), PropSide.Right, 0.35f, shore + 4f, shore + 16f, 1.0f, false);
            AddIfPresent(entries, Load(props + "/P_KenneyNatureKit_stone_tallA.prefab"), PropSide.Right, 0.3f, shore + 4f, shore + 16f, 1.0f, false);
            AddIfPresent(entries, Load(props + "/P_KenneyNatureKit_canoe.prefab"), PropSide.Right, 0.2f, shore + 3f, shore + 10f, 1.6f, false);
            AddIfPresent(entries, Load(props + "/P_KenneyNatureKit_rock_tallB.prefab"), PropSide.Left, 0.3f, 2f, 10f, 1.0f, false);
            AddIfPresent(entries, Load(props + "/P_KenneyNatureKit_log_large.prefab"), PropSide.Left, 0.3f, 1.2f, 8f, 1.0f, false);

            // The jetty is a runtime hero prop: it stands on the bank and points into the river.
            entries.Add(new PropEntry
            {
                prefab = jetty, weight = 1f, placement = PropPlacementMode.RuntimePooled, side = PropSide.Right,
                minDistance = shore - 0.9f, maxDistance = shore - 0.9f, clearance = 2.5f, scaleRange = Vector2.one, randomYaw = false
            });

            set.SetEntries(entries);
            set.SetLayout(8, 1, false, GroundProfile.RiverRight);
            EditorUtility.SetDirty(set);
            return set;
        }

        private static PropEntry Copy(PropEntry source, PropSide side, float weight)
        {
            return new PropEntry
            {
                prefab = source.prefab, weight = weight, placement = source.placement, side = side,
                minDistance = source.minDistance, maxDistance = source.maxDistance, clearance = source.clearance,
                scaleRange = source.scaleRange, randomYaw = source.randomYaw, isFoliage = source.isFoliage
            };
        }

        private static void AddIfPresent(List<PropEntry> entries, GameObject prefab, PropSide side, float weight, float min, float max,
            float clearance, bool foliage)
        {
            if (prefab == null)
            {
                Debug.LogWarning("[EdgePals] River prop missing (import the Nature Kit pack again): skipped.");
                return;
            }

            entries.Add(new PropEntry
            {
                prefab = prefab, weight = weight, placement = PropPlacementMode.BakedIntoSegment, side = side,
                minDistance = Mathf.Max(0.2f, min), maxDistance = max, clearance = clearance,
                scaleRange = new Vector2(0.85f, 1.2f), randomYaw = true, isFoliage = foliage
            });
        }

        private static GameObject GeneratedProp(string prefabName, Mesh mesh, Material material)
        {
            mesh = EdgePalsWorldPrefabs.Save(mesh, prefabName);
            string path = EdgePalsAssetImporter.PropPrefabFolder + "/" + prefabName + ".prefab";
            var root = new GameObject(prefabName);
            try
            {
                EdgePalsVisualsContent.SetVisual(root, mesh, material, false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static GameObject Load(string path)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }
    }
}
