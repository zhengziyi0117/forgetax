using System.Collections.Generic;
using UnityEngine;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Handles two diegetic 3D feedback layers with zero extra textures/shaders and zero material leaks:
    /// 1. Soft warm-gold station emission highlight via MaterialPropertyBlock when the crosshair aims at an interactable.
    /// 2. Warm-gold pulsing 3D diamond beacon hovering gently above the current Day 1 onboarding target station.
    /// </summary>
    public sealed class WorkshopHoverAndBeacon : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private WorkshopInteractable _hoveredTarget;
        private readonly List<Renderer> _highlightedRenderers = new List<Renderer>(16);
        private readonly List<MaterialPropertyBlock> _savedBlocks = new List<MaterialPropertyBlock>(16);
        private MaterialPropertyBlock _pulseBlock;

        private GameObject _beaconRoot;
        private Transform _beaconDiamond;
        private Light _beaconLight;
        private Material _beaconMat;
        private Mesh _beaconMesh;
        private Vector3 _beaconBasePos;
        private bool _beaconVisible;
        private int _lastBeaconTickFrame = -1;

        public WorkshopInteractable HighlightedTarget => _hoveredTarget;
        public bool IsHighlightActive => _hoveredTarget != null && _highlightedRenderers.Count > 0;
        public bool IsBeaconVisible => _beaconVisible && _beaconRoot != null && _beaconRoot.activeSelf;
        public Vector3 BeaconWorldPosition => _beaconBasePos;

        private void Awake()
        {
            _pulseBlock = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            ClearHoverHighlight();
            if (_beaconMat != null)
            {
                Destroy(_beaconMat);
                _beaconMat = null;
            }
            if (_beaconMesh != null)
            {
                Destroy(_beaconMesh);
                _beaconMesh = null;
            }
        }

        public void SetHoveredInteractable(WorkshopInteractable target)
        {
            if (_hoveredTarget == target)
            {
                if (_hoveredTarget != null) ApplyHighlightPulse();
                return;
            }

            ClearHoverHighlight();
            if (target == null) return;

            _hoveredTarget = target;
            Transform root = ResolveHighlightRoot(target);
            if (root == null) return;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.gameObject.name.Contains("Beacon") || r.gameObject.name.Contains("AnchorRing")) continue;

                var saved = new MaterialPropertyBlock();
                r.GetPropertyBlock(saved);
                _highlightedRenderers.Add(r);
                _savedBlocks.Add(saved);
            }

            ApplyHighlightPulse();
        }

        public void ClearHoverHighlight()
        {
            for (int i = 0; i < _highlightedRenderers.Count; i++)
            {
                Renderer r = _highlightedRenderers[i];
                if (r != null)
                {
                    r.SetPropertyBlock(_savedBlocks[i]);
                }
            }
            _highlightedRenderers.Clear();
            _savedBlocks.Clear();
            _hoveredTarget = null;
        }

        private static Transform ResolveHighlightRoot(WorkshopInteractable target)
        {
            if (target == null) return null;
            // InteractHit colliders are often invisible trigger boxes sibling to the visible station root.
            if (target.gameObject.name.EndsWith("_InteractHit") && target.transform.parent != null)
            {
                return target.transform.parent;
            }
            Renderer selfR = target.GetComponentInChildren<Renderer>(false);
            if (selfR != null) return target.transform;
            return target.transform.parent != null ? target.transform.parent : target.transform;
        }

        private void ApplyHighlightPulse()
        {
            if (_pulseBlock == null) _pulseBlock = new MaterialPropertyBlock();
            float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 4.5f);
            bool isFloorSword = _hoveredTarget != null && _hoveredTarget.kind == InteractableKind.FloorSword;
            Color glow = (isFloorSword ? new Color(0.76f, 0.56f, 0.18f) : new Color(0.58f, 0.42f, 0.12f)) * pulse;

            for (int i = 0; i < _highlightedRenderers.Count; i++)
            {
                Renderer r = _highlightedRenderers[i];
                if (r == null) continue;
                // Restore saved MaterialPropertyBlock first so unrelated per-renderer properties (e.g. BaseColor/heat) are preserved
                r.SetPropertyBlock(_savedBlocks[i]);
                r.GetPropertyBlock(_pulseBlock);
                Material shared = r.sharedMaterial;
                Color baseEmission = _savedBlocks[i].HasColor(EmissionColorId)
                    ? _savedBlocks[i].GetColor(EmissionColorId)
                    : ((shared != null && shared.HasProperty(EmissionColorId)) ? shared.GetColor(EmissionColorId) : Color.black);
                _pulseBlock.SetColor(EmissionColorId, baseEmission + glow);
                r.SetPropertyBlock(_pulseBlock);
            }
        }

        public void UpdateOnboardingBeacon(Vector3 worldPos, bool active)
        {
            _beaconVisible = active;
            _beaconBasePos = worldPos;

            if (!active)
            {
                if (_beaconRoot != null && _beaconRoot.activeSelf)
                {
                    _beaconRoot.SetActive(false);
                }
                return;
            }

            EnsureBeaconBuilt();
            if (_beaconRoot == null) return;
            if (!_beaconRoot.activeSelf) _beaconRoot.SetActive(true);
            TickBeaconTransform();
        }

        private void Update()
        {
            if (_hoveredTarget != null && _highlightedRenderers.Count > 0)
            {
                ApplyHighlightPulse();
            }
            if (_beaconVisible && _beaconRoot != null && _beaconRoot.activeSelf)
            {
                TickBeaconTransform();
            }
        }

        private void TickBeaconTransform()
        {
            if (_lastBeaconTickFrame == Time.frameCount) return;
            _lastBeaconTickFrame = Time.frameCount;

            float t = Time.unscaledTime;
            float bob = Mathf.Sin(t * 2.8f) * 0.085f;
            float pulse = 0.85f + 0.22f * Mathf.Sin(t * 3.6f);
            _beaconRoot.transform.position = _beaconBasePos + new Vector3(0f, bob, 0f);
            if (_beaconDiamond != null)
            {
                _beaconDiamond.localRotation = Quaternion.Euler(0f, t * 58f, 0f);
                _beaconDiamond.localScale = new Vector3(0.14f, 0.24f, 0.14f) * (0.94f + 0.08f * Mathf.Sin(t * 3.6f));
            }
            if (_beaconLight != null)
            {
                _beaconLight.intensity = 0.65f * pulse;
            }
        }

        private void EnsureBeaconBuilt()
        {
            if (_beaconRoot != null) return;

            _beaconRoot = new GameObject("OnboardingTargetBeacon");
            _beaconRoot.transform.SetParent(transform, false);

            GameObject diamond = new GameObject("BeaconDiamond");
            diamond.transform.SetParent(_beaconRoot.transform, false);
            MeshFilter mf = diamond.AddComponent<MeshFilter>();
            _beaconMesh = BuildOctahedronMesh();
            mf.sharedMesh = _beaconMesh;
            MeshRenderer mr = diamond.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("ForgeTax/WorkshopLit")
                ?? Shader.Find("Standard");
            _beaconMat = new Material(sh);
            Color warmGold = new Color(1.0f, 0.82f, 0.32f, 1.0f);
            if (_beaconMat.HasProperty(BaseColorId)) _beaconMat.SetColor(BaseColorId, warmGold);
            if (_beaconMat.HasProperty(ColorId)) _beaconMat.SetColor(ColorId, warmGold);
            if (_beaconMat.HasProperty(EmissionColorId))
            {
                _beaconMat.EnableKeyword("_EMISSION");
                _beaconMat.SetColor(EmissionColorId, warmGold * 1.6f);
            }
            mr.sharedMaterial = _beaconMat;
            _beaconDiamond = diamond.transform;

            GameObject lightObj = new GameObject("BeaconLight");
            lightObj.transform.SetParent(_beaconRoot.transform, false);
            lightObj.transform.localPosition = Vector3.zero;
            _beaconLight = lightObj.AddComponent<Light>();
            _beaconLight.type = LightType.Point;
            _beaconLight.color = new Color(1.0f, 0.80f, 0.32f);
            _beaconLight.range = 1.8f;
            _beaconLight.intensity = 0.65f;
            _beaconLight.shadows = LightShadows.None;
        }

        private static Mesh BuildOctahedronMesh()
        {
            Mesh m = new Mesh { name = "OnboardingDiamondMesh" };
            Vector3 top = new Vector3(0f, 0.5f, 0f);
            Vector3 bot = new Vector3(0f, -0.5f, 0f);
            Vector3 n = new Vector3(0f, 0f, 0.5f);
            Vector3 s = new Vector3(0f, 0f, -0.5f);
            Vector3 e = new Vector3(0.5f, 0f, 0f);
            Vector3 w = new Vector3(-0.5f, 0f, 0f);

            m.vertices = new[]
            {
                top, e, n,   top, s, e,   top, w, s,   top, n, w,
                bot, n, e,   bot, e, s,   bot, s, w,   bot, w, n
            };
            int[] tris = new int[24];
            for (int i = 0; i < 24; i++) tris[i] = i;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
