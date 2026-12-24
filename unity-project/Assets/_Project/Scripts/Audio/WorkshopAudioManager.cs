using System;
using System.Collections;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.UI;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.Audio
{
    /// <summary>
    /// WeChat Mini Game / WebGL2-safe workshop audio: BGM + furnace ambient + forging SFX.
    /// Auto-bootstraps at runtime (no scene script wiring required).
    /// WebAudio stays suspended until the first real user touch — this manager unlocks on
    /// first touch/pointer, retries Play after resume, and fades BGM/ambient in over 0.6s.
    /// </summary>
    public sealed class WorkshopAudioManager : MonoBehaviour
    {
        public static WorkshopAudioManager Instance { get; private set; }

        /// <summary>Unified with MinimalHudController's ☰ menu mute toggle key.</summary>
        public const string MutePrefsKey = "ForgeTax_AudioMuted";
        private const string LegacyMutePrefsKey = "ForgeTax.AudioMuted";
        private const float FadeInSeconds = 0.6f;

        // Runtime mix tuned for phone speakers: BGM carries the scene, furnace is a quiet bed,
        // SFX rides at full presence (PlayOneShot scales are relative to this bus).
        private const float BgmTargetVolume = 0.55f;
        private const float FurnaceTargetVolume = 0.10f;
        private const float SfxVolume = 1.0f;

        private AudioSource _bgmSource;
        private AudioSource _ambientSource;
        private AudioSource _sfxSource;
        private AudioSource _fxPitchedSource;

        private AudioClip _bgm;
        private AudioClip _ambient;
        private AudioClip _swordPickup;
        private AudioClip _swordPlace;
        private AudioClip _hitSuccess;
        private AudioClip _hitGreat;
        private AudioClip _hitMaintain;
        private AudioClip _hitDamage;
        private AudioClip _hitDestroy;
        private AudioClip _preheat;
        private AudioClip _bell;
        private AudioClip _relic;
        private AudioClip _uiClick;
        private AudioClip _dragonGrowl;

        // v29 procedural cues (zero external asset dependency)
        private const int ProcSampleRate = 22050;
        private AudioClip _frenzyStartClip;
        private AudioClip _frenzyShimmerClip;
        private AudioClip _frenzyTickClip;
        private AudioClip _frenzyEndClip;
        private AudioClip _ghostAppearClip;
        private AudioClip _dragonVoiceClip;

        private bool _unlocked;
        private bool _loopsStarted;
        private bool _muted;
        private Coroutine _fadeRoutine;

        public bool IsMuted => _muted;
        public bool IsUnlocked => _unlocked;

        /// <summary>SFX bus gain after BuildSources (probe / assertion surface).</summary>
        public float SfxSourceVolume => _sfxSource != null ? _sfxSource.volume : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (FindObjectOfType<WorkshopAudioManager>() != null) return;
            var go = new GameObject("[WorkshopAudioManager]");
            DontDestroyOnLoad(go);
            go.AddComponent<WorkshopAudioManager>();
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

            _muted = ReadPersistedMute();
            BuildSources();
            LoadClips();
            ApplyMuteState();
        }

        private float EffectiveBgmVol => BgmTargetVolume * ForgeSettingsStore.BgmVolume;
        private float EffectiveAmbientVol => FurnaceTargetVolume * ForgeSettingsStore.BgmVolume;
        private float EffectiveSfxScale => ForgeSettingsStore.SfxVolume;

        private void OnEnable()
        {
            if (Instance != this) return;
            BindMenuMuteToggle();
            ForgeSettingsStore.OnSettingsChanged -= ApplyVolumeSettings;
            ForgeSettingsStore.OnSettingsChanged += ApplyVolumeSettings;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            RegisterWxShow();
#endif
            // Re-sync with the ☰ menu mute state (covers enable after a toggle while disabled).
            SyncMuteFromHud();
        }

        private void Start()
        {
            if (Instance != this) return;
            // MinimalHudController.Awake has loaded ForgeTax_AudioMuted by now.
            SyncMuteFromHud();
        }

        private void OnDisable()
        {
            if (Instance != this) return;
            MinimalHudController.OnAudioMutedChanged -= HandleHudMuteChanged;
            ForgeSettingsStore.OnSettingsChanged -= ApplyVolumeSettings;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            UnregisterWxShow();
#endif
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            MinimalHudController.OnAudioMutedChanged -= HandleHudMuteChanged;
            ForgeSettingsStore.OnSettingsChanged -= ApplyVolumeSettings;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            UnregisterWxShow();
#endif
            if (Instance == this) Instance = null;
        }

        private static bool ReadPersistedMute()
        {
            try
            {
                if (PlayerPrefs.HasKey(MutePrefsKey)) return PlayerPrefs.GetInt(MutePrefsKey, 0) != 0;
                // One-time migration from the PR #3 key.
                if (PlayerPrefs.HasKey(LegacyMutePrefsKey))
                {
                    bool legacy = PlayerPrefs.GetInt(LegacyMutePrefsKey, 0) != 0;
                    PlayerPrefs.SetInt(MutePrefsKey, legacy ? 1 : 0);
                    PlayerPrefs.DeleteKey(LegacyMutePrefsKey);
                    PlayerPrefs.Save();
                    return legacy;
                }
            }
            catch { /* Ignore PlayerPrefs error */ }
            return false;
        }

        private void SyncMuteFromHud()
        {
            // The HUD is the source of truth for the ☰ menu toggle once it exists in the scene;
            // otherwise fall back to the unified persisted key.
            bool muted = MinimalHudController.Instance != null
                ? MinimalHudController.AudioMuted
                : ReadPersistedMute();
            if (_muted != muted)
            {
                _muted = muted;
                ApplyMuteState();
                if (!_muted && _unlocked) UnlockAndStartLoops();
            }
        }

        /// <summary>Subscribe to the ☰ menu mute event and align mute state (also used by editor probes where Awake/OnEnable may not run).</summary>
        public void BindMenuMuteToggle()
        {
            MinimalHudController.OnAudioMutedChanged -= HandleHudMuteChanged;
            MinimalHudController.OnAudioMutedChanged += HandleHudMuteChanged;
            SyncMuteFromHud();
        }

        private void HandleHudMuteChanged(bool muted)
        {
            SetMuted(muted);
        }

#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
        private bool _wxShowRegistered;

        private void RegisterWxShow()
        {
            if (_wxShowRegistered) return;
            try
            {
                WX.OnShow(OnWxShow);
                _wxShowRegistered = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WorkshopAudioManager] WX.OnShow hook failed: " + ex.Message);
            }
        }

        private void UnregisterWxShow()
        {
            if (!_wxShowRegistered) return;
            try { WX.OffShow(OnWxShow); } catch { /* ignore */ }
            _wxShowRegistered = false;
        }

        /// <summary>WeChat returned to foreground: resume BGM + furnace ambience (unless muted).</summary>
        private void OnWxShow(OnShowListenerResult res)
        {
            ResumeAfterFocus();
        }
