using System;
using EdgePals.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace EdgePals.UI
{
    /// <summary>
    /// A big friendly HUD button: fires <see cref="Clicked"/> on release, squishes while held,
    /// and claims the touches that start on it so a press never also becomes a swipe.
    /// Touch area is at least <see cref="MinTouchSize"/> reference pixels in each direction,
    /// whatever size the art is.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HudButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        IPointerExitHandler, ITouchBlocker
    {
        /// <summary>Accessibility rule: 120 px at the 1920x1080 reference resolution.</summary>
        public const float MinTouchSize = 120f;

        [Tooltip("The part that squishes when pressed (usually the button's art). Defaults to this transform.")]
        [SerializeField]
        private RectTransform visual;

        [Tooltip("Whether the button reacts. A disabled button is also drawn faded.")]
        [SerializeField]
        private bool interactable = true;

        [Tooltip("Optional group faded when the button is disabled.")]
        [SerializeField]
        private CanvasGroup fadeGroup;

        private RectTransform _rect;
        private Canvas _canvas;
        private bool _pressed;
        private float _squish;

        public event Action Clicked;

        /// <summary>
        /// P15: raised the moment a finger goes down (not on release). The tap controls use it
        /// so a jump has no extra delay.
        /// </summary>
        public event Action Pressed;

        /// <summary>Any button anywhere was clicked (P13: the tap sound). Allocation-free.</summary>
        public static event Action<HudButton> AnyClicked;

        /// <summary>Something will happen when this is pressed (tests check that no button is dead).</summary>
        public bool HasListeners => Clicked != null;

        public bool Interactable
        {
            get => interactable;
            set
            {
                if (interactable == value)
                {
                    return;
                }

                interactable = value;
                if (fadeGroup != null)
                {
                    fadeGroup.alpha = value ? 1f : 0.45f;
                }
            }
        }

        public void EditorSetup(RectTransform art, CanvasGroup group)
        {
            visual = art;
            fadeGroup = group;
            AllowRaycasts(group);
        }

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _canvas = GetComponentInParent<Canvas>();
            if (visual == null)
            {
                visual = _rect;
            }

            // The fade group sits on the button itself. With blocksRaycasts off (how the UI
            // builders made it until P16) the button's own touch area can never be hit by a real
            // finger or mouse, so make sure it is on. Disabled buttons still ignore presses
            // through `interactable`.
            AllowRaycasts(fadeGroup);
        }

        private static void AllowRaycasts(CanvasGroup group)
        {
            if (group != null)
            {
                group.blocksRaycasts = true;
                group.interactable = true;
            }
        }

        private void OnEnable()
        {
            TouchBlockers.Register(this);
        }

        private void OnDisable()
        {
            TouchBlockers.Unregister(this);
            _pressed = false;
            _squish = 0f;
            if (visual != null)
            {
                visual.localScale = Vector3.one;
            }
        }

        /// <summary>Same test the EventSystem uses, so blocked and clickable areas match exactly.</summary>
        public bool Blocks(Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || _rect == null)
            {
                return false;
            }

            Camera eventCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera
                : null;
            return RectTransformUtility.RectangleContainsScreenPoint(_rect, screenPosition, eventCamera);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _pressed = interactable;
            if (interactable)
            {
                Pressed?.Invoke();
            }
        }

        /// <summary>Tests: as if a finger went down on the button.</summary>
        public void SimulatePress()
        {
            if (interactable)
            {
                Pressed?.Invoke();
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _pressed = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (interactable)
            {
                AnyClicked?.Invoke(this);
                Clicked?.Invoke();
            }
        }

        /// <summary>For tests and keyboard shortcuts.</summary>
        public void SimulateClick()
        {
            if (interactable)
            {
                AnyClicked?.Invoke(this);
                Clicked?.Invoke();
            }
        }

        private void Update()
        {
            // Unscaled, so buttons still feel alive on the pause menu.
            float target = _pressed ? 1f : 0f;
            if (Mathf.Approximately(_squish, target))
            {
                return;
            }

            _squish = Mathf.MoveTowards(_squish, target, Time.unscaledDeltaTime * 12f);
            float s = 1f - 0.1f * _squish;
            visual.localScale = new Vector3(s, s, 1f);
        }
    }
}
