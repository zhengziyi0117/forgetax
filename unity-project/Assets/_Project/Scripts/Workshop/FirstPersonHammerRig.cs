using System;
using UnityEngine;
using UnityEngine.Rendering;
using ForgeTax.Core;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// v24 #3: First-person right-hand blacksmith hammer viewmodel attached dynamically under the player camera.
    /// - Swaps only the mesh under the pivot so a quality change cannot interrupt a strike.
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

        private GameObject _standard;
        private GameObject _detailed;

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
            ForgeQualityProfile.OnProfileChanged += RefreshModel;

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

            RefreshModel(ForgeQualityProfile.Current);
            _rigRoot.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            ForgeQualityProfile.OnProfileChanged -= RefreshModel;
        }

        private void RefreshModel(ForgeVisualProfile profile)
        {
            var prefab = ForgeQualityProfile.AppVisuals?.hammer;
            bool detailed = profile != ForgeVisualProfile.WeChatLite && prefab != null;
            if (detailed && _detailed == null)
            {
                _detailed = WorkshopVisualAssets.InstantiateModel(prefab, _hammerPivot);
            }
            if (!detailed && _standard == null)
            {
                var standard = Resources.Load<GameObject>("Models/Tools/BlacksmithHammer");
                _standard = standard != null ? Instantiate(standard, _hammerPivot, false) : CreateFallback();
                _standard.name = "BlacksmithHammer3D";
                BindStandardMaterials(_standard);
            }
            if (_standard != null) _standard.SetActive(!detailed);
            if (_detailed != null) _detailed.SetActive(detailed);
        }

        private static void BindStandardMaterials(GameObject model)
        {
            foreach (var col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                string key = r.name.ToLowerInvariant();
                r.sharedMaterial = SwordModelLibrary.GetOrCreateMaterial(
                    key.Contains("brass") ? "brass" : key.Contains("leather") ? "wrap_red" :
                    key.Contains("wood") || key == "handle" || key.Contains("tenon") ? "wood" : "dark_iron");
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private GameObject CreateFallback()
        {
            var model = new GameObject("Fallback");
            model.transform.SetParent(_hammerPivot, false);
            // Fallback path: primitive forged hammer
            // 1. Walnut wooden handle (length 0.52m, radius 0.026m)
            CreatePart("Handle", PrimitiveType.Cylinder, model.transform,
                new Vector3(0f, -0.02f, 0f), Vector3.zero, new Vector3(0.052f, 0.26f, 0.052f));

            // Pommel iron cap at bottom of handle
            CreatePart("HandlePommel", PrimitiveType.Cylinder, model.transform,
                new Vector3(0f, -0.285f, 0f), Vector3.zero, new Vector3(0.058f, 0.014f, 0.058f));

            // 2. Six red-brown leather cord wrap rings around lower half of handle (1:1 ref_01_anvil & frame_018)
            for (int i = 0; i < 6; i++)
            {
                float y = -0.235f + i * 0.036f;
                float tilt = (i % 2 == 0) ? 3.5f : -3.5f;
                CreatePart($"LeatherWrap_{i}", PrimitiveType.Cylinder, model.transform,
                    new Vector3(0f, y, 0f), new Vector3(tilt, 0f, 2f), new Vector3(0.060f, 0.012f, 0.060f));
            }

            // 3. Forged iron collar ring where head meets handle
            CreatePart("HeadCollar", PrimitiveType.Cube, model.transform,
                new Vector3(0f, 0.145f, 0f), Vector3.zero, new Vector3(0.078f, 0.028f, 0.095f));

            // 4. Heavy forged-iron square hammerhead (~0.17 x 0.16 x 0.28) with beveled striking faces
            CreatePart("HammerHeadCore", PrimitiveType.Cube, model.transform,
                new Vector3(0f, 0.235f, 0f), Vector3.zero, new Vector3(0.165f, 0.155f, 0.265f));

            // Front & back beveled striking face caps (slightly narrower & longer for chamfer silhouette)
            CreatePart("HammerFaceFront", PrimitiveType.Cube, model.transform,
                new Vector3(0f, 0.235f, 0.140f), Vector3.zero, new Vector3(0.142f, 0.132f, 0.024f));
            CreatePart("HammerFaceBack", PrimitiveType.Cube, model.transform,
                new Vector3(0f, 0.235f, -0.140f), Vector3.zero, new Vector3(0.142f, 0.132f, 0.024f));

            // Top spine ridge & wood tenon peeking through top of hammer eye
            CreatePart("HammerTopTenon", PrimitiveType.Cube, model.transform,
                new Vector3(0f, 0.316f, 0f), Vector3.zero, new Vector3(0.044f, 0.012f, 0.056f));

            return model;
        }

        private static void CreatePart(
            string name,
            PrimitiveType primitive,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;
        }
    }
}
