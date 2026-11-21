using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Endless;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Scoring;
using EdgePals.Session;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Tools > EdgePals > Session > Build Session Content (P08, part of Build Everything after the
    /// worlds): the game modes, the five Grand Prix cups (00_MASTER_PLAN.md section 3.1), the score
    /// rules, the Endless Adventure track and the session catalog, wired into the GameConfig.
    /// Also adds the session, scoring and Endless components to a race scene (<see cref="AddToRaceScene"/>)
    /// and the Play-mode debug commands under Tools > EdgePals > Session.
    /// </summary>
    public static class EdgePalsSessionContent
    {
        private const string Root = "Assets/EdgePals";
        private const string Folder = Root + "/Data/Session";
        private const string Tracks = Root + "/Data/Tracks";
        public const string CatalogPath = Folder + "/SessionCatalog.asset";
        public const string ScoreConfigPath = Folder + "/ScoreConfig.asset";
        public const string EndlessTrackPath = Tracks + "/Track_Endless.asset";
        private const string GameConfigPath = Root + "/Data/GameConfig.asset";

        [MenuItem("Tools/EdgePals/Session/Build Session Content", priority = 60)]
        public static void BuildMenu()
        {
            if (BuildAll())
            {
                EdgePalsRaceScene.BuildRaceScene();
            }
        }

        public static bool BuildAll()
        {
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Folder);
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            var trackCatalog = AssetDatabase.LoadAssetAtPath<TrackCatalog>(EdgePals.EditorTools.Worlds.EdgePalsWorldTracks.CatalogPath);
            var worlds = AssetDatabase.LoadAssetAtPath<WorldCatalog>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.WorldCatalogPath);
            if (config == null || trackCatalog == null || worlds == null)
            {
                Debug.LogError("[EdgePals] Build the world content first (Build Everything).");
                return false;
            }

            GetOrCreate<ScoreConfig>(ScoreConfigPath);

            var modes = new List<GameModeDefinition>
            {
                Mode("Mode_Cup", GameModeType.Cup, "cup", "Grand Prix"),
                Mode("Mode_SingleRace", GameModeType.SingleRace, "single", "Single Race"),
                Mode("Mode_Endless", GameModeType.Endless, "endless", "Endless Adventure")
            };

            var cups = new List<CupDefinition>
            {
                Cup("sunny_cup", "Sunny Cup", string.Empty, "Track_Meadow_01", "Track_Meadow_River_01", "Track_River_Meadow_01"),
                Cup("splash_cup", "Splash Cup", "sunny_cup", "Track_River_01", "Track_River_Snow_01", "Track_Snow_Meadow_01"),
                Cup("frost_cup", "Frost Cup", "splash_cup", "Track_Snow_01", "Track_Snow_Desert_01", "Track_Desert_Snow_01"),
                Cup("sand_cup", "Sand Cup", "frost_cup", "Track_Desert_01", "Track_Desert_Volcano_01", "Track_Volcano_Desert_01"),
                Cup("fire_ice_cup", "Fire and Ice Cup", "sand_cup", "Track_Volcano_01", "Track_Volcano_Snow_01", "Track_GrandTour_01")
            };

            TrackDefinition endless = BuildEndlessTrack(worlds);
            var single = AssetDatabase.LoadAssetAtPath<TrackDefinition>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.Track02Path);
            var profiles = new[]
            {
                AssetDatabase.LoadAssetAtPath<AiProfile>(Root + "/Data/Race/AI_Easy.asset"),
                AssetDatabase.LoadAssetAtPath<AiProfile>(Root + "/Data/Race/AI_Normal.asset"),
                AssetDatabase.LoadAssetAtPath<AiProfile>(Root + "/Data/Race/AI_Skilled.asset")
            };

            var catalog = GetOrCreate<SessionCatalog>(CatalogPath);
            catalog.EditorSet(modes, cups, trackCatalog, single, endless, profiles);
            EditorUtility.SetDirty(catalog);

            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameConfig != null)
            {
                gameConfig.EditorSetSessionCatalog(catalog);
                EditorUtility.SetDirty(gameConfig);
            }

            AssetDatabase.SaveAssets();
            LogEndlessPreview(endless, config);
            Debug.Log("[EdgePals] P08 session content built: " + modes.Count + " modes, " + cups.Count + " cups, Endless track, score rules.");
            return true;
        }

        /// <summary>The Endless Adventure: every world in unlock order, rotating; 45 s per world, +1% speed per 20 s.</summary>
        private static TrackDefinition BuildEndlessTrack(WorldCatalog worlds)
        {
            var track = GetOrCreate<TrackDefinition>(EndlessTrackPath);
            var legs = new List<WorldLeg>();
            foreach (WorldTheme world in worlds.Worlds)
            {
                if (world != null)
                {
                    legs.Add(new WorldLeg { world = world, phases = new List<RacePhase>() });
                }
            }

            track.SetLegs("endless", "Endless Adventure", 20261008, legs);
            track.SetEndless(true);
            EditorUtility.SetDirty(track);
            return track;
        }

        /// <summary>Plans one sample run and validates it end to end, so a broken seam shows up at build time.</summary>
        private static void LogEndlessPreview(TrackDefinition endless, TrackConfig config)
        {
            TrackPlan plan = EndlessTrackGenerator.Build(endless, config, 12345);
            var issues = new List<ValidationIssue>();
            bool ok = plan.Validate(config, issues);
            Debug.Log("[EdgePals] Endless sample run: " + plan.Segments.Count + " segments, " + plan.WorldTransitions.Count +
                      " gateways over " + (plan.FinishDistance / 1000f).ToString("0.0") + " km (about " +
                      (endless.EndlessHorizonSeconds / 60f).ToString("0") + " minutes), validation " +
                      (ok ? "passed" : "FAILED (" + issues.Count + " findings)") + ".");
            if (!ok)
            {
                foreach (ValidationIssue issue in issues)
                {
                    if (issue.Severity == ValidationSeverity.Error)
                    {
                        Debug.LogError("[EdgePals] Endless: " + issue);
                    }
                }
            }
        }

        /// <summary>Called by the Race01 builder: session binding, scoring, the post-race flow and the Endless rules.</summary>
        public static void AddToRaceScene(RaceDirector director, RaceManager manager)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SessionCatalog>(CatalogPath);
            var scoreConfig = AssetDatabase.LoadAssetAtPath<ScoreConfig>(ScoreConfigPath);
            var session = new GameObject("[Session]");
            EndlessRun endless = session.AddComponent<EndlessRun>();
            endless.enabled = false;
            session.AddComponent<RaceSessionBinder>().Configure(catalog, director, manager, endless);
            var score = session.AddComponent<ScoreSystem>();
            score.SetConfig(scoreConfig);
            session.AddComponent<SessionRaceFlow>();
            if (catalog == null || scoreConfig == null)
            {
                Debug.LogWarning("[EdgePals] Session content not built yet: Race01 has no cups or scoring until Build Session Content runs.");
            }
        }

        // -----------------------------------------------------------------
        // Play-mode debug commands (until the menus of P10)
        // -----------------------------------------------------------------

        [MenuItem("Tools/EdgePals/Session/Play Mode: Start Sunny Cup", priority = 70)]
        private static void StartSunnyCup() => StartCup(0);

        [MenuItem("Tools/EdgePals/Session/Play Mode: Start Splash Cup", priority = 71)]
        private static void StartSplashCup() => StartCup(1);

        [MenuItem("Tools/EdgePals/Session/Play Mode: Start Frost Cup", priority = 72)]
        private static void StartFrostCup() => StartCup(2);

        [MenuItem("Tools/EdgePals/Session/Play Mode: Start Sand Cup", priority = 73)]
        private static void StartSandCup() => StartCup(3);

        [MenuItem("Tools/EdgePals/Session/Play Mode: Start Fire and Ice Cup", priority = 74)]
        private static void StartFireIceCup() => StartCup(4);

        [MenuItem("Tools/EdgePals/Session/Play Mode: Start Endless Adventure", priority = 80)]
        private static void StartEndless()
        {
            SessionCatalog catalog = PlayCatalog();
            if (catalog != null)
            {
                SessionService.Ensure(catalog).StartEndless(catalog.EndlessTrack);
            }
        }

        private static void StartCup(int index)
        {
            SessionCatalog catalog = PlayCatalog();
            if (catalog != null && index < catalog.Cups.Count)
            {
                SessionService.Ensure(catalog).StartCup(catalog.Cups[index]);
            }
        }

        private static SessionCatalog PlayCatalog()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[EdgePals] Enter Play mode first (Bootstrap or Race01), then start a cup.");
                return null;
            }

            return AssetDatabase.LoadAssetAtPath<SessionCatalog>(CatalogPath);
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static GameModeDefinition Mode(string file, GameModeType type, string id, string name)
        {
            var mode = GetOrCreate<GameModeDefinition>(Folder + "/" + file + ".asset");
            mode.EditorSetup(type, id, name);
            EditorUtility.SetDirty(mode);
            return mode;
        }

        private static CupDefinition Cup(string id, string name, string requires, params string[] trackFiles)
        {
            var rounds = new List<TrackDefinition>();
            foreach (string file in trackFiles)
            {
                var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>(Tracks + "/" + file + ".asset");
                if (track == null)
                {
                    Debug.LogError("[EdgePals] Cup '" + name + "': track " + file + " is missing.");
                    continue;
                }

                rounds.Add(track);
            }

            var cup = GetOrCreate<CupDefinition>(Folder + "/Cup_" + id + ".asset");
            cup.EditorSetup(id, name, rounds, requires);
            EditorUtility.SetDirty(cup);
            return cup;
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
