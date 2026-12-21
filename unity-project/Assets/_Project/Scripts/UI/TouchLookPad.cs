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
    /// - Long press on the Anvil triggers OnWorldHoldStart/OnWorldHoldEnd.
    /// Supports both UGUI EventSystem (Path A) and direct WeChatTouchBridge fallback (Path B).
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

        public int LastUguiFrame { get; private set; } = -10;

        private void OnDisable()
        {
            EndPointer();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            LastUguiFrame = Time.frameCount;
            BeginLook(eventData.pointerId, eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            LastUguiFrame = Time.frameCount;
            MoveLook(eventData.pointerId, eventData.position);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            LastUguiFrame = Time.frameCount;
            ReleaseLook(eventData.pointerId, eventData.position);
        }

        public void ExternalPointerDown(int pointerId, Vector2 screenPos) => BeginLook(pointerId, screenPos);
        public void ExternalDrag(int pointerId, Vector2 screenPos) => MoveLook(pointerId, screenPos);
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

        private void ReleaseLook(int pointerId, Vector2 pos)
        {
            if (pointerId != _activePointerId) return;
            bool isShortTap = !_draggingLook && !_holdingWorld
                && _totalDrag < tapMaxDragPixels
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
            if (!_draggingLook && !_holdingWorld && (Time.unscaledTime - _downTime) >= holdTriggerDelay)
            {
                if (CanStartWorldHold != null && CanStartWorldHold(_downPos))
                {
                    _holdingWorld = true;
                    OnWorldHoldStart?.Invoke();
                }
            }
        }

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
