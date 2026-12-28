using System.Collections.Generic;
using UnityEngine;

namespace ForgeTax.Workshop
{
    // Base values stay immutable. WorkshopLit applies the selected finish to existing and new meshes.
    internal readonly struct MatSpec
    {
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>(8);
        private readonly Color _albedo, _emission;
        private readonly string _texPrefix;
        private readonly float _metallic, _smoothness, _bumpScale;

        public MatSpec(Color albedo, string texPrefix, float metallic, float smoothness, Color emission, float bumpScale)
        {
            _albedo = albedo;
            _texPrefix = texPrefix;
            _metallic = metallic;
            _smoothness = smoothness;
            _emission = emission;
            _bumpScale = bumpScale;
        }

        public static void RegisterNormals(Texture2D[] normals)
        {
            if (normals == null) return;
            foreach (var normal in normals)
                if (normal != null) Textures[normal.name] = normal;
        }

        public Material Create(string name, float gain = 1f)
        {
            var shader = Shader.Find("ForgeTax/WorkshopLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", _albedo);
            if (material.HasProperty("_Color")) material.SetColor("_Color", _albedo);
            if (material.HasProperty("_AlbedoGain")) material.SetFloat("_AlbedoGain", gain);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", _metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", _smoothness);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", _bumpScale);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", _emission);
            }
            if (!string.IsNullOrEmpty(_texPrefix))
            {
                string key = _texPrefix + "_albedo";
                if (!Textures.TryGetValue(key, out var albedo) || albedo == null)
                {
                    albedo = Resources.Load<Texture2D>("RelicTex/" + key);
                    Textures[key] = albedo;
                }
                if (albedo != null && material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedo);
                if (Textures.TryGetValue(_texPrefix + "_normal", out var normal) && material.HasProperty("_BumpMap"))
                    material.SetTexture("_BumpMap", normal);
            }
            return material;
        }
    }
}
