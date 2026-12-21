using UnityEngine;

namespace ForgeTax.VFX
{
    /// <summary>
    /// Layered furnace fire: coal glow material pulse, rising embers, Perlin-flicker heat light.
    /// Replaces the flat glowing-blob look of Mat_FurnaceEmbers.
    /// </summary>
    public sealed class FurnaceVfxController : MonoBehaviour
    {
        [Header("Optional overrides")]
        public Light furnaceLight;
        public Renderer[] coalRenderers;
        public Transform emberOrigin;

        [SerializeField] private float _baseIntensity = 6.5f;
        [SerializeField] private float _flickerAmount = 0.28f;
        [SerializeField] private float _flickerSpeed = 2.1f;

        private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int FlickerAmountId = Shader.PropertyToID("_FlickerAmount");

        private ParticleSystem _embers;
        private Material _coalMatInstance;
        private float _noiseSeed;

        private void Awake()
        {
            ForgeVfxAssets.Init();
            _noiseSeed = Random.Range(0f, 100f);
            ResolveRefs();
            ApplyCoalMaterial();
            if (_embers == null)
            {
                Transform parent = emberOrigin != null ? emberOrigin : transform;
                _embers = ForgeParticleBuilder.CreateLoopingEmbers("Furnace_RisingEmbers", parent);
                if (emberOrigin == null)
                    _embers.transform.localPosition = new Vector3(0.55f, 0.95f, 0f);
            }
        }

        private void OnDestroy()
        {
            if (_coalMatInstance != null)
            {
                Destroy(_coalMatInstance);
                _coalMatInstance = null;
            }
        }

        private void ResolveRefs()
        {
            if (furnaceLight == null)
            {
                var t = transform.Find("Furnace_WarmLight");
                if (t == null)
                {
                    var found = GameObject.Find("Furnace_WarmLight");
                    if (found != null) furnaceLight = found.GetComponent<Light>();
                }
                else furnaceLight = t.GetComponent<Light>();
            }

            if (coalRenderers == null || coalRenderers.Length == 0)
            {
                var coals = new System.Collections.Generic.List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    string n = r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("ember") || n.Contains("coal") || n.Contains("mouth"))
                        coals.Add(r);
                }
                coalRenderers = coals.ToArray();
            }

            if (emberOrigin == null)
            {
                var mouth = transform.Find("Furnace/Placeholder/Furnace_MouthEmbers")
                    ?? transform.Find("Furnace_MouthEmbers");
                // CreateAnchorRoot nests under AssetSwapAnchor — search broadly.
                if (mouth == null)
                {
                    foreach (var t in GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.Contains("MouthEmbers"))
                        {
                            emberOrigin = t;
                            break;
                        }
                        if (emberOrigin == null && t.name == "Furnace")
                        {
                            emberOrigin = t;
                        }
                    }
                }
                else emberOrigin = mouth;
            }
        }

        private void ApplyCoalMaterial()
        {
            if (coalRenderers == null) return;
            _coalMatInstance = new Material(ForgeVfxAssets.CoalGlow) { name = "Mat_Runtime_CoalGlow" };
            if (_coalMatInstance.HasProperty(FlickerAmountId))
                _coalMatInstance.SetFloat(FlickerAmountId, _flickerAmount);
            for (int i = 0; i < coalRenderers.Length; i++)
            {
                if (coalRenderers[i] == null) continue;
                coalRenderers[i].sharedMaterial = _coalMatInstance;
            }
        }

        private void Update()
        {
            float t = Time.time * _flickerSpeed + _noiseSeed;
            // Smooth layered Perlin — closer to real fire than raw Sin.
            float n =
                Mathf.PerlinNoise(t * 0.37f, _noiseSeed) * 0.55f +
                Mathf.PerlinNoise(t * 0.91f, _noiseSeed + 12.3f) * 0.30f +
                Mathf.PerlinNoise(t * 1.7f, _noiseSeed + 40.1f) * 0.15f;
            float flicker = Mathf.Lerp(1f - _flickerAmount, 1f + _flickerAmount, n);

            if (furnaceLight != null)
            {
                furnaceLight.color = Color.Lerp(
                    new Color(1f, 0.32f, 0.08f),
                    new Color(1f, 0.55f, 0.18f),
                    n);
                furnaceLight.intensity = _baseIntensity * flicker;
            }

            if (_coalMatInstance != null)
            {
                if (_coalMatInstance.HasProperty(EmissionStrengthId))
                    _coalMatInstance.SetFloat(EmissionStrengthId, 2.2f * flicker);
                if (_coalMatInstance.HasProperty(EmissionColorId))
                    _coalMatInstance.SetColor(EmissionColorId, new Color(1f, 0.38f, 0.08f) * (2.0f * flicker));
            }
        }
    }
}
