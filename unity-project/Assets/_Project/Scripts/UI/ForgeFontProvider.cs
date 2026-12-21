using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ForgeTax.UI
{
    /// <summary>
    /// Centralized Chinese-capable font loader for Unity WebGL &amp; WeChat Mini Game.
    /// Loads the bundled subsetted CJK font from Resources/Fonts/ForgeChinese so all
    /// UI Text and 3D TextMesh elements render Chinese cleanly without relying on
    /// LegacyRuntime.ttf (which lacks CJK glyphs on WebGL / WeChat).
    /// </summary>
    public static class ForgeFontProvider
    {
        public const string ResourcePath = "Fonts/ForgeChinese";
        private static Font _cachedFont;
#if WEIXINMINIGAME && !UNITY_EDITOR
        private static bool _wxFallbackRequested;
#endif

        public static Font GetFont()
        {
            if (_cachedFont != null) return _cachedFont;

            Font loaded = Resources.Load<Font>(ResourcePath);
#if UNITY_EDITOR
            if (loaded == null)
            {
                loaded = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Resources/Fonts/ForgeChinese.otf");
            }
            if (loaded == null)
            {
                loaded = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Resources/Fonts/ForgeChinese.ttf");
            }
#endif
            if (loaded != null)
            {
                _cachedFont = loaded;
                return _cachedFont;
            }

            // Last-resort fallback (e.g. if Resources asset has not been imported yet).
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>
        /// Applies the bundled Chinese font to every Text and TextMesh under root,
        /// and optionally disables raycastTarget on non-button decorative texts.
        /// </summary>
        public static void ApplyFontToHierarchy(GameObject root, bool disableTextRaycast = false)
        {
            if (root == null) return;
            Font font = GetFont();
            if (font == null) return;

            Text[] uiTexts = root.GetComponentsInChildren<Text>(true);
            if (uiTexts != null)
            {
                for (int i = 0; i < uiTexts.Length; i++)
                {
                    if (uiTexts[i] == null) continue;
                    uiTexts[i].font = font;
                    if (disableTextRaycast) uiTexts[i].raycastTarget = false;
                }
            }

            TextMesh[] meshes = root.GetComponentsInChildren<TextMesh>(true);
            if (meshes != null)
            {
                for (int i = 0; i < meshes.Length; i++)
                {
                    if (meshes[i] == null) continue;
                    meshes[i].font = font;
                    var mr = meshes[i].GetComponent<MeshRenderer>();
                    if (mr != null && font.material != null)
                    {
                        mr.sharedMaterial = font.material;
                    }
                }
            }
        }

        /// <summary>
        /// Optional WeChat Mini Game runtime fallback via WX.GetWXFont when bundled font is unavailable.
        /// Safe to call on all platforms (uses reflection under WEIXINMINIGAME so non-WX/stub builds never fail).
        /// </summary>
        public static void EnsureRuntimeChineseFont(Action<Font> onLoaded = null)
        {
            Font bundled = Resources.Load<Font>(ResourcePath);
            if (bundled != null)
            {
                _cachedFont = bundled;
                onLoaded?.Invoke(_cachedFont);
                return;
            }

#if WEIXINMINIGAME && !UNITY_EDITOR
            if (!_wxFallbackRequested)
            {
                _wxFallbackRequested = true;
                try
                {
                    Type wxType = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX, Assembly-CSharp");
                    if (wxType != null)
                    {
                        MethodInfo m = wxType.GetMethod("GetWXFont", BindingFlags.Public | BindingFlags.Static);
                        if (m != null)
                        {
                            Action<Font> cb = (f) =>
                            {
                                if (f != null)
                                {
                                    _cachedFont = f;
                                    onLoaded?.Invoke(f);
                                }
                            };
                            m.Invoke(null, new object[] { "", cb });
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ForgeFontProvider] WX.GetWXFont fallback skipped: " + ex.Message);
                }
            }
#endif
            onLoaded?.Invoke(GetFont());
        }
    }
}
