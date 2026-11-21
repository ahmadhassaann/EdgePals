using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.EditorTools.Worlds;
using EdgePals.Gameplay;
using EdgePals.Session;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// P15: builds Puppy School's track - a short Meadow track (about 30 seconds of running) -
    /// and hands it to the session catalog. The seed is searched so the first rows of the track
    /// contain every lesson: a row that needs a jump, one that needs a slide and one that
    /// blocks a lane. Not added to the track catalog, so it never shows up in Single Race.
    /// </summary>
    public static class EdgePalsOnboardingContent
    {
        public const string TutorialTrackPath = EdgePalsWorldTracks.TrackFolder + "/Track_PuppySchool.asset";
        private const int FirstSeed = 20261500;
        private const int SeedsToTry = 400;

        [MenuItem("Tools/EdgePals/Onboarding/Build Puppy School", priority = 65)]
        public static void BuildAll()
        {
            var meadow = AssetDatabase.LoadAssetAtPath<WorldTheme>(EdgePalsWorldContent.MeadowWorldPath);
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(EdgePalsTrackContent.TrackConfigPath);
            var library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(EdgePalsTrackContent.SegmentLibraryPath);
            var sessions = AssetDatabase.LoadAssetAtPath<SessionCatalog>(EdgePalsSessionContent.CatalogPath);
            if (meadow == null || config == null || sessions == null)
            {
                Debug.LogError("[EdgePals] Puppy School needs the Meadow world, the track config and the session catalog. Run Build Everything.");
                return;
            }

            var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>(TutorialTrackPath);
            if (track == null)
            {
                track = ScriptableObject.CreateInstance<TrackDefinition>();
                AssetDatabase.CreateAsset(track, TutorialTrackPath);
            }

            var legs = new List<WorldLeg>
            {
                new WorldLeg
                {
                    world = meadow,
                    phases = new List<RacePhase>
                    {
                        new RacePhase { phaseName = "Puppy School", difficulty = SegmentDifficulty.VeryEasy, segmentCount = 4, checkpointAtStart = true },
                        new RacePhase { phaseName = "Practice", difficulty = SegmentDifficulty.Easy, segmentCount = 5, checkpointAtStart = true }
                    }
                }
            };

            int chosen = -1;
            TrackPlan plan = null;
            for (int seed = FirstSeed; seed < FirstSeed + SeedsToTry; seed++)
            {
                track.SetLegs("puppy_school", "Puppy School", seed, legs);
                plan = TrackPlan.Build(track, library);
                plan.BuildRows(config);
                var issues = new List<ValidationIssue>();
                if (TeachesEverything(plan.Rows, config) && plan.Validate(config, issues))
                {
                    chosen = seed;
                    break;
                }
            }

            if (chosen < 0)
            {
                Debug.LogWarning("[EdgePals] Puppy School: no seed in range teaches all three moves early; using the first seed.");
                track.SetLegs("puppy_school", "Puppy School", FirstSeed, legs);
                plan = TrackPlan.Build(track, library);
            }

            EditorUtility.SetDirty(track);
            sessions.EditorSetTutorial(track);
            EditorUtility.SetDirty(sessions);
            AssetDatabase.SaveAssets();

            float seconds = EdgePalsWorldContent.EstimateSeconds(plan.FinishDistance, config);
            Debug.Log("[EdgePals] Puppy School built: seed " + (chosen < 0 ? FirstSeed : chosen) + ", " + plan.Segments.Count +
                      " segments, " + plan.FinishDistance.ToString("0") + "m, ~" + seconds.ToString("0") + "s, " +
                      plan.Rows.Count + " obstacle rows.");
        }

        /// <summary>
        /// True when, within the first eight rows, the centre lane meets a jump, a slide and a
        /// blocked lane - so whatever lane the child is in, each lesson comes up early.
        /// </summary>
        public static bool TeachesEverything(IReadOnlyList<ObstacleRow> rows, TrackConfig config)
        {
            bool jump = false, slide = false, blocked = false;
            int count = Mathf.Min(rows.Count, 8);
            for (int i = 0; i < count; i++)
            {
                ObstacleRow row = rows[i];
                for (int lane = 0; lane < config.LaneCount; lane++)
                {
                    EvasionAction action = row.GetAction(lane);
                    jump |= action == EvasionAction.Jump;
                    slide |= action == EvasionAction.Slide;
                    blocked |= !row.IsLaneSafe(lane);
                }
            }

            return jump && slide && blocked;
        }
    }
}
