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
    /// Mobile virtual joystick supporting both UGUI EventSystem pointer events (Path A)
    /// and direct WeChatTouchBridge driving (Path B) with per-pointerId multi-touch isolation.
    /// </summary>
    public sealed class MobileVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform background;
        public RectTransform handle;
        public float handleRange = 46f;
        public float deadZone = 0.08f;

        private int _activePointerId = int.MinValue;
        private Vector2 _value;

        public Vector2 Value => _value;
        public bool IsActive => _activePointerId != int.MinValue;
        public int LastUguiFrame { get; private set; } = -10;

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
            LastUguiFrame = Time.frameCount;
            BeginStick(eventData.pointerId, eventData.position, eventData.pressEventCamera);
        }

        public void OnDrag(PointerEventData eventData)
        {
            LastUguiFrame = Time.frameCount;
            MoveStick(eventData.pointerId, eventData.position, eventData.pressEventCamera);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            LastUguiFrame = Time.frameCount;
            EndStick(eventData.pointerId);
        }

        // Direct fallback entry points invoked by WeChatTouchBridge when UGUI did not consume a touch
        public void ExternalPointerDown(int pointerId, Vector2 screenPos) => BeginStick(pointerId, screenPos, null);
        public void ExternalDrag(int pointerId, Vector2 screenPos) => MoveStick(pointerId, screenPos, null);
        public void ExternalPointerUp(int pointerId) => EndStick(pointerId);

        public bool ContainsScreenPoint(Vector2 screenPos)
        {
            if (background == null || !gameObject.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(background, screenPos, null);
        }

        private void BeginStick(int pointerId, Vector2 screenPos, Camera cam)
        {
            if (_activePointerId != int.MinValue && _activePointerId != pointerId) return;
            _activePointerId = pointerId;
            UpdateStick(screenPos, cam);
        }

        private void MoveStick(int pointerId, Vector2 screenPos, Camera cam)
        {
            if (pointerId != _activePointerId) return;
            UpdateStick(screenPos, cam);
        }

        private void EndStick(int pointerId)
        {
            if (pointerId != _activePointerId) return;
            ResetStick();
        }

        private void UpdateStick(Vector2 screenPos, Camera cam)
        {
            if (background == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, screenPos, cam, out Vector2 localPoint))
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
}
