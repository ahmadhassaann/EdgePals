using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// Track-wide tuning shared by the lane math, the streamer and the validator.
    ///
    /// These numbers define what "fair" means for EdgePals, so the validator can prove a
    /// track is solvable instead of relying on a designer's judgement. Changing a value
    /// here changes what counts as a legal track, so re-validate after editing.
    /// </summary>
    [CreateAssetMenu(fileName = "TrackConfig", menuName = "EdgePals/Track/Track Config", order = 10)]
    public sealed class TrackConfig : ScriptableObject
    {
        [Header("Lanes")]
        [Tooltip("Number of racing lanes. The game is designed around 3.")]
        [SerializeField]
        [Range(3, 5)]
        private int laneCount = 3;

        [Tooltip("Distance in metres between lane centres.")]
        [SerializeField]
        [Range(1.5f, 4f)]
        private float laneWidth = 2.5f;

        [Header("Speed")]
        [Tooltip("Forward speed in metres/second at the start of the race.")]
        [SerializeField]
        [Range(4f, 20f)]
        private float baseForwardSpeed = 9f;

        [Tooltip("Forward speed at the very end of the race. The validator uses this " +
                 "worst case when it checks reaction distances.")]
        [SerializeField]
        [Range(4f, 25f)]
        private float maxForwardSpeed = 13f;

        [Tooltip("Speed multiplier across the race, sampled from 0 (start) to 1 (finish). " +
                 "Keep it gentle: children should feel the race build, not lurch.")]
        [SerializeField]
        private AnimationCurve speedOverRace = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Action timing")]
        [Tooltip("Seconds a lane change takes.")]
        [SerializeField]
        [Range(0.1f, 0.6f)]
        private float laneChangeDuration = 0.22f;

        [Tooltip("Seconds the racer is airborne during a jump.")]
        [SerializeField]
        [Range(0.3f, 1.5f)]
        private float jumpDuration = 0.75f;

        [Tooltip("Seconds the racer stays low during a slide.")]
        [SerializeField]
        [Range(0.3f, 1.5f)]
        private float slideDuration = 0.6f;

        [Tooltip("How long a 7-12 year old needs to see an obstacle and react. Deliberately " +
                 "generous; lowering this lets the validator approve tracks that feel unfair.")]
        [SerializeField]
        [Range(0.2f, 1f)]
        private float playerReactionTime = 0.45f;

        [Header("Authoring rules")]
        [Tooltip("Obstacles within this distance of each other count as one row for validation.")]
        [SerializeField]
        [Range(0.5f, 4f)]
        private float rowGroupingTolerance = 1.5f;

        [Tooltip("Metres kept clear at each end of a segment, so segments can be joined in " +
                 "any order without creating an unfair gap across the seam.")]
        [SerializeField]
        [Range(0f, 15f)]
        private float segmentEdgeClearance = 6f;

        [Header("Streaming")]
        [Tooltip("Segments kept alive ahead of the racer. Higher costs memory and draw calls.")]
        [SerializeField]
        [Range(2, 8)]
        private int segmentsAheadOfRacer = 4;

        [Tooltip("Segments kept alive behind the racer before being recycled.")]
        [SerializeField]
        [Range(1, 4)]
        private int segmentsBehindRacer = 1;

        public int LaneCount => laneCount;

        public float LaneWidth => laneWidth;

        public float BaseForwardSpeed => baseForwardSpeed;

        public float MaxForwardSpeed => Mathf.Max(maxForwardSpeed, baseForwardSpeed);

        public float LaneChangeDuration => laneChangeDuration;

        public float JumpDuration => jumpDuration;

        public float SlideDuration => slideDuration;

        public float PlayerReactionTime => playerReactionTime;

        public float RowGroupingTolerance => rowGroupingTolerance;

        public float SegmentEdgeClearance => segmentEdgeClearance;

        public int SegmentsAheadOfRacer => segmentsAheadOfRacer;

        public int SegmentsBehindRacer => segmentsBehindRacer;

        /// <summary>Index of the middle lane, where the racer starts.</summary>
        public int CentreLane => laneCount / 2;

        /// <summary>
        /// World X position of a lane centre. Lanes are symmetric around x = 0, so lane 0 is
        /// the leftmost and lane (LaneCount - 1) the rightmost.
        /// </summary>
        public float GetLaneX(int laneIndex)
        {
            return (laneIndex - (laneCount - 1) * 0.5f) * laneWidth;
        }

        public bool IsValidLane(int laneIndex)
        {
            return laneIndex >= 0 && laneIndex < laneCount;
        }

        /// <summary>Forward speed at a normalised race progress of 0..1.</summary>
        public float GetSpeedAtProgress(float normalisedProgress)
        {
            float t = speedOverRace.Evaluate(Mathf.Clamp01(normalisedProgress));
            return Mathf.LerpUnclamped(baseForwardSpeed, MaxForwardSpeed, t);
        }

        /// <summary>
        /// Shortest legal gap between two obstacle rows: far enough that the racer can see
        /// the second row and still react at top speed.
        /// </summary>
        public float MinimumRowSpacing => MaxForwardSpeed * playerReactionTime;

        /// <summary>
        /// Shortest legal gap when the racer must finish <paramref name="action"/> before the
        /// next row arrives. Uses worst-case speed so a track validated once stays fair at
        /// the fastest point of the race.
        /// </summary>
        public float GetRequiredSpacingAfter(EvasionAction action)
        {
            float recovery;
            switch (action)
            {
                case EvasionAction.Jump:
                    recovery = jumpDuration;
                    break;
                case EvasionAction.Slide:
                    recovery = slideDuration;
                    break;
                case EvasionAction.ChangeLane:
                    recovery = laneChangeDuration;
                    break;
                case EvasionAction.Timing:
                    recovery = laneChangeDuration;
                    break;
                default:
                    recovery = 0f;
                    break;
            }

            return MaxForwardSpeed * (playerReactionTime + recovery);
        }

        /// <summary>
        /// How many lanes the racer can cross while travelling <paramref name="distance"/> metres
        /// at worst-case speed. Used to prove that a safe lane in the next row is reachable.
        /// </summary>
        public int GetReachableLaneChanges(float distance)
        {
            if (laneChangeDuration <= 0f || MaxForwardSpeed <= 0f)
            {
                return laneCount;
            }

            float availableSeconds = (distance / MaxForwardSpeed) - playerReactionTime;
            if (availableSeconds <= 0f)
            {
                return 0;
            }

            return Mathf.FloorToInt(availableSeconds / laneChangeDuration);
        }
    }
}
