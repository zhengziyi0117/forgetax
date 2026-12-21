using System;
using UnityEngine;
#if WEIXINMINIGAME && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.Platform
{
    /// <summary>
    /// Cross-platform save service using verified WeChatWASM storage APIs
    /// (WX.StorageSetStringSync / WX.StorageGetStringSync / WX.StorageDeleteKeySync)
    /// on WeChat Mini Game, and PlayerPrefs on macOS / Windows / Unity Editor.
    /// Every call is guarded with try/catch so missing keys or storage hiccups on real phones
    /// can never throw and abort Restart or gameplay flows.
    /// </summary>
    public static class SaveService
    {
        private const string SaveKey = "ForgeTax_Save_V1";
        private const string MetaKey = "ForgeTax_Meta_V1";

        public static void SaveJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageSetStringSync(SaveKey, json);
#else
                PlayerPrefs.SetString(SaveKey, json);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] SaveJson failed: " + ex.Message);
            }
        }

        public static string LoadJson()
        {
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                return WX.StorageGetStringSync(SaveKey, string.Empty) ?? string.Empty;
#else
                return PlayerPrefs.GetString(SaveKey, string.Empty);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] LoadJson failed: " + ex.Message);
                return string.Empty;
            }
        }

        public static void SaveMetaJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageSetStringSync(MetaKey, json);
#else
                PlayerPrefs.SetString(MetaKey, json);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] SaveMetaJson failed: " + ex.Message);
            }
        }

        public static string LoadMetaJson()
        {
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                return WX.StorageGetStringSync(MetaKey, string.Empty) ?? string.Empty;
#else
                return PlayerPrefs.GetString(MetaKey, string.Empty);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] LoadMetaJson failed: " + ex.Message);
                return string.Empty;
            }
        }

        public static void ClearSave()
        {
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageDeleteKeySync(SaveKey);
#else
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] ClearSave failed (non-fatal): " + ex.Message);
                try
                {
#if WEIXINMINIGAME && !UNITY_EDITOR
                    WX.StorageSetStringSync(SaveKey, string.Empty);
#else
                    PlayerPrefs.SetString(SaveKey, string.Empty);
                    PlayerPrefs.Save();
#endif
                }
                catch { /* ignore secondary fallback error */ }
            }
        }
    }
}
