using UnityEngine;

namespace ForgeTax.Workshop
{
    public interface ISwordCodexPreview
    {
        Texture PreviewTexture { get; }
        void ShowForm(string formId, bool unlocked);
        void RotateByDrag(Vector2 pixelDelta);
        void SetAutoRotate(bool enabled);
        void Hide();
    }

    /// <summary>
    /// v24 #5: Isolated runtime 3D preview stage rendering any of the 78 sculpted swords to a 512x512 RenderTexture.
    /// - Built lazily at (0, -45, 0) far away from the main workshop.
    /// - Instantiates swords strictly via SwordModelLibrary.InstantiateSwordModel (100% shared materials, zero leaks).
    /// - Auto-normalizes bounds so every sword from Worn Sword to World Tree fits centered cleanly inside the viewport.
    /// - Disables preview camera when hidden (zero GPU overhead during gameplay) and cleanly releases RT on destroy.
    /// </summary>
    public sealed class SwordCodexPreviewRig : MonoBehaviour, ISwordCodexPreview
    {
        public const int RenderTextureSize = 512;
        private static readonly Vector3 StageOrigin = new Vector3(0f, -45f, 0f);
        private static readonly Color CodexEmissiveLift = new Color(0.14f, 0.13f, 0.12f, 0f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private GameObject _stageRoot;
        private Camera _previewCam;
        private Transform _turntable;
        private Transform _modelAnchor;
        private RenderTexture _renderTexture;
        private GameObject _currentModel;
        private Renderer[] _currentRenderers;
        private MaterialPropertyBlock _mpb;

        private string _currentFormId;
        private bool _currentUnlocked;
        private bool _autoRotate = true;
        private float _yawDeg = 22f;
        private float _pitchDeg = 8f;

        public Texture PreviewTexture
        {
            get
            {
                EnsureStageBuilt();
                return _renderTexture;
            }
        }

        public RenderTexture PreviewRenderTexture
        {
            get
            {
                EnsureStageBuilt();
                return _renderTexture;
            }
        }

        public bool IsActive => _previewCam != null && _previewCam.enabled && _currentModel != null;
        public string CurrentFormId => _currentFormId;

        public void ShowForm(string formId, bool unlocked)
        {
            EnsureStageBuilt();
            string resolvedId = string.IsNullOrEmpty(formId) ? "worn_sword" : formId;

            if (_stageRoot != null && !_stageRoot.activeSelf) _stageRoot.SetActive(true);

            if (_currentModel == null || _currentFormId != resolvedId)
            {
                DestroyCurrentModel();
                _modelAnchor.localPosition = Vector3.zero;
                _modelAnchor.localRotation = Quaternion.Euler(0f, 0f, -55f);
                _modelAnchor.localScale = Vector3.one;

                _currentModel = SwordModelLibrary.InstantiateSwordModel(resolvedId, _modelAnchor, out Renderer[] renderers);
                _currentRenderers = renderers;
                _currentFormId = resolvedId;

                NormalizeModelFraming();
            }

            _currentUnlocked = unlocked;
            ApplyUnlockVisuals(unlocked);

            _yawDeg = 22f;
            _pitchDeg = 8f;
            ApplyTurntableRotation();

            if (_previewCam != null)
            {
                _previewCam.enabled = true;
                _previewCam.Render();
            }
        }

        public void RotateByDrag(Vector2 pixelDelta)
        {
            if (_turntable == null) return;
            _yawDeg = Mathf.Repeat(_yawDeg - pixelDelta.x * 0.45f, 360f);
            _pitchDeg = Mathf.Clamp(_pitchDeg + pixelDelta.y * 0.25f, -35f, 35f);
            ApplyTurntableRotation();
            if (!Application.isPlaying && _previewCam != null && _previewCam.enabled)
            {
                _previewCam.Render();
            }
        }

        public void SetAutoRotate(bool enabled)
        {
            _autoRotate = enabled;
        }

        public void Hide()
        {
            DestroyCurrentModel();
            if (_previewCam != null) _previewCam.enabled = false;
            if (_stageRoot != null) _stageRoot.SetActive(false);
        }

        public void ReleaseResources()
        {
            Hide();
            if (_previewCam != null)
            {
                _previewCam.targetTexture = null;
            }
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                if (Application.isPlaying) Destroy(_renderTexture);
                else DestroyImmediate(_renderTexture);
                _renderTexture = null;
            }
            if (_stageRoot != null)
            {
                if (Application.isPlaying) Destroy(_stageRoot);
                else DestroyImmediate(_stageRoot);
                _stageRoot = null;
                _previewCam = null;
                _turntable = null;
                _modelAnchor = null;
            }
        }

        private void OnDestroy()
        {
            ReleaseResources();
        }

        private void Update()
        {
            if (!_autoRotate || _previewCam == null || !_previewCam.enabled || _turntable == null) return;
            _yawDeg = Mathf.Repeat(_yawDeg + Time.unscaledDeltaTime * 24f, 360f);
            ApplyTurntableRotation();
        }

        private void ApplyTurntableRotation()
        {
            if (_turntable == null) return;
            _turntable.localRotation = Quaternion.Euler(_pitchDeg, _yawDeg, 0f);
        }

