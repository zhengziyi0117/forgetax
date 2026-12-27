using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    public struct BlacksmithArchetype
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly Color Accent;
        public readonly float Scale;
        public readonly float ShoulderX;
        public readonly float HipX;

        public BlacksmithArchetype(string id, string displayName, Color accent, float scale, float shoulderX, float hipX)
        {
            Id = id;
            DisplayName = displayName;
            Accent = accent;
            Scale = scale;
            ShoulderX = shoulderX;
            HipX = hipX;
        }
    }

    /// <summary>
    /// Shared runtime library for the 4 distinct sculpted, articulated 3D Co-op Blacksmith characters
    /// under Resources/Models/Characters/&lt;id&gt;/{torso,head,arm_l,arm_r,hammer,leg_l,leg_r}.obj.
    /// Uses cached ForgeTax/WorkshopLit PBR materials (zero per-instance material leaks).
    /// </summary>
    public static class BlacksmithModelLibrary
    {
        public static readonly BlacksmithArchetype[] Archetypes =
        {
            new BlacksmithArchetype("smith_ember_master",     "赤焰老铁匠", new Color(0.95f, 0.65f, 0.22f, 1f), 1.04f, 0.36f, 0.145f),
            new BlacksmithArchetype("smith_quench_warden",    "淬火女匠",   new Color(0.28f, 0.80f, 0.96f, 1f), 0.98f, 0.28f, 0.125f),
            new BlacksmithArchetype("smith_jade_artificer",   "翠玉机巧匠", new Color(0.32f, 0.86f, 0.56f, 1f), 1.00f, 0.31f, 0.135f),
            new BlacksmithArchetype("smith_arcane_runesmith", "秘纹龙匠",   new Color(0.78f, 0.52f, 0.98f, 1f), 1.06f, 0.37f, 0.150f),
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private struct MatSpec
        {
            public readonly Color Albedo;
            public readonly string TexPrefix;
            public readonly float Metallic;
            public readonly float Smoothness;
            public readonly Color Emission;
            public readonly float BumpScale;

            public MatSpec(Color albedo, string texPrefix, float metallic, float smoothness, Color emission, float bumpScale = 0.45f)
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
            { "skin",         new MatSpec(new Color(0.86f, 0.66f, 0.52f), "",      0.00f, 0.22f, Color.black, 0.0f) },
            { "beard_red",    new MatSpec(new Color(0.56f, 0.24f, 0.12f), "wood",  0.00f, 0.16f, Color.black, 0.5f) },
            { "hair_dark",    new MatSpec(new Color(0.16f, 0.13f, 0.12f), "wood",  0.02f, 0.28f, Color.black, 0.4f) },
            { "iron",         new MatSpec(new Color(0.50f, 0.53f, 0.58f), "metal", 0.78f, 0.46f, Color.black, 0.50f) },
            { "dark_iron",    new MatSpec(new Color(0.28f, 0.30f, 0.35f), "metal", 0.72f, 0.38f, Color.black, 0.60f) },
            { "obsidian",     new MatSpec(new Color(0.18f, 0.14f, 0.24f), "slate", 0.65f, 0.64f, new Color(0.05f, 0.02f, 0.08f), 0.35f) },
            { "silver",       new MatSpec(new Color(0.88f, 0.92f, 0.98f), "metal", 0.90f, 0.68f, Color.black, 0.25f) },
            { "brass",        new MatSpec(new Color(0.88f, 0.68f, 0.30f), "metal", 0.86f, 0.52f, Color.black, 0.35f) },
            { "gold",         new MatSpec(new Color(1.00f, 0.82f, 0.32f), "metal", 0.92f, 0.64f, new Color(0.08f, 0.05f, 0f), 0.25f) },
            { "leather",      new MatSpec(new Color(0.44f, 0.27f, 0.15f), "wood",  0.02f, 0.24f, Color.black, 0.55f) },
            { "dark_leather", new MatSpec(new Color(0.26f, 0.15f, 0.10f), "wood",  0.02f, 0.20f, Color.black, 0.60f) },
            { "wood",         new MatSpec(new Color(0.50f, 0.33f, 0.18f), "wood",  0.00f, 0.20f, Color.black, 0.65f) },
            { "cloth_teal",   new MatSpec(new Color(0.18f, 0.46f, 0.50f), "slate", 0.04f, 0.26f, Color.black, 0.45f) },
            { "cloth_jade",   new MatSpec(new Color(0.18f, 0.48f, 0.32f), "slate", 0.04f, 0.26f, Color.black, 0.45f) },
            { "cloth_violet", new MatSpec(new Color(0.38f, 0.18f, 0.50f), "slate", 0.05f, 0.28f, Color.black, 0.45f) },
            { "glow_ember",   new MatSpec(new Color(1.00f, 0.56f, 0.16f), "metal", 0.10f, 0.72f, new Color(1.00f, 0.48f, 0.12f) * 1.85f, 0.1f) },
            { "glow_cyan",    new MatSpec(new Color(0.32f, 0.90f, 1.00f), "metal", 0.10f, 0.78f, new Color(0.22f, 0.80f, 1.00f) * 1.85f, 0.1f) },
            { "glow_emerald", new MatSpec(new Color(0.28f, 0.96f, 0.54f), "metal", 0.10f, 0.76f, new Color(0.20f, 0.88f, 0.44f) * 1.80f, 0.1f) },
            { "glow_arcane",  new MatSpec(new Color(0.78f, 0.36f, 1.00f), "metal", 0.10f, 0.78f, new Color(0.68f, 0.26f, 1.00f) * 1.95f, 0.1f) },
        };

        private static readonly string[] OrderedKeys =
        {
            "glow_emerald", "glow_arcane", "glow_ember", "glow_cyan",
            "cloth_violet", "cloth_teal", "cloth_jade",
            "dark_leather", "dark_iron", "beard_red", "hair_dark",
            "obsidian", "leather", "silver", "brass", "gold", "iron", "wood", "skin"
        };

        private static readonly Dictionary<string, GameObject> PartCache = new Dictionary<string, GameObject>(32);
        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>(24);
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(8);
        private static bool _highQuality = true;

        public static BlacksmithArchetype GetArchetype(int slot)
        {
            if (slot < 0) slot = 0;
            return Archetypes[slot % Archetypes.Length];
        }

        public static void ApplyVisualProfile(bool highQuality)
        {
            _highQuality = highQuality;
            foreach (var kv in MaterialCache)
            {
                if (kv.Value == null) continue;
                if (!Specs.TryGetValue(kv.Key, out MatSpec spec)) spec = Specs["iron"];
                ApplySpec(kv.Value, spec, highQuality);
            }
        }

        private static void ApplySpec(Material m, MatSpec spec, bool highQuality)
        {
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, highQuality ? Mathf.Clamp01(spec.Metallic + 0.06f) : spec.Metallic);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, highQuality ? Mathf.Clamp01(spec.Smoothness + 0.12f) : spec.Smoothness);
            if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, highQuality ? Mathf.Clamp(spec.BumpScale + 0.18f, 0f, 1.2f) : spec.BumpScale);
        }

        public static GameObject InstantiatePart(string archetypeId, string partName, Transform parent)
        {
            string resPath = $"Models/Characters/{archetypeId}/{partName}";
            if (!PartCache.TryGetValue(resPath, out GameObject prefab) || prefab == null)
            {
                prefab = Resources.Load<GameObject>(resPath);
                if (prefab != null) PartCache[resPath] = prefab;
            }
            if (prefab == null) return null;

            GameObject inst = Object.Instantiate(prefab, parent, false);
            inst.name = $"{archetypeId}_{partName}";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                string key = MatchMatKey(r);
                r.sharedMaterial = GetOrCreateMaterial(key);
                r.shadowCastingMode = _highQuality
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var col in r.GetComponents<Collider>()) col.enabled = false;
            }
            return inst;
        }

        private static string MatchMatKey(Renderer r)
        {
            string raw = (r.gameObject.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "")).ToLowerInvariant();
            int marker = raw.IndexOf("__mat_");
            if (marker >= 0)
            {
                string tail = raw.Substring(marker + 6);
                for (int i = 0; i < OrderedKeys.Length; i++)
                {
                    if (tail.StartsWith(OrderedKeys[i])) return OrderedKeys[i];
                }
            }
            for (int i = 0; i < OrderedKeys.Length; i++)
            {
                if (raw.Contains(OrderedKeys[i])) return OrderedKeys[i];
            }
            return "iron";
        }

        private static Material GetOrCreateMaterial(string key)
        {
            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null) return cached;
            if (!Specs.TryGetValue(key, out MatSpec spec)) spec = Specs["iron"];

            Shader sh = Shader.Find("ForgeTax/WorkshopLit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");

            Material m = new Material(sh) { name = "Mat_Blacksmith_" + key, hideFlags = HideFlags.DontSave };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, spec.Albedo);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, spec.Albedo);
            ApplySpec(m, spec, _highQuality);

            if (!string.IsNullOrEmpty(spec.TexPrefix))
            {
                Texture2D albedo = LoadTex(spec.TexPrefix + "_albedo");
                if (albedo != null && m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, albedo);
                Texture2D normal = LoadTex(spec.TexPrefix + "_normal");
                if (normal != null && m.HasProperty(BumpMapId)) m.SetTexture(BumpMapId, normal);
            }

            if (m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, spec.Emission);
            }

            MaterialCache[key] = m;
            return m;
        }

        private static Texture2D LoadTex(string name)
        {
            if (TextureCache.TryGetValue(name, out Texture2D cached) && cached != null) return cached;
            Texture2D tex = Resources.Load<Texture2D>("RelicTex/" + name);
            if (tex != null) TextureCache[name] = tex;
            return tex;
        }
    }
}
