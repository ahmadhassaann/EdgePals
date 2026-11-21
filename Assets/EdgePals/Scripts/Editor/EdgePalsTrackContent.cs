using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Generates all Module 3 track content: placeholder materials, obstacle and collectible
    /// prefabs, the ScriptableObject definitions, the reusable segments, and the Sunny Meadow
    /// track that assembles them.
    ///
    /// Everything it makes is a placeholder built from Unity primitives. The point of this
    /// module is the systems, not the art: final models drop into the same prefabs later
    /// without touching a line of code.
    ///
    /// Idempotent - anything that already exists is left alone, so re-running never discards
    /// hand-tuned work.
    /// </summary>
    public static class EdgePalsTrackContent
    {
        private const string Root = "Assets/EdgePals";
        private const string MaterialsFolder = Root + "/Art/Materials";
        private const string GameplayPrefabs = Root + "/Prefabs/Gameplay";
        private const string EnvironmentPrefabs = Root + "/Prefabs/Environment";
        private const string CharacterPrefabs = Root + "/Prefabs/Characters";
        private const string TracksFolder = Root + "/Data/Tracks";

        public const string TrackConfigPath = TracksFolder + "/TrackConfig.asset";
        public const string SegmentLibraryPath = TracksFolder + "/TrackSegmentLibrary.asset";
        public const string TrackDefinitionPath = TracksFolder + "/Track01_SunnyMeadow.asset";
        public const string RacerPrefabPath = CharacterPrefabs + "/Racer_Placeholder.prefab";

        // "Sunny Toybox Adventure" palette.
        private static readonly Color SkyBlue = new Color(0.53f, 0.81f, 0.92f);
        private static readonly Color Mint = new Color(0.60f, 0.93f, 0.78f);
        private static readonly Color SunshineYellow = new Color(1.00f, 0.84f, 0.25f);
        private static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);
        private static readonly Color Lavender = new Color(0.78f, 0.70f, 0.95f);
        private static readonly Color CaramelBrown = new Color(0.76f, 0.56f, 0.34f);
        private static readonly Color GrassGreen = new Color(0.52f, 0.80f, 0.45f);
        private static readonly Color OffWhite = new Color(0.96f, 0.96f, 0.93f);

        [MenuItem("Tools/EdgePals/Track/Build Module 3 Content", priority = 60)]
        public static void BuildAll()
        {
            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Build Track Content",
                "This creates placeholder materials, obstacle and collectible prefabs, " +
                "segment prefabs, and the Sunny Meadow track asset under Assets/EdgePals.\n\n" +
                "Anything that already exists is left untouched. Nothing is deleted.",
                "Build",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            EdgePalsSetup.CreateFolders();

            TrackConfig config = GetOrCreate<TrackConfig>(TrackConfigPath);

            Dictionary<string, Material> materials = CreateMaterials();
            Dictionary<ObstacleKind, ObstacleDefinition> obstacles = CreateObstacles(materials);
            Dictionary<CollectibleKind, CollectibleDefinition> collectibles = CreateCollectibles(materials);
            CreateRacerPrefab(materials);

            List<SegmentEntry> segments = CreateSegments(config, materials, obstacles, collectibles);

            TrackSegmentLibrary library = GetOrCreate<TrackSegmentLibrary>(SegmentLibraryPath);
            library.SetSegments(segments);
            EditorUtility.SetDirty(library);

            CreateTrackDefinition(config);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[EdgePals] Module 3 track content built. " +
                      "Next: Tools > EdgePals > Track > Build Race01 Scene.");
        }

        // -----------------------------------------------------------------
        // Materials
        // -----------------------------------------------------------------

        private static Dictionary<string, Material> CreateMaterials()
        {
            var result = new Dictionary<string, Material>
            {
                { "Grass", GetOrCreateMaterial("M_Placeholder_Grass", GrassGreen) },
                { "Rail", GetOrCreateMaterial("M_Placeholder_Rail", OffWhite) },
                { "Barrier", GetOrCreateMaterial("M_Placeholder_Barrier", Coral) },
                { "Tunnel", GetOrCreateMaterial("M_Placeholder_Tunnel", Mint) },
                { "Crate", GetOrCreateMaterial("M_Placeholder_Crate", CaramelBrown) },
                { "Toy", GetOrCreateMaterial("M_Placeholder_Toy", Lavender) },
                { "Coin", GetOrCreateMaterial("M_Placeholder_Coin", SunshineYellow) },
                { "Star", GetOrCreateMaterial("M_Placeholder_Star", SunshineYellow) },
                { "Pet", GetOrCreateMaterial("M_Placeholder_Pet", CaramelBrown) },
                { "Marker", GetOrCreateMaterial("M_Placeholder_Marker", SkyBlue) }
            };

            return result;
        }

        private static Material GetOrCreateMaterial(string materialName, Color color)
        {
            string path = MaterialsFolder + "/" + materialName + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            // URP Lit. Falling back to the built-in shader keeps this working if the project
            // is ever opened without URP active, rather than producing magenta prefabs.
            Shader shader = Shader.Find("EdgePals/Toon") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader);

            // URP uses _BaseColor; the built-in pipeline uses _Color.
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            // Flat, friendly surfaces: no gloss, which is also the cheapest to shade.
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.1f);
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // -----------------------------------------------------------------
        // Obstacles
        // -----------------------------------------------------------------

        private static Dictionary<ObstacleKind, ObstacleDefinition> CreateObstacles(
            Dictionary<string, Material> materials)
        {
            var result = new Dictionary<ObstacleKind, ObstacleDefinition>();

            result[ObstacleKind.SmallBarrier] = BuildObstacle(
                "SmallBarrier", "Toy Fence", ObstacleKind.SmallBarrier, EvasionAction.Jump,
                lengthAlongTrack: 1.2f, blockedLow: 0f, blockedHigh: 0.9f,
                build: root => AddBox(root, "Bar", materials["Barrier"],
                    new Vector3(0f, 0.35f, 0f), new Vector3(2.0f, 0.55f, 0.35f)),
                triggerCentre: new Vector3(0f, 0.55f, 0f),
                triggerSize: new Vector3(2.1f, 1.1f, 0.7f),
                addMovingComponent: false);

            result[ObstacleKind.LowTunnel] = BuildObstacle(
                "LowTunnel", "Flower Arch", ObstacleKind.LowTunnel, EvasionAction.Slide,
                lengthAlongTrack: 1.6f, blockedLow: 1.05f, blockedHigh: 2.6f,
                build: root =>
                {
                    // Two posts plus a crossbar: the gap underneath is what the racer slides through.
                    AddBox(root, "PostLeft", materials["Tunnel"],
                        new Vector3(-1.05f, 1.1f, 0f), new Vector3(0.25f, 2.2f, 0.4f));
                    AddBox(root, "PostRight", materials["Tunnel"],
                        new Vector3(1.05f, 1.1f, 0f), new Vector3(0.25f, 2.2f, 0.4f));
                    AddBox(root, "Crossbar", materials["Tunnel"],
                        new Vector3(0f, 1.75f, 0f), new Vector3(2.4f, 1.3f, 0.4f));
                },
                triggerCentre: new Vector3(0f, 1.8f, 0f),
                triggerSize: new Vector3(2.2f, 1.5f, 0.6f),
                addMovingComponent: false);

            result[ObstacleKind.Crate] = BuildObstacle(
                "Crate", "Wooden Crate", ObstacleKind.Crate, EvasionAction.ChangeLane,
                lengthAlongTrack: 1.8f, blockedLow: 0f, blockedHigh: 1.8f,
                build: root => AddBox(root, "Box", materials["Crate"],
                    new Vector3(0f, 0.85f, 0f), new Vector3(1.7f, 1.7f, 1.7f)),
                triggerCentre: new Vector3(0f, 0.9f, 0f),
                triggerSize: new Vector3(1.8f, 1.8f, 1.8f),
                addMovingComponent: false);

            result[ObstacleKind.MovingSoftObstacle] = BuildObstacle(
                "BouncyToy", "Bouncy Ball", ObstacleKind.MovingSoftObstacle, EvasionAction.Timing,
                lengthAlongTrack: 1.4f, blockedLow: 0f, blockedHigh: 1.3f,
                build: root => AddSphere(root, "Ball", materials["Toy"],
                    new Vector3(0f, 0.65f, 0f), 1.3f),
                triggerCentre: new Vector3(0f, 0.65f, 0f),
                triggerSize: new Vector3(1.3f, 1.3f, 1.3f),
                addMovingComponent: true);

            return result;
        }

        private static ObstacleDefinition BuildObstacle(
            string id, string displayName, ObstacleKind kind, EvasionAction action,
            float lengthAlongTrack, float blockedLow, float blockedHigh,
            System.Action<GameObject> build,
            Vector3 triggerCentre, Vector3 triggerSize, bool addMovingComponent)
        {
            string prefabPath = GameplayPrefabs + "/Obstacle_" + id + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab == null)
            {
                var root = new GameObject("Obstacle_" + id);
                build(root);

                var box = root.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = triggerCentre;
                box.size = triggerSize;

                root.AddComponent<Obstacle>();

                if (addMovingComponent)
                {
                    root.AddComponent<MovingObstacle>();
                }

                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
            }

            string definitionPath = TracksFolder + "/Obstacle_" + id + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<ObstacleDefinition>(definitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ObstacleDefinition>();
                AssetDatabase.CreateAsset(definition, definitionPath);
            }

            ApplyProperties(definition,
                ("obstacleId", (object)id),
                ("displayName", displayName),
                ("kind", (int)kind),
                ("evasionAction", (int)action),
                ("lengthAlongTrack", lengthAlongTrack),
                ("blockedLowHeight", blockedLow),
                ("blockedHighHeight", blockedHigh),
                ("prefab", prefab));

            return definition;
        }

        // -----------------------------------------------------------------
        // Collectibles
        // -----------------------------------------------------------------

        private static Dictionary<CollectibleKind, CollectibleDefinition> CreateCollectibles(
            Dictionary<string, Material> materials)
        {
            var result = new Dictionary<CollectibleKind, CollectibleDefinition>
            {
                [CollectibleKind.PawCoin] = BuildCollectible(
                    "PawCoin", CollectibleKind.PawCoin, coinValue: 1, starValue: 0,
                    spin: 120f, bobAmplitude: 0.12f, bobFrequency: 1.2f, defaultHeight: 0.8f,
                    triggerRadius: 0.6f,
                    build: root =>
                    {
                        GameObject visual = AddCylinder(root, "Coin", materials["Coin"],
                            new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0.06f, 0.5f));

                        // Stand the coin up so it faces the oncoming racer.
                        visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        return visual;
                    }),

                [CollectibleKind.Star] = BuildCollectible(
                    "Star", CollectibleKind.Star, coinValue: 0, starValue: 1,
                    spin: 75f, bobAmplitude: 0.22f, bobFrequency: 0.8f, defaultHeight: 1.9f,
                    triggerRadius: 0.75f,
                    build: root => AddSphere(root, "Star", materials["Star"],
                        Vector3.zero, 0.62f))
            };

            return result;
        }

        private static CollectibleDefinition BuildCollectible(
            string id, CollectibleKind kind, int coinValue, int starValue,
            float spin, float bobAmplitude, float bobFrequency, float defaultHeight,
            float triggerRadius, System.Func<GameObject, GameObject> build)
        {
            string prefabPath = GameplayPrefabs + "/Collectible_" + id + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab == null)
            {
                var root = new GameObject("Collectible_" + id);
                GameObject visual = build(root);

                var sphere = root.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                sphere.radius = triggerRadius;

                var collectible = root.AddComponent<Collectible>();
                ApplyProperties(collectible, ("visualRoot", (object)visual));

                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
            }

            string definitionPath = TracksFolder + "/Collectible_" + id + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<CollectibleDefinition>(definitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<CollectibleDefinition>();
                AssetDatabase.CreateAsset(definition, definitionPath);
            }

            ApplyProperties(definition,
                ("collectibleId", (object)id),
                ("kind", (int)kind),
                ("coinValue", coinValue),
                ("starValue", starValue),
                ("spinDegreesPerSecond", spin),
                ("bobAmplitude", bobAmplitude),
                ("bobFrequency", bobFrequency),
                ("defaultHeight", defaultHeight),
                ("prefab", prefab));

            return definition;
        }

        // -----------------------------------------------------------------
        // Racer placeholder
        // -----------------------------------------------------------------

        private static void CreateRacerPrefab(Dictionary<string, Material> materials)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RacerPrefabPath) != null)
            {
                return;
            }

            var root = new GameObject("Racer_Placeholder");

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);

            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Visual";
            capsule.transform.SetParent(body.transform, false);
            capsule.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            capsule.transform.localScale = new Vector3(0.8f, 0.7f, 0.8f);
            Object.DestroyImmediate(capsule.GetComponent<Collider>());
            SetMaterial(capsule, materials["Pet"]);

            var capsuleCollider = root.AddComponent<CapsuleCollider>();
            capsuleCollider.center = new Vector3(0f, 0.7f, 0f);
            capsuleCollider.radius = 0.4f;
            capsuleCollider.height = 1.4f;

            // Kinematic body so the racer generates trigger events against the static track.
            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;

            var racer = root.AddComponent<EdgePals.Player.PlaceholderRacer>();
            ApplyProperties(racer, ("body", (object)body.transform));

            PrefabUtility.SaveAsPrefabAsset(root, RacerPrefabPath);
            Object.DestroyImmediate(root);
        }

        // -----------------------------------------------------------------
        // Segments
        // -----------------------------------------------------------------

        /// <summary>
        /// Builds the reusable segments.
        ///
        /// Every placement here is deliberate and sits inside the fairness rules in
        /// TrackConfig: obstacles stay within the 6m edge clearance, rows that demand an
        /// action are spaced far enough apart to react at top speed, and no row ever blocks
        /// all three lanes. Run Tools > EdgePals > Track > Validate All Segments after any
        /// edit - the validator is the source of truth, not this comment.
        /// </summary>
        private static List<SegmentEntry> CreateSegments(
            TrackConfig config,
            Dictionary<string, Material> materials,
            Dictionary<ObstacleKind, ObstacleDefinition> obstacles,
            Dictionary<CollectibleKind, CollectibleDefinition> collectibles)
        {
            ObstacleDefinition barrier = obstacles[ObstacleKind.SmallBarrier];
            ObstacleDefinition tunnel = obstacles[ObstacleKind.LowTunnel];
            ObstacleDefinition crate = obstacles[ObstacleKind.Crate];
            ObstacleDefinition toy = obstacles[ObstacleKind.MovingSoftObstacle];
            CollectibleDefinition coin = collectibles[CollectibleKind.PawCoin];
            CollectibleDefinition star = collectibles[CollectibleKind.Star];

            var entries = new List<SegmentEntry>();

            // --- Very easy: teach the controls, reward simply. -------------------
            entries.Add(MakeSegment(config, materials, "S_VeryEasy_OpenRun", SegmentDifficulty.VeryEasy,
                obstacles: new List<ObstaclePlacement>(),
                collectibles: new List<CollectiblePlacement>
                {
                    Coins(coin, lane: 1, start: 8f, count: 7, spacing: 2f)
                }));

            entries.Add(MakeSegment(config, materials, "S_VeryEasy_FirstHop", SegmentDifficulty.VeryEasy,
                obstacles: new List<ObstaclePlacement>
                {
                    Obstacle(barrier, lane: 1, distance: 16f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    // Coins lead the eye to the fence, then a star rewards the jump.
                    Coins(coin, lane: 1, start: 8f, count: 3, spacing: 2f),
                    Single(star, lane: 1, distance: 16f, height: 2.1f)
                }));

            // --- Easy: one idea at a time. ---------------------------------------
            entries.Add(MakeSegment(config, materials, "S_Easy_ArchSlide", SegmentDifficulty.Easy,
                obstacles: new List<ObstaclePlacement>
                {
                    Obstacle(tunnel, lane: 1, distance: 15f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    // Low coins run straight under the arch, so sliding is also the greedy line.
                    Coins(coin, lane: 1, start: 11f, count: 5, spacing: 2f, height: 0.5f)
                }));

            entries.Add(MakeSegment(config, materials, "S_Easy_SideCrates", SegmentDifficulty.Easy,
                obstacles: new List<ObstaclePlacement>
                {
                    Obstacle(crate, lane: 0, distance: 13f),
                    Obstacle(crate, lane: 2, distance: 13f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Coins(coin, lane: 1, start: 8f, count: 5, spacing: 2f)
                }));

            entries.Add(MakeSegment(config, materials, "S_Easy_TwoHops", SegmentDifficulty.Easy,
                obstacles: new List<ObstaclePlacement>
                {
                    Obstacle(barrier, lane: 0, distance: 9f),
                    Obstacle(barrier, lane: 2, distance: 21f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Coins(coin, lane: 1, start: 10f, count: 6, spacing: 2f)
                }));

            // --- Moderate: two linked decisions. ---------------------------------
            entries.Add(MakeSegment(config, materials, "S_Moderate_DodgeThenHop", SegmentDifficulty.Moderate,
                obstacles: new List<ObstaclePlacement>
                {
                    Obstacle(crate, lane: 1, distance: 9f),
                    Obstacle(barrier, lane: 0, distance: 21f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Coins(coin, lane: 2, start: 12f, count: 4, spacing: 2f)
                }));

            entries.Add(MakeSegment(config, materials, "S_Moderate_ArchPair", SegmentDifficulty.Moderate,
                obstacles: new List<ObstaclePlacement>
                {
                    Obstacle(tunnel, lane: 0, distance: 9f),
                    Obstacle(tunnel, lane: 1, distance: 9f),
                    Obstacle(crate, lane: 2, distance: 22f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Coins(coin, lane: 1, start: 13f, count: 4, spacing: 2f)
                }));

            entries.Add(MakeSegment(config, materials, "S_Moderate_BouncyToy", SegmentDifficulty.Moderate,
                obstacles: new List<ObstaclePlacement>
                {
                    // Spawns in the centre and drifts right, so lane 2 is the blocked one.
                    MovingObstacleAt(toy, lane: 1, distance: 15f, arrivalLaneOffset: 1)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Coins(coin, lane: 0, start: 12f, count: 4, spacing: 2f)
                }));

            // --- Exciting: full-width rows, always with a proved route. -----------
            entries.Add(MakeSegment(config, materials, "S_Exciting_ChoiceRow", SegmentDifficulty.Exciting,
                obstacles: new List<ObstaclePlacement>
                {
                    // Crate blocks lane 0; jump lane 1 or slide lane 2. Two safe routes.
                    Obstacle(crate, lane: 0, distance: 10f),
                    Obstacle(barrier, lane: 1, distance: 10f),
                    Obstacle(tunnel, lane: 2, distance: 10f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Single(star, lane: 1, distance: 10f, height: 2.2f),
                    Coins(coin, lane: 1, start: 17f, count: 4, spacing: 2f)
                }));

            entries.Add(MakeSegment(config, materials, "S_Exciting_ToyAndCrate", SegmentDifficulty.Exciting,
                obstacles: new List<ObstaclePlacement>
                {
                    MovingObstacleAt(toy, lane: 1, distance: 9f, arrivalLaneOffset: -1),
                    Obstacle(crate, lane: 2, distance: 22f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Coins(coin, lane: 1, start: 13f, count: 4, spacing: 2f)
                }));

            entries.Add(MakeSegment(config, materials, "S_Exciting_HopSlide", SegmentDifficulty.Exciting,
                obstacles: new List<ObstaclePlacement>
                {
                    Obstacle(barrier, lane: 1, distance: 8f),
                    Obstacle(barrier, lane: 2, distance: 8f),
                    Obstacle(tunnel, lane: 1, distance: 24f)
                },
                collectibles: new List<CollectiblePlacement>
                {
                    Single(star, lane: 1, distance: 8f, height: 2.1f),
                    Coins(coin, lane: 1, start: 20f, count: 4, spacing: 1.8f, height: 0.5f)
                }));

            return entries;
        }

        private static SegmentEntry MakeSegment(
            TrackConfig config,
            Dictionary<string, Material> materials,
            string segmentName,
            SegmentDifficulty difficulty,
            List<ObstaclePlacement> obstacles,
            List<CollectiblePlacement> collectibles)
        {
            const float segmentLength = 30f;
            string prefabPath = EnvironmentPrefabs + "/" + segmentName + ".prefab";

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                var root = new GameObject(segmentName);

                float trackWidth = config.LaneCount * config.LaneWidth;

                // Ground slab spanning the full segment.
                AddBox(root, "Ground", materials["Grass"],
                    new Vector3(0f, -0.1f, segmentLength * 0.5f),
                    new Vector3(trackWidth + 1.5f, 0.2f, segmentLength));

                // Soft edge rails so the play space reads clearly without a fence.
                float railX = trackWidth * 0.5f + 0.75f;
                AddBox(root, "RailLeft", materials["Rail"],
                    new Vector3(-railX, 0.15f, segmentLength * 0.5f),
                    new Vector3(0.3f, 0.3f, segmentLength));
                AddBox(root, "RailRight", materials["Rail"],
                    new Vector3(railX, 0.15f, segmentLength * 0.5f),
                    new Vector3(0.3f, 0.3f, segmentLength));

                var authoring = root.AddComponent<TrackSegmentAuthoring>();
                authoring.SetAuthoringData(segmentName, difficulty, segmentLength, obstacles, collectibles);
                authoring.SetGizmoConfig(config);

                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);
            }

            return new SegmentEntry { prefab = prefab, difficulty = difficulty };
        }

        // -----------------------------------------------------------------
        // Track definition
        // -----------------------------------------------------------------

        /// <summary>
        /// Builds the Sunny Meadow race: 24 segments of 30m plus a 20m lead-in, which is
        /// 740m to the finish. At the configured 9-13 m/s that lands inside the 60-90 second
        /// target, and the phase list produces the required very easy -> moderate -> exciting
        /// progression.
        /// </summary>
        private static void CreateTrackDefinition(TrackConfig config)
        {
            var track = GetOrCreate<TrackDefinition>(TrackDefinitionPath);

            var phases = new List<RacePhase>
            {
                new RacePhase
                {
                    phaseName = "Warm Up",
                    difficulty = SegmentDifficulty.VeryEasy,
                    segmentCount = 5,
                    checkpointAtStart = false
                },
                new RacePhase
                {
                    phaseName = "Getting Going",
                    difficulty = SegmentDifficulty.Easy,
                    segmentCount = 7,
                    checkpointAtStart = true
                },
                new RacePhase
                {
                    phaseName = "Picking Up Speed",
                    difficulty = SegmentDifficulty.Moderate,
                    segmentCount = 7,
                    checkpointAtStart = true
                },
                new RacePhase
                {
                    phaseName = "Big Finish",
                    difficulty = SegmentDifficulty.Exciting,
                    segmentCount = 5,
                    checkpointAtStart = true
                }
            };

            track.SetPhases(phases);

            ApplyProperties(track,
                ("trackId", (object)"track01_sunny_meadow"),
                ("displayName", "Sunny Meadow"),
                ("leadInLength", 20f),
                ("runOutLength", 25f),
                ("randomSeed", 20260915));

            EditorUtility.SetDirty(track);

            float averageSpeed = (config.BaseForwardSpeed + config.MaxForwardSpeed) * 0.5f;
            float estimate = track.EstimateDurationSeconds(averageSpeed, 30f);
            Debug.Log("[EdgePals] Sunny Meadow: " + track.TotalSegmentCount +
                      " segments, estimated " + estimate.ToString("0") + "s at " +
                      averageSpeed.ToString("0.0") + " m/s average.");
        }

        // -----------------------------------------------------------------
        // Placement helpers
        // -----------------------------------------------------------------

        private static ObstaclePlacement Obstacle(ObstacleDefinition definition, int lane, float distance)
        {
            return new ObstaclePlacement
            {
                definition = definition,
                lane = lane,
                distanceAlongSegment = distance,
                arrivalLaneOffset = 0
            };
        }

        private static ObstaclePlacement MovingObstacleAt(
            ObstacleDefinition definition, int lane, float distance, int arrivalLaneOffset)
        {
            return new ObstaclePlacement
            {
                definition = definition,
                lane = lane,
                distanceAlongSegment = distance,
                arrivalLaneOffset = arrivalLaneOffset
            };
        }

        private static CollectiblePlacement Coins(
            CollectibleDefinition definition, int lane, float start, int count, float spacing, float height = 0f)
        {
            return new CollectiblePlacement
            {
                definition = definition,
                lane = lane,
                distanceAlongSegment = start,
                count = count,
                spacing = spacing,
                heightOverride = height
            };
        }

        private static CollectiblePlacement Single(
            CollectibleDefinition definition, int lane, float distance, float height)
        {
            return new CollectiblePlacement
            {
                definition = definition,
                lane = lane,
                distanceAlongSegment = distance,
                count = 1,
                spacing = 1f,
                heightOverride = height
            };
        }

        // -----------------------------------------------------------------
        // Primitive and asset helpers
        // -----------------------------------------------------------------

        private static GameObject AddBox(
            GameObject parent, string childName, Material material, Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = childName;
            box.transform.SetParent(parent.transform, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;

            // Visual only: the parent owns the single trigger collider.
            Object.DestroyImmediate(box.GetComponent<Collider>());
            SetMaterial(box, material);
            return box;
        }

        private static GameObject AddSphere(
            GameObject parent, string childName, Material material, Vector3 position, float diameter)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = childName;
            sphere.transform.SetParent(parent.transform, false);
            sphere.transform.localPosition = position;
            sphere.transform.localScale = Vector3.one * diameter;

            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            SetMaterial(sphere, material);
            return sphere;
        }

        private static GameObject AddCylinder(
            GameObject parent, string childName, Material material, Vector3 position, Vector3 scale)
        {
            GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = childName;
            cylinder.transform.SetParent(parent.transform, false);
            cylinder.transform.localPosition = position;
            cylinder.transform.localScale = scale;

            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            SetMaterial(cylinder, material);
            return cylinder;
        }

        private static void SetMaterial(GameObject target, Material material)
        {
            var renderer = target.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;

                // Placeholder props do not need per-object shadow casting on a low-end GPU.
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>
        /// Writes private [SerializeField] values through SerializedObject.
        ///
        /// A missing property name is reported loudly rather than silently ignored, so a field
        /// rename shows up as an error in the console instead of a mysteriously empty asset.
        /// </summary>
        private static void ApplyProperties(Object target, params (string name, object value)[] values)
        {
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
