using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace ForgeTax.Platform
{
    public enum UpdateState
    {
        Idle,
        Checking,
        UpToDate,
        UpdateAvailable,
        Downloading,
        ReadyToInstall,
        Installing,
        Error
    }

    [Serializable]
    public sealed class ReleaseUpdateInfo
    {
        public string TagName;
        public string CleanVersion;
        public string Title;
        public string ReleaseNotes;
        public string HtmlUrl;
        public string AssetName;
        public string DownloadUrl;
        public long AssetSizeBytes;
        public bool IsPrerelease;
    }

    /// <summary>
    /// GitHub Releases self-updater for Android APK builds (IL2CPP-safe, zero external deps).
    /// - Silently checks GitHub Releases on Android startup when enabled in ForgeSettingsStore.
    /// - Streams the newest APK via DownloadHandlerFile with live progress reporting.
    /// - Triggers Android package installer cleanly via com.forgetax.blacksmith.apkprovider ContentProvider
    ///   (injected at Gradle generation time in ForgeBuildTool.cs).
    /// </summary>
    public sealed class AppUpdateManager : MonoBehaviour
    {
        public const string ReleasesApiUrl = "https://api.github.com/repos/zhengziyi0117/tiejiang-zaojianpu/releases?per_page=6";
        public const string ReleasesPageUrl = "https://github.com/zhengziyi0117/tiejiang-zaojianpu/releases";
        public const string ApkProviderAuthority = "com.forgetax.blacksmith.apkprovider";

        public static bool IsSupportedOnCurrentPlatform
        {
            get
            {
#if UNITY_WEBGL || WEIXINMINIGAME
                return false;
#else
                return true;
#endif
            }
        }

        public static AppUpdateManager Instance { get; private set; }

        [Serializable]
        private sealed class ReleaseAssetDto
        {
            public string name;
            public string browser_download_url;
            public long size;
        }

        [Serializable]
        private sealed class ReleaseDto
        {
            public string tag_name;
            public string name;
            public string body;
            public string html_url;
            public bool draft;
            public bool prerelease;
            public ReleaseAssetDto[] assets;
        }

        [Serializable]
        private sealed class ReleaseListDto
        {
            public ReleaseDto[] items;
        }

        public UpdateState State { get; private set; } = UpdateState.Idle;
        public ReleaseUpdateInfo LatestInfo { get; private set; }
        public float DownloadProgress { get; private set; }
        public ulong DownloadedBytes { get; private set; }
        public ulong TotalBytes { get; private set; }
        public string StatusMessage { get; private set; } = "尚未检查更新";
        public string DownloadedApkPath { get; private set; }

        public bool HasUpdateAvailable =>
            LatestInfo != null && CompareSemVer(LatestInfo.CleanVersion, Application.version) > 0;

        public event Action OnStateChanged;

        private Coroutine _activeRoutine;
        private UnityWebRequest _activeRequest;
        private bool _autoCheckScheduled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (!IsSupportedOnCurrentPlatform) return;
            if (FindObjectOfType<AppUpdateManager>() != null) return;
            var go = new GameObject("[AppUpdateManager]");
            DontDestroyOnLoad(go);
            go.AddComponent<AppUpdateManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            DownloadedApkPath = GetUpdateApkPath();
        }

        private void Start()
        {
            if (!_autoCheckScheduled && Application.platform == RuntimePlatform.Android && ForgeSettingsStore.AutoCheckUpdate)
            {
                _autoCheckScheduled = true;
                StartCoroutine(DelayedSilentCheck());
            }
        }

        private void OnDestroy()
        {
            CancelActiveOperation();
            if (Instance == this) Instance = null;
        }

        private IEnumerator DelayedSilentCheck()
        {
            yield return new WaitForSeconds(2.5f);
            if (State == UpdateState.Idle)
            {
                CheckForUpdate(silent: true);
            }
        }

        public static string GetUpdateApkPath()
        {
            return Path.Combine(Application.persistentDataPath, "updates", "ForgeTax_update.apk");
        }

        public void CheckForUpdate(bool silent = false)
        {
            if (!IsSupportedOnCurrentPlatform) return;
            if (State == UpdateState.Checking || State == UpdateState.Downloading) return;
            CancelActiveOperation();
            _activeRoutine = StartCoroutine(CheckRoutine(silent));
        }

        public void StartDownload()
        {
            if (!IsSupportedOnCurrentPlatform) return;
            if (LatestInfo == null || string.IsNullOrEmpty(LatestInfo.DownloadUrl))
            {
                SetState(UpdateState.Error, "未找到可用的 APK 下载地址");
                return;
            }
            if (State == UpdateState.Downloading) return;
            CancelActiveOperation();
            _activeRoutine = StartCoroutine(DownloadRoutine(LatestInfo));
        }

        public void CancelDownload()
        {
            if (State != UpdateState.Downloading) return;
            CancelActiveOperation();
            DownloadProgress = 0f;
            DownloadedBytes = 0;
            SetState(HasUpdateAvailable ? UpdateState.UpdateAvailable : UpdateState.Idle, "已取消下载");
        }

        public void OpenDownloadInBrowser()
        {
            if (!IsSupportedOnCurrentPlatform) return;
            string url = LatestInfo != null && !string.IsNullOrEmpty(LatestInfo.DownloadUrl)
                ? LatestInfo.DownloadUrl
                : (LatestInfo != null && !string.IsNullOrEmpty(LatestInfo.HtmlUrl) ? LatestInfo.HtmlUrl : ReleasesPageUrl);
            try
            {
                Application.OpenURL(url);
            }
            catch (Exception ex)
            {
                SetState(UpdateState.Error, "无法打开浏览器：" + ex.Message);
            }
        }

        public void InstallDownloadedApk()
        {
            if (!IsSupportedOnCurrentPlatform) return;
            string path = string.IsNullOrEmpty(DownloadedApkPath) ? GetUpdateApkPath() : DownloadedApkPath;
            if (!File.Exists(path))
            {
                SetState(UpdateState.Error, "未找到已下载的安装包，请重新下载");
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var buildVersion = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    int sdkInt = buildVersion.GetStatic<int>("SDK_INT");
                    if (sdkInt >= 26)
                    {
                        using (var pm = activity.Call<AndroidJavaObject>("getPackageManager"))
                        {
                            bool canInstall = pm.Call<bool>("canRequestPackageInstalls");
                            if (!canInstall)
                            {
                                using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                                using (var pkgUri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier))
                                using (var permIntent = new AndroidJavaObject("android.content.Intent", "android.settings.MANAGE_UNKNOWN_APP_SOURCES", pkgUri))
                                {
                                    permIntent.Call<AndroidJavaObject>("addFlags", 0x10000000); // FLAG_ACTIVITY_NEW_TASK
                                    activity.Call("startActivity", permIntent);
                                }
                                SetState(UpdateState.ReadyToInstall, "请在系统设置允许「安装未知应用」，返回后点击「安装更新」");
                                return;
                            }
                        }
                    }

                    string fileName = Path.GetFileName(path);
                    string contentUriStr = $"content://{ApkProviderAuthority}/updates/{fileName}";
                    using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                    using (var apkUri = uriClass.CallStatic<AndroidJavaObject>("parse", contentUriStr))
                    using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW"))
                    {
                        intent.Call<AndroidJavaObject>("setDataAndType", apkUri, "application/vnd.android.package-archive");
                        intent.Call<AndroidJavaObject>("addFlags", 0x10000000 | 0x00000001); // FLAG_ACTIVITY_NEW_TASK | FLAG_GRANT_READ_URI_PERMISSION
                        activity.Call("startActivity", intent);
                    }
                    SetState(UpdateState.Installing, "已唤起系统安装器，请按提示确认升级");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AppUpdateManager] Install failed: " + ex);
                SetState(UpdateState.ReadyToInstall, "唤起安装器失败，可点击「浏览器下载」手动安装");
            }
