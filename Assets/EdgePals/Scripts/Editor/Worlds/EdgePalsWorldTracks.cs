using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Worlds
{
    /// <summary>
    /// Every track the cups need (00_MASTER_PLAN.md section 3.1), P07: a single-world track per
    /// world, the two-world tracks of every cup round, and the Grand Tour through all five
    /// worlds. All seeded and validated; the build logs each one's estimated duration.
    ///
    /// | Cup              | Round 1 | Round 2          | Round 3         |
    /// |------------------|---------|------------------|-----------------|
    /// | Sunny Cup        | Meadow  | Meadow -> River  | River -> Meadow |
    /// | Splash Cup       | River   | River -> Snow    | Snow -> Meadow  |
    /// | Frost Cup        | Snow    | Snow -> Desert   | Desert -> Snow  |
    /// | Sand Cup         | Desert  | Desert -> Volcano| Volcano -> Desert|
    /// | Fire and Ice Cup | Volcano | Volcano -> Snow  | Grand Tour      |
    /// </summary>
    internal static class EdgePalsWorldTracks
    {
        public const string TrackFolder = "Assets/EdgePals/Data/Tracks";
        public const string CatalogPath = TrackFolder + "/TrackCatalog.asset";
        public const string GrandTourPath = TrackFolder + "/Track_GrandTour_01.asset";

        /// <summary>Builds every multi-world track and the catalog (which also lists Track01 and Sunny Splash).</summary>
        public static List<TrackDefinition> BuildAll(WorldTheme meadow, WorldTheme river, WorldTheme snow, WorldTheme desert,
            WorldTheme volcano, TrackDefinition track01, TrackDefinition sunnySplash)
        {
            var tracks = new List<TrackDefinition>();
            if (track01 != null)
            {
                tracks.Add(track01);
            }

            if (sunnySplash != null)
            {
                tracks.Add(sunnySplash);
            }

            // Single-world tracks: round 1 of each cup.
            tracks.Add(Single("Meadow", "Meadow Dash", meadow, 701));
            tracks.Add(Single("River", "Riverside Run", river, 702));
            tracks.Add(Single("Snow", "Frosty Trail", snow, 703));
            tracks.Add(Single("Desert", "Pyramid Path", desert, 704));
            tracks.Add(Single("Volcano", "Glow Valley", volcano, 705));

            // Two-world tracks: rounds 2 and 3.
            tracks.Add(Pair("Meadow", "River", "Splash Ahead", meadow, river, 711));
            tracks.Add(Pair("River", "Meadow", "Home by the Meadow", river, meadow, 712));
            tracks.Add(Pair("River", "Snow", "Into the Frost", river, snow, 713));
            tracks.Add(Pair("Snow", "Meadow", "Spring Thaw", snow, meadow, 714));
            tracks.Add(Pair("Snow", "Desert", "Snow to Sand", snow, desert, 715));
            tracks.Add(Pair("Desert", "Snow", "Sand to Snow", desert, snow, 716));
            tracks.Add(Pair("Desert", "Volcano", "Sunset Glow", desert, volcano, 717));
            tracks.Add(Pair("Volcano", "Desert", "Warm Winds", volcano, desert, 718));
            tracks.Add(Pair("Volcano", "Snow", "Fire and Ice", volcano, snow, 719));

            tracks.Add(GrandTour(meadow, river, snow, desert, volcano));

            var catalog = WorldBuildContext.GetOrCreate<TrackCatalog>(CatalogPath);
            catalog.EditorSet(tracks);
            EditorUtility.SetDirty(catalog);
            return tracks;
        }

        /// <summary>One world, the full difficulty curve: 28 segments, about 860 m (~80 s).</summary>
        private static TrackDefinition Single(string world, string name, WorldTheme theme, int seed)
        {
            return Save("Track_" + world + "_01", world.ToLowerInvariant() + "_01", name, seed, new List<WorldLeg>
            {
                Leg(theme, Phase("Warm-up", SegmentDifficulty.VeryEasy, 3), Phase("Getting Going", SegmentDifficulty.Easy, 8),
                    Phase("Busy Bit", SegmentDifficulty.Moderate, 9), Phase("Big Finish", SegmentDifficulty.Exciting, 8))
            });
        }

        /// <summary>Two worlds joined by the second world's gateway: 14 + 1 + 13 segments, about 860 m (~80 s).</summary>
        private static TrackDefinition Pair(string a, string b, string name, WorldTheme first, WorldTheme second, int seed)
        {
            return Save("Track_" + a + "_" + b + "_01", a.ToLowerInvariant() + "_" + b.ToLowerInvariant() + "_01", name, seed, new List<WorldLeg>
            {
                Leg(first, Phase("Warm-up", SegmentDifficulty.VeryEasy, 3), Phase("Getting Going", SegmentDifficulty.Easy, 7),
                    Phase("Busy Bit", SegmentDifficulty.Moderate, 4)),
                Leg(second, Phase("New World", SegmentDifficulty.Moderate, 5), Phase("Big Finish", SegmentDifficulty.Exciting, 8))
            });
        }

        /// <summary>All five worlds in unlock order: 50 segments and 4 gateways, about 1640 m (~150 s).</summary>
        private static TrackDefinition GrandTour(WorldTheme meadow, WorldTheme river, WorldTheme snow, WorldTheme desert, WorldTheme volcano)
        {
            return Save("Track_GrandTour_01", "grand_tour_01", "Grand Tour", 750, new List<WorldLeg>
            {
                Leg(meadow, Phase("Warm-up", SegmentDifficulty.VeryEasy, 3), Phase("Meadow", SegmentDifficulty.Easy, 7)),
                Leg(river, Phase("River", SegmentDifficulty.Easy, 3), Phase("Splashy", SegmentDifficulty.Moderate, 7)),
                Leg(snow, Phase("Frosty Peaks", SegmentDifficulty.Moderate, 10)),
                Leg(desert, Phase("Golden Desert", SegmentDifficulty.Moderate, 4), Phase("Dunes", SegmentDifficulty.Exciting, 6)),
                Leg(volcano, Phase("Glow Volcano", SegmentDifficulty.Exciting, 10))
            });
        }

        private static WorldLeg Leg(WorldTheme world, params RacePhase[] phases)
        {
            return new WorldLeg { world = world, phases = new List<RacePhase>(phases) };
        }

        private static RacePhase Phase(string name, SegmentDifficulty difficulty, int segments)
        {
            return new RacePhase { phaseName = name, difficulty = difficulty, segmentCount = segments, checkpointAtStart = true };
        }

        private static TrackDefinition Save(string fileName, string id, string name, int seed, List<WorldLeg> legs)
        {
            var track = WorldBuildContext.GetOrCreate<TrackDefinition>(TrackFolder + "/" + fileName + ".asset");
            track.SetLegs(id, name, 20261000 + seed, legs);
            EditorUtility.SetDirty(track);
            return track;
        }

        /// <summary>Validates every track in the list (segments, gateways and seams) and logs each duration estimate.</summary>
        public static int ValidateAndLog(IReadOnlyList<TrackDefinition> tracks, TrackConfig config, TrackSegmentLibrary fallback,
            List<ValidationIssue> issues)
        {
            var report = new System.Text.StringBuilder("[EdgePals] Tracks:");
            int errors = 0;
            foreach (TrackDefinition track in tracks)
            {
                if (track == null)
                {
                    continue;
                }

                TrackPlan plan = TrackPlan.Build(track, fallback);
                var trackIssues = new List<ValidationIssue>();
                bool ok = plan.Validate(config, trackIssues);
                issues.AddRange(trackIssues);
                if (!ok)
                {
                    errors++;
                }

                float seconds = EdgePalsWorldContent.EstimateSeconds(plan.FinishDistance, config);
                report.Append("\n  ").Append(track.name).Append(" '").Append(track.DisplayName).Append("': ")
                      .Append(plan.Segments.Count).Append(" segments, ").Append(plan.WorldTransitions.Count).Append(" gateways, ")
                      .Append(plan.FinishDistance.ToString("0")).Append("m, ~").Append(seconds.ToString("0")).Append("s")
                      .Append(ok ? string.Empty : "  ** VALIDATION ERRORS **");
            }

            Debug.Log(report.ToString());
            return errors;
        }
    }
}
