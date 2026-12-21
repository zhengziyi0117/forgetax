#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.VFX
{
    /// <summary>Editor menu: ForgeTax/VFX/Run Sanity Checks</summary>
    public static class ForgeVfxSanityChecks
    {
        [MenuItem("ForgeTax/VFX/Run Sanity Checks")]
        public static void Run()
        {
            int failed = 0;
            void Check(bool ok, string name)
            {
                if (ok) Debug.Log("[VFX OK] " + name);
                else { Debug.LogError("[VFX FAIL] " + name); failed++; }
            }

            Check(Shader.Find("ForgeTax/VfxParticle") != null, "Shader ForgeTax/VfxParticle");
            Check(Shader.Find("ForgeTax/CoalGlow") != null, "Shader ForgeTax/CoalGlow");

            ForgeVfxAssets.Init();
            Check(ForgeVfxAssets.SoftGlow != null, "SoftGlow texture");
            Check(ForgeVfxAssets.SparkStreak != null, "SparkStreak texture");
            Check(ForgeVfxAssets.EmberSmoke != null, "EmberSmoke texture");
            Check(ForgeVfxAssets.AdditiveParticle != null, "Additive particle material");

            foreach (StrikeOutcome o in Enum.GetValues(typeof(StrikeOutcome)))
            {
                var spec = ForgeVfxOutcomeSpec.For(o);
                Check(spec.SparkCount > 0, "Outcome " + o + " spark count");
                Check(spec.ShakeMagnitude >= 0f, "Outcome " + o + " shake");
            }

            var destroy = ForgeVfxOutcomeSpec.For(StrikeOutcome.Destroy);
            var success = ForgeVfxOutcomeSpec.For(StrikeOutcome.Success);
            var great = ForgeVfxOutcomeSpec.For(StrikeOutcome.GreatSuccess);
            Check(destroy.SparkMid.r > 0.8f && destroy.SparkMid.g < 0.4f, "Destroy is crimson");
            Check(success.SparkMid.b > 0.7f, "Success is cyan-leaning");
            Check(great.SparkMid.b > 0.7f && great.SparkMid.r > 0.5f, "GreatSuccess is purple-leaning");
            Check(great.SparkCount > success.SparkCount, "GreatSuccess denser than Success");

            var scaled = success.ScaledByEnhance(20);
            Check(scaled.SparkCount >= success.SparkCount, "Enhance scales sparks up");

            string[] required = {
                "Assets/_Project/Scripts/VFX/ForgeVfxManager.cs",
                "Assets/_Project/Scripts/VFX/FurnaceVfxController.cs",
                "Assets/_Project/Scripts/VFX/SwordHeatVfx.cs",
                "Assets/_Project/Scripts/VFX/RelicAuraVfx.cs",
                "Assets/_Project/Scripts/VFX/TributeVfxController.cs",
                "Assets/_Project/Shaders/VfxParticle.shader",
                "Assets/_Project/Shaders/CoalGlow.shader",
                "Assets/_Project/Textures/VFX/soft_glow.png",
                "Assets/_Project/Textures/VFX/spark_streak.png",
                "Assets/_Project/Textures/VFX/ember_smoke.png"
            };
            foreach (var path in required)
                Check(System.IO.File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null, "Asset " + path);

            if (failed == 0) EditorUtility.DisplayDialog("Forge VFX", "All sanity checks passed.", "OK");
            else EditorUtility.DisplayDialog("Forge VFX", failed + " checks failed — see Console.", "OK");
        }
    }
}
#endif
