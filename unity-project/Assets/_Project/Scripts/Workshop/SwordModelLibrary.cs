using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Shared runtime library for all 78 sculpted multi-material 3D sword models under
    /// Resources/Models/Swords/&lt;id&gt;.obj (canonical frame: +X blade tip, -X grip/pommel,
    /// Y thickness, Z blade/guard width — matching Models/Sword.obj).
    /// Binds cached ForgeTax/WorkshopLit PBR materials (zero per-instance material leaks)
    /// and drives preheat / frenzy / great-success rainbow / tier glow via MaterialPropertyBlock.
    /// </summary>
    public static class SwordModelLibrary
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int AlbedoGainId = Shader.PropertyToID("_AlbedoGain");

        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>(80);
        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>(32);
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(8);
        public static bool HighQualityMaterials { get; private set; }

        public static void ApplyVisualProfile(bool highQuality)
        {
            HighQualityMaterials = highQuality;
            foreach (var kv in MaterialCache)
            {
                if (kv.Value == null) continue;
                if (!Specs.TryGetValue(kv.Key, out MatSpec spec)) spec = Specs["iron"];
                ApplySpecToMaterial(kv.Value, spec, highQuality);
            }
        }

        private static void ApplySpecToMaterial(Material m, MatSpec spec, bool highQuality)
        {
            float metallic = highQuality ? Mathf.Clamp01(spec.Metallic + 0.08f) : spec.Metallic;
            float smooth = highQuality ? Mathf.Clamp01(spec.Smoothness + 0.14f) : spec.Smoothness;
            float bump = highQuality ? Mathf.Clamp(spec.BumpScale + 0.22f, 0.1f, 1.3f) : spec.BumpScale;
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metallic);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smooth);
            if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, bump);
        }

        private struct MatSpec
        {
            public readonly Color Albedo;
            public readonly string TexPrefix;
            public readonly float Metallic;
            public readonly float Smoothness;
            public readonly Color Emission;
            public readonly float BumpScale;

            public MatSpec(Color albedo, string texPrefix, float metallic, float smoothness, Color emission, float bumpScale = 0.55f)
            {
                Albedo = albedo;
                TexPrefix = texPrefix;
                Metallic = metallic;
                Smoothness = smoothness;
                Emission = emission;
                BumpScale = bumpScale;
            }
        }

        private static readonly Dictionary<string, MatSpec> Specs = new Dictionary<string, MatSpec>
        {
            { "steel",        new MatSpec(new Color(0.76f, 0.80f, 0.86f), "metal", 0.84f, 0.56f, Color.black, 0.35f) },
            { "silver",       new MatSpec(new Color(0.92f, 0.95f, 1.00f), "metal", 0.90f, 0.68f, Color.black, 0.25f) },
            { "iron",         new MatSpec(new Color(0.54f, 0.57f, 0.62f), "metal", 0.72f, 0.40f, Color.black, 0.55f) },
            { "dark_iron",    new MatSpec(new Color(0.30f, 0.32f, 0.37f), "metal", 0.68f, 0.34f, Color.black, 0.65f) },
            { "rust",         new MatSpec(new Color(0.58f, 0.32f, 0.18f), "brick", 0.30f, 0.22f, Color.black, 0.75f) },
            { "brass",        new MatSpec(new Color(0.88f, 0.70f, 0.30f), "metal", 0.86f, 0.50f, Color.black, 0.35f) },
            { "gold",         new MatSpec(new Color(1.00f, 0.84f, 0.34f), "metal", 0.92f, 0.64f, new Color(0.10f, 0.07f, 0f), 0.25f) },
            { "grip",         new MatSpec(new Color(0.32f, 0.20f, 0.13f), "wood",  0.02f, 0.22f, Color.black, 0.65f) },
            { "wrap_red",     new MatSpec(new Color(0.58f, 0.16f, 0.14f), "wood",  0.02f, 0.26f, Color.black, 0.60f) },
            { "wood",         new MatSpec(new Color(0.48f, 0.32f, 0.18f), "wood",  0.00f, 0.20f, Color.black, 0.70f) },
            { "dark_wood",    new MatSpec(new Color(0.26f, 0.17f, 0.11f), "wood",  0.00f, 0.18f, Color.black, 0.75f) },
            { "stone",        new MatSpec(new Color(0.56f, 0.55f, 0.53f), "brick", 0.05f, 0.20f, Color.black, 0.80f) },
            { "bone",         new MatSpec(new Color(0.86f, 0.81f, 0.68f), "slate", 0.04f, 0.36f, Color.black, 0.40f) },
            { "ivory",        new MatSpec(new Color(0.92f, 0.88f, 0.78f), "slate", 0.05f, 0.44f, Color.black, 0.30f) },
            { "coral",        new MatSpec(new Color(0.92f, 0.40f, 0.34f), "brick", 0.04f, 0.38f, new Color(0.10f, 0.02f, 0.01f), 0.50f) },
            { "teal",         new MatSpec(new Color(0.20f, 0.62f, 0.66f), "slate", 0.18f, 0.46f, new Color(0.02f, 0.06f, 0.07f), 0.35f) },
            { "fish",         new MatSpec(new Color(0.46f, 0.58f, 0.72f), "slate", 0.32f, 0.50f, Color.black, 0.35f) },
            { "green",        new MatSpec(new Color(0.26f, 0.56f, 0.24f), "wood",  0.00f, 0.24f, new Color(0.02f, 0.06f, 0.02f), 0.50f) },
            { "glow_gold",    new MatSpec(new Color(1.00f, 0.85f, 0.35f), "metal", 0.15f, 0.72f, new Color(1.00f, 0.72f, 0.16f) * 1.6f, 0.15f) },
            { "glow_cyan",    new MatSpec(new Color(0.35f, 0.90f, 1.00f), "metal", 0.10f, 0.78f, new Color(0.22f, 0.78f, 1.00f) * 1.7f, 0.15f) },
            { "glow_crimson", new MatSpec(new Color(1.00f, 0.22f, 0.16f), "metal", 0.10f, 0.74f, new Color(1.00f, 0.18f, 0.10f) * 1.8f, 0.15f) },
            { "glow_arcane",  new MatSpec(new Color(0.76f, 0.38f, 1.00f), "metal", 0.10f, 0.78f, new Color(0.68f, 0.26f, 1.00f) * 1.8f, 0.15f) },
            { "glow_emerald", new MatSpec(new Color(0.28f, 0.96f, 0.54f), "metal", 0.10f, 0.76f, new Color(0.20f, 0.88f, 0.44f) * 1.6f, 0.15f) },
            { "glow_ember",   new MatSpec(new Color(1.00f, 0.48f, 0.12f), "metal", 0.10f, 0.68f, new Color(1.00f, 0.38f, 0.08f) * 1.9f, 0.15f) },
            { "glow_soul",    new MatSpec(new Color(0.52f, 0.98f, 0.82f), "metal", 0.10f, 0.76f, new Color(0.38f, 0.92f, 0.74f) * 1.6f, 0.15f) },
        };

        public static string ResolveFormId(Sword sword)
        {
            if (sword == null) return "worn_sword";
            var form = sword.GetCurrentForm();
            return (form != null && !string.IsNullOrEmpty(form.Id)) ? form.Id : "worn_sword";
        }

        public static GameObject LoadPrefab(string formId)
        {
            string key = string.IsNullOrEmpty(formId) ? "worn_sword" : formId;
            if (PrefabCache.TryGetValue(key, out GameObject cached) && cached != null)
                return cached;

            GameObject prefab = Resources.Load<GameObject>("Models/Swords/" + key);
            if (prefab == null && key != "worn_sword")
            {
                prefab = Resources.Load<GameObject>("Models/Swords/worn_sword");
            }
            if (prefab != null) PrefabCache[key] = prefab;
            return prefab;
        }

        public static GameObject InstantiateSwordModel(string formId, Transform parent, out Renderer[] renderers)
        {
            GameObject prefab = LoadPrefab(formId);
            if (prefab == null)
            {
                renderers = new Renderer[0];
                return null;
            }

            GameObject inst = Object.Instantiate(prefab, parent, false);
            inst.name = "Sword3D_" + (string.IsNullOrEmpty(formId) ? "worn_sword" : formId);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Renderer[] found = inst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < found.Length; i++)
            {
                Renderer r = found[i];
                if (r == null) continue;
                r.sharedMaterial = GetMaterialForPart(r);
                r.shadowCastingMode = HighQualityMaterials
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var col in r.GetComponents<Collider>())
                {
                    col.enabled = false;
                }
            }
            renderers = found;
            return inst;
        }

        private static string MatchMatKey(Renderer r)
        {
            string raw = (r.gameObject.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
            // Match longest/most-specific keys first (e.g. dark_iron before iron, glow_gold before gold)
            string[] orderedKeys =
            {
                "glow_emerald", "glow_crimson", "glow_arcane", "glow_ember", "glow_gold", "glow_cyan", "glow_soul",
                "dark_iron", "dark_wood", "wrap_red",
                "silver", "steel", "brass", "gold", "iron", "rust",
                "wood", "grip", "stone", "ivory", "bone", "coral", "teal", "fish", "green"
            };
            for (int i = 0; i < orderedKeys.Length; i++)
            {
                if (raw.Contains(orderedKeys[i])) return orderedKeys[i];
            }
            return "iron";
        }

        public static Material GetMaterialForPart(Renderer r)
        {
            string key = MatchMatKey(r);
            return GetOrCreateMaterial(key);
        }

        public static Material GetOrCreateMaterial(string key)
        {
            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            if (!Specs.TryGetValue(key, out MatSpec spec))
                spec = Specs["iron"];

            Shader sh = Shader.Find("ForgeTax/WorkshopLit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(sh) { name = "Mat_Sword3D_" + key, hideFlags = HideFlags.DontSave };

            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, spec.Albedo);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, spec.Albedo);
            if (m.HasProperty(AlbedoGainId)) m.SetFloat(AlbedoGainId, ResolveAlbedoGain(key));
            ApplySpecToMaterial(m, spec, HighQualityMaterials);

            Texture2D albedo = LoadRelicTex(spec.TexPrefix + "_albedo");
            if (albedo != null && m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, albedo);
            Texture2D normal = LoadRelicTex(spec.TexPrefix + "_normal");
            if (normal != null && m.HasProperty(BumpMapId))
            {
                m.SetTexture(BumpMapId, normal);
            }

            if (m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, spec.Emission);
            }

            MaterialCache[key] = m;
            return m;
        }

        private static float ResolveAlbedoGain(string key)
        {
            switch (key)
            {
                case "silver": return 1.85f;
                case "gold": return 1.80f;
                case "steel":
                case "brass": return 1.75f;
                case "iron":
                case "fish":
                case "bone":
                case "ivory": return 1.60f;
                case "dark_iron":
                case "dark_wood": return 1.38f;
                default:
                    if (key != null && key.StartsWith("glow_")) return 1.45f;
                    return 1.50f;
            }
        }

        private static Texture2D LoadRelicTex(string name)
        {
            if (TextureCache.TryGetValue(name, out Texture2D cached) && cached != null)
                return cached;
            Texture2D tex = Resources.Load<Texture2D>("RelicTex/" + name);
            if (tex != null) TextureCache[name] = tex;
            return tex;
        }

        /// <summary>
        /// Applies dynamic forge state (preheat ember, frenzy gold, great-success rainbow, or tier aura)
        /// via MaterialPropertyBlock on all sculpted child renderers without mutating shared materials.
        /// </summary>
        public static void ApplyForgeState(
            Renderer[] renderers,
            Sword sword,
            bool frenzyActive,
            bool rainbowActive,
            float rainbowTimer,
            MaterialPropertyBlock mpb,
            out Color glowColor,
            out float glowIntensity)
        {
            if (rainbowActive)
            {
                glowColor = Color.HSVToRGB(Mathf.Repeat(rainbowTimer * 2.2f, 1f), 0.90f, 1f);
                glowIntensity = 2.4f;
            }
            else if (frenzyActive)
            {
                glowColor = new Color(1.0f, 0.80f, 0.18f);
                glowIntensity = 1.65f;
            }
            else if (sword != null && sword.PreheatLeft > 0)
            {
                glowColor = new Color(1.0f, 0.38f, 0.08f);
                glowIntensity = 1.35f;
            }
            else if (sword != null && sword.PeakLevel >= 30)
            {
                glowColor = new Color(1.0f, 0.94f, 0.55f);
                glowIntensity = 1.45f;
            }
            else if (sword != null && sword.PeakLevel >= 20)
            {
                glowColor = new Color(1.0f, 0.76f, 0.22f);
                glowIntensity = 1.15f;
            }
            else if (sword != null && sword.PeakLevel >= 15)
            {
                glowColor = new Color(1.0f, 0.34f, 0.62f);
                glowIntensity = 0.90f;
            }
            else if (sword != null && sword.PeakLevel >= 12)
            {
                glowColor = new Color(0.72f, 0.40f, 1.0f);
                glowIntensity = 0.70f;
            }
            else if (sword != null && sword.PeakLevel >= 9)
            {
                glowColor = new Color(0.28f, 0.94f, 0.72f);
                glowIntensity = 0.50f;
            }
            else if (sword != null && sword.PeakLevel >= 6)
            {
                glowColor = new Color(0.26f, 0.76f, 1.0f);
                glowIntensity = 0.34f;
            }
            else if (sword != null && sword.PeakLevel >= 3)
            {
                glowColor = new Color(0.42f, 0.78f, 0.98f);
                glowIntensity = 0.20f;
            }
            else
            {
                glowColor = new Color(0.65f, 0.62f, 0.56f);
                glowIntensity = 0.08f;
            }

            if (renderers == null || mpb == null) return;
            Color addEmit = glowColor * glowIntensity;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material shared = r.sharedMaterial;
                if (shared == null || !shared.HasProperty(EmissionColorId)) continue;
                Color baseEmit = shared.GetColor(EmissionColorId);
                r.GetPropertyBlock(mpb);
                // Keep glowing gem/core parts brighter; apply readable heat/tier wash on non-blade wood/iron
                bool isGlowPart = shared.name.Contains("glow_");
                mpb.SetColor(EmissionColorId, isGlowPart ? baseEmit + addEmit * 0.95f : baseEmit + addEmit * 0.55f);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
