using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ForgeTax.UI
{
    /// <summary>
    /// Crisp 0.94x press scale feedback for primary HUD & modal buttons (works even when Time.timeScale == 0).
    /// Safely triggers a subtle WeChat haptic tap on real phones when available.
    /// </summary>
    public sealed class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.94f;
        private Vector3 _baseScale = Vector3.one;
        private bool _captured;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _captured = true;
        }

        private void OnDisable()
        {
            if (_captured) transform.localScale = _baseScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_captured) { _baseScale = transform.localScale; _captured = true; }
            Button btn = GetComponent<Button>();
            if (btn != null && !btn.interactable) return;
            transform.localScale = _baseScale * pressedScale;
            TryVibrateShort();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_captured) transform.localScale = _baseScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_captured) transform.localScale = _baseScale;
        }

        private static bool _vibrateInitialized;
        private static MethodInfo _vibrateMethod;
        private static object[] _vibrateArgs;

        private static void TryVibrateShort()
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            try
            {
                if (!_vibrateInitialized)
                {
                    _vibrateInitialized = true;
                    Type wxType = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX, Assembly-CSharp");
                    if (wxType == null) return;
                    MethodInfo m = wxType.GetMethod("VibrateShort", BindingFlags.Public | BindingFlags.Static);
                    if (m == null) return;
                    var parms = m.GetParameters();
                    if (parms.Length == 1)
                    {
                        object opt = Activator.CreateInstance(parms[0].ParameterType);
                        FieldInfo tf = parms[0].ParameterType.GetField("type", BindingFlags.Public | BindingFlags.Instance);
                        if (tf != null && tf.FieldType == typeof(string)) tf.SetValue(opt, "light");
                        _vibrateMethod = m;
                        _vibrateArgs = new[] { opt };
                    }
                }
                if (_vibrateMethod != null)
                {
                    _vibrateMethod.Invoke(null, _vibrateArgs);
                }
            }
            catch { /* Ignore haptic errors on unsupported devices */ }
#endif
        }
    }
}
