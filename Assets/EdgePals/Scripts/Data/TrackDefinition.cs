using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// One phase of a race: a run of segments drawn from a single difficulty tier.
    /// Phases are what produce the easy -> moderate -> exciting curve.
    /// </summary>
    [Serializable]
    public struct RacePhase
    {
        [Tooltip("Shown in validation reports and the checkpoint banner.")]
        public string phaseName;

        [Tooltip("Difficulty tier segments are drawn from for this phase.")]
        public SegmentDifficulty difficulty;

        [Tooltip("How many segments this phase lasts.")]
        [Min(1)]
        public int segmentCount;

        [Tooltip("Place a checkpoint where this phase begins.")]
        public bool checkpointAtStart;

        public int SafeSegmentCount => Mathf.Max(1, segmentCount);
    }

    /// <summary>
    /// One world's stretch of a multi-world race (P06): its phases run on that world's
    /// segment library, and a gateway segment joins it to the previous leg.
    /// </summary>
    [Serializable]
    public struct WorldLeg
    {
        [Tooltip("The world this leg runs through.")]
        public EdgePals.Worlds.WorldTheme world;

        [Tooltip("Phases of this leg, in running order. The difficulty curve continues across legs.")]
        public List<RacePhase> phases;

        public int SegmentCount
        {
            get
            {
                int total = 0;
                if (phases != null)
                {
                    for (int i = 0; i < phases.Count; i++)
                    {
                        total += phases[i].SafeSegmentCount;
                    }
                }

                return total;
            }
        }
    }

    /// <summary>
    /// A complete race: which phases it runs through, and the seed used to pick segments.
    ///
    /// The seed makes track assembly deterministic. The same TrackDefinition always produces
    /// the same race, which matters twice over: children can learn a track, and the Edge
    /// Computing experiments can compare selection strategies against an identical workload.
    /// </summary>
    [CreateAssetMenu(fileName = "Track_", menuName = "EdgePals/Track/Track Definition", order = 14)]
    public sealed class TrackDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable id used by save data for best times. Never rename once shipped.")]
        [SerializeField]
        private string trackId = "track01";

        [SerializeField]
        private string displayName = "Sunny Meadow";

        [Header("Structure")]
        [Tooltip("Phases in running order. Build the difficulty curve here: start with " +
                 "VeryEasy, end with Exciting.")]
        [SerializeField]
        private List<RacePhase> phases = new List<RacePhase>();

        [Tooltip("Multi-world races (P06): legs in running order, joined by gateways. When this list " +
                 "is empty the race is a single world built from 'Phases' and the director's segment library.")]
        [SerializeField]
        private List<WorldLeg> legs = new List<WorldLeg>();

        [Header("Endless (P08)")]
        [Tooltip("An Endless Adventure track: no finish line; Legs give the world rotation order, " +
                 "and segments are generated per run from validated pairs.")]
        [SerializeField]
        private bool isEndless;

        [Tooltip("Endless: seconds in each world before the next gateway.")]
        [SerializeField]
        [Range(20f, 120f)]
        private float endlessWorldSeconds = 45f;

        [Tooltip("Endless: base speed rises by this percent...")]
        [SerializeField]
        [Range(0f, 5f)]
        private float endlessRampPercent = 1f;

        [Tooltip("...every this many seconds, up to the validated top speed.")]
        [SerializeField]
        [Range(5f, 60f)]
        private float endlessRampEverySeconds = 20f;

        [Tooltip("Endless: seconds of track planned up front. Planning everything at load keeps the run itself allocation-free.")]
        [SerializeField]
        [Range(120f, 3600f)]
        private float endlessHorizonSeconds = 1200f;

        [Tooltip("Flat run-up before the first segment, so the race starts calmly.")]
        [SerializeField]
        [Range(0f, 60f)]
        private float leadInLength = 20f;

        [Tooltip("Flat run-out after the finish line, so the camera has somewhere to settle.")]
        [SerializeField]
        [Range(0f, 60f)]
        private float runOutLength = 25f;

        [Header("Assembly")]
        [Tooltip("Seed for picking segments within each phase. The same seed always builds " +
                 "the same track.")]
        [SerializeField]
        private int randomSeed = 12345;

        public string TrackId => trackId;

        public string DisplayName => displayName;

        public IReadOnlyList<RacePhase> Phases => phases;

        public IReadOnlyList<WorldLeg> Legs => legs;

        public bool IsEndless => isEndless;
        public float EndlessWorldSeconds => endlessWorldSeconds;
        public float EndlessRampPercent => endlessRampPercent;
        public float EndlessRampEverySeconds => endlessRampEverySeconds;
        public float EndlessHorizonSeconds => endlessHorizonSeconds;

        /// <summary>Used by the setup tool to make the Endless Adventure track.</summary>
        public void SetEndless(bool endless)
        {
            isEndless = endless;
        }

        /// <summary>True for a multi-world race built from <see cref="Legs"/>.</summary>
        public bool HasLegs => legs != null && legs.Count > 0;

        public float LeadInLength => leadInLength;

        public float RunOutLength => runOutLength;

        public int RandomSeed => randomSeed;

        /// <summary>Total number of segments across every phase.</summary>
        public int TotalSegmentCount
        {
            get
            {
                int total = 0;
                if (HasLegs)
                {
                    // Every leg after the first is entered through one gateway segment.
                    for (int i = 0; i < legs.Count; i++)
                    {
                        total += legs[i].SegmentCount + (i > 0 ? 1 : 0);
                    }

                    return total;
                }

                for (int i = 0; i < phases.Count; i++)
                {
                    total += phases[i].SafeSegmentCount;
                }

                return total;
            }
        }

        /// <summary>Used by the setup tool when generating a track from code.</summary>
        public void SetPhases(List<RacePhase> newPhases)
        {
            phases = newPhases ?? new List<RacePhase>();
        }

        /// <summary>Used by the setup tool when generating a multi-world track.</summary>
        public void SetLegs(string id, string name, int seed, List<WorldLeg> newLegs)
        {
            trackId = id;
            displayName = name;
            randomSeed = seed;
            legs = newLegs ?? new List<WorldLeg>();
            phases = new List<RacePhase>();
        }

        /// <summary>
        /// Rough race length in seconds at the given average speed. The setup tool uses this
        /// to check the generated track lands in the 60-90 second target window.
        /// </summary>
        public float EstimateDurationSeconds(float averageSpeed, float averageSegmentLength)
        {
            if (averageSpeed <= 0f)
            {
                return 0f;
            }

            float distance = leadInLength + TotalSegmentCount * averageSegmentLength;
            return distance / averageSpeed;
        }
    }
}
