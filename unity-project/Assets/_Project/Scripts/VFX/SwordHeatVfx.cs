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

        private bool _heated;
        private float _boost;
        private ForgeGameController _controller;

        private void Awake()
        {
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
        }

        /// <summary>Call after a successful furnace preheat.</summary>
        public void NotifyPreheated(int preheatLeft = 3)
        {
            SetHeated(preheatLeft > 0);
            _boost = 1f;
        }

        public void SetHeated(bool heated)
        {
            _heated = heated;
            if (heatSparks == null) return;
            var emission = heatSparks.emission;
            emission.rateOverTime = heated ? _heatSparkRate : 0f;
            if (heated && !heatSparks.isPlaying) heatSparks.Play();
            if (!heated && heatSparks.isPlaying) heatSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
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
                heatLight.color = c;
                heatLight.intensity = Mathf.Max(heatLight.intensity, 2.2f * pulse);
            }

            if (swordVisual != null && swordVisual.bladeRenderer != null)
            {
                var mat = swordVisual.bladeRenderer.material;
                if (mat != null && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", c * (2.0f * pulse));
                }
            }
        }

        private void SyncFromEngine()
        {
            if (_controller == null) _controller = FindObjectOfType<ForgeGameController>();
            if (_controller == null || _controller.Engine == null) return;
            Sword sw = _controller.Engine.GetSelectedSword();
            bool shouldHeat = sw != null && sw.PreheatLeft > 0 && _controller.SwordLocation == SwordCarryLocation.OnAnvil;
            if (shouldHeat != _heated) SetHeated(shouldHeat);
        }
    }
}
