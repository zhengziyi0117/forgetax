using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.UI
{
    /// <summary>
    /// Full-screen transparent UGUI touch pad placed as the FIRST child of MinimalHUD_Canvas.
    /// - Dragging rotates the first-person 3D workshop camera (yaw/pitch).
    /// - Short tap fires OnWorldTap(screenPos) for 3D Physics.Raycast interaction.
    /// - Optional long press (>= 0.45s) on the Anvil triggers OnWorldHoldStart/OnWorldHoldEnd,
    ///   guarded by a per-frame hardware touch watchdog so WeChat can NEVER leave it stuck.
    /// - Temporarily disables raycastTarget when any blocking modal is open so modal taps
    ///   (e.g. Restart, Menu, EndRun) can NEVER be intercepted on WeChat.
    /// Supports both UGUI EventSystem (Path A) and direct WeChatTouchBridge fallback (Path B).
    /// </summary>
    public sealed class TouchLookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        [Tooltip("Camera look rotation only starts once the pointer travels at least this far from the touch-down point.")]
        public float dragDeadzonePx = 12f;
        [Tooltip("A release counts as a 3D tap when total travel from touch-down stays below this.")]
        public float tapMaxDragPixels = 18f;
        public float tapMaxDuration = 0.35f;
        public float holdTriggerDelay = 0.48f;

        /// <summary>Only set true inside automated unit/probe tests simulating a held touch.</summary>
        public static bool TestSimulateHardwarePress;

        public Action<Vector2> OnLookDelta;
        public Action<Vector2> OnWorldTap;
        public Func<Vector2, bool> CanStartWorldHold;
        public Action OnWorldHoldStart;
        public Action OnWorldHoldEnd;

        private Image _padImage;
        private bool _raycastEnabled = true;
        private int _activePointerId = int.MinValue;
        private Vector2 _downPos;
        private Vector2 _lastPos;
        private float _downTime;
        private float _totalDrag;
        private bool _draggingLook;
        private bool _holdingWorld;

        public int LastUguiFrame { get; private set; } = -10;
        public bool RaycastEnabled => _raycastEnabled;

        private float GetEffectiveDragDeadzonePx()
        {
            float dpi = Screen.dpi > 40f ? Screen.dpi : 160f;
            return Mathf.Clamp(dpi / 25.4f * 2.2f, Mathf.Max(12f, dragDeadzonePx), 44f);
        }

        private float GetEffectiveTapMaxDragPx()
        {
            float dpi = Screen.dpi > 40f ? Screen.dpi : 160f;
            return Mathf.Clamp(dpi / 25.4f * 3.8f, Mathf.Max(18f, tapMaxDragPixels), 68f);
        }

        private void Awake()
        {
            _padImage = GetComponent<Image>();
        }

        public void SetRaycastEnabled(bool enabled)
        {
            _raycastEnabled = enabled;
            if (_padImage == null) _padImage = GetComponent<Image>();
            if (_padImage != null) _padImage.raycastTarget = enabled;
            if (!enabled) EndPointer();
        }

        private void OnDisable() => EndPointer();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) EndPointer(); }
        private void OnApplicationPause(bool pauseStatus) { if (pauseStatus) EndPointer(); }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_raycastEnabled) return;
            LastUguiFrame = Time.frameCount;
            BeginLook(eventData.pointerId, eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_raycastEnabled) return;
            LastUguiFrame = Time.frameCount;
            MoveLook(eventData.pointerId, eventData.position);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            LastUguiFrame = Time.frameCount;
            ReleaseLook(eventData.pointerId, eventData.position);
        }

        public void OnCancel(BaseEventData eventData)
        {
            EndPointer();
        }

        public void ExternalPointerDown(int pointerId, Vector2 screenPos)
        {
            if (!_raycastEnabled) return;
            BeginLook(pointerId, screenPos);
        }

        public void ExternalDrag(int pointerId, Vector2 screenPos)
        {
            if (!_raycastEnabled) return;
            MoveLook(pointerId, screenPos);
        }

        public void ExternalPointerUp(int pointerId, Vector2 screenPos) => ReleaseLook(pointerId, screenPos);

        private void BeginLook(int pointerId, Vector2 pos)
        {
            if (_activePointerId != int.MinValue && _activePointerId != pointerId) return;
            _activePointerId = pointerId;
            _downPos = pos;
            _lastPos = pos;
            _downTime = Time.unscaledTime;
            _totalDrag = 0f;
            _draggingLook = false;
            _holdingWorld = false;
        }

        private void MoveLook(int pointerId, Vector2 pos)
        {
            if (pointerId != _activePointerId) return;

            Vector2 delta = pos - _lastPos;
            _lastPos = pos;
            _totalDrag = Mathf.Max(_totalDrag, (pos - _downPos).magnitude);

            if (!_draggingLook && _totalDrag >= GetEffectiveDragDeadzonePx())
            {
                _draggingLook = true;
                delta = Vector2.zero; // Eliminate start-of-drag jump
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

        private void ReleaseLook(int pointerId, Vector2 pos)
        {
            if (pointerId != _activePointerId) return;
            _totalDrag = Mathf.Max(_totalDrag, (pos - _downPos).magnitude);
            bool isShortTap = _raycastEnabled
                && !_holdingWorld
                && _totalDrag < GetEffectiveTapMaxDragPx()
                && (Time.unscaledTime - _downTime) <= tapMaxDuration;
            EndPointer();

            if (isShortTap)
            {
                OnWorldTap?.Invoke(pos);
            }
        }

        private void Update()
        {
            if (_activePointerId == int.MinValue) return;

            // Per-pointer watchdog: accurately verify THIS pointerId is still down even during multi-touch.
            bool hardwareDown = IsPointerStillDown(_activePointerId)
                || WeChatTouchBridge.HasActiveDirectTouch
                || TestSimulateHardwarePress;
            if (!hardwareDown && (Time.unscaledTime - _downTime) > 0.05f)
            {
                EndPointer();
                return;
            }

            if (!_draggingLook && !_holdingWorld && hardwareDown && (Time.unscaledTime - _downTime) >= Mathf.Max(0.45f, holdTriggerDelay))
            {
                if (CanStartWorldHold != null && CanStartWorldHold(_downPos))
                {
                    _holdingWorld = true;
                    OnWorldHoldStart?.Invoke();
                }
            }
        }

        private static bool IsPointerStillDown(int pointerId)
        {
            if (pointerId >= 0)
            {
                int count = Input.touchCount;
                for (int i = 0; i < count; i++)
                {
                    UnityEngine.Touch t = Input.GetTouch(i);
                    if (t.fingerId == pointerId)
                    {
                        return t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled;
                    }
                }
                return false;
            }
            return Input.GetMouseButton(0);
        }

        public void ForceEndPointer() => EndPointer();

        private void EndPointer()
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
