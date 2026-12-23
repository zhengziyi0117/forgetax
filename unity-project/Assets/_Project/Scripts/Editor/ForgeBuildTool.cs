using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ForgeTax.UI;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    /// <summary>
    /// One-click &amp; CI/CD Android APK / AAB build helper supporting dual material/quality profiles:
    /// - AppHigh: high-contrast metallic/normal PBR, soft shadows, 4x MSAA URP, 60fps.
    /// - WeChatLite: lightweight matte PBR matching WeChat Mini Game performance budget.
    /// </summary>
    public static class ForgeBuildTool
    {
        private const string MainScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";
        private const string AppIconPath = "Assets/_Project/Textures/UI/AppIcon_512.png";
        private const string HighUrpPath = "Assets/_Project/Resources/Settings/ForgeTax_URP_AppHigh.asset";
        private const string LiteUrpPath = "Assets/_Project/Settings/ForgeTax_URP_Asset.asset";
        private const string RendererDataPath = "Assets/_Project/Settings/ForgeTax_URP_Renderer.asset";
        private const string AndroidPackageId = "com.forgetax.blacksmith";

        [MenuItem("ForgeTax/Build/Sync Android & Build Settings")]
        public static void SyncAndroidBuildSettingsMenu()
        {
            ApplyCommonAndroidSettings(highProfile: true);
            AssetDatabase.SaveAssets();
            Debug.Log("[ForgeBuildTool] Synced Build Settings & Android PlayerSettings (AppHigh default).");
        }

        [MenuItem("ForgeTax/Build/Build Android APK (高精 App 版)")]
        public static void BuildAndroidApkHighMenu()
        {
            BuildAndroid(highProfile: true, buildAppBundle: false, "Builds/Android/ForgeTax_AppHigh.apk");
        }

        [MenuItem("ForgeTax/Build/Build Android APK (轻量小游戏材质版)")]
        public static void BuildAndroidApkLiteMenu()
        {
            BuildAndroid(highProfile: false, buildAppBundle: false, "Builds/Android/ForgeTax_WeChatLite.apk");
        }

        [MenuItem("ForgeTax/Build/Build Android AAB (高精 App 商店包)")]
        public static void BuildAndroidAabHighMenu()
        {
            BuildAndroid(highProfile: true, buildAppBundle: true, "Builds/Android/ForgeTax_AppHigh.aab");
        }

        /// <summary>
        /// Batchmode / GitHub Actions entrypoint.
        /// Supports args: -forgeProfile AppHigh|WeChatLite  -customBuildPath /path/to/out.apk
        /// </summary>
        public static void BuildAndroidApkCli()
        {
            string profileArg = GetArg("-forgeProfile", "AppHigh");
            bool highProfile = !string.Equals(profileArg, "WeChatLite", StringComparison.OrdinalIgnoreCase);
            bool aab = string.Equals(GetArg("-buildFormat", "apk"), "aab", StringComparison.OrdinalIgnoreCase);

            string defaultOut = aab
                ? (highProfile ? "Builds/Android/ForgeTax_AppHigh.aab" : "Builds/Android/ForgeTax_WeChatLite.aab")
                : (highProfile ? "Builds/Android/ForgeTax_AppHigh.apk" : "Builds/Android/ForgeTax_WeChatLite.apk");
            string outPath = GetArg("-customBuildPath", GetArg("-buildPath", defaultOut));
            string ext = aab ? ".aab" : ".apk";
            if (!outPath.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                outPath = outPath.EndsWith("/") || outPath.EndsWith("\\")
                    ? outPath + (highProfile ? "ForgeTax_AppHigh" : "ForgeTax_WeChatLite") + ext
                    : outPath + ext;
            }

            BuildResult result = BuildAndroid(highProfile, aab, outPath);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(result == BuildResult.Succeeded ? 0 : 1);
            }
        }

        public static BuildResult BuildAndroid(bool highProfile, bool buildAppBundle, string outputPath)
        {
            if (!File.Exists(MainScenePath))
            {
                Debug.LogError("[ForgeBuildTool] Missing main scene: " + MainScenePath);
                return BuildResult.Failed;
            }

            ApplyCommonAndroidSettings(highProfile);

            // Hard pre-build gate: ensure URP Default Renderer is valid (prevents instant post-splash crash)
            if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset activeUrp))
            {
                Debug.LogError("[ForgeBuildTool] Pre-build gate FAILED: active URP asset is null.");
                return BuildResult.Failed;
            }
            var activeUrpSo = new SerializedObject(activeUrp);
            SerializedProperty activeRendererList = activeUrpSo.FindProperty("m_RendererDataList");
            if (activeRendererList == null || activeRendererList.arraySize == 0
                || activeRendererList.GetArrayElementAtIndex(0).objectReferenceValue == null)
            {
                Debug.LogError("[ForgeBuildTool] Pre-build gate FAILED: active URP asset m_RendererDataList[0] is null.");
                return BuildResult.Failed;
            }

            EditorUserBuildSettings.buildAppBundle = buildAppBundle;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { highProfile ? "FORGETAX_APP_HIGH" : "FORGETAX_FORCE_WECHAT_LITE" }
            };

            Debug.Log($"[ForgeBuildTool] Starting Android build: profile={(highProfile ? "AppHigh" : "WeChatLite")}, aab={buildAppBundle}, out={outputPath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[ForgeBuildTool] Build SUCCEEDED: {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.00} MB, {summary.totalTime.TotalSeconds:0.0}s)");
            }
            else
            {
                Debug.LogError($"[ForgeBuildTool] Build FAILED: {summary.result}, errors={summary.totalErrors}");
            }
            return summary.result;
        }

        private static void ApplyCommonAndroidSettings(bool highProfile)
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainScenePath, true)
            };

            PlayerSettings.companyName = "ForgeTax";
            PlayerSettings.productName = "铁匠造剑铺";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidPackageId);
            PlayerSettings.bundleVersion = "0.28.0";
            PlayerSettings.Android.bundleVersionCode = 6;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetAdditionalIl2CppArgs("--linker-flags=\"-Wl,-z,max-page-size=16384\"");
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Low);

            EnsureUrpRendererAndPipelines(highProfile);

            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (icon != null)
            {
                int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android);
                if (sizes != null && sizes.Length > 0)
                {
                    Texture2D[] icons = new Texture2D[sizes.Length];
                    for (int i = 0; i < icons.Length; i++) icons[i] = icon;
                    PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, icons);
                }
            }

            AssetDatabase.SaveAssets();
        }

        private static void EnsureUrpRendererAndPipelines(bool highProfile)
        {
            const string urpPkgPath = "Packages/com.unity.render-pipelines.universal";

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererDataPath);
            if (rendererData == null)
            {
                string dir = Path.GetDirectoryName(RendererDataPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.name = "ForgeTax_URP_Renderer";
                ResourceReloader.TryReloadAllNullIn(rendererData, urpPkgPath);
                AssetDatabase.CreateAsset(rendererData, RendererDataPath);
                Debug.Log("[ForgeBuildTool] Created missing UniversalRendererData: " + RendererDataPath);
            }
            else
            {
                ResourceReloader.TryReloadAllNullIn(rendererData, urpPkgPath);
                EditorUtility.SetDirty(rendererData);
            }

            UniversalRenderPipelineAsset liteUrp = RepairUrpPipelineAsset(LiteUrpPath, rendererData, urpPkgPath);
            UniversalRenderPipelineAsset highUrp = RepairUrpPipelineAsset(HighUrpPath, rendererData, urpPkgPath);
            UniversalRenderPipelineAsset chosen = highProfile ? (highUrp ?? liteUrp) : (liteUrp ?? highUrp);

            if (chosen != null)
            {
                GraphicsSettings.defaultRenderPipeline = chosen;
                int prevLevel = QualitySettings.GetQualityLevel();
                int count = QualitySettings.names != null ? QualitySettings.names.Length : 0;
                for (int i = 0; i < count; i++)
                {
                    QualitySettings.SetQualityLevel(i, applyExpensiveChanges: false);
                    QualitySettings.renderPipeline = chosen;
                }
                if (count > 0 && prevLevel >= 0 && prevLevel < count)
                {
                    QualitySettings.SetQualityLevel(prevLevel, applyExpensiveChanges: false);
                }
                QualitySettings.renderPipeline = chosen;
            }
        }

        private static UniversalRenderPipelineAsset RepairUrpPipelineAsset(
            string assetPath,
            UniversalRendererData rendererData,
            string urpPkgPath)
        {
            UniversalRenderPipelineAsset urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null)
            {
                Debug.LogWarning("[ForgeBuildTool] URP asset not found at: " + assetPath);
                return null;
            }

            var so = new SerializedObject(urp);
            SerializedProperty listProp = so.FindProperty("m_RendererDataList");
            if (listProp != null)
            {
                if (listProp.arraySize == 0) listProp.arraySize = 1;
                SerializedProperty elem0 = listProp.GetArrayElementAtIndex(0);
                if (elem0 != null && elem0.objectReferenceValue == null)
                {
                    elem0.objectReferenceValue = rendererData;
                }
            }
            SerializedProperty defIdx = so.FindProperty("m_DefaultRendererIndex");
            if (defIdx != null) defIdx.intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();

            ResourceReloader.TryReloadAllNullIn(urp, urpPkgPath);
            EditorUtility.SetDirty(urp);
            return urp;
        }

        private static string GetArg(string flag, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return fallback;
        }
    }

    /// <summary>
    /// Strips WeChat Mini Game runtime-only components (e.g. WXTouchInputOverride) and any
    /// broken/missing-script behaviours from exported scenes on non-WebGL player builds.
    /// Does NOT modify WorkshopMain.unity on disk and does NOT affect WebGL/WeChat builds.
    /// </summary>
    public sealed class AndroidSceneStripper : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform == BuildTarget.WebGL)
            {
                return;
            }

            int removedWx = 0;
            int removedMissing = 0;
            int reboundFeedback = 0;
            bool hasGameController = false;
            bool hasHud = false;
            bool hasCameraRig = false;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    GameObject go = all[i].gameObject;
                    removedMissing += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);

                    Component[] comps = go.GetComponents<Component>();
                    for (int c = comps.Length - 1; c >= 0; c--)
                    {
                        Component comp = comps[c];
                        if (comp == null) continue;
                        if (comp is ForgeGameController) { hasGameController = true; continue; }
                        if (comp is MinimalHudController) { hasHud = true; continue; }
                        if (comp is WorkshopCameraRig) { hasCameraRig = true; continue; }
                        if (comp is ButtonPressFeedback oldFeedback)
                        {
                            float scale = oldFeedback.pressedScale > 0f ? oldFeedback.pressedScale : 0.94f;
                            bool wasEnabled = oldFeedback.enabled;
                            UnityEngine.Object.DestroyImmediate(oldFeedback);
                            ButtonPressFeedback fresh = go.AddComponent<ButtonPressFeedback>();
                            fresh.pressedScale = scale;
                            fresh.enabled = wasEnabled;
                            reboundFeedback++;
                            continue;
                        }
                        Type t = comp.GetType();
                        string ns = t.Namespace ?? string.Empty;
                        if (t.Name == "WXTouchInputOverride" || ns.StartsWith("WeChatWASM", StringComparison.Ordinal))
                        {
                            UnityEngine.Object.DestroyImmediate(comp);
                            removedWx++;
                        }
                    }
                }
            }

            if (scene.path == "Assets/_Project/Scenes/WorkshopMain.unity" || scene.name == "WorkshopMain")
            {
                if (!hasGameController || !hasHud || !hasCameraRig)
                {
                    throw new BuildFailedException(
                        $"[AndroidSceneStripper] Pre-build gate FAILED: missing core script(s) in {scene.path} " +
                        $"(ForgeGameController={hasGameController}, MinimalHudController={hasHud}, WorkshopCameraRig={hasCameraRig})");
                }
            }

            Debug.Log($"[AndroidSceneStripper] Processed '{scene.name}' for {report.summary.platform}: removedWx={removedWx}, removedMissing={removedMissing}, reboundFeedback={reboundFeedback}");
        }
    }
}
