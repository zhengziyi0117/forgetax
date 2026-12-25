using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ForgeTax.Workshop
{
    public enum ForgeVisualProfile
    {
        WeChatLite = 0,
        AppHigh = 1
    }

    /// <summary>
    /// Dual material &amp; rendering profile manager:
    /// - WeChatLite: matte low-bandwidth PBR, zero real-time shadows, 60fps cap, minimal VRAM.
    /// - AppHigh: high-contrast metallic/smoothness/normal PBR, soft real-time shadows, 4x MSAA URP, 60fps cap.
    /// Toggleable live from the pause menu or forced at build time via FORGETAX_FORCE_WECHAT_LITE / FORGETAX_APP_HIGH.
    /// </summary>
    public static class ForgeQualityProfile
    {
        public const string PrefsKey = "ForgeTax_VisualProfile_V1";

        private static bool _initialized;
        private static RenderPipelineAsset _litePipeline;
        private static RenderPipelineAsset _highPipeline;
        private static ForgeVisualProfile _current = ForgeVisualProfile.AppHigh;

        public static ForgeVisualProfile Current => _current;
        public static bool IsHighQuality => _current == ForgeVisualProfile.AppHigh;
        public static event Action<ForgeVisualProfile> OnProfileChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            _litePipeline = null;
            _highPipeline = null;
            OnProfileChanged = null;
        }

        public static ForgeVisualProfile GetPlatformDefaultProfile()
        {
#if FORGETAX_FORCE_WECHAT_LITE
            return ForgeVisualProfile.WeChatLite;
#elif FORGETAX_APP_HIGH
            return ForgeVisualProfile.AppHigh;
#elif (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            return ForgeVisualProfile.WeChatLite;
#else
            return ForgeVisualProfile.AppHigh;
#endif
        }

        public static void Initialize()
        {
            if (_initialized)
            {
                ApplyProfile(_current, savePref: false);
                return;
            }
            _initialized = true;

            _litePipeline = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
            _highPipeline = Resources.Load<RenderPipelineAsset>("Settings/ForgeTax_URP_AppHigh");

            ForgeVisualProfile target = GetPlatformDefaultProfile();
            if (PlayerPrefs.HasKey(PrefsKey))
            {
                int saved = PlayerPrefs.GetInt(PrefsKey, (int)target);
                if (saved == (int)ForgeVisualProfile.WeChatLite || saved == (int)ForgeVisualProfile.AppHigh)
                {
                    target = (ForgeVisualProfile)saved;
                }
            }

            ApplyProfile(target, savePref: false);
        }

        public static ForgeVisualProfile ToggleProfile()
        {
            ForgeVisualProfile next = _current == ForgeVisualProfile.AppHigh
                ? ForgeVisualProfile.WeChatLite
                : ForgeVisualProfile.AppHigh;
            ApplyProfile(next, savePref: true);
            return next;
        }

        public static void ApplyProfile(ForgeVisualProfile profile, bool savePref = false)
        {
            if (!_initialized)
            {
                _initialized = true;
                _litePipeline = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
                _highPipeline = Resources.Load<RenderPipelineAsset>("Settings/ForgeTax_URP_AppHigh");
            }

            _current = profile;
            bool isHigh = profile == ForgeVisualProfile.AppHigh;

            if (savePref)
            {
                try
                {
                    PlayerPrefs.SetInt(PrefsKey, (int)profile);
                    PlayerPrefs.Save();
                }
                catch { /* Ignore PlayerPrefs error */ }
            }

            RenderPipelineAsset targetPipeline = isHigh
                ? (_highPipeline != null ? _highPipeline : _litePipeline)
                : (_litePipeline != null ? _litePipeline : _highPipeline);
            if (targetPipeline != null && QualitySettings.renderPipeline != targetPipeline)
            {
                QualitySettings.renderPipeline = targetPipeline;
            }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
#if WEIXINMINIGAME && !UNITY_EDITOR
            try { WeChatWASM.WX.SetPreferredFramesPerSecond(60); } catch { /* ignore */ }
#endif

            Light[] lights = UnityEngine.Object.FindObjectsOfType<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || l.type != LightType.Directional) continue;
                // Keep directional fill shadowless so the enclosed workshop ceiling never casts the whole room into shadow.
                l.shadows = LightShadows.None;
                l.shadowStrength = 0f;
            }

            SwordModelLibrary.ApplyVisualProfile(isHigh);
            RelicModelLibrary.ApplyVisualProfile(isHigh);
            FirstPersonHammerRig.ApplyVisualProfile(isHigh);

            OnProfileChanged?.Invoke(_current);
        }
    }
}
