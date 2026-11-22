using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Player;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Race
{
    /// <summary>
    /// Owns the race's <see cref="RaceEvents"/> hub and fills it from the events the existing
    /// gameplay components already raise - so nothing in the pet, track or race code had to
    /// learn about the hub.
    ///
    /// The one fact nobody raised before is <see cref="RaceEventType.ObstacleCleared"/>. It is
    /// derived here from the validated obstacle rows: when a racer is safely past a row and
    /// did not stumble while approaching it, the row counts as cleared.
    ///
    /// Runs after the RaceManager (-200) and RaceDirector (-100), so the field and the track
    /// plan exist by the time it binds to them.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class RaceEventRelay : MonoBehaviour
    {
        [Header("Scene references")]
        [Tooltip("The race whose events are republished. Found through the ServiceLocator when empty.")]
        [SerializeField]
        private RaceManager raceManager;

        [Tooltip("The track director, for pickups and checkpoints. Found through the ServiceLocator when empty.")]
        [SerializeField]
        private RaceDirector raceDirector;

        [Header("Position samples")]
        [Tooltip("How often each racer's position is published, per second. The network layer " +
                 "and the Edge simulation use these as position-update tasks.")]
        [SerializeField]
        [Range(1f, 30f)]
        private float positionSamplesPerSecond = 10f;

        [Header("Obstacle clearing")]
        [Tooltip("Extra metres past a row's last possible obstacle before the row counts as cleared. " +
                 "Added to the TrackConfig's row grouping tolerance (obstacles in one row can sit that far " +
                 "past the row's distance), and must cover half an obstacle's depth, the racer's radius and " +
                 "one physics step, so a late stumble still counts as a hit.")]
        [SerializeField]
        [Range(0.5f, 3f)]
        private float clearMarginMetres = 1.5f;

        [Tooltip("A stumble this many metres before a row's centre (or later) is attributed to that " +
                 "row. Must stay below the minimum row spacing in the TrackConfig.")]
        [SerializeField]
        [Range(1f, 5f)]
        private float hitAttributionMetres = 3f;

        private readonly List<RacerBinding> _bindings = new List<RacerBinding>(4);
        private RaceEvents _events;
        private IReadOnlyList<ObstacleRow> _rows;
        private bool _bound;
        private float _clearDistance;

        // P06: world borders, and the next one the player has not crossed yet.
        private IReadOnlyList<WorldTransition> _transitions;
        private int[] _transitionWorldHashes = new int[0];
        private int _nextTransition;

        /// <summary>The hub this relay publishes to.</summary>
        public RaceEvents Events => _events;

        private void Awake()
        {
            _events = new RaceEvents();
            ServiceLocator.Register(_events);
        }

        private void Start()
        {
            if (raceManager == null)
            {
                ServiceLocator.TryGet(out raceManager);
            }

            if (raceDirector == null)
            {
                ServiceLocator.TryGet(out raceDirector);
            }

            if (raceManager == null || raceDirector == null)
            {
                GameLog.Warning("RaceEventRelay needs a RaceManager and a RaceDirector. No race events will be raised.", this);
                enabled = false;
                return;
            }

            _rows = raceDirector.Plan != null ? raceDirector.Plan.Rows : null;
            _transitions = raceDirector.Plan != null ? raceDirector.Plan.WorldTransitions : null;
            if (_transitions != null)
            {
                _transitionWorldHashes = new int[_transitions.Count];
                for (int i = 0; i < _transitions.Count; i++)
                {
                    EdgePals.Worlds.WorldTheme to = _transitions[i].To;
                    _transitionWorldHashes[i] = to != null ? SeedUtility.StableHash(to.WorldId) : 0;
                }
            }
            float grouping = raceDirector.Config != null ? raceDirector.Config.RowGroupingTolerance : 1.5f;
            _clearDistance = grouping + clearMarginMetres;

            IReadOnlyList<RaceParticipant> field = raceManager.Participants;
            for (int i = 0; i < field.Count; i++)
            {
                if (field[i] != null)
                {
                    _bindings.Add(new RacerBinding(this, field[i]));
                }
            }

            raceManager.StateChanged += HandleStateChanged;
            raceManager.RacerFinished += HandleRacerFinished;
            raceDirector.CollectibleCollected += HandleCollected;
            raceDirector.CoinsAwarded += HandleCoinsAwarded;
            raceDirector.CheckpointPassed += HandleCheckpoint;
            _bound = true;

            for (int i = 0; i < _bindings.Count; i++)
            {
                RaceParticipant participant = _bindings[i].Participant;
                Raise(RaceEventType.RacerSpawned, participant, participant.IsPlayer ? 1 : 0);
            }
        }

        private void OnDestroy()
        {
            if (_bound)
            {
                if (raceManager != null)
                {
                    raceManager.StateChanged -= HandleStateChanged;
                    raceManager.RacerFinished -= HandleRacerFinished;
                }

                if (raceDirector != null)
                {
                    raceDirector.CollectibleCollected -= HandleCollected;
                    raceDirector.CoinsAwarded -= HandleCoinsAwarded;
                    raceDirector.CheckpointPassed -= HandleCheckpoint;
                }
            }

            for (int i = 0; i < _bindings.Count; i++)
            {
                _bindings[i].Unbind();
            }

            _bindings.Clear();

            if (ServiceLocator.TryGet(out RaceEvents registered) && ReferenceEquals(registered, _events))
            {
                ServiceLocator.Unregister<RaceEvents>();
            }

            _events?.Clear();
        }

        private void LateUpdate()
        {
            if (raceManager.State != RaceState.Racing)
            {
                return;
            }

            float sampleInterval = 1f / positionSamplesPerSecond;
            float deltaTime = Time.deltaTime;

            DetectWorldChange();

            for (int i = 0; i < _bindings.Count; i++)
            {
                RacerBinding binding = _bindings[i];
                if (binding.Participant == null)
                {
                    continue;
                }

                DetectClearedRows(binding);

                binding.SampleTimer -= deltaTime;
                if (binding.SampleTimer <= 0f)
                {
                    binding.SampleTimer += sampleInterval;
                    if (binding.SampleTimer < 0f)
                    {
                        binding.SampleTimer = sampleInterval;
                    }

                    RaisePositionSample(binding.Participant);
                }
            }
        }

        // -----------------------------------------------------------------
        // Derived events
        // -----------------------------------------------------------------

        private void DetectClearedRows(RacerBinding binding)
        {
            if (_rows == null)
            {
                return;
            }

            float distance = binding.Participant.DistanceTravelled;

            while (binding.NextRowIndex < _rows.Count &&
                   distance >= _rows[binding.NextRowIndex].Distance + _clearDistance)
            {
                ObstacleRow row = _rows[binding.NextRowIndex];
                bool stumbledOnRow = binding.LastHitDistance >= row.Distance - hitAttributionMetres;

                if (!stumbledOnRow)
                {
                    int lane = binding.Participant.Racer.CurrentLane;
                    Raise(RaceEventType.ObstacleCleared, binding.Participant,
                        (int)row.GetAction(lane), binding.NextRowIndex, row.Distance);
                }

                binding.NextRowIndex++;
            }
        }

        /// <summary>
        /// WorldChanged, once per gateway: when the player passes the gateway's middle, which is
        /// where the WorldBlender's cross-fade is half way. Race-wide in meaning (the HUD, music
        /// and Edge layer follow the player's view), stamped with the player's racer id.
        /// </summary>
        private void DetectWorldChange()
        {
            RaceParticipant player = raceManager.Player;
            if (_transitions == null || player == null)
            {
                return;
            }

            float distance = player.DistanceTravelled;
            while (_nextTransition < _transitions.Count && distance >= _transitions[_nextTransition].MidDistance)
            {
                WorldTransition transition = _transitions[_nextTransition];
                Raise(RaceEventType.WorldChanged, player, transition.ToLeg, _transitionWorldHashes[_nextTransition],
                    transition.MidDistance);
                _nextTransition++;
            }
        }

        private void RaisePositionSample(RaceParticipant participant)
        {
            int flags = 0;
            IRacer racer = participant.Racer;
            if (racer.IsJumping)
            {
                flags |= RacerStateFlags.Jumping;
            }

            if (racer.IsSliding)
            {
                flags |= RacerStateFlags.Sliding;
            }

            if (participant.IsStumbling)
            {
                flags |= RacerStateFlags.Stumbling;
            }

            if (participant.HasFinished)
            {
                flags |= RacerStateFlags.Finished;
            }

            Raise(RaceEventType.PositionSample, participant, participant.Position, flags, participant.Progress);
        }

        // -----------------------------------------------------------------
        // Race-wide handlers
        // -----------------------------------------------------------------

        private void HandleStateChanged(RaceState previous, RaceState current)
        {
            // A restart sends the race back to Waiting: every racer starts over, so must the
            // per-racer bookkeeping.
            if (current == RaceState.Waiting || current == RaceState.Countdown)
            {
                _nextTransition = 0;
                for (int i = 0; i < _bindings.Count; i++)
                {
                    _bindings[i].ResetProgress(i, positionSamplesPerSecond);
                }
            }

            _events.Raise(new RaceEventData(
                RaceEventType.RaceStateChanged, -1, raceManager.ElapsedSeconds, 0f, 0, 0f,
                (int)current, (int)previous));
        }

        private void HandleRacerFinished(RaceParticipant participant, int place)
        {
            Raise(RaceEventType.RacerFinished, participant, place, 0, participant.FinishTime);
        }

        /// <summary>Stars answer only to the player, so the player is who collected. Coins come from <see cref="HandleCoinsAwarded"/>.</summary>
        private void HandleCollected(CollectibleDefinition definition, Vector3 position)
        {
            RaceParticipant player = raceManager.Player;
            if (player == null || definition == null)
            {
                return;
            }

            if (definition.StarValue > 0)
            {
                Raise(RaceEventType.StarCollected, player, definition.StarValue);
            }
        }

        /// <summary>Coins actually awarded, after Double Coins, including Happy Bark's burst.</summary>
        private void HandleCoinsAwarded(IRacer racer, int coins)
        {
            for (int i = 0; i < _bindings.Count; i++)
            {
                RaceParticipant participant = _bindings[i].Participant;
                if (participant != null && ReferenceEquals(participant.Racer, racer))
                {
                    Raise(RaceEventType.CoinCollected, participant, coins);
                    return;
                }
            }
        }

        /// <summary>Checkpoints fire for the player only (rivals would just spam the HUD).</summary>
        private void HandleCheckpoint(int index, float elapsedSeconds)
        {
            RaceParticipant player = raceManager.Player;
            if (player != null)
            {
                Raise(RaceEventType.CheckpointReached, player, index);
            }
        }

        private void Raise(RaceEventType type, RaceParticipant participant, int valueA = 0, int valueB = 0, float valueF = 0f)
        {
            IRacer racer = participant.Racer;
            RunnerController runner = participant.Runner;

            _events.Raise(new RaceEventData(
                type,
                participant.RacerId,
                raceManager.ElapsedSeconds,
                participant.DistanceTravelled,
                racer != null ? racer.CurrentLane : 0,
                runner != null ? runner.ForwardSpeed : 0f,
                valueA,
                valueB,
                valueF));
        }

        /// <summary>
        /// One racer's subscriptions and bookkeeping. A class rather than lambdas so the
        /// handlers can be unsubscribed again, and so nothing is allocated per event.
        /// </summary>
        private sealed class RacerBinding
        {
            private readonly RaceEventRelay _relay;
            private readonly RunnerController _runner;
            private readonly EdgePals.PowerUps.PowerUpController _powers;

            public readonly RaceParticipant Participant;
            public int NextRowIndex;
            public float LastHitDistance = float.NegativeInfinity;
            public float SampleTimer;

            public RacerBinding(RaceEventRelay relay, RaceParticipant participant)
            {
                _relay = relay;
                Participant = participant;
                _runner = participant.Runner != null ? participant.Runner : participant.GetComponent<RunnerController>();
                _powers = participant.GetComponent<EdgePals.PowerUps.PowerUpController>();
                if (_powers != null)
                {
                    _powers.PowerUpCollected += HandlePowerUpCollected;
                    _powers.PowerUpStarted += HandlePowerUpStarted;
                    _powers.PowerUpEnded += HandlePowerUpEnded;
                    _powers.ShieldConsumed += HandleShieldConsumed;
                    _powers.SignatureReady += HandleSignatureReady;
                    _powers.SignatureUsed += HandleSignatureUsed;
                }

                if (_runner == null)
                {
                    return;
                }

                _runner.Stumbled += HandleStumbled;
                if (_runner.Lane != null)
                {
                    _runner.Lane.LaneChangeStarted += HandleLaneChangeStarted;
                }

                if (_runner.Jump != null)
                {
                    _runner.Jump.Jumped += HandleJumped;
                }

                if (_runner.Slide != null)
                {
                    _runner.Slide.SlideStarted += HandleSlideStarted;
                }
            }

            public void Unbind()
            {
                if (_powers != null)
                {
                    _powers.PowerUpCollected -= HandlePowerUpCollected;
                    _powers.PowerUpStarted -= HandlePowerUpStarted;
                    _powers.PowerUpEnded -= HandlePowerUpEnded;
                    _powers.ShieldConsumed -= HandleShieldConsumed;
                    _powers.SignatureReady -= HandleSignatureReady;
                    _powers.SignatureUsed -= HandleSignatureUsed;
                }

                if (_runner == null)
                {
                    return;
                }

                _runner.Stumbled -= HandleStumbled;
                if (_runner.Lane != null)
                {
                    _runner.Lane.LaneChangeStarted -= HandleLaneChangeStarted;
                }

                if (_runner.Jump != null)
                {
                    _runner.Jump.Jumped -= HandleJumped;
                }

                if (_runner.Slide != null)
                {
                    _runner.Slide.SlideStarted -= HandleSlideStarted;
                }
            }

            /// <summary>Back to the start line. Samples are staggered so four racers do not all publish on one frame.</summary>
            public void ResetProgress(int index, float samplesPerSecond)
            {
                NextRowIndex = 0;
                LastHitDistance = float.NegativeInfinity;
                SampleTimer = index / (samplesPerSecond * 4f);
            }

            private int IndexOf(EdgePals.PowerUps.PowerUpDefinition definition)
            {
                return _powers.Catalog != null ? _powers.Catalog.IndexOf(definition) : -1;
            }

            private void HandlePowerUpCollected(EdgePals.PowerUps.PowerUpController powers, EdgePals.PowerUps.PowerUpDefinition definition)
            {
                _relay.Raise(RaceEventType.PowerUpCollected, Participant, IndexOf(definition));
            }

            private void HandlePowerUpStarted(EdgePals.PowerUps.PowerUpController powers, EdgePals.PowerUps.PowerUpDefinition definition)
            {
                _relay.Raise(RaceEventType.PowerUpStarted, Participant, IndexOf(definition), 0, definition.Duration);
            }

            private void HandlePowerUpEnded(EdgePals.PowerUps.PowerUpController powers, EdgePals.PowerUps.PowerUpDefinition definition)
            {
                _relay.Raise(RaceEventType.PowerUpEnded, Participant, IndexOf(definition));
            }

            private void HandleShieldConsumed(EdgePals.PowerUps.PowerUpController powers)
            {
                _relay.Raise(RaceEventType.ShieldConsumed, Participant);
            }

            private void HandleSignatureReady(EdgePals.PowerUps.PowerUpController powers)
            {
                int index = _powers.Catalog != null ? _powers.Catalog.IndexOf(_powers.Signature) : -1;
                _relay.Raise(RaceEventType.SignatureReady, Participant, index);
            }

            private void HandleSignatureUsed(EdgePals.PowerUps.PowerUpController powers, EdgePals.PowerUps.SignatureMoveDefinition move)
            {
                int index = _powers.Catalog != null ? _powers.Catalog.IndexOf(move) : -1;
                _relay.Raise(RaceEventType.SignatureUsed, Participant, index);
            }

            private void HandleStumbled(ObstacleKind kind)
            {
                LastHitDistance = Participant.DistanceTravelled;
                _relay.Raise(RaceEventType.ObstacleHit, Participant, (int)kind);
            }

            private void HandleLaneChangeStarted(int previousLane, int newLane)
            {
                _relay.Raise(RaceEventType.LaneChanged, Participant, newLane, previousLane);
            }

            private void HandleJumped()
            {
                _relay.Raise(RaceEventType.Jumped, Participant);
            }

            private void HandleSlideStarted()
            {
                _relay.Raise(RaceEventType.Slid, Participant);
            }
        }
    }
}
