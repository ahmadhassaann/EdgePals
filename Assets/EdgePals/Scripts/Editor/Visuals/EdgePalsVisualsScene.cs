using System.Collections.Generic;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Visuals
{
    /// <summary>
    /// Adds the Sunny Toybox atmosphere to a race scene: palette applier, sky dome, backdrop
    /// hills and clouds, blob shadows and dust puffs under every pet, and the tier switch that
    /// decides between blob and real-time shadows. Called by the Race01 builder.
    /// </summary>
    public static class EdgePalsVisualsScene
    {
        /// <param name="trackStartDistance">Where the first streamed segment begins. Everything
        /// before it (the starting grid and the view behind it) is covered by a static apron.</param>
        /// <param name="trackEdge">Distance from the track centre to the fence line.</param>
        /// <param name="track">P06: a multi-world track gets every world's backdrop and weather and a WorldBlender.</param>
        public static void Apply(IList<RaceParticipant> field, Camera camera, Light sun,
            float trackStartDistance, float trackEdge, EdgePals.Data.TrackDefinition track = null)
        {
            var palette = AssetDatabase.LoadAssetAtPath<WorldPalette>(EdgePalsVisualsContent.MeadowPalettePath);
            bool worlds = track != null && track.HasLegs && track.Legs[0].world != null && track.Legs[0].world.Palette != null;
            if (worlds)
            {
                palette = track.Legs[0].world.Palette;
            }

            if (palette == null || EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.SkyMaterial) == null)
            {
                Debug.LogWarning("[EdgePals] Visual content not built yet - Race01 keeps the plain look. " +
                                 "Run Tools > EdgePals > Visuals > Build Meadow Dressing.");
                return;
            }

            var environment = new GameObject("[Environment]");
            var applier = environment.AddComponent<PaletteApplier>();
            SetProperties(applier,
                ("palette", palette),
                ("sunLight", sun),
                ("targetCamera", camera));

            camera.fieldOfView = 60f;
            var follow = camera.GetComponent<RaceCameraFollow>();

            var sky = new GameObject("SkyDome");
            sky.transform.SetParent(camera.transform, false);
            EdgePalsVisualsContent.SetVisual(sky, EdgePalsVisualsContent.LoadGeneratedMesh("Sky_Dome.asset"),
                EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.SkyMaterial), false);

            var backdrop = new GameObject("[Backdrop]");
            var follower = backdrop.AddComponent<BackdropFollower>();
            SetProperties(follower,
                ("target", camera.transform),
                ("wrapLength", (object)EdgePalsVisualsContent.BackdropPeriod));

            if (worlds)
            {
                AddWorlds(track, backdrop.transform, camera, applier, environment);
            }
            else
            {
                AddBackdropPiece(backdrop, "Hills", "Meadow_Hills.asset", EdgePalsVisualsContent.HillsMaterial);
            }

            AddBackdropPiece(backdrop, "Clouds", "Meadow_Clouds.asset", EdgePalsVisualsContent.CloudMaterial);

            GameObject meadowApron = AddStartApron(trackStartDistance, trackEdge);
            if (worlds)
            {
                AddWorldAprons(meadowApron, trackStartDistance);
            }
            PropScatterer scatterer = AddPropScatterer(trackEdge);

            var blobs = new List<Object>();
            var casters = new List<Object>();
            var dust = new List<Object>();
            Mesh blobQuad = EdgePalsVisualsContent.LoadGeneratedMesh("Blob_Quad.asset");
            Material blobMaterial = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.BlobMaterial);
            Material dustMaterial = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.DustMaterial);

            foreach (RaceParticipant participant in field)
            {
                if (participant == null)
                {
                    continue;
                }

                GameObject racer = participant.gameObject;
                // Mesh and skinned renderers (the P04 pets are skinned); not particles.
                foreach (Renderer renderer in racer.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(renderer is ParticleSystemRenderer))
                    {
                        casters.Add(renderer);
                    }
                }

                var blob = new GameObject("BlobShadow");
                blob.transform.SetParent(racer.transform, false);
                EdgePalsVisualsContent.SetVisual(blob, blobQuad, blobMaterial, false);
                blobs.Add(blob.AddComponent<BlobShadow>());

                ParticleSystem puffs = CreateDustPuffs(racer.transform, dustMaterial);
                var emitter = racer.AddComponent<DustPuffEmitter>();
                SetProperties(emitter, ("puffs", puffs));
                dust.Add(emitter);
            }

            var tierVisuals = environment.AddComponent<TierVisuals>();
            SetProperties(tierVisuals, ("sunLight", sun), ("cameraFollow", follow));
            SetArray(tierVisuals, "blobShadows", blobs);
            SetArray(tierVisuals, "shadowCasters", casters);
            SetArray(tierVisuals, "dustEmitters", dust);

            AddRaceJuice(follow, scatterer, dustMaterial);
        }

        /// <summary>
        /// P15: the race juice - one shared effect particle system (sparkles, oops stars,
        /// confetti, butterflies) and the roadside prop wobbler.
        /// </summary>
        private static void AddRaceJuice(RaceCameraFollow follow, PropScatterer scatterer, Material material)
        {
            var juiceObject = new GameObject("[RaceJuice]");
            var system = juiceObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 128;
            main.startLifetime = 0.6f;
            main.startSpeed = 0f;
            main.startSize = 0.2f;
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.4f));

            var renderer = juiceObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            PropWobbler wobbler = null;
            if (scatterer != null)
            {
                wobbler = scatterer.gameObject.AddComponent<PropWobbler>();
                SetProperties(scatterer, ("wobbler", wobbler));
            }

            var juice = juiceObject.AddComponent<RaceJuice>();
            juice.EditorSetup(system, follow, wobbler);
            EditorUtility.SetDirty(juice);
        }

        /// <summary>
        /// The track only streams from its first segment onwards, so the starting grid (and the
        /// view behind the camera at GO) had no ground. Three static 30m pieces cover it, using
        /// the same ground, fence and roadside meshes as the streamed segments.
        /// </summary>
        private static GameObject AddStartApron(float trackStartDistance, float trackEdge)
        {
            Mesh ground = EdgePalsVisualsContent.LoadGeneratedMesh("Meadow_Ground.asset");
            Mesh fence = EdgePalsVisualsContent.LoadGeneratedMesh("Meadow_Fence.asset");
            Mesh[] solids = LoadSegmentMeshes("_Solid");
            Mesh[] foliage = LoadSegmentMeshes("_Foliage");
            Material groundMaterial = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.GroundMaterial);
            Material solidMaterial = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.VertexColorMaterial);
            Material foliageMaterial = EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.FoliageMaterial);

            var apron = new GameObject("[StartApron]");
            for (int piece = 1; piece <= 3; piece++)
            {
                var pieceObject = new GameObject("Piece_" + piece);
                pieceObject.transform.SetParent(apron.transform, false);
                pieceObject.transform.localPosition = new Vector3(0f, 0f, trackStartDistance - piece * EdgePalsMeadowMeshes.SegmentLength);

                AddApronPart(pieceObject, "Ground", ground, groundMaterial, Vector3.zero);
                AddApronPart(pieceObject, "FenceLeft", fence, solidMaterial, new Vector3(-trackEdge, 0f, 0f));
                AddApronPart(pieceObject, "FenceRight", fence, solidMaterial, new Vector3(trackEdge, 0f, 0f));

                if (solids.Length > 0 && foliage.Length > 0)
                {
                    AddApronPart(pieceObject, "Solid", solids[piece % solids.Length], solidMaterial, Vector3.zero);
                    AddApronPart(pieceObject, "Foliage", foliage[piece % foliage.Length], foliageMaterial, Vector3.zero);
                }
            }

            return apron;
        }

        /// <summary>
        /// P07: a start apron per world, so a race that starts in the snow does not start on grass.
        /// Each non-meadow variant is three copies of the world's first VeryEasy segment (scenery
        /// only - obstacles are never part of a segment prefab). A WorldApron shows the right one.
        /// </summary>
        private static void AddWorldAprons(GameObject meadowApron, float trackStartDistance)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EdgePals.Worlds.WorldCatalog>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.WorldCatalogPath);
            if (catalog == null)
            {
                return;
            }

            var root = new GameObject("[WorldAprons]");
            meadowApron.transform.SetParent(root.transform, true);
            var worlds = new List<EdgePals.Worlds.WorldTheme>();
            var variants = new List<GameObject>();
            foreach (EdgePals.Worlds.WorldTheme world in catalog.Worlds)
            {
                if (world == null)
                {
                    continue;
                }

                if (world.WorldId == "meadow")
                {
                    worlds.Insert(0, world);
                    variants.Insert(0, meadowApron);
                    continue;
                }

                GameObject segment = FirstSegment(world, EdgePals.Data.SegmentDifficulty.VeryEasy);
                if (segment == null)
                {
                    continue;
                }

                var variant = new GameObject("Apron_" + world.WorldId);
                variant.transform.SetParent(root.transform, false);
                for (int piece = 1; piece <= 3; piece++)
                {
                    var copy = (GameObject)PrefabUtility.InstantiatePrefab(segment, variant.transform);
                    copy.transform.localPosition = new Vector3(0f, 0f, trackStartDistance - piece * EdgePalsMeadowMeshes.SegmentLength);
                }

                variant.SetActive(false);
                worlds.Add(world);
                variants.Add(variant);
            }

            root.AddComponent<EdgePals.Worlds.WorldApron>().Configure(worlds.ToArray(), variants.ToArray());
        }

        private static GameObject FirstSegment(EdgePals.Worlds.WorldTheme world, EdgePals.Data.SegmentDifficulty difficulty)
        {
            if (world.SegmentLibrary == null)
            {
                return null;
            }

            foreach (EdgePals.Data.SegmentEntry entry in world.SegmentLibrary.Segments)
            {
                if (entry.IsValid && entry.difficulty == difficulty)
                {
                    return entry.prefab;
                }
            }

            return null;
        }

        /// <summary>Hero props (flags, signs) spawned per segment from the pool, from the meadow PropSet.</summary>
        private static PropScatterer AddPropScatterer(float trackEdge)
        {
            var props = AssetDatabase.LoadAssetAtPath<PropSet>(EdgePalsVisualsContent.MeadowPropSetPath);
            TrackStreamer streamer = Object.FindFirstObjectByType<TrackStreamer>();
            if (props == null || streamer == null)
            {
                return null;
            }

            var scatterer = streamer.gameObject.AddComponent<PropScatterer>();
            SetProperties(scatterer, ("propSet", props), ("trackEdge", (object)trackEdge));
            SetProperties(streamer, ("segmentDecorator", scatterer));
            return scatterer;
        }

        private static void AddApronPart(GameObject parent, string partName, Mesh mesh, Material material, Vector3 position)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = position;
            EdgePalsVisualsContent.SetVisual(part, mesh, material, true);
        }

        private static Mesh[] LoadSegmentMeshes(string suffix)
        {
            var meshes = new List<Mesh>();
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { EdgePalsVisualsContent.GeneratedModels + "/Segments" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(suffix + ".asset"))
                {
                    meshes.Add(AssetDatabase.LoadAssetAtPath<Mesh>(path));
                }
            }

            meshes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return meshes.ToArray();
        }

        /// <summary>
        /// P06: one backdrop and one weather per world on the track (each once, even if the track
        /// visits a world twice), and the WorldBlender that raises, sinks and cross-fades them.
        /// </summary>
        private static void AddWorlds(EdgePals.Data.TrackDefinition track, Transform backdropRoot, Camera camera,
            PaletteApplier applier, GameObject environment)
        {
            var backdrops = new List<EdgePals.Worlds.WorldBackdrop>();
            var weathers = new List<EdgePals.Worlds.WorldWeather>();
            var seen = new HashSet<EdgePals.Worlds.WorldTheme>();

            var all = new List<EdgePals.Worlds.WorldTheme>();
            var catalog = AssetDatabase.LoadAssetAtPath<EdgePals.Worlds.WorldCatalog>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.WorldCatalogPath);
            if (catalog != null)
            {
                all.AddRange(catalog.Worlds);
            }

            foreach (EdgePals.Data.WorldLeg trackLeg in track.Legs)
            {
                all.Add(trackLeg.world);
            }

            foreach (EdgePals.Worlds.WorldTheme world in all)
            {
                var leg = new EdgePals.Data.WorldLeg { world = world };
                if (leg.world == null || !seen.Add(leg.world))
                {
                    continue;
                }

                if (leg.world.BackdropPrefab != null)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(leg.world.BackdropPrefab, backdropRoot);
                    backdrops.AddRange(instance.GetComponentsInChildren<EdgePals.Worlds.WorldBackdrop>(true));
                    weathers.AddRange(instance.GetComponentsInChildren<EdgePals.Worlds.WorldWeather>(true));
                }

                if (leg.world.WeatherPrefab != null)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(leg.world.WeatherPrefab, camera.transform);
                    weathers.AddRange(instance.GetComponentsInChildren<EdgePals.Worlds.WorldWeather>(true));
                }
            }

            var blender = environment.AddComponent<EdgePals.Worlds.WorldBlender>();
            blender.Configure(applier, camera.transform, backdrops.ToArray(), weathers.ToArray());
            EditorUtility.SetDirty(blender);
        }

        private static void AddBackdropPiece(GameObject parent, string pieceName, string meshFile, string materialName)
        {
            var piece = new GameObject(pieceName);
            piece.transform.SetParent(parent.transform, false);
            EdgePalsVisualsContent.SetVisual(piece, EdgePalsVisualsContent.LoadGeneratedMesh(meshFile),
                EdgePalsVisualsContent.GetMaterial(materialName), false);
        }

        /// <summary>
        /// A dozen-particle puff system at the pet's feet. It plays forever with no emission of
        /// its own; <see cref="DustPuffEmitter"/> emits into it on landings and lane changes.
        /// </summary>
        private static ParticleSystem CreateDustPuffs(Transform racer, Material material)
        {
            var puffObject = new GameObject("DustPuffs");
            puffObject.transform.SetParent(racer, false);
            puffObject.transform.localPosition = new Vector3(0f, 0.08f, -0.15f);

            var system = puffObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 12;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.4f);
            main.startColor = new Color(1f, 0.97f, 0.9f, 0.85f);
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.25f;

            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));

            var renderer = puffObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private static void SetProperties(Object target, params (string name, object value)[] values)
        {
            var serialized = new SerializedObject(target);
            foreach ((string name, object value) in values)
            {
                SerializedProperty property = serialized.FindProperty(name);
                if (property == null)
                {
                    Debug.LogError("[EdgePals] " + target.GetType().Name + " has no field '" + name + "'.", target);
                    continue;
                }

                switch (value)
                {
                    case float floatValue:
                        property.floatValue = floatValue;
                        break;
                    case Object objectValue:
                        property.objectReferenceValue = objectValue;
                        break;
                    case null:
                        property.objectReferenceValue = null;
                        break;
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string propertyName, List<Object> values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
