using System.Collections.Generic;
using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>How serious a validation finding is.</summary>
    public enum ValidationSeverity
    {
        /// <summary>Worth knowing, but the track is playable.</summary>
        Info = 0,

        /// <summary>Playable, but likely to feel unfair or sloppy.</summary>
        Warning = 1,

        /// <summary>The track cannot be completed. This must never ship.</summary>
        Error = 2
    }

    /// <summary>A single validation finding.</summary>
    public readonly struct ValidationIssue
    {
        public readonly ValidationSeverity Severity;
        public readonly string Context;
        public readonly string Message;

        public ValidationIssue(ValidationSeverity severity, string context, string message)
        {
            Severity = severity;
            Context = context;
            Message = message;
        }

        public override string ToString()
        {
            return Severity.ToString().ToUpperInvariant() + "  [" + Context + "] " + Message;
        }
    }

    /// <summary>
    /// One group of obstacles the racer meets at effectively the same moment.
    /// Rows are the unit every solvability rule works on.
    /// </summary>
    public sealed class ObstacleRow
    {
        /// <summary>Distance from the start of the whole track, in metres.</summary>
        public float Distance;

        /// <summary>Which segment this row came from, for readable error messages.</summary>
        public string SourceName = string.Empty;

        public readonly EvasionAction[] LaneActions;
        public readonly bool[] LaneImpossible;

        public ObstacleRow(int laneCount)
        {
            LaneActions = new EvasionAction[laneCount];
            LaneImpossible = new bool[laneCount];
        }

        /// <summary>
        /// True when a racer can be in this lane and survive.
        /// ChangeLane and Timing both mean "do not be here": a crate cannot be passed, and a
        /// moving toy is genuinely occupying its arrival lane at the moment of arrival.
        /// </summary>
        public bool IsLaneSafe(int lane)
        {
            return !LaneImpossible[lane]
                   && LaneActions[lane] != EvasionAction.ChangeLane
                   && LaneActions[lane] != EvasionAction.Timing;
        }

        public bool HasAnySafeLane()
        {
            for (int lane = 0; lane < LaneActions.Length; lane++)
            {
                if (IsLaneSafe(lane))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>What the racer must do to stay in this lane.</summary>
        public EvasionAction GetAction(int lane)
        {
            return LaneActions[lane];
        }

        public string DescribeLanes()
        {
            var builder = new System.Text.StringBuilder();
            for (int lane = 0; lane < LaneActions.Length; lane++)
            {
                if (lane > 0)
                {
                    builder.Append(" | ");
                }

                builder.Append("L").Append(lane).Append(':');
                builder.Append(LaneImpossible[lane] ? "CONFLICT" : LaneActions[lane].ToString());
            }

            return builder.ToString();
        }
    }

    /// <summary>
    /// Proves that a track can actually be completed.
    ///
    /// The important rule is not "is each row survivable" but "is there a route through all
    /// of them". Those are different questions: two rows can each be perfectly fair and still
    /// be impossible together, if the only safe lane in the second one is too far from the
    /// only safe lane in the first to reach in the distance available.
    ///
    /// So the core check is a walk forward through every row, carrying the set of lanes the
    /// racer could still be in. A lane survives into the next row only if:
    ///   - it is safe there, and
    ///   - it is close enough to a currently reachable lane to cross in the gap, and
    ///   - the gap is long enough to recover from whatever the previous lane demanded.
    /// If that set ever empties, the track is impossible, and the report names the exact row.
    ///
    /// This lives in the runtime assembly on purpose: <see cref="RaceDirector"/> runs it at
    /// startup, so a broken track is caught on device too, not only in the editor.
    /// </summary>
    public static class TrackValidator
    {
        /// <summary>
        /// Builds the obstacle rows for an ordered track without validating anything.
        ///
        /// The AI competitors navigate from exactly these rows, which is the point: the
        /// rival pets read the same structure the validator proved solvable, so an AI can
        /// never be handed a situation the track guarantees does not exist.
        /// </summary>
        /// <param name="issues">Optional. Pass null to build rows without reporting.</param>
        public static void BuildRows(
            IReadOnlyList<TrackSegmentAuthoring> orderedSegments,
            TrackConfig config,
            List<ObstacleRow> rows,
            List<ValidationIssue> issues)
        {
            if (orderedSegments == null || config == null || rows == null)
            {
                return;
            }

            rows.Clear();
            float segmentStart = 0f;

            for (int i = 0; i < orderedSegments.Count; i++)
            {
                TrackSegmentAuthoring segment = orderedSegments[i];
                if (segment == null)
                {
                    continue;
                }

                AppendRows(segment, config, segmentStart, rows, issues);
                segmentStart += segment.Length;
            }
        }

        /// <summary>
        /// Validates one segment on its own. Useful while authoring, but a clean segment is
        /// not a guarantee: only <see cref="ValidateSequence"/> sees the seams between them.
        /// </summary>
        public static void ValidateSegment(
            TrackSegmentAuthoring segment,
            TrackConfig config,
            List<ValidationIssue> issues)
        {
            if (segment == null || config == null || issues == null)
            {
                return;
            }

            string context = segment.SegmentName;

            ValidatePlacementBounds(segment, config, context, issues);
            ValidateCollectibles(segment, config, context, issues);
            ValidateEdgeClearance(segment, config, context, issues);

            var rows = new List<ObstacleRow>();
            AppendRows(segment, config, 0f, rows, issues);
            ValidateRows(rows, config, context, issues);
        }

        /// <summary>
        /// Validates a whole ordered track, seams included. This is the check that matters:
        /// it is what <see cref="RaceDirector"/> runs before letting a race start.
        /// </summary>
        public static void ValidateSequence(
            IReadOnlyList<TrackSegmentAuthoring> orderedSegments,
            TrackConfig config,
            List<ValidationIssue> issues)
        {
            if (orderedSegments == null || config == null || issues == null)
            {
                return;
            }

            var rows = new List<ObstacleRow>(orderedSegments.Count * 3);
            float segmentStart = 0f;

            for (int i = 0; i < orderedSegments.Count; i++)
            {
                TrackSegmentAuthoring segment = orderedSegments[i];
                if (segment == null)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error, "Track", "Segment " + i + " is null."));
                    continue;
                }

                string context = segment.SegmentName;
                ValidatePlacementBounds(segment, config, context, issues);
                ValidateCollectibles(segment, config, context, issues);
                ValidateEdgeClearance(segment, config, context, issues);

                AppendRows(segment, config, segmentStart, rows, issues);
                segmentStart += segment.Length;
            }

            ValidateRows(rows, config, "Track", issues);
        }

        // -----------------------------------------------------------------
        // Row construction
        // -----------------------------------------------------------------

        /// <summary>
        /// Groups a segment's obstacles into rows and records, per lane, what the racer must do.
        /// Two different demands in one lane at the same moment mark that lane impossible,
        /// because the racer cannot jump and slide at once.
        /// </summary>
        private static void AppendRows(
            TrackSegmentAuthoring segment,
            TrackConfig config,
            float segmentStart,
            List<ObstacleRow> rows,
            List<ValidationIssue> issues)
        {
            IReadOnlyList<ObstaclePlacement> obstacles = segment.Obstacles;

            var sorted = new List<ObstaclePlacement>(obstacles.Count);
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstaclePlacement placement = obstacles[i];

                // Rows are built from the lane the obstacle actually occupies on arrival,
                // which differs from the spawn lane for a drifting toy.
                if (placement.IsValid && config.IsValidLane(placement.GetEffectiveLane()))
                {
                    sorted.Add(placement);
                }
            }

            sorted.Sort((a, b) => a.distanceAlongSegment.CompareTo(b.distanceAlongSegment));

            ObstacleRow current = null;
            foreach (ObstaclePlacement placement in sorted)
            {
                float worldDistance = segmentStart + placement.distanceAlongSegment;
                int effectiveLane = placement.GetEffectiveLane();

                if (current == null || worldDistance - current.Distance > config.RowGroupingTolerance)
                {
                    current = new ObstacleRow(config.LaneCount)
                    {
                        Distance = worldDistance,
                        SourceName = segment.SegmentName
                    };
                    rows.Add(current);
                }

                EvasionAction incoming = placement.definition.EvasionAction;
                EvasionAction existing = current.LaneActions[effectiveLane];

                if (existing != EvasionAction.None && existing != incoming)
                {
                    current.LaneImpossible[effectiveLane] = true;
                    issues?.Add(new ValidationIssue(
                        ValidationSeverity.Error, segment.SegmentName,
                        "Lane " + effectiveLane + " at " + placement.distanceAlongSegment.ToString("0.0") +
                        "m demands both " + existing + " and " + incoming +
                        " at once. The racer cannot do both."));
                }

                current.LaneActions[effectiveLane] = incoming;
            }
        }

        // -----------------------------------------------------------------
        // Solvability
        // -----------------------------------------------------------------

        private static void ValidateRows(
            List<ObstacleRow> rows, TrackConfig config, string context, List<ValidationIssue> issues)
        {
            if (rows.Count == 0)
            {
                return;
            }

            ValidateEveryRowHasASafeLane(rows, config, context, issues);
            ValidateRouteExists(rows, config, context, issues);
        }

        /// <summary>The cheap check: a row with no safe lane is impossible on its own.</summary>
        private static void ValidateEveryRowHasASafeLane(
            List<ObstacleRow> rows, TrackConfig config, string context, List<ValidationIssue> issues)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                ObstacleRow row = rows[i];
                if (row.HasAnySafeLane())
                {
                    continue;
                }

                issues.Add(new ValidationIssue(
                    ValidationSeverity.Error, row.SourceName,
                    "IMPOSSIBLE ROW at " + row.Distance.ToString("0.0") +
                    "m: every lane is blocked (" + row.DescribeLanes() +
                    "). At least one lane must be clear, jumpable, slideable or timeable."));
            }
        }

        /// <summary>
        /// Walks the rows carrying the set of lanes the racer could still be in, and reports
        /// the first row the route cannot reach.
        /// </summary>
        private static void ValidateRouteExists(
            List<ObstacleRow> rows, TrackConfig config, string context, List<ValidationIssue> issues)
        {
            int laneCount = config.LaneCount;
            var reachable = new bool[laneCount];
            var next = new bool[laneCount];

            // The racer starts in the centre lane, but the lead-in before the first row is
            // long enough to reach any lane, so every safe lane of row 0 is a valid opening.
            ObstacleRow first = rows[0];
            bool anyOpen = false;
            for (int lane = 0; lane < laneCount; lane++)
            {
                reachable[lane] = first.IsLaneSafe(lane);
                anyOpen |= reachable[lane];
            }

            if (!anyOpen)
            {
                // Already reported by the per-row check.
                return;
            }

            for (int i = 1; i < rows.Count; i++)
            {
                ObstacleRow previous = rows[i - 1];
                ObstacleRow row = rows[i];
                float gap = row.Distance - previous.Distance;
                int crossableLanes = config.GetReachableLaneChanges(gap);

                for (int lane = 0; lane < laneCount; lane++)
                {
                    next[lane] = false;
                }

                bool anyReachable = false;

                for (int from = 0; from < laneCount; from++)
                {
                    if (!reachable[from])
                    {
                        continue;
                    }

                    for (int to = 0; to < laneCount; to++)
                    {
                        if (!row.IsLaneSafe(to))
                        {
                            continue;
                        }

                        int laneDelta = Mathf.Abs(to - from);
                        if (laneDelta > crossableLanes)
                        {
                            continue;
                        }

                        // Recovery only matters if the racer has to DO something at the next
                        // row. Coasting straight through a clear lane needs no recovery, and
                        // recovery is judged by what this particular lane demanded, not by the
                        // hardest thing anywhere in the previous row.
                        bool needsNewAction = laneDelta > 0 || row.LaneActions[to] != EvasionAction.None;
                        if (needsNewAction && gap < config.GetRequiredSpacingAfter(previous.LaneActions[from]))
                        {
                            continue;
                        }

                        next[to] = true;
                        anyReachable = true;
                    }
                }

                if (!anyReachable)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error, row.SourceName,
                        "NO ROUTE to the row at " + row.Distance.ToString("0.0") + "m (" +
                        row.DescribeLanes() + "). It is " + gap.ToString("0.0") +
                        "m after the row at " + previous.Distance.ToString("0.0") +
                        "m, which allows " + crossableLanes +
                        " lane change(s) at top speed. Move the rows further apart, or open " +
                        "up a lane that lines up with a safe lane in the previous row."));
                    return;
                }

                bool[] swap = reachable;
                reachable = next;
                next = swap;

                // Flag a legal but narrow moment. This is not a problem by itself - two crates
                // funnelling into the middle lane is a fine, readable Easy obstacle - but it
                // is worth knowing where the track offers no margin.
                int openLanes = 0;
                for (int lane = 0; lane < laneCount; lane++)
                {
                    if (reachable[lane])
                    {
                        openLanes++;
                    }
                }

                if (openLanes == 1)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Info, row.SourceName,
                        "Row at " + row.Distance.ToString("0.0") +
                        "m leaves exactly one viable lane. Solvable, but make sure it reads " +
                        "clearly at speed."));
                }
            }
        }

        // -----------------------------------------------------------------
        // Placement sanity
        // -----------------------------------------------------------------

        private static void ValidatePlacementBounds(
            TrackSegmentAuthoring segment, TrackConfig config, string context, List<ValidationIssue> issues)
        {
            IReadOnlyList<ObstaclePlacement> obstacles = segment.Obstacles;
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstaclePlacement placement = obstacles[i];

                if (!placement.IsValid)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error, context,
                        "Obstacle " + i + " has no ObstacleDefinition assigned."));
                    continue;
                }

                if (!config.IsValidLane(placement.lane))
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error, context,
                        "Obstacle " + i + " (" + placement.definition.DisplayName + ") is in lane " +
                        placement.lane + ", but the track has lanes 0.." + (config.LaneCount - 1) + "."));
                }

                if (placement.distanceAlongSegment < 0f || placement.distanceAlongSegment > segment.Length)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error, context,
                        "Obstacle " + i + " sits at " + placement.distanceAlongSegment.ToString("0.0") +
                        "m, outside the segment (0.." + segment.Length.ToString("0.0") + "m)."));
                }
            }

            IReadOnlyList<CollectiblePlacement> collectibles = segment.Collectibles;
            for (int i = 0; i < collectibles.Count; i++)
            {
                CollectiblePlacement placement = collectibles[i];

                if (!placement.IsValid)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error, context,
                        "Collectible run " + i + " has no CollectibleDefinition assigned."));
                    continue;
                }

                if (!config.IsValidLane(placement.lane))
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Error, context,
                        "Collectible run " + i + " is in lane " + placement.lane + "."));
                }

                if (placement.GetEndDistance() > segment.Length)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Warning, context,
                        "Collectible run " + i + " ends at " + placement.GetEndDistance().ToString("0.0") +
                        "m, past the end of the segment. The overflow will be clipped."));
                }
            }
        }

        /// <summary>
        /// A collectible the player cannot reach is a lie, so these are errors when the lane
        /// is unreachable and warnings when the item is merely buried in solid geometry.
        /// A coin under a tunnel or a star above a barrier is deliberate and stays legal.
        /// </summary>
        private static void ValidateCollectibles(
            TrackSegmentAuthoring segment, TrackConfig config, string context, List<ValidationIssue> issues)
        {
            IReadOnlyList<CollectiblePlacement> collectibles = segment.Collectibles;
            IReadOnlyList<ObstaclePlacement> obstacles = segment.Obstacles;

            for (int c = 0; c < collectibles.Count; c++)
            {
                CollectiblePlacement collectible = collectibles[c];
                if (!collectible.IsValid)
                {
                    continue;
                }

                float height = collectible.GetHeight();

                for (int o = 0; o < obstacles.Count; o++)
                {
                    ObstaclePlacement obstacle = obstacles[o];
                    if (!obstacle.IsValid || obstacle.GetEffectiveLane() != collectible.lane)
                    {
                        continue;
                    }

                    bool laneIsUnreachable = !obstacle.definition.IsPassableInLane;
                    bool heightIsBlocked = obstacle.definition.IsHeightBlocked(height);

                    if (!laneIsUnreachable && !heightIsBlocked)
                    {
                        continue;
                    }

                    float halfLength = obstacle.definition.LengthAlongTrack * 0.5f;
                    float obstacleStart = obstacle.distanceAlongSegment - halfLength;
                    float obstacleEnd = obstacle.distanceAlongSegment + halfLength;

                    for (int item = 0; item < collectible.SafeCount; item++)
                    {
                        float z = collectible.distanceAlongSegment + item * collectible.SafeSpacing;
                        if (z < obstacleStart || z > obstacleEnd)
                        {
                            continue;
                        }

                        if (laneIsUnreachable)
                        {
                            issues.Add(new ValidationIssue(
                                ValidationSeverity.Error, context,
                                "Collectible run " + c + " puts an item at " + z.ToString("0.0") +
                                "m in lane " + obstacle.GetEffectiveLane() + ", behind " +
                                obstacle.definition.DisplayName +
                                ". That lane cannot be entered, so the item is unreachable."));
                        }
                        else
                        {
                            issues.Add(new ValidationIssue(
                                ValidationSeverity.Warning, context,
                                "Collectible run " + c + " has an item at " + z.ToString("0.0") +
                                "m, height " + height.ToString("0.00") + "m, inside the solid part of " +
                                obstacle.definition.DisplayName + " (blocked " +
                                obstacle.definition.BlockedLowHeight.ToString("0.00") + "m-" +
                                obstacle.definition.BlockedHighHeight.ToString("0.00") + "m)."));
                        }

                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Keeps the ends of a segment clear so any two segments can be joined without
        /// creating an unfair gap at the seam.
        /// </summary>
        private static void ValidateEdgeClearance(
            TrackSegmentAuthoring segment, TrackConfig config, string context, List<ValidationIssue> issues)
        {
            float clearance = config.SegmentEdgeClearance;
            if (clearance <= 0f)
            {
                return;
            }

            IReadOnlyList<ObstaclePlacement> obstacles = segment.Obstacles;
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstaclePlacement placement = obstacles[i];
                if (!placement.IsValid)
                {
                    continue;
                }

                if (placement.distanceAlongSegment < clearance ||
                    placement.distanceAlongSegment > segment.Length - clearance)
                {
                    issues.Add(new ValidationIssue(
                        ValidationSeverity.Warning, context,
                        "Obstacle " + i + " at " + placement.distanceAlongSegment.ToString("0.0") +
                        "m is inside the " + clearance.ToString("0.0") +
                        "m edge clearance, so segments may be unfair when joined."));
                }
            }
        }

        /// <summary>
        /// P05: power-up bubbles must never make a track harder. Each bubble must sit in a lane
        /// that is safe in the obstacle rows on both sides of it, and at least half a reaction
        /// distance from either row, so reaching for it never collides with a dodge.
        /// </summary>
        public static void ValidatePowerUps(IReadOnlyList<ObstacleRow> rows,
            IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> bubbles, TrackConfig config, List<ValidationIssue> issues)
        {
            float clearance = config.MinimumRowSpacing * 0.5f;
            for (int b = 0; b < bubbles.Count; b++)
            {
                EdgePals.PowerUps.PlannedPowerUp bubble = bubbles[b];
                string context = "PowerUp " + b + " at " + bubble.Distance.ToString("0.0") + "m";

                if (bubble.Definition == null)
                {
                    issues.Add(new ValidationIssue(ValidationSeverity.Error, context, "has no power-up definition."));
                    continue;
                }

                if (bubble.Lane < 0 || bubble.Lane >= config.LaneCount)
                {
                    issues.Add(new ValidationIssue(ValidationSeverity.Error, context, "is in lane " + bubble.Lane + ", which does not exist."));
                    continue;
                }

                if (b > 0 && bubble.Distance <= bubbles[b - 1].Distance)
                {
                    issues.Add(new ValidationIssue(ValidationSeverity.Error, context, "is out of distance order."));
                }

                ObstacleRow before = null;
                ObstacleRow after = null;
                for (int r = 0; r < rows.Count; r++)
                {
                    if (rows[r].Distance <= bubble.Distance)
                    {
                        before = rows[r];
                    }
                    else
                    {
                        after = rows[r];
                        break;
                    }
                }

                CheckBubbleNeighbour(before, bubble, clearance, context, "previous", issues);
                CheckBubbleNeighbour(after, bubble, clearance, context, "next", issues);
            }
        }

        /// <summary>
        /// P12: golden paws and hunt letters must sit where a power-up bubble could - clear of the
        /// neighbouring obstacle rows, in a lane safe in both - and away from every bubble.
        /// </summary>
        public static void ValidateSpecialPickups(IReadOnlyList<ObstacleRow> rows, IReadOnlyList<PlannedSpecial> specials,
            IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> bubbles, TrackConfig config, List<ValidationIssue> issues)
        {
            float clearance = config.MinimumRowSpacing * 0.5f;
            for (int s = 0; s < specials.Count; s++)
            {
                PlannedSpecial special = specials[s];
                string context = special.Kind + " " + special.Index + " at " + special.Distance.ToString("0.0") + "m";
                if (special.Lane < 0 || special.Lane >= config.LaneCount)
                {
                    issues.Add(new ValidationIssue(ValidationSeverity.Error, context, "is in lane " + special.Lane + ", which does not exist."));
                    continue;
                }

                // Same spot rules as a bubble: checked through the bubble rule.
                var asBubble = new EdgePals.PowerUps.PlannedPowerUp { Distance = special.Distance, Lane = special.Lane };
                ObstacleRow before = null;
                ObstacleRow after = null;
                for (int r = 0; r < rows.Count; r++)
                {
                    if (rows[r].Distance <= special.Distance)
                    {
                        before = rows[r];
                    }
                    else
                    {
                        after = rows[r];
                        break;
                    }
                }

                CheckBubbleNeighbour(before, asBubble, clearance, context, "previous", issues);
                CheckBubbleNeighbour(after, asBubble, clearance, context, "next", issues);
                for (int b = 0; bubbles != null && b < bubbles.Count; b++)
                {
                    if (Mathf.Abs(bubbles[b].Distance - special.Distance) < clearance)
                    {
                        issues.Add(new ValidationIssue(ValidationSeverity.Error, context, "is on top of a power-up bubble."));
                    }
                }
            }
        }

        private static void CheckBubbleNeighbour(ObstacleRow row, EdgePals.PowerUps.PlannedPowerUp bubble, float clearance,
            string context, string which, List<ValidationIssue> issues)
        {
            if (row == null)
            {
                return;
            }

            if (Mathf.Abs(row.Distance - bubble.Distance) < clearance)
            {
                issues.Add(new ValidationIssue(ValidationSeverity.Error, context,
                    "is closer than " + clearance.ToString("0.0") + "m to the " + which + " obstacle row (" + row.SourceName + ")."));
            }

            if (bubble.Lane >= row.LaneActions.Length || !row.IsLaneSafe(bubble.Lane))
            {
                issues.Add(new ValidationIssue(ValidationSeverity.Error, context,
                    "lane " + bubble.Lane + " is blocked in the " + which + " obstacle row (" + row.SourceName + ")."));
            }
        }

        /// <summary>Convenience: true when no Error-severity issue is present.</summary>
        public static bool HasNoErrors(List<ValidationIssue> issues)
        {
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Severity == ValidationSeverity.Error)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
