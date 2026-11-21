using System;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Player
{
    /// <summary>
    /// The pet. Auto-runs forward, and turns player commands into lane changes, hops and
    /// slides.
    ///
    /// This class is the owner and the referee, not the implementation: sideways movement
    /// lives in <see cref="LaneMovementController"/>, height in <see cref="JumpController"/>,
    /// crouching in <see cref="SlideController"/>, gestures in <see cref="MobileSwipeInput"/>
    /// and <see cref="KeyboardRunnerInput"/>, and every visual in
    /// <see cref="RunnerAnimationController"/>. What this class decides is what a command is
    /// allowed to do right now, and in what order the pieces run inside a frame.
    ///
    /// It implements <see cref="IRacer"/>, which is the whole of what the Module 3 track
    /// system knows about the player.
    ///
    /// Two rules are worth stating outright, because they are the difference between a fair
    /// race and an exploitable one:
    ///
    ///   No double jump, and no jumping out of a slide. The track validator proved each
    ///   obstacle row is solvable by one deliberate action; stacking two would let a player
    ///   through rows that are meant to require a choice.
    ///
    ///   An action asked for at a moment it cannot happen is remembered for a fraction of a
    ///   second and fires the instant it becomes legal. A swipe during a jump is a player
    ///   thinking ahead, not a mistake, and dropping it feels like the game ignoring them.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(LaneMovementController), typeof(JumpController))]
    [RequireComponent(typeof(SlideController))]
    public sealed class RunnerController : MonoBehaviour, IRacer
    {
        [Header("Identity")]
        [Tooltip("Name shown in the HUD and the results table.")]
        [SerializeField]
        private string displayName = "Player";

        [Tooltip("Tick for the pet the person is controlling. Untick for an AI competitor: " +
                 "it is what decides who collectibles belong to and who the HUD follows.")]
        [SerializeField]
        private bool isPlayerControlled = true;

        [Tooltip("Lane this pet starts in. Leave at -1 for the centre lane. Set per racer so " +
                 "a four-pet starting grid keeps its shape, including after a restart.")]
        [SerializeField]
        private int startLane = -1;

        [Header("Configuration")]
        [Tooltip("How the pet feels to control. Required.")]
        [SerializeField]
        private RunnerConfig runnerConfig;

        [Tooltip("The pet's handling and identity. Optional: without one the pet uses the plain " +
                 "RunnerConfig values (placeholder pets, the RunnerTest scene).")]
        [SerializeField]
        private PetDefinition petDefinition;

        [Tooltip("The track's lane layout and validated action timings. Optional: without one " +
                 "the pet uses the RunnerConfig's own lane and timing values, which is how the " +
                 "standalone RunnerTest scene works.")]
        [SerializeField]
        private TrackConfig trackConfig;

        [Header("Scene references")]
        [Tooltip("Supplies the forward speed, which ramps across the race and drops after a " +
                 "stumble. Found through the ServiceLocator when left empty, and simply not " +
                 "used when there is no race in the scene.")]
        [SerializeField]
        private RaceDirector raceDirector;

        [Header("Debug")]
        [Tooltip("Log the resolved tuning once at startup. Editor and development builds only.")]
        [SerializeField]
        private bool logTuningOnStart = true;

        private LaneMovementController _lane;
        private JumpController _jump;
        private SlideController _slide;
        private Rigidbody _rigidbody;
        private IRunnerInput[] _inputSources;
        private EdgePals.PowerUps.PowerUpController _powers;

        private RunnerTuning _tuning;
        private Vector3 _position;
        private float _groundHeight;
        private float _startDistance;
        private int _resolvedStartLane;

        private float _jumpBufferTimer;
        private float _slideBufferTimer;

        private bool _isReady;

        /// <summary>The pet this controller runs as, or null for a generic runner.</summary>
        public PetDefinition Pet => petDefinition;

        /// <summary>The pet's handling, clamped to the fair envelope. Default stats without a pet.</summary>
        public PetStats Stats { get; private set; } = PetStats.Default;

        /// <summary>Resolved tuning, or null before Start has run.</summary>
        public RunnerTuning Tuning => _tuning;

        public LaneMovementController Lane => _lane;

        public JumpController Jump => _jump;

        public SlideController Slide => _slide;

        /// <summary>Current forward speed in metres/second, after the multiplier.</summary>
        public float ForwardSpeed { get; private set; }

        /// <summary>
        /// Scales this pet's forward speed. One means exactly the track's own pace.
        ///
        /// Everything that makes one racer faster or slower than another goes through here:
        /// AI skill, the stumble penalty, and the freeze before the countdown reaches GO. The
        /// controller deliberately does not know which of those is currently asking - that
        /// belongs to the pet's RaceParticipant.
        /// </summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>
        /// Whether commands are acted on. Cleared during the countdown and once this pet has
        /// finished, so a swipe after the line cannot still steer the pet.
        /// </summary>
        public bool InputEnabled { get; set; } = true;

        /// <summary>
        /// P15: an optional gate in front of every command (Puppy School uses it to hold back a
        /// wrong swipe while it is teaching one move). Null lets everything through.
        /// </summary>
        public Predicate<RunnerCommand> CommandFilter { get; set; }

        /// <summary>P15: a command that passed every gate (whatever device it came from).</summary>
        public event Action<RunnerCommand> CommandAccepted;

        /// <summary>Raised when the pet fails to avoid an obstacle, for the stumble reaction.</summary>
        public event Action<ObstacleKind> Stumbled;

        /// <summary>Raised when the pet picks something up, for the collect pop.</summary>
        public event Action<CollectibleKind> Collected;

        // -----------------------------------------------------------------
        // IRacer - everything the track system knows about the player
        // -----------------------------------------------------------------

        public Transform Transform => transform;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;

        public bool IsPlayerControlled => isPlayerControlled;

        public int CurrentLane => _lane != null ? _lane.CurrentLane : 0;

        /// <summary>
        /// Metres from the start line. The track places its segments, checkpoints and finish
        /// line at absolute Z, so distance and world Z are deliberately the same number.
        /// </summary>
        public float DistanceTravelled => _position.z;

        public bool IsJumping => _jump != null && _jump.IsAirborne;

        public bool IsSliding => _slide != null && _slide.IsSliding;

        // -----------------------------------------------------------------
        // P11 puppet mode: another player's pet (or a bot simulated on the host), shown from
        // the network. It runs the same lane, jump and slide controllers - so the rig, face
        // and fur animate exactly like a local pet - but its distance comes from the network
        // and it ignores input, obstacles and pickups. Offline races never use this.
        // -----------------------------------------------------------------

        private float _puppetDistance;

        /// <summary>Driven by the network instead of its own simulation.</summary>
        public bool IsPuppet { get; private set; }

        public void SetPuppet(bool puppet)
        {
            IsPuppet = puppet;
            _puppetDistance = _position.z;
            _jumpBufferTimer = 0f;
            _slideBufferTimer = 0f;
        }

        /// <summary>The latest interpolated network state for a puppet. Call every frame.</summary>
        public void ApplyPuppetState(float distance, int lane, bool airborne, bool sliding, float speed)
        {
            if (!IsPuppet || !_isReady)
            {
                return;
            }

            _puppetDistance = distance;
            ForwardSpeed = Mathf.Max(0f, speed);
            if (_tuning.IsValidLane(lane) && lane != _lane.CurrentLane)
            {
                int step = lane - _lane.CurrentLane;
                if (Mathf.Abs(step) == 1 && !_lane.IsChangingLanes)
                {
                    _lane.RequestLaneChange(step);
                }
                else if (Mathf.Abs(step) > 1)
                {
                    _lane.Initialise(_tuning, lane);
                }
            }

            if (airborne && !_jump.IsAirborne && !_slide.IsSliding)
            {
                _jump.TryJump();
            }

            if (sliding && !_slide.IsSliding && !_jump.IsAirborne)
            {
                _slide.TrySlide();
            }
        }

        /// <summary>A puppet's stumble, for the face and rig only (its speed comes from the network).</summary>
        public void PuppetStumble(ObstacleKind kind)
        {
            if (IsPuppet)
            {
                Stumbled?.Invoke(kind);
            }
        }

        public void OnObstacleHit(ObstacleKind kind)
        {
            // The speed penalty is the race director's business; this is only the reaction.
            GameLog.Info("Pet stumbled on " + kind + ".", this);
            Stumbled?.Invoke(kind);
        }

        public void OnCollected(CollectibleKind kind)
        {
            Collected?.Invoke(kind);
        }

        // -----------------------------------------------------------------
        // Lifecycle
        // -----------------------------------------------------------------

        private void Awake()
        {
            PhysicsLayers.MakeRacer(gameObject);
            _lane = GetComponent<LaneMovementController>();
            _jump = GetComponent<JumpController>();
            _slide = GetComponent<SlideController>();
            _rigidbody = GetComponent<Rigidbody>();
            _powers = GetComponent<EdgePals.PowerUps.PowerUpController>();

            // In Awake, not Start: the race manager reads the stats while initialising the
            // field, before this component's Start has run.
            if (petDefinition != null)
            {
                Stats = petDefinition.Stats.Clamped(petDefinition.DisplayName, this);
            }

            // Every input component on the pet is listened to, so touch and keyboard are two
            // independent sources rather than two branches in one script.
            _inputSources = GetComponents<IRunnerInput>();

            // Kinematic: the controller owns the pet's position and physics never pushes it
            // around. The Rigidbody is still required, because a collider without one does not
            // reliably raise trigger events against the static volumes on the track.
            _rigidbody.isKinematic = true;
            _rigidbody.useGravity = false;
            _rigidbody.interpolation = RigidbodyInterpolation.None;
        }

        private void OnEnable()
        {
            SubscribeToInput(true);
        }

        private void OnDisable()
        {
            SubscribeToInput(false);
        }

        private void Start()
        {
            if (runnerConfig == null)
            {
                GameLog.Error(
                    "RunnerController has no RunnerConfig assigned. The pet cannot move.", this);
                enabled = false;
                return;
            }

            if (raceDirector == null && ServiceLocator.TryGet(out RaceDirector registered))
            {
                raceDirector = registered;
            }

            if (trackConfig == null && raceDirector != null)
            {
                trackConfig = raceDirector.Config;
            }

            PetStats? petStats = petDefinition != null ? Stats : (PetStats?)null;
            _tuning = new RunnerTuning(runnerConfig, trackConfig, petStats);
            _tuning.WarnIfSlowerThanTrack(trackConfig, this);

            if (logTuningOnStart)
            {
                GameLog.Info(_tuning.Describe(), this);
            }

            _position = transform.position;

            // Wherever the pet was placed is the ground. Lets a designer sit a pet on a raised
            // start platform without every height in the controller needing an offset.
            _groundHeight = _position.y;

            // And wherever it was placed is its grid slot, so a restart puts it back on the
            // same square rather than stacking the whole field in the middle of the track.
            _startDistance = _position.z;
            _resolvedStartLane = _tuning.IsValidLane(startLane) ? startLane : _tuning.CentreLane;

            _lane.Initialise(_tuning, _resolvedStartLane);
            _jump.Initialise(_tuning, _groundHeight);
            _slide.Initialise(_tuning);

            _position.x = _lane.HorizontalPosition;
            _position.y = _jump.DisplayHeight;
            transform.position = _position;

            _isReady = true;
            _puppetDistance = _position.z;
        }

        private void Update()
        {
            if (!_isReady)
            {
                return;
            }

            // A frame spike - a hitch, or the long first frame after a scene load - would
            // otherwise move the pet several metres in one step, straight through a trigger
            // volume. Capping the step trades a little lost distance for never skipping an
            // obstacle, which is the right way round.
            float deltaTime = Mathf.Min(Time.deltaTime, _tuning.MaxSimulationStep);

            _lane.Tick(deltaTime);
            _jump.Tick(deltaTime);
            _slide.Tick(deltaTime);

            if (IsPuppet)
            {
                _position.z = _puppetDistance;
                _position.x = _lane.HorizontalPosition;
                _position.y = _jump.DisplayHeight;
                transform.position = _position;
                _rigidbody.MovePosition(_position);
                return;
            }

            // After the ticks, so an action buffered while airborne or crouching fires on the
            // very frame it becomes legal rather than one frame later.
            ConsumeBufferedActions(deltaTime);

            ForwardSpeed = ResolveForwardSpeed() * Mathf.Max(0f, SpeedMultiplier);

            // Nothing outruns the speed the track was validated at: row spacing assumes it.
            // The one exception is Zoomies, and only because the pet is obstacle-immune for
            // the whole boost and its slow-down, so the spacing no longer matters.
            bool immune = _powers != null && _powers.State.IsObstacleImmune;
            if (trackConfig != null && ForwardSpeed > trackConfig.MaxForwardSpeed && !immune)
            {
                ForwardSpeed = trackConfig.MaxForwardSpeed;
            }
            _position.z += ForwardSpeed * deltaTime;
            _position.x = _lane.HorizontalPosition;
            _position.y = _jump.DisplayHeight;

            // Written straight to the transform, so the pose the player sees is exactly the
            // pose the controller computed, at any frame rate and with no interpolation lag.
            transform.position = _position;

            // Then handed to the body as well. It is the same value, so nothing fights: this
            // exists to keep the kinematic Rigidbody awake and its target in step with the
            // transform, because a sleeping body is the one way a fast racer can pass straight
            // through a trigger volume without the track ever hearing about it.
            _rigidbody.MovePosition(_position);
        }

        /// <summary>
        /// Puts the pet back on its own grid slot. For a retry, and for the Edge Computing
        /// experiments, which need to replay an identical run.
        /// </summary>
        public void ResetToStart()
        {
            ResetToStart(_startDistance, _resolvedStartLane);
        }

        /// <summary>
        /// Puts the pet at an explicit distance and lane. The no-argument version is the one
        /// a race restart wants; this is for tooling and for the experiment harness.
        /// </summary>
        public void ResetToStart(float distance, int lane)
        {
            if (!_isReady)
            {
                return;
            }

            _lane.Initialise(_tuning, _tuning.IsValidLane(lane) ? lane : _tuning.CentreLane);
            _jump.ResetToGround();
            _slide.CancelSlide();

            _jumpBufferTimer = 0f;
            _slideBufferTimer = 0f;

            for (int i = 0; i < _inputSources.Length; i++)
            {
                _inputSources[i].ResetInput();
            }

            _position = new Vector3(_lane.HorizontalPosition, _groundHeight, distance);
            transform.position = _position;
            _rigidbody.position = _position;
        }

        // -----------------------------------------------------------------
        // Input
        // -----------------------------------------------------------------

        private void SubscribeToInput(bool subscribe)
        {
            if (_inputSources == null)
            {
                return;
            }

            for (int i = 0; i < _inputSources.Length; i++)
            {
                IRunnerInput source = _inputSources[i];
                if (source == null)
                {
                    continue;
                }

                if (subscribe)
                {
                    source.CommandIssued += HandleCommand;
                }
                else
                {
                    source.CommandIssued -= HandleCommand;
                    source.ResetInput();
                }
            }
        }

        /// <summary>
        /// Issues a command as if it came from the input device (P09: the HUD's signature
        /// button). Goes through exactly the same gate as a swipe.
        /// </summary>
        public void IssueCommand(RunnerCommand command)
        {
            HandleCommand(command);
        }

        /// <summary>
        /// The one place a player command turns into an action, whatever device it came from.
        /// </summary>
        private void HandleCommand(RunnerCommand command)
        {
            // Gated on this pet's own state, not the race's: a pet that has finished stops
            // taking commands while the rest of the field is still running. A paused game
            // (time scale 0) takes none either, so nothing queues up behind the pause menu.
            if (!_isReady || !InputEnabled || IsPuppet || Time.timeScale <= 0f)
            {
                return;
            }

            if (CommandFilter != null && !CommandFilter(command))
            {
                return;
            }

            CommandAccepted?.Invoke(command);

            switch (command)
            {
                case RunnerCommand.MoveLeft:
                    _lane.RequestLaneChange(-1);
                    break;

                case RunnerCommand.MoveRight:
                    _lane.RequestLaneChange(1);
                    break;

                case RunnerCommand.Jump:
                    // Tried immediately so a legal jump has no added latency at all, and only
                    // remembered when it could not happen yet.
                    if (!TryJumpNow())
                    {
                        _jumpBufferTimer = _tuning.JumpInputBuffer;
                    }

                    break;

                case RunnerCommand.Slide:
                    if (!TrySlideNow())
                    {
                        _slideBufferTimer = _tuning.SlideInputBuffer;
                    }

                    break;

                case RunnerCommand.UseSignature:
                    if (_powers != null)
                    {
                        _powers.TryUseSignature();
                    }

                    break;
            }
        }

        private void ConsumeBufferedActions(float deltaTime)
        {
            if (_jumpBufferTimer > 0f)
            {
                _jumpBufferTimer -= deltaTime;
                if (TryJumpNow())
                {
                    _jumpBufferTimer = 0f;
                }
            }

            if (_slideBufferTimer > 0f)
            {
                _slideBufferTimer -= deltaTime;
                if (TrySlideNow())
                {
                    _slideBufferTimer = 0f;
                }
            }
        }

        /// <summary>
        /// A hop is legal only with both feet on the ground and not mid-slide. Both halves of
        /// that matter: the first stops a double jump, the second stops a slide being cut
        /// short into a jump to beat a row that should have cost a decision.
        /// </summary>
        private bool TryJumpNow()
        {
            if (_jump.IsAirborne || _slide.IsSliding)
            {
                return false;
            }

            return _jump.TryJump();
        }

        /// <summary>
        /// A slide is legal only on the ground. Sliding out of the air would double as a fast
        /// fall, which is a second way past a jumpable row.
        /// </summary>
        private bool TrySlideNow()
        {
            if (_jump.IsAirborne || _slide.IsSliding)
            {
                return false;
            }

            return _slide.TrySlide();
        }

        // -----------------------------------------------------------------
        // Motion
        // -----------------------------------------------------------------

        private float ResolveForwardSpeed()
        {
            if (raceDirector != null && runnerConfig.UseRaceDirectorSpeed)
            {
                // The track's pace, shared by the whole field. Zero before the race starts,
                // so every pet waits on the start line without any extra state here. What
                // makes this pet different from the one next to it is SpeedMultiplier.
                return raceDirector.BaseSpeed;
            }

            return runnerConfig.ForwardSpeed;
        }

        /// <summary>
        /// Sets the pet's name and whether a person is driving it. Used by the race setup
        /// tooling, which builds the three rivals from the same prefab as the player.
        /// </summary>
        public void SetIdentity(string racerName, bool playerControlled)
        {
            displayName = racerName;
            isPlayerControlled = playerControlled;
        }

        /// <summary>Sets which pet this is. Used by the pet prefab builder.</summary>
        public void SetPet(PetDefinition pet)
        {
            petDefinition = pet;
        }

        /// <summary>Sets the grid lane. Used by the race setup tooling. -1 means the centre.</summary>
        public void SetStartLane(int lane)
        {
            startLane = lane;
        }
    }
}
