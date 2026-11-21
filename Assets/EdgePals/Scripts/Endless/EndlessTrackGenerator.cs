using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Utilities;
using EdgePals.Worlds;
using UnityEngine;

namespace EdgePals.Endless
{
    /// <summary>
    /// Plans an Endless Adventure run (P08): validated segments chained seam by seam, a new
    /// world through its gateway about every 45 s, difficulty rising with time. Seeded per run.
    ///
    /// The whole horizon (20 minutes by default, far beyond any real run) is planned when the
    /// race is prepared, so the run itself never plans, validates or grows a list - it streams a
    /// plan like any other race, allocation-free. Only segment pairs whose seam passes the
    /// track validator are ever placed next to each other.
    /// </summary>
    public static class EndlessTrackGenerator
    {
        /// <summary>Builds the run. Never returns null; logs and returns what it could plan.</summary>
        public static TrackPlan Build(TrackDefinition definition, TrackConfig config, int seed)
        {
            var plan = new TrackPlan();
            IReadOnlyList<WorldLeg> rotation = definition.Legs;
            if (config == null || rotation == null || rotation.Count == 0)
            {
                GameLog.Error("Endless track '" + (definition != null ? definition.DisplayName : "?") + "' needs a TrackConfig and at least one world leg.");
                return plan;
            }

            var random = new System.Random(SeedUtility.Combine(seed, SeedUtility.StableHash("endless")));
            var seams = new SeamCache(config);
            var candidates = new List<GameObject>(8);

            float baseSpeed = config.BaseForwardSpeed;
            float horizon = definition.EndlessHorizonSeconds;
            int estimate = Mathf.CeilToInt(horizon * config.MaxForwardSpeed / 30f) + 64;
            plan.Reserve(estimate);

            float cursor = definition.LeadInLength;
            float seconds = 0f;
            TrackSegmentAuthoring previous = null;
            WorldTheme previousWorld = null;
            int legIndex = 0;
            int segmentIndex = 0;

            while (seconds < horizon)
            {
                WorldTheme world = rotation[legIndex % rotation.Count].world;
                if (world == null || world.SegmentLibrary == null)
                {
                    legIndex++;
                    if (legIndex > rotation.Count * 4 && plan.Segments.Count == 0)
                    {
                        break;
                    }

                    continue;
                }

                plan.AppendLegWorld(world);
                if (legIndex > 0)
                {
                    float before = cursor;
                    plan.AppendGateway(definition, previousWorld, world, legIndex, ref cursor);
                    seconds += (cursor - before) / SpeedAt(seconds, baseSpeed, config, definition);
                    previous = null;
                }

                float legStart = seconds;
                bool first = true;
                while (seconds - legStart < definition.EndlessWorldSeconds && seconds < horizon)
                {
                    SegmentDifficulty difficulty = DifficultyAt(seconds, segmentIndex, random);
                    TrackSegmentAuthoring next = Pick(world.SegmentLibrary, difficulty, previous, seams, random, candidates);
                    if (next == null)
                    {
                        break;
                    }

                    plan.AppendSegment(new PlannedSegment
                    {
                        Prefab = next.gameObject,
                        Authoring = next,
                        StartDistance = cursor,
                        PhaseIndex = legIndex,
                        Difficulty = difficulty,
                        World = world,
                        LegIndex = legIndex
                    }, first);

                    cursor += next.Length;
                    seconds += next.Length / SpeedAt(seconds, baseSpeed, config, definition);
                    previous = next;
                    first = false;
                    segmentIndex++;
                }

                previousWorld = world;
                legIndex++;
            }

            plan.SetLength(cursor, definition.RunOutLength);
            return plan;
        }

        /// <summary>The Endless speed ramp at a given time (the same rule RaceDirector applies).</summary>
        public static float SpeedAt(float seconds, float baseSpeed, TrackConfig config, TrackDefinition definition)
        {
            int steps = Mathf.FloorToInt(seconds / Mathf.Max(1f, definition.EndlessRampEverySeconds));
            return Mathf.Max(1f, Mathf.Min(baseSpeed * (1f + steps * definition.EndlessRampPercent * 0.01f), config.MaxForwardSpeed));
        }

        /// <summary>A gentle start, then Easy, then Moderate, then a Moderate/Exciting mix.</summary>
        private static SegmentDifficulty DifficultyAt(float seconds, int index, System.Random random)
        {
            if (index < 3)
            {
                return SegmentDifficulty.VeryEasy;
            }

            if (seconds < 60f)
            {
                return SegmentDifficulty.Easy;
            }

            if (seconds < 150f)
            {
                return SegmentDifficulty.Moderate;
            }

            return random.NextDouble() < 0.5 ? SegmentDifficulty.Moderate : SegmentDifficulty.Exciting;
        }

        /// <summary>
        /// A segment of the wanted difficulty whose seam with <paramref name="previous"/> validates;
        /// failing that, any easier one that does. Candidates are tried in a seeded random order.
        /// </summary>
        private static TrackSegmentAuthoring Pick(TrackSegmentLibrary library, SegmentDifficulty difficulty,
            TrackSegmentAuthoring previous, SeamCache seams, System.Random random, List<GameObject> candidates)
        {
            for (int d = (int)difficulty; d >= 0; d--)
            {
                library.GetSegmentsOfDifficulty((SegmentDifficulty)d, candidates);
                int count = candidates.Count;
                if (count == 0)
                {
                    continue;
                }

                int offset = random.Next(count);
                for (int i = 0; i < count; i++)
                {
                    var authoring = candidates[(offset + i) % count].GetComponent<TrackSegmentAuthoring>();
                    if (authoring != null && (previous == null || seams.Fits(previous, authoring)))
                    {
                        return authoring;
                    }
                }
            }

            return null;
        }

        /// <summary>Remembers which ordered segment pairs pass the validator at their seam.</summary>
        private sealed class SeamCache
        {
            private readonly TrackConfig _config;
            private readonly Dictionary<long, bool> _fits = new Dictionary<long, bool>(128);
            private readonly List<TrackSegmentAuthoring> _pair = new List<TrackSegmentAuthoring>(2);
            private readonly List<ValidationIssue> _issues = new List<ValidationIssue>(8);

            public SeamCache(TrackConfig config)
            {
                _config = config;
            }

            public bool Fits(TrackSegmentAuthoring a, TrackSegmentAuthoring b)
            {
                long key = ((long)a.GetInstanceID() << 32) ^ (uint)b.GetInstanceID();
                if (_fits.TryGetValue(key, out bool fits))
                {
                    return fits;
                }

                _pair.Clear();
                _pair.Add(a);
                _pair.Add(b);
                _issues.Clear();
                TrackValidator.ValidateSequence(_pair, _config, _issues);
                fits = TrackValidator.HasNoErrors(_issues);
                _fits[key] = fits;
                return fits;
            }
        }
    }
}
