using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// A banner the racer passes through part-way along the track.
    ///
    /// Checkpoints give a 60-90 second race a sense of shape: they mark the phase changes,
    /// record a split time, and give the UI something positive to celebrate. They are plain
    /// scene objects rather than pooled ones - there are only a handful per race.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class Checkpoint : MonoBehaviour
    {
        [Tooltip("Order along the track, starting at 0. Set when the race director places it.")]
        [SerializeField]
        private int checkpointIndex;

        [Tooltip("Distance from the start line, in metres.")]
        [SerializeField]
        private float distanceAlongTrack;

        private RaceDirector _director;
        private bool _hasTriggered;

        public int CheckpointIndex => checkpointIndex;

        public float DistanceAlongTrack => distanceAlongTrack;

        /// <summary>Called by the race director when it places this checkpoint.</summary>
        public void Configure(RaceDirector director, int index, float distance)
        {
            _director = director;
            checkpointIndex = index;
            distanceAlongTrack = distance;
            _hasTriggered = false;
        }

        /// <summary>
        /// Fires the checkpoint from the racer's measured distance instead of the trigger
        /// volume. The trigger is the normal path; this is the safety net the race director
        /// runs every frame, because a thin volume can in principle be stepped over in a
        /// single long frame and a lost checkpoint would silently lose a split time.
        /// </summary>
        public void TryTriggerByDistance(IRacer racer, float racerDistance)
        {
            if (_hasTriggered || racer == null || !racer.IsPlayerControlled ||
                racerDistance < distanceAlongTrack)
            {
                return;
            }

            Fire();
        }

        private void Awake()
        {
            // P16: on the TrackTrigger layer, so physics only pairs it with pets.
            EdgePals.Core.PhysicsLayers.MakeTrackTrigger(gameObject);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_hasTriggered)
            {
                return;
            }

            var racer = other.GetComponentInParent<IRacer>();

            // Checkpoints are the player's sense of progress and split time. Rivals crossing
            // them would just spam the HUD, so only the player fires one.
            if (racer == null || !racer.IsPlayerControlled)
            {
                return;
            }

            Fire();
        }

        private void Fire()
        {
            // Once only: the trigger is wide enough that a slide could re-enter it, and the
            // distance safety net could otherwise fire it a second time.
            _hasTriggered = true;

            if (_director != null)
            {
                _director.ReportCheckpointPassed(checkpointIndex, distanceAlongTrack);
            }
        }
    }
}
