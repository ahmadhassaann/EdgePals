using System;
using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.Scoring
{
    /// <summary>What an award was for, so a HUD can say "+40 Perfect!".</summary>
    public enum ScoreAwardKind
    {
        Coin = 0,
        Star = 1,
        PowerUp = 2,
        CleanPass = 3,
        Perfect = 4,
        NearMiss = 5
    }

    /// <summary>
    /// One racer's score, from the race event stream. Pure rules - no scene references - so
    /// every rule is unit-tested by feeding it events.
    ///
    ///   Score = metres run + coins x10 + stars x100 + power-ups x25 + style points.
    ///   Style: clean obstacle pass +20, perfect jump/slide timing +40, near miss +30.
    ///   Combo: each style event is one step (x2 at 3, x3 at 7, x4 at 12, x5 at 20); a stumble
    ///   resets it to x1. The combo multiplies style and coin points, using the multiplier
    ///   reached with that event (so the 3rd style event in a row is already worth x2).
    ///   <see cref="BonusMultiplier"/> is the P12 "Paw Level" hook; it scales every award.
    ///
    /// Allocation-free after construction.
    /// </summary>
    public sealed class ScoreTracker
    {
        private readonly ScoreConfig _config;
        private IReadOnlyList<ObstacleRow> _rows;
        private float _jumpWindow = 0.75f;
        private float _slideWindow = 0.6f;

        private int _distancePoints;
        private int _awarded;
        private int _rowCursor;
        private int _pendingNearMissRow = -1;

        private bool _hasJump;
        private float _jumpDistance;
        private float _jumpSpeed;
        private bool _hasSlide;
        private float _slideDistance;
        private float _slideSpeed;

        public int RacerId { get; }
        public int Score => _distancePoints + _awarded;
        public int ComboSteps { get; private set; }
        public int ComboMultiplier { get; private set; } = 1;
        public int BestCombo { get; private set; } = 1;
        public int Coins { get; private set; }
        public int Stars { get; private set; }
        public int CleanPasses { get; private set; }
        public int PerfectActions { get; private set; }
        public int NearMisses { get; private set; }
        public int PowerUpsUsed { get; private set; }

        /// <summary>P12 hook: missions raise this ("Paw Level" bonus). 1 = no bonus.</summary>
        public float BonusMultiplier { get; set; } = 1f;

        /// <summary>Set when the score changed; the ScoreSystem clears it after publishing.</summary>
        public bool ScoreDirty { get; set; }

        /// <summary>Set when the combo changed; the ScoreSystem clears it after publishing.</summary>
        public bool ComboDirty { get; set; }

        /// <summary>(kind, points actually added). Presentation only; never changes the score.</summary>
        public event Action<ScoreAwardKind, int> Awarded;

        public ScoreTracker(int racerId, ScoreConfig config)
        {
            RacerId = racerId;
            _config = config;
        }

        /// <summary>
        /// The track's obstacle rows (for near misses) and the jump and slide windows (for
        /// perfect timing), normally TrackConfig.JumpDuration and SlideDuration.
        /// </summary>
        public void Configure(IReadOnlyList<ObstacleRow> rows, float jumpWindowSeconds, float slideWindowSeconds)
        {
            _rows = rows;
            _jumpWindow = Mathf.Max(0.05f, jumpWindowSeconds);
            _slideWindow = Mathf.Max(0.05f, slideWindowSeconds);
        }

        public RacerStats Stats => new RacerStats
        {
            Score = Score, Coins = Coins, Stars = Stars, CleanPasses = CleanPasses, PerfectActions = PerfectActions,
            NearMisses = NearMisses, BestCombo = BestCombo, PowerUpsUsed = PowerUpsUsed
        };

        public void Reset()
        {
            _distancePoints = 0;
            _awarded = 0;
            _rowCursor = 0;
            _pendingNearMissRow = -1;
            _hasJump = false;
            _hasSlide = false;
            ComboSteps = 0;
            ComboMultiplier = 1;
            BestCombo = 1;
            Coins = 0;
            Stars = 0;
            CleanPasses = 0;
            PerfectActions = 0;
            NearMisses = 0;
            PowerUpsUsed = 0;
            ScoreDirty = true;
            ComboDirty = true;
        }

        /// <summary>Distance points: one per whole metre run (scaled by the bonus).</summary>
        public void SetDistance(float metres)
        {
            int points = Mathf.RoundToInt(Mathf.Floor(Mathf.Max(0f, metres)) * _config.pointsPerMetre * BonusMultiplier);
            if (points != _distancePoints)
            {
                _distancePoints = points;
                ScoreDirty = true;
            }
        }

        /// <summary>Applies one race event addressed to this racer. Other racers' events are ignored.</summary>
        public void Process(in RaceEventData e)
        {
            if (e.RacerId != RacerId)
            {
                return;
            }

            switch (e.Type)
            {
                case RaceEventType.Jumped:
                    _hasJump = true;
                    _jumpDistance = e.Distance;
                    _jumpSpeed = e.Speed;
                    break;

                case RaceEventType.Slid:
                    _hasSlide = true;
                    _slideDistance = e.Distance;
                    _slideSpeed = e.Speed;
                    break;

                case RaceEventType.LaneChanged:
                    CheckNearMiss(e.Distance, e.Speed, e.ValueB, e.ValueA);
                    break;

                case RaceEventType.ObstacleCleared:
                    OnCleared((EvasionAction)e.ValueA, e.ValueB, e.ValueF);
                    break;

                case RaceEventType.ObstacleHit:
                    // A stumble ends the combo and any near miss in progress.
                    _pendingNearMissRow = -1;
                    if (ComboSteps != 0 || ComboMultiplier != 1)
                    {
                        ComboSteps = 0;
                        ComboMultiplier = 1;
                        ComboDirty = true;
                    }

                    break;

                case RaceEventType.CoinCollected:
                    Coins += e.ValueA;
                    Award(ScoreAwardKind.Coin, e.ValueA * _config.coinPoints * ComboMultiplier);
                    break;

                case RaceEventType.StarCollected:
                    Stars += e.ValueA;
                    Award(ScoreAwardKind.Star, e.ValueA * _config.starPoints);
                    break;

                case RaceEventType.PowerUpCollected:
                    PowerUpsUsed++;
                    Award(ScoreAwardKind.PowerUp, _config.powerUpPoints);
                    break;

                case RaceEventType.SignatureUsed:
                    PowerUpsUsed++;
                    break;
            }
        }

        private void OnCleared(EvasionAction action, int rowIndex, float rowDistance)
        {
            CleanPasses++;
            StyleEvent(ScoreAwardKind.CleanPass, _config.cleanPassPoints);

            if (action == EvasionAction.Jump && _hasJump && IsPerfect(rowDistance, _jumpDistance, _jumpSpeed, _jumpWindow))
            {
                PerfectActions++;
                StyleEvent(ScoreAwardKind.Perfect, _config.perfectPoints);
            }
            else if (action == EvasionAction.Slide && _hasSlide && IsPerfect(rowDistance, _slideDistance, _slideSpeed, _slideWindow))
            {
                PerfectActions++;
                StyleEvent(ScoreAwardKind.Perfect, _config.perfectPoints);
            }

            if (_pendingNearMissRow == rowIndex)
            {
                NearMisses++;
                StyleEvent(ScoreAwardKind.NearMiss, _config.nearMissPoints);
            }

            if (_pendingNearMissRow <= rowIndex)
            {
                _pendingNearMissRow = -1;
            }
        }

        /// <summary>The action started within the last fraction of its window before the row.</summary>
        private bool IsPerfect(float rowDistance, float actionDistance, float speed, float window)
        {
            float secondsBefore = (rowDistance - actionDistance) / Mathf.Max(0.1f, speed);
            return secondsBefore >= 0f && secondsBefore <= window * _config.perfectWindowFraction;
        }

        /// <summary>A lane change out of a lane that is blocked in the next row, within the near-miss time.</summary>
        private void CheckNearMiss(float distance, float speed, int previousLane, int newLane)
        {
            if (_rows == null)
            {
                return;
            }

            while (_rowCursor < _rows.Count && _rows[_rowCursor].Distance <= distance)
            {
                _rowCursor++;
            }

            if (_rowCursor >= _rows.Count)
            {
                return;
            }

            ObstacleRow row = _rows[_rowCursor];
            float seconds = (row.Distance - distance) / Mathf.Max(0.1f, speed);
            if (seconds > _config.nearMissSeconds || previousLane < 0 || previousLane >= row.LaneActions.Length ||
                newLane < 0 || newLane >= row.LaneActions.Length)
            {
                return;
            }

            if (!row.IsLaneSafe(previousLane) && row.IsLaneSafe(newLane))
            {
                _pendingNearMissRow = _rowCursor;
            }
        }

        private void StyleEvent(ScoreAwardKind kind, int basePoints)
        {
            ComboSteps++;
            int multiplier = MultiplierFor(ComboSteps);
            if (multiplier != ComboMultiplier)
            {
                ComboMultiplier = multiplier;
                ComboDirty = true;
            }

            if (multiplier > BestCombo)
            {
                BestCombo = multiplier;
            }

            Award(kind, basePoints * ComboMultiplier);
        }

        private void Award(ScoreAwardKind kind, int points)
        {
            if (points <= 0)
            {
                return;
            }

            int added = Mathf.RoundToInt(points * BonusMultiplier);
            _awarded += added;
            ScoreDirty = true;
            Awarded?.Invoke(kind, added);
        }

        /// <summary>x1 below the first threshold, then +1 per threshold reached (x5 at most with four thresholds).</summary>
        public int MultiplierFor(int steps)
        {
            int multiplier = 1;
            int[] thresholds = _config.comboThresholds;
            for (int i = 0; thresholds != null && i < thresholds.Length; i++)
            {
                if (steps >= thresholds[i])
                {
                    multiplier = i + 2;
                }
            }

            return multiplier;
        }
    }
}
