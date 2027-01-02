using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using WeChatWASM;
using ForgeTax.Core;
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

        /// <summary>
        /// Batchmode WeChat MiniGame export wrapper around WXConvertCore.DoExport(true).
        /// Supports args: -wechatOut <dir> (default project-relative Builds/WeChatMiniGame), -devBuild (optional).
        /// Never uploads or submits to WeChat.
        /// </summary>
        public static void ExportWeChatMiniGameCli()
        {
            string projRoot = Directory.GetParent(Application.dataPath).FullName;
            string outArg = GetArg("-wechatOut", Path.Combine(projRoot, "Builds", "WeChatMiniGame"));
            string absOut = Path.IsPathRooted(outArg) ? Path.GetFullPath(outArg) : Path.GetFullPath(Path.Combine(projRoot, outArg));
            Directory.CreateDirectory(absOut);

            string relOut = MakeRelativePath(projRoot, absOut);
            bool devBuild = HasFlag("-devBuild");

            var cfg = WXConvertCore.config;
            if (cfg == null)
            {
                Debug.LogError("[ForgeBuildTool] WXConvertCore.config is null.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            string prevDst = cfg.ProjectConf.DST;
            string prevRelDst = cfg.ProjectConf.relativeDST;
            bool prevDev = cfg.CompileOptions.DevelopBuild;
            bool prevWebgl2 = cfg.CompileOptions.Webgl2;
            bool prevCompressDataPackage = cfg.ProjectConf.compressDataPackage;

            WXConvertCore.WXExportError err;
            try
            {
                if (string.IsNullOrEmpty(cfg.ProjectConf.Appid))
                    cfg.ProjectConf.Appid = ForgeData.WeChatAppId;
                if (string.IsNullOrEmpty(cfg.ProjectConf.projectName))
                    cfg.ProjectConf.projectName = ForgeData.GameTitle;
                cfg.ProjectConf.DST = absOut;
                cfg.ProjectConf.relativeDST = relOut;
                cfg.CompileOptions.DevelopBuild = devBuild;
                cfg.CompileOptions.Webgl2 = true;
                cfg.ProjectConf.compressDataPackage = true;
                Debug.Log($"[ForgeBuildTool] compressDataPackage={(cfg.ProjectConf.compressDataPackage ? 1 : 0)}");

                Debug.Log($"[ForgeBuildTool] Starting WXConvertCore.DoExport(buildWebGL=true) -> DST='{absOut}', relativeDST='{relOut}', DevelopBuild={devBuild}");
                err = WXConvertCore.DoExport(true);
                Debug.Log($"[ForgeBuildTool] WXConvertCore.DoExport finished: {err} -> '{absOut}'");
            }
            finally
            {
                cfg.ProjectConf.DST = prevDst;
                cfg.ProjectConf.relativeDST = prevRelDst;
                cfg.CompileOptions.DevelopBuild = prevDev;
                cfg.CompileOptions.Webgl2 = prevWebgl2;
                cfg.ProjectConf.compressDataPackage = prevCompressDataPackage;
                // The WeChat SDK saves the config during export; persist the restored values too.
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssetIfDirty(cfg);
            }

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(err == WXConvertCore.WXExportError.SUCCEED ? 0 : 1);
            }
        }

        private static bool HasFlag(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string MakeRelativePath(string fromDir, string toPath)
        {
            string fromNorm = Path.GetFullPath(fromDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string toNorm = Path.GetFullPath(toPath);
            Uri fromUri = new Uri(fromNorm);
            Uri toUri = new Uri(toNorm);
            return Uri.UnescapeDataString(fromUri.MakeRelativeUri(toUri).ToString());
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
            PlayerSettings.bundleVersion = "0.40.0";
            PlayerSettings.Android.bundleVersionCode = 20;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.Android, Il2CppCompilerConfiguration.Master);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.gcIncremental = true;
            PlayerSettings.bakeCollisionMeshes = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetAdditionalIl2CppArgs("--linker-flags=\"-Wl,-z,max-page-size=16384\"");
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Low);

            ApplyAndroidKeystoreIfConfigured();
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

        [Serializable]
        private sealed class CiSigningConfig
        {
            public string keystorePath;
            public string keystorePass;
            public string keyaliasName;
            public string keyaliasPass;
        }

        private static void ApplyAndroidKeystoreIfConfigured()
        {
            string ksPath = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH");
            string ksPass = Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
            string aliasName = Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS");
            string aliasPass = Environment.GetEnvironmentVariable("ANDROID_KEY_PASS");

            // In GitHub Actions (game-ci/unity-builder Docker container), read ephemeral .ci-signing/signing.json
            // located in repo root (one level above unity-project).
            if (string.IsNullOrEmpty(ksPath) || !File.Exists(ksPath))
            {
                string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                string cfgPath = Path.Combine(repoRoot, ".ci-signing", "signing.json");
                if (File.Exists(cfgPath))
                {
                    try
                    {
                        var cfg = JsonUtility.FromJson<CiSigningConfig>(File.ReadAllText(cfgPath));
                        if (cfg != null && !string.IsNullOrEmpty(cfg.keystorePath))
                        {
                            ksPath = Path.IsPathRooted(cfg.keystorePath)
                                ? cfg.keystorePath
                                : Path.GetFullPath(Path.Combine(repoRoot, cfg.keystorePath));
                            ksPass = cfg.keystorePass;
                            aliasName = cfg.keyaliasName;
                            aliasPass = cfg.keyaliasPass;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError("[ForgeBuildTool] Failed to read .ci-signing/signing.json: " + ex.Message);
                    }
                }
            }

            if (!string.IsNullOrEmpty(ksPath) && File.Exists(ksPath)
                && !string.IsNullOrEmpty(ksPass) && !string.IsNullOrEmpty(aliasName))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ksPath;
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = aliasName;
                PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? ksPass : aliasPass;
                Debug.Log($"[ForgeBuildTool] Using fixed release Android keystore (alias={aliasName})");
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.LogWarning("[ForgeBuildTool] No custom Android keystore configured; using Unity debug keystore.");
            }
        }

        public static void SyncUrpAssetsForRepoCli()
        {
            EnsureUrpRendererAndPipelines(highProfile: false);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var lite = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(LiteUrpPath);
            var high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighUrpPath);
            string liteRenderer = DescribePrimaryRenderer(lite);
            string highRenderer = DescribePrimaryRenderer(high);
            Debug.Log($"[ForgeBuildTool] URP sync verified: liteRenderer={liteRenderer}, highRenderer={highRenderer}");
        }

        private static string DescribePrimaryRenderer(UniversalRenderPipelineAsset urp)
        {
            if (urp == null) return "MISSING_ASSET";
            var so = new SerializedObject(urp);
            var listProp = so.FindProperty("m_RendererDataList");
            if (listProp == null || listProp.arraySize == 0) return "EMPTY_LIST";
            var elem = listProp.GetArrayElementAtIndex(0);
            return elem != null && elem.objectReferenceValue != null ? elem.objectReferenceValue.name : "NULL";
        }

        internal static void EnsureUrpRendererAndPipelines(bool highProfile)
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
    /// Ensures URP pipeline assets always have a valid UniversalRendererData before ANY player build
    /// (including WebGL/WeChat MiniGame exports triggered via WXConvertCore), and keeps WebGL on WeChatLite.
    /// </summary>
    public sealed class ForgeUrpBuildPreprocess : IPreprocessBuildWithReport
    {
        public int callbackOrder => -10;

        public void OnPreprocessBuild(BuildReport report)
        {
            bool highProfile = report == null || report.summary.platform != BuildTarget.WebGL;
            ForgeBuildTool.EnsureUrpRendererAndPipelines(highProfile);
            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>
    /// WeChat MiniGame (WebGL) never enables Co-op or AppHigh. Temporarily park those Resources
    /// assets outside Resources/ during the WebGL build so they are not forced into __APP__/__FULL__,
    /// then restore them afterward (and on Editor load if a previous build crashed mid-flight).
    /// GUIDs are preserved via AssetDatabase.MoveAsset. Android / Desktop builds are untouched.
    /// </summary>
    public sealed class WeChatCoopResourceStripper : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => -5;

        private const string CharactersSrc = "Assets/_Project/Resources/Models/Characters";
        private const string CharactersDst = "Assets/_Project/CoopOnly/Models/Characters";
        private const string AppHighSrc = "Assets/_Project/Resources/Settings/ForgeTax_URP_AppHigh.asset";
        private const string AppHighDst = "Assets/_Project/CoopOnly/Settings/ForgeTax_URP_AppHigh.asset";

        private static bool _webGlStripActive;

        [InitializeOnLoadMethod]
        private static void RestoreOnEditorLoad()
        {
            // Safety net: if a previous WebGL build aborted after moving assets, put them back.
            if (AssetDatabase.IsValidFolder(CharactersDst) && !AssetDatabase.IsValidFolder(CharactersSrc))
            {
                EnsureFolder("Assets/_Project/Resources/Models");
                string err = AssetDatabase.MoveAsset(CharactersDst, CharactersSrc);
                if (!string.IsNullOrEmpty(err))
                    Debug.LogWarning("[WeChatCoopResourceStripper] Editor restore Characters failed: " + err);
            }
            if (File.Exists(AppHighDst) && !File.Exists(AppHighSrc))
            {
                EnsureFolder("Assets/_Project/Resources/Settings");
                string err = AssetDatabase.MoveAsset(AppHighDst, AppHighSrc);
                if (!string.IsNullOrEmpty(err))
                    Debug.LogWarning("[WeChatCoopResourceStripper] Editor restore AppHigh URP failed: " + err);
            }
            CleanupEmptyCoopOnlyTree();
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            _webGlStripActive = false;
            if (report == null || report.summary.platform != BuildTarget.WebGL) return;

            int moved = 0;
            if (AssetDatabase.IsValidFolder(CharactersSrc))
            {
                EnsureFolder("Assets/_Project/CoopOnly/Models");
                if (AssetDatabase.IsValidFolder(CharactersDst))
                    AssetDatabase.DeleteAsset(CharactersDst);
                string err = AssetDatabase.MoveAsset(CharactersSrc, CharactersDst);
                if (string.IsNullOrEmpty(err)) moved++;
                else Debug.LogWarning("[WeChatCoopResourceStripper] Move Characters failed: " + err);
            }

            if (File.Exists(AppHighSrc))
            {
                EnsureFolder("Assets/_Project/CoopOnly/Settings");
                if (File.Exists(AppHighDst))
                    AssetDatabase.DeleteAsset(AppHighDst);
                string err = AssetDatabase.MoveAsset(AppHighSrc, AppHighDst);
                if (string.IsNullOrEmpty(err)) moved++;
                else Debug.LogWarning("[WeChatCoopResourceStripper] Move AppHigh URP failed: " + err);
            }

            if (moved > 0)
            {
                _webGlStripActive = true;
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[WeChatCoopResourceStripper] Parked {moved} Co-op/AppHigh Resource group(s) outside Resources for WebGL/WeChat package.");
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (!_webGlStripActive && report != null && report.summary.platform != BuildTarget.WebGL)
            {
                return;
            }
            RestoreParkedAssets();
            _webGlStripActive = false;
        }

        private static void RestoreParkedAssets()
        {
            int restored = 0;
            if (AssetDatabase.IsValidFolder(CharactersDst) && !AssetDatabase.IsValidFolder(CharactersSrc))
            {
                EnsureFolder("Assets/_Project/Resources/Models");
                string err = AssetDatabase.MoveAsset(CharactersDst, CharactersSrc);
                if (string.IsNullOrEmpty(err)) restored++;
                else Debug.LogWarning("[WeChatCoopResourceStripper] Restore Characters failed: " + err);
            }
            if (File.Exists(AppHighDst) && !File.Exists(AppHighSrc))
            {
                EnsureFolder("Assets/_Project/Resources/Settings");
                string err = AssetDatabase.MoveAsset(AppHighDst, AppHighSrc);
                if (string.IsNullOrEmpty(err)) restored++;
                else Debug.LogWarning("[WeChatCoopResourceStripper] Restore AppHigh URP failed: " + err);
            }
            CleanupEmptyCoopOnlyTree();
            if (restored > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[WeChatCoopResourceStripper] Restored {restored} parked Resource group(s) after WebGL build.");
            }
        }

        /// <summary>
        /// After parking/restore, delete leftover empty CoopOnly folders so they are not left
        /// as untracked empty trees in the working copy.
        /// </summary>
        private static void CleanupEmptyCoopOnlyTree()
        {
            DeleteFolderIfEmpty(CharactersDst);
            DeleteFolderIfEmpty("Assets/_Project/CoopOnly/Models");
            DeleteFolderIfEmpty("Assets/_Project/CoopOnly/Settings");
            DeleteFolderIfEmpty("Assets/_Project/CoopOnly");
        }

        private static void DeleteFolderIfEmpty(string assetPath)
        {
            if (!AssetDatabase.IsValidFolder(assetPath)) return;
            if (AssetDatabase.GetSubFolders(assetPath).Length > 0) return;
            string[] remaining = AssetDatabase.FindAssets(string.Empty, new[] { assetPath });
            if (remaining != null && remaining.Length > 0) return;
            AssetDatabase.DeleteAsset(assetPath);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(cur, parts[i]);
                }
                cur = next;
            }
        }
    }

    /// <summary>
    /// Enables WXTouchInputOverride on EventSystem during WebGL / WeChat Mini Game player builds
    /// so the serialized scene inside exported artifacts has WXTouchInputOverride enabled=true.
    /// Does NOT run in Editor Play Mode (report == null) or on non-WebGL builds, keeping the
    /// source WorkshopMain.unity disabled to avoid WXSDKManagerHandler scene-teardown leaks.
    /// </summary>
    public sealed class WeChatTouchSceneProcessor : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL)
            {
                return;
            }

            bool isMainScene = scene.path == "Assets/_Project/Scenes/WorkshopMain.unity"
                               || string.Equals(scene.name, "WorkshopMain", StringComparison.Ordinal);
            int enabledCount = EnableWxTouchInputOverrideInScene(scene, requireOnEventSystem: isMainScene);
            Debug.Log($"[WeChatTouchSceneProcessor] Processed '{scene.name}' for {report.summary.platform}: enabledWxTouch={enabledCount}");
        }

        /// <summary>
        /// Enables all WXTouchInputOverride components in the given scene.
        /// When requireOnEventSystem is true, enforces that EventSystem carries an enabled WXTouchInputOverride.
        /// </summary>
        public static int EnableWxTouchInputOverrideInScene(Scene scene, bool requireOnEventSystem = false)
        {
            int enabledCount = 0;
            bool eventSystemHasEnabledWxTouch = false;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                WXTouchInputOverride[] overrides = roots[r].GetComponentsInChildren<WXTouchInputOverride>(true);
                for (int i = 0; i < overrides.Length; i++)
                {
                    WXTouchInputOverride wxTouch = overrides[i];
                    if (wxTouch == null) continue;
                    wxTouch.enabled = true;
                    enabledCount++;
                    if (wxTouch.GetComponent<EventSystem>() != null && wxTouch.enabled)
                    {
                        eventSystemHasEnabledWxTouch = true;
                    }
                    Debug.Log($"[WeChatTouchSceneProcessor] Enabled WXTouchInputOverride on '{wxTouch.gameObject.name}' in scene '{scene.name}' (enabled={wxTouch.enabled}).");
                }
            }

            if (requireOnEventSystem && !eventSystemHasEnabledWxTouch)
            {
                throw new BuildFailedException(
                    $"[WeChatTouchSceneProcessor] Pre-build gate FAILED: EventSystem in '{scene.path}' does not have an enabled WXTouchInputOverride.");
            }

            return enabledCount;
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

