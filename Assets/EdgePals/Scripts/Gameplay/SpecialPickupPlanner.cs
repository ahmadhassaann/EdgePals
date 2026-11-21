using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>P12 pickups that feed progression rather than the race.</summary>
    public enum SpecialPickupKind
    {
        GoldenPaw = 0,
        Letter = 1
    }

    /// <summary>One golden paw or letter on the track.</summary>
    public struct PlannedSpecial
    {
        public float Distance;
        public int Lane;
        public SpecialPickupKind Kind;

        /// <summary>Paw index on the track (0, 1) or letter index (0 P, 1 A, 2 W, 3 S).</summary>
        public int Index;
    }

    /// <summary>
    /// Places golden paws (P12, a fixed number per track) and at most one hunt letter,
    /// deterministically from the track seed, in fair spots - checked again by
    /// <see cref="TrackValidator.ValidateSpecialPickups"/>:
    ///   - in the middle of a gap between obstacle rows at least two reaction distances long;
    ///   - in a lane that is safe in the rows on both sides (preferring lanes needing no action,
    ///     then the side lanes, so a paw feels "found" without ever needing a risky move);
    ///   - away from power-up bubbles and from each other;
    ///   - paws spread over the track (one per part), never in the first or last tenth.
    /// The same spots are planned whether or not a paw was already found, so a track always
    /// validates the same way; already-found paws are simply not spawned.
    /// </summary>
    public static class SpecialPickupPlanner
    {
        private struct Gap
        {
            public float Mid;
            public ObstacleRow Before;
            public ObstacleRow After;
        }

        private static readonly List<Gap> Gaps = new List<Gap>(64);

        public static void Build(TrackPlan plan, TrackConfig config, TrackDefinition definition,
            IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> bubbles, int pawCount, int letter, List<PlannedSpecial> results)
        {
            results.Clear();
            if (plan == null || config == null || definition == null || plan.FinishDistance <= 0f)
            {
                return;
            }

            CollectGaps(plan, config);
            int seed = SeedUtility.Combine(definition.RandomSeed, SeedUtility.StableHash("goldenpaws"));
            float finish = plan.FinishDistance;
            float from = finish * 0.1f;
            float span = finish * 0.8f;
            for (int p = 0; p < pawCount; p++)
            {
                float regionStart = from + span * p / pawCount;
                float regionEnd = from + span * (p + 1) / pawCount;
                TryPlace(config, bubbles, results, SpecialPickupKind.GoldenPaw, p, regionStart, regionEnd, SeedUtility.Combine(seed, p));
            }

            if (letter >= 0 && letter < 4)
            {
                TryPlace(config, bubbles, results, SpecialPickupKind.Letter, letter, from, from + span,
                    SeedUtility.Combine(seed, SeedUtility.StableHash("letter")));
            }

            results.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        }

        private static void CollectGaps(TrackPlan plan, TrackConfig config)
        {
            Gaps.Clear();
            IReadOnlyList<ObstacleRow> rows = plan.Rows;
            float minimumGap = config.MinimumRowSpacing * 2f;
            for (int next = 0; next <= rows.Count; next++)
            {
                float from = next > 0 ? rows[next - 1].Distance : 0f;
                float to = next < rows.Count ? rows[next].Distance : plan.FinishDistance;
                if (to - from >= minimumGap)
                {
                    Gaps.Add(new Gap
                    {
                        Mid = (from + to) * 0.5f,
                        Before = next > 0 ? rows[next - 1] : null,
                        After = next < rows.Count ? rows[next] : null
                    });
                }
            }
        }

        private static void TryPlace(TrackConfig config, IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> bubbles,
            List<PlannedSpecial> results, SpecialPickupKind kind, int index, float regionStart, float regionEnd, int seed)
        {
            int candidates = 0;
            for (int g = 0; g < Gaps.Count; g++)
            {
                candidates += Usable(Gaps[g], config, bubbles, results, regionStart, regionEnd) ? 1 : 0;
            }

            if (candidates == 0)
            {
                return;
            }

            var random = new SeededRandom(seed);
            int chosen = random.Range(0, candidates);
            for (int g = 0; g < Gaps.Count; g++)
            {
                Gap gap = Gaps[g];
                if (!Usable(gap, config, bubbles, results, regionStart, regionEnd))
                {
                    continue;
                }

                if (chosen-- > 0)
                {
                    continue;
                }

                int lane = PickLane(gap, config.LaneCount);
                if (lane >= 0)
                {
                    results.Add(new PlannedSpecial { Distance = gap.Mid, Lane = lane, Kind = kind, Index = index });
                }

                return;
            }
        }

        private static bool Usable(Gap gap, TrackConfig config, IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> bubbles,
            List<PlannedSpecial> placed, float regionStart, float regionEnd)
        {
            if (gap.Mid < regionStart || gap.Mid >= regionEnd || PickLane(gap, config.LaneCount) < 0)
            {
                return false;
            }

            float keepAway = config.MinimumRowSpacing;
            if (bubbles != null)
            {
                for (int b = 0; b < bubbles.Count; b++)
                {
                    if (Mathf.Abs(bubbles[b].Distance - gap.Mid) < keepAway)
                    {
                        return false;
                    }
                }
            }

            for (int s = 0; s < placed.Count; s++)
            {
                if (Mathf.Abs(placed[s].Distance - gap.Mid) < keepAway)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Safe in both neighbouring rows; no-action lanes first, then side lanes; -1 if none.</summary>
        private static int PickLane(Gap gap, int laneCount)
        {
            int best = -1;
            int bestScore = int.MinValue;
            int centre = laneCount / 2;
            for (int lane = 0; lane < laneCount; lane++)
            {
                int score = LaneScore(gap.Before, lane) + LaneScore(gap.After, lane);
                if (score < 0)
                {
                    continue;
                }

                score = score * 10 + Mathf.Abs(lane - centre);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = lane;
                }
            }

            return best;
        }

        private static int LaneScore(ObstacleRow row, int lane)
        {
            if (row == null)
            {
                return 1;
            }

            if (lane >= row.LaneActions.Length || !row.IsLaneSafe(lane))
            {
                return -100;
            }

            return row.GetAction(lane) == EvasionAction.None ? 1 : 0;
        }
    }
}
