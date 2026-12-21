using UnityEngine;

namespace ForgeTax.VFX
{
    /// <summary>
    /// Loads VFX textures/materials, with procedural fallbacks so WeChat WebGL2
    /// never shows pink/magenta missing-shader boxes.
    /// </summary>
    public static class ForgeVfxAssets
    {
        private static Texture2D _softGlow;
        private static Texture2D _sparkStreak;
        private static Texture2D _emberSmoke;
        private static Material _additiveMat;
        private static Material _sparkStreakMat;
        private static Material _alphaMat;
        private static Material _coalMat;
        private static bool _ready;

        public static Texture2D SoftGlow { get { Init(); return _softGlow; } }
        public static Texture2D SparkStreak { get { Init(); return _sparkStreak; } }
        public static Texture2D EmberSmoke { get { Init(); return _emberSmoke; } }
        public static Material AdditiveParticle { get { Init(); return _additiveMat; } }
        public static Material SparkStreakParticle { get { Init(); return _sparkStreakMat; } }
        public static Material AlphaParticle { get { Init(); return _alphaMat; } }
        public static Material CoalGlow { get { Init(); return _coalMat; } }

        public static void Init()
        {
            if (_ready) return;

            _softGlow = LoadOrMake("VFX/soft_glow", MakeSoftGlow);
            _sparkStreak = LoadOrMake("VFX/spark_streak", MakeSparkStreak);
            _emberSmoke = LoadOrMake("VFX/ember_smoke", MakeEmberSmoke);

            Shader particleShader = Shader.Find("ForgeTax/VfxParticle");
            if (particleShader == null)
                particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null)
                particleShader = Shader.Find("Sprites/Default");

            _additiveMat = new Material(particleShader) { name = "Mat_ForgeVfx_Additive", hideFlags = HideFlags.DontSave };
            ApplyParticleMaterial(_additiveMat, _softGlow, additive: true);

            _sparkStreakMat = new Material(particleShader) { name = "Mat_ForgeVfx_SparkStreak", hideFlags = HideFlags.DontSave };
            ApplyParticleMaterial(_sparkStreakMat, _sparkStreak, additive: true);

            _alphaMat = new Material(particleShader) { name = "Mat_ForgeVfx_Alpha", hideFlags = HideFlags.DontSave };
            ApplyParticleMaterial(_alphaMat, _emberSmoke, additive: false);

            Shader coalShader = Shader.Find("ForgeTax/CoalGlow");
            if (coalShader == null)
                coalShader = Shader.Find("ForgeTax/WorkshopLit");
            if (coalShader == null)
                coalShader = Shader.Find("Universal Render Pipeline/Lit");
            _coalMat = new Material(coalShader) { name = "Mat_ForgeVfx_CoalGlow", hideFlags = HideFlags.DontSave };
            if (_coalMat.HasProperty("_BaseColor"))
                _coalMat.SetColor("_BaseColor", new Color(0.12f, 0.035f, 0.01f, 1f));
            if (_coalMat.HasProperty("_EmissionColor"))
                _coalMat.SetColor("_EmissionColor", new Color(1f, 0.38f, 0.08f) * 2.4f);
            if (_coalMat.HasProperty("_EmissionStrength"))
                _coalMat.SetFloat("_EmissionStrength", 2.6f);

            _ready = true;
        }

        private static void ApplyParticleMaterial(Material mat, Texture2D tex, bool additive)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BlendMode")) mat.SetFloat("_BlendMode", additive ? 0f : 1f);
            mat.renderQueue = 3000;
        }

        private static Texture2D LoadOrMake(string resourcesPath, System.Func<Texture2D> make)
        {
            var tex = Resources.Load<Texture2D>(resourcesPath);
            return tex != null ? tex : make();
        }

        private static Texture2D MakeSoftGlow()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Proc_SoftGlow",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[n * n];
            float cx = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cx) * (y - cx)) / (n * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                a = Mathf.Pow(a, 1.6f);
                pixels[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D MakeSparkStreak()
        {
            const int w = 64, h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Proc_SparkStreak",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs(x - cx) / (w * 0.5f);
                float ny = Mathf.Abs(y - cy) / (h * 0.5f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(nx, 1.35f)) * Mathf.Clamp01(1f - ny * ny * 2.2f), 0.85f);
                pixels[y * w + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D MakeEmberSmoke()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Proc_EmberSmoke",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[n * n];
            float cx = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)(n - 1);
                float v = y / (float)(n - 1);
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cx) * (y - cx)) / (n * 0.48f);
                float noise = Mathf.PerlinNoise(u * 4.2f, v * 4.2f);
                float edge = d + (noise - 0.5f) * 0.35f;
                float a = Mathf.Clamp01(1f - edge);
                a = a * a * (3f - 2f * a);
                a = Mathf.Pow(a, 1.3f);
                pixels[y * n + x] = new Color(Mathf.Min(1f, a * 1.1f), a * 0.86f, a * 0.7f, a);
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
