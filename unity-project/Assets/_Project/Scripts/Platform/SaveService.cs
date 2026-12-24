using System;
using System.Globalization;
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

        // -------------------- Generic Key-Value Storage (WX.Storage / PlayerPrefs) --------------------

        public static void SetString(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            string safeVal = value ?? string.Empty;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageSetStringSync(key, safeVal);
#else
                PlayerPrefs.SetString(key, safeVal);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] SetString failed (" + key + "): " + ex.Message);
            }
        }

        public static string GetString(string key, string defaultValue = "")
        {
            if (string.IsNullOrEmpty(key)) return defaultValue ?? string.Empty;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                string raw = WX.StorageGetStringSync(key, defaultValue ?? string.Empty);
                return raw ?? (defaultValue ?? string.Empty);
#else
                return PlayerPrefs.GetString(key, defaultValue ?? string.Empty);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] GetString failed (" + key + "): " + ex.Message);
                return defaultValue ?? string.Empty;
            }
        }

        public static void SetInt(string key, int value)
        {
            if (string.IsNullOrEmpty(key)) return;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageSetStringSync(key, value.ToString(CultureInfo.InvariantCulture));
#else
                PlayerPrefs.SetInt(key, value);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] SetInt failed (" + key + "): " + ex.Message);
            }
        }

        public static int GetInt(string key, int defaultValue = 0)
        {
            if (string.IsNullOrEmpty(key)) return defaultValue;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                string raw = WX.StorageGetStringSync(key, string.Empty);
                if (!string.IsNullOrEmpty(raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    return parsed;
                }
                return defaultValue;
#else
                return PlayerPrefs.GetInt(key, defaultValue);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] GetInt failed (" + key + "): " + ex.Message);
                return defaultValue;
            }
        }

        public static void SetFloat(string key, float value)
        {
            if (string.IsNullOrEmpty(key)) return;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                WX.StorageSetStringSync(key, value.ToString("R", CultureInfo.InvariantCulture));
#else
                PlayerPrefs.SetFloat(key, value);
                PlayerPrefs.Save();
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] SetFloat failed (" + key + "): " + ex.Message);
            }
        }

        public static float GetFloat(string key, float defaultValue = 0f)
        {
            if (string.IsNullOrEmpty(key)) return defaultValue;
            try
            {
#if WEIXINMINIGAME && !UNITY_EDITOR
                WeChatAdService.EnsureSdkInitialized();
                string raw = WX.StorageGetStringSync(key, string.Empty);
                if (!string.IsNullOrEmpty(raw) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                {
                    return parsed;
                }
                return defaultValue;
#else
                return PlayerPrefs.GetFloat(key, defaultValue);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveService] GetFloat failed (" + key + "): " + ex.Message);
                return defaultValue;
            }
        }
    }
}
