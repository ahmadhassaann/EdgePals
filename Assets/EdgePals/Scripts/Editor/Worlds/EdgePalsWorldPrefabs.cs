using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.EditorTools.Visuals;
using EdgePals.Gameplay;
using EdgePals.Visuals;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Worlds
{
    /// <summary>
    /// Builds the prefabs of the world system (P06): river segment variants, obstacle skins,
    /// gateways, backdrops, weather and the waterfall curtain. Called by <see cref="EdgePalsWorldContent"/>.
    /// Gameplay data is never authored here: river segments copy the meadow segments' validated
    /// layouts, and skins copy the meadow obstacles' colliders.
    /// </summary>
    internal static class EdgePalsWorldPrefabs
    {
        public const string Root = "Assets/EdgePals";
        public const string RiverSegmentFolder = Root + "/Prefabs/Environment/River";
        public const string WorldPrefabFolder = Root + "/Prefabs/Worlds";
        public const string GameplayPrefabs = Root + "/Prefabs/Gameplay";
        public const string MeshFolder = EdgePalsVisualsContent.GeneratedModels + "/Worlds";
        public const string MaterialFolder = Root + "/Art/Materials/Worlds";

        // -----------------------------------------------------------------
        // Materials
        // -----------------------------------------------------------------

        public static Material GetOrCreateMaterial(string materialName, string shaderName, System.Action<Material> initialise)
        {
            string path = MaterialFolder + "/" + materialName + ".mat";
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

        public static Mesh Save(Mesh mesh, string fileName)
        {
            return EdgePalsVisualsContent.SaveMesh(mesh, MeshFolder + "/" + fileName + ".asset");
        }

        // -----------------------------------------------------------------
        // River segments
        // -----------------------------------------------------------------

        /// <summary>Dresses one world segment variant: set the Ground child's mesh and fill the new Dressing object.</summary>
        public delegate void SegmentDresser(GameObject root, GameObject dressing, string segmentName, int seed);

        /// <summary>
        /// One variant per meadow segment for a world (P06/P07): the meadow segment's authoring data
        /// is copied verbatim on every build (so it plays exactly the same), the fence rails lose
        /// their renderers (worlds merge rails into the dressing mesh), and <paramref name="dress"/>
        /// supplies the scenery. Returns the world's library entries.
        /// </summary>
        public static List<SegmentEntry> BuildWorldSegments(TrackSegmentLibrary meadowLibrary, string world, SegmentDresser dress)
        {
            var entries = new List<SegmentEntry>();
            string folder = Root + "/Prefabs/Environment/" + world;
            EdgePalsVisualsContent.EnsureFolder(folder);
            EdgePalsVisualsContent.EnsureFolder(MeshFolder + "/" + world);

            foreach (SegmentEntry meadow in meadowLibrary.Segments)
            {
                if (!meadow.IsValid)
                {
                    continue;
                }

                string sourcePath = AssetDatabase.GetAssetPath(meadow.prefab);
                string segmentName = "S_" + world + "_" + meadow.prefab.name.Substring(2);
                string path = folder + "/" + segmentName + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null && !AssetDatabase.CopyAsset(sourcePath, path))
                {
                    Debug.LogError("[EdgePals] Could not copy " + sourcePath + " to " + path);
                    continue;
                }

                var source = meadow.prefab.GetComponent<TrackSegmentAuthoring>();
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    // Same layout as the meadow segment, always: copy the authoring data over.
                    var authoring = root.GetComponent<TrackSegmentAuthoring>();
                    EditorUtility.CopySerialized(source, authoring);

                    foreach (string railName in new[] { "RailLeft", "RailRight" })
                    {
                        Transform rail = root.transform.Find(railName);
                        if (rail != null)
                        {
                            Object.DestroyImmediate(rail.GetComponent<MeshRenderer>());
                            Object.DestroyImmediate(rail.GetComponent<MeshFilter>());
                        }
                    }

                    Transform oldDressing = root.transform.Find("Dressing");
                    if (oldDressing != null)
                    {
                        Object.DestroyImmediate(oldDressing.gameObject);
                    }

                    var dressing = new GameObject("Dressing");
                    dressing.transform.SetParent(root.transform, false);
                    dress(root, dressing, segmentName, EdgePalsVisualsContent.StableHash(segmentName));
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }

                entries.Add(new SegmentEntry { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path), difficulty = meadow.difficulty });
            }

            return entries;
        }

        /// <summary>Sets a segment's Ground child to a world's ground mesh.</summary>
        public static void SetGround(GameObject root, Mesh ground)
        {
            Transform groundObject = root.transform.Find("Ground");
            if (groundObject != null)
            {
                EdgePalsVisualsContent.SetVisual(groundObject.gameObject, ground, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.GroundMaterial), true);
            }
        }

        /// <summary>River variants: sand path with a boardwalk, the river on the right (P06).</summary>
        public static List<SegmentEntry> BuildRiverSegments(TrackSegmentLibrary meadowLibrary, TrackConfig config, PropSet riverProps,
            Material water)
        {
            Material solidMaterial = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial);
            Material foliageMaterial = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.FoliageMaterial);
            return BuildWorldSegments(meadowLibrary, "River", (root, dressing, segmentName, seed) =>
            {
                float plankStart = 5f + (seed & 0x7) * 2.5f;
                SetGround(root, Save(EdgePalsRiverMeshes.Ground(config.LaneCount, config.LaneWidth, 0.75f, plankStart, plankStart + 7.5f,
                    segmentName + "_Ground"), "River/" + segmentName + "_Ground"));
                EdgePalsRiverMeshes.Dressing(seed, riverProps, segmentName, out Mesh solid, out Mesh foliage, out Mesh riverWater);
                AddPart(dressing, "Solid", Save(solid, "River/" + segmentName + "_Solid"), solidMaterial, true);
                AddPart(dressing, "Foliage", Save(foliage, "River/" + segmentName + "_Foliage"), foliageMaterial, true);
                AddPart(dressing, "Water", Save(riverWater, "River/" + segmentName + "_Water"), water, false);
            });
        }

        // -----------------------------------------------------------------
        // Obstacle skins
        // -----------------------------------------------------------------

        /// <summary>River obstacle prefabs: copies of the meadow obstacles (same collider and components), new Visual child.</summary>
        public static List<ObstacleSkin> BuildRiverObstacleSkins()
        {
            Material material = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial);
            var skins = new List<ObstacleSkin>();
            AddSkin(skins, "River", ObstacleKind.SmallBarrier, "SmallBarrier", EdgePalsRiverMeshes.Log(), Vector3.zero, material, false);
            AddSkin(skins, "River", ObstacleKind.LowTunnel, "LowTunnel", EdgePalsRiverMeshes.VineArch(), Vector3.zero, material, false);
            AddSkin(skins, "River", ObstacleKind.Crate, "Crate", EdgePalsRiverMeshes.MossyRock(), Vector3.zero, material, false);
            AddSkin(skins, "River", ObstacleKind.MovingSoftObstacle, "BouncyToy", EdgePalsRiverMeshes.Barrel(), new Vector3(0f, 0.62f, 0f), material, true);
            return skins;
        }

        /// <summary>
        /// A world's skin for one obstacle kind: a copy of the meadow obstacle prefab (same collider and
        /// components) whose Visual child is replaced. <paramref name="rolls"/> makes it roll as it drifts.
        /// </summary>
        public static void AddSkin(List<ObstacleSkin> skins, string world, ObstacleKind kind, string id, Mesh mesh, Vector3 position,
            Material material, bool rolls, float rollRadius = 0.6f)
        {
            string source = GameplayPrefabs + "/Obstacle_" + id + ".prefab";
            string path = GameplayPrefabs + "/Obstacle_" + id + "_" + world + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(source) == null)
            {
                Debug.LogWarning("[EdgePals] Obstacle prefab missing, " + world + " skin skipped: " + source);
                return;
            }

            // Always recopied, so the skin can never drift from the meadow obstacle's collider and components.
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(source, path);
            mesh = Save(mesh, "Obstacle_" + id + "_" + world);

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
                EdgePalsVisualsContent.SetVisual(visual, mesh, material, false);
                if (rolls)
                {
                    visual.AddComponent<RollWithPosition>().EditorSetup(rollRadius, Vector3.forward);
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            skins.Add(new ObstacleSkin { kind = kind, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path) });
        }

        // -----------------------------------------------------------------
        // Gateways
        // -----------------------------------------------------------------

        public static GameObject BuildBridgeGateway(TrackConfig config, CollectibleDefinition coin, Material water)
        {
            Mesh deck = Save(EdgePalsRiverMeshes.BridgeDeck(out Mesh deckWater), "Gateway_Bridge");
            deckWater = Save(deckWater, "Gateway_Bridge_Water");
            return BuildGateway("Gateway_ToRiver", "Bridge to Splashy River", config, coin, root =>
            {
                AddPart(root, "Bridge", deck, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial), true);
                AddPart(root, "Water", deckWater, water, false);
            });
        }

        public static GameObject BuildMeadowGateway(TrackConfig config, CollectibleDefinition coin)
        {
            var builder = new EdgePalsMeshBuilder();
            float railX = config.LaneCount * config.LaneWidth * 0.5f + 0.75f;
            EdgePalsMeadowMeshes.AddVerge(builder, railX, -1f);
            EdgePalsMeadowMeshes.AddVerge(builder, railX, 1f);
            builder.AppendColoredMesh(EdgePalsRiverMeshes.FlowerGate(), Matrix4x4.identity);
            Mesh gate = Save(builder.ToMesh("Gateway_FlowerGate", EdgePalsMeadowMeshes.CurvePadding), "Gateway_FlowerGate");
            Mesh ground = EdgePalsVisualsContent.LoadGeneratedMesh("Meadow_Ground.asset");
            Mesh fence = EdgePalsVisualsContent.LoadGeneratedMesh("Meadow_Fence.asset");
            Material solid = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial);

            return BuildGateway("Gateway_ToMeadow", "Flower Gate to Sunny Meadow", config, coin, root =>
            {
                AddPart(root, "Ground", ground, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.GroundMaterial), true);
                AddPart(root, "Gate", gate, solid, true);
                GameObject left = AddPart(root, "RailLeft", fence, solid, true);
                left.transform.localPosition = new Vector3(-railX, 0f, 0f);
                GameObject right = AddPart(root, "RailRight", fence, solid, true);
                right.transform.localPosition = new Vector3(railX, 0f, 0f);
            });
        }

        /// <summary>
        /// A gateway segment: no obstacles and a coin arc to hop through in the middle lane. No
        /// other coins - the arch and the world change are the show, and the gateway is the one
        /// moment both worlds' scenery is on screen (draw budget).
        /// </summary>
        public static GameObject BuildGateway(string prefabName, string displayName, TrackConfig config, CollectibleDefinition coin,
            System.Action<GameObject> dress)
        {
            string path = WorldPrefabFolder + "/" + prefabName + ".prefab";
            var root = new GameObject(prefabName);
            try
            {
                var collectibles = new List<CollectiblePlacement>();
                if (coin != null)
                {
                    int centre = config.CentreLane;
                    for (int i = 0; i < 7; i++)
                    {
                        float x = i / 6f;
                        collectibles.Add(new CollectiblePlacement
                        {
                            definition = coin,
                            lane = centre,
                            distanceAlongSegment = 10f + i * 1.6f,
                            count = 1,
                            spacing = 1f,
                            heightOverride = 0.8f + Mathf.Sin(x * Mathf.PI) * 0.8f
                        });
                    }

                }

                var authoring = root.AddComponent<TrackSegmentAuthoring>();
                authoring.SetAuthoringData(displayName, SegmentDifficulty.VeryEasy, EdgePalsRiverMeshes.SegmentLength,
                    new List<ObstaclePlacement>(), collectibles);
                authoring.SetGizmoConfig(config);
                dress(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        // -----------------------------------------------------------------
        // Backdrops, weather, signature moment
        // -----------------------------------------------------------------

        public static GameObject BuildMeadowBackdrop(WorldTheme meadow)
        {
            return SavePrefab("Backdrop_Meadow", root =>
            {
                AddPart(root, "Hills", EdgePalsVisualsContent.LoadGeneratedMesh("Meadow_Hills.asset"),
                    EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.HillsMaterial), false);
                root.AddComponent<WorldBackdrop>().Configure(meadow);
            });
        }

        public static GameObject BuildRiverBackdrop(WorldTheme river, Material fallMaterial, Material foamMaterial)
        {
            Mesh cliffs = Save(EdgePalsRiverMeshes.Cliffs(EdgePalsVisualsContent.BackdropPeriod, -40f, 320f, out List<Vector3> bases), "River_Cliffs");
            Mesh falls = Save(EdgePalsRiverMeshes.Falls(bases), "River_Falls");
            Mesh points = Save(EdgePalsRiverMeshes.EmitterPoints(bases, "River_FallBases"), "River_FallBases");

            return SavePrefab("Backdrop_River", root =>
            {
                AddPart(root, "Cliffs", cliffs, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.HillsMaterial), false);
                AddPart(root, "Falls", falls, fallMaterial, false);

                ParticleSystem foam = Particles(root.transform, "Foam", foamMaterial, 24, 12f, new Vector2(0.8f, 1.4f),
                    new Vector2(0.9f, 1.8f), new Vector2(0.6f, 1.6f), new Color(1f, 1f, 1f, 0.9f), new Color(0.85f, 0.97f, 1f, 0.8f),
                    ParticleSystemSimulationSpace.Local, -0.15f);
                ParticleSystem.ShapeModule shape = foam.shape;
                shape.shapeType = ParticleSystemShapeType.Mesh;
                shape.meshShapeType = ParticleSystemMeshShapeType.Vertex;
                shape.mesh = points;
                shape.randomDirectionAmount = 1f;

                root.AddComponent<WorldBackdrop>().Configure(river);
                root.AddComponent<WorldWeather>().Configure(river, new[] { foam });
            });
        }

        /// <param name="box">Emitter box (default 24 x 8 x 34 m, around and ahead of the camera).</param>
        /// <param name="centre">Emitter box centre relative to the camera (default 0, 1.5, 18).</param>
        /// <param name="drift">Constant velocity, e.g. sand blowing sideways (default none).</param>
        public static GameObject BuildWeather(string prefabName, WorldTheme world, Material material, int maxParticles, float rate,
            Vector2 size, Color a, Color b, float gravity, Vector3? box = null, Vector3? centre = null, Vector3? drift = null)
        {
            return SavePrefab(prefabName, root =>
            {
                ParticleSystem system = Particles(root.transform, "Particles", material, maxParticles, rate, new Vector2(3.5f, 5.5f),
                    size, new Vector2(0.2f, 0.8f), a, b, ParticleSystemSimulationSpace.World, gravity);
                ParticleSystem.ShapeModule shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = box ?? new Vector3(24f, 8f, 34f);
                system.transform.localPosition = centre ?? new Vector3(0f, 1.5f, 18f);
                if (drift.HasValue)
                {
                    ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
                    velocity.enabled = true;
                    velocity.space = ParticleSystemSimulationSpace.World;
                    velocity.x = drift.Value.x;
                    velocity.y = drift.Value.y;
                    velocity.z = drift.Value.z;
                }
                root.AddComponent<WorldWeather>().Configure(world, new[] { system });
            });
        }

        /// <summary>The waterfall curtain set piece: a rock overhang, a see-through curtain beside the lanes, and mist.</summary>
        public static GameObject BuildCurtain(Material curtainMaterial, Material mistMaterial)
        {
            const float z0 = 6f;
            const float z1 = 24f;
            Mesh overhang = Save(EdgePalsRiverMeshes.Overhang(z0, z1), "River_Overhang");
            Mesh curtain = Save(EdgePalsRiverMeshes.Curtain(6.45f, z0, z1, 8.45f), "River_Curtain");

            return SavePrefab("Signature_WaterfallCurtain", root =>
            {
                AddPart(root, "Overhang", overhang, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial), true);
                AddPart(root, "Curtain", curtain, curtainMaterial, false);
                ParticleSystem mist = Particles(root.transform, "Mist", mistMaterial, 16, 8f, new Vector2(1.4f, 2.2f),
                    new Vector2(1.0f, 2.0f), new Vector2(0.2f, 0.7f), new Color(1f, 1f, 1f, 0.55f), new Color(0.8f, 0.95f, 1f, 0.45f),
                    ParticleSystemSimulationSpace.Local, -0.05f);
                ParticleSystem.ShapeModule shape = mist.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.8f, 0.2f, z1 - z0);
                mist.transform.localPosition = new Vector3(6.6f, 0f, (z0 + z1) * 0.5f);
            });
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        public static GameObject SavePrefab(string prefabName, System.Action<GameObject> build)
        {
            string path = WorldPrefabFolder + "/" + prefabName + ".prefab";
            var root = new GameObject(prefabName);
            try
            {
                build(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>
        /// A generated prop prefab in the shared props folder: the main mesh on the root (that is
        /// what segment baking reads), plus optional extra parts (e.g. a cabin's glowing windows)
        /// for props spawned at runtime.
        /// </summary>
        public static GameObject GeneratedProp(string prefabName, Mesh mesh, Material material, params (string name, Mesh mesh, Material material)[] extras)
        {
            mesh = Save(mesh, prefabName);
            string path = EdgePals.EditorTools.ThirdParty.EdgePalsAssetImporter.PropPrefabFolder + "/" + prefabName + ".prefab";
            var root = new GameObject(prefabName);
            try
            {
                EdgePalsVisualsContent.SetVisual(root, mesh, material, false);
                foreach ((string name, Mesh extraMesh, Material extraMaterial) in extras)
                {
                    AddPart(root, name, Save(extraMesh, prefabName + "_" + name), extraMaterial, false);
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        public static GameObject AddPart(GameObject parent, string partName, Mesh mesh, Material material, bool receiveShadows)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(parent.transform, false);
            EdgePalsVisualsContent.SetVisual(part, mesh, material, receiveShadows);
            return part;
        }

        /// <summary>A small looping soft-particle system. Counts are kept low: the whole scene stays under 150 particles.</summary>
        public static ParticleSystem Particles(Transform parent, string systemName, Material material, int maxParticles, float rate,
            Vector2 lifetime, Vector2 size, Vector2 speed, Color a, Color b, ParticleSystemSimulationSpace space, float gravity)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = space == ParticleSystemSimulationSpace.Local;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.simulationSpace = space;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = rate;

            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }
    }
}
