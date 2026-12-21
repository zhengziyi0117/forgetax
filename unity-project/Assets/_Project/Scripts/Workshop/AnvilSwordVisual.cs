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
        private Material _rainbowMat;
        private Transform _modelAnchor;
        private GameObject _activeModelObj;
        private Renderer[] _activeModelRenderers;
        private MaterialPropertyBlock _modelMpb;
        private Sword _lastSword;
        private bool _lastFrenzyActive;
        private string _loadedFormId;
        private float _rainbowTimer;
        private bool _rainbowActive;
        private bool _rainbowUsesDedicatedSprite;
        private readonly Dictionary<string, Mesh> _meshById = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, Sprite> _spriteById = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Sprite> _rainbowSpriteById = new Dictionary<string, Sprite>();

        public Renderer[] ActiveModelRenderers => _activeModelRenderers;

        [Header("Sculpted 3D Sword Layout (Anvil broad-face)")]
        [SerializeField] private Vector3 _modelLocalEuler = new Vector3(10f, 0f, 0f);
        [SerializeField] private float _modelScale = 0.68f;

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
            _modelMpb = new MaterialPropertyBlock();
            EnsureModelAnchor();
            EnsureRainbowVisuals();
        }

        private void EnsureModelAnchor()
        {
            if (_modelAnchor != null) return;
            Transform parent = swordRoot != null ? swordRoot.parent : transform;
            if (parent == null) parent = transform;
            GameObject anchorGo = new GameObject("Sword3D_AnvilAnchor");
            anchorGo.transform.SetParent(parent, false);
            anchorGo.transform.localPosition = swordRoot != null ? swordRoot.localPosition : new Vector3(0f, 0.04f, 0f);
            anchorGo.transform.localEulerAngles = _modelLocalEuler;
            anchorGo.transform.localScale = Vector3.one * _modelScale;
            _modelAnchor = anchorGo.transform;
        }

        private void OnDestroy()
        {
            if (_runtimeBladeMat != null) { Destroy(_runtimeBladeMat); _runtimeBladeMat = null; }
            if (_runtimeSpriteMat != null) { Destroy(_runtimeSpriteMat); _runtimeSpriteMat = null; }
            if (_rainbowMat != null) { Destroy(_rainbowMat); _rainbowMat = null; }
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
                if (shader != null)
                {
                    _rainbowMat = new Material(shader);
                    rainbowOverlay.sharedMaterial = _rainbowMat;
                }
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
            _rainbowUsesDedicatedSprite = false;
            if (string.IsNullOrEmpty(formId)) return baseSprite;
            if (_rainbowSpriteById.TryGetValue(formId, out var cached) && cached != null)
            {
                _rainbowUsesDedicatedSprite = true;
                return cached;
            }

            // Prefer pre-baked luminous rainbow sprite if shipped (e.g. coral_altar_blade_rainbow).
            // Avoid expensive CPU per-pixel HSV generation (512x1024 = 524k pixels) on mobile WebGL2;
            // callers tint the overlay dynamically when no dedicated rainbow sprite exists.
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
                _rainbowUsesDedicatedSprite = true;
                return loaded;
            }

            return baseSprite;
        }

        private void ApplyRainbowOverlayColor()
        {
            if (rainbowOverlay == null) return;
            float fade = Mathf.Clamp01(1.0f - Mathf.Max(0f, (_rainbowTimer - 1.1f) / 0.5f));
            if (_rainbowUsesDedicatedSprite)
            {
                rainbowOverlay.color = new Color(1f, 1f, 1f, 0.92f * fade);
            }
            else
            {
                Color tint = Color.HSVToRGB(Mathf.Repeat(_rainbowTimer * 1.4f, 1f), 0.85f, 1f);
                tint.a = 0.62f * fade;
                rainbowOverlay.color = tint;
            }
        }

        public void UpdateSwordAppearance(Sword sword, bool frenzyActive)
        {
            EnsureModelAnchor();
            EnsureRainbowVisuals();
            _lastSword = sword;
            _lastFrenzyActive = frenzyActive;
            bool hasSword = sword != null;
            if (!hasSword)
            {
                if (_modelAnchor != null) _modelAnchor.gameObject.SetActive(false);
                if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(false);
                if (swordSprite != null) swordSprite.gameObject.SetActive(false);
                if (swordGlowLight != null) swordGlowLight.intensity = 0f;
                _rainbowActive = false;
                if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                if (greatSuccessLabel != null) greatSuccessLabel.gameObject.SetActive(false);
                return;
            }

            ApplyForm(sword);

            bool using3D = _activeModelObj != null;
            if (using3D)
            {
                if (_modelAnchor != null) _modelAnchor.gameObject.SetActive(_swordVisibleOnAnvil);
                if (swordSprite != null) swordSprite.gameObject.SetActive(false);
                if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(false);
                if (_modelMpb == null) _modelMpb = new MaterialPropertyBlock();

                SwordModelLibrary.ApplyForgeState(
                    _activeModelRenderers, sword, frenzyActive, _rainbowActive, _rainbowTimer,
                    _modelMpb, out Color glowCol, out float glowInt);

                if (swordGlowLight != null)
                {
                    swordGlowLight.color = glowCol;
                    swordGlowLight.intensity = Mathf.Max(0.25f, glowInt * 1.45f);
                }
                if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                if (greatSuccessLabel != null)
                {
                    greatSuccessLabel.gameObject.SetActive(_rainbowActive);
                    if (_rainbowActive && string.IsNullOrEmpty(greatSuccessLabel.text))
                        greatSuccessLabel.text = "GREAT / 2.5x";
                }
                return;
            }

            if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(swordSprite == null);
            if (swordSprite != null) swordSprite.gameObject.SetActive(true);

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
                    ApplyRainbowOverlayColor();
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
            if (_loadedFormId == form.Id && _activeModelObj != null) return;

            // 1. Primary path: high-detail sculpted 3D multi-material sword model from Resources/Models/Swords/<id>
            EnsureModelAnchor();
            if (_modelAnchor != null)
            {
                GameObject newModel = SwordModelLibrary.InstantiateSwordModel(form.Id, _modelAnchor, out Renderer[] newRenderers);
                if (newModel != null)
                {
                    if (_activeModelObj != null)
                    {
                        if (Application.isPlaying) Destroy(_activeModelObj);
                        else DestroyImmediate(_activeModelObj);
                    }
                    _activeModelObj = newModel;
                    _activeModelRenderers = newRenderers;
                    _modelAnchor.localEulerAngles = _modelLocalEuler;
                    _modelAnchor.localScale = Vector3.one * _modelScale;
                    _modelAnchor.gameObject.SetActive(_swordVisibleOnAnvil);
                    if (swordSprite != null) swordSprite.gameObject.SetActive(false);
                    if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(false);
                    _loadedFormId = form.Id;
                    return;
                }
            }

            if (_loadedFormId == form.Id) return;

            // 2. Fallback: sprite if present in Resources/Swords/<id>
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
                if (res != null)
                {
                    mesh = res;
                    _meshById[form.Id] = mesh;
                }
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
            if (_modelAnchor != null && _activeModelObj != null) _modelAnchor.gameObject.SetActive(visible);
            if (swordRoot != null) swordRoot.gameObject.SetActive(visible && _activeModelObj == null);
            if (swordSprite != null) swordSprite.gameObject.SetActive(visible && _activeModelObj == null);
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
            // Legacy AnvilSparks burst removed: PR #1 ForgeVfxManager.PlayHammerStrike owns the
            // directional spark burst, so a strike no longer fires two overlapping spark systems.
            if (sparkParticles != null && sparkParticles.isPlaying)
            {
                sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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
                    if (_activeModelObj != null && _lastSword != null)
                    {
                        SwordModelLibrary.ApplyForgeState(
                            _activeModelRenderers, _lastSword, _lastFrenzyActive, false, 0f,
                            _modelMpb, out Color glowCol, out float glowInt);
                        if (swordGlowLight != null)
                        {
                            swordGlowLight.color = glowCol;
                            swordGlowLight.intensity = Mathf.Max(0.25f, glowInt * 1.45f);
                        }
                    }
                }
                else if (_activeModelObj != null)
                {
                    SwordModelLibrary.ApplyForgeState(
                        _activeModelRenderers, _lastSword, _lastFrenzyActive, true, _rainbowTimer,
                        _modelMpb, out Color glowCol, out float glowInt);
                    if (swordGlowLight != null)
                    {
                        swordGlowLight.color = glowCol;
                        swordGlowLight.intensity = Mathf.Max(0.25f, glowInt * 1.45f);
                    }
                }
                else
                {
                    ApplyRainbowOverlayColor();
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
