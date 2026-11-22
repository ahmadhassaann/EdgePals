using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace EdgePals.UI
{
    /// <summary>
    /// An invisible area that turns finger drags into menu gestures: a continuous drag (turn
    /// the wardrobe pet) and a left/right swipe (browse the pet carousel). Needs a raycast
    /// graphic on the same object (<see cref="TouchArea"/>).
    /// </summary>
    public sealed class SwipeArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("Horizontal travel (reference pixels) that counts as a swipe.")]
        [SerializeField]
        private float swipeDistance = 120f;

        private float _travel;
        private Canvas _canvas;

        /// <summary>Horizontal drag this frame, in reference pixels (positive = right).</summary>
        public event Action<float> Dragged;

        /// <summary>A finished swipe: -1 left, +1 right.</summary>
        public event Action<int> Swiped;

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();
        }

        private float Scale => _canvas != null && _canvas.rootCanvas != null ? Mathf.Max(0.01f, _canvas.rootCanvas.scaleFactor) : 1f;

        public void OnBeginDrag(PointerEventData eventData)
        {
            _travel = 0f;
        }

        public void OnDrag(PointerEventData eventData)
        {
            float dx = eventData.delta.x / Scale;
            _travel += dx;
            Dragged?.Invoke(dx);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (Mathf.Abs(_travel) >= swipeDistance)
            {
                Swiped?.Invoke(_travel > 0f ? 1 : -1);
            }

            _travel = 0f;
        }
    }
}