        private void EnsureStageBuilt()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            if (_renderTexture == null)
            {
                _renderTexture = new RenderTexture(RenderTextureSize, RenderTextureSize, 16, RenderTextureFormat.ARGB32)
                {
                    name = "SwordCodexPreview_RT512",
                    antiAliasing = 1,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _renderTexture.Create();
            }

            if (_stageRoot != null) return;

            _stageRoot = new GameObject("SwordCodexPreviewStage_Runtime");
            _stageRoot.transform.SetParent(null, false);
            _stageRoot.transform.position = StageOrigin;
            _stageRoot.transform.rotation = Quaternion.identity;

            // Turntable centered at StageOrigin
            GameObject turntableObj = new GameObject("Turntable");
            turntableObj.transform.SetParent(_stageRoot.transform, false);
            turntableObj.transform.localPosition = Vector3.zero;
            _turntable = turntableObj.transform;

            GameObject anchorObj = new GameObject("ModelAnchor");
            anchorObj.transform.SetParent(_turntable, false);
            anchorObj.transform.localPosition = Vector3.zero;
            _modelAnchor = anchorObj.transform;

            // Dedicated preview camera looking at StageOrigin from -Z
            GameObject camObj = new GameObject("CodexPreviewCamera");
            camObj.transform.SetParent(_stageRoot.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 0.02f, -2.35f);
            camObj.transform.localRotation = Quaternion.identity;
            _previewCam = camObj.AddComponent<Camera>();
            _previewCam.clearFlags = CameraClearFlags.SolidColor;
            _previewCam.backgroundColor = new Color(0.125f, 0.112f, 0.098f, 1f);
            _previewCam.fieldOfView = 34f;
            _previewCam.nearClipPlane = 0.05f;
            _previewCam.farClipPlane = 12f;
            _previewCam.allowHDR = false;
            _previewCam.allowMSAA = false;
            _previewCam.depth = -10f;
            _previewCam.targetTexture = _renderTexture;
            _previewCam.enabled = false;

            // Warm amber key light + cool forged-iron rim light + subtle warm fill (all non-shadow)
            CreateStageLight("KeyLight_WarmAmber", new Vector3(1.25f, 1.30f, -1.65f), new Color(1.0f, 0.90f, 0.72f), 18.5f, 9.0f);
            CreateStageLight("RimLight_CoolIron", new Vector3(-1.45f, 0.65f, 1.45f), new Color(0.70f, 0.82f, 1.0f), 9.5f, 8.5f);
            CreateStageLight("FillLight_Ember", new Vector3(0.0f, -0.65f, -1.45f), new Color(1.0f, 0.80f, 0.55f), 9.0f, 7.5f);

            _stageRoot.SetActive(false);
        }

        private void CreateStageLight(string name, Vector3 localPos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private void NormalizeModelFraming()
        {
            if (_currentModel == null || _currentRenderers == null || _currentRenderers.Length == 0) return;

            Quaternion savedRot = _turntable.localRotation;
            _turntable.localRotation = Quaternion.identity;

            Bounds combined = new Bounds();
            bool hasBounds = false;
            for (int i = 0; i < _currentRenderers.Length; i++)
            {
                Renderer r = _currentRenderers[i];
                if (r == null) continue;
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            if (hasBounds)
            {
                float maxDim = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
                float scale = maxDim > 0.01f ? (1.12f / maxDim) : 1f;
                scale = Mathf.Clamp(scale, 0.25f, 3.5f);
                _modelAnchor.localScale = Vector3.one * scale;

                // Recompute bounds after scaling and center cleanly on turntable origin
                hasBounds = false;
                for (int i = 0; i < _currentRenderers.Length; i++)
                {
                    Renderer r = _currentRenderers[i];
                    if (r == null) continue;
                    if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                    else combined.Encapsulate(r.bounds);
                }
                if (hasBounds)
                {
                    Vector3 offsetWorld = _turntable.position - combined.center;
                    _modelAnchor.position += offsetWorld;
                }
            }

            _turntable.localRotation = savedRot;
        }

        private void ApplyUnlockVisuals(bool unlocked)
        {
            if (_currentRenderers == null || _mpb == null) return;
            for (int i = 0; i < _currentRenderers.Length; i++)
            {
                Renderer r = _currentRenderers[i];
                if (r == null) continue;
                if (unlocked)
                {
                    r.SetPropertyBlock(null);
                    // Subtle warm metallic lift so dark iron swords read crisply in the codex viewer
                    Material shared = r.sharedMaterial;
                    if (shared != null && shared.HasProperty(EmissionColorId))
                    {
                        Color baseEmit = shared.GetColor(EmissionColorId);
                        _mpb.Clear();
                        _mpb.SetColor(EmissionColorId, new Color(
                            Mathf.Max(baseEmit.r, 0.30f) + CodexEmissiveLift.r,
                            Mathf.Max(baseEmit.g, 0.27f) + CodexEmissiveLift.g,
                            Mathf.Max(baseEmit.b, 0.24f) + CodexEmissiveLift.b));
                        r.SetPropertyBlock(_mpb);
                    }
                }
                else
                {
                    // Dark forged silhouette via MPB (never mutates shared material!)
                    _mpb.Clear();
                    Color silhouette = new Color(0.05f, 0.05f, 0.06f, 1f);
                    _mpb.SetColor(BaseColorId, silhouette);
                    _mpb.SetColor(ColorId, silhouette);
                    _mpb.SetColor(EmissionColorId, Color.black);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }

        private void DestroyCurrentModel()
        {
            if (_currentModel != null)
            {
                _currentModel.SetActive(false);
                _currentModel.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(_currentModel);
                else DestroyImmediate(_currentModel);
                _currentModel = null;
            }
            if (_modelAnchor != null)
            {
                for (int c = _modelAnchor.childCount - 1; c >= 0; c--)
                {
                    Transform child = _modelAnchor.GetChild(c);
                    if (child == null) continue;
                    child.gameObject.SetActive(false);
                    child.SetParent(null, false);
                    if (Application.isPlaying) Destroy(child.gameObject);
                    else DestroyImmediate(child.gameObject);
                }
            }
            _currentRenderers = null;
            _currentFormId = null;
        }
    }
}
