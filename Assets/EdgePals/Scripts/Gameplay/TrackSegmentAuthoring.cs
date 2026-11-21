using System.Collections.Generic;
using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// Designer-facing description of one reusable piece of track.
    ///
    /// A segment prefab holds only the ground and decoration. Obstacles and collectibles
    /// are described here as data and spawned from pools at runtime, so the same physical
    /// obstacle instance is reused across the whole race instead of being duplicated into
    /// every prefab.
    ///
    /// Segments are authored in segment-local space: z = 0 is the entry edge, z = Length
    /// is the exit edge. That lets the streamer lay them end to end in any order.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrackSegmentAuthoring : MonoBehaviour
    {
        [Header("Identity")]
        [Tooltip("Shown in validation reports.")]
        [SerializeField]
        private string segmentName = "Segment";

        [Tooltip("Which phase of the race this segment belongs to.")]
        [SerializeField]
        private SegmentDifficulty difficulty = SegmentDifficulty.Easy;

        [Header("Shape")]
        [Tooltip("Length of this segment in metres along Z.")]
        [SerializeField]
        [Range(10f, 80f)]
        private float length = 30f;

        [Header("Contents")]
        [Tooltip("Obstacles placed on this segment, in segment-local coordinates.")]
        [SerializeField]
        private List<ObstaclePlacement> obstacles = new List<ObstaclePlacement>();

        [Tooltip("Collectible runs placed on this segment, in segment-local coordinates.")]
        [SerializeField]
        private List<CollectiblePlacement> collectibles = new List<CollectiblePlacement>();

        [Header("Editing aid")]
        [Tooltip("Track config used only to draw scene-view gizmos for this segment. " +
                 "Has no effect at runtime.")]
        [SerializeField]
        private TrackConfig gizmoConfig;

        public string SegmentName => string.IsNullOrWhiteSpace(segmentName) ? name : segmentName;

        public SegmentDifficulty Difficulty => difficulty;

        public float Length => length;

        public IReadOnlyList<ObstaclePlacement> Obstacles => obstacles;

        public IReadOnlyList<CollectiblePlacement> Collectibles => collectibles;

        /// <summary>
        /// Used by the setup tool to author segments from code. Not intended for gameplay:
        /// segment contents are fixed data once the prefab is saved.
        /// </summary>
        public void SetAuthoringData(
            string newName,
            SegmentDifficulty newDifficulty,
            float newLength,
            List<ObstaclePlacement> newObstacles,
            List<CollectiblePlacement> newCollectibles)
        {
            segmentName = newName;
            difficulty = newDifficulty;
            length = newLength;
            obstacles = newObstacles ?? new List<ObstaclePlacement>();
            collectibles = newCollectibles ?? new List<CollectiblePlacement>();
        }

        /// <summary>Assigns the gizmo config. Used by the setup tool when authoring segments.</summary>
        public void SetGizmoConfig(TrackConfig config)
        {
            gizmoConfig = config;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Draws lanes, obstacle footprints and collectible runs in the scene view so a
        /// designer can see the row structure the validator reasons about.
        /// Editor-only: gizmo code is stripped from player builds.
        /// </summary>
        private void OnDrawGizmos()
        {
            if (gizmoConfig == null)
            {
                return;
            }

            Vector3 origin = transform.position;

            // Lane guides.
            Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
            for (int lane = 0; lane < gizmoConfig.LaneCount; lane++)
            {
                float x = gizmoConfig.GetLaneX(lane);
                Gizmos.DrawLine(origin + new Vector3(x, 0.02f, 0f), origin + new Vector3(x, 0.02f, length));
            }

            // Segment entry and exit edges.
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.8f);
            float halfWidth = gizmoConfig.LaneCount * gizmoConfig.LaneWidth * 0.5f;
            Gizmos.DrawLine(origin + new Vector3(-halfWidth, 0.02f, 0f), origin + new Vector3(halfWidth, 0.02f, 0f));
            Gizmos.DrawLine(origin + new Vector3(-halfWidth, 0.02f, length), origin + new Vector3(halfWidth, 0.02f, length));

            // Obstacle footprints, coloured by whether they can be passed in-lane.
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstaclePlacement placement = obstacles[i];
                if (!placement.IsValid)
                {
                    continue;
                }

                Gizmos.color = placement.definition.IsPassableInLane
                    ? new Color(1f, 0.8f, 0.2f, 0.55f)
                    : new Color(1f, 0.35f, 0.35f, 0.55f);

                float low = placement.definition.BlockedLowHeight;
                float high = placement.definition.BlockedHighHeight;

                // Drawn in the lane the obstacle occupies on arrival, which is the lane
                // the validator reasons about.
                Vector3 centre = origin + new Vector3(
                    gizmoConfig.GetLaneX(placement.GetEffectiveLane()),
                    (low + high) * 0.5f,
                    placement.distanceAlongSegment);

                Gizmos.DrawCube(
                    centre,
                    new Vector3(
                        gizmoConfig.LaneWidth * 0.8f,
                        Mathf.Max(0.05f, high - low),
                        placement.definition.LengthAlongTrack));
            }

            // Collectible runs.
            Gizmos.color = new Color(1f, 0.95f, 0.3f, 0.9f);
            for (int i = 0; i < collectibles.Count; i++)
            {
                CollectiblePlacement placement = collectibles[i];
                if (!placement.IsValid)
                {
                    continue;
                }

                float x = gizmoConfig.GetLaneX(placement.lane);
                float height = placement.GetHeight();
                for (int item = 0; item < placement.SafeCount; item++)
                {
                    float z = placement.distanceAlongSegment + item * placement.SafeSpacing;
                    Gizmos.DrawSphere(origin + new Vector3(x, height, z), 0.22f);
                }
            }
        }
#endif
    }
}
