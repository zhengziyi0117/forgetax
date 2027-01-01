using System;
using UnityEngine;
using UnityEngine.Rendering;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// v24 #3: First-person right-hand blacksmith hammer viewmodel attached dynamically under the player camera.
    /// - Procedural dark forged-iron square hammerhead + walnut wood handle + 6 red-brown leather cord wrap rings.
    /// - Uses process-wide cached static materials (zero per-instance material leaks, ShadowCastingMode.Off).
    /// - 5-phase weighted swing (Windup -> Apex -> Cubic Ease-In Downswing -> Exact Impact Frame -> Hitstop -> Damped Recoil)
    ///   matching ref_01_anvil.jpg & trailer_frames/frame_018.jpg.
    /// - Strict single-hammer mutual exclusion with AnvilSwordVisual static hammer.
    /// </summary>
    public sealed class FirstPersonHammerRig : MonoBehaviour
    {
        private enum SwingPhase
        {
            Idle = 0,
            Windup = 1,
            Apex = 2,
            Downswing = 3,
            Hitstop = 4,
            Recoil = 5
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SpecContrastId = Shader.PropertyToID("_SpecContrast");

        private static Material _sharedIronMat;
        private static Material _sharedWoodMat;
        private static Material _sharedLeatherMat;
        private static Material _sharedBrassMat;
        private static bool _highQualityMats;

        public static void ApplyVisualProfile(bool highQuality)
        {
            _highQualityMats = highQuality;
            if (_sharedIronMat != null) ApplyMatProfile(_sharedIronMat, 0.52f, 0.28f, 0.55f, highQuality);
            if (_sharedWoodMat != null) ApplyMatProfile(_sharedWoodMat, 0.02f, 0.22f, 0.50f, highQuality);
            if (_sharedLeatherMat != null) ApplyMatProfile(_sharedLeatherMat, 0.04f, 0.24f, 0.50f, highQuality);
            if (_sharedBrassMat != null) ApplyMatProfile(_sharedBrassMat, 0.68f, 0.32f, 0.40f, highQuality);
        }

        private static void ApplyMatProfile(Material m, float baseMetal, float baseSmooth, float baseBump, bool highQuality)
        {
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, highQuality ? Mathf.Clamp01(baseMetal + 0.06f) : baseMetal);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, highQuality ? Mathf.Clamp01(baseSmooth + 0.06f) : baseSmooth);
            if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, highQuality ? Mathf.Clamp(baseBump + 0.20f, 0.1f, 1.3f) : baseBump);
        }

        // 20:9 landscape first-person poses matching ref_01_anvil.jpg (idle) & frame_018.jpg (impact)
        private static readonly Vector3 IdleLocalPos = new Vector3(0.36f, -0.25f, 0.62f);
        private static readonly Vector3 IdleLocalEuler = new Vector3(16f, -24f, 20f);
        private static readonly Vector3 LoweredOffset = new Vector3(0.14f, -0.52f, -0.10f);

        private static readonly Vector3 WindupLocalPos = new Vector3(0.45f, -0.02f, 0.56f);
        private static readonly Vector3 WindupLocalEuler = new Vector3(-28f, -18f, 34f);

        private static readonly Vector3 ImpactLocalPos = new Vector3(0.15f, 0.03f, 0.64f);
        private static readonly Vector3 ImpactLocalEuler = new Vector3(4f, -8f, 86f);

        private const float EquipBlendDuration = 0.18f;
        private const float WindupDuration = 0.10f;
        private const float HoldWindupDuration = 0.065f;
        private const float ApexDuration = 0.02f;
        private const float DownswingDuration = 0.055f;
        private const float RecoilDuration = 0.16f;

        private Transform _rigRoot;
        private Transform _hammerPivot;
        private WorkshopCameraRig _cameraRig;

        private bool _equipped;
        private float _equipBlend; // 0 = lowered/hidden, 1 = raised in hand
        private float _breathTimer;

        private SwingPhase _phase = SwingPhase.Idle;
        private float _phaseTimer;
        private float _activeWindupDur = WindupDuration;
        private float _hitstopDur = 0.042f;
        private Action _pendingImpactCallback;
        private Vector3 _windupStartPos;
        private Quaternion _windupStartRot;

        public bool IsEquipped => _equipped;
        public bool IsVisible => _rigRoot != null && _rigRoot.gameObject.activeSelf && _equipBlend > 0.01f;
        public bool IsSwinging => _phase != SwingPhase.Idle;
        public int SwingCount { get; private set; }

        public void Initialize(WorkshopCameraRig rig)
        {
            _cameraRig = rig;
            EnsureHammerBuilt();
        }

        public void SetEquipped(bool equipped, bool immediate = false)
        {
            EnsureHammerBuilt();
            if (_equipped == equipped && !immediate) return;
            _equipped = equipped;

            if (!equipped && _phase != SwingPhase.Idle)
            {
                CancelSwing();
            }

            if (immediate || !Application.isPlaying)
            {
                _equipBlend = equipped ? 1f : 0f;
                if (_rigRoot != null)
                {
                    _rigRoot.gameObject.SetActive(_equipped);
                    if (_equipped)
                    {
                        ApplyCurrentTransform(0f);
                    }
                }
            }
            else if (_equipped && _rigRoot != null && !_rigRoot.gameObject.activeSelf)
            {
                _rigRoot.gameObject.SetActive(true);
            }
        }

        public void BeginChoreographedSwing(bool isHoldRepeat, Action onImpactFrame)
        {
            EnsureHammerBuilt();
            if (!_equipped)
            {
                SetEquipped(true, immediate: true);
            }

            _pendingImpactCallback = onImpactFrame;
            _activeWindupDur = isHoldRepeat ? HoldWindupDuration : WindupDuration;
            _windupStartPos = _hammerPivot != null ? _hammerPivot.localPosition : IdleLocalPos;
            _windupStartRot = _hammerPivot != null ? _hammerPivot.localRotation : Quaternion.Euler(IdleLocalEuler);
            _phaseTimer = 0f;
            _phase = SwingPhase.Windup;
            SwingCount++;

            if (_cameraRig != null && Application.isPlaying)
            {
                _cameraRig.TriggerWindupLift();
            }
        }

        public void ApplyImpactHitstop(StrikeOutcome outcome)
        {
            _hitstopDur = GetHitstopDuration(outcome);
            if (_phase == SwingPhase.Downswing)
            {
                _phase = SwingPhase.Hitstop;
                _phaseTimer = 0f;
            }
        }

        public void CancelSwing()
        {
            _pendingImpactCallback = null;
            _phase = SwingPhase.Idle;
            _phaseTimer = 0f;
            if (_hammerPivot != null)
            {
                _hammerPivot.localPosition = IdleLocalPos;
                _hammerPivot.localRotation = Quaternion.Euler(IdleLocalEuler);
            }
        }

        /// <summary>
        /// Deterministic pose helper for headless verification / 20:9 screenshot capture.
        /// swingNormalized: 0 = idle right-hand pose, 1 = exact impact frame pressing sword blade.
        /// </summary>
        public void SetPoseForScreenshot(bool equipped, float swingNormalized)
        {
            EnsureHammerBuilt();
            _equipped = equipped;
            _equipBlend = equipped ? 1f : 0f;
            _phase = SwingPhase.Idle;
            if (_rigRoot != null) _rigRoot.gameObject.SetActive(equipped);
            if (!equipped || _hammerPivot == null) return;

            float t = Mathf.Clamp01(swingNormalized);
            if (t <= 0.001f)
            {
                _hammerPivot.localPosition = IdleLocalPos;
                _hammerPivot.localRotation = Quaternion.Euler(IdleLocalEuler);
            }
            else if (t >= 0.999f)
            {
                _hammerPivot.localPosition = ImpactLocalPos;
                _hammerPivot.localRotation = Quaternion.Euler(ImpactLocalEuler);
            }
            else
            {
                _hammerPivot.localPosition = Vector3.Lerp(WindupLocalPos, ImpactLocalPos, t * t * t);
                _hammerPivot.localRotation = Quaternion.Slerp(Quaternion.Euler(WindupLocalEuler), Quaternion.Euler(ImpactLocalEuler), t * t * t);
            }
        }

        private static float GetHitstopDuration(StrikeOutcome outcome)
        {
            switch (outcome)
            {
                case StrikeOutcome.GreatSuccess: return 0.058f;
                case StrikeOutcome.Destroy:
                case StrikeOutcome.PendingShatter: return 0.060f;
                case StrikeOutcome.Damage: return 0.045f;
                case StrikeOutcome.Success: return 0.042f;
                default: return 0.030f;
            }
        }

        private void LateUpdate()
        {
            if (_rigRoot == null || _hammerPivot == null) return;
            float dt = Time.deltaTime;

            // Smooth equip/lower blend
            float targetBlend = _equipped ? 1f : 0f;
            if (!Mathf.Approximately(_equipBlend, targetBlend))
            {
                float step = dt / EquipBlendDuration;
                _equipBlend = Mathf.MoveTowards(_equipBlend, targetBlend, step);
            }

            if (_equipBlend <= 0.001f && !_equipped)
            {
                if (_rigRoot.gameObject.activeSelf) _rigRoot.gameObject.SetActive(false);
                return;
            }
            if (!_rigRoot.gameObject.activeSelf) _rigRoot.gameObject.SetActive(true);

            ApplyCurrentTransform(dt);
        }

        private void ApplyCurrentTransform(float dt)
        {
            _breathTimer += dt * 2.1f;

            Vector3 targetPos = IdleLocalPos;
            Quaternion targetRot = Quaternion.Euler(IdleLocalEuler);

            switch (_phase)
            {
                case SwingPhase.Idle:
                {
                    float bx = Mathf.Cos(_breathTimer * 0.65f) * 0.005f;
                    float by = Mathf.Sin(_breathTimer) * 0.007f;
                    targetPos = IdleLocalPos + new Vector3(bx, by, 0f);
                    targetRot = Quaternion.Euler(IdleLocalEuler + new Vector3(by * 140f, 0f, -bx * 180f));
                    break;
                }
                case SwingPhase.Windup:
                {
                    _phaseTimer += dt;
                    float u = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.01f, _activeWindupDur));
                    float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                    targetPos = Vector3.Lerp(_windupStartPos, WindupLocalPos, easeOut);
                    targetRot = Quaternion.Slerp(_windupStartRot, Quaternion.Euler(WindupLocalEuler), easeOut);
                    if (u >= 1f)
                    {
                        _phase = SwingPhase.Apex;
                        _phaseTimer = 0f;
                    }
                    break;
                }
                case SwingPhase.Apex:
                {
                    _phaseTimer += dt;
                    targetPos = WindupLocalPos;
                    targetRot = Quaternion.Euler(WindupLocalEuler);
                    if (_phaseTimer >= ApexDuration)
                    {
                        _phase = SwingPhase.Downswing;
                        _phaseTimer = 0f;
                    }
                    break;
                }
                case SwingPhase.Downswing:
                {
                    _phaseTimer += dt;
                    float u = Mathf.Clamp01(_phaseTimer / DownswingDuration);
                    float cubicIn = u * u * u;
                    targetPos = Vector3.Lerp(WindupLocalPos, ImpactLocalPos, cubicIn);
                    targetRot = Quaternion.Slerp(Quaternion.Euler(WindupLocalEuler), Quaternion.Euler(ImpactLocalEuler), cubicIn);
                    if (u >= 1f)
                    {
                        targetPos = ImpactLocalPos;
                        targetRot = Quaternion.Euler(ImpactLocalEuler);
                        _hammerPivot.localPosition = targetPos;
                        _hammerPivot.localRotation = targetRot;

                        Action cb = _pendingImpactCallback;
                        _pendingImpactCallback = null;
                        _phase = SwingPhase.Hitstop;
                        _phaseTimer = 0f;
                        cb?.Invoke();
                    }
                    break;
                }
                case SwingPhase.Hitstop:
                {
                    _phaseTimer += dt;
                    float vib = Mathf.Sin(_phaseTimer * 180f) * 0.0035f;
                    targetPos = ImpactLocalPos + new Vector3(vib, -Mathf.Abs(vib) * 0.6f, 0f);
                    targetRot = Quaternion.Euler(ImpactLocalEuler);
                    if (_phaseTimer >= _hitstopDur)
                    {
                        _phase = SwingPhase.Recoil;
                        _phaseTimer = 0f;
                    }
                    break;
                }
                case SwingPhase.Recoil:
                {
                    _phaseTimer += dt;
                    float u = Mathf.Clamp01(_phaseTimer / RecoilDuration);
                    // Damped-spring heavy return to idle
                    float spring = Mathf.Exp(-5.5f * u) * Mathf.Cos(u * Mathf.PI * 1.45f);
                    float blend = Mathf.Clamp01(1f - spring);
                    targetPos = Vector3.LerpUnclamped(ImpactLocalPos, IdleLocalPos, blend);
                    targetRot = Quaternion.SlerpUnclamped(Quaternion.Euler(ImpactLocalEuler), Quaternion.Euler(IdleLocalEuler), blend);
                    if (u >= 1f)
                    {
                        _phase = SwingPhase.Idle;
                        _phaseTimer = 0f;
                        targetPos = IdleLocalPos;
                        targetRot = Quaternion.Euler(IdleLocalEuler);
                    }
                    break;
                }
            }

            float smoothEquip = _equipBlend * _equipBlend * (3f - 2f * _equipBlend);
            Vector3 equipShift = Vector3.Lerp(LoweredOffset, Vector3.zero, smoothEquip);
            _hammerPivot.localPosition = targetPos + equipShift;
            _hammerPivot.localRotation = targetRot;
        }

        private void EnsureHammerBuilt()
        {
            if (_rigRoot != null) return;
            EnsureSharedMaterials();

            GameObject root = new GameObject("FirstPersonHammer_Viewmodel");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            _rigRoot = root.transform;

            GameObject pivot = new GameObject("HammerPivot");
            pivot.transform.SetParent(_rigRoot, false);
            pivot.transform.localPosition = IdleLocalPos;
            pivot.transform.localRotation = Quaternion.Euler(IdleLocalEuler);
            pivot.transform.localScale = Vector3.one;
            _hammerPivot = pivot.transform;

            // Primary path: sculpted multi-material BlacksmithHammer.obj from Resources/Models/Tools/
            GameObject sculptedPrefab = Resources.Load<GameObject>("Models/Tools/BlacksmithHammer");
            if (sculptedPrefab != null)
            {
                GameObject inst = Instantiate(sculptedPrefab, _hammerPivot, false);
                inst.name = "BlacksmithHammer3D";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (Collider col in inst.GetComponentsInChildren<Collider>(true))
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    // BlacksmithHammer.obj imports as a single multi-submesh MeshRenderer (wood/brass/leather/iron);
                    // map EVERY slot in sharedMaterials rather than only slot 0 (sharedMaterial), otherwise slots 1..3
                    // stay on Unity's auto-imported URP Lit .mtl materials and blow out to pure white under anvil spots.
                    Material[] mats = r.sharedMaterials;
                    if (mats != null && mats.Length > 0)
                    {
                        bool changed = false;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            string matName = mats[i] != null ? mats[i].name : "";
                            string key = (r.gameObject.name + " " + matName).ToLowerInvariant();
                            Material target;
                            if (key.Contains("brass") || key.Contains("gold")) target = _sharedBrassMat;
                            else if (key.Contains("leather") || key.Contains("wrap")) target = _sharedLeatherMat;
                            else if (key.Contains("wood") || key.Contains("handle")) target = _sharedWoodMat;
                            else target = _sharedIronMat;
                            if (mats[i] != target)
                            {
                                mats[i] = target;
                                changed = true;
                            }
                        }
                        if (changed) r.sharedMaterials = mats;
                    }
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                _rigRoot.gameObject.SetActive(false);
                return;
            }

            // Fallback path: primitive forged hammer
            // 1. Walnut wooden handle (length 0.52m, radius 0.026m)
            CreatePart("Handle", PrimitiveType.Cylinder, _hammerPivot,
                new Vector3(0f, -0.02f, 0f), Vector3.zero, new Vector3(0.052f, 0.26f, 0.052f), _sharedWoodMat);

            // Pommel iron cap at bottom of handle
            CreatePart("HandlePommel", PrimitiveType.Cylinder, _hammerPivot,
                new Vector3(0f, -0.285f, 0f), Vector3.zero, new Vector3(0.058f, 0.014f, 0.058f), _sharedIronMat);

            // 2. Six red-brown leather cord wrap rings around lower half of handle (1:1 ref_01_anvil & frame_018)
            for (int i = 0; i < 6; i++)
            {
                float y = -0.235f + i * 0.036f;
                float tilt = (i % 2 == 0) ? 3.5f : -3.5f;
                CreatePart($"LeatherWrap_{i}", PrimitiveType.Cylinder, _hammerPivot,
                    new Vector3(0f, y, 0f), new Vector3(tilt, 0f, 2f), new Vector3(0.060f, 0.012f, 0.060f), _sharedLeatherMat);
            }

            // 3. Forged iron collar ring where head meets handle
            CreatePart("HeadCollar", PrimitiveType.Cube, _hammerPivot,
                new Vector3(0f, 0.145f, 0f), Vector3.zero, new Vector3(0.078f, 0.028f, 0.095f), _sharedIronMat);

            // 4. Heavy forged-iron square hammerhead (~0.17 x 0.16 x 0.28) with beveled striking faces
            CreatePart("HammerHeadCore", PrimitiveType.Cube, _hammerPivot,
                new Vector3(0f, 0.235f, 0f), Vector3.zero, new Vector3(0.165f, 0.155f, 0.265f), _sharedIronMat);

            // Front & back beveled striking face caps (slightly narrower & longer for chamfer silhouette)
            CreatePart("HammerFaceFront", PrimitiveType.Cube, _hammerPivot,
                new Vector3(0f, 0.235f, 0.140f), Vector3.zero, new Vector3(0.142f, 0.132f, 0.024f), _sharedIronMat);
            CreatePart("HammerFaceBack", PrimitiveType.Cube, _hammerPivot,
                new Vector3(0f, 0.235f, -0.140f), Vector3.zero, new Vector3(0.142f, 0.132f, 0.024f), _sharedIronMat);

            // Top spine ridge & wood tenon peeking through top of hammer eye
            CreatePart("HammerTopTenon", PrimitiveType.Cube, _hammerPivot,
                new Vector3(0f, 0.316f, 0f), Vector3.zero, new Vector3(0.044f, 0.012f, 0.056f), _sharedWoodMat);

            _rigRoot.gameObject.SetActive(false);
        }

        private static void CreatePart(
            string name,
            PrimitiveType primitive,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material sharedMat)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = sharedMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static void EnsureSharedMaterials()
        {
            Shader sh = Shader.Find("ForgeTax/WorkshopLit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            if (_sharedIronMat == null)
            {
                _sharedIronMat = CreateMat(sh, "Mat_FPHammer_ForgedIron",
                    new Color(0.14f, 0.135f, 0.138f), 0.52f, 0.28f, "metal", specContrast: 0.85f);
            }
            if (_sharedWoodMat == null)
            {
                _sharedWoodMat = CreateMat(sh, "Mat_FPHammer_WalnutWood",
                    new Color(0.28f, 0.18f, 0.115f), 0.02f, 0.22f, "wood", specContrast: 0.80f);
            }
            if (_sharedLeatherMat == null)
            {
                _sharedLeatherMat = CreateMat(sh, "Mat_FPHammer_LeatherWrap",
                    new Color(0.42f, 0.17f, 0.12f), 0.04f, 0.24f, "wood", specContrast: 0.80f);
            }
            if (_sharedBrassMat == null)
            {
                _sharedBrassMat = CreateMat(sh, "Mat_FPHammer_BrassCollar",
                    new Color(0.48f, 0.36f, 0.16f), 0.68f, 0.32f, "metal", specContrast: 0.85f);
            }
            ApplyVisualProfile(_highQualityMats);
        }

        private static Material CreateMat(Shader sh, string name, Color color, float metallic, float smoothness, string texPrefix, float specContrast = 0.85f)
        {
            Material m = new Material(sh) { name = name, hideFlags = HideFlags.DontSave };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metallic);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            if (m.HasProperty(SpecContrastId)) m.SetFloat(SpecContrastId, specContrast);
            if (m.HasProperty(EmissionColorId))
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, Color.black);
            }

            Texture2D albedo = Resources.Load<Texture2D>("RelicTex/" + texPrefix + "_albedo");
            if (albedo != null && m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, albedo);
            Texture2D normal = Resources.Load<Texture2D>("RelicTex/" + texPrefix + "_normal");
            if (normal != null && m.HasProperty(BumpMapId))
            {
                m.SetTexture(BumpMapId, normal);
                if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, 0.50f);
            }
            return m;
        }
    }
}
