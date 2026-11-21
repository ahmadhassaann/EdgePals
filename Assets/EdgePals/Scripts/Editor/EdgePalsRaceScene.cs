using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Assembles the Race01 scene from the content built by <see cref="EdgePalsTrackContent"/>,
    /// and provides the standalone track validation report.
    ///
    /// The scene is rebuilt rather than hand-wired because every reference between the race
    /// director, streamer, pool and racer has to be correct for the race to run at all, and
    /// doing that by hand is where setup mistakes come from.
    /// </summary>
    public static class EdgePalsRaceScene
    {
        private const string ScenePath = "Assets/EdgePals/Scenes/Race01.unity";

        private static readonly Color SkyBlue = new Color(0.53f, 0.81f, 0.92f);

        [MenuItem("Tools/EdgePals/Track/Build Race01 Scene", priority = 61)]
        public static void BuildRaceScene()
        {
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            var library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(EdgePalsTrackContent.SegmentLibraryPath);
            TrackDefinition track = LoadRaceTrack();

            // Module 2's pet if it has been built, otherwise Module 3's stand-in, so the track
            // can still be worked on before - or without - the real controller.
            var petPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EdgePalsPetContent.PetPrefabPath);
            GameObject racerPrefab = petPrefab != null
                ? petPrefab
                : AssetDatabase.LoadAssetAtPath<GameObject>(EdgePalsTrackContent.RacerPrefabPath);

            // P04: the real pets, when they have been built. The catalog's default pet is the player.
            PetCatalog catalog = EdgePals.EditorTools.Pets.EdgePalsPetBuilder.LoadCatalog();
            if (catalog != null && catalog.DefaultPet != null && catalog.DefaultPet.PlayerPrefab != null)
            {
                racerPrefab = catalog.DefaultPet.PlayerPrefab;
            }

            if (config == null || library == null || track == null || racerPrefab == null)
            {
                EditorUtility.DisplayDialog(
                    "EdgePals - Missing Content",
                    "Track content has not been generated yet.\n\n" +
                    "Run Tools > EdgePals > Track > Build Module 3 Content first, then " +
                    "Tools > EdgePals > Pet > Build Module 2 Content.",
                    "OK");
                return;
            }

            bool sceneExists = System.IO.File.Exists(ScenePath);
            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Build Race01 Scene",
                sceneExists
                    ? "Race01.unity already exists and will be REPLACED with a freshly wired race scene.\n\n" +
                      "Any manual changes you made to that scene will be lost."
                    : "This creates Assets/EdgePals/Scenes/Race01.unity, wired up and ready to play.",
                sceneExists ? "Replace scene" : "Create scene",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            // The save prompt answers Cancel in batch mode, so save without asking there.
            bool saved = EdgePalsBuildAll.SkipConfirmation
                ? SaveDirtyScenesWithFiles()
                : EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            if (!saved)
            {
                return;
            }

            string racerPrefabPath = AssetDatabase.GetAssetPath(racerPrefab);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // NewScene unloads unused assets, which destroys the references loaded above and
            // would leave every track field in the scene empty. Reload them now it is open.
            config = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(EdgePalsTrackContent.SegmentLibraryPath);
            track = LoadRaceTrack();
            racerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(racerPrefabPath);

            Light sun = CreateLighting();

            // The player takes the front-centre square of the grid: the most forgiving slot,
            // and the one where the camera sits straight behind the pet at the start.
            MonoBehaviour racer = CreateRacer(
                racerPrefab, config, "You", true, config.CentreLane, 0f, out GameObject racerObject);

            Camera camera = CreateCamera(racerObject.transform);

            var field = new List<RaceParticipant> { AddParticipant(racerObject, racerPrefab) };

            // P10: every pet on the bench (as player and as rival); Biscuit's lineup is seated by default.
            var bench = new List<RaceParticipant>();
            List<PetBench.Seat> seats = CreatePetBench(config, racerObject, field, bench);
            int rivals = seats != null ? field.Count - 1 : CreateRivals(config, field);
            if (seats == null)
            {
                bench.AddRange(field);
            }

            CreateRaceSystems(config, library, track, racer, field);
            WireBench(bench, field);
            if (seats != null)
            {
                AddPetBench(seats, config, camera);
            }

            // Sky, palette, backdrop, blob shadows, dust and tier switching (P02).
            TrackPlan plan = TrackPlan.Build(track, library);
            float trackStart = plan != null && plan.Segments.Count > 0 ? plan.Segments[0].StartDistance : 0f;
            float trackEdge = config.LaneCount * config.LaneWidth * 0.5f + 0.75f;
            EdgePals.EditorTools.Visuals.EdgePalsVisualsScene.Apply(bench, camera, sun, trackStart, trackEdge, track);

            // P09: the race HUD (and an EventSystem for its buttons), when it has been built.
            EdgePals.EditorTools.UI.EdgePalsHudContent.AddToRaceScene();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings();

            Debug.Log("[EdgePals] Race01 scene built with '" + racerPrefab.name + "' and " +
                      rivals + " rival(s). Press Play.\n" +
                      (rivals == 0
                          ? "No rival pets found - run Tools > EdgePals > Race > Build Module 4 Content " +
                            "for the full four-pet race.\n"
                          : "") +
                      "Keyboard: A/D or left/right change lane, Space/W/Up jumps, S/Down slides.\n" +
                      "Mouse: click-drag in the Game view to swipe. Touch works on device.");
        }

        // -----------------------------------------------------------------
        // Scene pieces
        // -----------------------------------------------------------------

        private static Light CreateLighting()
        {
            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.9f);
            light.intensity = 1.1f;

            // A single soft shadow-casting light is the whole lighting budget on the
            // low-end target. Everything else is unlit placeholder colour.
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48f, -25f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.68f, 0.74f, 0.8f);
            return light;
        }

        /// <summary>
        /// Drops the racer on the start line and hands its track config over.
        ///
        /// Returns the component the RaceDirector talks to, because the director holds its
        /// racer as an IRacer behind a MonoBehaviour field and does not care which of the two
        /// implementations it got.
        /// </summary>
        private static MonoBehaviour CreateRacer(
            GameObject racerPrefab, TrackConfig config, string racerName, bool isPlayer,
            int lane, float startDistance, out GameObject racerObject)
        {
            var racer = (GameObject)PrefabUtility.InstantiatePrefab(racerPrefab);
            racer.name = isPlayer ? "Racer_Player" : "Racer_" + racerName;
            racer.transform.position = new Vector3(config.GetLaneX(lane), 0f, startDistance);
            racerObject = racer;

            var runner = racer.GetComponent<EdgePals.Player.RunnerController>();
            if (runner != null)
            {
                runner.SetIdentity(racerName, isPlayer);
                runner.SetStartLane(lane);
                EditorUtility.SetDirty(runner);

                ApplyProperties(runner, ("trackConfig", (object)config));
                return runner;
            }

            var placeholder = racer.GetComponent<EdgePals.Player.PlaceholderRacer>();
            if (placeholder != null)
            {
                ApplyProperties(placeholder, ("trackConfig", (object)config));
                return placeholder;
            }

            Debug.LogError("[EdgePals] '" + racerPrefab.name + "' has no racer component on its root.", racer);
            return null;
        }

        private static Camera CreateCamera(Transform racerTransform)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyBlue;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.3f;

            // Only the streamed window of track is ever visible, so a short far plane keeps
            // culling cheap and lets fog hide the end of the streamed track.
            camera.farClipPlane = 140f;

            cameraObject.AddComponent<AudioListener>();

            var follow = cameraObject.AddComponent<RaceCameraFollow>();
            follow.SetTarget(racerTransform);

            cameraObject.transform.position = new Vector3(0f, 4.2f, -7.5f);
            return camera;
        }

        /// <summary>
        /// Puts the three rivals on the grid beside the player.
        ///
        /// The grid is three lanes wide and the field is four, so the last pet - the Skilled
        /// one - starts on the back row. That is deliberate: the small handicap offsets its
        /// skill advantage, and it means the strongest rival has to actually overtake rather
        /// than simply lead from the line.
        ///
        /// Returns how many rivals were placed. Zero is fine: the scene is then the Module 3
        /// solo track, which is what you want if the race field has not been generated.
        /// </summary>
        private static int CreateRivals(TrackConfig config, List<RaceParticipant> field)
        {
            // lane, metres back from the line.
            var grid = new (int lane, float back)[]
            {
                (0, 0f),
                (config.LaneCount - 1, 0f),
                (config.CentreLane, 3f)
            };

            int pets = CreatePetRivals(config, field, grid);
            if (pets > 0)
            {
                return pets;
            }

            int placed = 0;

            for (int i = 0; i < EdgePalsRaceField.RivalPrefabPaths.Length && i < grid.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EdgePalsRaceField.RivalPrefabPaths[i]);
                if (prefab == null)
                {
                    continue;
                }

                var ai = prefab.GetComponent<EdgePals.AI.AiRunnerInput>();
                string rivalName = ai != null && ai.Profile != null ? ai.Profile.DisplayName : prefab.name;

                CreateRacer(
                    prefab, config, rivalName, false, grid[i].lane, -grid[i].back,
                    out GameObject rivalObject);

                field.Add(AddParticipant(rivalObject, prefab));
                placed++;
            }

            return placed;
        }

        /// <summary>
        /// The other three catalog pets as rivals, one per AI difficulty (Easy, Normal, Skilled),
        /// so the difficulty spread of Module 4 is unchanged and only the pets differ.
        /// </summary>
        private static int CreatePetRivals(TrackConfig config, List<RaceParticipant> field, (int lane, float back)[] grid)
        {
            PetCatalog catalog = EdgePals.EditorTools.Pets.EdgePalsPetBuilder.LoadCatalog();
            if (catalog == null || catalog.DefaultPet == null)
            {
                return 0;
            }

            var rivals = new List<PetDefinition>(3);
            catalog.GetRivals(catalog.DefaultPet, grid.Length, rivals);
            string[] profiles = { EdgePalsRaceField.EasyProfilePath, EdgePalsRaceField.NormalProfilePath, EdgePalsRaceField.SkilledProfilePath };
            int placed = 0;

            for (int i = 0; i < rivals.Count && i < grid.Length; i++)
            {
                GameObject prefab = rivals[i].RivalPrefab;
                var profile = AssetDatabase.LoadAssetAtPath<EdgePals.Data.AiProfile>(profiles[i % profiles.Length]);
                if (prefab == null || profile == null)
                {
                    continue;
                }

                CreateRacer(prefab, config, rivals[i].DisplayName, false, grid[i].lane, -grid[i].back, out GameObject rivalObject);
                ApplyProperties(rivalObject.GetComponent<EdgePals.AI.AiRunnerInput>(), ("profile", (object)profile));

                RaceParticipant participant = AddParticipant(rivalObject, prefab);
                ApplyProperties(participant,
                    ("stumbleSpeedMultiplier", (object)profile.StumbleSpeedMultiplier),
                    ("stumbleRecoverySeconds", profile.StumbleRecoverySeconds));
                field.Add(participant);
                placed++;
            }

            return placed;
        }

        // -----------------------------------------------------------------
        // P10 pet bench
        // -----------------------------------------------------------------

        /// <summary>
        /// Puts every catalog pet in the scene twice - player-controlled and as a rival - with
        /// only the default lineup switched on (the default pet as the player, the others as
        /// rivals). <see cref="PetBench"/> seats the chosen pet at runtime. Returns null (and
        /// changes nothing) when the pets have not been built.
        /// </summary>
        private static List<PetBench.Seat> CreatePetBench(TrackConfig config, GameObject defaultPlayer, List<RaceParticipant> field,
            List<RaceParticipant> bench)
        {
            PetCatalog catalog = EdgePals.EditorTools.Pets.EdgePalsPetBuilder.LoadCatalog();
            if (catalog == null || catalog.DefaultPet == null || catalog.Pets.Count < 2)
            {
                return null;
            }

            var seats = new List<PetBench.Seat>();
            var grid = RivalGrid(config);
            int rivalSlot = 0;
            foreach (PetDefinition pet in catalog.Pets)
            {
                if (pet == null || pet.PlayerPrefab == null || pet.RivalPrefab == null)
                {
                    continue;
                }

                bool isDefault = pet == catalog.DefaultPet;
                RaceParticipant player;
                if (isDefault)
                {
                    player = field[0];
                }
                else
                {
                    CreateRacer(pet.PlayerPrefab, config, "You", true, config.CentreLane, 0f, out GameObject playerObject);
                    playerObject.name = "Racer_Player_" + pet.DisplayName;
                    player = AddParticipant(playerObject, pet.PlayerPrefab);
                    playerObject.SetActive(false);
                }

                CreateRacer(pet.RivalPrefab, config, pet.DisplayName, false, config.CentreLane, 0f, out GameObject rivalObject);
                RaceParticipant rival = AddParticipant(rivalObject, pet.RivalPrefab);
                if (isDefault)
                {
                    rivalObject.SetActive(false);
                }
                else
                {
                    // The default lineup, as before P10: the other pets on the grid, one per difficulty.
                    var square = grid[rivalSlot % grid.Count];
                    rivalObject.transform.position = new Vector3(config.GetLaneX(square.lane), 0f, -square.back);
                    rivalObject.GetComponent<EdgePals.Player.RunnerController>().SetStartLane(square.lane);
                    ApplyProperties(rivalObject.GetComponent<EdgePals.AI.AiRunnerInput>(), ("profile", (object)square.profile));
                    ApplyProperties(rival,
                        ("stumbleSpeedMultiplier", (object)square.profile.StumbleSpeedMultiplier),
                        ("stumbleRecoverySeconds", square.profile.StumbleRecoverySeconds));
                    field.Add(rival);
                    rivalSlot++;
                }

                bench.Add(player);
                bench.Add(rival);
                seats.Add(new PetBench.Seat { petId = pet.PetId, player = player, rival = rival });
            }

            return seats;
        }

        private static List<PetBench.GridSlot> RivalGrid(TrackConfig config)
        {
            return new List<PetBench.GridSlot>
            {
                new PetBench.GridSlot { lane = 0, back = 0f, profile = AssetDatabase.LoadAssetAtPath<EdgePals.Data.AiProfile>(EdgePalsRaceField.EasyProfilePath) },
                new PetBench.GridSlot { lane = config.LaneCount - 1, back = 0f, profile = AssetDatabase.LoadAssetAtPath<EdgePals.Data.AiProfile>(EdgePalsRaceField.NormalProfilePath) },
                new PetBench.GridSlot { lane = config.CentreLane, back = 3f, profile = AssetDatabase.LoadAssetAtPath<EdgePals.Data.AiProfile>(EdgePalsRaceField.SkilledProfilePath) }
            };
        }

        /// <summary>Benched racers read the shared pace from the director too.</summary>
        private static void WireBench(List<RaceParticipant> bench, List<RaceParticipant> field)
        {
            RaceDirector director = Object.FindAnyObjectByType<RaceDirector>(FindObjectsInactive.Include);
            foreach (RaceParticipant racer in bench)
            {
                if (racer == null || field.Contains(racer))
                {
                    continue;
                }

                var runner = racer.GetComponent<EdgePals.Player.RunnerController>();
                if (runner != null)
                {
                    ApplyProperties(runner, ("raceDirector", (object)director));
                }
            }
        }

        private static void AddPetBench(List<PetBench.Seat> seats, TrackConfig config, Camera camera)
        {
            RaceManager manager = Object.FindAnyObjectByType<RaceManager>(FindObjectsInactive.Include);
            RaceDirector director = Object.FindAnyObjectByType<RaceDirector>(FindObjectsInactive.Include);
            var bench = new GameObject("[PetBench]").AddComponent<PetBench>();
            bench.EditorSetup(seats, RivalGrid(config), manager, director, camera.GetComponent<RaceCameraFollow>(), config);
            EditorUtility.SetDirty(bench);
        }

        /// <summary>Adds the race-side component every racer needs, player and rival alike.</summary>
        private static RaceParticipant AddParticipant(GameObject racerObject, GameObject prefab)
        {
            var participant = racerObject.GetComponent<RaceParticipant>();
            if (participant == null)
            {
                participant = racerObject.AddComponent<RaceParticipant>();
            }

            participant.SetPetId(PetIdFromPrefab(prefab));
            EditorUtility.SetDirty(participant);

            // P05: racers built from older prefabs still get power-ups (no visuals).
            if (racerObject.GetComponent<EdgePals.PowerUps.PowerUpController>() == null)
            {
                racerObject.AddComponent<EdgePals.PowerUps.PowerUpController>().SetCatalog(EdgePalsPowerUpContent.LoadCatalog());
            }
            return participant;
        }

        /// <summary>
        /// "Pet_Puppy_Placeholder" -> "puppy", "Pet_Rival_Cat" -> "cat". Temporary until P04
        /// introduces PetDefinition assets with real ids.
        /// </summary>
        private static string PetIdFromPrefab(GameObject prefab)
        {
            if (prefab == null)
            {
                return string.Empty;
            }

            var runner = prefab.GetComponent<EdgePals.Player.RunnerController>();
            if (runner != null && runner.Pet != null)
            {
                return runner.Pet.PetId;
            }

            string id = prefab.name.Replace("Pet_Rival_", string.Empty)
                                   .Replace("Pet_", string.Empty)
                                   .Replace("_Placeholder", string.Empty);
            return id.ToLowerInvariant();
        }

        private static void CreateRaceSystems(
            TrackConfig config, TrackSegmentLibrary library, TrackDefinition track,
            MonoBehaviour racer, List<RaceParticipant> field)
        {
            var systems = new GameObject("[RaceSystems]");

            var poolObject = new GameObject("PrefabPool");
            poolObject.transform.SetParent(systems.transform, false);
            PrefabPool pool = poolObject.AddComponent<PrefabPool>();

            var driverObject = new GameObject("CollectibleAnimationDriver");
            driverObject.transform.SetParent(systems.transform, false);
            CollectibleAnimationDriver driver = driverObject.AddComponent<CollectibleAnimationDriver>();

            var streamerObject = new GameObject("TrackStreamer");
            streamerObject.transform.SetParent(systems.transform, false);
            TrackStreamer streamer = streamerObject.AddComponent<TrackStreamer>();
            ApplyProperties(streamer,
                ("pool", (object)pool),
                ("collectibleAnimationDriver", driver));

            var directorObject = new GameObject("RaceDirector");
            directorObject.transform.SetParent(systems.transform, false);
            RaceDirector director = directorObject.AddComponent<RaceDirector>();

            AudioSource audioSource = directorObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;

            ApplyProperties(director,
                ("trackConfig", (object)config),
                ("trackDefinition", track),
                ("segmentLibrary", library),
                ("streamer", streamer),
                ("racerBehaviour", racer),
                ("feedbackAudioSource", audioSource),
                ("feedbackPool", pool),
                ("powerUpCatalog", EdgePalsPowerUpContent.LoadCatalog()),
                ("powerUpBubblePrefab", EdgePalsPowerUpContent.LoadBubblePrefab()),
                ("goldenPawPrefab", EdgePalsProgressionContent.LoadPawPrefab()),
                ("letterPrefab", EdgePalsProgressionContent.LoadLetterPrefab()));

            // Every racer reads the shared pace from the director each frame. The two
            // implementations name that field differently, so each is wired by name.
            for (int i = 0; i < field.Count; i++)
            {
                var fieldRunner = field[i].GetComponent<EdgePals.Player.RunnerController>();
                if (fieldRunner != null)
                {
                    ApplyProperties(fieldRunner, ("raceDirector", (object)director));
                }
            }

            if (racer is EdgePals.Player.PlaceholderRacer placeholder)
            {
                ApplyProperties(placeholder, ("director", (object)director));
            }

            // The manager goes on the same object as the director, so its execution order
            // (-200 against the director's -100) is what decides who moves first, not which
            // object Unity happens to wake up first.
            var manager = directorObject.AddComponent<RaceManager>();
            manager.SetParticipants(field);
            ApplyProperties(manager, ("director", (object)director));
            EditorUtility.SetDirty(manager);

            // Republishes race facts as plain data for the HUD, networking and Edge layers.
            var relayObject = new GameObject("RaceEventRelay");
            relayObject.transform.SetParent(systems.transform, false);
            RaceEventRelay relay = relayObject.AddComponent<RaceEventRelay>();
            ApplyProperties(relay,
                ("raceManager", (object)manager),
                ("raceDirector", director));

            // P08: cups, single races and Endless runs read their setup from the session; scoring.
            EdgePalsSessionContent.AddToRaceScene(director, manager);
        }

        /// <summary>
        /// Saves modified scenes that have a file. A fresh batch-mode session starts in an
        /// untitled scene, which SaveOpenScenes refuses to save, silently skipping the rebuild.
        /// </summary>
        private static bool SaveDirtyScenesWithFiles()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.isDirty && !string.IsNullOrEmpty(open.path) && !EditorSceneManager.SaveScene(open))
                {
                    return false;
                }
            }

            return true;
        }

        private static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == ScenePath)
                {
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[EdgePals] Added Race01 to Build Settings.");
        }

        // -----------------------------------------------------------------
        // Validation report
        // -----------------------------------------------------------------

        [MenuItem("Tools/EdgePals/Track/Validate All Segments", priority = 62)]
        /// <summary>
        /// The track Race01 plays: P06's Sunny Splash (Meadow, River, Meadow) once the world content
        /// exists, otherwise the original single-world Sunny Meadow.
        /// </summary>
        private static TrackDefinition LoadRaceTrack()
        {
            var multiWorld = AssetDatabase.LoadAssetAtPath<TrackDefinition>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.Track02Path);
            return multiWorld != null && multiWorld.HasLegs
                ? multiWorld
                : AssetDatabase.LoadAssetAtPath<TrackDefinition>(EdgePalsTrackContent.TrackDefinitionPath);
        }

        public static void ValidateAllSegments()
        {
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            var library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(EdgePalsTrackContent.SegmentLibraryPath);

            if (config == null || library == null)
            {
                Debug.LogError("[EdgePals] Build the track content first.");
                return;
            }

            var issues = new List<ValidationIssue>();
            int errors = 0;
            int warnings = 0;

            IReadOnlyList<SegmentEntry> entries = library.Segments;
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsValid)
                {
                    continue;
                }

                var authoring = entries[i].prefab.GetComponent<TrackSegmentAuthoring>();
                if (authoring == null)
                {
                    Debug.LogError("[EdgePals] " + entries[i].prefab.name + " has no TrackSegmentAuthoring.");
                    errors++;
                    continue;
                }

                TrackValidator.ValidateSegment(authoring, config, issues);
            }

            // Also validate the assembled Sunny Meadow track, which is what catches seams.
            var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>(EdgePalsTrackContent.TrackDefinitionPath);
            if (track != null)
            {
                TrackPlan plan = TrackPlan.Build(track, library);
                plan.Validate(config, issues);

                Debug.Log("[EdgePals] Sunny Meadow plan: " + plan.Segments.Count +
                          " segments, finish at " + plan.FinishDistance.ToString("0") + "m, " +
                          plan.CheckpointDistances.Count + " checkpoints.");
            }

            // P06: every world's library, the gateways, and the multi-world track (seams included).
            ValidateWorlds(config, library, issues);

            var report = new System.Text.StringBuilder();
            report.AppendLine("[EdgePals] Track validation report");

            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Severity == ValidationSeverity.Error)
                {
                    errors++;
                }
                else if (issues[i].Severity == ValidationSeverity.Warning)
                {
                    warnings++;
                }

                report.Append("  ").AppendLine(issues[i].ToString());
            }

            report.Append("Totals: ").Append(errors).Append(" error(s), ")
                  .Append(warnings).Append(" warning(s), ")
                  .Append(issues.Count).AppendLine(" finding(s).");

            if (errors > 0)
            {
                Debug.LogError(report.ToString());
            }
            else if (warnings > 0)
            {
                Debug.LogWarning(report.ToString());
            }
            else
            {
                Debug.Log(report + "\nAll segments and the assembled track are solvable.");
            }
        }

        /// <summary>Writes private [SerializeField] values, reporting a missing name loudly.</summary>
        /// <summary>P06/P07: every world's library and gateways, then every catalogued track (seams included), with durations.</summary>
        private static void ValidateWorlds(TrackConfig config, TrackSegmentLibrary fallback, List<ValidationIssue> issues)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<TrackCatalog>(EdgePals.EditorTools.Worlds.EdgePalsWorldTracks.CatalogPath);
            var multiWorld = AssetDatabase.LoadAssetAtPath<TrackDefinition>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.Track02Path);
            var tracks = new List<TrackDefinition>();
            if (catalog != null)
            {
                tracks.AddRange(catalog.Tracks);
            }
            else if (multiWorld != null)
            {
                tracks.Add(multiWorld);
            }

            var checkedSegments = new HashSet<GameObject>();
            foreach (TrackDefinition track in tracks)
            {
                if (track == null || !track.HasLegs)
                {
                    continue;
                }

                foreach (WorldLeg leg in track.Legs)
                {
                    if (leg.world == null)
                    {
                        continue;
                    }

                    if (leg.world.SegmentLibrary != null)
                    {
                        foreach (SegmentEntry entry in leg.world.SegmentLibrary.Segments)
                        {
                            if (entry.IsValid && checkedSegments.Add(entry.prefab))
                            {
                                var authoring = entry.prefab.GetComponent<TrackSegmentAuthoring>();
                                if (authoring != null)
                                {
                                    TrackValidator.ValidateSegment(authoring, config, issues);
                                }
                            }
                        }
                    }

                    foreach (EdgePals.Worlds.GatewayDefinition gateway in leg.world.EntryGateways)
                    {
                        if (gateway != null && gateway.SegmentPrefab != null && checkedSegments.Add(gateway.SegmentPrefab))
                        {
                            var authoring = gateway.SegmentPrefab.GetComponent<TrackSegmentAuthoring>();
                            if (authoring != null)
                            {
                                TrackValidator.ValidateSegment(authoring, config, issues);
                            }
                        }
                    }
                }
            }

            EdgePals.EditorTools.Worlds.EdgePalsWorldTracks.ValidateAndLog(tracks, config, fallback, issues);
        }

        private static void ApplyProperties(Object target, params (string name, object value)[] values)
        {
            if (target == null)
            {
                Debug.LogError("[EdgePals] Scene setup tried to configure a missing component.");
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

                if (value is Object objectValue)
                {
                    property.objectReferenceValue = objectValue;
                }
                else if (value == null)
                {
                    property.objectReferenceValue = null;
                }
                else if (value is float floatValue)
                {
                    property.floatValue = floatValue;
                }
                else if (value is int intValue)
                {
                    property.intValue = intValue;
                }
                else if (value is bool boolValue)
                {
                    property.boolValue = boolValue;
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
