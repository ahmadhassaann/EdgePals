#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace EdgePals.Utilities
{
    /// <summary>
    /// Draws the <see cref="DebugOverlay"/>. Separate component so it can be disabled while
    /// the overlay is hidden: Unity does not call OnGUI on a disabled behaviour, so a hidden
    /// overlay has no IMGUI cost at all.
    /// </summary>
    public sealed class DebugOverlayView : MonoBehaviour
    {
        private DebugOverlay _overlay;
        private GUIStyle _boxStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private Texture2D _background;

        public void Initialise(DebugOverlay overlay)
        {
            _overlay = overlay;
            useGUILayout = false;
        }

        private void OnDestroy()
        {
            if (_background != null)
            {
                Destroy(_background);
            }
        }

        private void OnGUI()
        {
            if (_overlay == null)
            {
                return;
            }

            EnsureStyles();

            // Scaled from a 1080p reference so it stays readable on a phone.
            float scale = Mathf.Max(0.75f, Screen.height / 1080f);
            float width = 560f * scale;
            float textHeight = 190f * scale;
            float buttonHeight = 56f * scale;
            float pad = 12f * scale;

            _labelStyle.fontSize = Mathf.RoundToInt(20f * scale);
            _buttonStyle.fontSize = Mathf.RoundToInt(18f * scale);

            var area = new Rect(pad, pad, width, textHeight + buttonHeight + pad * 3f);
            GUI.Box(area, GUIContent.none, _boxStyle);
            GUI.Label(new Rect(area.x + pad, area.y + pad, width - pad * 2f, textHeight), _overlay.Text, _labelStyle);

            float buttonWidth = (width - pad * 4f) / 3f;
            float buttonY = area.y + textHeight + pad * 2f;

            if (GUI.Button(new Rect(area.x + pad, buttonY, buttonWidth, buttonHeight), "Tier", _buttonStyle))
            {
                _overlay.CycleTier();
            }

            if (GUI.Button(new Rect(area.x + pad * 2f + buttonWidth, buttonY, buttonWidth, buttonHeight),
                    _overlay.LogRaceEvents ? "Log: ON" : "Log: OFF", _buttonStyle))
            {
                _overlay.ToggleEventLogging();
            }

            if (GUI.Button(new Rect(area.x + pad * 3f + buttonWidth * 2f, buttonY, buttonWidth, buttonHeight), "Hide", _buttonStyle))
            {
                _overlay.ToggleVisible();
            }
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null)
            {
                return;
            }

            _background = new Texture2D(1, 1);
            _background.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.65f));
            _background.Apply();

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = false,
                richText = false
            };
            _labelStyle.normal.textColor = Color.white;

            _boxStyle = new GUIStyle(GUI.skin.box);
            _boxStyle.normal.background = _background;

            _buttonStyle = new GUIStyle(GUI.skin.button);
        }
    }
}
#endif
