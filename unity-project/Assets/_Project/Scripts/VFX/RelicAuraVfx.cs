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

        private ParticleSystem[] _dust;
        private Light[] _rimLights;
        private Renderer[] _glowRenderers;

        private void Awake()
        {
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
            _rimLights = new Light[auraSlots.Length];
            var renderers = new System.Collections.Generic.List<Renderer>();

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

                var lightGo = new GameObject("RelicAura_RimLight_" + i);
                lightGo.transform.SetParent(slot, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.4f, -0.15f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 1.4f;
                light.intensity = _lightIntensity;
                light.color = Color.Lerp(auraColor, Color.white, 0.35f);
                light.shadows = LightShadows.None;
                _rimLights[i] = light;

                foreach (var r in slot.GetComponentsInChildren<Renderer>(true))
                    renderers.Add(r);
            }
            _glowRenderers = renderers.ToArray();
        }

        private void Update()
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * _rimPulseSpeed);
            if (_rimLights != null)
            {
                for (int i = 0; i < _rimLights.Length; i++)
                {
                    if (_rimLights[i] == null) continue;
                    _rimLights[i].intensity = _lightIntensity * pulse;
                }
            }

            if (_glowRenderers == null) return;
            Color emit = Color.Lerp(auraColor, arcaneTint, 0.25f + 0.25f * Mathf.Sin(Time.time * 0.7f)) * (0.35f * pulse);
            for (int i = 0; i < _glowRenderers.Length; i++)
            {
                if (_glowRenderers[i] == null) continue;
                var mat = _glowRenderers[i].material;
                if (mat == null || !mat.HasProperty("_EmissionColor")) continue;
                mat.EnableKeyword("_EMISSION");
                // Soft additive rim — don't blow out sculpted relic albedo.
                Color current = mat.GetColor("_EmissionColor");
                mat.SetColor("_EmissionColor", Color.Lerp(current, emit, 0.15f));
            }
        }
    }
}
