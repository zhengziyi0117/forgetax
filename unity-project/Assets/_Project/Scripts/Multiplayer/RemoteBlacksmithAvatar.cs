using UnityEngine;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Stylized low-poly 3D teammate Blacksmith avatar built purely at runtime
    /// with ForgeTax/WorkshopLit (guaranteed URP shader on Android &amp; WeChat MiniGame).
    /// Includes velocity-damped anti-jitter smoothing for 200ms+ RTT connections.
    /// </summary>
    public sealed class RemoteBlacksmithAvatar : MonoBehaviour
    {
        public string PlayerId { get; private set; }
        public string Nickname { get; private set; }
        public int Slot { get; private set; }
        public Color AccentColor { get; private set; }
        public string ActiveEmoteText { get; private set; } = "";
        public float EmoteExpiresAt { get; private set; }

        public Vector3 HeadWorldPosition => transform.position + Vector3.up * 1.94f;

        private Transform _bodyRoot;
        private Transform _rightArmPivot;
        private Transform _leftArmPivot;
        private GameObject _heldSwordVisual;
        private Renderer _heldBladeRenderer;

        private Vector3 _targetPos;
        private Vector3 _estimatedVel;
        private float _targetYaw;
        private float _lastPoseTime;
        private float _bobPhase;
        private float _swingTimer;
        private bool _holdingSword;
        private int _swordLevel;

        private static Material MakeMat(Color color, float smoothness = 0.25f, float metallic = 0.1f, Color? emission = null)
        {
            Shader sh = Shader.Find("ForgeTax/WorkshopLit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col); // Never block local raycasts!
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        public void Initialize(string playerId, string nickname, int slot, Vector3 startPos)
        {
            PlayerId = playerId;
            Nickname = string.IsNullOrEmpty(nickname) ? "队友" : nickname;
            Slot = slot;
            AccentColor = CoopConstants.GetSlotColor(slot);
            _targetPos = new Vector3(startPos.x, 0f, startPos.z);
            transform.position = _targetPos;
            _lastPoseTime = Time.unscaledTime;

            BuildGeometry();
        }

        public void UpdateMeta(string nickname, int slot)
        {
            if (!string.IsNullOrEmpty(nickname)) Nickname = nickname;
            Slot = slot;
            AccentColor = CoopConstants.GetSlotColor(slot);
        }

        private void BuildGeometry()
        {
            _bodyRoot = new GameObject("BodyRoot").transform;
            _bodyRoot.SetParent(transform, false);

            Material ironMat = MakeMat(new Color(0.22f, 0.21f, 0.23f, 1f), 0.45f, 0.72f);
            Material leatherMat = MakeMat(new Color(0.36f, 0.22f, 0.13f, 1f), 0.18f, 0.05f);
            Material accentMat = MakeMat(AccentColor, 0.35f, 0.3f, AccentColor * 0.32f);
            Material visorMat = MakeMat(AccentColor, 0.8f, 0.1f, AccentColor * 1.4f);
            Material woodMat = MakeMat(new Color(0.38f, 0.24f, 0.12f, 1f), 0.15f, 0.0f);
            Material bladeMat = MakeMat(new Color(0.84f, 0.87f, 0.92f, 1f), 0.78f, 0.85f);

            // Legs / boots
            AddPart(_bodyRoot, "LegL", PrimitiveType.Capsule, new Vector3(-0.14f, 0.42f, 0f), new Vector3(0.18f, 0.42f, 0.18f), leatherMat);
            AddPart(_bodyRoot, "LegR", PrimitiveType.Capsule, new Vector3(0.14f, 0.42f, 0f), new Vector3(0.18f, 0.42f, 0.18f), leatherMat);

            // Leather apron torso + belt
            AddPart(_bodyRoot, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.05f, 0f), new Vector3(0.46f, 0.62f, 0.28f), leatherMat);
            AddPart(_bodyRoot, "ChestPlate", PrimitiveType.Cube, new Vector3(0f, 1.18f, 0.02f), new Vector3(0.48f, 0.28f, 0.30f), ironMat);
            AddPart(_bodyRoot, "Belt", PrimitiveType.Cube, new Vector3(0f, 0.86f, 0f), new Vector3(0.50f, 0.09f, 0.31f), accentMat);

            // Shoulder pauldrons
            AddPart(_bodyRoot, "PauldronL", PrimitiveType.Sphere, new Vector3(-0.30f, 1.28f, 0f), new Vector3(0.24f, 0.20f, 0.24f), accentMat);
            AddPart(_bodyRoot, "PauldronR", PrimitiveType.Sphere, new Vector3(0.30f, 1.28f, 0f), new Vector3(0.24f, 0.20f, 0.24f), accentMat);

            // Forged smith helm + glowing visor
            AddPart(_bodyRoot, "Helm", PrimitiveType.Cube, new Vector3(0f, 1.56f, 0f), new Vector3(0.32f, 0.32f, 0.32f), ironMat);
            AddPart(_bodyRoot, "HelmCrest", PrimitiveType.Cube, new Vector3(0f, 1.74f, 0f), new Vector3(0.08f, 0.09f, 0.36f), accentMat);
            AddPart(_bodyRoot, "Visor", PrimitiveType.Cube, new Vector3(0f, 1.55f, 0.165f), new Vector3(0.24f, 0.07f, 0.03f), visorMat);

            // Subtle floor ring for instant teammate readability
            GameObject ring = AddPart(transform, "FloorRing", PrimitiveType.Cylinder, new Vector3(0f, 0.015f, 0f), new Vector3(0.76f, 0.01f, 0.76f), accentMat);
            ring.transform.SetAsFirstSibling();

            // Right arm + smith hammer
            _rightArmPivot = new GameObject("RightArmPivot").transform;
            _rightArmPivot.SetParent(_bodyRoot, false);
            _rightArmPivot.localPosition = new Vector3(0.30f, 1.24f, 0.04f);
            AddPart(_rightArmPivot, "ArmR", PrimitiveType.Cube, new Vector3(0f, -0.18f, 0.10f), new Vector3(0.13f, 0.36f, 0.13f), ironMat);
            AddPart(_rightArmPivot, "HammerHandle", PrimitiveType.Cylinder, new Vector3(0f, -0.26f, 0.36f), new Vector3(0.05f, 0.28f, 0.05f), woodMat)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddPart(_rightArmPivot, "HammerHead", PrimitiveType.Cube, new Vector3(0f, -0.26f, 0.62f), new Vector3(0.24f, 0.16f, 0.16f), ironMat);

            // Left arm + optional held sword
            _leftArmPivot = new GameObject("LeftArmPivot").transform;
            _leftArmPivot.SetParent(_bodyRoot, false);
            _leftArmPivot.localPosition = new Vector3(-0.30f, 1.24f, 0.04f);
            AddPart(_leftArmPivot, "ArmL", PrimitiveType.Cube, new Vector3(0f, -0.18f, 0.10f), new Vector3(0.13f, 0.36f, 0.13f), ironMat);

            _heldSwordVisual = new GameObject("HeldSword");
            _heldSwordVisual.transform.SetParent(_leftArmPivot, false);
            _heldSwordVisual.transform.localPosition = new Vector3(0f, -0.26f, 0.42f);
            _heldSwordVisual.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
            AddPart(_heldSwordVisual.transform, "Hilt", PrimitiveType.Cylinder, new Vector3(0f, -0.18f, 0f), new Vector3(0.04f, 0.12f, 0.04f), woodMat);
            AddPart(_heldSwordVisual.transform, "Guard", PrimitiveType.Cube, new Vector3(0f, -0.05f, 0f), new Vector3(0.22f, 0.04f, 0.05f), accentMat);
            GameObject blade = AddPart(_heldSwordVisual.transform, "Blade", PrimitiveType.Cube, new Vector3(0f, 0.30f, 0f), new Vector3(0.08f, 0.68f, 0.025f), bladeMat);
            _heldBladeRenderer = blade.GetComponent<Renderer>();
            _heldSwordVisual.SetActive(false);
        }

        public void ApplyPose(Vector3 pos, float yaw, bool holdingSword, int swordLevel, bool swinging)
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _lastPoseTime, 0.05f, 0.5f);
            Vector3 clamped = new Vector3(Mathf.Clamp(pos.x, -3.2f, 3.2f), 0f, Mathf.Clamp(pos.z, -3.8f, 2.8f));
            Vector3 vel = (clamped - _targetPos) / dt;
            if (vel.sqrMagnitude > 25f) vel = Vector3.zero;
            _estimatedVel = vel;
            _targetPos = clamped;
            _targetYaw = yaw;
            _lastPoseTime = now;

            _holdingSword = holdingSword;
            if (_heldSwordVisual != null && _heldSwordVisual.activeSelf != holdingSword)
            {
                _heldSwordVisual.SetActive(holdingSword);
            }
            if (holdingSword && _swordLevel != swordLevel)
            {
                _swordLevel = swordLevel;
                UpdateBladeTint(swordLevel);
            }
            if (swinging) PlaySwingAnimation();
        }

        public void PlaySwingAnimation()
        {
            _swingTimer = 0.28f;
        }

        public void ShowEmote(string text, float duration = 3.2f)
        {
            ActiveEmoteText = text ?? "";
            EmoteExpiresAt = Time.unscaledTime + duration;
        }

        private void UpdateBladeTint(int level)
        {
            if (_heldBladeRenderer == null) return;
            Color tint = level >= 20 ? new Color(1.0f, 0.85f, 0.35f)
                       : level >= 12 ? new Color(0.50f, 0.86f, 1.0f)
                       : level >= 6 ? new Color(0.95f, 0.65f, 0.38f)
                       : new Color(0.84f, 0.87f, 0.92f);
            Material m = _heldBladeRenderer.sharedMaterial;
            if (m != null)
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
                if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", level >= 6 ? tint * 0.45f : Color.black);
                }
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // Short capped dead-reckoning extrapolation smooths 150-250ms CF RTT cleanly
            float age = Mathf.Clamp(Time.unscaledTime - _lastPoseTime, 0f, 0.15f);
            Vector3 desiredPos = _targetPos + _estimatedVel * age;
            Vector3 prevPos = transform.position;
            transform.position = Vector3.Lerp(prevPos, desiredPos, 1f - Mathf.Exp(-10f * dt));

            float curYaw = transform.eulerAngles.y;
            float nextYaw = Mathf.LerpAngle(curYaw, _targetYaw, 1f - Mathf.Exp(-12f * dt));
            transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);

            float moveSpeed = (transform.position - prevPos).magnitude / Mathf.Max(0.001f, dt);
            if (_bodyRoot != null)
            {
                if (moveSpeed > 0.12f)
                {
                    _bobPhase += dt * 11f;
                    _bodyRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.055f, 0f);
                }
                else
                {
                    _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, Vector3.zero, dt * 8f);
                }
            }

            if (_rightArmPivot != null)
            {
                if (_swingTimer > 0f)
                {
                    _swingTimer = Mathf.Max(0f, _swingTimer - dt);
                    float p = 1f - (_swingTimer / 0.28f); // 0 -> 1
                    float angle = p < 0.35f
                        ? Mathf.Lerp(0f, -68f, p / 0.35f)
                        : Mathf.Lerp(-68f, 52f, (p - 0.35f) / 0.65f);
                    _rightArmPivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
                }
                else
                {
                    _rightArmPivot.localRotation = Quaternion.Lerp(_rightArmPivot.localRotation, Quaternion.identity, dt * 10f);
                }
            }

            if (!string.IsNullOrEmpty(ActiveEmoteText) && Time.unscaledTime >= EmoteExpiresAt)
            {
                ActiveEmoteText = "";
            }
        }
    }
}
