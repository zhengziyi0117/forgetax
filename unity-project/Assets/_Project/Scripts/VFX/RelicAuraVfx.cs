using UnityEngine;

namespace ForgeTax.VFX
{
    /// <summary>
    /// Subtle golden/arcane dust motes + soft rim-glow for West Wall relic shelf
    /// (matches luminous shelf look in docs/original_refs/ref_04_relic.jpg).
    /// </summary>
    public sealed class RelicAuraVfx : MonoBehaviour
    {
        public Transform[] auraSlots;
        public Color auraColor = new Color(1f, 0.88f, 0.45f, 1f);
        public Color arcaneTint = new Color(0.72f, 0.45f, 1f, 1f);

        [SerializeField] private float _rimPulseSpeed = 1.3f;
        [SerializeField] private float _lightIntensity = 0.55f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private ParticleSystem[] _dust;
        private Light _sharedRimLight;
        private Renderer[] _glowRenderers;
        private Color[] _baseEmission;
        private bool _emissionKeywordsArmed;
        private float _lastWrittenPulse = -1f;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            ForgeVfxAssets.Init();
            CollectSlots();
            BuildAura();
        }

        private void CollectSlots()
        {
            if (auraSlots != null && auraSlots.Length > 0) return;

            var list = new System.Collections.Generic.List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("StarterRelicPedestal_") || n.StartsWith("RelicPad_") || n.Contains("RelicVisual"))
                    list.Add(t);
            }
            // Prefer pedestals (actual relics) over empty pads.
            var pedestals = list.FindAll(t => t.name.StartsWith("StarterRelicPedestal_"));
            auraSlots = pedestals.Count > 0 ? pedestals.ToArray() : list.ToArray();
        }

        private void BuildAura()
        {
            if (auraSlots == null || auraSlots.Length == 0)
            {
                // Ambient shelf dust even without slots.
                var dust = ForgeParticleBuilder.CreateDustAura("RelicShelf_ArcaneDust", transform);
                dust.transform.localPosition = new Vector3(0f, 1.1f, 0f);
                _dust = new[] { dust };
                return;
            }

            _dust = new ParticleSystem[auraSlots.Length];
            var renderers = new System.Collections.Generic.List<Renderer>();
            Vector3 avgPos = Vector3.zero;
            int activeCount = 0;

            for (int i = 0; i < auraSlots.Length; i++)
            {
                Transform slot = auraSlots[i];
                if (slot == null) continue;

                // Only light upper-shelf feel — keep tasteful, not neon.
                bool luminous = i < Mathf.Max(1, auraSlots.Length / 2) || slot.name.Contains("Pedestal");
                if (!luminous) continue;

                _dust[i] = ForgeParticleBuilder.CreateDustAura("RelicAura_Dust_" + i, slot);
                _dust[i].transform.localPosition = new Vector3(0f, 0.35f, 0f);
                var main = _dust[i].main;
                main.startColor = Color.Lerp(auraColor, arcaneTint, (i % 3) / 2f);

                avgPos += slot.position;
                activeCount++;

                foreach (var r in slot.GetComponentsInChildren<Renderer>(true))
                    renderers.Add(r);
            }

            // Single shared shelf rim light instead of N per-pedestal point lights (keeps URP 4-pixel-light budget safe on WebGL2)
            if (activeCount > 0)
            {
                var lightGo = new GameObject("RelicAura_SharedRimLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.position = (avgPos / activeCount) + new Vector3(0f, 0.4f, -0.18f);
                _sharedRimLight = lightGo.AddComponent<Light>();
                _sharedRimLight.type = LightType.Point;
                _sharedRimLight.range = 2.4f;
                _sharedRimLight.intensity = _lightIntensity;
                _sharedRimLight.color = Color.Lerp(auraColor, Color.white, 0.35f);
                _sharedRimLight.shadows = LightShadows.None;
            }

            // Keep only emission-capable renderers so Update never re-checks material properties.
            var emissionCapable = new System.Collections.Generic.List<Renderer>(renderers.Count);
            var bases = new System.Collections.Generic.List<Color>(renderers.Count);
            for (int i = 0; i < renderers.Count; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material shared = r.sharedMaterial;
                if (shared == null || !shared.HasProperty(EmissionColorId)) continue;
                emissionCapable.Add(r);
                bases.Add(shared.GetColor(EmissionColorId));
            }
            _glowRenderers = emissionCapable.ToArray();
            _baseEmission = bases.ToArray();
        }

        private void Update()
        {
            bool anyActive = false;
            if (auraSlots != null)
            {
                for (int i = 0; i < auraSlots.Length; i++)
                {
                    if (auraSlots[i] != null && auraSlots[i].gameObject.activeInHierarchy)
                    {
                        anyActive = true;
                        break;
                    }
                }
            }
            if (!anyActive)
            {
                if (_sharedRimLight != null && _sharedRimLight.enabled) _sharedRimLight.enabled = false;
                return;
            }

            if (_sharedRimLight != null && !_sharedRimLight.enabled) _sharedRimLight.enabled = true;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * _rimPulseSpeed);
            if (_sharedRimLight != null)
            {
                _sharedRimLight.intensity = _lightIntensity * pulse;
            }

            if (_glowRenderers == null || _glowRenderers.Length == 0) return;
            // Throttle MPB writes — rim pulse is slow; skip sub-pixel intensity changes.
            if (Mathf.Abs(pulse - _lastWrittenPulse) < 0.012f) return;
            _lastWrittenPulse = pulse;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (!_emissionKeywordsArmed)
            {
                for (int i = 0; i < _glowRenderers.Length; i++)
                {
                    Renderer r = _glowRenderers[i];
                    if (r == null) continue;
                    Material shared = r.sharedMaterial;
                    if (shared != null) shared.EnableKeyword("_EMISSION");
                }
                _emissionKeywordsArmed = true;
            }

            Color emit = Color.Lerp(auraColor, arcaneTint, 0.25f + 0.25f * Mathf.Sin(Time.time * 0.7f)) * (0.28f * pulse);
            for (int i = 0; i < _glowRenderers.Length; i++)
            {
                Renderer r = _glowRenderers[i];
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                Color baseEmit = _baseEmission != null && i < _baseEmission.Length ? _baseEmission[i] : Color.black;
                // Preserve any existing per-renderer MPB values (tint/color); only overwrite emission.
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColorId, baseEmit + emit);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
