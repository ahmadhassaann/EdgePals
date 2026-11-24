using System.Collections;
using System.Collections.Generic;
using System.Text;
using EdgePals.Core;
using EdgePals.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// Real-pointer check: every visible button on the main menu must be found by the UI raycast
    /// at its centre, the same test the EventSystem runs for a finger or a mouse. The other
    /// menu tests press buttons in code, which is how buttons stayed unreachable from P09 to P16
    /// (their own CanvasGroup blocked raycasts) without any test noticing.
    /// </summary>
    public sealed class PointerPlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            ServiceLocator.Clear();
        }

        [UnityTest]
        public IEnumerator MainMenu_EveryButtonIsHitByAPointerAtItsCentre()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            MenuRoot root = null;
            float waited = 0f;
            while (((root = Object.FindAnyObjectByType<MenuRoot>()) == null || root.Router.Top == null) && waited < 10f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNotNull(root, "The main menu loaded.");

            // Let the screen's fade-in and any loading overlay finish.
            yield return new WaitForSecondsRealtime(1.5f);

            EventSystem events = EventSystem.current;
            Assert.IsNotNull(events, "The menu has an EventSystem.");

            var hits = new List<RaycastResult>();
            var missed = new StringBuilder();
            int checkedButtons = 0;
            foreach (HudButton button in root.Router.Top.GetComponentsInChildren<HudButton>())
            {
                if (!button.isActiveAndEnabled || !button.Interactable)
                {
                    continue;
                }

                var rect = (RectTransform)button.transform;
                Canvas canvas = button.GetComponentInParent<Canvas>().rootCanvas;
                Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                Vector2 centre = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
                if (centre.x < 0f || centre.y < 0f || centre.x > Screen.width || centre.y > Screen.height)
                {
                    continue;
                }

                checkedButtons++;
                hits.Clear();
                events.RaycastAll(new PointerEventData(events) { position = centre }, hits);
                bool reached = false;
                foreach (RaycastResult hit in hits)
                {
                    if (hit.gameObject.transform.IsChildOf(button.transform))
                    {
                        reached = true;
                        break;
                    }
                }

                if (!reached)
                {
                    missed.Append(' ').Append(button.name).Append(" (").Append(hits.Count).Append(" hits)");
                }
            }

            Debug.Log("[EdgePals test] Pointer check: " + checkedButtons + " main menu buttons.");
            Assert.Greater(checkedButtons, 5, "The main menu shows its buttons.");
            Assert.IsTrue(missed.Length == 0, "Buttons a finger or mouse cannot reach:" + missed);
        }
    }
}
