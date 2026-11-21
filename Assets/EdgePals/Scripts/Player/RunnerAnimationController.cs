using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Player
{
    /// <summary>
    /// All of the pet's visible reaction, and none of its behaviour.
    ///
    /// There is no Animator and no animation clip here on purpose. The pets are placeholder
    /// primitives for now, and procedural squash, stretch and lean cost one transform write a
    /// frame, read correctly at any speed, and keep working unchanged when a real rigged
    /// model arrives - at which point this component drives the Animator alongside, rather
    /// than being replaced.
    ///
    /// Everything is driven by state and events from the controller, so nothing here can
    /// affect where the pet actually is. Deleting this component leaves a game that plays
    /// identically and looks stiff, which is exactly the separation we want.
    ///
    /// The run cycle advances with distance travelled rather than with time, so the pet's
    /// legs match its speed automatically as the race ramps up and after a stumble.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunnerAnimationController : MonoBehaviour
    {
        [Header("Rig")]
        [Tooltip("The pet's visual root, pivoted at its feet. Scaled, tilted and bounced. " +
                 "Never the object with the collider on it.")]
        [SerializeField]
        private Transform body;

        [Tooltip("Optional tail, wagged in time with the run cycle.")]
        [SerializeField]
        private Transform tail;

        [Header("Run cycle")]
        [Tooltip("Strides per metre travelled. Higher looks like shorter, busier legs.")]
        [SerializeField]
        [Range(0.1f, 2f)]
        private float stridesPerMetre = 0.38f;

        [Tooltip("How high the body bounces on each stride, in metres.")]
        [SerializeField]
        [Range(0f, 0.3f)]
        private float bobHeight = 0.07f;

        [Tooltip("Degrees the tail swings either side.")]
        [SerializeField]
        [Range(0f, 60f)]
        private float tailWagDegrees = 22f;

        [Header("Lane change")]
        [Tooltip("Degrees the pet leans into a lane change at full sideways speed.")]
        [SerializeField]
        [Range(0f, 40f)]
        private float leanDegrees = 16f;

        [Tooltip("How fast the lean builds and releases, in degrees per second.")]
        [SerializeField]
        [Range(30f, 720f)]
        private float leanResponseDegreesPerSecond = 220f;

        [Tooltip("How far the pet leans towards a lane it cannot reach, in metres. This is the " +
                 "only feedback a child gets that a swipe at the edge of the track was heard, " +
                 "so it should be small but visible.")]
        [SerializeField]
        [Range(0f, 0.4f)]
        private float blockedNudgeDistance = 0.14f;

        [Header("Jump and landing")]
        [Tooltip("How much the pet stretches upward at take-off, as a fraction of its height.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float takeoffStretch = 0.18f;

        [Tooltip("How much the pet squashes on landing, as a fraction of its height.")]
        [SerializeField]
        [Range(0f, 0.6f)]
        private float landingSquash = 0.25f;

        [Tooltip("Seconds the landing squash takes to spring back.")]
        [SerializeField]
        [Range(0.05f, 0.6f)]
        private float landingSquashSeconds = 0.18f;

        [Header("Slide")]
        [Tooltip("Degrees the pet leans back while sliding.")]
        [SerializeField]
        [Range(0f, 60f)]
        private float slideTiltDegrees = 26f;

        [Tooltip("How quickly the pet drops into and out of the slide pose, in blend per second.")]
        [SerializeField]
        [Range(2f, 30f)]
        private float slideBlendSpeed = 14f;

        [Header("Reactions")]
        [Tooltip("Degrees the pet wobbles after bumping into something. A stumble in EdgePals " +
                 "is a wobble and a lost second, never damage.")]
        [SerializeField]
        [Range(0f, 40f)]
        private float stumbleWobbleDegrees = 12f;

        [Tooltip("Seconds the stumble wobble lasts.")]
        [SerializeField]
        [Range(0.1f, 1.5f)]
        private float stumbleSeconds = 0.4f;

        [Tooltip("How much the pet pops when it collects a coin or a star.")]
        [SerializeField]
        [Range(0f, 0.4f)]
        private float collectPop = 0.12f;

        [Tooltip("Seconds the collect pop lasts.")]
        [SerializeField]
        [Range(0.05f, 0.6f)]
        private float collectSeconds = 0.2f;

        /// <summary>Seconds the "that lane does not exist" nudge takes to go out and come back.</summary>
        [Header("P15 juice")]
        [Tooltip("Quick squash as the pet pushes off into a jump (anticipation), as a fraction of its height.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float anticipationSquash = 0.22f;

        [Tooltip("Coins in a row (each within Streak Gap of the last) that earn a happy hop.")]
        [SerializeField]
        [Range(2, 20)]
        private int hopEveryCoins = 5;

        [Tooltip("Seconds between coins that still counts as a streak.")]
        [SerializeField]
        [Range(0.2f, 2f)]
        private float streakGapSeconds = 0.7f;

        [Tooltip("Height of the happy hop, in metres.")]
        [SerializeField]
        [Range(0f, 0.6f)]
        private float happyHopHeight = 0.28f;

        [Tooltip("Seconds of the 'oops' spin after a stumble (one full turn).")]
        [SerializeField]
        [Range(0.2f, 1.2f)]
        private float oopsSpinSeconds = 0.5f;

        [Tooltip("Height of the leap over the finish line, in metres.")]
        [SerializeField]
        [Range(0f, 1.5f)]
        private float finishLeapHeight = 0.7f;

        private const float BlockedNudgeSeconds = 0.18f;
        private const float AnticipationSeconds = 0.09f;
        private const float HappyHopSeconds = 0.32f;
        private const float FinishLeapSeconds = 0.6f;

        private RunnerController _runner;
        private LaneMovementController _lane;
        private JumpController _jump;
        private SlideController _slide;

        private Vector3 _bodyBasePosition;
        private Vector3 _bodyBaseScale;
        private Quaternion _bodyBaseRotation;
        private Quaternion _tailBaseRotation;

        private float _stridePhase;
        private float _lean;
        private float _slideBlend;
        private float _landingTimer;
        private float _stumbleTimer;
        private float _collectTimer;
        private float _blockedTimer;
        private float _blockedDirection;
        private float _landingStrength = 1f;
        private float _anticipationTimer;
        private float _hopTimer;
        private float _spinTimer;
        private float _leapTimer;
        private float _lastCoinTime = -10f;
        private int _streak;

        /// <summary>Coins collected in the current streak (P15).</summary>
        public int CoinStreak => _streak;

        /// <summary>Happy hops played (tests).</summary>
        public int HappyHops { get; private set; }

        /// <summary>
        /// P15: the leap over the finish line (the victory dance follows on the rig). Called by
        /// the race juice when the child's pet finishes.
        /// </summary>
        public void PlayFinishLeap()
        {
            _leapTimer = FinishLeapSeconds;
        }

        private bool _ready;

        private void Awake()
        {
            // Resolved here rather than through the controller, so this component does not
            // depend on the order Unity happens to wake the pet's components in.
            _runner = GetComponent<RunnerController>();
            _lane = GetComponent<LaneMovementController>();
            _jump = GetComponent<JumpController>();
            _slide = GetComponent<SlideController>();

            if (body == null || _runner == null)
            {
                GameLog.Warning(
                    "RunnerAnimationController needs a Body transform and a RunnerController. " +
                    "The pet will move correctly but will not react.", this);
                enabled = false;
                return;
            }

            _bodyBasePosition = body.localPosition;
            _bodyBaseScale = body.localScale;
            _bodyBaseRotation = body.localRotation;

            if (tail != null)
            {
                _tailBaseRotation = tail.localRotation;
            }

            _ready = true;
        }

        private void OnEnable()
        {
            if (!_ready)
            {
                return;
            }

            _lane.LaneChangeBlocked += OnLaneChangeBlocked;
            _jump.Landed += OnLanded;
            _jump.Jumped += OnJumped;
            _runner.Stumbled += OnStumbled;
            _runner.Collected += OnCollected;
        }

        private void OnDisable()
        {
            if (!_ready)
            {
                return;
            }

            _lane.LaneChangeBlocked -= OnLaneChangeBlocked;
            _jump.Landed -= OnLanded;
            _jump.Jumped -= OnJumped;
            _runner.Stumbled -= OnStumbled;
            _runner.Collected -= OnCollected;
        }

        /// <summary>
        /// Runs in LateUpdate so it always poses the pet after the controller has finished
        /// moving it, whatever order the components end up executing in.
        /// </summary>
        private void LateUpdate()
        {
            if (!_ready)
            {
                return;
            }

            RunnerTuning tuning = _runner.Tuning;
            if (tuning == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;

            // Composed as multipliers and offsets so several reactions can overlap - landing
            // while leaning out of a lane change, for instance - instead of fighting over the
            // transform.
            float squash = 1f;
            float widen = 1f;
            float offsetY = 0f;
            float offsetX = 0f;
            float tiltX = 0f;
            float leanZ = 0f;

            TickRunCycle(deltaTime, ref squash, ref offsetY);
            TickAirborne(tuning, ref squash, ref widen);
            TickLanding(deltaTime, ref squash, ref widen);
            TickSlide(tuning, deltaTime, ref squash, ref widen, ref tiltX);
            TickLean(tuning, deltaTime, ref leanZ);
            TickReactions(deltaTime, ref squash, ref widen, ref offsetX, ref leanZ);
            float spinY = 0f;
            TickJuice(deltaTime, ref squash, ref widen, ref offsetY, ref spinY);

            body.localPosition = new Vector3(
                _bodyBasePosition.x + offsetX,
                _bodyBasePosition.y + offsetY,
                _bodyBasePosition.z);

            body.localScale = new Vector3(
                _bodyBaseScale.x * widen,
                _bodyBaseScale.y * squash,
                _bodyBaseScale.z * widen);

            body.localRotation = _bodyBaseRotation * Quaternion.Euler(tiltX, spinY, leanZ);

            if (tail != null)
            {
                tail.localRotation = _tailBaseRotation *
                    Quaternion.Euler(0f, Mathf.Sin(_stridePhase * 2f) * tailWagDegrees, 0f);
            }
        }

        // -----------------------------------------------------------------
        // Pose contributions
        // -----------------------------------------------------------------

        private void TickRunCycle(float deltaTime, ref float squash, ref float offsetY)
        {
            // Distance-based, so the legs speed up with the race and slow with a stumble
            // without anything here knowing the speed curve exists. A stopped pet stands still.
            _stridePhase = Mathf.Repeat(
                _stridePhase + _runner.ForwardSpeed * deltaTime * stridesPerMetre * Mathf.PI * 2f,
                Mathf.PI * 2f);

            if (_jump.IsAirborne)
            {
                return;
            }

            float grounded = 1f - _slideBlend;
            float bounce = Mathf.Abs(Mathf.Sin(_stridePhase));

            offsetY += bounce * bobHeight * grounded;
            squash *= 1f - 0.05f * (1f - bounce) * grounded;
        }

        private void TickAirborne(RunnerTuning tuning, ref float squash, ref float widen)
        {
            if (!_jump.IsAirborne)
            {
                return;
            }

            float rise = _jump.NormalisedRise;
            float fall = tuning.TakeoffVelocity > 0f
                ? Mathf.Clamp01(-_jump.VerticalVelocity / tuning.TakeoffVelocity)
                : 0f;

            // Stretched on the way up, gathering itself on the way down.
            squash *= 1f + takeoffStretch * rise - takeoffStretch * 0.4f * fall;
            widen *= 1f - takeoffStretch * 0.5f * rise + takeoffStretch * 0.3f * fall;
        }

        private void TickLanding(float deltaTime, ref float squash, ref float widen)
        {
            if (_landingTimer <= 0f)
            {
                return;
            }

            _landingTimer -= deltaTime;

            float remaining = Mathf.Clamp01(_landingTimer / landingSquashSeconds);

            // Full squash on contact, springing back out. Sine rather than linear so it reads
            // as a bounce rather than a slide.
            float amount = Mathf.Sin(remaining * Mathf.PI * 0.5f) * _landingStrength;

            squash *= 1f - landingSquash * amount;
            widen *= 1f + landingSquash * 0.6f * amount;
        }

        private void TickSlide(
            RunnerTuning tuning, float deltaTime, ref float squash, ref float widen, ref float tiltX)
        {
            _slideBlend = Mathf.MoveTowards(
                _slideBlend, _slide.IsSliding ? 1f : 0f, slideBlendSpeed * deltaTime);

            if (_slideBlend <= 0f)
            {
                return;
            }

            squash *= Mathf.Lerp(1f, tuning.SlideHeightScale, _slideBlend);
            widen *= Mathf.Lerp(1f, 1.22f, _slideBlend);
            tiltX -= slideTiltDegrees * _slideBlend;
        }

        private void TickLean(RunnerTuning tuning, float deltaTime, ref float leanZ)
        {
            float fullSpeed = tuning.LaneSpacing / Mathf.Max(0.05f, tuning.LaneChangeDuration);
            float normalised = Mathf.Clamp(_lane.HorizontalVelocity / fullSpeed, -1f, 1f);

            // Leans into the turn: moving right tips the pet's top to the right.
            float target = -normalised * leanDegrees;

            _lean = Mathf.MoveTowards(_lean, target, leanResponseDegreesPerSecond * deltaTime);
            leanZ += _lean;
        }

        private void TickReactions(
            float deltaTime, ref float squash, ref float widen, ref float offsetX, ref float leanZ)
        {
            if (_stumbleTimer > 0f)
            {
                _stumbleTimer -= deltaTime;
                float remaining = Mathf.Clamp01(_stumbleTimer / stumbleSeconds);
                leanZ += Mathf.Sin(_stumbleTimer * 40f) * stumbleWobbleDegrees * remaining;
            }

            if (_collectTimer > 0f)
            {
                _collectTimer -= deltaTime;
                float pulse = Pulse(_collectTimer / collectSeconds) * collectPop;
                squash *= 1f + pulse;
                widen *= 1f + pulse;
            }

            if (_blockedTimer > 0f)
            {
                _blockedTimer -= deltaTime;
                offsetX += _blockedDirection * blockedNudgeDistance *
                           Pulse(_blockedTimer / BlockedNudgeSeconds);
            }
        }

        /// <summary>
        /// Zero at the start, one in the middle, zero at the end, given a remaining fraction
        /// counting down from 1. Used for the little there-and-back reactions.
        /// </summary>
        private void TickJuice(float deltaTime, ref float squash, ref float widen, ref float offsetY, ref float spinY)
        {
            if (_anticipationTimer > 0f)
            {
                // A crouch on push-off, overlapping the start of the stretch: reads as "ready... boing".
                _anticipationTimer -= deltaTime;
                float a = Pulse(_anticipationTimer / AnticipationSeconds) * anticipationSquash;
                squash *= 1f - a;
                widen *= 1f + a * 0.6f;
            }

            if (_hopTimer > 0f)
            {
                _hopTimer -= deltaTime;
                float h = Pulse(_hopTimer / HappyHopSeconds);
                offsetY += h * happyHopHeight;
                squash *= 1f + h * 0.08f;
            }

            if (_spinTimer > 0f)
            {
                _spinTimer -= deltaTime;
                float k = 1f - Mathf.Clamp01(_spinTimer / oopsSpinSeconds);
                spinY += 360f * (1f - (1f - k) * (1f - k));
            }

            if (_leapTimer > 0f)
            {
                _leapTimer -= deltaTime;
                float l = Pulse(_leapTimer / FinishLeapSeconds);
                offsetY += l * finishLeapHeight;
                squash *= 1f + l * 0.12f;
                widen *= 1f - l * 0.06f;
            }
        }

        private static float Pulse(float remainingFraction)
        {
            return Mathf.Sin(Mathf.Clamp01(1f - remainingFraction) * Mathf.PI);
        }

        // -----------------------------------------------------------------
        // Events
        // -----------------------------------------------------------------

        /// <summary>A heavier landing squashes harder, so a full hop reads differently from a hop cut short.</summary>
        private void OnLanded(float impactSpeed)
        {
            RunnerTuning tuning = _runner.Tuning;
            _landingStrength = tuning != null && tuning.TakeoffVelocity > 0f
                ? Mathf.Clamp(impactSpeed / tuning.TakeoffVelocity, 0.35f, 1f)
                : 1f;

            _landingTimer = landingSquashSeconds;
        }

        private void OnLaneChangeBlocked(int direction)
        {
            _blockedDirection = direction;
            _blockedTimer = BlockedNudgeSeconds;
        }

        private void OnJumped()
        {
            _anticipationTimer = AnticipationSeconds;
        }

        private void OnStumbled(ObstacleKind kind)
        {
            _stumbleTimer = stumbleSeconds;
            _spinTimer = oopsSpinSeconds;
            _streak = 0;
        }

        private void OnCollected(CollectibleKind kind)
        {
            _collectTimer = collectSeconds;
            if (kind != CollectibleKind.PawCoin)
            {
                return;
            }

            float now = Time.time;
            _streak = now - _lastCoinTime <= streakGapSeconds ? _streak + 1 : 1;
            _lastCoinTime = now;
            if (_streak % hopEveryCoins == 0 && !_jump.IsAirborne && !_slide.IsSliding)
            {
                _hopTimer = HappyHopSeconds;
                HappyHops++;
            }
        }
    }
}
