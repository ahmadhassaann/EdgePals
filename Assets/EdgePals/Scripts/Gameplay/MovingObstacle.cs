using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// Drifts a soft toy sideways across the lanes to create a timing challenge.
    ///
    /// The drift is driven by the racer's distance rather than by elapsed time, and its phase
    /// is derived from the placement's arrival lane offset. Two things follow from that:
    ///
    ///   - the toy is in exactly the lane the validator said it would be in when the racer
    ///     arrives, so what is proved solvable is what actually gets played;
    ///   - the pattern is identical on every run and every device, which keeps the challenge
    ///     learnable for a child and the workload reproducible for the Edge experiments.
    ///
    /// A time-based sway would make the safe lane a matter of luck instead of reading.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Obstacle))]
    public sealed class MovingObstacle : MonoBehaviour
    {
        [Header("Drift")]
        [Tooltip("Metres of track per full left-right-left cycle. Larger is slower and easier " +
                 "to read, which suits the earlier phases of a race.")]
        [SerializeField]
        [Range(4f, 40f)]
        private float metresPerCycle = 16f;

        [Tooltip("Vertical bounce height. Purely cosmetic.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float bounceHeight = 0.25f;

        private TrackConfig _config;
        private RaceDirector _director;
        private float _homeX;
        private float _baseY;
        private float _trackZ;
        private float _arrivalPhase;
        private bool _configured;

        /// <summary>
        /// Called by the streamer right after the obstacle is taken from the pool.
        /// <paramref name="arrivalLaneOffset"/> comes from the placement data and decides which
        /// lane the toy occupies when the racer reaches it.
        /// </summary>
        public void Configure(TrackConfig config, RaceDirector director, int lane, int arrivalLaneOffset)
        {
            _config = config;
            _director = director;
            _homeX = config != null ? config.GetLaneX(lane) : transform.position.x;
            _baseY = transform.position.y;
            _trackZ = transform.position.z;

            // Choose the phase so the sine lands exactly on the offset lane at arrival:
            // sin(2*pi*0.25) = +1, sin(2*pi*0.75) = -1, sin(0) = 0.
            if (arrivalLaneOffset > 0)
            {
                _arrivalPhase = 0.25f;
            }
            else if (arrivalLaneOffset < 0)
            {
                _arrivalPhase = 0.75f;
            }
            else
            {
                _arrivalPhase = 0f;
            }

            _configured = true;
        }

        private void OnDisable()
        {
            _configured = false;
            _config = null;
            _director = null;
        }

        private void LateUpdate()
        {
            if (!_configured || _config == null || _director == null)
            {
                return;
            }

            float phase = _arrivalPhase +
                          (_director.DistanceTravelled - _trackZ) / Mathf.Max(0.01f, metresPerCycle);

            float angle = phase * Mathf.PI * 2f;

            // One lane of travel, so the toy always comes to rest over a real lane centre.
            float x = _homeX + Mathf.Sin(angle) * _config.LaneWidth;

            // Never drift outside the outermost lanes.
            float limit = _config.GetLaneX(_config.LaneCount - 1);
            x = Mathf.Clamp(x, -limit, limit);

            float y = _baseY + Mathf.Abs(Mathf.Cos(angle)) * bounceHeight;

            Vector3 position = transform.position;
            position.x = x;
            position.y = y;
            transform.position = position;
        }
    }
}
