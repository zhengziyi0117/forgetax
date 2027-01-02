using System;
using UnityEngine;
using UnityEngine.Rendering;
using ForgeTax.Platform;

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
            if (!PlatformFeatureFlags.SupportsHighFidelityProfile)
                return ForgeVisualProfile.WeChatLite;
#if FORGETAX_FORCE_WECHAT_LITE
            return ForgeVisualProfile.WeChatLite;
#elif FORGETAX_APP_HIGH
            return ForgeVisualProfile.AppHigh;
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
            _highPipeline = PlatformFeatureFlags.SupportsHighFidelityProfile
                ? Resources.Load<RenderPipelineAsset>("Settings/ForgeTax_URP_AppHigh")
                : null;

            ForgeVisualProfile target = GetPlatformDefaultProfile();
            if (PlatformFeatureFlags.SupportsHighFidelityProfile)
            {
                int saved = SaveService.GetInt(PrefsKey, (int)target);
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
            if (!PlatformFeatureFlags.SupportsHighFidelityProfile)
            {
                // Hard lock WeChat MiniGame to WeChatLite LDR so WebGL2 never hits HDR FBO failures.
                profile = ForgeVisualProfile.WeChatLite;
            }

            if (!_initialized)
            {
                _initialized = true;
                _litePipeline = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
                _highPipeline = PlatformFeatureFlags.SupportsHighFidelityProfile
                    ? Resources.Load<RenderPipelineAsset>("Settings/ForgeTax_URP_AppHigh")
                    : null;
            }

            _current = profile;
            bool isHigh = profile == ForgeVisualProfile.AppHigh && PlatformFeatureFlags.SupportsHighFidelityProfile;

            if (savePref && PlatformFeatureFlags.SupportsHighFidelityProfile)
            {
                try
                {
                    SaveService.SetInt(PrefsKey, (int)profile);
                }
                catch { /* Ignore storage error */ }
            }

            RenderPipelineAsset targetPipeline = isHigh
                ? (_highPipeline != null ? _highPipeline : _litePipeline)
                : (_litePipeline != null ? _litePipeline : _highPipeline);
            if (targetPipeline != null && QualitySettings.renderPipeline != targetPipeline)
            {
                QualitySettings.renderPipeline = targetPipeline;
            }

            if (isHigh)
            {
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.lodBias = 1.5f;
                QualitySettings.pixelLightCount = 6;
                QualitySettings.softParticles = false;
                QualitySettings.antiAliasing = 2;
            }
            else
            {
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                QualitySettings.lodBias = 1.0f;
                QualitySettings.pixelLightCount = 4;
                QualitySettings.softParticles = false;
                QualitySettings.antiAliasing = 0;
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
                if (l == null) continue;
                // WorkshopLit shader has no shadow caster/receiver pass; keep all lights shadowless to avoid wasted URP shadow setup.
                if (l.shadows != LightShadows.None)
                {
                    l.shadows = LightShadows.None;
                    l.shadowStrength = 0f;
                }
            }

            SwordModelLibrary.ApplyVisualProfile(isHigh);
            RelicModelLibrary.ApplyVisualProfile(isHigh);
            FirstPersonHammerRig.ApplyVisualProfile(isHigh);
            if (PlatformFeatureFlags.SupportsCoopMultiplayer)
            {
                ForgeTax.Multiplayer.BlacksmithModelLibrary.ApplyVisualProfile(isHigh);
            }

            OnProfileChanged?.Invoke(_current);
        }
    }
}
