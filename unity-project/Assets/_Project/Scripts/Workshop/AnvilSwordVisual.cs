using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;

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
        [Tooltip("Optional additive rainbow stripe overlay on the sword (great success).")]
        public SpriteRenderer rainbowOverlay;
        [Tooltip("Optional world-space label shown on great success (GREAT / 2.5x).")]
        public TextMesh greatSuccessLabel;

        [Header("Form Meshes (optional fallback)")]
        public MeshFilter formMeshFilter;
        public List<Mesh> formMeshes = new List<Mesh>();
        public List<string> formMeshIds = new List<string>();

        [Header("Sprite layout (anvil broad-face)")]
        [SerializeField] private Vector3 _spriteLocalEuler = new Vector3(72f, 90f, -8f); // more face-on toward camera
        [SerializeField] private float _spriteScale = 1.02f;

        [Header("Hammer Animation")]
        [SerializeField] private float _hammerRestAngle = -38f;
        [SerializeField] private float _hammerHitAngle = 8f;
        [SerializeField] private float _hammerReturnSpeed = 22f;

        private float _swingProgress;
        private Material _runtimeBladeMat;
        private Material _runtimeSpriteMat;
        private string _loadedFormId;
        private float _rainbowTimer;
        private bool _rainbowActive;
        private readonly Dictionary<string, Mesh> _meshById = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, Sprite> _spriteById = new Dictionary<string, Sprite>();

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
        }

        public void UpdateSwordAppearance(Sword sword, bool frenzyActive)
        {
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
                if (_rainbowActive)
                {
                    // Match sword sprite alpha so stripes follow the blade silhouette (not a rectangle).
                    if (swordSprite != null && swordSprite.sprite != null && rainbowOverlay.sprite != swordSprite.sprite)
                        rainbowOverlay.sprite = swordSprite.sprite;
                    float hue = (_rainbowTimer * 1.8f) % 1f;
                    // Soft additive tint; scene setup should use an additive/transparent material.
                    var c = Color.HSVToRGB(hue, 0.85f, 1f);
                    c.a = 0.55f;
                    rainbowOverlay.color = c;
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

        public void PlayHammerStrike(StrikeOutcome outcome)
        {
            _swingProgress = 1f;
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
                if (_rainbowTimer > 1.6f) _rainbowActive = false;
            }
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
