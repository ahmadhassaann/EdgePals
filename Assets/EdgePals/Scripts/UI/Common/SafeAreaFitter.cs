using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Fits its RectTransform to the device's safe area (notches, rounded corners, gesture bars),
    /// so nothing important hides under a camera cut-out. Re-applies only when the safe area or
    /// screen size changes. <see cref="SimulatedSafeArea"/> lets tests and the editor preview a notch.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _applied;
        private Vector2Int _appliedScreen;

        /// <summary>
        /// When set (width > 0), a safe area as fractions of the screen (0..1) used instead of
        /// Screen.safeArea - e.g. a 20:9 phone with a notch, in tests and editor previews.
        /// </summary>
        public static Rect SimulatedSafeArea { get; set; }

        /// <summary>Re-applies on the next frame (after changing <see cref="SimulatedSafeArea"/>).</summary>
        public void Refresh()
        {
            Apply(true);
        }

        private void OnEnable()
        {
            _rect = GetComponent<RectTransform>();
            Apply(true);
        }

        private void Update()
        {
            Apply(false);
        }

        private void Apply(bool force)
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            Rect simulated = SimulatedSafeArea;
            Rect safe = simulated.width > 0f ? simulated : Screen.safeArea;
            if (!force && safe == _applied && screen == _appliedScreen)
            {
                return;
            }

            _applied = safe;
            _appliedScreen = screen;
            Vector2 min;
            Vector2 max;
            if (simulated.width > 0f)
            {
                min = simulated.min;
                max = simulated.max;
            }
            else
            {
                if (screen.x <= 0 || screen.y <= 0)
                {
                    return;
                }

                min = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
                max = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
            }

            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
