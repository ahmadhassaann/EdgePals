using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// Runtime behaviour for a spawned obstacle.
    ///
    /// Decides whether the racer actually hits it, based on what the racer is doing:
    /// a barrier is cleared by jumping, a tunnel by sliding, a crate not at all. That
    /// mapping is the same one <see cref="TrackValidator"/> reasons about, so what the
    /// validator proves is what the player experiences.
    ///
    /// Obstacles are pooled, so all per-spawn state is set in <see cref="Configure"/> and
    /// reset in <see cref="OnDisable"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Obstacle : MonoBehaviour
    {
        [Tooltip("Set automatically when spawned from a track segment.")]
        [SerializeField]
        private ObstacleDefinition definition;

        private RaceDirector _director;
        private const float BounceSeconds = 0.45f;

        private int _hitMask;
        private Transform _visual;
        private Vector3 _visualRestPosition;
        private Quaternion _visualRestRotation;
        private float _bounceTimer;

        public ObstacleDefinition Definition => definition;

        /// <summary>Called by the streamer immediately after the obstacle is taken from the pool.</summary>
        public void Configure(ObstacleDefinition obstacleDefinition, RaceDirector director)
        {
            definition = obstacleDefinition;
            _director = director;
            _hitMask = 0;
        }

        private void Awake()
        {
            EdgePals.Core.PhysicsLayers.MakeTrackTrigger(gameObject);
            _visual = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (_visual != null)
            {
                _visualRestPosition = _visual.localPosition;
                _visualRestRotation = _visual.localRotation;
            }
        }

        private void OnDisable()
        {
            // Pooled objects must not carry state into their next life.
            _hitMask = 0;
            _director = null;
            StopBounce();
        }

        private void Update()
        {
            if (_bounceTimer <= 0f || _visual == null)
            {
                return;
            }

            // A friendly boing out of the way when a Zoomies pet plows through: up, a spin, back.
            _bounceTimer -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(_bounceTimer / BounceSeconds);
            _visual.localPosition = _visualRestPosition + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.8f;
            _visual.localRotation = _visualRestRotation * Quaternion.Euler(0f, t * 360f, Mathf.Sin(t * Mathf.PI) * 20f);
            if (_bounceTimer <= 0f)
            {
                StopBounce();
            }
        }

        private void StopBounce()
        {
            _bounceTimer = 0f;
            if (_visual != null)
            {
                _visual.localPosition = _visualRestPosition;
                _visual.localRotation = _visualRestRotation;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (definition == null)
            {
                return;
            }

            var racer = other.GetComponentInParent<IRacer>();
            if (racer == null)
            {
                return;
            }

            // P11: a networked pet's stumbles happen on its own phone and arrive as state.
            if (racer is EdgePals.Player.RunnerController runner && runner.IsPuppet)
            {
                return;
            }

            // One hit per racer per spawn: a wide collider must not charge a pet twice, and one
            // pet stumbling must not let the next pet through untouched.
            var powers = other.GetComponentInParent<EdgePals.PowerUps.PowerUpController>();
            int bit = powers != null ? powers.RacerBit : 1;
            if ((_hitMask & bit) != 0)
            {
                return;
            }

            if (ClearsObstacle(racer))
            {
                return;
            }

            // Spring Paws / Super Hop: a spring jump clears crates too. Only ever an extra way past.
            if (definition.EvasionAction == EvasionAction.ChangeLane && racer.IsJumping &&
                powers != null && powers.State.JumpClearsCrates)
            {
                return;
            }

            _hitMask |= bit;

            // Zoomies or Cat Dash immunity, or a Bubble Shield: no stumble.
            if (powers != null && powers.TryAbsorbHit())
            {
                if (powers.State.IsObstacleImmune && powers.IsPlayer)
                {
                    _bounceTimer = BounceSeconds;
                }

                return;
            }

            racer.OnObstacleHit(definition.Kind);
            if (_director != null)
            {
                _director.ReportObstacleHit(definition.Kind, racer);
            }
        }

        /// <summary>
        /// Whether the racer's current action gets it past this obstacle.
        /// A crate can never be cleared in-lane, which is what makes an all-crate row
        /// impossible and why the validator treats it as blocking.
        /// </summary>
        private bool ClearsObstacle(IRacer racer)
        {
            switch (definition.EvasionAction)
            {
                case EvasionAction.Jump:
                    return racer.IsJumping;

                case EvasionAction.Slide:
                    return racer.IsSliding;

                case EvasionAction.Timing:
                    // A moving obstacle is beaten by not being where it is; if the trigger
                    // fired, the racer was in the way.
                    return false;

                case EvasionAction.ChangeLane:
                    return false;

                default:
                    return true;
            }
        }
    }
}
