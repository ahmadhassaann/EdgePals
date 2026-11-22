using UnityEngine;
using UnityEngine.EventSystems;

namespace EdgePals.UI
{
    /// <summary>A button that reports whether a finger is holding it down.</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHeld { get; private set; }

        public void OnPointerDown(PointerEventData eventData)
        {
            IsHeld = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            IsHeld = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            IsHeld = false;
        }

        private void OnDisable()
        {
            IsHeld = false;
        }
    }
}