#if UNITY_ANDROID
    /// <summary>
    /// Injects zero-dependency ForgeTaxApkProvider (ContentProvider) and REQUEST_INSTALL_PACKAGES
    /// into the generated Android Gradle library so AppUpdateManager can launch the system installer safely.
    /// </summary>
    internal sealed class AndroidUpdaterPostProcessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            try
            {
                string javaDir = Path.Combine(unityLibraryPath, "src", "main", "java", "com", "forgetax", "blacksmith");
                Directory.CreateDirectory(javaDir);
                string javaPath = Path.Combine(javaDir, "ForgeTaxApkProvider.java");
                File.WriteAllText(javaPath, @"package com.forgetax.blacksmith;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Context;
import android.database.Cursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import java.io.File;
import java.io.FileNotFoundException;
import java.io.IOException;

public class ForgeTaxApkProvider extends ContentProvider {
    @Override
    public boolean onCreate() {
        return true;
    }

    @Override
    public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        Context ctx = getContext();
        if (ctx == null || uri == null) throw new FileNotFoundException(""Invalid context or uri"");
        String fileName = uri.getLastPathSegment();
        if (fileName == null || fileName.isEmpty() || fileName.contains("".."") || fileName.contains(""/"")) {
            throw new FileNotFoundException(""Invalid filename"");
        }
        File extDir = ctx.getExternalFilesDir(null);
        if (extDir != null) {
            File extTarget = resolveSafe(new File(extDir, ""updates""), fileName);
            if (extTarget != null && extTarget.exists()) {
                return ParcelFileDescriptor.open(extTarget, ParcelFileDescriptor.MODE_READ_ONLY);
            }
        }
        File intTarget = resolveSafe(new File(ctx.getFilesDir(), ""updates""), fileName);
        if (intTarget != null && intTarget.exists()) {
            return ParcelFileDescriptor.open(intTarget, ParcelFileDescriptor.MODE_READ_ONLY);
        }
        throw new FileNotFoundException(""APK not found: "" + fileName);
    }

    private static File resolveSafe(File dir, String fileName) {
        try {
            File canonDir = dir.getCanonicalFile();
            File target = new File(canonDir, fileName).getCanonicalFile();
            if (!target.getPath().startsWith(canonDir.getPath() + File.separator)) return null;
            return target;
        } catch (IOException e) {
            return null;
        }
    }

    @Override
    public String getType(Uri uri) {
        return ""application/vnd.android.package-archive"";
    }

    @Override
    public Cursor query(Uri uri, String[] projection, String selection, String[] selectionArgs, String sortOrder) {
        return null;
    }

    @Override
    public Uri insert(Uri uri, ContentValues values) {
        return null;
    }

    @Override
    public int delete(Uri uri, String selection, String[] selectionArgs) {
        return 0;
    }

    @Override
    public int update(Uri uri, ContentValues values, String selection, String[] selectionArgs) {
        return 0;
    }
}
");

                string manifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
                if (File.Exists(manifestPath))
                {
                    string xml = File.ReadAllText(manifestPath);
                    bool changed = false;

                    if (!xml.Contains("android.permission.INTERNET"))
                    {
                        xml = xml.Replace("<application", "  <uses-permission android:name=\"android.permission.INTERNET\" />\n  <application");
                        changed = true;
                    }
                    if (!xml.Contains("android.permission.REQUEST_INSTALL_PACKAGES"))
                    {
                        xml = xml.Replace("<application", "  <uses-permission android:name=\"android.permission.REQUEST_INSTALL_PACKAGES\" />\n  <application");
                        changed = true;
                    }
                    if (!xml.Contains("android.permission.ACCESS_NETWORK_STATE"))
                    {
                        xml = xml.Replace("<application", "  <uses-permission android:name=\"android.permission.ACCESS_NETWORK_STATE\" />\n  <application");
                        changed = true;
                    }
                    if (!xml.Contains("android.permission.ACCESS_WIFI_STATE"))
                    {
                        xml = xml.Replace("<application", "  <uses-permission android:name=\"android.permission.ACCESS_WIFI_STATE\" />\n  <application");
                        changed = true;
                    }
                    if (!xml.Contains("android:usesCleartextTraffic"))
                    {
                        xml = xml.Replace("<application", "<application android:usesCleartextTraffic=\"true\"");
                        changed = true;
                    }
                    if (!xml.Contains("com.forgetax.blacksmith.apkprovider"))
                    {
                        string providerXml = "    <provider android:name=\"com.forgetax.blacksmith.ForgeTaxApkProvider\" android:authorities=\"com.forgetax.blacksmith.apkprovider\" android:exported=\"false\" android:grantUriPermissions=\"true\" />\n  </application>";
                        int appClose = xml.LastIndexOf("</application>", StringComparison.Ordinal);
                        if (appClose >= 0)
                        {
                            xml = xml.Substring(0, appClose) + providerXml + xml.Substring(appClose + "</application>".Length);
                            changed = true;
                        }
                    }

                    if (changed) File.WriteAllText(manifestPath, xml);
                }

                Debug.Log("[AndroidUpdaterPostProcessor] Injected ForgeTaxApkProvider and REQUEST_INSTALL_PACKAGES into AndroidManifest.xml");
            }
            catch (Exception ex)
            {
                Debug.LogError("[AndroidUpdaterPostProcessor] Failed: " + ex);
                throw;
            }
        }
    }
