using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// P16: the two physics layers the race uses. Pets sit on "Racer"; every trigger on the
    /// track (obstacles, coins, stars, power-up bubbles, golden paws, checkpoints, the finish)
    /// sits on "TrackTrigger". The collision matrix (set by Tools > EdgePals > Build > Configure
    /// Physics) only lets Racer meet TrackTrigger, so physics never tests pet against pet or
    /// coin against obstacle - the only pairs the game needs are pet-versus-track.
    ///
    /// Objects put themselves on their layer in Awake, so no prefab has to be edited by hand.
    /// If the layers have not been created yet everything stays on Default (it still works,
    /// it just tests more pairs).
    /// </summary>
    public static class PhysicsLayers
    {
        public const string RacerName = "Racer";
        public const string TrackTriggerName = "TrackTrigger";

        private static int _racer = -2;
        private static int _trackTrigger = -2;

        public static int Racer => _racer != -2 ? _racer : (_racer = LayerMask.NameToLayer(RacerName));

        public static int TrackTrigger => _trackTrigger != -2 ? _trackTrigger : (_trackTrigger = LayerMask.NameToLayer(TrackTriggerName));

        /// <summary>Puts <paramref name="target"/> on the Racer layer (if it exists).</summary>
        public static void MakeRacer(GameObject target)
        {
            Assign(target, Racer);
        }

        /// <summary>Puts <paramref name="target"/> on the TrackTrigger layer (if it exists).</summary>
        public static void MakeTrackTrigger(GameObject target)
        {
            Assign(target, TrackTrigger);
        }

        private static void Assign(GameObject target, int layer)
        {
            if (target != null && layer >= 0 && target.layer != layer)
            {
                target.layer = layer;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _racer = -2;
            _trackTrigger = -2;
        }
    }
}
