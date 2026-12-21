using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the 3D sword on the anvil: emissive glow by level (+0..+30),
    /// hot-orange furnace preheat glow, golden Frenzy aura, hammer swing animation, and spark bursts.
    /// </summary>
    public sealed class AnvilSwordVisual : MonoBehaviour
    {
        [Header("Scene References")]
        public Renderer bladeRenderer;
        public Transform hammerPivot;
        public ParticleSystem sparkParticles;
        public Light swordGlowLight;

        [Header("Hammer Animation")]
        [SerializeField] private float _hammerRestAngle = -38f;
        [SerializeField] private float _hammerHitAngle = 8f;
        [SerializeField] private float _hammerReturnSpeed = 12f;

        private float _swingProgress;
        private Material _runtimeBladeMat;

        private void Awake()
        {
            if (bladeRenderer != null)
            {
                _runtimeBladeMat = bladeRenderer.material;
            }
        }

        public void UpdateSwordAppearance(Sword sword, bool frenzyActive)
        {
            if (bladeRenderer == null) return;
            bool hasSword = sword != null;
            bladeRenderer.gameObject.SetActive(hasSword);
            if (!hasSword)
            {
                if (swordGlowLight != null) swordGlowLight.intensity = 0f;
                return;
            }

            Color emissionColor;
            float intensity;

            if (frenzyActive)
            {
                emissionColor = new Color(1.0f, 0.82f, 0.18f);
                intensity = 3.2f;
            }
            else if (sword.PreheatLeft > 0)
            {
                emissionColor = new Color(1.0f, 0.38f, 0.08f);
                intensity = 2.4f;
            }
            else if (sword.Level >= 30)
            {
                emissionColor = new Color(1.0f, 0.90f, 0.25f);
                intensity = 3.5f;
            }
            else if (sword.Level >= 20)
            {
                emissionColor = new Color(0.95f, 0.28f, 0.55f);
                intensity = 2.2f;
            }
            else if (sword.Level >= 10)
            {
                emissionColor = new Color(0.68f, 0.38f, 1.0f);
                intensity = 1.6f;
            }
            else if (sword.Level >= 4)
            {
                emissionColor = new Color(0.22f, 0.72f, 1.0f);
                intensity = 1.1f;
            }
            else
            {
                emissionColor = new Color(0.35f, 0.38f, 0.42f);
                intensity = 0.25f + sword.Level * 0.15f;
            }

            if (_runtimeBladeMat == null) _runtimeBladeMat = bladeRenderer.material;
            if (_runtimeBladeMat != null)
            {
                _runtimeBladeMat.EnableKeyword("_EMISSION");
                _runtimeBladeMat.SetColor("_EmissionColor", emissionColor * intensity);
            }

            if (swordGlowLight != null)
            {
                swordGlowLight.color = emissionColor;
                swordGlowLight.intensity = intensity * 1.1f;
            }
        }

        public void PlayHammerStrike(StrikeOutcome outcome)
        {
            _swingProgress = 1f;
            if (sparkParticles != null)
            {
                var main = sparkParticles.main;
                if (outcome == StrikeOutcome.GreatSuccess)
                    main.startColor = new Color(1f, 0.88f, 0.22f);
                else if (outcome == StrikeOutcome.Destroy || outcome == StrikeOutcome.PendingShatter)
                    main.startColor = new Color(1f, 0.22f, 0.22f);
                else if (outcome == StrikeOutcome.Success)
                    main.startColor = new Color(0.35f, 0.82f, 1f);
                else
                    main.startColor = new Color(1f, 0.58f, 0.18f);

                int count = outcome == StrikeOutcome.GreatSuccess ? 32 : (outcome == StrikeOutcome.Destroy ? 40 : 18);
                sparkParticles.Emit(count);
            }
        }

        private void Update()
        {
            if (hammerPivot == null) return;
            if (_swingProgress > 0f)
            {
                _swingProgress = Mathf.Max(0f, _swingProgress - Time.deltaTime * _hammerReturnSpeed);
                float angle = Mathf.Lerp(_hammerRestAngle, _hammerHitAngle, Mathf.Sin(_swingProgress * Mathf.PI));
                hammerPivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
            }
            else
            {
                hammerPivot.localRotation = Quaternion.Euler(_hammerRestAngle, 0f, 0f);
            }
        }
    }
}
