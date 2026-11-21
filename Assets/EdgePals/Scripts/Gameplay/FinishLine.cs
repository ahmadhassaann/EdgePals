using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// The end of the race. Crossing it stops the clock and hands the result to the director.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FinishLine : MonoBehaviour
    {
        [Tooltip("Distance from the start line, in metres.")]
        [SerializeField]
        private float distanceAlongTrack;

        private RaceDirector _director;

        /// <summary>
        /// Racers that have already crossed. Four entries at most, so a list beats a hash set:
        /// no hashing, no allocation, and a linear scan of four is faster anyway.
        /// </summary>
        private readonly List<IRacer> _crossed = new List<IRacer>(4);

        public float DistanceAlongTrack => distanceAlongTrack;

        /// <summary>Called by the race director when it places the finish line.</summary>
        public void Configure(RaceDirector director, float distance)
        {
            _director = director;
            distanceAlongTrack = distance;
            _crossed.Clear();
        }

        /// <summary>True once this racer has been counted across the line.</summary>
        public bool HasCrossed(IRacer racer)
        {
            for (int i = 0; i < _crossed.Count; i++)
            {
                if (ReferenceEquals(_crossed[i], racer))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Ends the race from the racer's measured distance instead of the trigger volume.
        ///
        /// This one matters more than the checkpoint equivalent: a missed finish trigger
        /// would leave the race running forever with no way for the player to end it. The
        /// race director calls this every frame so distance, not collision luck, decides.
        /// </summary>
        public void TryTriggerByDistance(IRacer racer, float racerDistance)
        {
            if (racer == null || racerDistance < distanceAlongTrack)
            {
                return;
            }

            Fire(racer, racerDistance);
        }

        private void Awake()
        {
            // P16: on the TrackTrigger layer, so physics only pairs it with pets.
            EdgePals.Core.PhysicsLayers.MakeTrackTrigger(gameObject);
        }

        private void OnTriggerEnter(Collider other)
        {
            var racer = other.GetComponentInParent<IRacer>();
            if (racer == null)
            {
                return;
            }

            // The volume has depth and the pet has a radius, so this can fire while the pet
            // is still short of the line. A finish time is measured from distance, not from
            // where a collider happened to overlap, so wait until the two agree - otherwise a
            // photo finish could be decided by which pet has the fatter collider.
            if (racer.DistanceTravelled < distanceAlongTrack)
            {
                return;
            }

            Fire(racer, racer.DistanceTravelled);
        }

        /// <summary>
        /// Counts one racer across the line, at most once ever.
        ///
        /// Three separate things can report the same crossing - the trigger volume, the
        /// distance safety net, and the trigger firing again on a wide collider - so the
        /// guard lives here rather than in any one of them.
        /// </summary>
        private void Fire(IRacer racer, float racerDistance)
        {
            if (HasCrossed(racer))
            {
                return;
            }

            _crossed.Add(racer);

            if (_director != null)
            {
                _director.ReportFinishReached(racer, racerDistance - distanceAlongTrack);
            }
        }
    }
}
