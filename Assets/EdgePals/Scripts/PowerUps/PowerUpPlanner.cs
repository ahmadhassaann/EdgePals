using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>One power-up bubble on the track.</summary>
    public struct PlannedPowerUp
    {
        public float Distance;
        public int Lane;
        public PowerUpDefinition Definition;
    }

    /// <summary>
    /// Places power-up bubbles on a planned track, deterministically from the track seed, so
    /// every racer (and every networked peer) sees the same bubbles in the same places.
    ///
    /// Rules, all checked again by <see cref="TrackValidator.ValidatePowerUps"/>:
    ///   - none on the opening segments;
    ///   - at most one per segment, rolled from the phase's density;
    ///   - in the middle of the widest gap between obstacle rows, which must be at least
    ///     <see cref="PowerUpCatalog.MinGapInReactions"/> reaction distances, so grabbing a
    ///     bubble never stacks onto a dodge;
    ///   - in a lane that is safe in the rows on both sides (preferring lanes needing no action);
    ///   - at least <see cref="PowerUpCatalog.MinRowsBetween"/> rows apart.
    /// </summary>
    public static class PowerUpPlanner
    {
        public static void Build(TrackPlan plan, TrackConfig config, TrackDefinition definition, PowerUpCatalog catalog,
            List<PlannedPowerUp> results)
        {
            results.Clear();
            if (plan == null || config == null || definition == null || catalog == null || catalog.PowerUps.Count == 0)
            {
                return;
            }

            IReadOnlyList<ObstacleRow> rows = plan.Rows;
            int seed = SeedUtility.Combine(definition.RandomSeed, SeedUtility.StableHash("powerups"));
            float minimumGap = catalog.MinGapInReactions * config.MinimumRowSpacing;
            int lastBubbleRow = -1000;

            for (int s = 0; s < plan.Segments.Count; s++)
            {
                PlannedSegment segment = plan.Segments[s];

                // One hashed seed per segment and decision: consecutive xorshift outputs are
                // correlated (a low chance roll biased the pick towards one power-up), and a
                // rule change in one segment never reshuffles the others.
                float roll = Roll(seed, s, 0);
                float laneRoll = Roll(seed, s, 1);
                float pickRoll = Roll(seed, s, 2);

                // Gateways stay clear: the world change is the show there.
                if (s < catalog.QuietSegmentsAtStart || segment.IsGateway)
                {
                    continue;
                }

                PowerUpDensity density = catalog.GetDensity(segment.Difficulty);
                if (density == null || roll >= density.chancePerSegment)
                {
                    continue;
                }

                float start = segment.StartDistance;
                float end = Mathf.Min(start + segment.Length, plan.FinishDistance - config.MinimumRowSpacing);

                // Widest gap between consecutive rows whose midpoint lies in this segment.
                // nextIndex == rows.Count means the gap runs on to the finish.
                int bestNext = -1;
                float bestGap = 0f;
                float bestMid = 0f;
                for (int next = 0; next <= rows.Count; next++)
                {
                    float from = next > 0 ? rows[next - 1].Distance : 0f;
                    float to = next < rows.Count ? rows[next].Distance : plan.FinishDistance;
                    float mid = (from + to) * 0.5f;
                    if (mid < start || mid >= end)
                    {
                        continue;
                    }

                    float gap = to - from;
                    if (gap > bestGap)
                    {
                        bestGap = gap;
                        bestNext = next;
                        bestMid = mid;
                    }
                }

                if (bestNext < 0 || bestGap < minimumGap || bestNext - lastBubbleRow < catalog.MinRowsBetween)
                {
                    continue;
                }

                ObstacleRow before = bestNext > 0 ? rows[bestNext - 1] : null;
                ObstacleRow after = bestNext < rows.Count ? rows[bestNext] : null;
                int lane = PickLane(before, after, config.LaneCount, laneRoll);
                if (lane < 0)
                {
                    continue;
                }

                PowerUpDefinition pick = PickPowerUp(catalog, density, pickRoll);
                if (pick == null)
                {
                    continue;
                }

                results.Add(new PlannedPowerUp { Distance = bestMid, Lane = lane, Definition = pick });
                lastBubbleRow = bestNext;
            }
        }

        private static float Roll(int seed, int segment, int purpose)
        {
            var random = new SeededRandom(SeedUtility.Combine(seed, segment, purpose));
            return random.NextFloat();
        }

        /// <summary>A lane safe in both neighbouring rows; lanes needing no action at all win.</summary>
        private static int PickLane(ObstacleRow before, ObstacleRow after, int laneCount, float roll)
        {
            int bestScore = -1;
            int candidates = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                int chosen = Mathf.Min(candidates - 1, Mathf.FloorToInt(roll * candidates));
                int seen = 0;
                for (int lane = 0; lane < laneCount; lane++)
                {
                    int score = LaneScore(before, lane) + LaneScore(after, lane);
                    if (score < 0)
                    {
                        continue;
                    }

                    if (pass == 0)
                    {
                        if (score > bestScore)
                        {
                            bestScore = score;
                            candidates = 1;
                        }
                        else if (score == bestScore)
                        {
                            candidates++;
                        }
                    }
                    else if (score == bestScore)
                    {
                        if (seen == chosen)
                        {
                            return lane;
                        }

                        seen++;
                    }
                }

                if (candidates == 0)
                {
                    return -1;
                }
            }

            return -1;
        }

        /// <summary>-100 unsafe, 1 safe with no action, 0 safe but needs a jump or slide.</summary>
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

        private static PowerUpDefinition PickPowerUp(PowerUpCatalog catalog, PowerUpDensity density, float roll)
        {
            IReadOnlyList<PowerUpDefinition> all = catalog.PowerUps;
            float total = 0f;
            for (int i = 0; i < all.Count; i++)
            {
                total += Weight(density, i, all[i]);
            }

            if (total <= 0f)
            {
                return null;
            }

            float target = roll * total;
            for (int i = 0; i < all.Count; i++)
            {
                float weight = Weight(density, i, all[i]);
                if (weight <= 0f)
                {
                    continue;
                }

                if (target < weight)
                {
                    return all[i];
                }

                target -= weight;
            }

            // Float rounding: the last valid entry.
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (Weight(density, i, all[i]) > 0f)
                {
                    return all[i];
                }
            }

            return null;
        }

        private static float Weight(PowerUpDensity density, int index, PowerUpDefinition definition)
        {
            if (definition == null)
            {
                return 0f;
            }

            float[] weights = density.weights;
            return weights != null && index < weights.Length ? Mathf.Max(0f, weights[index]) : 1f;
        }
    }
}
