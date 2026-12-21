using UnityEngine;
#if WEIXINMINIGAME && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.Platform
{
    /// <summary>
    /// Cross-platform save service using WX.SetStorageSync on WeChat Mini Game
    /// and PlayerPrefs on macOS / Windows / Unity Editor.
    /// </summary>
    public static class SaveService
    {
        private const string SaveKey = "ForgeTax_Save_V1";

        public static void SaveJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
#if WEIXINMINIGAME && !UNITY_EDITOR
            WX.StorageSetStringSync(SaveKey, json);
#else
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
#endif
        }

        public static string LoadJson()
        {
#if WEIXINMINIGAME && !UNITY_EDITOR
            return WX.StorageGetStringSync(SaveKey, string.Empty);
#else
            return PlayerPrefs.GetString(SaveKey, string.Empty);
#endif
        }

        public static void ClearSave()
        {
#if WEIXINMINIGAME && !UNITY_EDITOR
            WX.StorageDeleteKeySync(SaveKey);
#else
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
#endif
        }
    }
}
