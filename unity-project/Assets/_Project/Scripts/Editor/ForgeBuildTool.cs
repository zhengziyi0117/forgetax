using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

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
                options = BuildOptions.None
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
            PlayerSettings.bundleVersion = "0.27.1";
            PlayerSettings.Android.bundleVersionCode = 2;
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
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });
            PlayerSettings.SetAdditionalIl2CppArgs("--linker-flags=\"-Wl,-z,max-page-size=16384\"");
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Low);

            string defines = highProfile ? "FORGETAX_APP_HIGH" : "FORGETAX_FORCE_WECHAT_LITE";
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android, defines);

            RenderPipelineAsset urp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(highProfile ? HighUrpPath : LiteUrpPath);
            if (urp != null)
            {
                GraphicsSettings.defaultRenderPipeline = urp;
                QualitySettings.renderPipeline = urp;
            }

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
}
