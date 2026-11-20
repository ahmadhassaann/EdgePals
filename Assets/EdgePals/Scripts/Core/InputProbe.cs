#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace EdgePals.Core
{
    /// <summary>
    /// DEVELOPMENT BUILDS ONLY: started with <c>-inputDebug</c>. On every mouse, pen or touch press
    /// it logs what the input and UI systems see (pointer position, the EventSystem and its input
    /// module, and the UI objects under the pointer), to find why a press does not reach a button.
    /// Allocates only when a press happens.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InputProbe : MonoBehaviour
    {
        private readonly List<RaycastResult> _hits = new List<RaycastResult>(8);

        public static bool Requested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-inputDebug") >= 0;

        public static void Create(Transform host)
        {
            if (host.GetComponent<InputProbe>() == null)
            {
                host.gameObject.AddComponent<InputProbe>();
            }

            var devices = new StringBuilder("[input] devices:");
            foreach (InputDevice device in InputSystem.devices)
            {
                devices.Append(' ').Append(device.layout).Append(device.enabled ? string.Empty : "(disabled)");
            }

            GameLog.Info(devices.ToString());
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Report("mouse", mouse.position.ReadValue());
            }

            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                Report("touch", touch.primaryTouch.position.ReadValue());
            }

            Pen pen = Pen.current;
            if (pen != null && pen.tip.wasPressedThisFrame)
            {
                Report("pen", pen.position.ReadValue());
            }
        }

        private void Report(string source, Vector2 position)
        {
            var line = new StringBuilder("[input] ").Append(source).Append(" press at ").Append(position)
                .Append(" screen ").Append(Screen.width).Append('x').Append(Screen.height)
                .Append(" pointer=").Append(Pointer.current != null ? Pointer.current.layout : "none");
            EventSystem events = EventSystem.current;
            if (events == null)
            {
                line.Append(" EventSystem=NONE");
            }
            else
            {
                line.Append(" EventSystem=").Append(events.name)
                    .Append(" module=").Append(events.currentInputModule != null ? events.currentInputModule.GetType().Name : "none")
                    .Append(" count=").Append(FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length);
                var data = new PointerEventData(events) { position = position };
                _hits.Clear();
                events.RaycastAll(data, _hits);
                line.Append(" hits=").Append(_hits.Count);
                for (int i = 0; i < _hits.Count && i < 4; i++)
                {
                    line.Append(i == 0 ? " [" : ", ").Append(_hits[i].gameObject.name);
                }

                if (_hits.Count > 0)
                {
                    line.Append(']');
                }
            }

            // Display mapping: uGUI drops a press it thinks came from another display.
            Vector3 relative = Display.RelativeMouseAt(new Vector3(position.x, position.y, 0f));
            line.Append(" displays=").Append(Display.displays.Length)
                .Append(" relativeMouseAt=").Append(relative)
                .Append(" render=").Append(Display.main.renderingWidth).Append('x').Append(Display.main.renderingHeight)
                .Append(" system=").Append(Display.main.systemWidth).Append('x').Append(Display.main.systemHeight)
                .Append(" fullScreen=").Append(Screen.fullScreen);
            foreach (UnityEngine.UI.GraphicRaycaster raycaster in FindObjectsByType<UnityEngine.UI.GraphicRaycaster>(FindObjectsSortMode.None))
            {
                Canvas canvas = raycaster.GetComponent<Canvas>();
                var data = new PointerEventData(EventSystem.current) { position = position };
                _hits.Clear();
                raycaster.Raycast(data, _hits);
                int graphics = UnityEngine.UI.GraphicRegistry.GetRaycastableGraphicsForCanvas(canvas).Count;
                line.Append(" | raycaster ").Append(raycaster.name).Append(raycaster.isActiveAndEnabled ? string.Empty : "(off)")
                    .Append(" display=").Append(canvas.targetDisplay).Append(" mode=").Append(canvas.renderMode)
                    .Append(" graphics=").Append(graphics).Append(" hits=").Append(_hits.Count);
            }

            GameLog.Info(line.ToString());
        }
    }
}
#endif
