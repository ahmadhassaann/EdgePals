using EdgePals.Player;
using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Little dust puffs when a pet lands or starts a lane change. One small particle system
    /// per pet, emitted into directly - nothing is instantiated, nothing allocates.
    /// Purely visual: removing it changes nothing about how the pet plays.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DustPuffEmitter : MonoBehaviour
    {
        [Tooltip("The puff particle system, a child at the pet's feet. Max particles should stay at 12 or below.")]
        [SerializeField]
        private ParticleSystem puffs;

        [Tooltip("Puffs emitted on landing.")]
        [SerializeField]
        [Range(0, 12)]
        private int landingPuffs = 7;

        [Tooltip("Puffs emitted when a lane change starts.")]
        [SerializeField]
        [Range(0, 12)]
        private int laneChangePuffs = 3;

        [Tooltip("Landing impact speed (m/s) below which no puff is emitted.")]
        [SerializeField]
        [Range(0f, 10f)]
        private float minimumLandingSpeed = 2f;

        private JumpController _jump;
        private LaneMovementController _lane;

        /// <summary>Multiplier on puff counts, set per device tier by <see cref="TierVisuals"/>.</summary>
        public float AmountScale { get; set; } = 1f;

        private void Awake()
        {
            _jump = GetComponent<JumpController>();
            _lane = GetComponent<LaneMovementController>();
        }

        private void OnEnable()
        {
            if (_jump != null)
            {
                _jump.Landed += HandleLanded;
            }

            if (_lane != null)
            {
                _lane.LaneChangeStarted += HandleLaneChangeStarted;
            }
        }

        private void OnDisable()
        {
            if (_jump != null)
            {
                _jump.Landed -= HandleLanded;
            }

            if (_lane != null)
            {
                _lane.LaneChangeStarted -= HandleLaneChangeStarted;
            }
        }

        private void HandleLanded(float impactSpeed)
        {
            if (impactSpeed >= minimumLandingSpeed)
            {
                Emit(landingPuffs);
            }
        }

        private void HandleLaneChangeStarted(int previousLane, int newLane)
        {
            // A lane change in the air kicks up no dust.
            if (_jump == null || !_jump.IsAirborne)
            {
                Emit(laneChangePuffs);
            }
        }

        private void Emit(int count)
        {
            int scaled = Mathf.RoundToInt(count * AmountScale);
            if (puffs != null && scaled > 0)
            {
                puffs.Emit(scaled);
            }
        }
    }
}
