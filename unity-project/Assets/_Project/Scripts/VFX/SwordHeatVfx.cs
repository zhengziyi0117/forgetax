using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.VFX
{
    /// <summary>
    /// Heated sword tip/blade pulsing emissive glow + gentle rising heat sparks while preheated.
    /// Reads sword state from <see cref="ForgeGameController"/> when available.
    /// </summary>
    public sealed class SwordHeatVfx : MonoBehaviour
    {
        public AnvilSwordVisual swordVisual;
        public ParticleSystem heatSparks;
        public Light heatLight;

        [SerializeField] private float _pulseSpeed = 2.4f;
        [SerializeField] private float _heatSparkRate = 6f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private bool _heated;
        private float _boost;
        private ForgeGameController _controller;
        private bool _controllerLookupDone;
        private MaterialPropertyBlock _bladeMpb;
        private bool _hasCapturedLight;
        private float _baseLightIntensity;
        private Color _baseLightColor;
        private bool _spriteTintApplied;

        private void Awake()
        {
            _bladeMpb = new MaterialPropertyBlock();
            ForgeVfxAssets.Init();
            if (swordVisual == null) swordVisual = GetComponent<AnvilSwordVisual>() ?? FindObjectOfType<AnvilSwordVisual>();
            if (heatLight == null && swordVisual != null) heatLight = swordVisual.swordGlowLight;
            if (heatSparks == null)
            {
                Transform parent = swordVisual != null && swordVisual.swordRoot != null
                    ? swordVisual.swordRoot
                    : transform;
                heatSparks = ForgeParticleBuilder.CreateLoopingEmbers("Sword_HeatSparks", parent);
                heatSparks.transform.localPosition = new Vector3(0.12f, 0.02f, 0f);
                heatSparks.transform.localScale = Vector3.one * 0.45f;
                var emission = heatSparks.emission;
                emission.rateOverTime = 0f;
                heatSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            _controller = FindObjectOfType<ForgeGameController>();
            _controllerLookupDone = _controller != null;
        }

        private void OnDisable()
        {
            ClearHeatVisuals();
        }

        /// <summary>Call after a successful furnace preheat.</summary>
        public void NotifyPreheated(int preheatLeft = 3)
        {
            SetHeated(preheatLeft > 0);
            _boost = 1f;
        }

        public void SetHeated(bool heated)
        {
            if (heated && !_heated && heatLight != null && !_hasCapturedLight)
            {
                _baseLightIntensity = heatLight.intensity;
                _baseLightColor = heatLight.color;
                _hasCapturedLight = true;
            }

            _heated = heated;
            if (!heated)
            {
                ClearHeatVisuals();
            }

            if (heatSparks == null) return;
            var emission = heatSparks.emission;
            emission.rateOverTime = heated ? _heatSparkRate : 0f;
            if (heated && !heatSparks.isPlaying) heatSparks.Play();
            if (!heated && heatSparks.isPlaying) heatSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void ClearHeatVisuals()
        {
            if (heatLight != null && _hasCapturedLight)
            {
                heatLight.color = _baseLightColor;
                heatLight.intensity = _baseLightIntensity;
                _hasCapturedLight = false;
            }
            if (swordVisual != null && swordVisual.ActiveModelRenderers != null && swordVisual.ActiveModelRenderers.Length > 0)
            {
                for (int i = 0; i < swordVisual.ActiveModelRenderers.Length; i++)
                {
                    if (swordVisual.ActiveModelRenderers[i] != null)
                        swordVisual.ActiveModelRenderers[i].SetPropertyBlock(null);
                }
            }
            if (swordVisual != null && swordVisual.bladeRenderer != null)
            {
                swordVisual.bladeRenderer.SetPropertyBlock(null);
            }
            if (_spriteTintApplied && swordVisual != null && swordVisual.swordSprite != null)
            {
                swordVisual.swordSprite.color = Color.white;
                _spriteTintApplied = false;
            }
        }

        private void Update()
        {
            SyncFromEngine();

            if (!_heated)
            {
                if (_boost > 0f) _boost = Mathf.MoveTowards(_boost, 0f, Time.deltaTime);
                return;
            }

            float pulse = 0.82f + 0.18f * Mathf.Sin(Time.time * _pulseSpeed);
            pulse *= (1f + _boost * 0.35f);
            _boost = Mathf.MoveTowards(_boost, 0f, Time.deltaTime * 0.65f);

            Color hot = new Color(1f, 0.38f, 0.08f);
            Color whiteHot = new Color(1f, 0.72f, 0.35f);
            Color c = Color.Lerp(hot, whiteHot, 0.35f + 0.35f * Mathf.PerlinNoise(Time.time * 1.1f, 0.4f));

            if (heatLight != null)
            {
                if (!_hasCapturedLight)
                {
                    _baseLightIntensity = heatLight.intensity;
                    _baseLightColor = heatLight.color;
                    _hasCapturedLight = true;
                }
                heatLight.color = c;
                heatLight.intensity = Mathf.Max(_baseLightIntensity, 2.2f * pulse);
            }

            if (swordVisual != null)
            {
                if (swordVisual.ActiveModelRenderers != null && swordVisual.ActiveModelRenderers.Length > 0)
                {
                    if (_bladeMpb == null) _bladeMpb = new MaterialPropertyBlock();
                    Color emit = c * (1.85f * pulse);
                    for (int i = 0; i < swordVisual.ActiveModelRenderers.Length; i++)
                    {
                        Renderer r = swordVisual.ActiveModelRenderers[i];
                        if (r == null || !r.gameObject.activeInHierarchy) continue;
                        Material shared = r.sharedMaterial;
                        if (shared == null || !shared.HasProperty(EmissionColorId)) continue;
                        Color baseEmit = shared.GetColor(EmissionColorId);
                        r.GetPropertyBlock(_bladeMpb);
                        _bladeMpb.SetColor(EmissionColorId, baseEmit + emit * 0.55f);
                        r.SetPropertyBlock(_bladeMpb);
                    }
                }
                else if (swordVisual.bladeRenderer != null && swordVisual.bladeRenderer.gameObject.activeInHierarchy)
                {
                    if (_bladeMpb == null) _bladeMpb = new MaterialPropertyBlock();
                    Material shared = swordVisual.bladeRenderer.sharedMaterial;
                    if (shared != null && shared.HasProperty(EmissionColorId))
                    {
                        shared.EnableKeyword("_EMISSION");
                    }
                    swordVisual.bladeRenderer.GetPropertyBlock(_bladeMpb);
                    _bladeMpb.SetColor(EmissionColorId, c * (2.0f * pulse));
                    swordVisual.bladeRenderer.SetPropertyBlock(_bladeMpb);
                }
                if (swordVisual.swordSprite != null && swordVisual.swordSprite.gameObject.activeInHierarchy)
                {
                    swordVisual.swordSprite.color = Color.Lerp(Color.white, c, Mathf.Clamp01(0.28f * pulse));
                    _spriteTintApplied = true;
                }
            }
        }

        private void SyncFromEngine()
        {
            if (!_controllerLookupDone)
            {
                _controller = FindObjectOfType<ForgeGameController>();
                _controllerLookupDone = true;
            }
            if (_controller == null || _controller.Engine == null) return;
            Sword sw = _controller.Engine.GetSelectedSword();
            bool shouldHeat = sw != null && sw.PreheatLeft > 0 && _controller.SwordLocation == SwordCarryLocation.OnAnvil;
            if (shouldHeat != _heated) SetHeated(shouldHeat);
        }
    }
}
