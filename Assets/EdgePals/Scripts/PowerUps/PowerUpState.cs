using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>What changed during an update, as bit flags, so callers can raise events without allocating.</summary>
    public static class PowerUpChange
    {
        public const int None = 0;
        public const int TimedEnded = 1;
        public const int ShieldExpired = 2;
        public const int SpringUsedUp = 4;
    }

    /// <summary>
    /// The rules of power-ups and signature moves for one racer, as plain data with no scene
    /// dependencies - so every rule is unit-tested in EditMode, and a network peer could run
    /// the same rules from the same inputs.
    ///
    ///   - At most one timed power-up (Zoomies, Paw Magnet, Spring Paws, Double Coins) plus a
    ///     Bubble Shield. A new timed pickup replaces the current one and restarts the timer.
    ///   - Zoomies pushes the pet past the validated top speed, so the pet is obstacle-immune for
    ///     the whole boost and for the shielded slow-down after it - even if another pickup
    ///     replaces Zoomies mid-boost (it skips straight to the slow-down).
    ///   - The shield absorbs exactly one stumble, or expires after its duration.
    ///   - Spring Paws: the next N jumps are higher and clear crates, until used or timed out.
    ///   - The signature move charges from Paw Coins and fires once per charge.
    ///
    /// All timers run on race time passed in to <see cref="Tick"/>, so pausing pauses them.
    /// </summary>
    public sealed class PowerUpState
    {
        /// <summary>Visual height multiplier for a spring jump (airtime is unchanged).</summary>
        public const float SpringJumpHeight = 1.5f;

        private PowerUpDefinition _timed;
        private float _timedLeft;
        private int _springPowerJumps;
        private int _bonusSpringJumps;
        private float _boostLeft;
        private float _settleLeft;
        private float _settleDuration = 1f;
        private float _boostMultiplier = 1f;
        private float _shieldLeft;
        private float _dashImmunityLeft;
        private bool _jumpClearsCrates;
        private int _chargedCoins;

        /// <summary>Coins needed to charge the signature move; 0 when the pet has none.</summary>
        public int ChargeCoins { get; private set; }

        public PowerUpDefinition Timed => _timed;
        public float TimedRemaining => _timedLeft;
        public bool HasShield => _shieldLeft > 0f;
        public float ShieldRemaining => _shieldLeft;
        public int SpringJumpsLeft => _springPowerJumps + _bonusSpringJumps;
        public bool IsBoosting => _boostLeft > 0f;
        public bool IsSettling => _boostLeft <= 0f && _settleLeft > 0f;

        /// <summary>Immune to obstacles: Zoomies boost or slow-down, or a Cat Dash.</summary>
        public bool IsObstacleImmune => _boostLeft > 0f || _settleLeft > 0f || _dashImmunityLeft > 0f;

        /// <summary>The current jump was a spring jump, so it clears crates (ChangeLane rows).</summary>
        public bool JumpClearsCrates => _jumpClearsCrates;

        public int ChargedCoins => _chargedCoins;
        public bool SignatureReady => ChargeCoins > 0 && _chargedCoins >= ChargeCoins;
        public float SignatureCharge01 => ChargeCoins > 0 ? Mathf.Clamp01(_chargedCoins / (float)ChargeCoins) : 0f;

        public float SpeedMultiplier
        {
            get
            {
                if (_boostLeft > 0f)
                {
                    return _boostMultiplier;
                }

                if (_settleLeft > 0f && _settleDuration > 0f)
                {
                    // Ease back to normal speed across the slow-down.
                    return Mathf.Lerp(1f, _boostMultiplier, _settleLeft / _settleDuration);
                }

                return 1f;
            }
        }

        public float CoinMultiplier =>
            _timed != null && _timed.Effect == PowerUpEffect.DoubleCoins ? Mathf.Max(1f, _timed.Magnitude) : 1f;

        public float MagnetRadius =>
            _timed != null && _timed.Effect == PowerUpEffect.PawMagnet ? _timed.Magnitude : 0f;

        public PowerUpState(int chargeCoins)
        {
            ChargeCoins = Mathf.Max(0, chargeCoins);
        }

        /// <summary>Back to the start line: nothing active, nothing charged.</summary>
        public void Reset()
        {
            _timed = null;
            _timedLeft = 0f;
            _springPowerJumps = 0;
            _bonusSpringJumps = 0;
            _boostLeft = 0f;
            _settleLeft = 0f;
            _shieldLeft = 0f;
            _dashImmunityLeft = 0f;
            _jumpClearsCrates = false;
            _chargedCoins = 0;
        }

        /// <summary>
        /// Applies a picked-up power-up. Returns the timed power-up it replaced (or null), so the
        /// caller can announce that one as ended.
        /// </summary>
        public PowerUpDefinition Collect(PowerUpDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            if (!definition.IsTimed)
            {
                _shieldLeft = Mathf.Max(_shieldLeft, definition.Duration);
                return null;
            }

            PowerUpDefinition replaced = _timed;
            EndTimed();

            _timed = definition;
            _timedLeft = definition.Duration;

            switch (definition.Effect)
            {
                case PowerUpEffect.Zoomies:
                    StartBoost(definition.Duration, definition.Magnitude, definition.SettleSeconds);
                    break;
                case PowerUpEffect.SpringPaws:
                    _springPowerJumps = Mathf.Max(1, Mathf.RoundToInt(definition.Magnitude));
                    break;
            }

            return replaced;
        }

        /// <summary>
        /// Asks whether a stumble is avoided. Immunity avoids it for free; otherwise a shield
        /// avoids it and is used up (<paramref name="usedShield"/>).
        /// </summary>
        public bool TryAbsorbHit(out bool usedShield)
        {
            usedShield = false;
            if (IsObstacleImmune)
            {
                return true;
            }

            if (_shieldLeft > 0f)
            {
                _shieldLeft = 0f;
                usedShield = true;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Called when a jump starts. Returns the visual height multiplier: higher for a spring
        /// jump, which also clears crates until landing.
        /// </summary>
        public float OnJumpStarted(out int change)
        {
            change = PowerUpChange.None;
            if (_bonusSpringJumps > 0)
            {
                _bonusSpringJumps--;
                _jumpClearsCrates = true;
                return SpringJumpHeight;
            }

            if (_springPowerJumps > 0)
            {
                _springPowerJumps--;
                _jumpClearsCrates = true;
                if (_springPowerJumps == 0 && _timed != null && _timed.Effect == PowerUpEffect.SpringPaws)
                {
                    // Out of jumps: Spring Paws is over even if time remains.
                    _timed = null;
                    _timedLeft = 0f;
                    change = PowerUpChange.SpringUsedUp | PowerUpChange.TimedEnded;
                }

                return SpringJumpHeight;
            }

            _jumpClearsCrates = false;
            return 1f;
        }

        public void OnLanded()
        {
            _jumpClearsCrates = false;
        }

        /// <summary>Counts collected coins towards the signature. Returns true the moment it becomes ready.</summary>
        public bool AddCoins(int coins)
        {
            if (ChargeCoins <= 0 || coins <= 0)
            {
                return false;
            }

            bool wasReady = SignatureReady;
            _chargedCoins = Mathf.Min(ChargeCoins, _chargedCoins + coins);
            return !wasReady && SignatureReady;
        }

        /// <summary>
        /// Fires the signature move if charged. Returns false when it is not ready. The caller does
        /// what cannot be expressed as state (Cat Dash's lane hop, Happy Bark's coin burst).
        /// </summary>
        public bool TryUseSignature(SignatureMoveDefinition move, float zoomiesMultiplier)
        {
            if (move == null || !SignatureReady)
            {
                return false;
            }

            _chargedCoins = 0;
            switch (move.Effect)
            {
                case SignatureEffect.HappyBark:
                    _shieldLeft = Mathf.Max(_shieldLeft, 15f);
                    break;
                case SignatureEffect.CatDash:
                    _dashImmunityLeft = Mathf.Max(_dashImmunityLeft, move.ImmunitySeconds);
                    break;
                case SignatureEffect.SuperHop:
                    _bonusSpringJumps += Mathf.Max(1, Mathf.RoundToInt(move.Magnitude));
                    break;
                case SignatureEffect.MiniZoomies:
                    StartBoost(move.Magnitude, zoomiesMultiplier, 1f);
                    break;
            }

            return true;
        }

        /// <summary>Advances every timer by <paramref name="deltaTime"/> seconds of race time. Returns PowerUpChange flags.</summary>
        public int Tick(float deltaTime)
        {
            int change = PowerUpChange.None;

            if (_boostLeft > 0f)
            {
                _boostLeft -= deltaTime;
                if (_boostLeft <= 0f)
                {
                    _boostLeft = 0f;
                    _settleLeft = _settleDuration;
                }
            }
            else if (_settleLeft > 0f)
            {
                _settleLeft = Mathf.Max(0f, _settleLeft - deltaTime);
            }

            if (_dashImmunityLeft > 0f)
            {
                _dashImmunityLeft = Mathf.Max(0f, _dashImmunityLeft - deltaTime);
            }

            if (_shieldLeft > 0f)
            {
                _shieldLeft -= deltaTime;
                if (_shieldLeft <= 0f)
                {
                    _shieldLeft = 0f;
                    change |= PowerUpChange.ShieldExpired;
                }
            }

            if (_timed != null)
            {
                _timedLeft -= deltaTime;
                if (_timedLeft <= 0f)
                {
                    EndTimed();
                    change |= PowerUpChange.TimedEnded;
                }
            }

            return change;
        }

        private void StartBoost(float seconds, float multiplier, float settleSeconds)
        {
            _boostMultiplier = Mathf.Max(1f, multiplier);
            _boostLeft = Mathf.Max(_boostLeft, seconds);
            _settleDuration = Mathf.Max(0.01f, settleSeconds);
            _settleLeft = 0f;
        }

        /// <summary>Ends the timed slot. A Zoomies boost cut short goes into its shielded slow-down, never straight to normal.</summary>
        private void EndTimed()
        {
            if (_timed == null)
            {
                return;
            }

            if (_timed.Effect == PowerUpEffect.Zoomies && _boostLeft > 0f)
            {
                _boostLeft = 0f;
                _settleLeft = _settleDuration;
            }

            if (_timed.Effect == PowerUpEffect.SpringPaws)
            {
                _springPowerJumps = 0;
            }

            _timed = null;
            _timedLeft = 0f;
        }
    }
}
