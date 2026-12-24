using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Isolated off-screen 3D preview studio for ForgeTax relics (all 81) and Ghost Merchant goods (all 10).
    /// Supplies crisp 3D preview textures to Track B 2D cards (vending showcase, full-slot replace modal,
    /// and ghost merchant shop). Uses RelicModelLibrary shared materials + MaterialPropertyBlock exclusively
    /// (zero per-instance material leaks) and releases all RenderTextures / cached snapshots cleanly in OnDestroy.
    /// </summary>
    public sealed class RelicPreviewRig : MonoBehaviour
    {
        public const int ThumbWidth = 256;
        public const int ThumbHeight = 144;
        public const int LiveTextureSize = 384;

        private static readonly Vector3 StageOrigin = new Vector3(0f, -155f, 0f);
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color PreviewEmissiveLift = new Color(0.12f, 0.11f, 0.10f, 0f);

        private static RelicPreviewRig _instance;
        public static RelicPreviewRig Instance => _instance;

        private Camera _cam;
        private Transform _pivot;
        private RenderTexture _thumbRt;
        private RenderTexture _liveRt;
        private GameObject _liveModel;
        private string _liveKey;
        private MaterialPropertyBlock _mpb;
        private bool _stageBuilt;
        private readonly List<Light> _stageLights = new List<Light>(3);

        private readonly Dictionary<string, Texture2D> _thumbCache = new Dictionary<string, Texture2D>();

        public static void BindPreviewProvider()
        {
            RelicPanelOverlay.PreviewTextureProvider = itemId => EnsureInstance().GetPreviewTexture(itemId);
        }

        public static RelicPreviewRig EnsureInstance()
        {
            if (_instance != null) return _instance;
            RelicPreviewRig existing = FindObjectOfType<RelicPreviewRig>(true);
            if (existing != null)
            {
                _instance = existing;
                _instance.EnsureStageBuilt();
                return _instance;
            }
            GameObject go = new GameObject("RelicPreviewRig_v25");
            _instance = go.AddComponent<RelicPreviewRig>();
            _instance.EnsureStageBuilt();
            return _instance;
        }

        private void Awake()
        {
            if (_instance == null) _instance = this;
            EnsureStageBuilt();
            BindPreviewProvider();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                RelicPanelOverlay.PreviewTextureProvider = null;
            }
            ClearCache();
            ReleaseRenderTexture(ref _thumbRt);
            ReleaseRenderTexture(ref _liveRt);
            ClearLiveModel();
        }

        private static void ReleaseRenderTexture(ref RenderTexture rt)
        {
            if (rt == null) return;
            if (RenderTexture.active == rt) RenderTexture.active = null;
            rt.Release();
            if (Application.isPlaying) Destroy(rt);
            else DestroyImmediate(rt);
            rt = null;
        }

        private void EnsureStageBuilt()
        {
            if (_stageBuilt && _cam != null && _pivot != null) return;

            transform.position = StageOrigin;
            transform.rotation = Quaternion.identity;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            Transform pivotTf = transform.Find("RelicPivot");
            if (pivotTf == null)
            {
                GameObject p = new GameObject("RelicPivot");
                p.transform.SetParent(transform, false);
                p.transform.localPosition = Vector3.zero;
                pivotTf = p.transform;
            }
            _pivot = pivotTf;

            Transform camTf = transform.Find("PreviewCamera");
            if (camTf == null)
            {
                GameObject cgo = new GameObject("PreviewCamera");
                cgo.transform.SetParent(transform, false);
                cgo.transform.localPosition = new Vector3(0f, 0.22f, -0.78f);
                cgo.transform.LookAt(_pivot.position + new Vector3(0f, 0.14f, 0f));
                _cam = cgo.AddComponent<Camera>();
            }
            else
            {
                _cam = camTf.GetComponent<Camera>() ?? camTf.gameObject.AddComponent<Camera>();
            }

            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.085f, 0.080f, 0.074f, 1f);
            _cam.fieldOfView = 30f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 6.0f;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;

            _stageLights.Clear();
            EnsureLight("KeyWarm", new Vector3(0.75f, 0.95f, -0.95f), new Color(1.0f, 0.91f, 0.76f), 6.5f, 5.0f);
            EnsureLight("RimCool", new Vector3(-0.85f, 0.55f, 0.85f), new Color(0.65f, 0.82f, 1.0f), 4.4f, 5.0f);
            EnsureLight("FillEmber", new Vector3(0.0f, -0.35f, -0.80f), new Color(1.0f, 0.80f, 0.55f), 3.4f, 4.5f);

            _stageBuilt = true;
        }

        private void EnsureLight(string lightName, Vector3 localPos, Color col, float intensity, float range)
        {
            Transform existing = transform.Find(lightName);
            Light lt;
            if (existing != null)
            {
                lt = existing.GetComponent<Light>();
                if (lt == null) lt = existing.gameObject.AddComponent<Light>();
            }
            else
            {
                GameObject lgo = new GameObject(lightName);
                lgo.transform.SetParent(transform, false);
                lgo.transform.localPosition = localPos;
                lt = lgo.AddComponent<Light>();
            }
            lt.type = LightType.Point;
            lt.color = col;
            lt.intensity = intensity;
            lt.range = range;
            lt.shadows = LightShadows.None;
            lt.enabled = false;
            _stageLights.Add(lt);
        }

        private void SetStageLightsEnabled(bool enabled)
        {
            for (int i = 0; i < _stageLights.Count; i++)
            {
                Light lt = _stageLights[i];
                if (lt != null) lt.enabled = enabled;
            }
        }

        /// <summary>
        /// Unified entry point for Track B RelicPanelOverlay.PreviewTextureProvider:
        /// resolves either a GhostItemDef id or a RelicDef id to its own 3D-rendered preview texture.
        /// </summary>
        public Texture GetPreviewTexture(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            if (ForgeData.GetGhostItem(itemId) != null) return GetGhostItemPreview(itemId);
            if (ForgeData.GetRelic(itemId) != null) return GetRelicPreview(itemId);
            return null;
        }

        /// <summary>Returns a cached 3D-rendered preview texture for any relicId (192x192).</summary>
        public Texture GetRelicPreview(string relicId)
        {
            if (string.IsNullOrEmpty(relicId)) return null;
            string cacheKey = "R:" + relicId;
            if (_thumbCache.TryGetValue(cacheKey, out Texture2D existing) && existing != null) return existing;
            return RenderThumbnail(cacheKey, relicId, isGhost: false);
        }

        /// <summary>Returns a cached 3D-rendered preview texture for any ghostItemId (192x192).</summary>
        public Texture GetGhostItemPreview(string ghostItemId)
        {
            if (string.IsNullOrEmpty(ghostItemId)) return null;
            string cacheKey = "G:" + ghostItemId;
            if (_thumbCache.TryGetValue(cacheKey, out Texture2D existing) && existing != null) return existing;
            return RenderThumbnail(cacheKey, ghostItemId, isGhost: true);
        }

        public RenderTexture GetLivePreviewTexture()
        {
            EnsureStageBuilt();
            if (_liveRt == null)
            {
                _liveRt = new RenderTexture(LiveTextureSize, LiveTextureSize, 16, RenderTextureFormat.ARGB32)
                {
                    name = "RelicPreviewLiveRT",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _liveRt.Create();
            }
            return _liveRt;
        }

        public void ShowRelicLive(string relicId)
        {
            ShowLiveInternal("R:" + relicId, relicId, isGhost: false);
        }

        public void ShowGhostItemLive(string ghostItemId)
        {
            ShowLiveInternal("G:" + ghostItemId, ghostItemId, isGhost: true);
        }

        public void HideLive()
        {
            ClearLiveModel();
        }

        public void RotateLivePreview(float deltaYawDeg)
        {
            if (_pivot == null || _liveModel == null) return;
            _pivot.Rotate(0f, deltaYawDeg, 0f, Space.Self);
            RenderLiveNow();
        }

        public void ClearCache()
        {
            foreach (var kv in _thumbCache)
            {
                if (kv.Value == null) continue;
                if (Application.isPlaying) Destroy(kv.Value);
                else DestroyImmediate(kv.Value);
            }
            _thumbCache.Clear();
        }

        private void ShowLiveInternal(string key, string id, bool isGhost)
        {
            EnsureStageBuilt();
            if (string.IsNullOrEmpty(id)) return;
            _cam.backgroundColor = isGhost
                ? new Color(0.085f, 0.125f, 0.175f, 1f)
                : new Color(0.135f, 0.122f, 0.108f, 1f);
            if (_liveKey != key || _liveModel == null)
            {
                ClearLiveModel();
                _liveKey = key;
                _pivot.localRotation = Quaternion.Euler(0f, 22f, 0f);
                _liveModel = SpawnFramedModel(id, isGhost);
            }
            RenderLiveNow();
        }

        private void RenderLiveNow()
        {
            if (_cam == null) return;
            RenderTexture rt = GetLivePreviewTexture();
            _cam.aspect = 1f;
            _cam.targetTexture = rt;
            try
            {
                SetStageLightsEnabled(true);
                _cam.Render();
            }
            finally
            {
                SetStageLightsEnabled(false);
                _cam.targetTexture = null;
            }
        }

        private Texture2D RenderThumbnail(string cacheKey, string id, bool isGhost)
        {
            EnsureStageBuilt();
            if (_cam == null || _pivot == null) return null;

            if (_thumbRt == null)
            {
                _thumbRt = new RenderTexture(ThumbWidth, ThumbHeight, 16, RenderTextureFormat.ARGB32)
                {
                    name = "RelicPreviewThumbRT",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _thumbRt.Create();
            }

            bool prevLiveActive = _liveModel != null && _liveModel.activeSelf;
            if (_liveModel != null) _liveModel.SetActive(false);

            Quaternion prevRot = _pivot.localRotation;
            _pivot.localRotation = Quaternion.Euler(0f, 24f, 0f);

            GameObject temp = SpawnFramedModel(id, isGhost);
            _cam.backgroundColor = isGhost
                ? new Color(0.055f, 0.085f, 0.130f, 1f)
                : new Color(0.090f, 0.082f, 0.072f, 1f);

            RenderTexture prevActive = RenderTexture.active;
            _cam.aspect = (float)ThumbWidth / ThumbHeight;
            _cam.targetTexture = _thumbRt;
            try
            {
                SetStageLightsEnabled(true);
                _cam.Render();
            }
            finally
            {
                SetStageLightsEnabled(false);
                _cam.targetTexture = null;
            }

            RenderTexture.active = _thumbRt;
            Texture2D tex = new Texture2D(ThumbWidth, ThumbHeight, TextureFormat.RGB24, false)
            {
                name = "RelicThumb_" + cacheKey,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            tex.ReadPixels(new Rect(0, 0, ThumbWidth, ThumbHeight), 0, 0);
            tex.Apply(false, true);
            RenderTexture.active = prevActive;

            if (temp != null)
            {
                temp.SetActive(false);
                temp.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(temp);
                else DestroyImmediate(temp);
            }
            _pivot.localRotation = prevRot;
            if (_liveModel != null) _liveModel.SetActive(prevLiveActive);

            _thumbCache[cacheKey] = tex;
            return tex;
        }

        private GameObject SpawnFramedModel(string id, bool isGhost)
        {
            GameObject inst = isGhost
                ? RelicModelLibrary.InstantiateGhostItem(id, _pivot, 0.32f)
                : RelicModelLibrary.InstantiateRelic(id, _pivot, 0.32f);
            if (inst == null) return null;
            // v25 review 70c4646: the preview camera looks at the iron_comb from its local -Z side (its back),
            // which shows it left-right mirrored. Turn it so the card preview matches the icon.
            if (!isGhost) RelicModelLibrary.FaceIronCombToShelfViewer(inst, id);

            // Center cleanly inside the preview studio frame
            if (RelicModelLibrary.TryComputeWorldBounds(inst, out Bounds b))
            {
                Vector3 desiredCenter = _pivot.position + new Vector3(0f, 0.14f, 0f);
                inst.transform.position += desiredCenter - b.center;
            }

            // Subtle emissive lift via MPB so dark iron relics pop clearly on dark 2D cards (zero material leaks)
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            // v25 review: ghost goods (gold ticket_great etc.) blew out to near-white; skip the emissive lift for them.
            if (!isGhost)
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Color baseEmit = Color.black;
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionColorId))
                {
                    baseEmit = r.sharedMaterial.GetColor(EmissionColorId);
                }
                r.GetPropertyBlock(_mpb);
                Color curEmit = _mpb.GetColor(EmissionColorId);
                Color merged = new Color(
                    Mathf.Max(baseEmit.r, curEmit.r) + PreviewEmissiveLift.r,
                    Mathf.Max(baseEmit.g, curEmit.g) + PreviewEmissiveLift.g,
                    Mathf.Max(baseEmit.b, curEmit.b) + PreviewEmissiveLift.b,
                    1f);
                _mpb.SetColor(EmissionColorId, merged);
                r.SetPropertyBlock(_mpb);
            }

            // v25 review 29923c6: the shared iron material's patterned albedo reads as black/white speckle on the
            // comb teeth. Apply the same plain dark-iron tint as the shelf, after the emissive lift so the
            // preview matches the shelf colour. No-op for every other relic.
            if (!isGhost) RelicModelLibrary.ApplyIronCombShelfTint(inst, id);

            return inst;
        }

        private void ClearLiveModel()
        {
            if (_liveModel != null)
            {
                _liveModel.SetActive(false);
                _liveModel.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(_liveModel);
                else DestroyImmediate(_liveModel);
                _liveModel = null;
            }
            if (_pivot != null)
            {
                for (int c = _pivot.childCount - 1; c >= 0; c--)
                {
                    Transform child = _pivot.GetChild(c);
                    if (child == null) continue;
                    child.gameObject.SetActive(false);
                    child.SetParent(null, false);
                    if (Application.isPlaying) Destroy(child.gameObject);
                    else DestroyImmediate(child.gameObject);
                }
            }
            _liveKey = null;
        }
    }
}
