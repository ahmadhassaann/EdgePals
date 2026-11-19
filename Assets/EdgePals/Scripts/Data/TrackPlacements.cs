using System;
using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// One obstacle placed on a segment, in segment-local coordinates.
    /// Positions are stored as (lane, distance) rather than world positions so a segment
    /// can be reused anywhere along any track.
    /// </summary>
    [Serializable]
    public struct ObstaclePlacement
    {
        [Tooltip("Which obstacle archetype to spawn.")]
        public ObstacleDefinition definition;

        [Tooltip("Lane index. 0 is leftmost.")]
        [Min(0)]
        public int lane;

        [Tooltip("Metres from the start of the segment.")]
        [Min(0f)]
        public float distanceAlongSegment;

        [Tooltip("Moving obstacles only. Which lane the toy has drifted into by the time the " +
                 "racer reaches it, relative to its spawn lane: -1 left, 0 same, +1 right. " +
                 "This is the lane the validator treats as blocked, and the lane the toy is " +
                 "actually in on arrival, so the two can never disagree.")]
        [Range(-1, 1)]
        public int arrivalLaneOffset;

        public bool IsValid => definition != null;

        /// <summary>
        /// The lane that is actually blocked when the racer arrives. For everything except a
        /// moving obstacle this is simply the spawn lane.
        /// </summary>
        public int GetEffectiveLane()
        {
            if (definition != null && definition.Kind == ObstacleKind.MovingSoftObstacle)
            {
                return lane + arrivalLaneOffset;
            }

            return lane;
        }
    }

    /// <summary>
    /// A run of collectibles placed on a segment. A single entry can describe a whole line
    /// of paw coins, which keeps the inspector readable and the data small.
    /// </summary>
    [Serializable]
    public struct CollectiblePlacement
    {
        [Tooltip("Which collectible archetype to spawn.")]
        public CollectibleDefinition definition;

        [Tooltip("Lane index. 0 is leftmost.")]
        [Min(0)]
        public int lane;

        [Tooltip("Metres from the start of the segment, for the first item in the run.")]
        [Min(0f)]
        public float distanceAlongSegment;

        [Tooltip("How many to place in a line. 1 is a single pickup.")]
        [Min(1)]
        public int count;

        [Tooltip("Metres between items in the run.")]
        [Min(0.5f)]
        public float spacing;

        [Tooltip("Height above the track. 0 uses the definition's default height. " +
                 "Raise it to float a star above a barrier as a reward for jumping.")]
        [Min(0f)]
        public float heightOverride;

        public bool IsValid => definition != null;

        /// <summary>Number of items actually spawned, guarding against a zero left in the inspector.</summary>
        public int SafeCount => Mathf.Max(1, count);

        /// <summary>Gap between items, guarding against a zero left in the inspector.</summary>
        public float SafeSpacing => Mathf.Max(0.5f, spacing);

        public float GetHeight()
        {
            if (heightOverride > 0f)
            {
                return heightOverride;
            }

            return definition != null ? definition.DefaultHeight : 0.8f;
        }

        /// <summary>Distance from the segment start to the last item in the run.</summary>
        public float GetEndDistance()
        {
            return distanceAlongSegment + (SafeCount - 1) * SafeSpacing;
        }
    }
}
