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
    public sealed class MobileVirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        public RectTransform background;
        public RectTransform handle;
        public float handleRange = 46f;
        public float deadZone = 0.08f;
        public Image backgroundImage;
        public Image handleImage;
        [Range(0.15f, 1f)] public float idleAlpha = 0.24f;
        [Range(0.35f, 1f)] public float activeAlpha = 0.65f;

        [Header("Left-Half Dynamic Floating Touch")]
        [Tooltip("Transparent capture zone (left ~40% of screen). When assigned, ContainsScreenPoint also reports points inside it.")]
        public RectTransform floatZone;
        [Tooltip("Canvas-space margin kept between the floating joystick ring and the screen edges.")]
        public float floatEdgeMargin = 14f;

        private int _activePointerId = int.MinValue;
        private Vector2 _value;
        private bool _floating;
        private Vector2 _restAnchoredPos;
        private bool _restCaptured;

        public Vector2 Value => _value;
        public bool IsActive => _activePointerId != int.MinValue;
        public int LastUguiFrame { get; private set; } = -10;

        private void Awake()
        {
            if (background == null) background = transform as RectTransform;
            if (backgroundImage == null && background != null) backgroundImage = background.GetComponent<Image>();
            if (handleImage == null && handle != null) handleImage = handle.GetComponent<Image>();
            ApplyVisualAlpha(false);
        }

        private void OnDisable()
        {
            ResetStick();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetStick();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) ResetStick();
        }

        private void Update()
        {
            if (_activePointerId == int.MinValue) return;
            if (!IsPointerStillDown(_activePointerId) && !WeChatTouchBridge.HasActiveDirectTouch)
            {
                ResetStick();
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

        public void OnPointerDown(PointerEventData eventData)
        {
            LastUguiFrame = Time.frameCount;
            BeginFloating(eventData.pointerId, eventData.position, eventData.pressEventCamera);
        }

        public void OnCancel(BaseEventData eventData)
        {
            ResetStick();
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
            if (!gameObject.activeInHierarchy) return false;
            if (background != null && RectTransformUtility.RectangleContainsScreenPoint(background, screenPos, null)) return true;
            if (floatZone != null && floatZone.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(floatZone, screenPos, null)) return true;
            return false;
        }

        /// <summary>Current resting anchored position of the joystick ring (thumb zone).</summary>
        public Vector2 RestAnchoredPosition => _restCaptured && _floating ? _restAnchoredPos : (background != null ? background.anchoredPosition : Vector2.zero);
        public bool IsFloating => _floating;

        /// <summary>Snap the joystick ring center to the touch-down point (clamped inside safe screen bounds), then begin tracking.</summary>
        public void BeginFloating(int pointerId, Vector2 screenPos, Camera cam)
        {
            if (background == null) background = transform as RectTransform;
            if (background == null) return;
            if (_activePointerId != int.MinValue && _activePointerId != pointerId) return;
            RectTransform parent = background.parent as RectTransform;
            if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPos, cam, out Vector2 local))
            {
                if (!_floating)
                {
                    _restAnchoredPos = background.anchoredPosition;
                    _restCaptured = true;
                }
                _floating = true;

                // Convert parent-local point to anchored position relative to the anchor reference (bottom-left anchor).
                Rect pr = parent.rect;
                Vector2 anchorRef = new Vector2(
                    Mathf.Lerp(pr.xMin, pr.xMax, (background.anchorMin.x + background.anchorMax.x) * 0.5f),
                    Mathf.Lerp(pr.yMin, pr.yMax, (background.anchorMin.y + background.anchorMax.y) * 0.5f));
                Vector2 target = local - anchorRef;

                // Clamp so the whole ring stays inside the parent canvas rect with a margin.
                Vector2 size = background.rect.size;
                Vector2 pivot = background.pivot;
                float minX = pr.xMin + floatEdgeMargin + size.x * pivot.x - anchorRef.x;
                float maxX = pr.xMax - floatEdgeMargin - size.x * (1f - pivot.x) - anchorRef.x;
                float minY = pr.yMin + floatEdgeMargin + size.y * pivot.y - anchorRef.y;
                float maxY = pr.yMax - floatEdgeMargin - size.y * (1f - pivot.y) - anchorRef.y;
                target.x = Mathf.Clamp(target.x, minX, Mathf.Max(minX, maxX));
                target.y = Mathf.Clamp(target.y, minY, Mathf.Max(minY, maxY));
                background.anchoredPosition = target;
            }
            BeginStick(pointerId, screenPos, cam);
        }

        private void ReturnFromFloating()
        {
            if (_floating && background != null && _restCaptured)
            {
                background.anchoredPosition = _restAnchoredPos;
            }
            _floating = false;
        }

        private void BeginStick(int pointerId, Vector2 screenPos, Camera cam)
        {
            if (_activePointerId != int.MinValue && _activePointerId != pointerId) return;
            _activePointerId = pointerId;
            ApplyVisualAlpha(true);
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

            // Always measure relative to rect.center so center touch yields (0,0) regardless of pivot.
            Vector2 delta = localPoint - background.rect.center;
            float radius = Mathf.Max(16f, handleRange);
            Vector2 clamped = Vector2.ClampMagnitude(delta, radius);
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

        private void ApplyVisualAlpha(bool active)
        {
            float a = active ? activeAlpha : idleAlpha;
            if (backgroundImage != null)
            {
                Color c = backgroundImage.color;
                c.a = a;
                backgroundImage.color = c;
            }
            if (handleImage != null)
            {
                Color c = handleImage.color;
                c.a = Mathf.Clamp01(a + 0.14f);
                handleImage.color = c;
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
            ReturnFromFloating();
            ApplyVisualAlpha(false);
        }
    }
}
