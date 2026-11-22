using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Player;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Race
{
    /// <summary>
    /// One racer's place in the race: its progress, its own speed, and its finish record.
    ///
    /// There is one of these on every pet, the child's included. That is the point - the
    /// player and the three rivals are the same kind of thing to the race manager, so
    /// ranking, finishing and restarting are written once rather than once for the player and
    /// again for the AI.
    ///
    /// It also owns the pet's stumble. In Module 3 the penalty lived on the RaceDirector,
    /// which was fine with a single racer and wrong with four: a rival tripping over a crate
    /// would have slowed the child down too.
    ///
    /// No Update of its own - <see cref="RaceManager"/> ticks it, so the whole field advances
    /// in a defined order inside a frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaceParticipant : MonoBehaviour
    {
        [Header("Identity")]
        [Tooltip("Which pet this racer is, e.g. 'puppy' or 'cat'. Set by the Race01 scene builder. " +
                 "Stable across races, so saves, networking and experiment logs can name the pet.")]
        [SerializeField]
        private string petId = string.Empty;

        [Header("Stumble")]
        [Tooltip("Speed multiplier the instant this pet hits an obstacle. EdgePals never fails " +
                 "a racer for a mistake; it costs momentum and nothing else.")]
        [SerializeField]
        [Range(0.2f, 1f)]
        private float stumbleSpeedMultiplier = 0.55f;

        [Tooltip("Seconds taken to recover full speed after a stumble.")]
        [SerializeField]
        [Range(0.2f, 3f)]
        private float stumbleRecoverySeconds = 1.1f;

        /// <summary>Seconds to reach full pace after GO for an average pet. Pet acceleration divides it.</summary>
        private const float BaseLaunchSeconds = 0.35f;

        /// <summary>Pace at the very first frame after GO, as a fraction of full speed.</summary>
        private const float LaunchStartFraction = 0.45f;

        private RunnerController _runner;
        private EdgePals.PowerUps.PowerUpController _powers;
        private float _petSpeed = 1f;
        private float _launchSeconds = BaseLaunchSeconds;
        private float _launchTimer;
        private float _baseStumbleRecoverySeconds;
        private IRacer _racer;
        private float _stumbleTimer;
        private float _finishDistance = 1f;

        /// <summary>
        /// This racer's slot in the race, 0 to 3, assigned by the race manager in field order.
        /// Every race event carries it, so listeners never need an object reference to tell
        /// racers apart. -1 until the race has been initialised.
        /// </summary>
        public int RacerId { get; private set; } = -1;

        /// <summary>Which pet this racer is. Empty when the scene builder did not set one.</summary>
        public string PetId => petId;

        /// <summary>The pet this participant speaks for.</summary>
        public IRacer Racer => _racer;

        public RunnerController Runner => _runner;

        public string DisplayName => _racer != null ? _racer.DisplayName : name;

        public bool IsPlayer => _racer != null && _racer.IsPlayerControlled;

        /// <summary>Metres from the start line. The single source of truth for ranking.</summary>
        public float DistanceTravelled => _racer != null ? _racer.DistanceTravelled : 0f;

        /// <summary>Race completion from 0 to 1, for the progress bar.</summary>
        public float Progress => Mathf.Clamp01(DistanceTravelled / _finishDistance);

        public bool HasFinished { get; private set; }

        /// <summary>
        /// Seconds from GO to crossing the line. Reconstructed to sub-frame accuracy from how
        /// far past the line the pet already was, so two pets crossing on the same frame still
        /// get different, correct times.
        /// </summary>
        public float FinishTime { get; private set; }

        /// <summary>Current place, 1 is the lead. Written by <see cref="RaceStandings"/>.</summary>
        public int Position { get; internal set; } = 1;

        /// <summary>How many obstacles this pet has stumbled on.</summary>
        public int ObstacleHits { get; private set; }

        /// <summary>Skill pace from the AI profile. Always exactly 1 for the player.</summary>
        public float SkillMultiplier { get; private set; } = 1f;

        /// <summary>
        /// The race manager's friendly catch-up nudge. Only ever applied to rivals, and
        /// bounded - see <see cref="RaceManager"/>.
        /// </summary>
        public float AssistMultiplier { get; internal set; } = 1f;

        /// <summary>True while the countdown is still running, so nobody jumps the start.</summary>
        public bool IsFrozen { get; private set; } = true;

        /// <summary>True while this pet is still slowed from a stumble.</summary>
        public bool IsStumbling => _stumbleTimer > 0f;

        /// <summary>Wires the participant to its pet. Called by the manager before the countdown.</summary>
        public void Initialise(float finishDistance, float skillMultiplier)
        {
            _runner = GetComponent<RunnerController>();
            _racer = GetComponent<IRacer>();
            _powers = GetComponent<EdgePals.PowerUps.PowerUpController>();

            if (_racer == null)
            {
                GameLog.Error("RaceParticipant needs a component implementing IRacer.", this);
                enabled = false;
                return;
            }

            _finishDistance = Mathf.Max(1f, finishDistance);
            SkillMultiplier = Mathf.Max(0.01f, skillMultiplier);

            if (_runner != null)
            {
                _runner.Stumbled -= HandleStumble;
                _runner.Stumbled += HandleStumble;
                ApplyPetStats(_runner.Stats);

                if (string.IsNullOrEmpty(petId) && _runner.Pet != null)
                {
                    petId = _runner.Pet.PetId;
                }
            }

            ResetForRestart();
        }

        /// <summary>Gives the racer its slot number. Called by the race manager before the countdown.</summary>
        internal void AssignRacerId(int racerId)
        {
            RacerId = racerId;
        }

        /// <summary>Sets which pet this racer is. Used by the race setup tooling.</summary>
        public void SetPetId(string id)
        {
            petId = id ?? string.Empty;
        }

        /// <summary>Overrides the stumble feel, so an AI profile can recover differently.</summary>
        public void SetStumbleTuning(float speedMultiplier, float recoverySeconds)
        {
            stumbleSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.2f, 1f);
            _baseStumbleRecoverySeconds = Mathf.Clamp(recoverySeconds, 0.2f, 3f);
            ApplyPetStats(_runner != null ? _runner.Stats : PetStats.Default);
        }

        /// <summary>Pace, launch and recovery from the pet's (already clamped) stats.</summary>
        private void ApplyPetStats(PetStats stats)
        {
            if (_baseStumbleRecoverySeconds <= 0f)
            {
                _baseStumbleRecoverySeconds = stumbleRecoverySeconds;
            }

            _petSpeed = stats.speedMultiplier > 0f ? stats.speedMultiplier : 1f;
            _launchSeconds = BaseLaunchSeconds / Mathf.Max(0.1f, stats.acceleration > 0f ? stats.acceleration : 1f);
            stumbleRecoverySeconds = Mathf.Clamp(
                _baseStumbleRecoverySeconds * (stats.stumbleRecovery > 0f ? stats.stumbleRecovery : 1f), 0.2f, 3f);
        }

        private void OnDestroy()
        {
            if (_runner != null)
            {
                _runner.Stumbled -= HandleStumble;
            }
        }

        /// <summary>Puts the pet back on the start line, frozen and unfinished.</summary>
        public void ResetForRestart()
        {
            HasFinished = false;
            FinishTime = 0f;
            Position = 1;
            ObstacleHits = 0;
            _stumbleTimer = 0f;
            AssistMultiplier = 1f;
            IsFrozen = true;
            _launchTimer = 0f;

            if (_powers != null)
            {
                _powers.ResetState();
            }

            if (_runner != null)
            {
                _runner.ResetToStart();
                _runner.InputEnabled = false;
            }

            ApplySpeed();
        }

        /// <summary>Stops the pet where it is and takes its controls away (Endless: out of hearts).</summary>
        public void Halt()
        {
            IsFrozen = true;
            if (_runner != null)
            {
                _runner.InputEnabled = false;
            }

            ApplySpeed();
        }

        /// <summary>Called on GO. From here the pet moves and takes commands.</summary>
        public void Release()
        {
            IsFrozen = false;
            _launchTimer = _launchSeconds;

            if (_runner != null)
            {
                _runner.InputEnabled = true;
            }

            ApplySpeed();
        }

        /// <summary>Advances the stumble recovery and writes this pet's speed.</summary>
        public void Tick(float deltaTime)
        {
            if (_stumbleTimer > 0f)
            {
                _stumbleTimer = Mathf.Max(0f, _stumbleTimer - deltaTime);
            }

            if (_launchTimer > 0f)
            {
                _launchTimer = Mathf.Max(0f, _launchTimer - deltaTime);
            }

            // Power-up timers run on race time: nothing ticks before GO or while paused.
            if (_powers != null && !HasFinished)
            {
                _powers.Tick(deltaTime);
            }

            ApplySpeed();
        }

        /// <summary>
        /// Records this pet crossing the line. Idempotent: the trigger volume, the distance
        /// safety net and a re-entered collider can all report the same crossing, and only the
        /// first of them counts.
        /// </summary>
        public bool MarkFinished(float finishTime)
        {
            if (HasFinished)
            {
                return false;
            }

            HasFinished = true;
            FinishTime = Mathf.Max(0f, finishTime);

            if (_runner != null)
            {
                _runner.InputEnabled = false;
            }

            ApplySpeed();
            return true;
        }

        private void HandleStumble(ObstacleKind kind)
        {
            ObstacleHits++;
            _stumbleTimer = stumbleRecoverySeconds;
        }

        /// <summary>
        /// The one place this pet's speed is decided.
        ///
        /// Everything multiplies: the countdown freeze and the finish are absolute zeros, and
        /// skill, the catch-up nudge and the stumble recovery scale what is left. The track's
        /// own pace belongs to the RaceDirector, and none of this touches it.
        /// </summary>
        private void ApplySpeed()
        {
            if (_runner == null)
            {
                return;
            }

            if (IsFrozen || HasFinished)
            {
                _runner.SpeedMultiplier = 0f;
                return;
            }

            float multiplier = SkillMultiplier * AssistMultiplier * _petSpeed;

            if (_powers != null)
            {
                multiplier *= _powers.State.SpeedMultiplier;
            }

            // Off the line: pets with better acceleration reach full pace a little sooner.
            if (_launchTimer > 0f && _launchSeconds > 0f)
            {
                multiplier *= Mathf.Lerp(LaunchStartFraction, 1f, 1f - _launchTimer / _launchSeconds);
            }

            if (_stumbleTimer > 0f && stumbleRecoverySeconds > 0f)
            {
                // Ramp back up rather than snapping, so a bump reads as a stumble.
                float recovered = 1f - Mathf.Clamp01(_stumbleTimer / stumbleRecoverySeconds);
                multiplier *= Mathf.Lerp(stumbleSpeedMultiplier, 1f, recovered);
            }

            _runner.SpeedMultiplier = multiplier;
        }
    }
}
