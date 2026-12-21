using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ForgeTax.UI
{
    /// <summary>
    /// Mobile virtual joystick routed 100% through UGUI EventSystem pointer interfaces,
    /// guaranteeing compatibility with WeChat Mini Game WXTouchInputOverride on real phones.
    /// Supports simultaneous multi-touch alongside TouchLookPad and action buttons.
    /// </summary>
    public sealed class MobileVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform background;
        public RectTransform handle;
        public float handleRange = 48f;
        public float deadZone = 0.08f;

        private int _activePointerId = int.MinValue;
        private Vector2 _value;

        public Vector2 Value => _value;
        public bool IsActive => _activePointerId != int.MinValue;

        private void Awake()
        {
            if (background == null) background = transform as RectTransform;
        }

        private void OnDisable()
        {
            ResetStick();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != int.MinValue) return;
            _activePointerId = eventData.pointerId;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            ResetStick();
        }

        private void UpdateStick(PointerEventData eventData)
        {
            if (background == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                background, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
            {
                return;
            }

            float radius = Mathf.Max(16f, handleRange);
            Vector2 clamped = Vector2.ClampMagnitude(localPoint, radius);
            Vector2 norm = clamped / radius;
            if (norm.magnitude < deadZone)
            {
                norm = Vector2.zero;
                clamped = Vector2.zero;
            }

            _value = norm;
            if (handle != null)
            {
                handle.anchoredPosition = clamped;
            }
        }

        public void ResetStick()
        {
            _activePointerId = int.MinValue;
            _value = Vector2.zero;
            if (handle != null)
            {
                handle.anchoredPosition = Vector2.zero;
            }
        }
    }

    /// <summary>
    /// Full-screen transparent UGUI touch pad placed as the FIRST child of MinimalHUD_Canvas
    /// (behind all HUD buttons, joystick, and modals).
    /// - Dragging rotates the first-person 3D workshop camera (yaw/pitch).
    /// - A short tap fires OnWorldTap(screenPos) for 3D Physics.Raycast interaction.
    /// - Holding still on the anvil optionally triggers OnWorldHoldStart/OnWorldHoldEnd.
    /// Because it uses UGUI pointer interfaces, every touch on real WeChat phones flows through
    /// EventSystem + WXTouchInputOverride with zero raw-Input dependency.
    /// </summary>
    public sealed class TouchLookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public float tapMaxDragPixels = 20f;
        public float tapMaxDuration = 0.36f;
        public float holdTriggerDelay = 0.28f;

        public Action<Vector2> OnLookDelta;
        public Action<Vector2> OnWorldTap;
        public Func<Vector2, bool> CanStartWorldHold;
        public Action OnWorldHoldStart;
        public Action OnWorldHoldEnd;

        private int _activePointerId = int.MinValue;
        private Vector2 _downPos;
        private Vector2 _lastPos;
        private float _downTime;
        private float _totalDrag;
        private bool _draggingLook;
        private bool _holdingWorld;

        private void OnDisable()
        {
            EndPointer(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != int.MinValue) return;
            _activePointerId = eventData.pointerId;
            _downPos = eventData.position;
            _lastPos = eventData.position;
            _downTime = Time.unscaledTime;
            _totalDrag = 0f;
            _draggingLook = false;
            _holdingWorld = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;

            Vector2 delta = eventData.position - _lastPos;
            _lastPos = eventData.position;
            _totalDrag += delta.magnitude;

            if (!_draggingLook && _totalDrag >= tapMaxDragPixels)
            {
                _draggingLook = true;
                if (_holdingWorld)
                {
                    _holdingWorld = false;
                    OnWorldHoldEnd?.Invoke();
                }
            }

            if (_draggingLook && delta.sqrMagnitude > 0.0001f)
            {
                OnLookDelta?.Invoke(delta);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            bool isShortTap = !_draggingLook && !_holdingWorld
                && _totalDrag < tapMaxDragPixels
                && (Time.unscaledTime - _downTime) <= tapMaxDuration;
            Vector2 tapPos = eventData.position;
            EndPointer(false);

            if (isShortTap)
            {
                OnWorldTap?.Invoke(tapPos);
            }
        }

        private void Update()
        {
            if (_activePointerId == int.MinValue) return;
            if (!_draggingLook && !_holdingWorld && (Time.unscaledTime - _downTime) >= holdTriggerDelay)
            {
                if (CanStartWorldHold != null && CanStartWorldHold(_downPos))
                {
                    _holdingWorld = true;
                    OnWorldHoldStart?.Invoke();
                }
            }
        }

        private void EndPointer(bool fireTap)
        {
            if (_holdingWorld)
            {
                _holdingWorld = false;
                OnWorldHoldEnd?.Invoke();
            }
            _activePointerId = int.MinValue;
            _draggingLook = false;
            _totalDrag = 0f;
        }
    }
}
