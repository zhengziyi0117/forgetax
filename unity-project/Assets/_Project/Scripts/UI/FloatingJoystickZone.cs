using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ForgeTax.UI
{
    /// <summary>
    /// Transparent left-side touch-capture zone for the dynamic floating joystick.
    /// Sits behind HUD buttons and above the full-screen TouchLookPad, covering the left ~40%
    /// (lower portion) of the screen. Pressing anywhere inside snaps the circular joystick
    /// center to the touch point; releasing returns it to its resting thumb-zone position.
    /// Disables raycastTarget while any blocking modal is open so modal buttons are never blocked.
    /// </summary>
    public sealed class FloatingJoystickZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        public MobileVirtualJoystick joystick;
        private Image _zoneImage;
        private bool _raycastEnabled = true;
        private int _pointerId = int.MinValue;

        public bool RaycastEnabled => _raycastEnabled;

        private void Awake()
        {
            _zoneImage = GetComponent<Image>();
        }

        public void SetRaycastEnabled(bool enabled)
        {
            _raycastEnabled = enabled;
            if (_zoneImage == null) _zoneImage = GetComponent<Image>();
            if (_zoneImage != null) _zoneImage.raycastTarget = enabled;
            if (!enabled && _pointerId != int.MinValue)
            {
                int prev = _pointerId;
                _pointerId = int.MinValue;
                if (joystick != null) joystick.ExternalPointerUp(prev);
            }
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!_raycastEnabled || joystick == null || _pointerId != int.MinValue) return;
            _pointerId = e.pointerId;
            joystick.BeginFloating(e.pointerId, e.position, e.pressEventCamera);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!_raycastEnabled || joystick == null || e.pointerId != _pointerId) return;
            joystick.ExternalDrag(e.pointerId, e.position);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (joystick == null || e.pointerId != _pointerId) return;
            _pointerId = int.MinValue;
            joystick.ExternalPointerUp(e.pointerId);
        }

        public void OnCancel(BaseEventData e)
        {
            ReleaseActivePointer();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ReleaseActivePointer();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) ReleaseActivePointer();
        }

        private void Update()
        {
            if (_pointerId == int.MinValue) return;
            bool down = false;
            if (_pointerId >= 0)
            {
                int count = Input.touchCount;
                for (int i = 0; i < count; i++)
                {
                    UnityEngine.Touch t = Input.GetTouch(i);
                    if (t.fingerId == _pointerId)
                    {
                        down = t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled;
                        break;
                    }
                }
            }
            else
            {
                down = Input.GetMouseButton(0);
            }
            if (!down && !WeChatTouchBridge.HasActiveDirectTouch)
            {
                ReleaseActivePointer();
            }
        }

        private void ReleaseActivePointer()
        {
            if (_pointerId == int.MinValue) return;
            int prev = _pointerId;
            _pointerId = int.MinValue;
            if (joystick != null) joystick.ExternalPointerUp(prev);
        }

        private void OnDisable()
        {
            ReleaseActivePointer();
        }
    }
}