#endif

#if UNITY_ANDROID
    /// <summary>
    /// Ensures AndroidManifest.xml declares INTERNET, ACCESS_NETWORK_STATE, ACCESS_WIFI_STATE,
    /// CHANGE_WIFI_MULTICAST_STATE, and android:usesCleartextTraffic="true" for LAN/IPv6 co-op.
    /// </summary>
    public sealed class AndroidCoopManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        private const string AndroidXmlNs = "http://schemas.android.com/apk/res/android";

        private static readonly string[] RequiredPermissions =
        {
            "android.permission.INTERNET",
            "android.permission.ACCESS_NETWORK_STATE",
            "android.permission.ACCESS_WIFI_STATE",
            "android.permission.CHANGE_WIFI_MULTICAST_STATE"
        };

        public int callbackOrder => 10;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            PatchManifest(Path.Combine(path, "src/main/AndroidManifest.xml"), addPermissions: true);
            string launcherManifest = Path.GetFullPath(Path.Combine(path, "..", "launcher", "src", "main", "AndroidManifest.xml"));
            if (File.Exists(launcherManifest))
            {
                PatchManifest(launcherManifest, addPermissions: false);
            }
        }

        private static void PatchManifest(string manifestPath, bool addPermissions)
        {
            if (!File.Exists(manifestPath)) return;

            var doc = new System.Xml.XmlDocument();
            doc.Load(manifestPath);
            System.Xml.XmlElement manifestElem = doc.DocumentElement;
            if (manifestElem == null) return;

            if (string.IsNullOrEmpty(manifestElem.GetAttribute("xmlns:android")))
            {
                manifestElem.SetAttribute("xmlns:android", AndroidXmlNs);
            }

            if (addPermissions)
            {
                var existing = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                System.Xml.XmlNodeList perms = manifestElem.SelectNodes("uses-permission");
                if (perms != null)
                {
                    foreach (System.Xml.XmlNode node in perms)
                    {
                        if (node is System.Xml.XmlElement el)
                        {
                            string name = el.GetAttribute("name", AndroidXmlNs);
                            if (!string.IsNullOrEmpty(name)) existing.Add(name);
                        }
                    }
                }

                for (int i = 0; i < RequiredPermissions.Length; i++)
                {
                    string perm = RequiredPermissions[i];
                    if (existing.Contains(perm)) continue;
                    System.Xml.XmlElement el = doc.CreateElement("uses-permission");
                    el.SetAttribute("name", AndroidXmlNs, perm);
                    manifestElem.AppendChild(el);
                }
            }

            System.Xml.XmlElement appElem = manifestElem.SelectSingleNode("application") as System.Xml.XmlElement;
            if (appElem != null)
            {
                appElem.SetAttribute("usesCleartextTraffic", AndroidXmlNs, "true");
            }

            doc.Save(manifestPath);
            Debug.Log($"[AndroidCoopManifestPostprocessor] Patched {manifestPath} (permissions={addPermissions}, usesCleartextTraffic=true)");
        }
    }
#endif
}
