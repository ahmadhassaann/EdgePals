using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>One planned segment: which prefab, where it starts, and which phase and world it belongs to.</summary>
    public struct PlannedSegment
    {
        public GameObject Prefab;
        public TrackSegmentAuthoring Authoring;
        public float StartDistance;

        /// <summary>Phase index counted across the whole race (all legs). -1 for a gateway.</summary>
        public int PhaseIndex;

        public bool CheckpointAtStart;

        /// <summary>Difficulty of the phase this segment was drawn for.</summary>
        public SegmentDifficulty Difficulty;

        /// <summary>The segment's world, or null on a single-world (legacy) track.</summary>
        public EdgePals.Worlds.WorldTheme World;

        /// <summary>Index into TrackDefinition.Legs (0 on a single-world track).</summary>
        public int LegIndex;

        /// <summary>A gateway between two worlds: no obstacles, no power-up bubbles.</summary>
        public bool IsGateway;

        /// <summary>This segment carries its world's signature set piece (e.g. the waterfall curtain).</summary>
        public bool HasSignature;

        public float Length => Authoring != null ? Authoring.Length : 30f;
    }

    /// <summary>A gateway between two legs: where the WorldBlender cross-fades and WorldChanged fires.</summary>
    public struct WorldTransition
    {
        public float StartDistance;
        public float EndDistance;
        public int FromLeg;
        public int ToLeg;
        public EdgePals.Worlds.WorldTheme From;
        public EdgePals.Worlds.WorldTheme To;

        public float MidDistance => (StartDistance + EndDistance) * 0.5f;
    }

    /// <summary>
    /// The full running order of a race, resolved before the first frame.
    ///
    /// Planning is separate from streaming on purpose: the whole track exists as data up
    /// front, so it can be validated end to end and its length known exactly, while only a
    /// handful of segments are ever instantiated at once.
    /// </summary>
    public sealed class TrackPlan
    {
        private readonly List<PlannedSegment> _segments = new List<PlannedSegment>(40);
        private readonly List<WorldTransition> _transitions = new List<WorldTransition>(4);
        private readonly List<EdgePals.Worlds.WorldTheme> _legWorlds = new List<EdgePals.Worlds.WorldTheme>(4);

        public IReadOnlyList<PlannedSegment> Segments => _segments;

        /// <summary>World borders in running order. Empty on a single-world track.</summary>
        public IReadOnlyList<WorldTransition> WorldTransitions => _transitions;

        /// <summary>The world of each leg, in order. Empty on a single-world track.</summary>
        public IReadOnlyList<EdgePals.Worlds.WorldTheme> LegWorlds => _legWorlds;

        /// <summary>Distance from the start line to the finish line.</summary>
        public float FinishDistance { get; private set; }

        /// <summary>Distance at which the track geometry stops, including the run-out.</summary>
        public float TotalLength { get; private set; }

        /// <summary>Distances at which a checkpoint should be placed.</summary>
        public List<float> CheckpointDistances { get; } = new List<float>(8);

        private readonly List<ObstacleRow> _rows = new List<ObstacleRow>(64);

        /// <summary>
        /// Every obstacle row on the track, in order of distance from the start line.
        ///
        /// This is what the AI competitors read. Populated by <see cref="BuildRows"/> or as a
        /// side effect of <see cref="Validate"/>; empty until one of those has run.
        /// </summary>
        public IReadOnlyList<ObstacleRow> Rows => _rows;

        /// <summary>
        /// Builds a deterministic running order from a track definition.
        ///
        /// Uses its own seeded <see cref="System.Random"/> rather than UnityEngine.Random so
        /// planning cannot be perturbed by, or perturb, anything else using the global RNG.
        /// A multi-world track (<see cref="TrackDefinition.HasLegs"/>) draws each leg from its
        /// world's library and joins legs with gateway segments; <paramref name="library"/> is
        /// then only a fallback for a world without one.
        /// </summary>
        public static TrackPlan Build(TrackDefinition definition, TrackSegmentLibrary library)
        {
            var plan = new TrackPlan();

            if (definition == null || (library == null && !definition.HasLegs))
            {
                GameLog.Error("TrackPlan.Build needs a TrackDefinition, and a TrackSegmentLibrary for a single-world track.");
                return plan;
            }

            var random = new System.Random(definition.RandomSeed);
            var candidates = new List<GameObject>(8);
            float cursor = definition.LeadInLength;

            if (!definition.HasLegs)
            {
                int phaseIndex = 0;
                plan.AddPhases(definition, definition.Phases, library, null, 0, random, candidates, ref cursor, ref phaseIndex);
            }
            else
            {
                IReadOnlyList<WorldLeg> legs = definition.Legs;
                int phaseIndex = 0;
                for (int legIndex = 0; legIndex < legs.Count; legIndex++)
                {
                    WorldLeg leg = legs[legIndex];
                    plan._legWorlds.Add(leg.world);

                    if (legIndex > 0)
                    {
                        plan.AddGateway(definition, legs[legIndex - 1].world, leg.world, legIndex, ref cursor);
                    }

                    TrackSegmentLibrary legLibrary = leg.world != null && leg.world.SegmentLibrary != null
                        ? leg.world.SegmentLibrary
                        : library;
                    if (legLibrary == null)
                    {
                        GameLog.Error("Track '" + definition.DisplayName + "' leg " + legIndex + " has no segment library. Leg skipped.");
                        continue;
                    }

                    int firstSegment = plan._segments.Count;
                    plan.AddPhases(definition, leg.phases, legLibrary, leg.world, legIndex, random, candidates, ref cursor, ref phaseIndex);
                    plan.MarkSignature(firstSegment, leg.world);
                }
            }

            plan.FinishDistance = cursor;
            plan.TotalLength = cursor + definition.RunOutLength;
            return plan;
        }

        private void AddPhases(TrackDefinition definition, IReadOnlyList<RacePhase> phases, TrackSegmentLibrary library,
            EdgePals.Worlds.WorldTheme world, int legIndex, System.Random random, List<GameObject> candidates,
            ref float cursor, ref int phaseIndex)
        {
            if (phases == null)
            {
                return;
            }

            for (int p = 0; p < phases.Count; p++, phaseIndex++)
            {
                RacePhase phase = phases[p];
                library.GetSegmentsOfDifficulty(phase.difficulty, candidates);

                if (candidates.Count == 0)
                {
                    GameLog.Error(
                        "Track '" + definition.DisplayName + "' phase '" + phase.phaseName +
                        "' needs " + phase.difficulty + " segments, but the library '" + library.name +
                        "' has none. Phase skipped.");
                    continue;
                }

                for (int i = 0; i < phase.SafeSegmentCount; i++)
                {
                    GameObject prefab = candidates[random.Next(candidates.Count)];
                    var authoring = prefab.GetComponent<TrackSegmentAuthoring>();

                    if (authoring == null)
                    {
                        GameLog.Error(
                            "Segment prefab '" + prefab.name + "' has no TrackSegmentAuthoring and was skipped.");
                        continue;
                    }

                    bool isPhaseStart = i == 0 && phase.checkpointAtStart;
                    if (isPhaseStart)
                    {
                        CheckpointDistances.Add(cursor);
                    }

                    _segments.Add(new PlannedSegment
                    {
                        Prefab = prefab,
                        Authoring = authoring,
                        StartDistance = cursor,
                        PhaseIndex = phaseIndex,
                        CheckpointAtStart = isPhaseStart,
                        Difficulty = phase.difficulty,
                        World = world,
                        LegIndex = legIndex
                    });

                    cursor += authoring.Length;
                }
            }
        }

        /// <summary>Endless generator (P08): adds one planned segment.</summary>
        internal void AppendSegment(PlannedSegment segment, bool checkpoint)
        {
            if (checkpoint)
            {
                segment.CheckpointAtStart = true;
                CheckpointDistances.Add(segment.StartDistance);
            }

            _segments.Add(segment);
        }

        /// <summary>Endless generator (P08): starts a new leg in a world.</summary>
        internal void AppendLegWorld(EdgePals.Worlds.WorldTheme world)
        {
            _legWorlds.Add(world);
        }

        /// <summary>Endless generator (P08): joins the next leg with its gateway.</summary>
        internal void AppendGateway(TrackDefinition definition, EdgePals.Worlds.WorldTheme from, EdgePals.Worlds.WorldTheme to,
            int toLeg, ref float cursor)
        {
            AddGateway(definition, from, to, toLeg, ref cursor);
        }

        /// <summary>Endless generator (P08): where the planned track ends.</summary>
        internal void SetLength(float finishDistance, float runOut)
        {
            FinishDistance = finishDistance;
            TotalLength = finishDistance + runOut;
        }

        /// <summary>Endless generator (P08): pre-sizes the lists for a long horizon so the run never grows them.</summary>
        internal void Reserve(int segments)
        {
            if (_segments.Capacity < segments)
            {
                _segments.Capacity = segments;
            }

            if (_rows.Capacity < segments * 3)
            {
                _rows.Capacity = segments * 3;
            }
        }

        private void AddGateway(TrackDefinition definition, EdgePals.Worlds.WorldTheme from, EdgePals.Worlds.WorldTheme to,
            int toLeg, ref float cursor)
        {
            EdgePals.Worlds.GatewayDefinition gateway = to != null ? to.FindEntryGateway(from) : null;
            var authoring = gateway != null ? gateway.SegmentPrefab.GetComponent<TrackSegmentAuthoring>() : null;
            if (authoring == null)
            {
                // Still a fair track, just an abrupt border: worth an error, not a broken race.
                GameLog.Error("Track '" + definition.DisplayName + "': no gateway segment into '" +
                              (to != null ? to.DisplayName : "?") + "'. The worlds will meet without one.");
                _transitions.Add(new WorldTransition
                {
                    StartDistance = cursor, EndDistance = cursor, FromLeg = toLeg - 1, ToLeg = toLeg, From = from, To = to
                });
                return;
            }

            _segments.Add(new PlannedSegment
            {
                Prefab = gateway.SegmentPrefab,
                Authoring = authoring,
                StartDistance = cursor,
                PhaseIndex = -1,
                Difficulty = SegmentDifficulty.VeryEasy,
                World = to,
                LegIndex = toLeg,
                IsGateway = true
            });

            _transitions.Add(new WorldTransition
            {
                StartDistance = cursor,
                EndDistance = cursor + authoring.Length,
                FromLeg = toLeg - 1,
                ToLeg = toLeg,
                From = from,
                To = to
            });

            cursor += authoring.Length;
        }

        /// <summary>Flags the leg segment that carries the world's signature set piece.</summary>
        private void MarkSignature(int firstSegment, EdgePals.Worlds.WorldTheme world)
        {
            int count = _segments.Count - firstSegment;
            if (world == null || world.SignaturePrefab == null || count <= 0)
            {
                return;
            }

            int index = firstSegment + Mathf.Clamp(Mathf.RoundToInt(world.SignatureLegPosition * (count - 1)), 0, count - 1);
            PlannedSegment segment = _segments[index];
            segment.HasSignature = true;
            _segments[index] = segment;
        }

        /// <summary>
        /// Populates <see cref="Rows"/> from the planned running order.
        ///
        /// Separate from validation on purpose: the AI needs the rows whether or not the
        /// designer has validation switched on, and rows are cheap to build.
        /// </summary>
        public void BuildRows(TrackConfig config)
        {
            TrackValidator.BuildRows(CollectAuthoring(), config, _rows, null);
        }

        /// <summary>
        /// Runs the full validator across the planned running order, including segment seams.
        /// Returns false if any Error-severity issue was found.
        /// </summary>
        public bool Validate(TrackConfig config, List<ValidationIssue> issues)
        {
            TrackValidator.ValidateSequence(CollectAuthoring(), config, issues);
            return TrackValidator.HasNoErrors(issues);
        }

        private List<TrackSegmentAuthoring> CollectAuthoring()
        {
            var ordered = new List<TrackSegmentAuthoring>(_segments.Count);
            for (int i = 0; i < _segments.Count; i++)
            {
                ordered.Add(_segments[i].Authoring);
            }

            return ordered;
        }
    }
}
