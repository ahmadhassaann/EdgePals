using EdgePals.Core;
using EdgePals.Race;
using EdgePals.Scoring;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// P15 juice: a soft white screen flash on a Perfect or a near miss, and a colour sweep
    /// across the screen when the race passes through a world gateway.
    ///
    /// Tier-aware: a full-screen transparent image is extra overdraw, so Low tier uses a weaker,
    /// shorter flash and a narrower sweep. With Reduce Motion on (Settings) there is no flash at
    /// all, and the gateway sweep becomes a gentle tint that fades in place.
    /// </summary>
    public sealed class ScreenFlashWidget : HudWidget
    {
        [Tooltip("Full-screen white image, disabled when not flashing.")]
        [SerializeField]
        private Image flash;

        [Tooltip("A tall colour band that sweeps across the screen at a gateway.")]
        [SerializeField]
        private Image sweep;

        [Tooltip("Peak alpha of the flash (Medium and High tier).")]
        [SerializeField]
        [Range(0f, 0.6f)]
        private float flashAlpha = 0.28f;

        [Tooltip("Seconds the flash lasts.")]
        [SerializeField]
        [Range(0.05f, 0.5f)]
        private float flashSeconds = 0.18f;

        [Tooltip("Seconds the gateway sweep takes to cross the screen.")]
        [SerializeField]
        [Range(0.3f, 2f)]
        private float sweepSeconds = 0.8f;

        private UiPulse _flash;
        private UiPulse _sweep;
        private float _peak;
        private bool _reduceMotion;
        private RectTransform _sweepRect;
        private RectTransform _area;

        public void EditorSetup(Image flashImage, Image sweepImage)
        {
            flash = flashImage;
            sweep = sweepImage;
        }

        /// <summary>Times the flash has fired this race (tests).</summary>
        public int FlashCount { get; private set; }

        /// <summary>True while either effect is on screen.</summary>
        /// <summary>Reduce Motion as read when the HUD bound (tests).</summary>
        public bool ReduceMotion => _reduceMotion;

        public bool IsShowing => (flash != null && flash.enabled) || (sweep != null && sweep.enabled);

        protected override void OnBind()
        {
            _reduceMotion = ServiceLocator.TryGet(out ISettingsService settings) && settings.ReduceMotion;
            _peak = Ctx.Tier == DeviceTier.Low ? flashAlpha * 0.5f : flashAlpha;
            _sweepRect = sweep != null ? sweep.rectTransform : null;
            _area = (RectTransform)transform;
            if (Ctx.Score != null)
            {
                Ctx.Score.Awarded += HandleAward;
            }

            OnRaceReset();
        }

        protected override void OnUnbind()
        {
            if (Ctx.Score != null)
            {
                Ctx.Score.Awarded -= HandleAward;
            }
        }

        public override void OnRaceReset()
        {
            FlashCount = 0;
            _flash.Stop();
            _sweep.Stop();
            if (flash != null)
            {
                flash.enabled = false;
            }

            if (sweep != null)
            {
                sweep.enabled = false;
            }
        }

        private void HandleAward(int racerId, ScoreAwardKind kind, int points)
        {
            if (racerId == Ctx.PlayerId && (kind == ScoreAwardKind.Perfect || kind == ScoreAwardKind.NearMiss))
            {
                Flash();
            }
        }

        /// <summary>One flash (a Perfect or a near miss). Does nothing with Reduce Motion on.</summary>
        public void Flash()
        {
            if (!Bound || _reduceMotion || flash == null)
            {
                return;
            }

            FlashCount++;
            flash.enabled = true;
            _flash.Start(Ctx.Tier == DeviceTier.Low ? flashSeconds * 0.7f : flashSeconds);
        }

        public override void OnRaceEvent(in RaceEventData e)
        {
            if (e.Type != RaceEventType.WorldChanged || sweep == null)
            {
                return;
            }

            // The colour cycles through the Sunny Toybox palette, one per gateway.
            Color c = (e.ValueA & 3) == 0 ? Ctx.Theme.mint : (e.ValueA & 3) == 1 ? Ctx.Theme.sky
                : (e.ValueA & 3) == 2 ? Ctx.Theme.lavender : Ctx.Theme.coral;
            c.a = 0f;
            sweep.color = c;
            sweep.enabled = true;
            float width = _area.rect.width * (Ctx.Tier == DeviceTier.Low ? 0.35f : 0.6f);
            _sweepRect.sizeDelta = new Vector2(_reduceMotion ? _area.rect.width : width, _sweepRect.sizeDelta.y);
            _sweep.Start(sweepSeconds);
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (_flash.Running)
            {
                _flash.Tick(dt);
                Color c = flash.color;
                c.a = _peak * (1f - _flash.Progress);
                flash.color = c;
                if (!_flash.Running)
                {
                    flash.enabled = false;
                }
            }

            if (_sweep.Running)
            {
                _sweep.Tick(dt);
                float t = _sweep.Progress;
                Color c = sweep.color;
                if (_reduceMotion)
                {
                    // No movement: a light tint that fades up and away.
                    c.a = 0.18f * Mathf.Sin(t * Mathf.PI);
                    _sweepRect.anchoredPosition = Vector2.zero;
                }
                else
                {
                    c.a = 0.45f * Mathf.Sin(t * Mathf.PI);
                    float span = _area.rect.width + _sweepRect.sizeDelta.x;
                    _sweepRect.anchoredPosition = new Vector2(-span * 0.5f + span * UiTween.EaseInOutSine(t), 0f);
                }

                sweep.color = c;
                if (!_sweep.Running)
                {
                    sweep.enabled = false;
                }
            }
        }
    }
}
