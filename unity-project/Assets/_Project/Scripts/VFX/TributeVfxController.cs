using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.VFX
{
    /// <summary>
    /// Dragon tribute / altar bell VFX: golden shockwave on ring, warm acceptance flare,
    /// or crimson dragon-anger pulse on failed tribute.
    /// </summary>
    public sealed class TributeVfxController : MonoBehaviour
    {
        public Transform bellTransform;
        public Transform dragonEyeTransform;
        public Light dragonEyeLight;
        public DragonAltarStation altarStation;

        private ParticleSystem _shockwave;
        private ParticleSystem _flare;
        private float _angerPulse;
        private float _acceptPulse;
        private Color _eyeBaseColor = new Color(1f, 0.08f, 0.05f);
        private float _eyeBaseIntensity = 1.6f;
        private bool _eyePulseSaved;

        private void Awake()
        {
            ForgeVfxAssets.Init();
            ResolveRefs();
            BuildParticles();
        }

        private void ResolveRefs()
        {
            if (altarStation == null) altarStation = GetComponent<DragonAltarStation>() ?? FindObjectOfType<DragonAltarStation>();
            if (dragonEyeLight == null && altarStation != null) dragonEyeLight = altarStation.dragonEyeLight;
            if (dragonEyeTransform == null && altarStation != null && altarStation.dragonEyeRenderer != null)
                dragonEyeTransform = altarStation.dragonEyeRenderer.transform;

            if (bellTransform == null)
            {
                var bell = GameObject.Find("TributeBell");
                if (bell != null) bellTransform = bell.transform;
            }

            if (dragonEyeLight != null)
            {
                _eyeBaseColor = dragonEyeLight.color;
                _eyeBaseIntensity = dragonEyeLight.intensity;
            }
        }

        private void OnDisable()
        {
            RestoreDragonEyeLight();
        }

        private void CaptureEyeBaseIfNeeded()
        {
            if (_eyePulseSaved || dragonEyeLight == null) return;
            _eyeBaseColor = dragonEyeLight.color;
            _eyeBaseIntensity = dragonEyeLight.intensity;
            _eyePulseSaved = true;
        }

        private void RestoreDragonEyeLight()
        {
            if (!_eyePulseSaved || dragonEyeLight == null) return;
            dragonEyeLight.color = _eyeBaseColor;
            dragonEyeLight.intensity = _eyeBaseIntensity;
            _eyePulseSaved = false;
        }

        private void BuildParticles()
        {
            Transform parent = bellTransform != null ? bellTransform : transform;
            _shockwave = ForgeParticleBuilder.CreateMotes("Tribute_ShockwaveRing", parent);
            // Reconfigure as expanding horizontal ring burst.
            var main = _shockwave.main;
            main.startLifetime = 0.55f;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.startSize = 0.2f;
            var shape = _shockwave.shape;
            shape.enabled = false;
            var size = _shockwave.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 4.5f));
            var renderer = _shockwave.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = ForgeVfxAssets.AdditiveParticle;
            _shockwave.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            Transform flareParent = dragonEyeTransform != null ? dragonEyeTransform : transform;
            _flare = ForgeParticleBuilder.CreateMotes("Tribute_Flare", flareParent);
            var fMain = _flare.main;
            fMain.startLifetime = 0.7f;
            fMain.gravityModifier = -0.1f;
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            _flare.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>Call from ForgeGameController.OnRingBellClicked after RingTributeBell().</summary>
        public void PlayBellStrike(BellSettlementResult result)
        {
            if (result == null) return;
            PlayShockwave();
            if (result.Passed) PlayAcceptanceFlare();
            else PlayDragonAnger();
        }

        public void PlayShockwave()
        {
            if (_shockwave == null) return;
            Vector3 pos = bellTransform != null ? bellTransform.position + Vector3.up * 0.15f : transform.position;
            _shockwave.transform.position = pos;
            ForgeParticleBuilder.ApplySparkGradient(
                _shockwave,
                new Color(1f, 0.95f, 0.7f),
                new Color(1f, 0.78f, 0.25f),
                new Color(0.85f, 0.45f, 0.1f));
            var main = _shockwave.main;
            main.startColor = new Color(1f, 0.86f, 0.35f, 0.95f);
            _shockwave.Emit(3);

            if (ForgeVfxManager.Instance != null)
                ForgeVfxManager.Instance.PlayImpactFeel(StrikeOutcome.Success);
        }

        public void PlayAcceptanceFlare()
        {
            CaptureEyeBaseIfNeeded();
            _acceptPulse = 1f;
            if (_flare == null) return;
            Vector3 pos = dragonEyeTransform != null ? dragonEyeTransform.position : transform.position;
            _flare.transform.position = pos;
            ForgeParticleBuilder.ApplySparkGradient(
                _flare,
                new Color(1f, 0.95f, 0.6f),
                new Color(1f, 0.75f, 0.2f),
                new Color(1f, 0.5f, 0.1f));
            _flare.Emit(18);
        }

        public void PlayDragonAnger()
        {
            CaptureEyeBaseIfNeeded();
            _angerPulse = 1f;
            if (_flare == null) return;
            Vector3 pos = dragonEyeTransform != null ? dragonEyeTransform.position : transform.position;
            _flare.transform.position = pos;
            ForgeParticleBuilder.ApplySparkGradient(
                _flare,
                new Color(1f, 0.55f, 0.35f),
                new Color(1f, 0.12f, 0.08f),
                new Color(0.35f, 0.02f, 0.02f));
            _flare.Emit(22);

            if (ForgeVfxManager.Instance != null)
                ForgeVfxManager.Instance.PlayImpactFeel(StrikeOutcome.Destroy);
        }

        private void Update()
        {
            if (dragonEyeLight == null) return;

            if (_angerPulse > 0f)
            {
                _angerPulse = Mathf.MoveTowards(_angerPulse, 0f, Time.deltaTime * 1.1f);
                float pulse = 1f + 1.8f * _angerPulse * Mathf.Sin(Time.time * 14f);
                dragonEyeLight.color = Color.Lerp(_eyeBaseColor, new Color(1f, 0.05f, 0.02f), _angerPulse);
                dragonEyeLight.intensity = Mathf.Max(_eyeBaseIntensity, 2.2f * pulse);
                if (_angerPulse <= 0f && _acceptPulse <= 0f) RestoreDragonEyeLight();
            }
            else if (_acceptPulse > 0f)
            {
                _acceptPulse = Mathf.MoveTowards(_acceptPulse, 0f, Time.deltaTime * 1.4f);
                dragonEyeLight.color = Color.Lerp(_eyeBaseColor, new Color(1f, 0.72f, 0.28f), _acceptPulse);
                dragonEyeLight.intensity = Mathf.Max(_eyeBaseIntensity, _eyeBaseIntensity + 2.5f * _acceptPulse);
                if (_acceptPulse <= 0f) RestoreDragonEyeLight();
            }
        }
    }
}
