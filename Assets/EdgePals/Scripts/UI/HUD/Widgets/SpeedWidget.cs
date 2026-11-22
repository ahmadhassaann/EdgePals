using EdgePals.PowerUps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// A friendly paw speedometer: a needle sweeping a half dial plus the speed in km/h.
    /// During Zoomies the dial glows through the rainbow and a "Zoomies!" word appears, so the
    /// state is never shown by colour alone.
    /// </summary>
    public sealed class SpeedWidget : HudWidget
    {
        [Tooltip("Needle, pivot at its base; rotated from +90 (stopped) to -90 (full dial).")]
        [SerializeField]
        private RectTransform needle;

        [Tooltip("Speed number.")]
        [SerializeField]
        private TMP_Text speedText;

        [Tooltip("Rainbow glow behind the dial, shown during Zoomies.")]
        [SerializeField]
        private Image glow;

        [Tooltip("'Zoomies!' word shown during Zoomies.")]
        [SerializeField]
        private TMP_Text zoomiesLabel;

        [Tooltip("The speed (km/h) at the end of the dial.")]
        [SerializeField]
        [Range(20f, 120f)]
        private float dialMaxKmh = 60f;

        private float _shownAngle = float.NaN;
        private int _shownKmh = -1;
        private bool _zoomies;

        public void EditorSetup(RectTransform needleRect, TMP_Text speed, Image glowImage, TMP_Text zoomies)
        {
            needle = needleRect;
            speedText = speed;
            glow = glowImage;
            zoomiesLabel = zoomies;
        }

        protected override void OnBind()
        {
            zoomiesLabel.text = Ctx.Text("hud.zoomies");
            SetZoomies(false);
        }

        private void SetZoomies(bool on)
        {
            _zoomies = on;
            glow.enabled = on;
            zoomiesLabel.enabled = on;
        }

        private void Update()
        {
            if (!Bound || Ctx.Runner == null)
            {
                return;
            }

            float metresPerSecond = Ctx.Runner.ForwardSpeed;
            int kmh = Mathf.RoundToInt(metresPerSecond * 3.6f);
            if (kmh != _shownKmh)
            {
                _shownKmh = kmh;
                speedText.SetText("{0}", kmh);
            }

            PowerUpState state = Ctx.Powers != null ? Ctx.Powers.State : null;
            bool zoomies = state != null && state.IsBoosting;
            if (zoomies != _zoomies)
            {
                SetZoomies(zoomies);
            }

            float angle = Mathf.Lerp(90f, -90f, Mathf.Clamp01(kmh / dialMaxKmh));
            if (zoomies)
            {
                // A happy jitter at the top of the dial, and the rainbow.
                angle += Mathf.Sin(Time.time * 40f) * 3f;
                // CanvasRenderer tint: changes the colour without rebuilding the glow's mesh.
                glow.canvasRenderer.SetColor(Color.HSVToRGB(Mathf.Repeat(Time.time * 0.8f, 1f), 0.65f, 1f));
            }

            if (float.IsNaN(_shownAngle) || Mathf.Abs(angle - _shownAngle) >= 0.3f)
            {
                _shownAngle = angle;
                needle.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }
}
