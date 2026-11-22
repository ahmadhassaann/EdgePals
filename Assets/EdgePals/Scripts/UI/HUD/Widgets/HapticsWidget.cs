using EdgePals.Core;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// A short buzz when the player's pet stumbles (P10), if Vibration is on in Settings.
    /// Phones only; in the editor it does nothing. At most one buzz per half second.
    /// </summary>
    public sealed class HapticsWidget : HudWidget
    {
        [Tooltip("Least time between two buzzes, seconds.")]
        [SerializeField]
        [Range(0.1f, 2f)]
        private float minInterval = 0.5f;

        private ISettingsService _settings;
        private float _next;

        /// <summary>Buzzes so far (for tests: counted even where the device cannot vibrate).</summary>
        public int Buzzes { get; private set; }

        protected override void OnBind()
        {
            ServiceLocator.TryGet(out _settings);
        }

        public override void OnRaceEvent(in RaceEventData e)
        {
            // A short buzz on a stumble and when the child's pet finishes (P13), if allowed.
            bool buzz = e.Type == RaceEventType.ObstacleHit || e.Type == RaceEventType.RacerFinished;
            if (!buzz || e.RacerId != Ctx.PlayerId || _settings == null || !_settings.VibrationEnabled ||
                Time.unscaledTime < _next)
            {
                return;
            }

            _next = Time.unscaledTime + minInterval;
            Buzzes++;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
