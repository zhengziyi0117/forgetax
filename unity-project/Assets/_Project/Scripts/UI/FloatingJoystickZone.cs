using UnityEngine;
using UnityEngine.EventSystems;

namespace ForgeTax.UI
{
    /// <summary>
    /// Transparent left-side touch-capture zone for the dynamic floating joystick.
    /// Sits behind HUD buttons and above the full-screen TouchLookPad, covering the left ~40%
    /// (lower portion) of the screen. Pressing anywhere inside snaps the circular joystick
    /// center to the touch point; releasing returns it to its resting thumb-zone position.
    /// </summary>
    public sealed class FloatingJoystickZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public MobileVirtualJoystick joystick;
        private int _pointerId = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            if (joystick == null || _pointerId != int.MinValue) return;
            _pointerId = e.pointerId;
            joystick.BeginFloating(e.pointerId, e.position, e.pressEventCamera);
        }

        public void OnDrag(PointerEventData e)
        {
            if (joystick == null || e.pointerId != _pointerId) return;
            joystick.ExternalDrag(e.pointerId, e.position);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (joystick == null || e.pointerId != _pointerId) return;
            _pointerId = int.MinValue;
            joystick.ExternalPointerUp(e.pointerId);
        }

        private void OnDisable()
        {
            _pointerId = int.MinValue;
        }
    }
}