#else
            SetState(UpdateState.ReadyToInstall, "当前平台不支持内嵌安装，请使用「浏览器下载」");
            OpenDownloadInBrowser();
#endif
        }

        private IEnumerator CheckRoutine(bool silent)
        {
            if (!silent) SetState(UpdateState.Checking, "正在连接 GitHub 检查最新版本…");
            else
            {
                State = UpdateState.Checking;
                OnStateChanged?.Invoke();
            }

            using (var req = UnityWebRequest.Get(ReleasesApiUrl))
            {
                _activeRequest = req;
                req.timeout = 12;
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.SetRequestHeader("User-Agent", "ForgeTax-Android/" + Application.version);
                yield return req.SendWebRequest();
                _activeRequest = null;

                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (silent)
                    {
                        State = UpdateState.Idle;
                        OnStateChanged?.Invoke();
                    }
                    else
                    {
                        SetState(UpdateState.Error, "检查更新失败：" + req.error);
                    }
                    _activeRoutine = null;
                    yield break;
                }

                string raw = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                ReleaseUpdateInfo found = ParseLatestRelease(raw);
                LatestInfo = found;

                if (found == null)
                {
                    SetState(UpdateState.UpToDate, $"当前已是最新版本 v{Application.version}");
                }
                else if (CompareSemVer(found.CleanVersion, Application.version) > 0)
                {
                    TotalBytes = (ulong)Math.Max(0L, found.AssetSizeBytes);
                    string sizeStr = found.AssetSizeBytes > 0 ? $"（{found.AssetSizeBytes / (1024f * 1024f):0.0} MB）" : "";
                    SetState(UpdateState.UpdateAvailable, $"发现新版本 {found.TagName}{sizeStr}，可一键下载更新");
                }
                else
                {
                    SetState(UpdateState.UpToDate, $"当前已是最新版本 v{Application.version}");
                }
            }
            _activeRoutine = null;
        }

        private IEnumerator DownloadRoutine(ReleaseUpdateInfo info)
        {
            string apkPath = GetUpdateApkPath();
            DownloadedApkPath = apkPath;
            string dir = Path.GetDirectoryName(apkPath);
            try
            {
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(apkPath)) File.Delete(apkPath);
            }
            catch (Exception ex)
            {
                SetState(UpdateState.Error, "无法创建更新目录：" + ex.Message);
                _activeRoutine = null;
                yield break;
            }

            DownloadProgress = 0f;
            DownloadedBytes = 0;
            TotalBytes = (ulong)Math.Max(0L, info.AssetSizeBytes);
            SetState(UpdateState.Downloading, $"正在下载 {info.TagName}…");

            using (var req = new UnityWebRequest(info.DownloadUrl, UnityWebRequest.kHttpVerbGET))
            {
                var dh = new DownloadHandlerFile(apkPath) { removeFileOnAbort = true };
                req.downloadHandler = dh;
                req.timeout = 180;
                req.SetRequestHeader("User-Agent", "ForgeTax-Android/" + Application.version);
                _activeRequest = req;

                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    DownloadedBytes = req.downloadedBytes;
                    if (TotalBytes > 0)
                        DownloadProgress = Mathf.Clamp01((float)(DownloadedBytes / (double)TotalBytes));
                    else
                        DownloadProgress = Mathf.Clamp01(req.downloadProgress);
                    OnStateChanged?.Invoke();
                    yield return null;
                }
                _activeRequest = null;

                if (req.result != UnityWebRequest.Result.Success)
                {
                    SetState(UpdateState.Error, "下载失败：" + req.error);
                    _activeRoutine = null;
                    yield break;
                }
            }

            DownloadProgress = 1f;
            SetState(UpdateState.ReadyToInstall, "下载完成，正在唤起系统安装器…");
            _activeRoutine = null;
            InstallDownloadedApk();
        }

        private void CancelActiveOperation()
        {
            if (_activeRequest != null)
            {
                try { _activeRequest.Abort(); } catch { }
                _activeRequest = null;
            }
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
        }

        private void SetState(UpdateState state, string message)
        {
            State = state;
            StatusMessage = message;
            OnStateChanged?.Invoke();
        }

        private static ReleaseUpdateInfo ParseLatestRelease(string rawArrayJson)
        {
            if (string.IsNullOrEmpty(rawArrayJson)) return null;
            string trimmed = rawArrayJson.Trim();
            if (!trimmed.StartsWith("[")) return null;

            ReleaseListDto list;
            try
            {
                list = JsonUtility.FromJson<ReleaseListDto>("{\"items\":" + trimmed + "}");
            }
            catch
            {
                return null;
            }
            if (list == null || list.items == null || list.items.Length == 0) return null;

            ReleaseUpdateInfo best = null;
            for (int i = 0; i < list.items.Length; i++)
            {
                ReleaseDto r = list.items[i];
                if (r == null || r.draft || string.IsNullOrEmpty(r.tag_name) || r.assets == null) continue;

                ReleaseAssetDto chosen = null;
                for (int a = 0; a < r.assets.Length; a++)
                {
                    ReleaseAssetDto asset = r.assets[a];
                    if (asset == null || string.IsNullOrEmpty(asset.browser_download_url)) continue;
                    string nm = asset.name ?? string.Empty;
                    if (!nm.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) continue;
                    if (nm.IndexOf("AppHigh", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        chosen = asset;
                        break;
                    }
                    if (chosen == null) chosen = asset;
                }
                if (chosen == null) continue;

                string clean = NormalizeVersion(r.tag_name);
                if (best == null || CompareSemVer(clean, best.CleanVersion) > 0)
                {
                    best = new ReleaseUpdateInfo
                    {
                        TagName = r.tag_name,
                        CleanVersion = clean,
                        Title = string.IsNullOrEmpty(r.name) ? r.tag_name : r.name,
                        ReleaseNotes = TrimNotes(r.body),
                        HtmlUrl = r.html_url,
                        AssetName = chosen.name,
                        DownloadUrl = chosen.browser_download_url,
                        AssetSizeBytes = chosen.size,
                        IsPrerelease = r.prerelease
                    };
                }
            }
            return best;
        }

        private static string TrimNotes(string body)
        {
            if (string.IsNullOrEmpty(body)) return "暂无更新说明。";
            string s = body.Replace("\r\n", "\n").Trim();
            return s.Length > 420 ? s.Substring(0, 420) + "…" : s;
        }

        public static string NormalizeVersion(string ver)
        {
            if (string.IsNullOrEmpty(ver)) return "0.0.0";
            string s = ver.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            return s;
        }

        public static int CompareSemVer(string a, string b)
        {
            int[] pa = ParseParts(NormalizeVersion(a));
            int[] pb = ParseParts(NormalizeVersion(b));
            for (int i = 0; i < 3; i++)
            {
                if (pa[i] != pb[i]) return pa[i].CompareTo(pb[i]);
            }
            return 0;
        }

        private static int[] ParseParts(string s)
        {
            int[] res = { 0, 0, 0 };
            if (string.IsNullOrEmpty(s)) return res;
            string[] split = s.Split('.');
            for (int i = 0; i < 3 && i < split.Length; i++)
            {
                if (int.TryParse(split[i], out int num)) res[i] = num;
            }
            return res;
        }
    }
}
