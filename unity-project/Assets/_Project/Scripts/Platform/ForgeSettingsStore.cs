using System;
using UnityEngine;

namespace ForgeTax.Platform
{
    /// <summary>
    /// Centralized persistent player settings store (PlayerPrefs-backed).
    /// Powers SettingsOverlay, WorkshopCameraRig (sensitivity / invert Y / FOV / head-bob),
    /// WorkshopAudioManager (BGM &amp; SFX sliders), and AppUpdateManager (auto-check toggle).
    /// </summary>
    public static class ForgeSettingsStore
    {
        public const string LookSensitivityKey = "ForgeTax_LookSensitivity_V1";
        public const string InvertLookYKey = "ForgeTax_InvertLookY_V1";
        public const string FieldOfViewKey = "ForgeTax_Fov_V1";
        public const string HeadBobKey = "ForgeTax_HeadBob_V1";
        public const string BgmVolumeKey = "ForgeTax_BgmVol_V1";
        public const string SfxVolumeKey = "ForgeTax_SfxVol_V1";
        public const string AutoUpdateKey = "ForgeTax_AutoUpdate_V1";

        public const float DefaultLookSensitivity = 1.0f;
        public const float MinLookSensitivity = 0.35f;
        public const float MaxLookSensitivity = 2.20f;
        public const bool DefaultInvertLookY = false;
        public const float DefaultFieldOfView = 62f;
        public const float MinFieldOfView = 55f;
        public const float MaxFieldOfView = 78f;
        public const bool DefaultHeadBob = true;
        public const float DefaultBgmVolume = 1.0f;
        public const float DefaultSfxVolume = 1.0f;
        public const bool DefaultAutoUpdate = true;

        private static bool _loaded;
        private static float _lookSensitivity = DefaultLookSensitivity;
        private static bool _invertLookY = DefaultInvertLookY;
        private static float _fieldOfView = DefaultFieldOfView;
        private static bool _headBobEnabled = DefaultHeadBob;
        private static float _bgmVolume = DefaultBgmVolume;
        private static float _sfxVolume = DefaultSfxVolume;
        private static bool _autoCheckUpdate = DefaultAutoUpdate;

        public static event Action OnSettingsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _loaded = false;
            OnSettingsChanged = null;
        }

