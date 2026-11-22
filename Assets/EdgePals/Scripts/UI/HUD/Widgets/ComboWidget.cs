using EdgePals.Race;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The combo multiplier badge, x1 to x5. Each step up makes it a little bigger and its glow
    /// stronger (the number says it too, so it never relies on the glow); a stumble shakes it
    /// and drops it back to x1. The glow pulses through CanvasRenderer alpha, which does not
    /// rebuild any mesh.
    /// </summary>
    public sealed class ComboWidget : HudWidget
    {
        [Tooltip("Scaled with the multiplier and shaken on a stumble.")]
        [SerializeField]
        private RectTransform badge;

        [Tooltip("Soft glow behind the badge.")]
        [SerializeField]
        private Image glow;

        [Tooltip("The 'x3' text.")]
        [SerializeField]
        private TMP_Text label;

        [Tooltip("Badge background (its colour warms up with the combo).")]
        [SerializeField]
        private Image plate;

        private int _multiplier = 1;
        private UiPulse _grow;
        private UiPulse _shake;
        private Vector2 _home;
        private string _format;

        public void EditorSetup(RectTransform badgeRect, Image glowImage, TMP_Text text, Image plateImage)
        {
            badge = badgeRect;
            glow = glowImage;
            label = text;
            plate = plateImage;
        }

        /// <summary>The multiplier on screen (for tests).</summary>
        public int ShownMultiplier => _multiplier;

        protected override void OnBind()
        {
            _home = badge.anchoredPosition;
            _format = Ctx.Text("hud.combo");
            if (Ctx.Score != null)
            {
                Ctx.Score.ComboChanged += HandleCombo;
            }

            OnRaceReset();
        }

        protected override void OnUnbind()
        {
            if (Ctx.Score != null)
            {
                Ctx.Score.ComboChanged -= HandleCombo;
            }
        }

        public override void OnRaceReset()
        {
            _grow.Stop();
            _shake.Stop();
            badge.anchoredPosition = _home;
            Show(1);
            ApplyScale(1f);
        }

        public override void OnRaceEvent(in RaceEventData e)
        {
            if (e.Type == RaceEventType.ObstacleHit && e.RacerId == Ctx.PlayerId)
            {
                _shake.Start(0.45f);
            }
        }

        private void HandleCombo(int racerId, int multiplier, int steps)
        {
            if (racerId != Ctx.PlayerId)
            {
                return;
            }

            if (multiplier > _multiplier)
            {
                _grow.Start(0.4f);
            }
            else if (multiplier < _multiplier)
            {
                _shake.Start(0.45f);
            }

            Show(multiplier);
        }

        private void Show(int multiplier)
        {
            _multiplier = Mathf.Clamp(multiplier, 1, 5);
            label.SetText(_format, _multiplier);
            float warm = (_multiplier - 1) / 4f;
            plate.color = Color.Lerp(Ctx.Theme.sky, Ctx.Theme.coral, warm);
            glow.canvasRenderer.SetAlpha(warm);
            ApplyScale(1f);
        }

        private float BaseScale => 1f + 0.08f * (_multiplier - 1);

        private void ApplyScale(float bounce)
        {
            float s = BaseScale * bounce;
            badge.localScale = new Vector3(s, s, 1f);
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_grow.Running)
            {
                _grow.Tick(dt);
                ApplyScale(UiTween.Bounce(_grow.Progress, 1.35f));
            }

            if (_shake.Running)
            {
                _shake.Tick(dt);
                badge.anchoredPosition = _home + new Vector2(UiTween.Shake(_shake.Progress, 14f), 0f);
            }

            if (_multiplier >= 3)
            {
                // A gentle breathing glow once the combo is worth showing off.
                float warm = (_multiplier - 1) / 4f;
                glow.canvasRenderer.SetAlpha(warm * (0.75f + 0.25f * Mathf.Sin(Time.time * 6f)));
            }
        }
    }
}
