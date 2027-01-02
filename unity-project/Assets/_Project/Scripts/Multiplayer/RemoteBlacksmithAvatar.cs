using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Articulated 3D Co-op Blacksmith teammate avatar loading one of 4 distinct sculpted
    /// characters from BlacksmithModelLibrary:
    ///   0: smith_ember_master (赤焰老铁匠)
    ///   1: smith_quench_warden (淬火女匠)
    ///   2: smith_jade_artificer (翠玉机巧匠)
    ///   3: smith_arcane_runesmith (秘纹龙匠)
    /// Syncs real 78-sword 3D models (SwordModelLibrary) with tier glow in the left hand,
    /// opposite-phase walk cycles, head pitch tracking, and 2-phase heavy hammer strikes.
    /// </summary>
    public sealed class RemoteBlacksmithAvatar : MonoBehaviour
    {
        public string PlayerId { get; private set; }
        public string Nickname { get; private set; }
        public int Slot { get; private set; }
        public string ArchetypeName { get; private set; } = "";
        public Color AccentColor { get; private set; }
        public string ActiveEmoteText { get; private set; } = "";
        public float EmoteExpiresAt { get; private set; }

        public Vector3 HeadWorldPosition => transform.position + Vector3.up * (1.96f * _archetypeScale);

        private int _builtSlot = -1;
        private float _archetypeScale = 1f;

        private Transform _rigRoot;
        private Transform _torsoPivot;
        private Transform _headPivot;
        private Transform _leftArmPivot;
        private Transform _rightArmPivot;
        private Transform _leftLegPivot;
        private Transform _rightLegPivot;
        private Transform _heldSwordMount;
        private GameObject _heldSwordObj;
        private Renderer[] _heldSwordRenderers;
        private MaterialPropertyBlock _swordMpb;
        private string _equippedSwordForm = "";
        private int _equippedSwordLevel = -1;

        private Vector3 _targetPos;
        private Vector3 _estimatedVel;
        private float _targetYaw;
        private float _targetHeadPitch;
        private float _lastPoseTime;
        private float _walkCycle;
        private float _idleBreathPhase;
        private float _swingTimer;
        private float _showcaseTimer;
        private bool _holdingSword;
        public string WorkshopOwnerId { get; set; } = "";

        public void Initialize(string playerId, string nickname, int slot, Vector3 startPos)
        {
            PlayerId = playerId;
            Nickname = string.IsNullOrEmpty(nickname) ? "队友" : nickname;
            Slot = slot;
            WorkshopOwnerId = playerId;
            _targetPos = new Vector3(startPos.x, 0f, startPos.z);
            transform.position = _targetPos;
            _lastPoseTime = Time.unscaledTime;
            _swordMpb = new MaterialPropertyBlock();

            RebuildArchetype(slot);
        }

        public void UpdateMeta(string nickname, int slot)
        {
            if (!string.IsNullOrEmpty(nickname)) Nickname = nickname;
            Slot = slot;
            if (_builtSlot != slot)
            {
                RebuildArchetype(slot);
            }
        }

        private void RebuildArchetype(int slot)
        {
            _builtSlot = slot;
            ClearHeldSword();
            if (_rigRoot != null)
            {
                _rigRoot.gameObject.SetActive(false);
                Destroy(_rigRoot.gameObject);
            }
            Transform oldRing = transform.Find("FloorRing");
            if (oldRing != null) Destroy(oldRing.gameObject);

            BlacksmithArchetype arch = BlacksmithModelLibrary.GetArchetype(slot);
            ArchetypeName = arch.DisplayName;
            AccentColor = arch.Accent;
            _archetypeScale = arch.Scale;

            // Subtle floor ring tinted by slot color for instant teammate readability
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "FloorRing";
            Collider col = ring.GetComponent<Collider>();
            if (col != null) Destroy(col);
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            ring.transform.localScale = new Vector3(0.84f, 0.01f, 0.84f);
            Renderer rr = ring.GetComponent<Renderer>();
            if (rr != null)
            {
                Shader sh = Shader.Find("ForgeTax/WorkshopLit") ?? Shader.Find("Standard");
                Material rm = new Material(sh);
                Color ringCol = new Color(arch.Accent.r, arch.Accent.g, arch.Accent.b, 0.85f);
                if (rm.HasProperty("_BaseColor")) rm.SetColor("_BaseColor", ringCol);
                if (rm.HasProperty("_Color")) rm.SetColor("_Color", ringCol);
                if (rm.HasProperty("_EmissionColor")) { rm.EnableKeyword("_EMISSION"); rm.SetColor("_EmissionColor", arch.Accent * 0.55f); }
                rr.sharedMaterial = rm;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            _rigRoot = new GameObject($"Rig_{arch.Id}").transform;
            _rigRoot.SetParent(transform, false);
            _rigRoot.localPosition = new Vector3(0f, 0.82f * arch.Scale, 0f);
            _rigRoot.localScale = Vector3.one * arch.Scale;

            // Torso pivot (waist y=0 -> neck y=0.60)
            _torsoPivot = new GameObject("TorsoPivot").transform;
            _torsoPivot.SetParent(_rigRoot, false);
            BlacksmithModelLibrary.InstantiatePart(arch.Id, "torso", _torsoPivot);

            // Head pivot (mounted at neck)
            _headPivot = new GameObject("HeadPivot").transform;
            _headPivot.SetParent(_torsoPivot, false);
            _headPivot.localPosition = new Vector3(0f, 0.59f, 0f);
            BlacksmithModelLibrary.InstantiatePart(arch.Id, "head", _headPivot);

            // Left arm pivot (holds real 78-sword 3D models)
            _leftArmPivot = new GameObject("LeftArmPivot").transform;
            _leftArmPivot.SetParent(_torsoPivot, false);
            _leftArmPivot.localPosition = new Vector3(-arch.ShoulderX, 0.50f, 0.02f);
            BlacksmithModelLibrary.InstantiatePart(arch.Id, "arm_l", _leftArmPivot);

            _heldSwordMount = new GameObject("HeldSwordMount").transform;
            _heldSwordMount.SetParent(_leftArmPivot, false);
            _heldSwordMount.localPosition = new Vector3(-0.02f, -0.45f, 0.22f);
            // Canonical sword OBJ has +X tip, -X grip -> rotate so tip points up-forward
            _heldSwordMount.localRotation = Quaternion.Euler(0f, -90f, 62f);
            _heldSwordMount.localScale = Vector3.one * 0.90f;

            // Right arm pivot (holds distinct sculpted smithing hammer)
            _rightArmPivot = new GameObject("RightArmPivot").transform;
            _rightArmPivot.SetParent(_torsoPivot, false);
            _rightArmPivot.localPosition = new Vector3(arch.ShoulderX, 0.50f, 0.02f);
            BlacksmithModelLibrary.InstantiatePart(arch.Id, "arm_r", _rightArmPivot);

            Transform hammerMount = new GameObject("HammerMount").transform;
            hammerMount.SetParent(_rightArmPivot, false);
            hammerMount.localPosition = new Vector3(0f, -0.45f, 0.14f);
            hammerMount.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            BlacksmithModelLibrary.InstantiatePart(arch.Id, "hammer", hammerMount);

            // Legs pivoted from hip root
            _leftLegPivot = new GameObject("LeftLegPivot").transform;
            _leftLegPivot.SetParent(_rigRoot, false);
            _leftLegPivot.localPosition = new Vector3(-arch.HipX, 0f, 0f);
            BlacksmithModelLibrary.InstantiatePart(arch.Id, "leg_l", _leftLegPivot);

            _rightLegPivot = new GameObject("RightLegPivot").transform;
            _rightLegPivot.SetParent(_rigRoot, false);
            _rightLegPivot.localPosition = new Vector3(arch.HipX, 0f, 0f);
            BlacksmithModelLibrary.InstantiatePart(arch.Id, "leg_r", _rightLegPivot);
        }

        public void ApplyPose(Vector3 pos, float yaw, float pitch, bool holdingSword, int swordLevel, string swordForm, bool swinging)
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _lastPoseTime, 0.05f, 0.5f);
            Vector3 clamped = new Vector3(Mathf.Clamp(pos.x, -3.2f, 3.2f), 0f, Mathf.Clamp(pos.z, -3.8f, 3.4f));
            Vector3 vel = (clamped - _targetPos) / dt;
            if (vel.sqrMagnitude > 25f) vel = Vector3.zero;
            _estimatedVel = vel;
            _targetPos = clamped;
            _targetYaw = yaw;
            _targetHeadPitch = Mathf.Clamp(pitch > 180f ? pitch - 360f : pitch, -28f, 36f);
            _lastPoseTime = now;

            _holdingSword = holdingSword || _showcaseTimer > 0f;
            UpdateHeldSwordVisual(_holdingSword, string.IsNullOrEmpty(swordForm) ? "worn_sword" : swordForm, swordLevel);
            if (swinging) PlaySwingAnimation();
        }

        public void PlaySwingAnimation()
        {
            _swingTimer = 0.34f;
        }

        public void PlayShowcase(string swordForm, int swordLevel, string bannerText)
        {
            _showcaseTimer = 3.6f;
            _holdingSword = true;
            UpdateHeldSwordVisual(true, string.IsNullOrEmpty(swordForm) ? "worn_sword" : swordForm, swordLevel);
            ShowEmote(bannerText, 4.2f);
        }

        public void ShowEmote(string text, float duration = 3.2f)
        {
            ActiveEmoteText = text ?? "";
            EmoteExpiresAt = Time.unscaledTime + duration;
        }

        private void UpdateHeldSwordVisual(bool holding, string formId, int level)
        {
            if (_heldSwordMount == null) return;
            if (!holding)
            {
                if (_heldSwordObj != null) _heldSwordObj.SetActive(false);
                return;
            }

            if (_heldSwordObj == null || _equippedSwordForm != formId)
            {
                ClearHeldSword();
                _equippedSwordForm = formId;
                _equippedSwordLevel = -1;
                _heldSwordObj = SwordModelLibrary.InstantiateSwordModel(formId, _heldSwordMount, out _heldSwordRenderers);
            }
            if (_heldSwordObj != null && !_heldSwordObj.activeSelf)
            {
                _heldSwordObj.SetActive(true);
            }
            if (_heldSwordObj != null && _equippedSwordLevel != level && _heldSwordRenderers != null)
            {
                _equippedSwordLevel = level;
                var proxySword = new Sword { Level = level, PeakLevel = level };
                SwordModelLibrary.ApplyForgeState(_heldSwordRenderers, proxySword, false, false, 0f, _swordMpb, out _, out _);
            }
        }

        private void ClearHeldSword()
        {
            if (_heldSwordObj != null)
            {
                _heldSwordObj.SetActive(false);
                _heldSwordObj.transform.SetParent(null, false);
                Destroy(_heldSwordObj);
                _heldSwordObj = null;
                _heldSwordRenderers = null;
            }
            _equippedSwordForm = "";
            _equippedSwordLevel = -1;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float age = Mathf.Clamp(Time.unscaledTime - _lastPoseTime, 0f, 0.15f);
            Vector3 desiredPos = _targetPos + _estimatedVel * age;
            Vector3 prevPos = transform.position;
            transform.position = Vector3.Lerp(prevPos, desiredPos, 1f - Mathf.Exp(-10f * dt));

            float curYaw = transform.eulerAngles.y;
            float nextYaw = Mathf.LerpAngle(curYaw, _targetYaw, 1f - Mathf.Exp(-12f * dt));
            transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);

            float moveSpeed = (transform.position - prevPos).magnitude / Mathf.Max(0.001f, dt);
            bool walking = moveSpeed > 0.14f;

            if (_rigRoot != null)
            {
                if (walking)
                {
                    _walkCycle += dt * Mathf.Clamp(moveSpeed * 5.2f, 6.5f, 12.5f);
                    float stride = Mathf.Sin(_walkCycle);
                    float bounce = Mathf.Abs(Mathf.Cos(_walkCycle)) * 0.045f;
                    _rigRoot.localPosition = new Vector3(0f, (0.82f + bounce) * _archetypeScale, 0f);

                    if (_leftLegPivot != null) _leftLegPivot.localRotation = Quaternion.Euler(stride * 34f, 0f, 0f);
                    if (_rightLegPivot != null) _rightLegPivot.localRotation = Quaternion.Euler(-stride * 34f, 0f, 0f);
                    if (_leftArmPivot != null && !_holdingSword && _showcaseTimer <= 0f)
                        _leftArmPivot.localRotation = Quaternion.Euler(-stride * 22f, 0f, 0f);
                }
                else
                {
                    _idleBreathPhase += dt * 2.2f;
                    float breath = Mathf.Sin(_idleBreathPhase) * 0.012f;
                    _rigRoot.localPosition = new Vector3(0f, (0.82f + breath) * _archetypeScale, 0f);
                    if (_leftLegPivot != null) _leftLegPivot.localRotation = Quaternion.Lerp(_leftLegPivot.localRotation, Quaternion.identity, dt * 10f);
                    if (_rightLegPivot != null) _rightLegPivot.localRotation = Quaternion.Lerp(_rightLegPivot.localRotation, Quaternion.identity, dt * 10f);
                }
            }

            if (_showcaseTimer > 0f)
            {
                _showcaseTimer = Mathf.Max(0f, _showcaseTimer - dt);
                float spin = (3.6f - _showcaseTimer) * 140f;
                if (_leftArmPivot != null)
                    _leftArmPivot.localRotation = Quaternion.Lerp(_leftArmPivot.localRotation, Quaternion.Euler(-134f, 16f, -10f), dt * 11f);
                if (_heldSwordMount != null)
                {
                    _heldSwordMount.localRotation = Quaternion.Euler(0f, -90f + spin, 78f);
                    _heldSwordMount.localScale = Vector3.one * 1.12f;
                }
            }
            else
            {
                if (_heldSwordMount != null)
                {
                    _heldSwordMount.localRotation = Quaternion.Lerp(_heldSwordMount.localRotation, Quaternion.Euler(0f, -90f, 62f), dt * 10f);
                    _heldSwordMount.localScale = Vector3.Lerp(_heldSwordMount.localScale, Vector3.one * 0.90f, dt * 10f);
                }
                if (_leftArmPivot != null && _holdingSword)
                {
                    _leftArmPivot.localRotation = Quaternion.Lerp(_leftArmPivot.localRotation, Quaternion.Euler(-38f, 10f, 0f), dt * 10f);
                }
            }

            if (_headPivot != null)
            {
                _headPivot.localRotation = Quaternion.Lerp(_headPivot.localRotation, Quaternion.Euler(_targetHeadPitch * 0.55f, 0f, 0f), dt * 9f);
            }

            if (_swingTimer > 0f)
            {
                _swingTimer = Mathf.Max(0f, _swingTimer - dt);
                float p = 1f - (_swingTimer / 0.34f); // 0 -> 1
                float armAngle = p < 0.36f
                    ? Mathf.Lerp(0f, -95f, p / 0.36f)
                    : Mathf.Lerp(-95f, 58f, (p - 0.36f) / 0.64f);
                float torsoLean = p < 0.36f
                    ? Mathf.Lerp(0f, -12f, p / 0.36f)
                    : Mathf.Lerp(-12f, 16f, (p - 0.36f) / 0.64f);
                if (_rightArmPivot != null) _rightArmPivot.localRotation = Quaternion.Euler(armAngle, 0f, 0f);
                if (_torsoPivot != null) _torsoPivot.localRotation = Quaternion.Euler(torsoLean, 0f, 0f);
            }
            else
            {
                if (_rightArmPivot != null)
                {
                    float idleArm = walking ? Mathf.Sin(_walkCycle) * 20f : 0f;
                    _rightArmPivot.localRotation = Quaternion.Lerp(_rightArmPivot.localRotation, Quaternion.Euler(idleArm, 0f, 0f), dt * 10f);
                }
                if (_torsoPivot != null)
                {
                    float twist = walking ? Mathf.Sin(_walkCycle) * 6f : 0f;
                    _torsoPivot.localRotation = Quaternion.Lerp(_torsoPivot.localRotation, Quaternion.Euler(0f, twist, 0f), dt * 8f);
                }
            }

            if (!string.IsNullOrEmpty(ActiveEmoteText) && Time.unscaledTime >= EmoteExpiresAt)
            {
                ActiveEmoteText = "";
            }
        }
    }
}
