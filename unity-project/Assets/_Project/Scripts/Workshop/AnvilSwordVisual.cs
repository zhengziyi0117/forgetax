using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Shows the PeakLevel sword form as a painted sprite plane on the anvil
    /// (matching Steam ForgeTax diegetic 2D art), with grade glow and great-success rainbow.
    /// Falls back to mesh Resources/Swords/&lt;id&gt; if no sprite is found.
    /// </summary>
    public sealed class AnvilSwordVisual : MonoBehaviour
    {
        [Header("Scene References")]
        public Renderer bladeRenderer;
        public SpriteRenderer swordSprite;
        public Transform swordRoot;
        public Transform hammerPivot;
        public ParticleSystem sparkParticles;
        public Light swordGlowLight;
        [Tooltip("Optional additive rainbow gradient overlay on the sword (great success). Auto-created if null.")]
        public SpriteRenderer rainbowOverlay;
        [Tooltip("Optional world-space label shown on great success (GREAT / 2.5x). Auto-created if null.")]
        public TextMesh greatSuccessLabel;

        [Header("Form Meshes (optional fallback)")]
        public MeshFilter formMeshFilter;
        public List<Mesh> formMeshes = new List<Mesh>();
        public List<string> formMeshIds = new List<string>();

        [Header("Sprite layout (anvil broad-face)")]
        [SerializeField] private Vector3 _spriteLocalEuler = new Vector3(52f, 0f, -90f);
        [SerializeField] private float _spriteScale = 0.56f;

        [Header("Hammer Animation")]
        [SerializeField] private float _hammerRestAngle = 0f;
        [SerializeField] private float _hammerWindupAngle = -34f;
        [SerializeField] private float _hammerHitAngle = 32f;
        [SerializeField] private float _hammerSwingDuration = 0.24f;

        private float _swingTimer;
        private bool _swordVisibleOnAnvil = true;
        public int StrikeAnimationCount { get; private set; }
        public bool IsSwordVisibleOnAnvil => _swordVisibleOnAnvil;
        public bool IsHammerSwinging => _swingTimer > 0f;
        private Material _runtimeBladeMat;
        private Material _runtimeSpriteMat;
        private string _loadedFormId;
        private float _rainbowTimer;
        private bool _rainbowActive;
        private readonly Dictionary<string, Mesh> _meshById = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, Sprite> _spriteById = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Sprite> _rainbowSpriteById = new Dictionary<string, Sprite>();

        private void Awake()
        {
            if (bladeRenderer != null)
            {
                _runtimeBladeMat = bladeRenderer.material;
                if (formMeshFilter == null) formMeshFilter = bladeRenderer.GetComponent<MeshFilter>();
            }
            if (swordSprite != null)
                _runtimeSpriteMat = swordSprite.material;
            if (swordRoot == null)
            {
                if (swordSprite != null) swordRoot = swordSprite.transform;
                else if (bladeRenderer != null) swordRoot = bladeRenderer.transform.parent;
            }
            for (int i = 0; i < formMeshIds.Count && i < formMeshes.Count; i++)
            {
                if (formMeshes[i] != null && !string.IsNullOrEmpty(formMeshIds[i]))
                    _meshById[formMeshIds[i]] = formMeshes[i];
            }
            EnsureRainbowVisuals();
        }

        private void EnsureRainbowVisuals()
        {
            if (rainbowOverlay == null && swordSprite != null)
            {
                var go = new GameObject("RainbowOverlay");
                go.transform.SetParent(swordSprite.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                rainbowOverlay = go.AddComponent<SpriteRenderer>();
                rainbowOverlay.sortingLayerID = swordSprite.sortingLayerID;
                rainbowOverlay.sortingOrder = swordSprite.sortingOrder + 1;
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) rainbowOverlay.material = new Material(shader);
                go.SetActive(false);
            }
            if (greatSuccessLabel == null && swordRoot != null)
            {
                var go = new GameObject("GreatSuccessLabel");
                go.transform.SetParent(swordRoot.parent != null ? swordRoot.parent : transform, false);
                go.transform.localPosition = swordRoot.localPosition + new Vector3(0f, 0.22f, 0.08f);
                go.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
                go.transform.localScale = Vector3.one * 0.028f;
                greatSuccessLabel = go.AddComponent<TextMesh>();
                Font bundledFont = ForgeFontProvider.GetFont();
                if (bundledFont != null)
                {
                    greatSuccessLabel.font = bundledFont;
                    var mr = go.GetComponent<MeshRenderer>();
                    if (mr != null && bundledFont.material != null) mr.sharedMaterial = bundledFont.material;
                }
                greatSuccessLabel.text = "GREAT / 2.5x";
                greatSuccessLabel.fontSize = 46;
                greatSuccessLabel.fontStyle = FontStyle.Bold;
                greatSuccessLabel.anchor = TextAnchor.MiddleCenter;
                greatSuccessLabel.alignment = TextAlignment.Center;
                greatSuccessLabel.color = new Color(0.96f, 0.91f, 1.0f, 1f);
                go.SetActive(false);
            }
        }

        private Sprite GetOrCreateRainbowSprite(string formId, Sprite baseSprite)
        {
            if (string.IsNullOrEmpty(formId)) return baseSprite;
            if (_rainbowSpriteById.TryGetValue(formId, out var cached) && cached != null)
                return cached;

            // 1. Prefer pre-baked luminous rainbow sprite if shipped (e.g. coral_altar_blade_rainbow)
            var loaded = Resources.Load<Sprite>("Swords/" + formId + "_rainbow");
            if (loaded == null)
            {
                var rtex = Resources.Load<Texture2D>("Swords/" + formId + "_rainbow");
                if (rtex != null)
                {
                    rtex.filterMode = FilterMode.Bilinear;
                    loaded = Sprite.Create(rtex, new Rect(0, 0, rtex.width, rtex.height), new Vector2(0.5f, 0.5f), 256f);
                }
            }
            if (loaded != null)
            {
                _rainbowSpriteById[formId] = loaded;
                return loaded;
            }

            // 2. Otherwise synthesize a smooth diagonal neon-rainbow gradient masked to the sword silhouette
            if (baseSprite == null || baseSprite.texture == null) return baseSprite;
            var srcTex = baseSprite.texture;
            if (!srcTex.isReadable) return baseSprite;

            int w = srcTex.width;
            int h = srcTex.height;
            var pixels = srcTex.GetPixels();
            var outPixels = new Color[pixels.Length];
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / Mathf.Max(1, h - 1);
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    Color p = pixels[idx];
                    if (p.a <= 0.02f)
                    {
                        outPixels[idx] = Color.clear;
                        continue;
                    }
                    float nx = (float)x / Mathf.Max(1, w - 1);
                    float hue = Mathf.Repeat(ny * 1.45f + nx * 0.75f, 1f);
                    Color neon = Color.HSVToRGB(hue, 0.85f, 1f);
                    float lum = 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;
                    float boost = 0.65f + 0.55f * lum;
                    outPixels[idx] = new Color(
                        Mathf.Clamp01(neon.r * boost),
                        Mathf.Clamp01(neon.g * boost),
                        Mathf.Clamp01(neon.b * boost),
                        p.a);
                }
            }
            var gradTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            gradTex.filterMode = FilterMode.Bilinear;
            gradTex.wrapMode = TextureWrapMode.Clamp;
            gradTex.SetPixels(outPixels);
            gradTex.Apply();
            var genSprite = Sprite.Create(gradTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), baseSprite.pixelsPerUnit);
            _rainbowSpriteById[formId] = genSprite;
            return genSprite;
        }

        public void UpdateSwordAppearance(Sword sword, bool frenzyActive)
        {
            EnsureRainbowVisuals();
            bool hasSword = sword != null;
            if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(hasSword && swordSprite == null);
            if (swordSprite != null) swordSprite.gameObject.SetActive(hasSword);
            if (!hasSword)
            {
                if (swordGlowLight != null) swordGlowLight.intensity = 0f;
                _rainbowActive = false;
                if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                if (greatSuccessLabel != null) greatSuccessLabel.gameObject.SetActive(false);
                return;
            }

            ApplyForm(sword);

            Color emissionColor;
            float intensity;
            if (_rainbowActive)
            {
                float t = _rainbowTimer * 2.2f;
                emissionColor = Color.HSVToRGB((t % 1f), 0.92f, 1f);
                intensity = 5.2f;
            }
            else if (frenzyActive)
            {
                emissionColor = new Color(1.0f, 0.82f, 0.18f);
                intensity = 3.2f;
            }
            else if (sword.PreheatLeft > 0)
            {
                emissionColor = new Color(1.0f, 0.38f, 0.08f);
                intensity = 2.4f;
            }
            else if (sword.PeakLevel >= 30)
            {
                emissionColor = new Color(1.0f, 0.90f, 0.25f);
                intensity = 3.5f;
            }
            else if (sword.PeakLevel >= 20)
            {
                emissionColor = new Color(0.95f, 0.28f, 0.55f);
                intensity = 2.2f;
            }
            else if (sword.PeakLevel >= 10)
            {
                emissionColor = new Color(0.68f, 0.38f, 1.0f);
                intensity = 1.6f;
            }
            else if (sword.PeakLevel >= 4)
            {
                emissionColor = new Color(0.22f, 0.72f, 1.0f);
                intensity = 1.1f;
            }
            else
            {
                emissionColor = new Color(0.35f, 0.38f, 0.42f);
                intensity = 0.25f + sword.PeakLevel * 0.15f;
            }

            if (_runtimeSpriteMat != null)
            {
                _runtimeSpriteMat.EnableKeyword("_EMISSION");
                _runtimeSpriteMat.SetColor("_EmissionColor", emissionColor * intensity * 0.35f);
                if (swordSprite != null)
                    swordSprite.color = Color.Lerp(Color.white, emissionColor, Mathf.Clamp01(intensity * 0.08f));
            }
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
            if (rainbowOverlay != null)
            {
                rainbowOverlay.gameObject.SetActive(_rainbowActive);
                if (_rainbowActive && swordSprite != null && swordSprite.sprite != null)
                {
                    var rbSpr = GetOrCreateRainbowSprite(_loadedFormId, swordSprite.sprite);
                    if (rainbowOverlay.sprite != rbSpr) rainbowOverlay.sprite = rbSpr;
                    float fade = Mathf.Clamp01(1.0f - Mathf.Max(0f, (_rainbowTimer - 1.1f) / 0.5f));
                    rainbowOverlay.color = new Color(1f, 1f, 1f, 0.92f * fade);
                }
            }
            if (greatSuccessLabel != null)
            {
                greatSuccessLabel.gameObject.SetActive(_rainbowActive);
                if (_rainbowActive && string.IsNullOrEmpty(greatSuccessLabel.text))
                    greatSuccessLabel.text = "GREAT / 2.5x";
            }
        }

        private void ApplyForm(Sword sword)
        {
            var form = sword.GetCurrentForm();
            if (form == null) return;
            if (_loadedFormId == form.Id) return;

            // Prefer painted sprite from Resources/Swords/<id>
            Sprite spr = null;
            if (!_spriteById.TryGetValue(form.Id, out spr) || spr == null)
            {
                spr = Resources.Load<Sprite>("Swords/" + form.Id);
                if (spr == null)
                {
                    var tex = Resources.Load<Texture2D>("Swords/" + form.Id);
                    if (tex != null)
                    {
                        tex.filterMode = FilterMode.Bilinear;
                        spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 256f);
                    }
                }
                if (spr != null) _spriteById[form.Id] = spr;
            }

            if (spr != null && swordSprite != null)
            {
                swordSprite.sprite = spr;
                if (spr.texture != null) spr.texture.filterMode = FilterMode.Bilinear;
                if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(false);
                swordSprite.gameObject.SetActive(true);
                if (swordRoot != null)
                {
                    swordRoot.localEulerAngles = _spriteLocalEuler;
                    float s = _spriteScale;
                    if (form.Id.Contains("coffin") || form.Id.Contains("tombstone") || form.Id.Contains("yggdrasil") || form.Id.Contains("citadel") || form.Id.Contains("fortress") || form.Id.Contains("gears_of_ruin") || form.Id.Contains("graveyard"))
                        s *= 1.18f;
                    else if (form.Id.Contains("coral") || form.Id.Contains("jaw") || form.Id.Contains("scythe") || form.Id.Contains("whale"))
                        s *= 1.08f;
                    else if (form.Id.Contains("nail") || form.Id.Contains("branch") || form.Id.Contains("worn"))
                        s *= 0.92f;
                    swordRoot.localScale = Vector3.one * s;
                }
                _loadedFormId = form.Id;
                return;
            }

            // Mesh fallback
            if (formMeshFilter == null) return;
            Mesh mesh = null;
            if (!_meshById.TryGetValue(form.Id, out mesh) || mesh == null)
            {
                var res = Resources.Load<Mesh>("Swords/" + form.Id);
                if (res != null) mesh = res;
            }
            if (mesh != null)
            {
                formMeshFilter.sharedMesh = mesh;
                _loadedFormId = form.Id;
                if (swordRoot != null)
                    swordRoot.localEulerAngles = new Vector3(22f, 0f, 0f);
                if (swordSprite != null) swordSprite.gameObject.SetActive(false);
                if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(true);
            }
        }

        public void SetSwordVisible(bool visible)
        {
            _swordVisibleOnAnvil = visible;
            if (swordRoot != null) swordRoot.gameObject.SetActive(visible);
            if (swordSprite != null) swordSprite.gameObject.SetActive(visible);
            if (bladeRenderer != null && !visible) bladeRenderer.gameObject.SetActive(false);
            if (swordGlowLight != null) swordGlowLight.enabled = visible;
            if (!visible)
            {
                if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                if (greatSuccessLabel != null) greatSuccessLabel.gameObject.SetActive(false);
            }
        }

        public void PlayHammerStrike(StrikeOutcome outcome)
        {
            _swingTimer = Mathf.Max(0.12f, _hammerSwingDuration);
            StrikeAnimationCount++;
            if (outcome == StrikeOutcome.GreatSuccess)
            {
                _rainbowActive = true;
                _rainbowTimer = 0f;
            }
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
            if (_rainbowActive)
            {
                _rainbowTimer += Time.deltaTime;
                if (_rainbowTimer > 1.6f)
                {
                    _rainbowActive = false;
                    if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                    if (greatSuccessLabel != null) greatSuccessLabel.gameObject.SetActive(false);
                }
            }
            if (hammerPivot == null) return;
            if (_swingTimer > 0f)
            {
                float dur = Mathf.Max(0.12f, _hammerSwingDuration);
                _swingTimer = Mathf.Max(0f, _swingTimer - Time.deltaTime);
                float t = 1f - (_swingTimer / dur); // 0 -> 1
                float angle;
                if (t < 0.25f)
                {
                    // Crisp wind-up raise
                    float k = t / 0.25f;
                    angle = Mathf.Lerp(_hammerRestAngle, _hammerWindupAngle, k * k);
                }
                else if (t < 0.55f)
                {
                    // Fast downward strike onto the anvil
                    float k = (t - 0.25f) / 0.30f;
                    angle = Mathf.Lerp(_hammerWindupAngle, _hammerHitAngle, 1f - (1f - k) * (1f - k));
                }
                else
                {
                    // Recoil return to rest
                    float k = (t - 0.55f) / 0.45f;
                    angle = Mathf.Lerp(_hammerHitAngle, _hammerRestAngle, k);
                }
                hammerPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            else
            {
                hammerPivot.localRotation = Quaternion.Euler(0f, 0f, _hammerRestAngle);
            }
        }
    }
}
