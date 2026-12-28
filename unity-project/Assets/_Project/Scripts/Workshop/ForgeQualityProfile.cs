using System;
using ForgeTax.Platform;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ForgeTax.Workshop
{
    // Values 0 and 1 are already persisted in V1 saves.
    public enum ForgeVisualProfile { WeChatLite = 0, AppHigh = 1, AppBalanced = 2 }
    public enum ForgeMaterialStyle { Auto, Matte, Forged }

    public static class ForgeQualityProfile
    {
        public const string PrefsKey = "ForgeTax_VisualProfile_V1";
        private const string MaterialKey = "ForgeTax_MaterialStyle_V1";
        private static UniversalRenderPipelineAsset _balanced;
        private static AssetSwapAnchor _anvil;
        private static AssetSwapAnchor _hammer;

        internal static WorkshopVisualAssets AppVisuals { get; private set; }
        public static ForgeVisualProfile Current { get; private set; }
        public static ForgeMaterialStyle MaterialStyle { get; private set; }
        public static bool IsHighQuality => Current == ForgeVisualProfile.AppHigh;
        public static bool UseDetailedModels => Current != ForgeVisualProfile.WeChatLite;
        public static event Action<ForgeVisualProfile> OnProfileChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            AppVisuals = null;
            Current = ForgeVisualProfile.WeChatLite;
            MaterialStyle = ForgeMaterialStyle.Auto;
            _balanced = null;
            _anvil = _hammer = null;
            OnProfileChanged = null;
        }

        public static ForgeVisualProfile GetPlatformDefaultProfile()
        {
#if FORGETAX_FORCE_WECHAT_LITE
            return ForgeVisualProfile.WeChatLite;
#else
            return PlatformFeatureFlags.SupportsHighFidelityProfile ? ForgeVisualProfile.AppHigh : ForgeVisualProfile.WeChatLite;
#endif
        }

        public static void Initialize(WorkshopVisualAssets appVisuals)
        {
            var profile = GetPlatformDefaultProfile();
            if (PlatformFeatureFlags.SupportsHighFidelityProfile)
            {
#if UNITY_EDITOR
                appVisuals = WorkshopVisualAssets.LoadForApp();
#endif
                AppVisuals = appVisuals;
                MatSpec.RegisterNormals(appVisuals?.normals);
                _anvil = GameObject.Find("Anvil")?.GetComponent<AssetSwapAnchor>();
                _hammer = GameObject.Find("Hammer")?.GetComponent<AssetSwapAnchor>();
                profile = (ForgeVisualProfile)SaveService.GetInt(PrefsKey, (int)profile);
                var style = (ForgeMaterialStyle)SaveService.GetInt(MaterialKey);
                MaterialStyle = IsValidStyle(style) ? style : ForgeMaterialStyle.Auto;
            }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
#if WEIXINMINIGAME && !UNITY_EDITOR
            try { WeChatWASM.WX.SetPreferredFramesPerSecond(60); } catch { /* SDK unavailable */ }
#endif
            // The enclosed ceiling would put the whole workshop in shadow.
            foreach (var light in UnityEngine.Object.FindObjectsOfType<Light>(true))
                if (light.type == LightType.Directional) light.shadows = LightShadows.None;
            ApplyProfile(profile);
        }

        public static void ApplyProfile(ForgeVisualProfile profile, bool savePref = false)
        {
            if (!PlatformFeatureFlags.SupportsHighFidelityProfile)
                profile = ForgeVisualProfile.WeChatLite;
            else if (profile != ForgeVisualProfile.WeChatLite && profile != ForgeVisualProfile.AppBalanced
                     && profile != ForgeVisualProfile.AppHigh)
                profile = GetPlatformDefaultProfile();

            // GraphicsSettings always points to the lightweight asset, even in an AppHigh APK.
            var lite = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            var pipeline = lite;
            if (profile == ForgeVisualProfile.AppBalanced && lite != null)
            {
                if (_balanced == null)
                {
                    _balanced = UnityEngine.Object.Instantiate(lite);
                    _balanced.renderScale = 1f;
                    _balanced.msaaSampleCount = 2;
                    _balanced.maxAdditionalLightsCount = 4;
                }
                pipeline = _balanced;
            }
            else if (profile == ForgeVisualProfile.AppHigh)
                pipeline = AppVisuals?.highPipeline;

            if (pipeline == null)
            {
                Debug.LogWarning("[ForgeTax] Missing render pipeline. Using lightweight graphics.");
                profile = ForgeVisualProfile.WeChatLite;
                pipeline = lite;
            }
            Current = profile;
            if (savePref && PlatformFeatureFlags.SupportsHighFidelityProfile)
                SaveService.SetInt(PrefsKey, (int)profile);

            if (QualitySettings.renderPipeline != pipeline) QualitySettings.renderPipeline = pipeline;
            QualitySettings.anisotropicFiltering = IsHighQuality ? AnisotropicFiltering.ForceEnable :
                UseDetailedModels ? AnisotropicFiltering.Enable : AnisotropicFiltering.Disable;
            QualitySettings.lodBias = IsHighQuality ? 1.5f : 1f;
            QualitySettings.pixelLightCount = pipeline != null ? pipeline.maxAdditionalLightsCount : 2;
            QualitySettings.softParticles = IsHighQuality;
            QualitySettings.antiAliasing = UseDetailedModels ? pipeline.msaaSampleCount : 0;

            RefreshMaterials();
            if (_anvil != null) _anvil.SetDetailModel(UseDetailedModels ? AppVisuals?.anvil : null);
            if (_hammer != null) _hammer.SetDetailModel(UseDetailedModels ? AppVisuals?.hammer : null);
            OnProfileChanged?.Invoke(profile);
        }

        private static bool IsValidStyle(ForgeMaterialStyle style) =>
            style == ForgeMaterialStyle.Auto || style == ForgeMaterialStyle.Matte || style == ForgeMaterialStyle.Forged;

        public static void SetMaterialStyle(ForgeMaterialStyle style)
        {
            if (!PlatformFeatureFlags.SupportsHighFidelityProfile || !IsValidStyle(style) || style == MaterialStyle) return;
            MaterialStyle = style;
            SaveService.SetInt(MaterialKey, (int)style);
            RefreshMaterials();
        }

        private static void RefreshMaterials()
        {
            bool forged = PlatformFeatureFlags.SupportsHighFidelityProfile &&
                (MaterialStyle == ForgeMaterialStyle.Forged || (MaterialStyle == ForgeMaterialStyle.Auto && UseDetailedModels));
            Shader.SetGlobalFloat("_ForgeSimpleSurface", !UseDetailedModels && !forged ? 1f : 0f);
            Shader.SetGlobalFloat("_ForgeFinish", forged ? 1f : -1f);
        }
    }
}
