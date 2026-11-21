using System;
using UnityEngine;

namespace EdgePals.Player
{
    /// <summary>
    /// Owns the slide: a fixed-length low state, plus the shrunken collider that goes with it.
    ///
    /// The length is fixed rather than held-while-pressed for two reasons. A swipe has no
    /// "still held" to read on a touch screen, and the track validator spaces low arches
    /// using exactly this duration - a slide the player could cut short or stretch out would
    /// make a validated track either unfair or trivial.
    ///
    /// The collider shrink is honest housekeeping: the track decides a hit from
    /// <see cref="RunnerController.IsSliding"/>, but leaving a full-height collider on a
    /// crouching pet would produce contacts that do not match what the player sees.
    ///
    /// Ticked by <see cref="RunnerController"/>; it has no Update of its own.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlideController : MonoBehaviour
    {
        [Tooltip("Collider shrunk while sliding. Optional: leave empty to change nothing.")]
        [SerializeField]
        private CapsuleCollider bodyCollider;

        private RunnerTuning _tuning;
        private float _timer;

        private float _standingHeight;
        private float _standingRadius;
        private Vector3 _standingCentre;
        private bool _hasCollider;

        public bool IsSliding => _timer > 0f;

        /// <summary>Slide progress from 0 at the start to 1 at the end, for the animation blend.</summary>
        public float NormalisedProgress
        {
            get
            {
                if (_tuning == null || _tuning.SlideDuration <= 0f || !IsSliding)
                {
                    return 0f;
                }

                return 1f - Mathf.Clamp01(_timer / _tuning.SlideDuration);
            }
        }

        public event Action SlideStarted;

        public event Action SlideEnded;

        public void Initialise(RunnerTuning tuning)
        {
            _tuning = tuning;

            if (bodyCollider == null)
            {
                bodyCollider = GetComponent<CapsuleCollider>();
            }

            _hasCollider = bodyCollider != null;
            if (_hasCollider)
            {
                _standingHeight = bodyCollider.height;
                _standingRadius = bodyCollider.radius;
                _standingCentre = bodyCollider.center;
            }

            _timer = 0f;
            RestoreCollider();
        }

        /// <summary>
        /// Starts a slide. Returns false if one is already running; the controller decides
        /// whether sliding is allowed at all right now.
        /// </summary>
        public bool TrySlide()
        {
            if (_tuning == null || IsSliding)
            {
                return false;
            }

            _timer = _tuning.SlideDuration;
            ShrinkCollider();

            SlideStarted?.Invoke();
            return true;
        }

        /// <summary>Counts the slide down. <paramref name="deltaTime"/> is already clamped by the controller.</summary>
        public void Tick(float deltaTime)
        {
            if (!IsSliding)
            {
                return;
            }

            _timer -= deltaTime;
            if (_timer <= 0f)
            {
                _timer = 0f;
                RestoreCollider();
                SlideEnded?.Invoke();
            }
        }

        /// <summary>Ends a slide immediately, without the completion event. Used when resetting.</summary>
        public void CancelSlide()
        {
            _timer = 0f;
            RestoreCollider();
        }

        private void OnDisable()
        {
            // A pooled or disabled pet must never be re-enabled still crouching.
            CancelSlide();
        }

        private void ShrinkCollider()
        {
            if (!_hasCollider)
            {
                return;
            }

            float scale = _tuning.SlideHeightScale;

            // Radius shrinks with height: a capsule cannot be shorter than twice its radius,
            // so scaling height alone would silently be clamped and the pet would never
            // actually crouch.
            bodyCollider.height = _standingHeight * scale;
            bodyCollider.radius = _standingRadius * scale;
            bodyCollider.center = new Vector3(
                _standingCentre.x, _standingCentre.y * scale, _standingCentre.z);
        }

        private void RestoreCollider()
        {
            if (!_hasCollider)
            {
                return;
            }

            bodyCollider.height = _standingHeight;
            bodyCollider.radius = _standingRadius;
            bodyCollider.center = _standingCentre;
        }
    }
}
