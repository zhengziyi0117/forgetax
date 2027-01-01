using System;
using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Displays the PeakLevel 3D sculpted sword form on the anvil (via SwordModelLibrary),
    /// with v23 #2 weighted hammer swing, hit-frame-synced outcome settlement, internal animation hitstop
    /// (zero Time.timeScale mutation), sword body impact feedback, and 5-outcome visual differentiation.
    /// </summary>
    public sealed class AnvilSwordVisual : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BlendModeId = Shader.PropertyToID("_BlendMode");

        private enum SwingPhase
        {
            Idle = 0,
            Windup = 1,
            Apex = 2,
            Downswing = 3,
            Hitstop = 4,
            Recoil = 5
        }

        private sealed class ShatterShard
        {
            public GameObject Go;
            public Vector3 Velocity;
            public Vector3 AngularVel;
            public float Age;
            public float Lifetime;
            public Vector3 BaseScale;
        }

        [Header("Scene References")]
        public Renderer bladeRenderer;
        public SpriteRenderer swordSprite;
        public Transform swordRoot;
        public Transform hammerPivot;
        public ParticleSystem sparkParticles;
        public Light swordGlowLight;
        [Tooltip("Optional additive rainbow gradient overlay on the sword (great success). Auto-created if null.")]
        public SpriteRenderer rainbowOverlay;
        [Tooltip("Optional world-space label shown on great success. Auto-created if null.")]
        public TextMesh greatSuccessLabel;

        [Header("Form Meshes (optional fallback)")]
        public MeshFilter formMeshFilter;
        public List<Mesh> formMeshes = new List<Mesh>();
        public List<string> formMeshIds = new List<string>();

        [Header("Sprite layout (anvil broad-face)")]
        [SerializeField] private Vector3 _spriteLocalEuler = new Vector3(52f, 0f, -90f);
        [SerializeField] private float _spriteScale = 0.56f;

        [Header("Hammer Animation (v23 #2 Weighted Swing)")]
        [SerializeField] private float _hammerRestAngle = 0f;
        private const float TargetWindupAngle = -28f;
        private const float TargetHitAngle = 68f;
        [SerializeField] private float _windupDuration = 0.10f;
        [SerializeField] private float _holdWindupDuration = 0.07f;
        [SerializeField] private float _apexDuration = 0.02f;
        [SerializeField] private float _downswingDuration = 0.06f;
        [SerializeField] private float _recoilDuration = 0.16f;

        private bool _swordVisibleOnAnvil = true;
        public int StrikeAnimationCount { get; private set; }
        public bool IsSwordVisibleOnAnvil => _swordVisibleOnAnvil;
        public bool IsHammerSwinging => _swingPhase != SwingPhase.Idle;
        public bool IsStaticHammerVisible => hammerPivot != null && hammerPivot.gameObject.activeSelf;

        /// <summary>
        /// v24 #3: Strict single-hammer mutual exclusion — hides static hammer beside anvil when player holds FirstPersonHammerRig.
        /// </summary>
        public void SetStaticHammerVisible(bool visible)
        {
            if (hammerPivot != null && hammerPivot.gameObject.activeSelf != visible)
            {
                hammerPivot.gameObject.SetActive(visible);
            }
        }
        public bool IsInHitstop => _swingPhase == SwingPhase.Hitstop;
        public float CurrentHammerAngle => _currentHammerAngle;
        public int ActiveShardCount => _shards.Count;
        public string LoadedFormId => _loadedFormId;

        private Material _runtimeBladeMat;
        private Material _runtimeSpriteMat;
        private Material _rainbowMat;
        private Material _pillarMat;
        private Material _shardMat;
        private Transform _modelAnchor;
        private Vector3 _modelAnchorRestPos;
        private GameObject _seatingAnvil;
        private const float AnvilSwordSeatGap = 0.0005f;
        private float _seatingAnvilTopY;
        private bool _hasSeatingAnvilTop;
        private GameObject _activeModelObj;
        private Renderer[] _activeModelRenderers;
        private MaterialPropertyBlock _modelMpb;
        private Sword _lastSword;
        private bool _lastFrenzyActive;
        private string _loadedFormId;
        private float _rainbowTimer;
        private bool _rainbowActive;
        private bool _rainbowUsesDedicatedSprite;
        private readonly Dictionary<string, Mesh> _meshById = new Dictionary<string, Mesh>();
        private readonly Dictionary<string, Sprite> _spriteById = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Sprite> _rainbowSpriteById = new Dictionary<string, Sprite>();

        // Weighted swing & hit-frame state machine
        private SwingPhase _swingPhase = SwingPhase.Idle;
        private float _phaseTimer;
        private float _activeWindupDur;
        private float _hitstopDur;
        private float _windupStartAngle;
        private float _currentHammerAngle;
        private Action _pendingImpactCallback;

        // Form hold until impact frame
        private bool _holdFormUntilImpact;
        private Sword _deferredSword;
        private bool _deferredFrenzy;
        private bool _hasDeferredAppearance;

        // Sword body impact feel
        private float _depressTimer = 99f;
        private float _depressStrength = 1f;
        private float _jitterTimer = 99f;
        private float _redPulseTimer = 99f;
        private float _damageFlashTimer = 99f;
        private float _damageWobbleTimer = 99f;
        private float _scalePopTimer = 99f;
        private float _scalePopPeak = 1.05f;
        private float _scalePopDuration = 0.18f;
        private bool _pendingShatterCrackGlow;
        private bool _hammerAtRest = true;
        private bool _swordBodyIdle = true;

        // GreatSuccess golden light pillar (reused, zero leaks)
        private GameObject _greatPillarObj;
        private float _greatPillarTimer = 99f;

        // Destroy shatter shards (<= 8 shards, shared material, destroyed after 0.55s)
        private readonly List<ShatterShard> _shards = new List<ShatterShard>(12);
        private float _shatterDelayTimer = -1f;

        public Renderer[] ActiveModelRenderers => _activeModelRenderers;

        [Header("Sculpted 3D Sword Layout (Anvil broad-face)")]
        // U-06: OBJ importer flips X so canonical +X tip becomes -X in Unity; Y=180 points tip RIGHT (+X) like anvil horn & ref_01_anvil.jpg.
        [SerializeField] private Vector3 _modelLocalEuler = new Vector3(-10f, 180f, 0f);
        [SerializeField] private float _modelScale = 0.68f;

        private void Awake()
        {
            if (bladeRenderer != null && formMeshFilter == null)
            {
                formMeshFilter = bladeRenderer.GetComponent<MeshFilter>();
            }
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
            _modelMpb = new MaterialPropertyBlock();
            _currentHammerAngle = _hammerRestAngle;
            EnsureModelAnchor();
            EnsureRainbowVisuals();
        }

        private void EnsureModelAnchor()
        {
            if (_modelAnchor != null) return;
            Transform parent = swordRoot != null ? swordRoot.parent : transform;
            if (parent == null) parent = transform;
            GameObject anchorGo = new GameObject("Sword3D_AnvilAnchor");
            anchorGo.transform.SetParent(parent, false);
            Vector3 basePos = swordRoot != null ? swordRoot.localPosition : new Vector3(0f, 0.04f, 0f);
            // Center flipped sword over the anvil face and seat flush on the top face (no hover/clipping).
            _modelAnchorRestPos = basePos + new Vector3(-0.14f, -0.042f, 0f);
            anchorGo.transform.localPosition = _modelAnchorRestPos;
            anchorGo.transform.localEulerAngles = _modelLocalEuler;
            anchorGo.transform.localScale = Vector3.one * _modelScale;
            _modelAnchor = anchorGo.transform;
        }

        private void OnDestroy()
        {
            ClearAllShards();
            if (_greatPillarObj != null)
            {
                if (Application.isPlaying) Destroy(_greatPillarObj);
                else DestroyImmediate(_greatPillarObj);
                _greatPillarObj = null;
            }
            if (_runtimeBladeMat != null) { Destroy(_runtimeBladeMat); _runtimeBladeMat = null; }
            if (_runtimeSpriteMat != null) { Destroy(_runtimeSpriteMat); _runtimeSpriteMat = null; }
            if (_rainbowMat != null) { Destroy(_rainbowMat); _rainbowMat = null; }
            if (_pillarMat != null) { Destroy(_pillarMat); _pillarMat = null; }
            if (_shardMat != null) { Destroy(_shardMat); _shardMat = null; }
        }

        private void EnsureRainbowVisuals()
        {
            if (rainbowOverlay == null && swordSprite != null)
            {
                var go = new GameObject("RainbowOverlay");
                go.transform.SetParent(swordSprite.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                rainbowOverlay = go.AddComponent<SpriteRenderer>();
                rainbowOverlay.sortingLayerID = swordSprite.sortingLayerID;
                rainbowOverlay.sortingOrder = swordSprite.sortingOrder + 1;
                var shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _rainbowMat = new Material(shader);
                    rainbowOverlay.sharedMaterial = _rainbowMat;
                }
                go.SetActive(false);
            }
            if (greatSuccessLabel == null && swordRoot != null)
            {
                var go = new GameObject("GreatSuccessLabel");
                go.transform.SetParent(swordRoot.parent != null ? swordRoot.parent : transform, false);
                go.transform.localPosition = swordRoot.localPosition + new Vector3(0f, 0.22f, 0.08f);
                go.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
                go.transform.localScale = Vector3.one * 0.028f;
                greatSuccessLabel = go.AddComponent<TextMesh>();
                Font bundledFont = ForgeFontProvider.GetFont();
                if (bundledFont != null)
                {
                    greatSuccessLabel.font = bundledFont;
                    var mr = go.GetComponent<MeshRenderer>();
                    if (mr != null && bundledFont.material != null) mr.sharedMaterial = bundledFont.material;
                }
                greatSuccessLabel.text = ForgeUiText.GreatSuccessLabel;
                greatSuccessLabel.fontSize = 46;
                greatSuccessLabel.fontStyle = FontStyle.Bold;
                greatSuccessLabel.anchor = TextAnchor.MiddleCenter;
                greatSuccessLabel.alignment = TextAlignment.Center;
                greatSuccessLabel.color = new Color(1.0f, 0.92f, 0.55f, 1f);
                go.SetActive(false);
            }
        }

        public void HoldFormUntilImpact()
        {
            _holdFormUntilImpact = true;
            _hasDeferredAppearance = false;
        }

        public void CancelPendingFormHold()
        {
            _holdFormUntilImpact = false;
            if (_hasDeferredAppearance)
            {
                _hasDeferredAppearance = false;
                UpdateSwordAppearance(_deferredSword, _deferredFrenzy);
            }
        }

        /// <summary>
        /// Starts the weighted swing (windup -> apex -> downswing -> impact callback -> hitstop -> damped recoil).
        /// </summary>
        public void BeginChoreographedSwing(bool isHoldRepeat, Action onImpactFrame)
        {
            _pendingImpactCallback = onImpactFrame;
            _activeWindupDur = isHoldRepeat ? _holdWindupDuration : _windupDuration;
            _windupStartAngle = _currentHammerAngle;
            _phaseTimer = 0f;
            _swingPhase = SwingPhase.Windup;
            _hammerAtRest = false;
            StrikeAnimationCount++;
        }

        /// <summary>
        /// Applies hitstop and 5-outcome sword body feedback at the exact hammer impact frame.
        /// </summary>
        public void ApplyImpactFeedback(StrikeOutcome outcome)
        {
            string prevFormId = _loadedFormId;
            _holdFormUntilImpact = false;
            if (_hasDeferredAppearance)
            {
                _hasDeferredAppearance = false;
                UpdateSwordAppearance(_deferredSword, _deferredFrenzy);
            }
            bool formChanged = !string.IsNullOrEmpty(prevFormId) && prevFormId != _loadedFormId;

            _hitstopDur = GetHitstopDuration(outcome);
            if (_swingPhase == SwingPhase.Downswing)
            {
                _swingPhase = SwingPhase.Hitstop;
                _phaseTimer = 0f;
            }

            _pendingShatterCrackGlow = outcome == StrikeOutcome.PendingShatter;

            // Base sword impact feel
            _depressTimer = 0f;
            _depressStrength = outcome == StrikeOutcome.Maintain ? 0.55f : 1f;
            _jitterTimer = outcome == StrikeOutcome.Maintain ? 99f : 0f;
            _redPulseTimer = 0f;
            _swordBodyIdle = false;

            switch (outcome)
            {
                case StrikeOutcome.GreatSuccess:
                    _rainbowActive = true;
                    _rainbowTimer = 0f;
                    _scalePopTimer = 0f;
                    _scalePopPeak = formChanged ? 1.18f : 1.10f;
                    _scalePopDuration = 0.22f;
                    TriggerGreatSuccessPillar();
                    if (greatSuccessLabel != null)
                    {
                        greatSuccessLabel.text = ForgeUiText.GreatSuccessLabel;
                        greatSuccessLabel.gameObject.SetActive(true);
                    }
                    break;
                case StrikeOutcome.Success:
                    _scalePopTimer = 0f;
                    _scalePopPeak = formChanged ? 1.12f : 1.05f;
                    _scalePopDuration = 0.18f;
                    break;
                case StrikeOutcome.Damage:
                    _damageFlashTimer = 0f;
                    _damageWobbleTimer = 0f;
                    break;
                case StrikeOutcome.Destroy:
                    _damageFlashTimer = 0f;
                    _shatterDelayTimer = 0.12f;
                    break;
                case StrikeOutcome.PendingShatter:
                    _damageFlashTimer = 0f;
                    break;
            }

            if (sparkParticles != null && sparkParticles.isPlaying)
            {
                sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        /// <summary>Clears the red pending-shatter crack pulse after a dragon-scale or regret-clock rescue.</summary>
        public void ClearPendingShatterGlow()
        {
            if (!_pendingShatterCrackGlow) return;
            _pendingShatterCrackGlow = false;
            ApplySwordEmissionWithOverlay(Color.black);
        }

        /// <summary>
        /// Spawns 8 lightweight metallic shatter shards from the anvil sword position that fly outward,
        /// fall under gravity, and destroy themselves after 0.55s. Zero material leaks.
        /// </summary>
        public void PlayShatterBurst(string formId = null)
        {
            _pendingShatterCrackGlow = false;
            _shatterDelayTimer = -1f;
            ClearAllShards();
            EnsureModelAnchor();

            Vector3 origin = _modelAnchor != null ? _modelAnchor.position : transform.position + Vector3.up * 0.1f;
            Material shardMat = GetOrCreateShardMaterial();

            const int shardCount = 8;
            for (int i = 0; i < shardCount; i++)
            {
                GameObject shardGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shardGo.name = "SwordShatterShard_" + i;
                Collider col = shardGo.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                Renderer r = shardGo.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = shardMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }

                float side = (i % 2 == 0 ? 1f : -1f);
                float along = ((i / (float)(shardCount - 1)) - 0.5f) * 0.55f;
                shardGo.transform.position = origin + new Vector3(along, 0.03f, side * 0.04f);
                float sx = 0.08f + (i % 3) * 0.025f;
                float sy = 0.018f + (i % 2) * 0.01f;
                float sz = 0.038f + (i % 3) * 0.012f;
                shardGo.transform.localScale = new Vector3(sx, sy, sz);
                shardGo.transform.rotation = Quaternion.Euler(i * 37f, i * 61f, i * 23f);

                Vector3 vel = new Vector3(
                    along * 2.4f + side * 0.35f,
                    1.15f + (i % 3) * 0.35f,
                    side * (0.95f + (i % 4) * 0.28f));

                _shards.Add(new ShatterShard
                {
                    Go = shardGo,
                    Velocity = vel,
                    AngularVel = new Vector3(280f * side, 210f, -340f * side),
                    Age = 0f,
                    Lifetime = 0.55f,
                    BaseScale = shardGo.transform.localScale
                });
            }
        }

        /// <summary>
        /// Direct entry point (used in EditMode probes or synchronous fallbacks).
        /// </summary>
        public void PlayHammerStrike(StrikeOutcome outcome)
        {
            StrikeAnimationCount++;
            _activeWindupDur = _windupDuration;
            _windupStartAngle = _currentHammerAngle;
            _hitstopDur = GetHitstopDuration(outcome);
            _swingPhase = SwingPhase.Hitstop;
            _phaseTimer = 0f;
            _currentHammerAngle = TargetHitAngle;
            _hammerAtRest = false;
            if (hammerPivot != null) hammerPivot.localRotation = Quaternion.Euler(0f, 0f, _currentHammerAngle);
            ApplyImpactFeedback(outcome);
        }

        /// <summary>
        /// Deterministic pose helper for EditMode probes and 20:9 hit-frame screenshot capture.
        /// </summary>
        public void PoseHitFrameForCapture(StrikeOutcome outcome)
        {
            EnsureModelAnchor();
            _currentHammerAngle = TargetHitAngle;
            if (hammerPivot != null) hammerPivot.localRotation = Quaternion.Euler(0f, 0f, TargetHitAngle);
            if (_modelAnchor != null)
            {
                _modelAnchor.localPosition = _modelAnchorRestPos + new Vector3(0f, -0.012f, 0f);
                _modelAnchor.localScale = Vector3.one * (_modelScale * (outcome == StrikeOutcome.GreatSuccess ? 1.12f : 1.04f));
                PreventSwordPenetration();
            }
            if (outcome == StrikeOutcome.GreatSuccess)
            {
                _rainbowActive = true;
                _rainbowTimer = 0.12f;
                TriggerGreatSuccessPillar();
                if (_greatPillarObj != null) _greatPillarObj.SetActive(true);
            }
            ApplySwordEmissionWithOverlay(new Color(1.0f, 0.32f, 0.08f) * 1.1f);
        }

        private static float GetHitstopDuration(StrikeOutcome outcome)
        {
            switch (outcome)
            {
                case StrikeOutcome.GreatSuccess:
                case StrikeOutcome.Destroy:
                case StrikeOutcome.PendingShatter:
                    return 0.060f;
                case StrikeOutcome.Success:
                case StrikeOutcome.Damage:
                    return 0.045f;
                default:
                    return 0.030f;
            }
        }

        private void TriggerGreatSuccessPillar()
        {
            EnsureModelAnchor();
            if (_greatPillarObj == null)
            {
                _greatPillarObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _greatPillarObj.name = "GreatSuccessLightPillar";
                Collider c = _greatPillarObj.GetComponent<Collider>();
                if (c != null)
                {
                    if (Application.isPlaying) Destroy(c);
                    else DestroyImmediate(c);
                }
                Transform parent = _modelAnchor != null ? _modelAnchor.parent : transform;
                _greatPillarObj.transform.SetParent(parent, false);
                Renderer r = _greatPillarObj.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = GetOrCreatePillarMaterial();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
            _greatPillarTimer = 0f;
            _greatPillarObj.transform.localPosition = _modelAnchorRestPos + new Vector3(0f, 0.55f, 0f);
            _greatPillarObj.transform.localScale = new Vector3(0.24f, 0.60f, 0.24f);
            _greatPillarObj.SetActive(true);
        }

        private Material GetOrCreatePillarMaterial()
        {
            if (_pillarMat != null) return _pillarMat;
            Shader sh = Shader.Find("ForgeTax/VfxParticle") ?? Shader.Find("Sprites/Default");
            _pillarMat = new Material(sh);
            if (_pillarMat.HasProperty(BlendModeId)) _pillarMat.SetFloat(BlendModeId, 0f); // Additive
            // Premultiplied additive RGB (Blend One OneMinusSrcAlpha with alpha=0 => pure soft additive glow)
            Color gold = new Color(0.26f, 0.19f, 0.05f, 0f);
            if (_pillarMat.HasProperty(ColorId)) _pillarMat.SetColor(ColorId, gold);
            if (_pillarMat.HasProperty(BaseColorId)) _pillarMat.SetColor(BaseColorId, gold);
            return _pillarMat;
        }

        private Material GetOrCreateShardMaterial()
        {
            if (_shardMat != null) return _shardMat;
            Shader sh = Shader.Find("ForgeTax/WorkshopLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _shardMat = new Material(sh);
            Color steel = new Color(0.58f, 0.60f, 0.65f, 1f);
            if (_shardMat.HasProperty(BaseColorId)) _shardMat.SetColor(BaseColorId, steel);
            if (_shardMat.HasProperty(ColorId)) _shardMat.SetColor(ColorId, steel);
            if (_shardMat.HasProperty(EmissionColorId)) _shardMat.SetColor(EmissionColorId, new Color(0.95f, 0.28f, 0.08f) * 0.45f);
            return _shardMat;
        }

        private void ClearAllShards()
        {
            for (int i = 0; i < _shards.Count; i++)
            {
                if (_shards[i] != null && _shards[i].Go != null)
                {
                    if (Application.isPlaying) Destroy(_shards[i].Go);
                    else DestroyImmediate(_shards[i].Go);
                }
            }
            _shards.Clear();
        }

        private Sprite GetOrCreateRainbowSprite(string formId, Sprite baseSprite)
        {
            _rainbowUsesDedicatedSprite = false;
            if (string.IsNullOrEmpty(formId)) return baseSprite;
            if (_rainbowSpriteById.TryGetValue(formId, out var cached) && cached != null)
            {
                _rainbowUsesDedicatedSprite = true;
                return cached;
            }

            var loaded = Resources.Load<Sprite>("Swords/" + formId + "_rainbow");
            if (loaded == null)
            {
                var rtex = Resources.Load<Texture2D>("Swords/" + formId + "_rainbow");
                if (rtex != null)
                {
                    rtex.filterMode = FilterMode.Bilinear;
                    loaded = Sprite.Create(rtex, new Rect(0, 0, rtex.width, rtex.height), new Vector2(0.5f, 0.5f), 256f);
                }
            }
            if (loaded != null)
            {
                _rainbowSpriteById[formId] = loaded;
                _rainbowUsesDedicatedSprite = true;
                return loaded;
            }

            return baseSprite;
        }

        private void ApplyRainbowOverlayColor()
        {
            if (rainbowOverlay == null) return;
            float fade = Mathf.Clamp01(1.0f - Mathf.Max(0f, (_rainbowTimer - 1.1f) / 0.5f));
            if (_rainbowUsesDedicatedSprite)
            {
                rainbowOverlay.color = new Color(1f, 1f, 1f, 0.92f * fade);
            }
            else
            {
                Color tint = Color.HSVToRGB(Mathf.Repeat(_rainbowTimer * 1.4f, 1f), 0.85f, 1f);
                tint.a = 0.62f * fade;
                rainbowOverlay.color = tint;
            }
        }

        public void UpdateSwordAppearance(Sword sword, bool frenzyActive)
        {
            if (_holdFormUntilImpact)
            {
                _deferredSword = sword;
                _deferredFrenzy = frenzyActive;
                _hasDeferredAppearance = true;
                return;
            }

            EnsureModelAnchor();
            EnsureRainbowVisuals();
            _lastSword = sword;
            _lastFrenzyActive = frenzyActive;
            bool hasSword = sword != null;
            if (!hasSword)
            {
                if (_modelAnchor != null) _modelAnchor.gameObject.SetActive(false);
                if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(false);
                if (swordSprite != null) swordSprite.gameObject.SetActive(false);
                if (swordGlowLight != null) swordGlowLight.intensity = 0f;
                _rainbowActive = false;
                if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                if (greatSuccessLabel != null) greatSuccessLabel.gameObject.SetActive(false);
                return;
            }

            ApplyForm(sword);

            bool using3D = _activeModelObj != null;
            if (using3D)
            {
                if (_modelAnchor != null) _modelAnchor.gameObject.SetActive(_swordVisibleOnAnvil);
                if (swordSprite != null) swordSprite.gameObject.SetActive(false);
                if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(false);
                if (_modelMpb == null) _modelMpb = new MaterialPropertyBlock();

                SwordModelLibrary.ApplyForgeState(
                    _activeModelRenderers, sword, frenzyActive, _rainbowActive, _rainbowTimer,
                    _modelMpb, out Color glowCol, out float glowInt);

                if (swordGlowLight != null)
                {
                    swordGlowLight.color = glowCol;
                    swordGlowLight.intensity = Mathf.Max(0.25f, glowInt * 1.45f);
                }
                if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                if (greatSuccessLabel != null)
                {
                    greatSuccessLabel.gameObject.SetActive(_rainbowActive);
                    if (_rainbowActive && string.IsNullOrEmpty(greatSuccessLabel.text))
                        greatSuccessLabel.text = ForgeUiText.GreatSuccessLabel;
                }
                return;
            }

            if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(swordSprite == null);
            if (swordSprite != null) swordSprite.gameObject.SetActive(true);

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

            if (swordSprite != null && _runtimeSpriteMat == null)
            {
                _runtimeSpriteMat = swordSprite.material;
            }
            if (_runtimeSpriteMat != null)
            {
                _runtimeSpriteMat.EnableKeyword("_EMISSION");
                _runtimeSpriteMat.SetColor(EmissionColorId, emissionColor * intensity * 0.35f);
                if (swordSprite != null)
                    swordSprite.color = Color.Lerp(Color.white, emissionColor, Mathf.Clamp01(intensity * 0.08f));
            }
            if (bladeRenderer != null && swordSprite == null && _runtimeBladeMat == null)
            {
                _runtimeBladeMat = bladeRenderer.material;
            }
            if (_runtimeBladeMat != null)
            {
                _runtimeBladeMat.EnableKeyword("_EMISSION");
                _runtimeBladeMat.SetColor(EmissionColorId, emissionColor * intensity);
            }
            if (swordGlowLight != null)
            {
                swordGlowLight.color = emissionColor;
                swordGlowLight.intensity = intensity * 1.1f;
            }
            if (rainbowOverlay != null)
            {
                rainbowOverlay.gameObject.SetActive(_rainbowActive);
                if (_rainbowActive && swordSprite != null && swordSprite.sprite != null)
                {
                    var rbSpr = GetOrCreateRainbowSprite(_loadedFormId, swordSprite.sprite);
                    if (rainbowOverlay.sprite != rbSpr) rainbowOverlay.sprite = rbSpr;
                    ApplyRainbowOverlayColor();
                }
            }
            if (greatSuccessLabel != null)
            {
                greatSuccessLabel.gameObject.SetActive(_rainbowActive);
                if (_rainbowActive && string.IsNullOrEmpty(greatSuccessLabel.text))
                    greatSuccessLabel.text = ForgeUiText.GreatSuccessLabel;
            }
        }

        private void ApplyForm(Sword sword)
        {
            var form = sword.GetCurrentForm();
            if (form == null) return;
            if (_loadedFormId == form.Id && _activeModelObj != null) return;

            // 1. Primary path: high-detail sculpted 3D multi-material sword model from Resources/Models/Swords/<id>
            EnsureModelAnchor();
            if (_modelAnchor != null)
            {
                GameObject newModel = SwordModelLibrary.InstantiateSwordModel(form.Id, _modelAnchor, out Renderer[] newRenderers);
                if (newModel != null)
                {
                    if (_activeModelObj != null)
                    {
                        _activeModelObj.SetActive(false);
                        _activeModelObj.transform.SetParent(null, false);
                        if (Application.isPlaying) Destroy(_activeModelObj);
                        else DestroyImmediate(_activeModelObj);
                    }
                    _activeModelObj = newModel;
                    _activeModelRenderers = newRenderers;
                    _modelAnchor.localEulerAngles = _modelLocalEuler;
                    _modelAnchor.localScale = Vector3.one * _modelScale;
                    _modelAnchor.gameObject.SetActive(_swordVisibleOnAnvil);
                    SeatActiveModelOnAnvil();
                    if (swordSprite != null) swordSprite.gameObject.SetActive(false);
                    if (bladeRenderer != null) bladeRenderer.gameObject.SetActive(false);
                    _loadedFormId = form.Id;
                    return;
                }
            }

            if (_loadedFormId == form.Id) return;

            // 2. Fallback: sprite if present in Resources/Swords/<id>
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
                if (res != null)
                {
                    mesh = res;
                    _meshById[form.Id] = mesh;
                }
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

        // Each sword form has a different thickness. Adjust only the resting height.
        private void SeatActiveModelOnAnvil()
        {
            if (_modelAnchor == null || _activeModelRenderers == null) return;
            if (_seatingAnvil == null)
            {
                Transform station = _modelAnchor.parent;
                Transform localAnvil = station != null ? station.Find("Anvil") : null;
                _seatingAnvil = localAnvil != null ? localAnvil.gameObject : GameObject.Find("Anvil");
            }
            if (_seatingAnvil == null) return;

            bool hasAnvil = false;
            float topY = float.MinValue;
            foreach (Renderer r in _seatingAnvil.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                topY = Mathf.Max(topY, r.bounds.max.y);
                hasAnvil = true;
            }
            if (!hasAnvil) return;

            _seatingAnvilTopY = topY;
            _hasSeatingAnvilTop = true;
            Vector3 currentPos = _modelAnchor.localPosition;
            Quaternion currentRot = _modelAnchor.localRotation;
            Vector3 currentScale = _modelAnchor.localScale;
            _modelAnchor.localPosition = _modelAnchorRestPos;
            _modelAnchor.localEulerAngles = _modelLocalEuler;
            _modelAnchor.localScale = Vector3.one * _modelScale;

            float minY;
            bool hasSword = TryGetActiveModelMinY(out minY);

            Vector3 localDelta = Vector3.zero;
            if (hasSword)
            {
                Vector3 worldDelta = Vector3.up * (topY + AnvilSwordSeatGap - minY);
                localDelta = _modelAnchor.parent != null
                    ? _modelAnchor.parent.InverseTransformVector(worldDelta)
                    : worldDelta;
                _modelAnchorRestPos += localDelta;
            }

            _modelAnchor.localPosition = currentPos + localDelta;
            _modelAnchor.localRotation = currentRot;
            _modelAnchor.localScale = currentScale;
            PreventSwordPenetration();
        }

        private bool TryGetActiveModelMinY(out float minY)
        {
            minY = float.MaxValue;
            bool hasSword = false;
            if (_activeModelRenderers == null) return false;
            for (int i = 0; i < _activeModelRenderers.Length; i++)
            {
                Renderer r = _activeModelRenderers[i];
                if (r == null || !r.enabled) continue;
                if (r.gameObject.activeInHierarchy)
                {
                    minY = Mathf.Min(minY, r.bounds.min.y);
                    hasSword = true;
                }
                else
                {
                    Bounds b = r.localBounds;
                    Matrix4x4 m = r.localToWorldMatrix;
                    float y = m.MultiplyPoint3x4(b.center).y;
                    float extent = Mathf.Abs(m.m10) * b.extents.x
                        + Mathf.Abs(m.m11) * b.extents.y
                        + Mathf.Abs(m.m12) * b.extents.z;
                    minY = Mathf.Min(minY, y - extent);
                    hasSword = true;
                }
            }
            return hasSword;
        }

        // Impact feedback may rebound or wobble, but must not push the sword into the anvil.
        private void PreventSwordPenetration()
        {
            if (!_hasSeatingAnvilTop || _modelAnchor == null || _activeModelObj == null) return;
            float minY;
            if (!TryGetActiveModelMinY(out minY)) return;
            float lift = _seatingAnvilTopY + AnvilSwordSeatGap - minY;
            if (lift > 0f)
            {
                Vector3 pos = _modelAnchor.position;
                pos.y += lift;
                _modelAnchor.position = pos;
            }
        }

        public void SettleSwordBodyForProbe()
        {
            _depressTimer = 99f;
            _jitterTimer = 99f;
            _damageWobbleTimer = 99f;
            _scalePopTimer = 99f;
            if (_modelAnchor != null)
            {
                _modelAnchor.localPosition = _modelAnchorRestPos;
                _modelAnchor.localEulerAngles = _modelLocalEuler;
                _modelAnchor.localScale = Vector3.one * _modelScale;
                _swordBodyIdle = true;
            }
        }

        public void SetSwordVisible(bool visible)
        {
            _swordVisibleOnAnvil = visible;
            if (_modelAnchor != null && _activeModelObj != null) _modelAnchor.gameObject.SetActive(visible);
            if (swordRoot != null) swordRoot.gameObject.SetActive(visible && _activeModelObj == null);
            if (swordSprite != null) swordSprite.gameObject.SetActive(visible && _activeModelObj == null);
            if (bladeRenderer != null && !visible) bladeRenderer.gameObject.SetActive(false);
            if (swordGlowLight != null) swordGlowLight.enabled = visible;
            if (!visible)
            {
                _pendingShatterCrackGlow = false;
                if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                if (greatSuccessLabel != null) greatSuccessLabel.gameObject.SetActive(false);
            }
        }

        private void ApplySwordEmissionWithOverlay(Color additiveOverlay)
        {
            if (_activeModelRenderers == null || _modelMpb == null) return;
            if (_activeModelObj != null && _lastSword != null)
            {
                SwordModelLibrary.ApplyForgeState(
                    _activeModelRenderers, _lastSword, _lastFrenzyActive, _rainbowActive, _rainbowTimer,
                    _modelMpb, out Color glowCol, out float glowInt);
                if (swordGlowLight != null)
                {
                    swordGlowLight.color = glowCol;
                    swordGlowLight.intensity = Mathf.Max(0.25f, glowInt * 1.45f);
                }
            }
            if (additiveOverlay.maxColorComponent <= 0.002f) return;

            for (int i = 0; i < _activeModelRenderers.Length; i++)
            {
                Renderer r = _activeModelRenderers[i];
                if (r == null) continue;
                Material shared = r.sharedMaterial;
                if (shared == null || !shared.HasProperty(EmissionColorId)) continue;
                r.GetPropertyBlock(_modelMpb);
                Color cur = _modelMpb.GetColor(EmissionColorId);
                _modelMpb.SetColor(EmissionColorId, cur + additiveOverlay);
                r.SetPropertyBlock(_modelMpb);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Internal animation hitstop (never touches Time.timeScale!)
            if (_swingPhase == SwingPhase.Hitstop)
            {
                _phaseTimer += dt;
                if (_phaseTimer >= _hitstopDur)
                {
                    _swingPhase = SwingPhase.Recoil;
                    _phaseTimer = 0f;
                }
                return;
            }

            UpdateHammerSwing(dt);
            UpdateSwordBodyFeedback(dt);
            UpdateGreatPillar(dt);
            UpdateShatterShards(dt);
            UpdateRainbowAndEmission(dt);
        }

        private void UpdateHammerSwing(float dt)
        {
            if (hammerPivot == null) return;
            if (_swingPhase == SwingPhase.Idle)
            {
                if (!_hammerAtRest)
                {
                    _currentHammerAngle = _hammerRestAngle;
                    hammerPivot.localRotation = Quaternion.Euler(0f, 0f, _hammerRestAngle);
                    _hammerAtRest = true;
                }
                return;
            }
            _hammerAtRest = false;

            _phaseTimer += dt;
            switch (_swingPhase)
            {
                case SwingPhase.Windup:
                {
                    float dur = Mathf.Max(0.03f, _activeWindupDur);
                    float k = Mathf.Clamp01(_phaseTimer / dur);
                    float easeOut = 1f - Mathf.Pow(1f - k, 3f);
                    float overshoot = Mathf.Sin(k * Mathf.PI) * -4f; // subtle 4 deg back-overshoot
                    _currentHammerAngle = Mathf.Lerp(_windupStartAngle, TargetWindupAngle, easeOut) + overshoot;
                    if (k >= 1f)
                    {
                        _currentHammerAngle = TargetWindupAngle;
                        _swingPhase = SwingPhase.Apex;
                        _phaseTimer = 0f;
                    }
                    break;
                }
                case SwingPhase.Apex:
                {
                    _currentHammerAngle = TargetWindupAngle;
                    if (_phaseTimer >= _apexDuration)
                    {
                        _swingPhase = SwingPhase.Downswing;
                        _phaseTimer = 0f;
                    }
                    break;
                }
                case SwingPhase.Downswing:
                {
                    float dur = Mathf.Max(0.02f, _downswingDuration);
                    float k = Mathf.Clamp01(_phaseTimer / dur);
                    float easeIn = Mathf.Pow(k, 2.2f);
                    _currentHammerAngle = Mathf.Lerp(TargetWindupAngle, TargetHitAngle, easeIn);
                    if (k >= 1f)
                    {
                        _currentHammerAngle = TargetHitAngle;
                        hammerPivot.localRotation = Quaternion.Euler(0f, 0f, _currentHammerAngle);
                        Action cb = _pendingImpactCallback;
                        _pendingImpactCallback = null;
                        if (cb != null)
                        {
                            cb();
                        }
                        if (_swingPhase == SwingPhase.Downswing)
                        {
                            _swingPhase = SwingPhase.Recoil;
                            _phaseTimer = 0f;
                        }
                        return;
                    }
                    break;
                }
                case SwingPhase.Recoil:
                {
                    float dur = Mathf.Max(0.05f, _recoilDuration);
                    float k = Mathf.Clamp01(_phaseTimer / dur);
                    // Damped spring recoil: +34 -> -8 overshoot -> 0
                    float spring = Mathf.Exp(-5.2f * k) * Mathf.Cos(k * Mathf.PI * 1.65f);
                    _currentHammerAngle = _hammerRestAngle + (TargetHitAngle - _hammerRestAngle) * spring;
                    if (k >= 1f)
                    {
                        _currentHammerAngle = _hammerRestAngle;
                        _swingPhase = SwingPhase.Idle;
                        _phaseTimer = 0f;
                        _hammerAtRest = true;
                    }
                    break;
                }
            }

            hammerPivot.localRotation = Quaternion.Euler(0f, 0f, _currentHammerAngle);
        }

        private void UpdateSwordBodyFeedback(float dt)
        {
            if (_modelAnchor == null) return;
            bool anyActive = _depressTimer < 0.18f
                || _jitterTimer < 0.12f
                || _damageWobbleTimer < 0.25f
                || _scalePopTimer < _scalePopDuration;
            if (!anyActive)
            {
                if (!_swordBodyIdle)
                {
                    _modelAnchor.localPosition = _modelAnchorRestPos;
                    _modelAnchor.localEulerAngles = _modelLocalEuler;
                    _modelAnchor.localScale = Vector3.one * _modelScale;
                    _swordBodyIdle = true;
                }
                return;
            }
            _swordBodyIdle = false;

            Vector3 posOffset = Vector3.zero;
            Vector3 rotOffset = Vector3.zero;
            float scaleMult = 1f;

            // 1. Depression (-0.012m in 0.04s -> +0.004m rebound -> settle in 0.18s)
            if (_depressTimer < 0.18f)
            {
                _depressTimer += dt;
                float t = _depressTimer;
                if (t < 0.04f)
                {
                    posOffset.y = Mathf.Lerp(0f, -0.012f * _depressStrength, t / 0.04f);
                }
                else
                {
                    float u = Mathf.Clamp01((t - 0.04f) / 0.14f);
                    float rebound = Mathf.Sin(u * Mathf.PI) * 0.004f * _depressStrength;
                    posOffset.y = Mathf.Lerp(-0.012f * _depressStrength, 0f, u) + rebound;
                }
            }

            // 2. Longitudinal 28Hz jitter (±0.004m over 0.12s)
            if (_jitterTimer < 0.12f)
            {
                _jitterTimer += dt;
                float env = 1f - Mathf.Clamp01(_jitterTimer / 0.12f);
                posOffset.x += Mathf.Sin(_jitterTimer * 28f * Mathf.PI * 2f) * 0.004f * env;
            }

            // 3. Damage ±3 deg lateral wobble (0.25s)
            if (_damageWobbleTimer < 0.25f)
            {
                _damageWobbleTimer += dt;
                float env = 1f - Mathf.Clamp01(_damageWobbleTimer / 0.25f);
                rotOffset.y = Mathf.Sin(_damageWobbleTimer * 36f) * 3.0f * env;
                rotOffset.z = Mathf.Cos(_damageWobbleTimer * 32f) * 2.2f * env;
            }

            // 4. Success / GreatSuccess elastic scale pop
            if (_scalePopTimer < _scalePopDuration)
            {
                _scalePopTimer += dt;
                float u = Mathf.Clamp01(_scalePopTimer / _scalePopDuration);
                float bell = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.45f);
                scaleMult = 1f + (_scalePopPeak - 1f) * bell;
            }

            _modelAnchor.localPosition = _modelAnchorRestPos + posOffset;
            _modelAnchor.localEulerAngles = _modelLocalEuler + rotOffset;
            _modelAnchor.localScale = Vector3.one * (_modelScale * scaleMult);
            PreventSwordPenetration();
        }

        private void UpdateGreatPillar(float dt)
        {
            if (_greatPillarObj == null || !_greatPillarObj.activeSelf) return;
            _greatPillarTimer += dt;
            const float dur = 0.60f;
            if (_greatPillarTimer >= dur)
            {
                _greatPillarObj.SetActive(false);
                return;
            }
            float u = Mathf.Clamp01(_greatPillarTimer / dur);
            float radius = Mathf.Lerp(0.28f, 0.08f, u);
            float height = Mathf.Lerp(0.45f, 1.15f, u);
            _greatPillarObj.transform.localPosition = _modelAnchorRestPos + new Vector3(0f, height * 0.55f, 0f);
            _greatPillarObj.transform.localScale = new Vector3(radius, height, radius);
            if (_pillarMat != null)
            {
                Color c = new Color(0.26f * (1f - u), 0.19f * (1f - u), 0.05f * (1f - u), 0f);
                if (_pillarMat.HasProperty(ColorId)) _pillarMat.SetColor(ColorId, c);
                if (_pillarMat.HasProperty(BaseColorId)) _pillarMat.SetColor(BaseColorId, c);
            }
        }

        private void UpdateShatterShards(float dt)
        {
            if (_shatterDelayTimer >= 0f)
            {
                _shatterDelayTimer -= dt;
                if (_shatterDelayTimer < 0f)
                {
                    PlayShatterBurst(_loadedFormId);
                }
            }

            if (_shards.Count == 0) return;
            for (int i = _shards.Count - 1; i >= 0; i--)
            {
                ShatterShard s = _shards[i];
                s.Age += dt;
                if (s.Age >= s.Lifetime || s.Go == null)
                {
                    if (s.Go != null) Destroy(s.Go);
                    _shards.RemoveAt(i);
                    continue;
                }
                s.Velocity.y -= 9.2f * dt;
                s.Go.transform.position += s.Velocity * dt;
                s.Go.transform.Rotate(s.AngularVel * dt, Space.Self);
                float remain = 1f - Mathf.Clamp01(s.Age / s.Lifetime);
                if (remain < 0.35f)
                {
                    s.Go.transform.localScale = s.BaseScale * Mathf.Lerp(0.15f, 1f, remain / 0.35f);
                }
            }
        }

        private void UpdateRainbowAndEmission(float dt)
        {
            bool needsEmissionRefresh = false;
            Color extraEmit = Color.black;

            if (_rainbowActive)
            {
                _rainbowTimer += dt;
                needsEmissionRefresh = true;
                if (_rainbowTimer > 1.6f)
                {
                    _rainbowActive = false;
                    if (rainbowOverlay != null) rainbowOverlay.gameObject.SetActive(false);
                    if (greatSuccessLabel != null) greatSuccessLabel.gameObject.SetActive(false);
                }
                else if (_activeModelObj == null)
                {
                    ApplyRainbowOverlayColor();
                }
            }

            if (_redPulseTimer < 0.25f)
            {
                _redPulseTimer += dt;
                float env = 1f - Mathf.Clamp01(_redPulseTimer / 0.25f);
                extraEmit += new Color(1.0f, 0.32f, 0.08f) * (1.2f * env);
                needsEmissionRefresh = true;
            }

            if (_damageFlashTimer < 0.30f)
            {
                _damageFlashTimer += dt;
                // Two sharp dark-red crack pulses over 0.30s
                float pulse = Mathf.Abs(Mathf.Sin(_damageFlashTimer / 0.30f * Mathf.PI * 2f));
                extraEmit += new Color(0.95f, 0.08f, 0.05f) * (1.35f * pulse);
                needsEmissionRefresh = true;
            }
            else if (_pendingShatterCrackGlow)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 9f);
                extraEmit += new Color(0.95f, 0.10f, 0.06f) * (1.2f * pulse);
                needsEmissionRefresh = true;
            }

            if (needsEmissionRefresh && _activeModelObj != null && _lastSword != null)
            {
                ApplySwordEmissionWithOverlay(extraEmit);
            }
        }
    }
}