#endif

        private void Update()
        {
            if (!_unlocked)
            {
                if (Input.touchCount > 0 || Input.GetMouseButtonDown(0) || Input.GetMouseButton(0))
                {
                    NotifyUserGesture();
                }
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.GetKeyDown(KeyCode.M))
            {
                ToggleMute();
            }
#endif
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) ResumeAfterFocus();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) ResumeAfterFocus();
        }

        /// <summary>
        /// Called from WeChatTouchBridge / first Unity touch so WebAudio can leave the suspended state.
        /// </summary>
        public static void NotifyUserGesture()
        {
            if (Instance == null) AutoBootstrap();
            if (Instance != null) Instance.UnlockAndStartLoops();
        }

        public void ToggleMute()
        {
            _muted = !_muted;
            PlayerPrefs.SetInt(MutePrefsKey, _muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMuteState();
            if (!_muted && _unlocked) UnlockAndStartLoops();
        }

        public void SetMuted(bool muted)
        {
            if (_muted == muted) return;
            _muted = muted;
            PlayerPrefs.SetInt(MutePrefsKey, _muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMuteState();
            if (!_muted && _unlocked) UnlockAndStartLoops();
        }

        public void PlayStrike(StrikeOutcome outcome)
        {
            if (!CanPlaySfx()) return;
            AudioClip clip;
            float vol = SfxVolume;
            switch (outcome)
            {
                case StrikeOutcome.GreatSuccess:
                    clip = _hitGreat;
                    vol = 1.0f;
                    break;
                case StrikeOutcome.Success:
                    clip = _hitSuccess;
                    vol = 1.0f;
                    break;
                case StrikeOutcome.Maintain:
                    clip = _hitMaintain;
                    vol = 0.9f;
                    break;
                case StrikeOutcome.Damage:
                    clip = _hitDamage;
                    vol = 0.95f;
                    break;
                case StrikeOutcome.Destroy:
                case StrikeOutcome.PendingShatter:
                    clip = _hitDestroy;
                    vol = 1.0f;
                    break;
                default:
                    clip = _hitMaintain;
                    break;
            }
            PlayOneShot(clip, vol);
        }

        public void PlaySwordPickup() => PlayOneShot(_swordPickup, 0.95f);
        public void PlaySwordPlace() => PlayOneShot(_swordPlace, 0.95f);
        public void PlayPreheat() => PlayOneShot(_preheat, 0.85f);
        public void PlayBell() => PlayOneShot(_bell, 1.0f);
        public void PlayRelicPickup() => PlayOneShot(_relic, 0.95f);
        public void PlayUiClick() => PlayOneShot(_uiClick, 0.7f);
        public void PlayDragonGrowl() => PlayOneShot(_dragonGrowl, 1.0f);

        public void PlayFrenzyStart() => PlayOneShot(_frenzyStartClip, 0.95f);
        public void PlayFrenzyStrikeShimmer(float pitch = 1.0f) => PlayPitchedOneShot(_frenzyShimmerClip, 0.48f, Mathf.Clamp(pitch, 0.9f, 1.4f));
        public void PlayFrenzyCountdownTick(int step)
        {
            float pitch = step <= 1 ? 1.0f : (step == 2 ? 1.16f : 1.34f);
            PlayPitchedOneShot(_frenzyTickClip, 0.85f, pitch);
        }
        public void PlayFrenzyEnd() => PlayOneShot(_frenzyEndClip, 0.95f);
        public void PlayGhostAppear() => PlayOneShot(_ghostAppearClip, 0.85f);
        public void PlayDragonVoice(float pitch = 1.0f) => PlayPitchedOneShot(_dragonVoiceClip, 0.78f, Mathf.Clamp(pitch, 0.85f, 1.25f));

        private void BuildSources()
        {
            _bgmSource = CreateChildSource("BGM", loop: true);
            _ambientSource = CreateChildSource("Ambient", loop: true);
            _sfxSource = CreateChildSource("SFX", loop: false);
            _fxPitchedSource = CreateChildSource("SFX_Pitched", loop: false);
            // CreateChildSource leaves volume at 0 for fade-in loops; SFX must be audible immediately.
            _sfxSource.volume = SfxVolume;
            _fxPitchedSource.volume = SfxVolume;
            _sfxSource.priority = 128;
            _fxPitchedSource.priority = 120;
            _bgmSource.priority = 64;
            _ambientSource.priority = 96;

            Debug.Assert(_sfxSource.volume >= 0.99f, "[WorkshopAudioManager] SFX bus must initialize at full volume");
            if (_sfxSource.volume < 0.99f)
            {
                Debug.LogError("[WorkshopAudioManager] SFX AudioSource volume is " + _sfxSource.volume + " after BuildSources — hammer/UI SFX would be silent");
                _sfxSource.volume = SfxVolume;
            }
        }

        private AudioSource CreateChildSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            src.volume = 0f;
            return src;
        }

        private void LoadClips()
        {
            _bgm = LoadClip("Audio/bgm_workshop_loop");
            _ambient = LoadClip("Audio/amb_furnace_fire_loop");
            _swordPickup = LoadClip("Audio/sfx_sword_pickup");
            _swordPlace = LoadClip("Audio/sfx_sword_place");
            _hitSuccess = LoadClip("Audio/sfx_hammer_hit_success");
            _hitGreat = LoadClip("Audio/sfx_hammer_hit_great");
            _hitMaintain = LoadClip("Audio/sfx_hammer_hit_maintain");
            _hitDamage = LoadClip("Audio/sfx_hammer_hit_damage");
            _hitDestroy = LoadClip("Audio/sfx_hammer_hit_destroy");
            _preheat = LoadClip("Audio/sfx_furnace_preheat");
            _bell = LoadClip("Audio/sfx_bell_tribute");
            _relic = LoadClip("Audio/sfx_relic_pickup");
            _uiClick = LoadClip("Audio/sfx_ui_click");
            _dragonGrowl = LoadClip("Audio/sfx_dragon_growl");

            _bgmSource.clip = _bgm;
            _ambientSource.clip = _ambient;

            BuildProceduralClips();
        }

        private void BuildProceduralClips()
        {
            _frenzyStartClip = SynthesizeFrenzyStart();
            _frenzyShimmerClip = SynthesizeFrenzyShimmer();
            _frenzyTickClip = SynthesizeFrenzyTick();
            _frenzyEndClip = SynthesizeFrenzyEnd();
            _ghostAppearClip = SynthesizeGhostAppear();
            _dragonVoiceClip = SynthesizeDragonVoice();
        }

        private static AudioClip CreateProcClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, ProcSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeFrenzyStart()
        {
            const float dur = 0.70f;
            int n = Mathf.RoundToInt(dur * ProcSampleRate);
            float[] data = new float[n];
            var rng = new System.Random(2901);
            float lp = 0f;
            float phase1 = 0f, phase2 = 0f, phase3 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)ProcSampleRate;
                float u = t / dur;
                // Ascending golden-harmonic sweep (293 -> 587 Hz) + fifth + octave shimmer + warm flare
                float f = Mathf.Lerp(293f, 587f, Mathf.Pow(u, 0.72f));
                phase1 += 2f * Mathf.PI * f / ProcSampleRate;
                phase2 += 2f * Mathf.PI * (f * 1.498f) / ProcSampleRate;
                phase3 += 2f * Mathf.PI * (f * 2.0f) / ProcSampleRate;

                float attack = Mathf.Clamp01(t / 0.045f);
                float decay = Mathf.Exp(-Mathf.Max(0f, t - 0.14f) * 3.8f);
                float env = attack * decay;

                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.86f + raw * 0.14f;
                float flare = lp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.6f)) * 0.55f;

                float chord = Mathf.Sin(phase1) * 0.42f + Mathf.Sin(phase2) * 0.28f + Mathf.Sin(phase3) * 0.24f;
                float chime = Mathf.Sin(2f * Mathf.PI * 1174f * t) * Mathf.Exp(-Mathf.Max(0f, t - 0.12f) * 6.5f) * 0.22f;
                data[i] = Mathf.Clamp((chord + flare + chime) * env * 0.92f, -1f, 1f);
            }
            return CreateProcClip("Proc_FrenzyStart", data);
        }

        private static AudioClip SynthesizeFrenzyShimmer()
        {
            const float dur = 0.18f;
            int n = Mathf.RoundToInt(dur * ProcSampleRate);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)ProcSampleRate;
                float env = Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * 22f);
                float ping = Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.52f
                           + Mathf.Sin(2f * Mathf.PI * 1980f * t) * 0.34f
                           + Mathf.Sin(2f * Mathf.PI * 2640f * t) * 0.14f;
                data[i] = Mathf.Clamp(ping * env * 0.85f, -1f, 1f);
            }
            return CreateProcClip("Proc_FrenzyShimmer", data);
        }

        private static AudioClip SynthesizeFrenzyTick()
        {
            const float dur = 0.11f;
            int n = Mathf.RoundToInt(dur * ProcSampleRate);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)ProcSampleRate;
                float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t / 0.032f);
                float tick = Mathf.Sin(2f * Mathf.PI * 1180f * t) * 0.58f
                           + Mathf.Sin(2f * Mathf.PI * 2360f * t) * 0.36f;
                data[i] = Mathf.Clamp(tick * env * 0.95f, -1f, 1f);
            }
            return CreateProcClip("Proc_FrenzyTick", data);
        }

        private static AudioClip SynthesizeFrenzyEnd()
        {
            const float dur = 0.45f;
            int n = Mathf.RoundToInt(dur * ProcSampleRate);
            float[] data = new float[n];
            var rng = new System.Random(2904);
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)ProcSampleRate;
                float u = t / dur;
                float f = Mathf.Lerp(520f, 160f, Mathf.Pow(u, 0.8f));
                phase += 2f * Mathf.PI * f / ProcSampleRate;
                float env = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 5.2f);
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + raw * 0.28f;
                float hiss = (raw - lp) * 0.36f * Mathf.Clamp01(1f - u * 1.15f);
                float sweep = Mathf.Sin(phase) * 0.52f + Mathf.Sin(phase * 1.5f) * 0.16f;
                data[i] = Mathf.Clamp((sweep + hiss) * env * 0.90f, -1f, 1f);
            }
            return CreateProcClip("Proc_FrenzyEnd", data);
        }

        private static AudioClip SynthesizeGhostAppear()
        {
            const float dur = 0.85f;
            int n = Mathf.RoundToInt(dur * ProcSampleRate);
            float[] data = new float[n];
            var rng = new System.Random(2905);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)ProcSampleRate;
                float u = t / dur;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.75f));
                float vib = 1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
                // Airy A-minor ethereal shimmer
                float chord = Mathf.Sin(2f * Mathf.PI * 440f * vib * t) * 0.28f
                            + Mathf.Sin(2f * Mathf.PI * 523.25f * vib * t) * 0.26f
                            + Mathf.Sin(2f * Mathf.PI * 659.25f * vib * t) * 0.24f;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.92f + raw * 0.08f;
                data[i] = Mathf.Clamp((chord + lp * 0.45f) * env * 0.80f, -1f, 1f);
            }
            return CreateProcClip("Proc_GhostAppear", data);
        }

        private static AudioClip SynthesizeDragonVoice()
        {
            const float dur = 0.28f;
            int n = Mathf.RoundToInt(dur * ProcSampleRate);
            float[] data = new float[n];
            var rng = new System.Random(2906);
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)ProcSampleRate;
                float u = t / dur;
                float f = Mathf.Lerp(68f, 54f, u);
                phase += 2f * Mathf.PI * f / ProcSampleRate;
                float env = Mathf.Sin(Mathf.PI * u);
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.82f + raw * 0.18f;
                float sub = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2f) * 0.20f;
                data[i] = Mathf.Clamp((sub + lp * 0.35f) * env * 0.88f, -1f, 1f);
            }
            return CreateProcClip("Proc_DragonVoice", data);
        }

        private static AudioClip LoadClip(string resourcesPath)
        {
            var clip = Resources.Load<AudioClip>(resourcesPath);
            if (clip == null)
            {
                Debug.LogWarning("[WorkshopAudioManager] Missing AudioClip Resources/" + resourcesPath);
            }
            return clip;
        }

        private void UnlockAndStartLoops()
        {
            bool firstUnlock = !_unlocked;
            _unlocked = true;
            AudioListener.pause = false;

            if (_muted) return;

            // Nudge WebAudio out of suspended state with a tiny silent one-shot when possible.
            if (firstUnlock && _sfxSource != null && _uiClick != null)
            {
                _sfxSource.PlayOneShot(_uiClick, 0.001f);
            }

            bool wasPlaying = _loopsStarted && _bgmSource != null && _bgmSource.isPlaying;
            EnsureLoopsPlaying();
            if (firstUnlock || !wasPlaying)
            {
                StartFadeIn();
            }
        }

        private void ResumeAfterFocus()
        {
            if (!_unlocked || _muted) return;
            AudioListener.pause = false;
            EnsureLoopsPlaying();
            if (_bgmSource != null && _bgmSource.volume < BgmTargetVolume * 0.5f)
            {
                StartFadeIn();
            }
        }

        private void EnsureLoopsPlaying()
        {
            if (_muted) return;
            if (_bgmSource != null && _bgm != null && !_bgmSource.isPlaying)
            {
                _bgmSource.clip = _bgm;
                _bgmSource.Play();
            }
            if (_ambientSource != null && _ambient != null && !_ambientSource.isPlaying)
            {
                _ambientSource.clip = _ambient;
                _ambientSource.Play();
            }
            _loopsStarted = _bgmSource != null && (_bgmSource.isPlaying || _bgm == null);
        }

        private void StartFadeIn()
        {
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeInLoops());
        }

        private void ApplyVolumeSettings()
        {
            if (_muted) return;
            if (_fadeRoutine != null) return;
            if (_bgmSource != null) _bgmSource.volume = EffectiveBgmVol;
            if (_ambientSource != null) _ambientSource.volume = EffectiveAmbientVol;
        }

        private IEnumerator FadeInLoops()
        {
            float t = 0f;
            float bgm0 = _bgmSource != null ? _bgmSource.volume : 0f;
            float amb0 = _ambientSource != null ? _ambientSource.volume : 0f;
            while (t < FadeInSeconds)
            {
                if (_muted) yield break;
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / FadeInSeconds);
                // Smoothstep
                u = u * u * (3f - 2f * u);
                if (_bgmSource != null) _bgmSource.volume = Mathf.Lerp(bgm0, EffectiveBgmVol, u);
                if (_ambientSource != null) _ambientSource.volume = Mathf.Lerp(amb0, EffectiveAmbientVol, u);
                yield return null;
            }
            if (_bgmSource != null) _bgmSource.volume = EffectiveBgmVol;
            if (_ambientSource != null) _ambientSource.volume = EffectiveAmbientVol;
            _fadeRoutine = null;
        }

        private void ApplyMuteState()
        {
            if (_muted)
            {
                if (_bgmSource != null)
                {
                    _bgmSource.volume = 0f;
                    _bgmSource.Pause();
                }
                if (_ambientSource != null)
                {
                    _ambientSource.volume = 0f;
                    _ambientSource.Pause();
                }
                if (_sfxSource != null) _sfxSource.mute = true;
                if (_fxPitchedSource != null) _fxPitchedSource.mute = true;
            }
            else
            {
                if (_sfxSource != null)
                {
                    _sfxSource.mute = false;
                    _sfxSource.volume = SfxVolume;
                }
                if (_fxPitchedSource != null)
                {
                    _fxPitchedSource.mute = false;
                    _fxPitchedSource.volume = SfxVolume;
                }
                if (_unlocked)
                {
                    if (_bgmSource != null)
                    {
                        _bgmSource.UnPause();
                        _bgmSource.volume = EffectiveBgmVol;
                    }
                    if (_ambientSource != null)
                    {
                        _ambientSource.UnPause();
                        _ambientSource.volume = EffectiveAmbientVol;
                    }
                }
            }
        }

        private bool CanPlaySfx()
        {
            if (_muted || _sfxSource == null) return false;
            // Still allow SFX after unlock; before unlock try unlock then play (gesture frame).
            if (!_unlocked)
            {
                if (Input.touchCount > 0 || Input.GetMouseButton(0) || Input.GetMouseButtonDown(0))
                {
                    UnlockAndStartLoops();
                }
            }
            return true;
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (!CanPlaySfx() || clip == null || _sfxSource == null) return;
            float scaled = Mathf.Clamp01(volume * EffectiveSfxScale);
            if (scaled <= 0.0005f) return;
            // Belt-and-suspenders: never let a mute/unmute path leave the SFX bus at 0.
            if (_sfxSource.volume < 0.99f) _sfxSource.volume = SfxVolume;
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(clip, scaled);
        }

        private void PlayPitchedOneShot(AudioClip clip, float volume, float pitch)
        {
            if (!CanPlaySfx() || clip == null || _fxPitchedSource == null) return;
            float scaled = Mathf.Clamp01(volume * EffectiveSfxScale);
            if (scaled <= 0.0005f) return;
            if (_fxPitchedSource.volume < 0.99f) _fxPitchedSource.volume = SfxVolume;
            _fxPitchedSource.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            _fxPitchedSource.PlayOneShot(clip, scaled);
        }
    }
}
