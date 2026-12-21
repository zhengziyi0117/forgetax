using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Swaps the anvil sword mesh to the PeakLevel form, applies grade glow,
    /// and a great-success rainbow emissive pulse matching the Steam reference.
    /// </summary>
    public sealed class AnvilSwordVisual : MonoBehaviour
    {
        [Header("Scene References")]
        public Renderer bladeRenderer;
        public Transform swordRoot;
        public Transform hammerPivot;
        public ParticleSystem sparkParticles;
        public Light swordGlowLight;

        [Header("Form Meshes (optional; Resources/Swords/<id> or assigned)")]
        public MeshFilter formMeshFilter;
        public List<Mesh> formMeshes = new List<Mesh>();
        public List<string> formMeshIds = new List<string>();

        [Header("Hammer Animation")]
        [SerializeField] private float _hammerRestAngle = -38f;
        [SerializeField] private float _hammerHitAngle = 8f;
        [SerializeField] private float _hammerReturnSpeed = 22f;

        private float _swingProgress;
        private Material _runtimeBladeMat;
        private string _loadedFormId;
        private float _rainbowTimer;
        private bool _rainbowActive;
        private readonly Dictionary<string, Mesh> _meshById = new Dictionary<string, Mesh>();

        private void Awake()
        {
            if (bladeRenderer != null)
            {
                _runtimeBladeMat = bladeRenderer.material;
                if (formMeshFilter == null) formMeshFilter = bladeRenderer.GetComponent<MeshFilter>();
            }
            if (swordRoot == null && bladeRenderer != null) swordRoot = bladeRenderer.transform.parent;
            for (int i = 0; i < formMeshIds.Count && i < formMeshes.Count; i++)
            {
                if (formMeshes[i] != null && !string.IsNullOrEmpty(formMeshIds[i]))
                    _meshById[formMeshIds[i]] = formMeshes[i];
            }
        }

        public void UpdateSwordAppearance(Sword sword, bool frenzyActive)
        {
            if (bladeRenderer == null) return;
            bool hasSword = sword != null;
            bladeRenderer.gameObject.SetActive(hasSword);
            if (!hasSword)
            {
                if (swordGlowLight != null) swordGlowLight.intensity = 0f;
                _rainbowActive = false;
                return;
            }

            ApplyFormMesh(sword);

            Color emissionColor;
            float intensity;

            if (_rainbowActive)
            {
                float t = _rainbowTimer * 2.2f;
                emissionColor = Color.HSVToRGB((t % 1f), 0.85f, 1f);
                intensity = 3.8f;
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

            if (_runtimeBladeMat == null) _runtimeBladeMat = bladeRenderer.material;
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
        }

        private void ApplyFormMesh(Sword sword)
        {
            var form = sword.GetCurrentForm();
            if (form == null || formMeshFilter == null) return;
            if (_loadedFormId == form.Id) return;

            Mesh mesh = null;
            if (!_meshById.TryGetValue(form.Id, out mesh) || mesh == null)
            {
                // Editor/runtime: try Resources folder Swords/<id>
                var res = Resources.Load<Mesh>("Swords/" + form.Id);
                if (res != null) mesh = res;
            }
            if (mesh != null)
            {
                formMeshFilter.sharedMesh = mesh;
                _loadedFormId = form.Id;
                // Broad-face tilt toward workshop camera (matches preview render.mjs)
                if (swordRoot != null)
                    swordRoot.localEulerAngles = new Vector3(22f, 0f, 0f);
                // Scale wide forms (coffin/coral) vs slim blades relative to anvil face
                float s = 1f;
                if (form.Id.Contains("coffin") || form.Id.Contains("tombstone") || form.Id.Contains("altar"))
                    s = 0.92f;
                else if (form.Id.Contains("nail") || form.Id.Contains("branch"))
                    s = 1.15f;
                formMeshFilter.transform.localScale = Vector3.one * s;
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
