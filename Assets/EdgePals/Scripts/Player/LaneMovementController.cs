using System;
using UnityEngine;

namespace EdgePals.Player
{
    /// <summary>
    /// Owns one number: where the pet is across the track.
    ///
    /// Lane movement is a timed blend between two lane centres rather than a speed applied
    /// each frame. That guarantees a lane change always takes exactly the duration the track
    /// was validated against, at any frame rate, and that the pet can never end up between
    /// two lanes because a frame was long.
    ///
    /// It has no Update of its own. <see cref="RunnerController"/> ticks it, so the order of
    /// lane, jump, slide and forward motion inside a frame is defined in one place instead of
    /// depending on Unity's component order.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LaneMovementController : MonoBehaviour
    {
        private RunnerTuning _tuning;

        private int _currentLane;
        private float _startX;
        private float _targetX;
        private float _blendTimer;

        private int _bufferedDirection;
        private float _bufferTimer;

        private float _previousX;

        /// <summary>Lane the pet is heading for, and the one the track system is told about.</summary>
        public int CurrentLane => _currentLane;

        /// <summary>Current X position across the track, in metres.</summary>
        public float HorizontalPosition { get; private set; }

        /// <summary>Sideways speed in metres/second, for the camera and the lean animation.</summary>
        public float HorizontalVelocity { get; private set; }

        /// <summary>True while the pet is still crossing between lanes.</summary>
        public bool IsChangingLanes => _tuning != null && _blendTimer < _activeDuration;

        /// <summary>Duration of the lane change in progress: the tuned one, or a dash's (P05).</summary>
        private float _activeDuration;

        /// <summary>Raised with (fromLane, toLane) when a change starts.</summary>
        public event Action<int, int> LaneChangeStarted;

        /// <summary>Raised with the requested direction when there is no lane that way.</summary>
        public event Action<int> LaneChangeBlocked;

        /// <summary>Snaps to a lane and clears any pending input. Call before the race starts.</summary>
        public void Initialise(RunnerTuning tuning, int startLane)
        {
            _tuning = tuning;
            _currentLane = tuning.IsValidLane(startLane) ? startLane : tuning.CentreLane;

            HorizontalPosition = tuning.GetLaneX(_currentLane);
            _previousX = HorizontalPosition;
            _startX = HorizontalPosition;
            _targetX = HorizontalPosition;
            _blendTimer = tuning.LaneChangeDuration;
            _activeDuration = tuning.LaneChangeDuration;

            HorizontalVelocity = 0f;
            _bufferedDirection = 0;
            _bufferTimer = 0f;
        }

        /// <summary>
        /// Asks to move one lane in <paramref name="direction"/> (-1 left, +1 right).
        ///
        /// Mid-change, the request is remembered instead of interrupting the current move.
        /// That is what lets a child swipe left twice quickly and cross two lanes, without a
        /// spammed swipe letting them teleport across the track faster than the validator
        /// assumed anyone could move.
        /// </summary>
        /// <returns>True if the request was taken now or buffered; false if it was rejected.</returns>
        /// <summary>
        /// An immediate, very quick lane hop (Luna's Cat Dash): cancels any buffered swipe and
        /// moves one lane in <paramref name="duration"/> seconds. Only ever quicker than a normal
        /// lane change, so it can never make a validated row harder.
        /// </summary>
        public bool Dash(int direction, float duration)
        {
            if (_tuning == null || direction == 0)
            {
                return false;
            }

            _bufferTimer = 0f;
            if (!BeginLaneChange(direction > 0 ? 1 : -1))
            {
                return false;
            }

            _activeDuration = Mathf.Min(Mathf.Max(0.01f, duration), _tuning.LaneChangeDuration);
            return true;
        }

        public bool RequestLaneChange(int direction)
        {
            if (_tuning == null || direction == 0)
            {
                return false;
            }

            direction = direction > 0 ? 1 : -1;

            if (IsChangingLanes)
            {
                // One pending request only. A newer swipe replaces the older one, which is
                // what the player expects: the last thing they asked for is what happens.
                _bufferedDirection = direction;
                _bufferTimer = _tuning.LaneChangeInputBuffer;
                return true;
            }

            return BeginLaneChange(direction);
        }

        /// <summary>Advances the blend. <paramref name="deltaTime"/> is already clamped by the controller.</summary>
        public void Tick(float deltaTime)
        {
            if (_tuning == null)
            {
                return;
            }

            float duration = _activeDuration;

            if (_blendTimer < duration)
            {
                _blendTimer = Mathf.Min(_blendTimer + deltaTime, duration);

                float normalised = duration > 0f ? _blendTimer / duration : 1f;
                HorizontalPosition = Mathf.LerpUnclamped(
                    _startX, _targetX, _tuning.EvaluateLaneEase(normalised));
            }
            else
            {
                HorizontalPosition = _targetX;
            }

            HorizontalVelocity = deltaTime > 0f ? (HorizontalPosition - _previousX) / deltaTime : 0f;
            _previousX = HorizontalPosition;

            TickBuffer(deltaTime);
        }

        /// <summary>Forgets a pending swipe. Used when the pet is reset or the race is interrupted.</summary>
        public void ClearBufferedInput()
        {
            _bufferedDirection = 0;
            _bufferTimer = 0f;
        }

        private void TickBuffer(float deltaTime)
        {
            if (_bufferedDirection == 0)
            {
                return;
            }

            _bufferTimer -= deltaTime;
            if (_bufferTimer <= 0f)
            {
                // Expired. An old swipe firing seconds later would feel like the pet moving on
                // its own, which is worse than losing the input.
                _bufferedDirection = 0;
                return;
            }

            if (IsChangingLanes)
            {
                return;
            }

            int direction = _bufferedDirection;
            _bufferedDirection = 0;
            _bufferTimer = 0f;
            BeginLaneChange(direction);
        }

        private bool BeginLaneChange(int direction)
        {
            int target = _currentLane + direction;
            if (!_tuning.IsValidLane(target))
            {
                // Already against the edge of the track. Reported so the animation can nudge
                // the pet and show the child their swipe was heard - a request that does
                // nothing and says nothing reads as a broken control.
                LaneChangeBlocked?.Invoke(direction);
                return false;
            }

            int previousLane = _currentLane;
            _currentLane = target;

            _startX = HorizontalPosition;
            _targetX = _tuning.GetLaneX(target);
            _blendTimer = 0f;
            _activeDuration = _tuning.LaneChangeDuration;

            if (_tuning.LaneChangeDuration <= 0f)
            {
                HorizontalPosition = _targetX;
            }

            LaneChangeStarted?.Invoke(previousLane, target);
            return true;
        }
    }
}