        public static float LookSensitivity { get { EnsureLoaded(); return _lookSensitivity; } }
        public static bool InvertLookY { get { EnsureLoaded(); return _invertLookY; } }
        public static float FieldOfView { get { EnsureLoaded(); return _fieldOfView; } }
        public static bool HeadBobEnabled { get { EnsureLoaded(); return _headBobEnabled; } }
        public static float BgmVolume { get { EnsureLoaded(); return _bgmVolume; } }
        public static float SfxVolume { get { EnsureLoaded(); return _sfxVolume; } }
        public static bool AutoCheckUpdate { get { EnsureLoaded(); return _autoCheckUpdate; } }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                _lookSensitivity = Mathf.Clamp(SaveService.GetFloat(LookSensitivityKey, DefaultLookSensitivity), MinLookSensitivity, MaxLookSensitivity);
                _invertLookY = SaveService.GetInt(InvertLookYKey, DefaultInvertLookY ? 1 : 0) != 0;
                _fieldOfView = Mathf.Clamp(SaveService.GetFloat(FieldOfViewKey, DefaultFieldOfView), MinFieldOfView, MaxFieldOfView);
                _headBobEnabled = SaveService.GetInt(HeadBobKey, DefaultHeadBob ? 1 : 0) != 0;
                _bgmVolume = Mathf.Clamp01(SaveService.GetFloat(BgmVolumeKey, DefaultBgmVolume));
                _sfxVolume = Mathf.Clamp01(SaveService.GetFloat(SfxVolumeKey, DefaultSfxVolume));
                _autoCheckUpdate = SaveService.GetInt(AutoUpdateKey, DefaultAutoUpdate ? 1 : 0) != 0;
            }
            catch
            {
                // Keep defaults on storage failure
            }
        }

        public static void SetLookSensitivity(float value)
        {
            EnsureLoaded();
            float v = Mathf.Clamp(value, MinLookSensitivity, MaxLookSensitivity);
            if (Mathf.Abs(_lookSensitivity - v) < 0.001f) return;
            _lookSensitivity = v;
            SaveFloat(LookSensitivityKey, v);
            OnSettingsChanged?.Invoke();
        }

        public static void SetInvertLookY(bool value)
        {
            EnsureLoaded();
            if (_invertLookY == value) return;
            _invertLookY = value;
            SaveInt(InvertLookYKey, value ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }

        public static void SetFieldOfView(float value)
        {
            EnsureLoaded();
            float v = Mathf.Clamp(Mathf.Round(value), MinFieldOfView, MaxFieldOfView);
            if (Mathf.Abs(_fieldOfView - v) < 0.01f) return;
            _fieldOfView = v;
            SaveFloat(FieldOfViewKey, v);
            OnSettingsChanged?.Invoke();
        }

        public static void SetHeadBobEnabled(bool value)
        {
            EnsureLoaded();
            if (_headBobEnabled == value) return;
            _headBobEnabled = value;
            SaveInt(HeadBobKey, value ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }

        public static void SetBgmVolume(float value)
        {
            EnsureLoaded();
            float v = Mathf.Clamp01(value);
            if (Mathf.Abs(_bgmVolume - v) < 0.005f) return;
            _bgmVolume = v;
            SaveFloat(BgmVolumeKey, v);
            OnSettingsChanged?.Invoke();
        }

        public static void SetSfxVolume(float value)
        {
            EnsureLoaded();
            float v = Mathf.Clamp01(value);
            if (Mathf.Abs(_sfxVolume - v) < 0.005f) return;
            _sfxVolume = v;
            SaveFloat(SfxVolumeKey, v);
            OnSettingsChanged?.Invoke();
        }

        public static void SetAutoCheckUpdate(bool value)
        {
            EnsureLoaded();
            if (_autoCheckUpdate == value) return;
            _autoCheckUpdate = value;
            SaveInt(AutoUpdateKey, value ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }

        public static void ResetControlDefaults()
        {
            EnsureLoaded();
            _lookSensitivity = DefaultLookSensitivity;
            _invertLookY = DefaultInvertLookY;
            _fieldOfView = DefaultFieldOfView;
            _headBobEnabled = DefaultHeadBob;
            SaveService.SetFloat(LookSensitivityKey, _lookSensitivity);
            SaveService.SetInt(InvertLookYKey, _invertLookY ? 1 : 0);
            SaveService.SetFloat(FieldOfViewKey, _fieldOfView);
            SaveService.SetInt(HeadBobKey, _headBobEnabled ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }

        public static void ResetAllDefaults()
        {
            EnsureLoaded();
            _lookSensitivity = DefaultLookSensitivity;
            _invertLookY = DefaultInvertLookY;
            _fieldOfView = DefaultFieldOfView;
            _headBobEnabled = DefaultHeadBob;
            _bgmVolume = DefaultBgmVolume;
            _sfxVolume = DefaultSfxVolume;
            _autoCheckUpdate = DefaultAutoUpdate;
            SaveService.SetFloat(LookSensitivityKey, _lookSensitivity);
            SaveService.SetInt(InvertLookYKey, _invertLookY ? 1 : 0);
            SaveService.SetFloat(FieldOfViewKey, _fieldOfView);
            SaveService.SetInt(HeadBobKey, _headBobEnabled ? 1 : 0);
            SaveService.SetFloat(BgmVolumeKey, _bgmVolume);
            SaveService.SetFloat(SfxVolumeKey, _sfxVolume);
            SaveService.SetInt(AutoUpdateKey, _autoCheckUpdate ? 1 : 0);
            OnSettingsChanged?.Invoke();
        }

        private static void SaveFloat(string key, float v)
        {
            SaveService.SetFloat(key, v);
        }

        private static void SaveInt(string key, int v)
        {
            SaveService.SetInt(key, v);
        }
    }
}
