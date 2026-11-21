using System;
using UnityEngine;

namespace EdgePals.Player
{
    /// <summary>
    /// Owns the pet's height above the ground.
    ///
    /// The hop is integrated from a take-off speed and gravity rather than played back from a
    /// curve, so it reads as weight rather than as an animation, and the fall can be heavier
    /// than the rise. <see cref="RunnerTuning"/> solves those numbers from the authored jump
    /// height and the jump duration the track was validated against, so a real arc and a fair
    /// track are not a trade-off.
    ///
    /// There is deliberately no double jump and no air control over height: both would let a
    /// player through obstacle rows the validator proved should require a choice.
    ///
    /// Ticked by <see cref="RunnerController"/>; it has no Update of its own.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class JumpController : MonoBehaviour
    {
        private RunnerTuning _tuning;
        private float _groundHeight;

        /// <summary>True from take-off until the moment of landing.</summary>
        public bool IsAirborne { get; private set; }

        /// <summary>Height in metres, measured in the same space as the pet's Y position.</summary>
        public float Height { get; private set; }

        /// <summary>
        /// Visual height multiplier for the current jump (Spring Paws, Super Hop). Changes only how
        /// high the pet is drawn - never the airtime the track was validated with.
        /// </summary>
        public float VisualHeightScale { get; set; } = 1f;

        /// <summary>The height to draw the pet at: <see cref="Height"/> scaled by <see cref="VisualHeightScale"/>.</summary>
        public float DisplayHeight => _groundHeight + (Height - _groundHeight) * VisualHeightScale;

        /// <summary>Vertical speed in metres/second. Positive is rising.</summary>
        public float VerticalVelocity { get; private set; }

        /// <summary>Rise progress from 0 at take-off to 1 at the apex, for the stretch animation.</summary>
        public float NormalisedRise =>
            _tuning == null || _tuning.TakeoffVelocity <= 0f
                ? 0f
                : Mathf.Clamp01(VerticalVelocity / _tuning.TakeoffVelocity);

        public event Action Jumped;

        /// <summary>Raised on landing with the downward speed, so the squash can match the drop.</summary>
        public event Action<float> Landed;

        public void Initialise(RunnerTuning tuning, float groundHeight)
        {
            _tuning = tuning;
            _groundHeight = groundHeight;
            ResetToGround();
        }

        public void ResetToGround()
        {
            IsAirborne = false;
            Height = _groundHeight;
            VerticalVelocity = 0f;
        }

        /// <summary>
        /// Starts a hop. Returns false when the pet is already in the air, which is what makes
        /// a repeated tap harmless rather than an exploit. The controller decides everything
        /// else about whether a jump is allowed right now.
        /// </summary>
        public bool TryJump()
        {
            if (_tuning == null || IsAirborne)
            {
                return false;
            }

            IsAirborne = true;
            VerticalVelocity = _tuning.TakeoffVelocity;

            Jumped?.Invoke();
            return true;
        }

        /// <summary>Integrates the arc. <paramref name="deltaTime"/> is already clamped by the controller.</summary>
        public void Tick(float deltaTime)
        {
            if (_tuning == null || !IsAirborne)
            {
                return;
            }

            // Semi-implicit Euler: velocity first, then position. Stable at any frame rate,
            // and the height it produces does not drift with frame time the way the explicit
            // form does.
            float gravity = VerticalVelocity > 0f ? _tuning.RiseGravity : _tuning.FallGravity;
            VerticalVelocity -= gravity * deltaTime;
            Height += VerticalVelocity * deltaTime;

            if (Height <= _groundHeight && VerticalVelocity <= 0f)
            {
                float impactSpeed = -VerticalVelocity;

                Height = _groundHeight;
                VerticalVelocity = 0f;
                IsAirborne = false;
                VisualHeightScale = 1f;

                Landed?.Invoke(impactSpeed);
            }
        }
    }
}
