using System;
using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Player;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.AI
{
    /// <summary>
    /// A rival pet playing the game.
    ///
    /// The important thing about this class is what it is <em>not</em> allowed to do. It is an
    /// <see cref="IRunnerInput"/>, exactly like the child's swipes and the keyboard - it can
    /// only ask for MoveLeft, MoveRight, Jump or Slide, and the same
    /// <see cref="RunnerController"/> decides whether that is legal right now. So a rival
    /// cannot double jump, cannot jump out of a slide, cannot cross two lanes in one move and
    /// cannot ignore an obstacle. Whatever the child is held to, the rivals are held to.
    ///
    /// What it reads is the track's own obstacle rows - the same rows
    /// <see cref="TrackValidator"/> proved solvable. That is the answer to a rival ever being
    /// genuinely stuck: the track guarantees at least one safe lane in every row and enough
    /// room to reach it, so the worst case is a pet that reads the row too late and stumbles,
    /// never one that cannot continue.
    ///
    /// No machine learning, no pathfinding, no per-frame allocation: a cursor into a sorted
    /// list, and a decision per row.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RunnerController))]
    public sealed class AiRunnerInput : MonoBehaviour, IRunnerInput, IRaceCompetitor
    {
        [Header("Profile")]
        [Tooltip("How good this pet is. Assigned by the race setup; required before it moves.")]
        [SerializeField]
        private AiProfile profile;

        [Header("Timing")]
        [Tooltip("Fraction of the jump duration before an obstacle that the pet takes off. " +
                 "Around 0.45 puts the pet near the top of its arc as it passes.")]
        [SerializeField]
        [Range(0.2f, 0.9f)]
        private float jumpLeadFraction = 0.45f;

        [Tooltip("Fraction of the slide duration before an obstacle that the pet ducks.")]
        [SerializeField]
        [Range(0.1f, 0.9f)]
        private float slideLeadFraction = 0.4f;

        private RunnerController _runner;
        private TrackConfig _config;
        private IReadOnlyList<ObstacleRow> _rows;
        private System.Random _random;
        private int _seed;

        private int _cursor;
        private int _rowsSeen;
        private int _targetLane;
        private bool _decided;
        private bool _fluffedThisRow;
        private bool _fluffedPreviousRow;
        private EvasionAction _pendingAction = EvasionAction.None;
        private bool _ready;

        // P05: power-ups. A separate random stream, so adding power-ups never changes which
        // rows a rival fluffs.
        private EdgePals.PowerUps.PowerUpController _powers;
        private RaceDirector _director;
        private EdgePals.Utilities.SeededRandom _signatureRandom;
        private bool _signatureConsidered;

        /// <summary>Seconds before a row at which a rival fires its signature move.</summary>
        private const float SignatureLeadSeconds = 0.35f;

        /// <summary>Super Hop fires earlier: the spring jump that follows needs its own take-off lead.</summary>
        private const float SuperHopLeadSeconds = 0.6f;

        /// <inheritdoc/>
        public event Action<RunnerCommand> CommandIssued;

        /// <summary>The profile driving this pet, or null before it has been set up.</summary>
        public AiProfile Profile => profile;

        // --- IRaceCompetitor: what the race needs to know about this pet's skill ---

        /// <inheritdoc/>
        public float SkillMultiplier => profile != null ? profile.SpeedMultiplier : 1f;

        /// <inheritdoc/>
        public float StumbleSpeedMultiplier => profile != null ? profile.StumbleSpeedMultiplier : 0.6f;

        /// <inheritdoc/>
        public float StumbleRecoverySeconds => profile != null ? profile.StumbleRecoverySeconds : 1.1f;

        /// <summary>
        /// Sets the pet up from the profile already on the prefab. This is the form the race
        /// manager calls, so a designer retunes a rival by editing its AiProfile asset.
        /// </summary>
        public void Initialise(TrackConfig trackConfig, IReadOnlyList<ObstacleRow> rows, int seed)
        {
            Initialise(profile, trackConfig, rows, seed);
        }

        /// <summary>P08: the session's AI difficulty. Call before the race manager initialises the field.</summary>
        public void SetProfile(AiProfile aiProfile)
        {
            if (aiProfile != null)
            {
                profile = aiProfile;
            }
        }

        /// <summary>Obstacle rows this pet has already passed. Diagnostics, and the grace count.</summary>
        public int RowsPassed => _rowsSeen;

        private void Awake()
        {
            _runner = GetComponent<RunnerController>();
            _powers = GetComponent<EdgePals.PowerUps.PowerUpController>();
        }

        /// <summary>
        /// Hands the pet its skill, the track it is running on, and the rows it will navigate.
        ///
        /// The seed is per-pet and fixed, so a race replays identically. That matters for a
        /// child learning a track, and it is what will let the Edge Computing experiments
        /// compare selection strategies against the same workload twice.
        /// </summary>
        public void Initialise(
            AiProfile aiProfile, TrackConfig trackConfig, IReadOnlyList<ObstacleRow> rows, int seed)
        {
            profile = aiProfile;
            _config = trackConfig;
            _rows = rows;
            _seed = seed;

            _ready = profile != null && _config != null && _rows != null;
            ResetInput();
        }

        /// <summary>
        /// Forgets where the pet was on the track and starts its mistake sequence again from
        /// the seed.
        ///
        /// Reseeding here rather than only in Initialise is what makes a race restart a true
        /// retry: the same track, and the same rivals making the same mistakes in the same
        /// places. A child gets a real second attempt at the run they just had, and the Edge
        /// Computing experiments get the same workload twice.
        /// </summary>
        public void ResetInput()
        {
            _random = new System.Random(_seed);
            _signatureRandom = new EdgePals.Utilities.SeededRandom(EdgePals.Utilities.SeedUtility.Combine(_seed, 0x5167));
            _signatureConsidered = false;
            _cursor = 0;
            _rowsSeen = 0;
            _decided = false;
            _fluffedThisRow = false;
            _fluffedPreviousRow = false;
            _pendingAction = EvasionAction.None;
            _targetLane = _runner != null ? _runner.CurrentLane : 0;
        }

        private void Update()
        {
            if (!_ready || _runner == null || !_runner.InputEnabled)
            {
                return;
            }

            float distance = _runner.DistanceTravelled;

            AdvancePastClearedRows(distance);

            if (_cursor >= _rows.Count)
            {
                // Past the last obstacle. Drift back to the middle so the run home looks
                // deliberate rather than leaving the pet hugging a rail.
                SteerTowards(_config.CentreLane);
                return;
            }

            ObstacleRow row = _rows[_cursor];
            float gap = row.Distance - distance;

            // The pet's own speed, so a stumbling rival reacts by distance correctly rather
            // than acting as though it were still at full pace.
            float speed = Mathf.Max(1f, _runner.ForwardSpeed);
            float secondsToRow = gap / speed;

            if (!_decided && secondsToRow <= profile.PlanAheadSeconds)
            {
                Decide(row);
            }

            if (_decided)
            {
                SteerTowards(_targetLane);
                TryUseSignature(row, secondsToRow);
                TryExecuteAction(secondsToRow);
            }
        }

        /// <summary>
        /// Fires a charged signature move just before a hard row (at most one safe lane), if the
        /// profile's skill roll passes. One roll per row. The move goes through the same
        /// RunnerController command as the child's button.
        /// </summary>
        private void TryUseSignature(ObstacleRow row, float secondsToRow)
        {
            EdgePals.PowerUps.SignatureMoveDefinition move = _powers != null ? _powers.Signature : null;
            if (_signatureConsidered || move == null || !_powers.State.SignatureReady)
            {
                return;
            }

            // Super Hop needs room for the spring jump's own lead time.
            bool superHop = move.Effect == EdgePals.PowerUps.SignatureEffect.SuperHop;
            if (secondsToRow > (superHop ? SuperHopLeadSeconds : SignatureLeadSeconds))
            {
                return;
            }

            _signatureConsidered = true;

            // Mini Zoomies is a speed move: worth firing at any row. The others are rescues:
            // fired at a row this pet was about to fumble, which is when they actually help.
            bool worthIt = move.Effect == EdgePals.PowerUps.SignatureEffect.MiniZoomies ||
                           (_fluffedThisRow && CanRescue(move.Effect, row));
            if (!worthIt || _signatureRandom.NextFloat() >= profile.SignatureSkill)
            {
                return;
            }

            CommandIssued?.Invoke(RunnerCommand.UseSignature);

            // Commands run synchronously: after a Cat Dash the pet is already in its new lane,
            // and must not steer back into the row it just dodged.
            _targetLane = _runner.CurrentLane;

            // Super Hop: stay put and spring over the crate or hop instead of stumbling into it.
            if (superHop)
            {
                PlanSpringJump(row);
            }
        }

        /// <summary>Shield and Cat Dash's immunity cover anything; Super Hop only a crate or hop in this lane.</summary>
        private bool CanRescue(EdgePals.PowerUps.SignatureEffect effect, ObstacleRow row)
        {
            if (effect != EdgePals.PowerUps.SignatureEffect.SuperHop)
            {
                return true;
            }

            int lane = _runner.CurrentLane;
            if (lane >= row.LaneActions.Length || row.LaneImpossible[lane])
            {
                return false;
            }

            EvasionAction action = row.GetAction(lane);
            return action == EvasionAction.ChangeLane || action == EvasionAction.Jump;
        }

        /// <summary>With spring jumps available, a crate (or hop) in the current lane is jumped rather than avoided.</summary>
        private bool PlanSpringJump(ObstacleRow row)
        {
            int lane = _runner.CurrentLane;
            if (_powers == null || _powers.State.SpringJumpsLeft <= 0 || lane >= row.LaneActions.Length ||
                row.LaneImpossible[lane])
            {
                return false;
            }

            EvasionAction action = row.GetAction(lane);
            if (action != EvasionAction.ChangeLane && action != EvasionAction.Jump)
            {
                return false;
            }

            _targetLane = lane;
            _pendingAction = EvasionAction.Jump;
            return true;
        }

        /// <summary>
        /// Moves the cursor past rows the pet has gone by.
        ///
        /// The one-metre slack matters: a row is considered passed slightly after the pet
        /// reaches it, so an obstacle is never dropped from consideration on the very frame
        /// the pet is still passing through its trigger.
        /// </summary>
        private void AdvancePastClearedRows(float distance)
        {
            while (_cursor < _rows.Count && _rows[_cursor].Distance < distance - 1f)
            {
                _cursor++;
                _rowsSeen++;
                _decided = false;
                _signatureConsidered = false;
                _pendingAction = EvasionAction.None;
                _fluffedPreviousRow = _fluffedThisRow;
                _fluffedThisRow = false;
            }
        }

        /// <summary>
        /// Picks the lane for one row, and the action needed to survive it.
        ///
        /// This is also where the pet is allowed to be wrong. A rival that played perfectly
        /// would be a metronome the child could never catch, and one that was wrong at random
        /// would feel broken - so mistakes are bounded: never during the opening rows, and
        /// never twice in a row.
        /// </summary>
        private void Decide(ObstacleRow row)
        {
            _decided = true;
            _pendingAction = EvasionAction.None;

            int currentLane = _runner.CurrentLane;
            _targetLane = currentLane;

            bool mayFluff = _rowsSeen >= profile.GraceRows && !_fluffedPreviousRow;
            if (mayFluff && _random.NextDouble() < profile.MistakeChance)
            {
                // Read the row and do nothing about it. The pet stumbles, loses momentum, and
                // the child gets a chance to close the gap.
                _fluffedThisRow = true;
                return;
            }

            if (PlanSpringJump(row))
            {
                return;
            }

            int chosenLane = ChooseLane(row, currentLane);
            _targetLane = chosenLane;
            _pendingAction = row.GetAction(chosenLane);
        }

        /// <summary>
        /// Picks the best lane in a row: stay put if that works, otherwise the nearest safe
        /// lane, preferring one that needs no action at all over one that needs a hop.
        ///
        /// With three lanes the search is at most three comparisons, so it is written plainly
        /// rather than cleverly.
        /// </summary>
        private int ChooseLane(ObstacleRow row, int currentLane)
        {
            int bestLane = currentLane;
            int bestScore = int.MinValue;

            for (int lane = 0; lane < _config.LaneCount; lane++)
            {
                if (!row.IsLaneSafe(lane))
                {
                    continue;
                }

                // Closer is better, doing nothing is better than acting, and the pet would
                // rather not be pinned against a rail when the next row arrives.
                int score = -Mathf.Abs(lane - currentLane) * 10;

                if (row.GetAction(lane) == EvasionAction.None)
                {
                    score += 5;
                }

                if (lane == _config.CentreLane)
                {
                    score += 1;
                }

                // A power-up bubble just past this row is worth one lane move.
                if (HasBubbleAfter(row, lane))
                {
                    score += 12;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestLane = lane;
                }
            }

            return bestLane;
        }

        /// <summary>True when a bubble sits in this lane between this row and the next.</summary>
        private bool HasBubbleAfter(ObstacleRow row, int lane)
        {
            if (_powers == null)
            {
                return false;
            }

            if (_director == null && !EdgePals.Core.ServiceLocator.TryGet(out _director))
            {
                return false;
            }

            IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> bubbles = _director.PlannedPowerUps;
            float until = _cursor + 1 < _rows.Count ? _rows[_cursor + 1].Distance : float.MaxValue;
            for (int i = 0; i < bubbles.Count; i++)
            {
                float distance = bubbles[i].Distance;
                if (distance > until)
                {
                    break;
                }

                if (distance > row.Distance && bubbles[i].Lane == lane)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Issues one lane-change command at a time, and only when the pet is standing still
        /// sideways.
        ///
        /// Asking again mid-change would just fill the controller's one-slot buffer with the
        /// same request every frame. Waiting means a two-lane move takes two real lane
        /// changes, exactly as it does for the child.
        /// </summary>
        private void SteerTowards(int lane)
        {
            if (_runner.Lane == null || _runner.Lane.IsChangingLanes)
            {
                return;
            }

            int current = _runner.CurrentLane;
            if (current == lane)
            {
                return;
            }

            CommandIssued?.Invoke(current < lane ? RunnerCommand.MoveRight : RunnerCommand.MoveLeft);
        }

        /// <summary>
        /// Fires the hop or the duck at the right moment.
        ///
        /// The lead time comes from the pet's own resolved tuning, which is the same jump and
        /// slide duration the track was validated against - so a rival clears an obstacle for
        /// the same reason the child does, not because it was given a different rule.
        /// </summary>
        private void TryExecuteAction(float secondsToRow)
        {
            if (_pendingAction == EvasionAction.None)
            {
                return;
            }

            RunnerTuning tuning = _runner.Tuning;
            if (tuning == null)
            {
                return;
            }

            switch (_pendingAction)
            {
                case EvasionAction.Jump:
                    if (secondsToRow <= tuning.JumpDuration * jumpLeadFraction)
                    {
                        CommandIssued?.Invoke(RunnerCommand.Jump);
                        _pendingAction = EvasionAction.None;
                    }

                    break;

                case EvasionAction.Slide:
                    if (secondsToRow <= tuning.SlideDuration * slideLeadFraction)
                    {
                        CommandIssued?.Invoke(RunnerCommand.Slide);
                        _pendingAction = EvasionAction.None;
                    }

                    break;

                default:
                    // ChangeLane and Timing are solved by being somewhere else, which the
                    // steering above has already taken care of.
                    _pendingAction = EvasionAction.None;
                    break;
            }
        }
    }
}
