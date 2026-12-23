using System.Collections.Generic;
using UnityEngine;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Handles two diegetic 3D feedback layers with zero extra textures/shaders and zero material leaks:
    /// 1. Soft warm-gold station emission highlight via MaterialPropertyBlock when the crosshair aims at an interactable.
    /// 2. Warm-gold pulsing 3D diamond beacon + ground ring + soft body glow for Day 1 immersive onboarding.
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

        private WorkshopInteractable _onboardingGlowTarget;
        private readonly List<Renderer> _onboardingGlowRenderers = new List<Renderer>(16);
        private readonly List<MaterialPropertyBlock> _onboardingGlowSaved = new List<MaterialPropertyBlock>(16);

        private GameObject _beaconRoot;
        private Transform _beaconDiamond;
        private Transform _beaconRing;
        private Light _beaconLight;
        private Material _beaconMat;
        private Material _ringMat;
        private Mesh _beaconMesh;
        private Mesh _ringMesh;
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
            ClearOnboardingGlow();
            if (_beaconMat != null)
            {
                Destroy(_beaconMat);
                _beaconMat = null;
            }
            if (_ringMat != null)
            {
                Destroy(_ringMat);
                _ringMat = null;
            }
            if (_beaconMesh != null)
            {
                Destroy(_beaconMesh);
                _beaconMesh = null;
            }
            if (_ringMesh != null)
            {
                Destroy(_ringMesh);
                _ringMesh = null;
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
            CollectRenderers(ResolveHighlightRoot(target), _highlightedRenderers, _savedBlocks);
            ApplyHighlightPulse();
        }

        public void ClearHoverHighlight()
        {
            RestoreBlocks(_highlightedRenderers, _savedBlocks);
            _highlightedRenderers.Clear();
            _savedBlocks.Clear();
            _hoveredTarget = null;
        }

        private static Transform ResolveHighlightRoot(WorkshopInteractable target)
        {
            if (target == null) return null;
            if (target.kind == InteractableKind.VendingSlot)
            {
                VendingMachineStation vms = target.transform.parent != null
                    ? target.transform.parent.GetComponent<VendingMachineStation>()
                    : target.GetComponentInParent<VendingMachineStation>();
                GameObject bayModel = vms != null ? vms.GetBayModelRoot(target.slotIndex) : null;
                return bayModel != null ? bayModel.transform : null;
            }
            if (target.kind == InteractableKind.VendingReroll)
            {
                Transform btn = target.transform.parent != null ? target.transform.parent.Find("VendingRefreshButton_v25") : null;
                return btn != null ? btn : null;
            }
            if (target.gameObject.name.EndsWith("_InteractHit") && target.transform.parent != null)
            {
                return target.transform.parent;
            }
            Renderer selfR = target.GetComponentInChildren<Renderer>(false);
            if (selfR != null) return target.transform;
            return target.transform.parent != null ? target.transform.parent : target.transform;
        }

        private static void CollectRenderers(Transform root, List<Renderer> into, List<MaterialPropertyBlock> saved)
        {
            if (root == null) return;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.gameObject.name.Contains("Beacon") || r.gameObject.name.Contains("AnchorRing")) continue;

                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                into.Add(r);
                saved.Add(block);
            }
        }

        private static void RestoreBlocks(List<Renderer> renderers, List<MaterialPropertyBlock> saved)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                Renderer r = renderers[i];
                if (r != null) r.SetPropertyBlock(saved[i]);
            }
        }

        private void ApplyHighlightPulse()
        {
            ApplyGlowPulse(_highlightedRenderers, _savedBlocks, 1f);
        }

        private void ApplyOnboardingGlowPulse()
        {
            // Skip if the same target is already aim-highlighted (avoid double-bright).
            if (_onboardingGlowTarget != null && _onboardingGlowTarget == _hoveredTarget) return;
            ApplyGlowPulse(_onboardingGlowRenderers, _onboardingGlowSaved, 0.5f);
        }

        private void ApplyGlowPulse(List<Renderer> renderers, List<MaterialPropertyBlock> saved, float intensityScale)
        {
            if (_pulseBlock == null) _pulseBlock = new MaterialPropertyBlock();
            float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 4.5f);
            Color glow = new Color(0.58f, 0.42f, 0.12f) * pulse * intensityScale;

            for (int i = 0; i < renderers.Count; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.SetPropertyBlock(saved[i]);
                r.GetPropertyBlock(_pulseBlock);
                Material shared = r.sharedMaterial;
                Color baseEmission = saved[i].HasColor(EmissionColorId)
                    ? saved[i].GetColor(EmissionColorId)
                    : ((shared != null && shared.HasProperty(EmissionColorId)) ? shared.GetColor(EmissionColorId) : Color.black);
                _pulseBlock.SetColor(EmissionColorId, baseEmission + glow);
                r.SetPropertyBlock(_pulseBlock);
            }
        }

        public void UpdateOnboardingBeacon(Vector3 worldPos, bool active)
        {
            UpdateOnboardingBeacon(worldPos, active, null);
        }

        public void UpdateOnboardingBeacon(Vector3 worldPos, bool active, WorkshopInteractable glowTarget)
        {
            _beaconVisible = active;
            _beaconBasePos = worldPos;

            if (!active)
            {
                if (_beaconRoot != null && _beaconRoot.activeSelf)
                {
                    _beaconRoot.SetActive(false);
                }
                ClearOnboardingGlow();
                return;
            }

            EnsureBeaconBuilt();
            if (_beaconRoot == null) return;
            if (!_beaconRoot.activeSelf) _beaconRoot.SetActive(true);
            SetOnboardingGlowTarget(glowTarget);
            TickBeaconTransform();
        }

        private void SetOnboardingGlowTarget(WorkshopInteractable target)
        {
            if (_onboardingGlowTarget == target) return;
            ClearOnboardingGlow();
            if (target == null) return;
            _onboardingGlowTarget = target;
            CollectRenderers(ResolveHighlightRoot(target), _onboardingGlowRenderers, _onboardingGlowSaved);
            ApplyOnboardingGlowPulse();
        }

        private void ClearOnboardingGlow()
        {
            RestoreBlocks(_onboardingGlowRenderers, _onboardingGlowSaved);
            _onboardingGlowRenderers.Clear();
            _onboardingGlowSaved.Clear();
            _onboardingGlowTarget = null;
        }

        private void Update()
        {
            if (_hoveredTarget != null && _highlightedRenderers.Count > 0)
            {
                ApplyHighlightPulse();
            }
            if (_onboardingGlowTarget != null && _onboardingGlowRenderers.Count > 0)
            {
                ApplyOnboardingGlowPulse();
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
            // v26: slightly larger bob + enlarged diamond (~1.35x prior).
            float bob = Mathf.Sin(t * 2.8f) * 0.11f;
            float pulse = 0.85f + 0.22f * Mathf.Sin(t * 3.6f);
            _beaconRoot.transform.position = _beaconBasePos + new Vector3(0f, bob, 0f);
            if (_beaconDiamond != null)
            {
                _beaconDiamond.localRotation = Quaternion.Euler(0f, t * 58f, 0f);
                _beaconDiamond.localScale = new Vector3(0.19f, 0.32f, 0.19f) * (0.94f + 0.08f * Mathf.Sin(t * 3.6f));
            }
            if (_beaconRing != null)
            {
                float ringPulse = 0.92f + 0.10f * Mathf.Sin(t * 2.2f);
                _beaconRing.localScale = new Vector3(ringPulse, 1f, ringPulse);
                _beaconRing.localPosition = new Vector3(0f, -(_beaconBasePos.y > 0.2f ? 0.95f : 0.05f) - bob, 0f);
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

            // Ground / pedestal warm-gold ring (same unlit material path, no extra lights).
            GameObject ring = new GameObject("AnchorRing");
            ring.transform.SetParent(_beaconRoot.transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.95f, 0f);
            MeshFilter rmf = ring.AddComponent<MeshFilter>();
            _ringMesh = BuildRingMesh(0.42f, 0.52f, 28);
            rmf.sharedMesh = _ringMesh;
            MeshRenderer rmr = ring.AddComponent<MeshRenderer>();
            rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rmr.receiveShadows = false;
            _ringMat = new Material(sh);
            Color ringColor = new Color(1.0f, 0.78f, 0.28f, 0.85f);
            if (_ringMat.HasProperty(BaseColorId)) _ringMat.SetColor(BaseColorId, ringColor);
            if (_ringMat.HasProperty(ColorId)) _ringMat.SetColor(ColorId, ringColor);
            if (_ringMat.HasProperty(EmissionColorId))
            {
                _ringMat.EnableKeyword("_EMISSION");
                _ringMat.SetColor(EmissionColorId, ringColor * 1.1f);
            }
            rmr.sharedMaterial = _ringMat;
            _beaconRing = ring.transform;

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

        private static Mesh BuildRingMesh(float innerRadius, float outerRadius, int segments)
        {
            Mesh m = new Mesh { name = "OnboardingAnchorRingMesh" };
            int vCount = segments * 2;
            var verts = new Vector3[vCount];
            var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * innerRadius, 0f, sa * innerRadius);
                verts[i * 2 + 1] = new Vector3(ca * outerRadius, 0f, sa * outerRadius);
                int ni = (i + 1) % segments;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = i * 2 + 1;
                tris[t + 2] = ni * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = ni * 2 + 1;
                tris[t + 5] = ni * 2;
            }
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
