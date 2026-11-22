using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Tiny allocation-free tween helpers for the HUD (no tween package): easing curves, and a
    /// <see cref="UiPulse"/> value type a widget keeps as a field and advances in its own Update.
    /// </summary>
    public static class UiTween
    {
        /// <summary>Overshoots then settles: the "pop" for badges and numbers.</summary>
        public static float EaseOutBack(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }

        public static float EaseOutCubic(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        public static float EaseInOutSine(float t)
        {
            return -(Mathf.Cos(Mathf.PI * Mathf.Clamp01(t)) - 1f) * 0.5f;
        }

        /// <summary>A bounce in scale: 1 -> peak -> 1 over the duration (sine-shaped, slightly springy).</summary>
        public static float Bounce(float t, float peak)
        {
            t = Mathf.Clamp01(t);
            return 1f + (peak - 1f) * Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
        }

        /// <summary>A decaying left-right shake offset in pixels.</summary>
        public static float Shake(float t, float pixels)
        {
            t = Mathf.Clamp01(t);
            return Mathf.Sin(t * 40f) * pixels * (1f - t);
        }
    }

    /// <summary>
    /// A one-shot timer for a widget animation (bounce, shake, fly). Value type: keep it as a
    /// field, call <see cref="Start"/>, and read <see cref="Progress"/> each frame.
    /// </summary>
    public struct UiPulse
    {
        private float _elapsed;
        private float _duration;

        public bool Running => _duration > 0f && _elapsed < _duration;

        /// <summary>0..1 while running, 1 when finished.</summary>
        public float Progress => _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 1f;

        public void Start(float duration)
        {
            _duration = Mathf.Max(0.01f, duration);
            _elapsed = 0f;
        }

        /// <summary>Advances by unscaled time (the HUD keeps animating while the race is paused) or scaled time.</summary>
        public bool Tick(float deltaTime)
        {
            if (!Running)
            {
                return false;
            }

            _elapsed += deltaTime;
            return true;
        }

        public void Stop()
        {
            _duration = 0f;
        }
    }
}
