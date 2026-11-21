using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EdgePals.Player
{
    /// <summary>
    /// TEMPORARY test harness, not the real player controller.
    ///
    /// Module 3 needs something to run down the track so the track, obstacles, collectibles,
    /// checkpoints and finish line can actually be played and tested. This provides the
    /// smallest thing that does that: auto-run forward, snap between lanes, and timed
    /// jump/slide states.
    ///
    /// Module 2 replaces this entirely with the real pet controller: swipe input, proper
    /// physics, animation and feel. That controller implements <see cref="IRacer"/> and is
    /// dropped into the RaceDirector's Racer field in place of this component. Nothing in
    /// the track system needs to change.
    ///
    /// Keyboard controls (desktop testing only; the real game uses swipes):
    ///   A / Left arrow  - move left        D / Right arrow - move right
    ///   Space / W / Up  - jump             S / Down arrow  - slide
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PlaceholderRacer : MonoBehaviour, IRacer
    {
        [Header("Dependencies")]
        [Tooltip("Lane layout and action durations.")]
        [SerializeField]
        private TrackConfig trackConfig;

        [Tooltip("Supplies the current speed. Found from the scene if left empty.")]
        [SerializeField]
        private RaceDirector director;

        [Header("Placeholder feel")]
        [Tooltip("Height of the hop, in metres. Cosmetic only; clearing a barrier is decided " +
                 "by the jump timer, not by the height.")]
        [SerializeField]
        [Range(0.5f, 3f)]
        private float jumpHeight = 1.3f;

        [Tooltip("Body scale while sliding, so the slide reads visually.")]
        [SerializeField]
        [Range(0.2f, 0.9f)]
        private float slideHeightScale = 0.45f;

        [Tooltip("Visual body, scaled and raised for jump and slide. Optional.")]
        [SerializeField]
        private Transform body;

        private Rigidbody _rigidbody;
        private int _currentLane;
        private float _laneBlendTimer;
        private float _laneStartX;
        private float _laneTargetX;
        private float _jumpTimer;
        private float _slideTimer;
        private Vector3 _bodyBaseScale;

        public Transform Transform => transform;

        /// <summary>The stand-in is only ever used as the single player racer.</summary>
        public string DisplayName => "Player";

        public bool IsPlayerControlled => true;

        public int CurrentLane => _currentLane;

        public float DistanceTravelled => transform.position.z;

        public bool IsJumping => _jumpTimer > 0f;

        public bool IsSliding => _slideTimer > 0f;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();

            // Kinematic: movement is scripted, but a Rigidbody is required for the racer to
            // fire OnTriggerEnter against the static trigger colliders on the track.
            _rigidbody.isKinematic = true;
            _rigidbody.useGravity = false;

            if (body != null)
            {
                _bodyBaseScale = body.localScale;
            }
        }

        private void Start()
        {
            if (trackConfig == null)
            {
                GameLog.Error("PlaceholderRacer has no TrackConfig assigned.", this);
                enabled = false;
                return;
            }

            _currentLane = trackConfig.CentreLane;
            _laneStartX = trackConfig.GetLaneX(_currentLane);
            _laneTargetX = _laneStartX;
            _laneBlendTimer = trackConfig.LaneChangeDuration;

            Vector3 position = transform.position;
            position.x = _laneTargetX;
            transform.position = position;
        }

        private void Update()
        {
            if (trackConfig == null)
            {
                return;
            }

            ReadInput();
            TickActionTimers();
            MoveForwardAndAcrossLanes();
            UpdateBodyPose();
        }

        /// <summary>
        /// Reads the keyboard through the Input System. The project is configured for the new
        /// Input System only, so the legacy Input class would throw at runtime.
        /// </summary>
        private void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
            {
                TryChangeLane(-1);
            }
            else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                TryChangeLane(1);
            }

            if (keyboard.spaceKey.wasPressedThisFrame ||
                keyboard.wKey.wasPressedThisFrame ||
                keyboard.upArrowKey.wasPressedThisFrame)
            {
                TryJump();
            }

            if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
            {
                TrySlide();
            }
        }

        private void TryChangeLane(int direction)
        {
            int target = _currentLane + direction;
            if (!trackConfig.IsValidLane(target))
            {
                return;
            }

            _currentLane = target;
            _laneStartX = transform.position.x;
            _laneTargetX = trackConfig.GetLaneX(target);
            _laneBlendTimer = 0f;
        }

        private void TryJump()
        {
            // No double jump, and no jumping out of a slide: both would let the player pass
            // obstacle rows the validator proved should require a choice.
            if (IsJumping || IsSliding)
            {
                return;
            }

            _jumpTimer = trackConfig.JumpDuration;
        }

        private void TrySlide()
        {
            if (IsJumping || IsSliding)
            {
                return;
            }

            _slideTimer = trackConfig.SlideDuration;
        }

        private void TickActionTimers()
        {
            float deltaTime = Time.deltaTime;

            if (_jumpTimer > 0f)
            {
                _jumpTimer -= deltaTime;
            }

            if (_slideTimer > 0f)
            {
                _slideTimer -= deltaTime;
            }

            if (_laneBlendTimer < trackConfig.LaneChangeDuration)
            {
                _laneBlendTimer += deltaTime;
            }
        }

        private void MoveForwardAndAcrossLanes()
        {
            float speed = director != null ? director.CurrentSpeed : trackConfig.BaseForwardSpeed;

            float laneT = trackConfig.LaneChangeDuration <= 0f
                ? 1f
                : Mathf.Clamp01(_laneBlendTimer / trackConfig.LaneChangeDuration);

            // Smoothstep so the lane change eases instead of sliding linearly.
            float easedT = laneT * laneT * (3f - 2f * laneT);

            float height = 0f;
            if (IsJumping && trackConfig.JumpDuration > 0f)
            {
                float jumpT = 1f - (_jumpTimer / trackConfig.JumpDuration);
                height = Mathf.Sin(jumpT * Mathf.PI) * jumpHeight;
            }

            Vector3 position = transform.position;
            position.x = Mathf.Lerp(_laneStartX, _laneTargetX, easedT);
            position.y = height;
            position.z += speed * Time.deltaTime;

            // MovePosition keeps the kinematic body's collider in step with the transform,
            // so trigger events fire reliably at speed.
            _rigidbody.MovePosition(position);
        }

        private void UpdateBodyPose()
        {
            if (body == null)
            {
                return;
            }

            Vector3 scale = _bodyBaseScale;
            if (IsSliding)
            {
                scale.y = _bodyBaseScale.y * slideHeightScale;
            }

            body.localScale = scale;
        }

        public void OnObstacleHit(ObstacleKind kind)
        {
            // The speed penalty lives on the race director. A real controller would play a
            // stumble animation and a soft bump sound here.
            GameLog.Info("Placeholder racer bumped into " + kind + ".");
        }

        public void OnCollected(CollectibleKind kind)
        {
            // Module 2 will add a squash-and-stretch pop here.
        }
    }
}
