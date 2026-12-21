using System;
using UnityEngine;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Lightweight procedural WebGL-safe AudioClip synthesizer for the ForgeTax workshop.
    /// Zero external audio asset dependencies: synthesizes metallic anvil clangs (pitched by sword level),
    /// shatter crunch, furnace whoosh, Frenzy hum, brass tribute bell chime, and dragon growl at runtime.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class WorkshopAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;

        private AudioSource _sfxSource;
        private AudioClip _anvilClang;
        private AudioClip _greatClang;
        private AudioClip _shatterClip;
        private AudioClip _furnaceClip;
        private AudioClip _frenzyClip;
        private AudioClip _bellClip;
        private AudioClip _dragonClip;

        private void Awake()
        {
            _sfxSource = GetComponent<AudioSource>();
            if (_sfxSource == null) _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _anvilClang = BuildMetallicClang("SFX_Anvil", 0.32f, 520f, 1180f, 1960f);
            _greatClang = BuildMetallicClang("SFX_Great", 0.55f, 660f, 1320f, 2640f);
            _shatterClip = BuildNoiseBurst("SFX_Shatter", 0.42f, 2200f, true);
            _furnaceClip = BuildNoiseBurst("SFX_Furnace", 0.48f, 340f, false);
            _frenzyClip = BuildFrenzyHum("SFX_Frenzy", 0.60f);
            _bellClip = BuildBellChime("SFX_Bell", 0.85f);
            _dragonClip = BuildDragonGrowl("SFX_Dragon", 0.70f);
        }

        public void PlayAnvilStrike(int swordLevel, bool greatSuccess)
        {
            if (_sfxSource == null) return;
            if (MinimalHudController.AudioMuted) return; // Honor ☰ menu 音效 / BGM mute for legacy procedural SFX
            _sfxSource.pitch = Mathf.Clamp(0.88f + swordLevel * 0.025f, 0.85f, 1.65f);
            _sfxSource.PlayOneShot(greatSuccess ? _greatClang : _anvilClang, greatSuccess ? 0.85f : 0.65f);
        }

        public void PlayShatter()
        {
            if (_sfxSource == null) return;
            if (MinimalHudController.AudioMuted) return; // Honor ☰ menu 音效 / BGM mute for legacy procedural SFX
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_shatterClip, 0.8f);
        }

        public void PlayFurnacePreheat()
        {
            if (_sfxSource == null) return;
            if (MinimalHudController.AudioMuted) return; // Honor ☰ menu 音效 / BGM mute for legacy procedural SFX
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_furnaceClip, 0.6f);
        }

        public void PlayFrenzyStart()
        {
            if (_sfxSource == null) return;
            if (MinimalHudController.AudioMuted) return; // Honor ☰ menu 音效 / BGM mute for legacy procedural SFX
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_frenzyClip, 0.75f);
        }

        public void PlayBellChime()
        {
            if (_sfxSource == null) return;
            if (MinimalHudController.AudioMuted) return; // Honor ☰ menu 音效 / BGM mute for legacy procedural SFX
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_bellClip, 0.8f);
        }

        public void PlayDragonGrowl()
        {
            if (_sfxSource == null) return;
            if (MinimalHudController.AudioMuted) return; // Honor ☰ menu 音效 / BGM mute for legacy procedural SFX
            _sfxSource.pitch = 1.0f;
            _sfxSource.PlayOneShot(_dragonClip, 0.85f);
        }

        private static AudioClip BuildMetallicClang(string name, float duration, float f1, float f2, float f3)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            var rng = new System.Random(101);
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 11f);
                float hit = t < 0.015f ? (float)(rng.NextDouble() * 2.0 - 1.0) * (1f - t / 0.015f) * 0.5f : 0f;
                float tone = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.45f
                           + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.35f
                           + Mathf.Sin(2f * Mathf.PI * f3 * t) * 0.20f;
                data[i] = Mathf.Clamp((tone * env) + hit, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        private static AudioClip BuildNoiseBurst(string name, float duration, float modFreq, bool sharp)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            var rng = new System.Random(202);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                if (sharp)
                {
                    float env = Mathf.Exp(-t * 7.5f);
                    float ring = Mathf.Sin(2f * Mathf.PI * modFreq * t) * 0.35f;
                    data[i] = Mathf.Clamp((raw * 0.7f + ring) * env, -1f, 1f);
                }
                else
                {
                    lp = lp * 0.88f + raw * 0.12f;
                    float env = Mathf.Sin(Mathf.PI * (t / duration));
                    data[i] = Mathf.Clamp(lp * env * 1.4f, -1f, 1f);
                }
            }
            return CreateClip(name, data);
        }

        private static AudioClip BuildFrenzyHum(string name, float duration)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float freq = Mathf.Lerp(220f, 660f, t / duration);
                float env = Mathf.Sin(Mathf.PI * (t / duration));
                data[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.25f) * env, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        private static AudioClip BuildBellChime(string name, float duration)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 4.2f);
                float bell = Mathf.Sin(2f * Mathf.PI * 1046f * t) * 0.50f
                           + Mathf.Sin(2f * Mathf.PI * 2093f * t) * 0.30f
                           + Mathf.Sin(2f * Mathf.PI * 3140f * t) * 0.18f;
                data[i] = Mathf.Clamp(bell * env, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        private static AudioClip BuildDragonGrowl(string name, float duration)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] data = new float[samples];
            var rng = new System.Random(404);
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.PI * (t / duration));
                float sub = Mathf.Sin(2f * Mathf.PI * (72f - 18f * (t / duration)) * t);
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f;
                data[i] = Mathf.Clamp((sub * 0.75f + grit) * env, -1f, 1f);
            }
            return CreateClip(name, data);
        }

        private static AudioClip CreateClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
