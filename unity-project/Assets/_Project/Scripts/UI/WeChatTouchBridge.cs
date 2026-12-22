using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ForgeTax.Audio;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.UI
{
    /// <summary>
    /// Bulletproof WeChat Mini Game runtime bootstrap & dual-path touch bridge.
    /// 1. Calls WX.InitSDK on startup and re-enables WXTouchInputOverride on EventSystem so
    ///    official UGUI touch events are guaranteed registered AFTER SDK initialization.
    /// 2. Subscribes directly to WX.OnTouchStart/Move/End/Cancel as Path B fallback:
    ///    ALWAYS routes interactive UGUI Buttons (especially modal Restart/Menu buttons) BEFORE
    ///    virtual joystick or TouchLookPad, and respects TouchLookPad.RaycastEnabled when modals are open.
    /// </summary>
    public sealed class WeChatTouchBridge : MonoBehaviour
    {
        public MobileVirtualJoystick virtualJoystick;
        public TouchLookPad touchLookPad;

        /// <summary>True while Path B direct WX touch callbacks have at least one active finger down.</summary>
        public static bool HasActiveDirectTouch { get; private set; }

        private bool _audioGestureSent;

        private void Update()
        {
            if (_audioGestureSent) return;
            // Unity Input path (Editor / desktop / when WX override feeds Input): unlock WebAudio on first gesture.
            if (Input.touchCount > 0 || Input.GetMouseButtonDown(0))
            {
                WorkshopAudioManager.NotifyUserGesture();
                _audioGestureSent = true;
            }
        }

#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
        private enum TouchRoute { None, Joystick, Button, LookPad }
        private sealed class ActiveWxTouch
        {
            public TouchRoute Route;
            public GameObject ButtonObj;
            public Vector2 LastPos;
        }

        private readonly Dictionary<int, ActiveWxTouch> _activeTouches = new Dictionary<int, ActiveWxTouch>();
        private readonly List<RaycastResult> _raycastBuffer = new List<RaycastResult>(16);
        private PointerEventData _cachedPed;
        private bool _registered;

        private void Start()
        {
            try
            {
                WX.InitSDK((int code) =>
                {
                    Debug.Log("[WeChatTouchBridge] WX.InitSDK ready, code=" + code);
                    bool overrideActive = RefreshWxTouchInputOverride();
                    if (!overrideActive)
                    {
                        Debug.LogWarning("[WeChatTouchBridge] WXTouchInputOverride inactive; enabling Path B direct WX touch fallback.");
                        RegisterDirectTouchListeners();
                    }
                    else
                    {
                        UnregisterDirectTouchListeners();
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WeChatTouchBridge] WX.InitSDK failed: " + ex.Message);
            }
        }

        private void OnDestroy()
        {
            UnregisterDirectTouchListeners();
        }

        private static bool RefreshWxTouchInputOverride()
        {
            EventSystem es = EventSystem.current ?? FindObjectOfType<EventSystem>();
            if (es == null) return false;
            WXTouchInputOverride wxOverride = es.GetComponent<WXTouchInputOverride>();
            if (wxOverride == null) wxOverride = es.gameObject.AddComponent<WXTouchInputOverride>();
            if (wxOverride != null)
            {
                wxOverride.enabled = false;
                wxOverride.enabled = true;
            }
            StandaloneInputModule sim = es.GetComponent<StandaloneInputModule>();
            return sim != null && wxOverride != null && sim.inputOverride == wxOverride;
        }

        private void RegisterDirectTouchListeners()
        {
            if (_registered) return;
            _registered = true;
            WX.OnTouchStart(OnWxTouchStart);
            WX.OnTouchMove(OnWxTouchMove);
            WX.OnTouchEnd(OnWxTouchEnd);
            WX.OnTouchCancel(OnWxTouchCancel);
        }

        private void UnregisterDirectTouchListeners()
        {
            HasActiveDirectTouch = false;
            _activeTouches.Clear();
            if (!_registered) return;
            _registered = false;
            WX.OffTouchStart(OnWxTouchStart);
            WX.OffTouchMove(OnWxTouchMove);
            WX.OffTouchEnd(OnWxTouchEnd);
            WX.OffTouchCancel(OnWxTouchCancel);
        }

        private PointerEventData GetReusablePed(int pointerId, Vector2 pos, Vector2 pressPos)
        {
            EventSystem es = EventSystem.current;
            if (_cachedPed == null && es != null) _cachedPed = new PointerEventData(es);
            if (_cachedPed == null) return null;
            _cachedPed.Reset();
            _cachedPed.pointerId = pointerId;
            _cachedPed.position = pos;
            _cachedPed.pressPosition = pressPos;
            return _cachedPed;
        }

        private static Vector2 ToUnityScreenPos(float clientX, float clientY)
        {
            // wx-game-kit/wx-wasm-sdk/utils.js formatTouchEvent already multiplies by DPR and flips Y
            // into Unity bottom-left screen pixel coordinates. Clamp to current Screen bounds for safety.
            return new Vector2(
                Mathf.Clamp(clientX, 0f, Mathf.Max(1f, Screen.width)),
                Mathf.Clamp(clientY, 0f, Mathf.Max(1f, Screen.height)));
        }

        private void OnWxTouchStart(OnTouchStartListenerResult res)
        {
            if (res == null || res.changedTouches == null) return;

            // Real-phone WeChat Path B: first native touch must unlock suspended WebAudio.
            WorkshopAudioManager.NotifyUserGesture();

            for (int i = 0; i < res.changedTouches.Length; i++)
            {
                var t = res.changedTouches[i];
                int id = t.identifier;
                Vector2 pos = ToUnityScreenPos(t.clientX, t.clientY);

                // 1. Interactive UGUI Button ALWAYS takes highest priority (prevents joystick/lookpad
                //    from ever swallowing clicks on EndRunRestartBtn, MenuModal, or HUD buttons).
                GameObject btnObj = RaycastButtonAt(pos);
                if (btnObj != null)
                {
                    _activeTouches[id] = new ActiveWxTouch { Route = TouchRoute.Button, ButtonObj = btnObj, LastPos = pos };
                    HasActiveDirectTouch = _activeTouches.Count > 0;
                    var ped = GetReusablePed(id, pos, pos);
                    if (ped != null) ExecuteEvents.Execute(btnObj, ped, ExecuteEvents.pointerDownHandler);
                    continue;
                }

                // If TouchLookPad raycast is disabled, a blocking modal is open — do not route to joystick or lookpad.
                if (touchLookPad != null && !touchLookPad.RaycastEnabled)
                {
                    continue;
                }

                // 2. Virtual joystick check
                if (virtualJoystick != null && virtualJoystick.isActiveAndEnabled && virtualJoystick.ContainsScreenPoint(pos))
                {
                    _activeTouches[id] = new ActiveWxTouch { Route = TouchRoute.Joystick, LastPos = pos };
                    HasActiveDirectTouch = _activeTouches.Count > 0;
                    virtualJoystick.ExternalPointerDown(id, pos);
                    continue;
                }

                // 3. Open screen -> TouchLookPad (camera drag + 3D world tap + Anvil hold)
                if (touchLookPad != null && touchLookPad.isActiveAndEnabled && touchLookPad.RaycastEnabled)
                {
                    _activeTouches[id] = new ActiveWxTouch { Route = TouchRoute.LookPad, LastPos = pos };
                    HasActiveDirectTouch = _activeTouches.Count > 0;
                    touchLookPad.ExternalPointerDown(id, pos);
                }
            }
        }

        private void OnWxTouchMove(OnTouchStartListenerResult res)
        {
            if (res == null || res.changedTouches == null) return;
            for (int i = 0; i < res.changedTouches.Length; i++)
            {
                var t = res.changedTouches[i];
                if (!_activeTouches.TryGetValue(t.identifier, out ActiveWxTouch active)) continue;
                Vector2 pos = ToUnityScreenPos(t.clientX, t.clientY);
                active.LastPos = pos;

                if (active.Route == TouchRoute.Joystick && virtualJoystick != null)
                {
                    virtualJoystick.ExternalDrag(t.identifier, pos);
                }
                else if (active.Route == TouchRoute.LookPad && touchLookPad != null)
                {
                    touchLookPad.ExternalDrag(t.identifier, pos);
                }
            }
        }

        private void OnWxTouchEnd(OnTouchStartListenerResult res) => HandleTouchFinish(res, false);
        private void OnWxTouchCancel(OnTouchStartListenerResult res) => HandleTouchFinish(res, true);

        private void HandleTouchFinish(OnTouchStartListenerResult res, bool canceled)
        {
            if (res == null || res.changedTouches == null) return;
            for (int i = 0; i < res.changedTouches.Length; i++)
            {
                var t = res.changedTouches[i];
                if (!_activeTouches.TryGetValue(t.identifier, out ActiveWxTouch active)) continue;
                _activeTouches.Remove(t.identifier);
                HasActiveDirectTouch = _activeTouches.Count > 0;

                Vector2 pos = ToUnityScreenPos(t.clientX, t.clientY);
                if (active.Route == TouchRoute.Joystick && virtualJoystick != null)
                {
                    virtualJoystick.ExternalPointerUp(t.identifier);
                }
                else if (active.Route == TouchRoute.Button && active.ButtonObj != null)
                {
                    var ped = GetReusablePed(t.identifier, pos, active.LastPos);
                    if (ped != null)
                    {
                        ExecuteEvents.Execute(active.ButtonObj, ped, ExecuteEvents.pointerUpHandler);
                        if (!canceled && RaycastButtonAt(pos) == active.ButtonObj)
                        {
                            Button clicked = active.ButtonObj.GetComponent<Button>();
                            if (clicked != null && clicked.interactable)
                            {
                                ExecuteEvents.Execute(active.ButtonObj, ped, ExecuteEvents.pointerClickHandler);
                            }
                            else if (clicked != null && MinimalHudController.Instance != null)
                            {
                                // Light hint only; touch already swallowed (no look / no 3D click).
                                MinimalHudController.Instance.NotifyDisabledButtonTapped(clicked);
                            }
                        }
                    }
                }
                else if (active.Route == TouchRoute.LookPad && touchLookPad != null)
                {
                    touchLookPad.ExternalPointerUp(t.identifier, pos);
                }
            }
        }

        private GameObject RaycastButtonAt(Vector2 screenPos)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return null;
            var ped = GetReusablePed(0, screenPos, screenPos);
            if (ped == null) return null;
            _raycastBuffer.Clear();
            es.RaycastAll(ped, _raycastBuffer);
            for (int i = 0; i < _raycastBuffer.Count; i++)
            {
                GameObject go = _raycastBuffer[i].gameObject;
                if (go == null) continue;
                if (touchLookPad != null && go == touchLookPad.gameObject) continue;
                Button btn = go.GetComponentInParent<Button>();
                // v26: swallow touches on visible buttons even when disabled, so tapping a
                // greyed-out action does not rotate the camera or trigger a 3D world click.
                if (btn != null && btn.gameObject.activeInHierarchy)
                {
                    return btn.gameObject;
                }
            }
            return null;
        }
#endif
    }
}
