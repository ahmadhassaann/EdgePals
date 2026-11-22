using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Player;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>
    /// One racer's power-ups and signature move, in the scene: applies <see cref="PowerUpState"/>
    /// to the pet (speed through RaceParticipant, immunity through Obstacle, spring jumps
    /// through JumpController, Cat Dash through LaneMovementController), runs Paw Magnet, and
    /// raises events for race events, visuals and the HUD.
    ///
    /// Ticked by <see cref="RaceParticipant"/> on race time, so nothing runs before GO or while
    /// paused. Every racer has one - the rivals' power-ups follow exactly the same rules.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    [DisallowMultipleComponent]
    public sealed class PowerUpController : MonoBehaviour
    {
        [Tooltip("Every power-up and signature move.")]
        [SerializeField]
        private PowerUpCatalog catalog;

        private RunnerController _runner;
        private JumpController _jump;
        private LaneMovementController _lane;
        private RaceParticipant _participant;
        private SignatureMoveDefinition _signature;
        private PowerUpDefinition _springDefinition;
        private CollectibleAnimationDriver _coins;
        private RaceDirector _director;
        private float _zoomiesMultiplier = 1.18f;

        public PowerUpState State { get; private set; } = new PowerUpState(0);
        public PowerUpCatalog Catalog => catalog;
        public SignatureMoveDefinition Signature => _signature;
        public RunnerController Runner => _runner;
        public bool IsPlayer => _runner == null || _runner.IsPlayerControlled;

        /// <summary>Bit used by pickups and obstacles to remember this racer: the race slot, or 0 for a lone player.</summary>
        public int RacerBit
        {
            get
            {
                int id = _participant != null ? _participant.RacerId : -1;
                return id >= 0 && id < 31 ? 1 << id : (IsPlayer ? 1 : 1 << 30);
            }
        }

        public int RacerId => _participant != null ? _participant.RacerId : -1;

        public event Action<PowerUpController, PowerUpDefinition> PowerUpCollected;
        public event Action<PowerUpController, PowerUpDefinition> PowerUpStarted;
        public event Action<PowerUpController, PowerUpDefinition> PowerUpEnded;
        public event Action<PowerUpController> ShieldConsumed;
        public event Action<PowerUpController> SignatureReady;
        public event Action<PowerUpController, SignatureMoveDefinition> SignatureUsed;

        /// <summary>Bonus coins granted outside pickups (Happy Bark's burst), for scoring and the HUD.</summary>
        public event Action<PowerUpController, int> BonusCoins;

        public void SetCatalog(PowerUpCatalog powerUpCatalog)
        {
            catalog = powerUpCatalog;
        }

        private void Awake()
        {
            _runner = GetComponent<RunnerController>();
            _jump = GetComponent<JumpController>();
            _lane = GetComponent<LaneMovementController>();
            _participant = GetComponent<RaceParticipant>();
            ResolveSignature();
        }

        /// <summary>After every Awake, so the RunnerController has resolved which pet this is.</summary>
        private void Start()
        {
            ResolveSignature();
        }

        /// <summary>
        /// Looks up this pet's signature move and the catalog values the rules need. Call again
        /// after changing the pet (RunnerController.SetPet). Clears any charge.
        /// </summary>
        public void ResolveSignature()
        {
            _signature = null;
            if (catalog != null)
            {
                _signature = _runner != null && _runner.Pet != null ? catalog.FindSignature(_runner.Pet.SignatureMoveId) : null;
                _springDefinition = catalog.FindPowerUp(PowerUpEffect.SpringPaws);
                PowerUpDefinition zoomies = catalog.FindPowerUp(PowerUpEffect.Zoomies);
                if (zoomies != null)
                {
                    _zoomiesMultiplier = zoomies.Magnitude;
                }
            }

            State = new PowerUpState(_signature != null ? _signature.ChargeCoins : 0);
        }

        private void OnEnable()
        {
            if (_jump != null)
            {
                _jump.Jumped += HandleJumped;
                _jump.Landed += HandleLanded;
            }
        }

        private void OnDisable()
        {
            if (_jump != null)
            {
                _jump.Jumped -= HandleJumped;
                _jump.Landed -= HandleLanded;
            }
        }

        private void OnDestroy()
        {
            PowerUpCollected = null;
            PowerUpStarted = null;
            PowerUpEnded = null;
            ShieldConsumed = null;
            SignatureReady = null;
            SignatureUsed = null;
            BonusCoins = null;
        }

        /// <summary>Back to the start line (race restart).</summary>
        public void ResetState()
        {
            State.Reset();
            if (_jump != null)
            {
                _jump.VisualHeightScale = 1f;
            }
        }

        /// <summary>Advances power-up timers on race time and runs Paw Magnet. Called by RaceParticipant.</summary>
        public void Tick(float deltaTime)
        {
            PowerUpDefinition timedBefore = State.Timed;
            int change = State.Tick(deltaTime);

            if ((change & PowerUpChange.TimedEnded) != 0 && timedBefore != null)
            {
                PowerUpEnded?.Invoke(this, timedBefore);
            }

            float radius = State.MagnetRadius;
            if (radius > 0f && _runner != null)
            {
                if (_coins == null)
                {
                    ServiceLocator.TryGet(out _coins);
                }

                if (_coins != null)
                {
                    float distance = _runner.DistanceTravelled;
                    _coins.Attract(this, distance - 1f, distance + radius);
                }
            }
        }

        /// <summary>A bubble was popped by this pet.</summary>
        public void Collect(PowerUpDefinition definition)
        {
            // P11: a networked pet collects on its own phone, never on this one.
            if (definition == null || _runner != null && _runner.IsPuppet)
            {
                return;
            }

            PowerUpDefinition replaced = State.Collect(definition);
            PowerUpCollected?.Invoke(this, definition);
            if (replaced != null)
            {
                PowerUpEnded?.Invoke(this, replaced);
            }

            PowerUpStarted?.Invoke(this, definition);
        }

        /// <summary>Asked by an obstacle before it trips this pet. True means the stumble is avoided.</summary>
        public bool TryAbsorbHit()
        {
            if (!State.TryAbsorbHit(out bool usedShield))
            {
                return false;
            }

            if (usedShield)
            {
                ShieldConsumed?.Invoke(this);
            }

            return true;
        }

        /// <summary>Coins collected by this pet, towards its signature move.</summary>
        public void AddCoins(int coins)
        {
            if (State.AddCoins(coins))
            {
                SignatureReady?.Invoke(this);
            }
        }

        /// <summary>Fires the signature move if it is charged. Called by RunnerController's UseSignature command.</summary>
        public bool TryUseSignature()
        {
            if (_signature == null || !State.TryUseSignature(_signature, _zoomiesMultiplier))
            {
                return false;
            }

            switch (_signature.Effect)
            {
                case SignatureEffect.CatDash:
                    if (_lane != null)
                    {
                        _lane.Dash(ChooseDashDirection(), Mathf.Max(0.01f, _signature.Magnitude));
                    }

                    break;
                case SignatureEffect.HappyBark:
                    int burst = Mathf.RoundToInt(_signature.Magnitude);
                    if (burst > 0)
                    {
                        if (_director == null)
                        {
                            ServiceLocator.TryGet(out _director);
                        }

                        if (_director != null && _runner != null)
                        {
                            _director.AwardBonusCoins(_runner, burst);
                        }

                        BonusCoins?.Invoke(this, burst);
                    }

                    break;
            }

            SignatureUsed?.Invoke(this, _signature);
            return true;
        }

        private void HandleJumped()
        {
            float scale = State.OnJumpStarted(out int change);
            _jump.VisualHeightScale = scale;
            if ((change & PowerUpChange.TimedEnded) != 0 && _springDefinition != null)
            {
                PowerUpEnded?.Invoke(this, _springDefinition);
            }
        }

        private void HandleLanded(float impactSpeed)
        {
            State.OnLanded();
        }

        /// <summary>
        /// Cat Dash goes towards the neighbouring lane that is clear in the next obstacle row,
        /// preferring one that needs no action at all; with nothing ahead, towards the centre.
        /// </summary>
        private int ChooseDashDirection()
        {
            int lane = _runner.CurrentLane;
            RunnerTuning tuning = _runner.Tuning;
            int lanes = tuning != null ? tuning.LaneCount : 3;

            if (_director == null)
            {
                ServiceLocator.TryGet(out _director);
            }

            IReadOnlyList<ObstacleRow> rows = _director != null && _director.Plan != null ? _director.Plan.Rows : null;
            ObstacleRow next = null;
            if (rows != null)
            {
                float distance = _runner.DistanceTravelled;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i].Distance > distance)
                    {
                        next = rows[i];
                        break;
                    }
                }
            }

            int best = 0;
            int bestScore = int.MinValue;
            for (int direction = -1; direction <= 1; direction += 2)
            {
                int target = lane + direction;
                if (target < 0 || target >= lanes)
                {
                    continue;
                }

                int score = 0;
                if (next != null && target < next.LaneActions.Length)
                {
                    score += next.IsLaneSafe(target) ? 2 : -5;
                    score += next.GetAction(target) == Data.EvasionAction.None ? 1 : 0;
                }

                // Towards the centre breaks ties: more room afterwards.
                score += Mathf.Abs(target - lanes / 2) < Mathf.Abs(lane - lanes / 2) ? 1 : 0;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = direction;
                }
            }

            return best;
        }
    }
}
