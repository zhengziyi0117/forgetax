using System.Collections.Generic;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Anti-stuck mobile forge button trigger (P0-1):
    /// - 1 tap = 1 crisp single strike (never latches into continuous forging!).
    /// - Continuous hold must exceed holdRepeatDelay (>= 0.45s) while hardware touch/mouse is still down.
    /// - Immediately stops on OnPointerUp, OnPointerExit, OnDisable, focus loss, pause, OR per-frame watchdog
    ///   when !Input.GetMouseButton(0) && Input.touchCount == 0.
    /// </summary>
    public sealed class HoldStrikeTrigger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float DefaultHoldRepeatDelay = 0.45f;
        public float holdRepeatDelay = DefaultHoldRepeatDelay;

        /// <summary>Only set true inside automated probes simulating a continuous hardware touch.</summary>
        public static bool TestSimulateHardwarePress;

        public Action OnSingleStrike;
        public Action OnHoldStart;
        public Action OnHoldEnd;
        public Func<bool> CanHold;

        private bool _pressing;
        private bool _holdRepeatStarted;
        private bool _handledOnPointerDown;
        private float _pressStartTime;

        public bool IsPressing => _pressing;
        public bool IsHoldRepeatActive => _holdRepeatStarted;

        public bool ConsumeHandledOnPointerDown()
        {
            bool v = _handledOnPointerDown;
            _handledOnPointerDown = false;
            return v;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _handledOnPointerDown = false;
            if (CanHold == null || !CanHold()) return;

            // Fire strictly ONE crisp hammer strike immediately on tap down.
            _handledOnPointerDown = true;
            _pressing = true;
            _holdRepeatStarted = false;
            _pressStartTime = Time.unscaledTime;
            OnSingleStrike?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => EndHold();
        public void OnPointerExit(PointerEventData eventData) => EndHold();
        private void OnDisable() => EndHold();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) EndHold(); }
        private void OnApplicationPause(bool pauseStatus) { if (pauseStatus) EndHold(); }

        private void Update()
        {
            TickWatchdog(Time.unscaledDeltaTime);
        }

        public void TickWatchdog(float dt)
        {
            if (!_pressing) return;

            bool hardwarePressed = Input.GetMouseButton(0)
                || Input.touchCount > 0
                || WeChatTouchBridge.HasActiveDirectTouch
                || TestSimulateHardwarePress;
            if (!hardwarePressed)
            {
                EndHold();
                return;
            }

            if (CanHold == null || !CanHold())
            {
                EndHold();
                return;
            }

            if (!_holdRepeatStarted)
            {
                float elapsed = Time.unscaledTime - _pressStartTime;
                if (elapsed >= Mathf.Max(0.45f, holdRepeatDelay))
                {
                    _holdRepeatStarted = true;
                    OnHoldStart?.Invoke();
                }
            }
        }

        public void EndHold()
        {
            bool wasHolding = _holdRepeatStarted;
            _pressing = false;
            _holdRepeatStarted = false;
            if (wasHolding)
            {
                OnHoldEnd?.Invoke();
            }
        }
    }


    /// <summary>
    /// Crisp 0.94x press scale feedback for primary HUD & modal buttons (works even when Time.timeScale == 0).
    /// Safely triggers a subtle WeChat haptic tap on real phones when available.
    /// </summary>
    public sealed class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.94f;
        private Vector3 _baseScale = Vector3.one;
        private bool _captured;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _captured = true;
        }

        private void OnDisable()
        {
            if (_captured) transform.localScale = _baseScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_captured) { _baseScale = transform.localScale; _captured = true; }
            Button btn = GetComponent<Button>();
            if (btn != null && !btn.interactable) return;
            transform.localScale = _baseScale * pressedScale;
            TryVibrateShort();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_captured) transform.localScale = _baseScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_captured) transform.localScale = _baseScale;
        }

        private static bool _vibrateInitialized;
        private static MethodInfo _vibrateMethod;
        private static object[] _vibrateArgs;

        private static void TryVibrateShort()
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            try
            {
                if (!_vibrateInitialized)
                {
                    _vibrateInitialized = true;
                    Type wxType = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX, Assembly-CSharp");
                    if (wxType == null) return;
                    MethodInfo m = wxType.GetMethod("VibrateShort", BindingFlags.Public | BindingFlags.Static);
                    if (m == null) return;
                    var parms = m.GetParameters();
                    if (parms.Length == 1)
                    {
                        object opt = Activator.CreateInstance(parms[0].ParameterType);
                        FieldInfo tf = parms[0].ParameterType.GetField("type", BindingFlags.Public | BindingFlags.Instance);
                        if (tf != null && tf.FieldType == typeof(string)) tf.SetValue(opt, "light");
                        _vibrateMethod = m;
                        _vibrateArgs = new[] { opt };
                    }
                }
                if (_vibrateMethod != null)
                {
                    _vibrateMethod.Invoke(null, _vibrateArgs);
                }
            }
            catch { /* Ignore haptic errors on unsupported devices */ }
#endif
        }
    }

    /// <summary>
    /// Clean, immersive mobile HUD for the 3D first-person ForgeTax workshop:
    /// - Zero persistent bottom-right buttons when roaming away from stations.
    /// - Contextual dark-brass pill button(s) appear ONLY when aiming at or standing near a 3D station.
    /// - Circular translucent joystick bottom-left + tiny circular crosshair dot + safe-area top pills.
    /// </summary>
    public sealed class MinimalHudController : MonoBehaviour
    {
        [Header("Safe-Area Layout Roots")]
        public RectTransform topCornerStripRect;
        public RectTransform stationLabelRect;
        public RectTransform topBannerRect;
        public RectTransform virtualJoystickRect;
        public RectTransform bottomActionBarRect;
        public RectTransform relicActionBarRect;

        [Header("Mobile Touch Controls (Dual-Path UGUI + WeChatTouchBridge)")]
        public TouchLookPad touchLookPad;
        public FloatingJoystickZone floatingJoystickZone;
        public MobileVirtualJoystick virtualJoystick;

        [Header("Top & Center HUD")]
        public Text cornerInfoText;
        public Text stationNameText;
        public GameObject starterHintBanner;
        public Text starterHintBannerText;
        public GameObject aimPromptRoot;
        public Text aimPromptText;
        public Image crosshairImage;
        public RectTransform crosshairRect;
        public Sprite crosshairDotSprite;
        public Sprite crosshairRingSprite;
        public Text toastText;

        [Header("Top-Left Menu & Day-1 Edge Arrows & Restart Fade")]
        public RectTransform menuButtonRect;
        public Button menuButton;
        public GameObject menuPanel;
        public Button menuRestartButton;
        public Text menuRestartLabel;
        public Button menuAudioToggleButton;
        public Text menuAudioToggleLabel;
        public Button menuCloseButton;
        public GameObject leftTurnArrow;
        public GameObject rightTurnArrow;
        public Image fadeOverlayImage;

        [Header("Starter Relic 2D Contextual Inspect Card")]
        public GameObject relicInspectCard;
        public RectTransform relicInspectCardRect;
        public Text relicInspectNameText;
        public Text relicInspectDescText;
        public Button relicInspectTakeButton;
        public Text relicInspectTakeLabel;

        [Header("Contextual Bottom-Right Action Buttons (Hidden While Roaming)")]
        public Button primaryActionButton;
        public Text primaryActionLabel;
        public Button secondaryActionButton;
        public Text secondaryActionLabel;
        public Button tertiaryActionButton;
        public Text tertiaryActionLabel;
        public Button cycleSwordButton;
        public Text cycleSwordLabel;

        [Header("Relic Action Buttons")]
        public Button crystalBallActionButton;
        public Text crystalBallActionLabel;
        public Button discardAltarActionButton;
        public Text discardAltarActionLabel;

        [Header("Secondary Modals (Only Shown When Triggered)")]
        public GameObject shatterRescuePanel;
        public Text shatterRescueText;
        public Button rescueScaleButton;
        public Button rescueClockButton;
        public Button acceptShatterButton;

        public GameObject ghostMerchantPanel;
        public Button[] ghostItemButtons;
        public Text[] ghostItemButtonTexts;
        public Button closeGhostButton;

        public GameObject bossPanel;
        public Text bossStatusText;
        public Button bossSlashButton;
        public Button bossUltButton;

        public GameObject endRunPanel;
        public Text endRunTitleText;
        public Button endRunPrimaryButton;
        public Text endRunPrimaryLabel;
        public Button endRunRestartButton;

        private const string AudioMutedPrefsKey = "ForgeTax_AudioMuted";
        private const string OnboardingDonePrefsKey = "ForgeTax_OnboardingDone_v26";
        public static MinimalHudController Instance { get; private set; }
        public static bool AudioMuted { get; private set; }
        public static event Action<bool> OnAudioMutedChanged;

        /// <summary>Track A: fired when the player taps the runtime 「丢到地上」 drop button.</summary>
        public event Action DropRequested;

        /// <summary>Track A: continue an existing save from the title screen.</summary>
        public event Action ContinueGameRequested;
        /// <summary>Track A: start a fresh run from the title screen (codex meta kept).</summary>
        public event Action NewGameRequested;
        /// <summary>Track A: return from in-run menu to the title screen.</summary>
        public event Action ReturnToMainMenuRequested;

        public bool IsGhostModalOpen =>
            _ghostModalOpen
            || (_relicPanelOverlay != null && _relicPanelOverlay.IsGhostShopView);
        /// <summary>
        /// True for in-run MenuModal, title/codex, or relic panel — piggybacks ForgeGameController.HasBlockingModalOpen on 4c20bd5.
        /// </summary>
        public bool IsMenuModalOpen =>
            _menuModalOpen
            || IsMainMenuOrCodexOpen
            || (_relicPanelOverlay != null && _relicPanelOverlay.IsOpen);

        /// <summary>Track A §4.2: EquippedRelicSlot = 10 (enum lands with Track A).</summary>
        private const InteractableKind EquippedRelicSlotKind = (InteractableKind)10;
        public bool IsMainMenuOrCodexOpen =>
            (_mainMenuOverlay != null && _mainMenuOverlay.IsOpen)
            || (_codexOverlay != null && _codexOverlay.IsOpen);
        public bool IsCrosshairHoverActive => _crosshairHoverActive;
        public string CurrentHoverPromptText => aimPromptRoot != null && aimPromptRoot.activeSelf && aimPromptText != null ? aimPromptText.text : string.Empty;

        private static readonly Color PrimaryForgeFill = new Color(0.722f, 0.478f, 0.157f, 1f);   // #B87A28
        private static readonly Color PrimaryForgeHighlight = new Color(0.910f, 0.722f, 0.376f, 1f); // #E8B860
        private static readonly Color PrimaryForgeBorder = new Color(0.290f, 0.188f, 0.078f, 1f);  // #4A3014
        private static readonly Color PrimaryForgeText = new Color(1f, 0.973f, 0.918f, 1f);        // #FFF8EA
        private static readonly Color SecondaryForgeFill = new Color(0.141f, 0.118f, 0.102f, 0.92f); // #241E1A
        private static readonly Color SecondaryForgeBorder = new Color(0.561f, 0.427f, 0.231f, 1f); // #8F6D3B
        private static readonly Color SecondaryForgeText = new Color(0.957f, 0.914f, 0.839f, 1f);   // #F4E9D6
        private static readonly Color GuideBannerBg = new Color(20f / 255f, 16f / 255f, 13f / 255f, 0.78f);
        private static readonly Color GuideAccent = new Color(0.910f, 0.573f, 0.165f, 1f); // #E8922A

        private ForgeGameController _controller;
        private WorkshopStation _currentStation;
        private WorkshopInteractable _aimedInteractable;
        private WorkshopInteractable _proximityInteractable;
        private WorkshopInteractable _activeContextTarget;
        private float _toastTimer;
        private bool _ghostModalOpen;
        private bool _menuModalOpen;
        private bool _menuRestartConfirmPending;
        private bool _crosshairHoverActive;
        private bool _primaryHoldWired;
        private float _fadeTimer;
        private float _fadeDuration;
        private int _lastScreenW;
        private int _lastScreenH;
        private StarterRelicTableStation _cachedStarterTable;
        private bool _starterTableLookupDone;
        private SwordInfoOverlay _swordInfoOverlay;
        private MainMenuOverlay _mainMenuOverlay;
        private SwordCodexOverlay _codexOverlay;
        private RelicPanelOverlay _relicPanelOverlay;
        private Button _dropButton;
        private Text _dropButtonLabel;
        private RectTransform _dropButtonRect;
        private bool _dropButtonVisible;
        private bool _rightThumbLayoutApplied;
        private float _idleSeconds;
        private float _fallbackBannerUntil;
        private int _lastApproachHintStep = -1;
        private float _approachHintUntil;
        private GameObject _approachHintRoot;
        private Text _approachHintText;
        private GameObject _edgeDiamondRoot;
        private RectTransform _edgeDiamondRect;
        private Text _edgeDiamondLabel;
        private float _offscreenSeconds;
        private Image _cornerStripBg;
        private Button _returnToMenuButton;
        private Button _qualityToggleButton;
        private Text _qualityToggleLabel;
        private float _lastBackPressTime = -10f;
        private Button _relicStripButton;
        private bool _runtimeUiReady;
        private int _codexUnlocked;
        private int _codexTotal = 78;

        private void Awake()
        {
            Instance = this;
            AudioMuted = PlayerPrefs.GetInt(AudioMutedPrefsKey, 0) == 1;
            if (crosshairDotSprite == null && crosshairImage != null)
            {
                crosshairDotSprite = crosshairImage.sprite;
            }
            if (crosshairRingSprite == null)
            {
                crosshairRingSprite = Resources.Load<Sprite>("UI/JoystickRing");
            }
            EnsureRuntimeUi();
            EnsureDropButton();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            ForgeUiText.ApplySceneStaticTextOverrides();
            EnsureRuntimeUi();
            _swordInfoOverlay = SwordInfoOverlay.EnsureOn(this);
            EnsureDropButton();
            ApplySafeArea();
        }

        /// <summary>
        /// Track A contract: show/hide the runtime 「丢到地上」 button (hidden by default).
        /// </summary>
        public void SetDropButtonVisible(bool visible)
        {
            _dropButtonVisible = visible;
            EnsureDropButton();
            if (_dropButton != null && _dropButton.gameObject.activeSelf != visible)
                _dropButton.gameObject.SetActive(visible);
        }

        public void ShowMainMenu(bool hasSave, int savedDay, long savedGold, int savedRelics, int codexUnlocked, int codexTotal)
        {
            EnsureRuntimeUi();
            CloseMenuPanel();
            _relicPanelOverlay?.CloseSilent();
            _codexOverlay?.Hide();
            _codexUnlocked = Mathf.Max(0, codexUnlocked);
            _codexTotal = Mathf.Max(1, codexTotal);
            if (_mainMenuOverlay == null) _mainMenuOverlay = MainMenuOverlay.EnsureOn(this);
            WireMainMenuCallbacks();
            _mainMenuOverlay.Show(hasSave, savedDay, savedGold, savedRelics, _codexUnlocked, _codexTotal);
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        private void OnCodexOverlayClosed()
        {
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        private void OnRelicPanelClosed()
        {
            if (_controller != null) _controller.RefreshAll();
            else SetTouchInterceptionBlocked(IsMenuModalOpen || _ghostModalOpen);
        }

        private readonly Dictionary<GameObject, bool> _titleHiddenHudStates = new Dictionary<GameObject, bool>();
        private readonly List<GameObject> _titleHideTargets = new List<GameObject>(48);
        private readonly List<Canvas> _cachedWorldCanvases = new List<Canvas>(16);
        private bool _worldCanvasesCached;
        private bool _titleHudHidden;

        /// <summary>
        /// v24 polish: hides in-game HUD (menu button, status strip, guide banner, joystick, crosshair, action bars,
        /// prompts, arrows, drop button) while the title screen or codex is open, restoring prior states afterwards.
        /// </summary>
        private void ApplyTitleScreenHudVisibility()
        {
            bool hide = IsMainMenuOrCodexOpen;
            if (!hide && !_titleHudHidden) return;
            _titleHudHidden = hide;

            var targets = _titleHideTargets;
            targets.Clear();
            void Add(Component c) { if (c != null) targets.Add(c.gameObject); }
            void AddGo(GameObject g) { if (g != null) targets.Add(g); }
            Add(menuButton); Add(menuButtonRect); Add(topCornerStripRect); Add(stationLabelRect); AddGo(starterHintBanner);
            Add(topBannerRect); if (topBannerRect != null && topBannerRect.parent != null && topBannerRect.parent != transform) AddGo(topBannerRect.parent.gameObject); Add(virtualJoystickRect); Add(floatingJoystickZone); Add(crosshairImage); Add(crosshairRect);
            Add(bottomActionBarRect); Add(relicActionBarRect); AddGo(aimPromptRoot); AddGo(leftTurnArrow); AddGo(rightTurnArrow);
            AddGo(_edgeDiamondRoot); AddGo(_approachHintRoot);
            AddGo(_dropButton != null ? _dropButton.gameObject : null);
            AddGo(relicInspectCard); // NOTE: SwordInfoOverlay lives on the HUD canvas object itself — never deactivate it (that hides the whole canvas).
            if (toastText != null) AddGo(toastText.gameObject);
            if (hide || _titleHudHidden)
            {
                // World-space station boards (calendar, probability board, signs) sit on top of the title scrim.
                if (!_worldCanvasesCached || HasNullCanvas(_cachedWorldCanvases))
                {
                    _cachedWorldCanvases.Clear();
                    Canvas[] allCanvases = FindObjectsOfType<Canvas>(true);
                    for (int i = 0; i < allCanvases.Length; i++)
                    {
                        Canvas c = allCanvases[i];
                        if (c != null && c.renderMode == RenderMode.WorldSpace && c.gameObject != gameObject)
                            _cachedWorldCanvases.Add(c);
                    }
                    _worldCanvasesCached = true;
                }
                for (int i = 0; i < _cachedWorldCanvases.Count; i++)
                {
                    Canvas c = _cachedWorldCanvases[i];
                    if (c != null) targets.Add(c.gameObject);
                }
                foreach (var kv in _titleHiddenHudStates)
                {
                    if (kv.Key != null && !targets.Contains(kv.Key)) targets.Add(kv.Key);
                }
            }

            if (hide)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    GameObject g = targets[i];
                    if (!_titleHiddenHudStates.ContainsKey(g)) _titleHiddenHudStates[g] = g.activeSelf;
                    g.SetActive(false);
                }
            }
            else
            {
                foreach (var kv in _titleHiddenHudStates)
                {
                    if (kv.Key != null) kv.Key.SetActive(kv.Value);
                }
                _titleHiddenHudStates.Clear();
            }
        }

        private static bool HasNullCanvas(List<Canvas> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) return true;
            }
            return false;
        }

        public void HideMainMenu()
        {
            _mainMenuOverlay?.Hide();
            _codexOverlay?.Hide();
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        public void BindCodexCallbacks(
            Func<SwordFormDef[]> getAllForms,
            Func<string, (bool unlocked, int bestLv, long bestVal, int count)> getRecord,
            Action<string, bool> showPreviewForm,
            Action<Vector2> dragPreview,
            Action hidePreview,
            Func<Texture> getPreviewTexture)
        {
            EnsureRuntimeUi();
            if (_codexOverlay == null) _codexOverlay = SwordCodexOverlay.EnsureOn(this);
            _codexOverlay.OnClosed = OnCodexOverlayClosed;
            _codexOverlay.BindCallbacks(getAllForms, getRecord, showPreviewForm, dragPreview, hidePreview, getPreviewTexture);
        }

        public void RefreshCodexProgress(int unlocked, int total)
        {
            _codexUnlocked = Mathf.Max(0, unlocked);
            _codexTotal = Mathf.Max(1, total);
            _mainMenuOverlay?.RefreshCodexBadge(_codexUnlocked, _codexTotal);
            _codexOverlay?.RefreshProgress(_codexUnlocked, _codexTotal);
        }

        private void WireMainMenuCallbacks()
        {
            if (_mainMenuOverlay == null) return;
            _mainMenuOverlay.OnContinue = () =>
            {
                HideMainMenu();
                ContinueGameRequested?.Invoke();
            };
            _mainMenuOverlay.OnNewGame = () =>
            {
                HideMainMenu();
                NewGameRequested?.Invoke();
            };
            _mainMenuOverlay.OnOpenCodex = OpenCodexFromMenu;
        }

        private void OpenCodexFromMenu()
        {
            EnsureRuntimeUi();
            if (_codexOverlay == null) _codexOverlay = SwordCodexOverlay.EnsureOn(this);
            _codexOverlay.OnClosed = OnCodexOverlayClosed;
            if (_codexTotal <= 0) _codexTotal = SwordForms.FormCount;
            _codexOverlay.Show(_codexUnlocked, _codexTotal);
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        private void EnsureDropButton()
        {
            if (_dropButton != null)
            {
                StyleSecondaryForgeButton(_dropButton, _dropButtonLabel, minHeight: 88f);
                // Low-sat dark red outline to reduce mis-taps (design §2.7 / §2.8).
                Outline dropOutline = _dropButton.GetComponent<Outline>();
                if (dropOutline != null) dropOutline.effectColor = new Color(0.55f, 0.18f, 0.16f, 0.9f);
                return;
            }

            GameObject go = new GameObject("DropToFloorBtn", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _dropButtonRect = go.GetComponent<RectTransform>();
            // v26 D slot: left of A, right-thumb column (anchor/pivot bottom-right).
            _dropButtonRect.anchorMin = new Vector2(1f, 0f);
            _dropButtonRect.anchorMax = new Vector2(1f, 0f);
            _dropButtonRect.pivot = new Vector2(1f, 0f);
            _dropButtonRect.anchoredPosition = new Vector2(-288f, 180f);
            _dropButtonRect.sizeDelta = new Vector2(160f, 88f);

            Image bg = go.AddComponent<Image>();
            bg.color = SecondaryForgeFill;
            _dropButton = go.AddComponent<Button>();
            _dropButton.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
            _dropButton.onClick.AddListener(() => DropRequested?.Invoke());

            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(6f, 4f);
            labelRt.offsetMax = new Vector2(-6f, -4f);
            _dropButtonLabel = labelGo.AddComponent<Text>();
            _dropButtonLabel.font = ForgeFontProvider.GetFont();
            _dropButtonLabel.fontSize = 22;
            _dropButtonLabel.alignment = TextAnchor.MiddleCenter;
            _dropButtonLabel.color = SecondaryForgeText;
            _dropButtonLabel.raycastTarget = false;
            _dropButtonLabel.text = ForgeUiText.DropToFloor;

            StyleSecondaryForgeButton(_dropButton, _dropButtonLabel, minHeight: 88f);
            Outline outline = _dropButton.GetComponent<Outline>();
            if (outline != null) outline.effectColor = new Color(0.55f, 0.18f, 0.16f, 0.9f);
            go.SetActive(_dropButtonVisible);
        }

        private void EnsureRuntimeUi()
        {
            if (_runtimeUiReady) return;
            _runtimeUiReady = true;

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1600f, 720f);
                scaler.matchWidthOrHeight = 1.0f;
            }

            ReplaceHamburgerGlyph();
            RestyleObjectiveGuideBanner();
            EnsureRelicStripHitTarget();
            EnsureReturnToMainMenuButton();
            StyleWorkshopActionButtons();

            _mainMenuOverlay = MainMenuOverlay.EnsureOn(this);
            WireMainMenuCallbacks();
            _codexOverlay = SwordCodexOverlay.EnsureOn(this);
            _codexOverlay.OnClosed = OnCodexOverlayClosed;
            _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
            _relicPanelOverlay.OnClosed = OnRelicPanelClosed;
            if (_controller != null) _relicPanelOverlay.Bind(_controller);
        }

        private void ReplaceHamburgerGlyph()
        {
            if (menuButton == null) return;
            Transform labelTf = menuButton.transform.Find("Label");
            if (labelTf != null)
            {
                labelTf.gameObject.SetActive(false);
                Text labelText = labelTf.GetComponent<Text>();
                if (labelText != null) labelText.text = "";
            }

            if (menuButton.transform.Find("HamburgerBar_0") != null) return;

            Color barColor = new Color(0.98f, 0.90f, 0.70f, 1f);
            float[] offsets = { 6.5f, 0f, -6.5f };
            for (int i = 0; i < 3; i++)
            {
                GameObject bar = new GameObject("HamburgerBar_" + i, typeof(RectTransform));
                bar.transform.SetParent(menuButton.transform, false);
                RectTransform rt = bar.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, offsets[i]);
                rt.sizeDelta = new Vector2(22f, 2.8f);
                Image img = bar.AddComponent<Image>();
                img.color = barColor;
                img.raycastTarget = false;
            }
        }

        private void RestyleObjectiveGuideBanner()
        {
            if (topBannerRect == null && starterHintBanner != null)
                topBannerRect = starterHintBanner.GetComponent<RectTransform>();
            if (topBannerRect == null) return;

            topBannerRect.anchorMin = new Vector2(0f, 1f);
            topBannerRect.anchorMax = new Vector2(0f, 1f);
            topBannerRect.pivot = new Vector2(0f, 1f);
            topBannerRect.sizeDelta = new Vector2(380f, 34f);

            Image bg = topBannerRect.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = GuideBannerBg;
                bg.raycastTarget = false;
            }
            Outline border = topBannerRect.GetComponent<Outline>();
            if (border != null)
            {
                border.effectColor = new Color(0.35f, 0.28f, 0.18f, 0.55f);
                border.effectDistance = new Vector2(1f, -1f);
            }

            Transform accentTf = topBannerRect.Find("GoldAccentBar");
            if (accentTf == null)
            {
                GameObject accent = new GameObject("GoldAccentBar", typeof(RectTransform));
                accent.transform.SetParent(topBannerRect, false);
                RectTransform art = accent.GetComponent<RectTransform>();
                art.anchorMin = new Vector2(0f, 0f);
                art.anchorMax = new Vector2(0f, 1f);
                art.pivot = new Vector2(0f, 0.5f);
                art.anchoredPosition = Vector2.zero;
                art.sizeDelta = new Vector2(3f, 0f);
                Image accentImg = accent.AddComponent<Image>();
                accentImg.color = GuideAccent;
                accentImg.raycastTarget = false;
            }

            if (starterHintBannerText != null)
            {
                starterHintBannerText.alignment = TextAnchor.MiddleLeft;
                starterHintBannerText.resizeTextForBestFit = true;
                starterHintBannerText.resizeTextMinSize = 11;
                starterHintBannerText.resizeTextMaxSize = 16;
                RectTransform textRt = starterHintBannerText.rectTransform;
                // v24 polish: scene text uses point anchors (0.5,0.5); offsets alone collapsed the rect to negative size.
                textRt.anchorMin = Vector2.zero;
                textRt.anchorMax = Vector2.one;
                textRt.offsetMin = new Vector2(14f, 2f);
                textRt.offsetMax = new Vector2(-8f, -2f);
                starterHintBannerText.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        private void EnsureRelicStripHitTarget()
        {
            if (_relicStripButton != null || topCornerStripRect == null) return;

            GameObject hit = new GameObject("RelicStripHit", typeof(RectTransform));
            hit.transform.SetParent(topCornerStripRect, false);
            RectTransform rt = hit.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = hit.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.001f);
            img.raycastTarget = true;
            _relicStripButton = hit.AddComponent<Button>();
            _relicStripButton.targetGraphic = img;
            _relicStripButton.onClick.AddListener(OpenRelicDrawer);

            if (cornerInfoText != null)
            {
                cornerInfoText.resizeTextForBestFit = true;
                cornerInfoText.resizeTextMinSize = 11;
                cornerInfoText.resizeTextMaxSize = 18;
                cornerInfoText.raycastTarget = false;
            }
        }

        private void EnsureReturnToMainMenuButton()
        {
            if (_returnToMenuButton != null || menuPanel == null) return;

            RectTransform panelRt = menuPanel.GetComponent<RectTransform>();
            if (panelRt != null && panelRt.sizeDelta.y < 440f)
                panelRt.sizeDelta = new Vector2(panelRt.sizeDelta.x, 440f);

            // Shift existing buttons up slightly to make room for quality toggle & return-to-menu.
            if (menuRestartButton != null)
            {
                RectTransform rt = menuRestartButton.GetComponent<RectTransform>();
                if (rt != null) rt.anchoredPosition = new Vector2(0f, 112f);
            }
            if (menuAudioToggleButton != null)
            {
                RectTransform rt = menuAudioToggleButton.GetComponent<RectTransform>();
                if (rt != null) rt.anchoredPosition = new Vector2(0f, 48f);
            }
            if (menuCloseButton != null)
            {
                RectTransform rt = menuCloseButton.GetComponent<RectTransform>();
                if (rt != null) rt.anchoredPosition = new Vector2(0f, -144f);
            }

            Font font = ForgeFontProvider.GetFont();

            if (_qualityToggleButton == null)
            {
                GameObject qgo = new GameObject("MenuQualityToggleBtn", typeof(RectTransform));
                qgo.transform.SetParent(menuPanel.transform, false);
                RectTransform qrt = qgo.GetComponent<RectTransform>();
                qrt.anchorMin = new Vector2(0.5f, 0.5f);
                qrt.anchorMax = new Vector2(0.5f, 0.5f);
                qrt.pivot = new Vector2(0.5f, 0.5f);
                qrt.anchoredPosition = new Vector2(0f, -16f);
                qrt.sizeDelta = new Vector2(320f, 50f);
                Image qbg = qgo.AddComponent<Image>();
                qbg.color = SecondaryForgeFill;
                Outline qol = qgo.AddComponent<Outline>();
                qol.effectColor = SecondaryForgeBorder;
                qol.effectDistance = new Vector2(1.5f, -1.5f);
                _qualityToggleButton = qgo.AddComponent<Button>();
                _qualityToggleButton.targetGraphic = qbg;
                qgo.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
                _qualityToggleButton.onClick.AddListener(OnQualityToggleClicked);

                GameObject qlGo = new GameObject("Label", typeof(RectTransform));
                qlGo.transform.SetParent(qgo.transform, false);
                RectTransform qlRt = qlGo.GetComponent<RectTransform>();
                qlRt.anchorMin = Vector2.zero;
                qlRt.anchorMax = Vector2.one;
                qlRt.offsetMin = Vector2.zero;
                qlRt.offsetMax = Vector2.zero;
                _qualityToggleLabel = qlGo.AddComponent<Text>();
                _qualityToggleLabel.font = font;
                _qualityToggleLabel.fontSize = 20;
                _qualityToggleLabel.alignment = TextAnchor.MiddleCenter;
                _qualityToggleLabel.color = SecondaryForgeText;
                _qualityToggleLabel.raycastTarget = false;
                RefreshQualityToggleLabel();
            }

            GameObject go = new GameObject("MenuReturnMainBtn", typeof(RectTransform));
            go.transform.SetParent(menuPanel.transform, false);
            RectTransform btnRt = go.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0.5f);
            btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(0f, -80f);
            btnRt.sizeDelta = new Vector2(320f, 50f);
            Image bg = go.AddComponent<Image>();
            bg.color = SecondaryForgeFill;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = SecondaryForgeBorder;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            _returnToMenuButton = go.AddComponent<Button>();
            _returnToMenuButton.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
            _returnToMenuButton.onClick.AddListener(() =>
            {
                CloseMenuPanel();
                ReturnToMainMenuRequested?.Invoke();
            });

            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            Text label = labelGo.AddComponent<Text>();
            label.font = font;
            label.fontSize = 20;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = SecondaryForgeText;
            label.raycastTarget = false;
            label.text = ForgeUiText.ReturnToMainMenu;
        }

        private void OnQualityToggleClicked()
        {
            ForgeVisualProfile next = ForgeQualityProfile.ToggleProfile();
            RefreshQualityToggleLabel();
            ShowToast(next == ForgeVisualProfile.AppHigh
                ? "已切换：高精 App 材质（60fps · 软阴影）"
                : "已切换：轻量小游戏材质（45fps · 无阴影）");
        }

        private void RefreshQualityToggleLabel()
        {
            if (_qualityToggleLabel != null)
            {
                _qualityToggleLabel.text = ForgeQualityProfile.IsHighQuality
                    ? "画质材质：高精 App 版"
                    : "画质材质：轻量小游戏版";
            }
        }

        private void OpenRelicDrawer()
        {
            EnsureRuntimeUi();
            if (_relicPanelOverlay == null) _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
            _relicPanelOverlay.OnClosed = OnRelicPanelClosed;
            if (_controller != null) _relicPanelOverlay.Bind(_controller);
            _relicPanelOverlay.OpenEquippedDrawer();
            if (_controller != null) _controller.RefreshAll();
            else SetTouchInterceptionBlocked(true);
        }

        /// <summary>
        /// Track A §4.2 contract: open full-slot replace picker for a vending shop card.
        /// </summary>
        public void OpenRelicReplaceModal(int vendingSlotIndex)
        {
            EnsureRuntimeUi();
            if (_relicPanelOverlay == null) _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
            _relicPanelOverlay.OnClosed = OnRelicPanelClosed;
            if (_controller != null) _relicPanelOverlay.Bind(_controller);
            _ghostModalOpen = false;
            _relicPanelOverlay.ShowReplaceSelect(vendingSlotIndex);
            if (_controller != null) _controller.RefreshAll();
        }


        private void StyleWorkshopActionButtons()
        {
            StylePrimaryForgeButton(primaryActionButton, primaryActionLabel, minHeight: 92f);
            StyleSecondaryForgeButton(secondaryActionButton, secondaryActionLabel, minHeight: 88f);
            StyleSecondaryForgeButton(tertiaryActionButton, tertiaryActionLabel, minHeight: 88f);
            StyleSecondaryForgeButton(cycleSwordButton, cycleSwordLabel, minHeight: 88f);
            StyleSecondaryForgeButton(crystalBallActionButton, crystalBallActionLabel, minHeight: 88f);
            StyleSecondaryForgeButton(discardAltarActionButton, discardAltarActionLabel, minHeight: 88f);
            StylePrimaryForgeButton(relicInspectTakeButton, relicInspectTakeLabel, minHeight: 92f);
            if (primaryActionLabel != null) primaryActionLabel.fontSize = Mathf.Max(primaryActionLabel.fontSize, 26);
            if (secondaryActionLabel != null) secondaryActionLabel.fontSize = Mathf.Max(secondaryActionLabel.fontSize, 22);
            if (tertiaryActionLabel != null) tertiaryActionLabel.fontSize = Mathf.Max(tertiaryActionLabel.fontSize, 22);
            LayoutRightThumbActionColumn();
        }

        /// <summary>
        /// v26: restyle BottomActionBar as a right-thumb vertical column (A/B/C) instead of a flush bottom row.
        /// </summary>
        private void LayoutRightThumbActionColumn()
        {
            if (bottomActionBarRect != null)
            {
                bottomActionBarRect.anchorMin = new Vector2(1f, 0f);
                bottomActionBarRect.anchorMax = new Vector2(1f, 0f);
                bottomActionBarRect.pivot = new Vector2(1f, 0f);
                // Tall enough for A+B+C (92+16+88+16+88 = 300) plus padding.
                bottomActionBarRect.sizeDelta = new Vector2(208f, 320f);
                // Clear any leftover Image that would paint a wide bar behind the column.
                Image barBg = bottomActionBarRect.GetComponent<Image>();
                if (barBg != null) barBg.color = new Color(0f, 0f, 0f, 0f);
            }

            // A bottom 0 (208x92), B bottom 108 (208x88), C bottom 212 (208x88) — relative to container.
            LayoutThumbSlot(primaryActionButton, 0f, 208f, 92f);
            LayoutThumbSlot(secondaryActionButton, 108f, 208f, 88f);
            LayoutThumbSlot(tertiaryActionButton, 212f, 208f, 88f);
            // cycleSword rarely used; park it on B slot geometry so it never sits in the old left row.
            LayoutThumbSlot(cycleSwordButton, 108f, 208f, 88f);

            if (relicActionBarRect != null)
            {
                relicActionBarRect.anchorMin = new Vector2(1f, 0f);
                relicActionBarRect.anchorMax = new Vector2(1f, 0f);
                relicActionBarRect.pivot = new Vector2(1f, 0f);
                relicActionBarRect.sizeDelta = new Vector2(208f, 192f);
                Image relicBg = relicActionBarRect.GetComponent<Image>();
                if (relicBg != null) relicBg.color = new Color(0f, 0f, 0f, 0f);
            }
            // Crystal / discard stack into C and above-C within the relic column.
            LayoutThumbSlot(crystalBallActionButton, 0f, 208f, 88f);
            LayoutThumbSlot(discardAltarActionButton, 104f, 208f, 88f);

            _rightThumbLayoutApplied = true;
        }

        private static void LayoutThumbSlot(Button btn, float bottomY, float width, float height)
        {
            if (btn == null) return;
            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt == null) return;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(0f, bottomY);
            rt.sizeDelta = new Vector2(width, height);
        }

        private static void StylePrimaryForgeButton(Button btn, Text label, float minHeight)
        {
            if (btn == null) return;
            Image bg = btn.targetGraphic as Image ?? btn.GetComponent<Image>();
            if (bg != null) bg.color = PrimaryForgeFill;

            Outline outline = btn.GetComponent<Outline>();
            if (outline == null) outline = btn.gameObject.AddComponent<Outline>();
            outline.effectColor = PrimaryForgeBorder;
            outline.effectDistance = new Vector2(2f, -2f);

            EnsureTopHighlight(btn.transform, PrimaryForgeHighlight);

            ButtonPressFeedback feedback = btn.GetComponent<ButtonPressFeedback>();
            if (feedback == null) feedback = btn.gameObject.AddComponent<ButtonPressFeedback>();
            feedback.pressedScale = 0.95f;

            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null && rt.sizeDelta.y < minHeight)
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, minHeight);

            if (label != null)
            {
                label.color = PrimaryForgeText;
                label.fontSize = Mathf.Max(label.fontSize, 22);
                Outline shadow = label.GetComponent<Outline>();
                if (shadow == null) shadow = label.gameObject.AddComponent<Outline>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                shadow.effectDistance = new Vector2(1f, -1f);
            }
        }

        private static void StyleSecondaryForgeButton(Button btn, Text label, float minHeight)
        {
            if (btn == null) return;
            Image bg = btn.targetGraphic as Image ?? btn.GetComponent<Image>();
            if (bg != null) bg.color = SecondaryForgeFill;

            Outline outline = btn.GetComponent<Outline>();
            if (outline == null) outline = btn.gameObject.AddComponent<Outline>();
            outline.effectColor = SecondaryForgeBorder;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            ButtonPressFeedback feedback = btn.GetComponent<ButtonPressFeedback>();
            if (feedback == null) feedback = btn.gameObject.AddComponent<ButtonPressFeedback>();
            feedback.pressedScale = 0.95f;

            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null && rt.sizeDelta.y < minHeight)
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, minHeight);

            if (label != null)
            {
                label.color = SecondaryForgeText;
                label.fontSize = Mathf.Max(label.fontSize, 18);
            }
        }

        private static void EnsureTopHighlight(Transform buttonTf, Color color)
        {
            if (buttonTf == null) return;
            Transform existing = buttonTf.Find("ForgeTopHighlight");
            if (existing != null) return;
            GameObject hi = new GameObject("ForgeTopHighlight", typeof(RectTransform));
            hi.transform.SetParent(buttonTf, false);
            hi.transform.SetAsFirstSibling();
            RectTransform rt = hi.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 3f);
            Image img = hi.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        public void Bind(ForgeGameController controller)
        {
            _controller = controller;
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            ForgeUiText.ApplySceneStaticTextOverrides();
            EnsureRuntimeUi();
            _swordInfoOverlay = SwordInfoOverlay.EnsureOn(this);
            if (_swordInfoOverlay != null) _swordInfoOverlay.Bind(controller);
            if (_relicPanelOverlay == null) _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
            if (_relicPanelOverlay != null)
            {
                _relicPanelOverlay.OnClosed = OnRelicPanelClosed;
                _relicPanelOverlay.Bind(controller);
            }
            EnsureDropButton();
            ApplySafeArea();

            if (touchLookPad != null)
            {
                touchLookPad.transform.SetAsFirstSibling();
                touchLookPad.OnLookDelta = delta => _controller?.OnTouchLookDelta(delta);
                touchLookPad.OnWorldTap = pos => _controller?.OnTouchWorldTap(pos);
                touchLookPad.CanStartWorldHold = pos => _controller != null && _controller.CanStartTouchHoldAt(pos);
                touchLookPad.OnWorldHoldStart = () => _controller?.BeginButtonHammerHold();
                touchLookPad.OnWorldHoldEnd = () => _controller?.EndButtonHammerHold();
            }

            if (cycleSwordButton != null)
            {
                cycleSwordButton.onClick.RemoveAllListeners();
                cycleSwordButton.onClick.AddListener(() => _controller.CycleSword(1));
            }
            if (primaryActionButton != null)
            {
                primaryActionButton.onClick.RemoveAllListeners();
                primaryActionButton.onClick.AddListener(OnPrimaryAction);
            }
            if (relicInspectTakeButton != null)
            {
                relicInspectTakeButton.onClick.RemoveAllListeners();
                relicInspectTakeButton.onClick.AddListener(OnRelicInspectTake);
            }
            if (primaryActionButton != null)
            {
                HoldStrikeTrigger hold = primaryActionButton.GetComponent<HoldStrikeTrigger>();
                if (hold == null) hold = primaryActionButton.gameObject.AddComponent<HoldStrikeTrigger>();
                hold.CanHold = () => _controller != null
                    && _activeContextTarget != null
                    && _activeContextTarget.kind == InteractableKind.Anvil
                    && _controller.SwordLocation == SwordCarryLocation.OnAnvil
                    && !_controller.NeedsStarterRelicChoice()
                    && !_controller.HasBlockingModalOpen();
                hold.OnSingleStrike = () => _controller?.ExecuteSingleForgeStrike();
                hold.OnHoldStart = () => _controller?.BeginButtonHammerHold();
                hold.OnHoldEnd = () => _controller?.EndButtonHammerHold();
                _primaryHoldWired = true;
            }
            if (secondaryActionButton != null)
            {
                secondaryActionButton.onClick.RemoveAllListeners();
                secondaryActionButton.onClick.AddListener(OnSecondaryAction);
            }
            if (tertiaryActionButton != null)
            {
                tertiaryActionButton.onClick.RemoveAllListeners();
                tertiaryActionButton.onClick.AddListener(OnTertiaryAction);
            }
            if (crystalBallActionButton != null)
            {
                crystalBallActionButton.onClick.RemoveAllListeners();
                crystalBallActionButton.onClick.AddListener(() => _controller.OnUseCrystalBallClicked());
            }
            if (discardAltarActionButton != null)
            {
                discardAltarActionButton.onClick.RemoveAllListeners();
                discardAltarActionButton.onClick.AddListener(() => _controller.OnDiscardTwoFacedAltarClicked());
            }

            if (rescueScaleButton != null)
            {
                rescueScaleButton.onClick.RemoveAllListeners();
                rescueScaleButton.onClick.AddListener(() => _controller.OnRescueWithDragonScaleClicked());
            }
            if (rescueClockButton != null)
            {
                rescueClockButton.onClick.RemoveAllListeners();
                rescueClockButton.onClick.AddListener(() => _controller.OnUseRegretClockClicked());
            }
            if (acceptShatterButton != null)
            {
                acceptShatterButton.onClick.RemoveAllListeners();
                acceptShatterButton.onClick.AddListener(() => _controller.OnConfirmShatterClicked());
            }
            if (closeGhostButton != null)
            {
                closeGhostButton.onClick.RemoveAllListeners();
                closeGhostButton.onClick.AddListener(() =>
                {
                    _ghostModalOpen = false;
                    _controller.RefreshAll();
                });
            }
            if (ghostItemButtons != null)
            {
                for (int i = 0; i < ghostItemButtons.Length; i++)
                {
                    if (ghostItemButtons[i] == null) continue;
                    int idx = i;
                    ghostItemButtons[i].onClick.RemoveAllListeners();
                    ghostItemButtons[i].onClick.AddListener(() => _controller.OnBuyGhostItemClicked(idx));
                }
            }
            if (bossSlashButton != null)
            {
                bossSlashButton.onClick.RemoveAllListeners();
                bossSlashButton.onClick.AddListener(() => _controller.OnAttackBossClicked(false));
            }
            if (bossUltButton != null)
            {
                bossUltButton.onClick.RemoveAllListeners();
                bossUltButton.onClick.AddListener(() => _controller.OnAttackBossClicked(true));
            }
            if (endRunPrimaryButton != null)
            {
                endRunPrimaryButton.onClick.RemoveAllListeners();
                endRunPrimaryButton.onClick.AddListener(OnEndRunPrimary);
            }
            if (endRunRestartButton != null)
            {
                endRunRestartButton.onClick.RemoveAllListeners();
                endRunRestartButton.onClick.AddListener(() => _controller.OnRestartRunClicked());
            }
            if (menuButton != null)
            {
                menuButton.onClick.RemoveAllListeners();
                menuButton.onClick.AddListener(ToggleMenuPanel);
            }
            if (menuRestartButton != null)
            {
                menuRestartButton.onClick.RemoveAllListeners();
                menuRestartButton.onClick.AddListener(OnMenuRestartClicked);
            }
            if (menuAudioToggleButton != null)
            {
                menuAudioToggleButton.onClick.RemoveAllListeners();
                menuAudioToggleButton.onClick.AddListener(OnMenuAudioToggleClicked);
            }
            if (menuCloseButton != null)
            {
                menuCloseButton.onClick.RemoveAllListeners();
                menuCloseButton.onClick.AddListener(CloseMenuPanel);
            }
            RefreshMenuAudioLabel();
        }

        public void ToggleMenuPanel()
        {
            _menuModalOpen = !_menuModalOpen;
            _menuRestartConfirmPending = false;
            RefreshMenuModalVisuals();
            if (_controller != null) _controller.RefreshAll();
        }

        public void CloseMenuPanel()
        {
            if (!_menuModalOpen) return;
            _menuModalOpen = false;
            _menuRestartConfirmPending = false;
            RefreshMenuModalVisuals();
            if (_controller != null) _controller.RefreshAll();
        }

        private void OnMenuRestartClicked()
        {
            if (!_menuRestartConfirmPending)
            {
                _menuRestartConfirmPending = true;
                RefreshMenuModalVisuals();
                return;
            }
            _menuRestartConfirmPending = false;
            _menuModalOpen = false;
            RefreshMenuModalVisuals();
            if (_controller != null) _controller.OnRestartRunClicked();
        }

        private void OnMenuAudioToggleClicked()
        {
            AudioMuted = !AudioMuted;
            try
            {
                PlayerPrefs.SetInt(AudioMutedPrefsKey, AudioMuted ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch { /* Ignore PlayerPrefs error */ }
            RefreshMenuAudioLabel();
            OnAudioMutedChanged?.Invoke(AudioMuted);
            ShowToast(AudioMuted ? "已静音音乐与音效" : "已开启音乐与音效");
        }

        private void RefreshMenuAudioLabel()
        {
            if (menuAudioToggleLabel != null)
            {
                menuAudioToggleLabel.text = AudioMuted ? "音乐与音效：关" : "音乐与音效：开";
            }
        }

        private void RefreshMenuModalVisuals()
        {
            if (menuPanel != null)
            {
                menuPanel.SetActive(_menuModalOpen);
                if (_menuModalOpen) menuPanel.transform.SetAsLastSibling();
            }
            if (menuRestartLabel != null)
            {
                menuRestartLabel.text = _menuRestartConfirmPending ? "确认重开？（再次点击）" : "重新开始本局";
            }
            RefreshMenuAudioLabel();
        }

        public void CloseAllModalsForRestart()
        {
            _ghostModalOpen = false;
            _menuModalOpen = false;
            _menuRestartConfirmPending = false;
            if (menuPanel != null) menuPanel.SetActive(false);
            if (ghostMerchantPanel != null) ghostMerchantPanel.SetActive(false);
            if (endRunPanel != null) endRunPanel.SetActive(false);
            if (shatterRescuePanel != null) shatterRescuePanel.SetActive(false);
            if (bossPanel != null) bossPanel.SetActive(false);
            if (relicInspectCard != null) relicInspectCard.SetActive(false);
            if (leftTurnArrow != null) leftTurnArrow.SetActive(false);
            if (rightTurnArrow != null) rightTurnArrow.SetActive(false);
            _relicPanelOverlay?.CloseSilent();
            _codexOverlay?.Hide();
            _mainMenuOverlay?.Hide();
            SetTouchInterceptionBlocked(false);
        }

        public void PlayRestartFadeTransition(float duration = 0.35f)
        {
            if (fadeOverlayImage == null) return;
            _fadeDuration = Mathf.Max(0.15f, duration);
            _fadeTimer = _fadeDuration;
            fadeOverlayImage.gameObject.SetActive(true);
            fadeOverlayImage.transform.SetAsLastSibling();
            fadeOverlayImage.color = new Color(0f, 0f, 0f, 0.92f);
        }

        private void SetTouchInterceptionBlocked(bool blocked)
        {
            if (touchLookPad != null) touchLookPad.SetRaycastEnabled(!blocked);
            if (floatingJoystickZone != null) floatingJoystickZone.SetRaycastEnabled(!blocked);
        }

        public void ApplySafeArea()
        {
            int sw = Screen.width;
            int sh = Screen.height;
            if (sw <= 0 || sh <= 0) return;
            _lastScreenW = sw;
            _lastScreenH = sh;

            RectTransform canvasRt = GetComponent<RectTransform>();
            float canvasW = (canvasRt != null && canvasRt.rect.width > 10f) ? canvasRt.rect.width : 1280f;
            float canvasH = (canvasRt != null && canvasRt.rect.height > 10f) ? canvasRt.rect.height : 720f;

            Rect sa = Screen.safeArea;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            Rect wxSa;
            if (TryGetWeChatSafeArea(out wxSa)) sa = wxSa;
#endif
            float leftInset = Mathf.Max(0f, sa.xMin / sw * canvasW);
            float rightInset = Mathf.Max(0f, (sw - sa.xMax) / sw * canvasW);
            float topInset = Mathf.Max(0f, (sh - sa.yMax) / sh * canvasH);
            float bottomInset = Mathf.Max(0f, sa.yMin / sh * canvasH);

            float capsuleRightClearance = QueryWeChatCapsuleRightClearance(canvasW);
            float topRightOffset = Mathf.Max(rightInset + 18f, capsuleRightClearance);

            if (menuButtonRect != null)
                menuButtonRect.anchoredPosition = new Vector2(24f + leftInset, -(14f + topInset));
            if (topCornerStripRect != null)
                topCornerStripRect.anchoredPosition = new Vector2(menuButtonRect != null ? (78f + leftInset) : (24f + leftInset), -(18f + topInset));
            if (stationLabelRect != null)
                stationLabelRect.gameObject.SetActive(false); // Keep top-right 100% clear for WeChat capsule

            // Row 2 objective guide — left-aligned under Row 1 (zero overlap with gold strip / WeChat capsule / north board).
            if (topBannerRect != null)
            {
                if (topBannerRect.anchorMin.x > 0.1f || topBannerRect.pivot.x > 0.1f)
                    RestyleObjectiveGuideBanner();
                topBannerRect.anchoredPosition = new Vector2(24f + leftInset, -(topInset + 69f));
                if (topBannerRect.sizeDelta.x > 380f)
                    topBannerRect.sizeDelta = new Vector2(380f, 34f);
            }

            if (virtualJoystickRect != null)
                if (virtualJoystick == null || !virtualJoystick.IsFloating)
                    virtualJoystickRect.anchoredPosition = new Vector2(210f + leftInset, 175f + bottomInset);
            if (!_rightThumbLayoutApplied)
                LayoutRightThumbActionColumn();

            // v26 right-thumb column: container at (-(48+rightInset), 180+bottomInset).
            if (bottomActionBarRect != null)
                bottomActionBarRect.anchoredPosition = new Vector2(-(48f + rightInset), 180f + bottomInset);
            // Relic actions sit at C-slot height (bottomInset + 392).
            if (relicActionBarRect != null)
                relicActionBarRect.anchoredPosition = new Vector2(-(48f + rightInset), 392f + bottomInset);
            if (_dropButtonRect != null)
            {
                // D slot: left of A by 32px (208 + 32 = 240), same baseline as A.
                _dropButtonRect.anchoredPosition = new Vector2(-(48f + 240f + rightInset), 180f + bottomInset);
                _dropButtonRect.sizeDelta = new Vector2(160f, 88f);
            }

            // Toast sits above the thumb column / gesture bar.
            if (toastText != null)
            {
                RectTransform toastRt = toastText.GetComponent<RectTransform>();
                if (toastRt != null)
                {
                    toastRt.anchorMin = new Vector2(0.5f, 0f);
                    toastRt.anchorMax = new Vector2(0.5f, 0f);
                    toastRt.pivot = new Vector2(0.5f, 0f);
                    toastRt.anchoredPosition = new Vector2(0f, 150f + bottomInset);
                }
            }

            // Expand menu hit area without enlarging the visual glyph.
            if (menuButtonRect != null)
            {
                menuButtonRect.sizeDelta = new Vector2(Mathf.Max(menuButtonRect.sizeDelta.x, 88f), Mathf.Max(menuButtonRect.sizeDelta.y, 88f));
            }

            // Soften the persistent top status strip (~30% more transparent).
            WeakenCornerStrip();

            // Keep interactive HUD out of WeChat capsule zone (x >= canvasW - capsuleClear - 16, y <= 88).
            float capsuleClearRight = topRightOffset;
            if (topCornerStripRect != null)
            {
                float maxStripW = Mathf.Max(120f, canvasW - capsuleClearRight - 16f - topCornerStripRect.anchoredPosition.x - 8f);
                if (topCornerStripRect.sizeDelta.x > maxStripW && topCornerStripRect.GetComponent<ContentSizeFitter>() == null)
                    topCornerStripRect.sizeDelta = new Vector2(maxStripW, topCornerStripRect.sizeDelta.y);
            }
        }

        /// <summary>
        /// Reads WeChat window safeArea (logical px, origin top-left) and converts to a Unity Screen.safeArea-style
        /// rect (pixels, origin bottom-left). Returns false if unavailable.
        /// </summary>
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
        private static bool _wxReflectionInit;
        private static Type _wxType;
        private static MethodInfo _wxGetWindowInfo;
        private static MethodInfo _wxGetSystemInfoSync;
        private static MethodInfo _wxGetMenuButtonRect;

        private static void EnsureWxReflection()
        {
            if (_wxReflectionInit) return;
            _wxReflectionInit = true;
            _wxType = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX, Assembly-CSharp");
            if (_wxType == null) return;
            _wxGetWindowInfo = _wxType.GetMethod("GetWindowInfo", BindingFlags.Public | BindingFlags.Static);
            _wxGetSystemInfoSync = _wxType.GetMethod("GetSystemInfoSync", BindingFlags.Public | BindingFlags.Static);
            _wxGetMenuButtonRect = _wxType.GetMethod("GetMenuButtonBoundingClientRect", BindingFlags.Public | BindingFlags.Static);
        }
#endif

        private static bool TryGetWeChatSafeArea(out Rect result)
        {
            result = Screen.safeArea;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            try
            {
                EnsureWxReflection();
                if (_wxType == null) return false;
                object info = null;
                if (_wxGetWindowInfo != null)
                {
                    try { info = _wxGetWindowInfo.Invoke(null, null); } catch { info = null; }
                }
                if (info == null && _wxGetSystemInfoSync != null)
                {
                    info = _wxGetSystemInfoSync.Invoke(null, null);
                }
                if (info == null) return false;

                object safe = ReadMember(info, "safeArea");
                if (safe == null) return false;
                double left = ReadNumericMember(safe, "left");
                double top = ReadNumericMember(safe, "top");
                double right = ReadNumericMember(safe, "right");
                double bottom = ReadNumericMember(safe, "bottom");
                double winW = ReadNumericMember(info, "windowWidth");
                double winH = ReadNumericMember(info, "windowHeight");
                if (winW < 10 || winH < 10 || right <= left || bottom <= top) return false;

                float sx = (float)(Screen.width / winW);
                float sy = (float)(Screen.height / winH);
                float x = (float)left * sx;
                float w = (float)(right - left) * sx;
                float hgt = (float)(bottom - top) * sy;
                float y = Screen.height - (float)bottom * sy;
                result = new Rect(x, y, w, hgt);
                return true;
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
        private static object ReadMember(object obj, string name)
        {
            Type t = obj.GetType();
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) return f.GetValue(obj);
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null) return p.GetValue(obj, null);
            return null;
        }
#endif

        private static float QueryWeChatCapsuleRightClearance(float canvasW)
        {
            float fallback = 188f;
#if WEIXINMINIGAME && !UNITY_EDITOR
            try
            {
                EnsureWxReflection();
                if (_wxGetMenuButtonRect != null && _wxGetSystemInfoSync != null)
                {
                    object menuRect = _wxGetMenuButtonRect.Invoke(null, null);
                    object sysInfo = _wxGetSystemInfoSync.Invoke(null, null);
                    if (menuRect != null && sysInfo != null)
                    {
                        double left = ReadNumericMember(menuRect, "left");
                        double winW = ReadNumericMember(sysInfo, "windowWidth");
                        if (winW > 100.0 && left > 0.0 && left < winW)
                        {
                            float occupiedRight = (float)((winW - left) / winW) * canvasW;
                            return Mathf.Max(fallback, occupiedRight + 20f);
                        }
                    }
                }
            }
            catch
            {
                // Fall back to safe static clearance.
            }
#endif
            return fallback;
        }

#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
        private static double ReadNumericMember(object obj, string name)
        {
            Type t = obj.GetType();
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) return Convert.ToDouble(f.GetValue(obj));
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null) return Convert.ToDouble(p.GetValue(obj, null));
            return 0.0;
        }
#endif

        public void SetContextualTarget(WorkshopInteractable aimed, WorkshopInteractable nearby, ForgeEngine engine)
        {
            _aimedInteractable = aimed;
            _proximityInteractable = nearby;
            _activeContextTarget = aimed != null ? aimed : nearby;

            bool hasAim = aimed != null && (_controller == null || !_controller.HasBlockingModalOpen());
            _crosshairHoverActive = hasAim;
            if (crosshairRect != null)
            {
                crosshairRect.sizeDelta = hasAim ? new Vector2(28f, 28f) : new Vector2(13f, 13f);
                crosshairRect.localScale = Vector3.one;
            }
            if (crosshairImage != null)
            {
                if (hasAim && crosshairRingSprite != null)
                    crosshairImage.sprite = crosshairRingSprite;
                else if (crosshairDotSprite != null)
                    crosshairImage.sprite = crosshairDotSprite;

                crosshairImage.color = hasAim
                    ? new Color(1.0f, 0.82f, 0.40f, 0.96f) // Crisp bright forge-gold (#FFD166)
                    : new Color(1.0f, 0.96f, 0.80f, 0.65f); // Soft pale-yellow idle dot
            }
            if (aimPromptRoot != null && aimPromptText != null)
            {
                string hoverTag = hasAim ? BuildHoverPromptLabel(aimed, engine) : string.Empty;
                bool showPrompt = hasAim && !string.IsNullOrEmpty(hoverTag);
                aimPromptRoot.SetActive(showPrompt);
                if (showPrompt)
                {
                    aimPromptText.text = hoverTag;
                }
            }

            if (engine != null)
            {
                RefreshContextualButtons(engine);
                RefreshRelicInspectCard(engine);
            }

            if (_swordInfoOverlay == null) _swordInfoOverlay = SwordInfoOverlay.EnsureOn(this);
            _swordInfoOverlay?.Refresh(_controller, aimed);
        }

        private void RefreshRelicInspectCard(ForgeEngine engine)
        {
            if (relicInspectCard == null) return;
            bool blocking = _controller != null && _controller.HasBlockingModalOpen();
            WorkshopInteractable target = _activeContextTarget;
            bool needStarter = engine != null && engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0;
            // Upgraded RelicPanelOverlay starter pick replaces the legacy inspect card while open.
            bool relicPanelOpen = _relicPanelOverlay != null && _relicPanelOverlay.IsOpen;
            bool show = !blocking && !relicPanelOpen && needStarter && target != null && target.kind == InteractableKind.StarterRelic;
            RelicDef def = null;
            if (show)
            {
                StarterRelicTableStation table = _controller != null && _controller.starterRelicTable != null
                    ? _controller.starterRelicTable
                    : _cachedStarterTable;
                if (table == null && !_starterTableLookupDone)
                {
                    _cachedStarterTable = UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>(true);
                    _starterTableLookupDone = true;
                    table = _cachedStarterTable;
                }
                string id = table != null ? table.GetRelicIdForSlot(target.slotIndex) : null;
                def = !string.IsNullOrEmpty(id) ? ForgeData.GetRelic(id) : null;
                if (def == null) show = false;
            }
            if (relicInspectCard.activeSelf != show) relicInspectCard.SetActive(show);
            // Hide the top guide banner while the bottom 2D relic inspect card is open.
            if (starterHintBanner != null && needStarter)
            {
                bool wantBanner = !show && !relicPanelOpen && !IsMainMenuOrCodexOpen;
                if (starterHintBanner.activeSelf != wantBanner) starterHintBanner.SetActive(wantBanner);
            }
            if (!show) return;

            if (aimPromptRoot != null && aimPromptRoot.activeSelf) aimPromptRoot.SetActive(false);
            if (relicInspectNameText != null) relicInspectNameText.text = def.Name;
            if (relicInspectDescText != null) relicInspectDescText.text = def.ShortDesc;
            if (relicInspectTakeLabel != null) relicInspectTakeLabel.text = "拿取遗物";
            // The inspect card owns the starter-relic action; keep the generic bottom-right bar hidden.
            if (bottomActionBarRect != null && bottomActionBarRect.gameObject.activeSelf)
            {
                bottomActionBarRect.gameObject.SetActive(false);
            }
        }

        private void OnRelicInspectTake()
        {
            if (_controller == null || _activeContextTarget == null) return;
            if (_activeContextTarget.kind != InteractableKind.StarterRelic) return;
            _controller.InteractWith(_activeContextTarget);
        }

        public void ToggleGhostPanel()
        {
            if (_controller == null || !_controller.Engine.State.GhostMerchant.Active)
            {
                ShowToast("幽灵商人每3天到访一次（第3/6/9…天）");
                return;
            }

            EnsureRuntimeUi();
            if (_relicPanelOverlay == null) _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
            _relicPanelOverlay.OnClosed = OnRelicPanelClosed;
            _relicPanelOverlay.Bind(_controller);

            if (_relicPanelOverlay.IsGhostShopView)
            {
                _relicPanelOverlay.CloseSilent();
                _ghostModalOpen = false;
            }
            else
            {
                _ghostModalOpen = false; // v25: use RelicPanelOverlay GhostShop, not the 3-button scene modal
                if (ghostMerchantPanel != null) ghostMerchantPanel.SetActive(false);
                _relicPanelOverlay.ShowGhostShop();
            }
            _controller.RefreshAll();
        }

        public void ShowToast(string message)
        {
            if (toastText == null) return;
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            _toastTimer = 2.6f;
        }

        private string BuildHoverPromptLabel(WorkshopInteractable aimed, ForgeEngine engine)
        {
            if (aimed == null) return string.Empty;
            SwordCarryLocation loc = _controller != null ? _controller.SwordLocation : SwordCarryLocation.OnSwordRack;
            var sw = engine != null ? engine.GetSelectedSword() : null;
            bool needStarter = engine != null && engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0;

            switch (aimed.kind)
            {
                case InteractableKind.StarterRelic:
                    if (!needStarter) return string.Empty;
                    return BuildStarterRelicHover(aimed);
                case InteractableKind.SwordRack:
                    if (needStarter) return "剑架 · 先挑初始遗物";
                    return loc == SwordCarryLocation.InPlayerHand ? "剑架 · 放回剑" : "剑架 · 拿起剑";
                case InteractableKind.Anvil:
                    if (needStarter) return "铁砧 · 先挑初始遗物";
                    if (loc == SwordCarryLocation.InPlayerHand) return "铁砧 · 放上剑";
                    if (loc == SwordCarryLocation.OnAnvil) return "铁砧 · 挥锤锻造";
                    return "铁砧 · 先拿起剑";
                case InteractableKind.Furnace:
                    if (sw != null && sw.Preheated) return "熔炉 · 已完成预热";
                    return "熔炉 · 熔炉加热";
                case InteractableKind.VendingInsert:
                    return loc == SwordCarryLocation.InPlayerHand ? "遗物售卖机 · 投入剑" : "遗物售卖机 · 拿剑投入换币";
                case InteractableKind.VendingSlot:
                    return BuildVendingSlotHover(aimed, engine);
                case InteractableKind.GhostMerchant:
                    return "幽灵商人 · 面向周围悬浮商品直接选购";
                case InteractableKind.GhostOffer:
                    return BuildGhostOfferHover(aimed, engine);
                case InteractableKind.DragonAltar:
                    if (loc == SwordCarryLocation.InPlayerHand) return "贡台 · 放上剑";
                    if (loc == SwordCarryLocation.OnDragonAltar) return "贡台 · 敲钟纳贡";
                    return "贡台 · 拿剑来纳贡";
                case InteractableKind.TributeBell:
                    return "纳贡金钟 · 敲钟";
                case InteractableKind.FloorSword:
                    return string.IsNullOrEmpty(aimed.displayName)
                        ? ForgeUiText.PickUpFloorSword
                        : $"{aimed.displayName} · {ForgeUiText.PickUpFloorSword}";
                default:
                    if (aimed.kind == EquippedRelicSlotKind)
                        return BuildEquippedRelicHover(aimed, engine);
                    return !string.IsNullOrEmpty(aimed.displayName) && !string.IsNullOrEmpty(aimed.actionHint)
                        ? $"{aimed.displayName} · {aimed.actionHint}"
                        : aimed.actionHint ?? string.Empty;
            }
        }

        private string BuildVendingSlotHover(WorkshopInteractable aimed, ForgeEngine engine)
        {
            if (engine?.State?.ShopRelics == null || aimed == null)
                return "遗物售卖机 · 查看/购买遗物";
            int idx = aimed.slotIndex;
            if (idx < 0 || idx >= engine.State.ShopRelics.Count)
                return "遗物售卖机 · 查看/购买遗物";
            ShopRelicSlot slot = engine.State.ShopRelics[idx];
            RelicDef def = ForgeData.GetRelic(slot.RelicId);
            if (def == null) return "遗物售卖机 · 查看/购买遗物";
            string rarity = def.Rarity == RelicRarity.Legendary ? "传说"
                : def.Rarity == RelicRarity.Rare ? "稀有" : "普通";
            string effect = string.IsNullOrEmpty(def.ShortDesc) ? def.Description : def.ShortDesc;
            return ForgeUiText.FormatVendingHover(
                def.Name, rarity, effect, def.CostSwords, engine.State.VendingSwordCoins, slot.Bought);
        }

        private string BuildEquippedRelicHover(WorkshopInteractable aimed, ForgeEngine engine)
        {
            if (_controller == null || aimed == null) return ForgeUiText.ViewRelicDrawer;
            string id = ResolveEquippedRelicId(aimed);
            RelicDef def = !string.IsNullOrEmpty(id) ? ForgeData.GetRelic(id) : null;
            if (def == null) return ForgeUiText.ViewRelicDrawer;
            int max = engine != null
                ? ForgeData.GetMaxRelicSlots(engine.State.ExtraRelicSlots)
                : ForgeData.MaxRelicSlots;
            string rarity = def.Rarity == RelicRarity.Legendary ? "传说"
                : def.Rarity == RelicRarity.Rare ? "稀有" : "普通";
            string effect = string.IsNullOrEmpty(def.ShortDesc) ? def.Description : def.ShortDesc;
            return ForgeUiText.FormatEquippedHover(def.Name, rarity, effect, aimed.slotIndex, max);
        }

        private string BuildStarterRelicHover(WorkshopInteractable aimed)
        {
            StarterRelicTableStation table = _controller != null && _controller.starterRelicTable != null
                ? _controller.starterRelicTable
                : _cachedStarterTable;
            string id = table != null ? table.GetRelicIdForSlot(aimed.slotIndex) : null;
            RelicDef def = !string.IsNullOrEmpty(id) ? ForgeData.GetRelic(id) : null;
            if (def == null) return "初始遗物 · 拿取遗物";
            string rarity = def.Rarity == RelicRarity.Legendary ? "传说"
                : def.Rarity == RelicRarity.Rare ? "稀有" : "普通";
            return $"{def.Name}（{rarity}）· {def.ShortDesc}";
        }

        private string BuildGhostOfferHover(WorkshopInteractable aimed, ForgeEngine engine)
        {
            if (engine?.State?.GhostMerchant == null || aimed == null) return "幽灵商品";
            var gm = engine.State.GhostMerchant;
            string id = aimed.relicId;
            if (string.IsNullOrEmpty(id) && gm.Offers != null && aimed.slotIndex >= 0 && aimed.slotIndex < gm.Offers.Count)
                id = gm.Offers[aimed.slotIndex];
            GhostItemDef def = !string.IsNullOrEmpty(id) ? ForgeData.GetGhostItem(id) : null;
            if (def == null) return "幽灵商品";
            long price = ForgeData.GetGhostItemPrice(def, engine.State.Day);
            if (engine.State.Relics != null && engine.State.Relics.Contains("underworld_regular_pass"))
                price = (long)Math.Round(price * 0.65);
            int stock = (gm.Stock != null && gm.Stock.TryGetValue(id, out int s)) ? s : 0;
            return $"{def.Name} · {ForgeData.FormatGold(price)} G（余 {stock}）\n{def.Description}";
        }

        private string ResolveEquippedRelicId(WorkshopInteractable aimed)
        {
            if (aimed == null) return null;
            if (!string.IsNullOrEmpty(aimed.relicId)) return aimed.relicId;
            return _controller != null ? _controller.GetEquippedRelicIdAtSlot(aimed.slotIndex) : null;
        }

        private void Update()
        {
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
            {
                ApplySafeArea();
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleAndroidBackButton();
            }

            float udt = Time.unscaledDeltaTime;
            if (_toastTimer > 0f)
            {
                _toastTimer -= udt;
                if (_toastTimer <= 0f && toastText != null)
                {
                    toastText.gameObject.SetActive(false);
                }
            }

            // v26: idle fallback banner + approach-hint lifetime.
            TickOnboardingIdle(udt);
            TickApproachHint();

            // Detect activity so the 30s idle banner resets.
            if (Input.anyKey || Input.touchCount > 0 || Input.GetMouseButton(0) || Input.GetAxisRaw("Horizontal") != 0f || Input.GetAxisRaw("Vertical") != 0f)
            {
                NotifyPlayerActivity();
            }

            if (_fadeTimer > 0f && fadeOverlayImage != null)
            {
                _fadeTimer -= udt;
                if (_fadeTimer <= 0f)
                {
                    fadeOverlayImage.color = new Color(0f, 0f, 0f, 0f);
                    fadeOverlayImage.gameObject.SetActive(false);
                }
                else
                {
                    float t = Mathf.Clamp01(_fadeTimer / Mathf.Max(0.01f, _fadeDuration));
                    fadeOverlayImage.color = new Color(0f, 0f, 0f, t * 0.92f);
                }
            }
        }

        public void Refresh(ForgeEngine engine, WorkshopStation station)
        {
            _currentStation = station;
            var st = engine.State;
            bool needStarter = st.StarterRelicChoices != null && st.StarterRelicChoices.Count > 0;

            if (cornerInfoText != null)
            {
                int relicSlots = ForgeData.GetMaxRelicSlots(st.ExtraRelicSlots);
                cornerInfoText.text =
                    $"第{st.Day}天 | {ForgeUiText.FormatGoldCompact(st.Gold)} G · 遗物 {st.Relics.Count}/{relicSlots} · 怒气 {st.DragonRage}/{ForgeData.MaxDragonRage}";
                cornerInfoText.resizeTextForBestFit = true;
                cornerInfoText.resizeTextMinSize = 11;
                cornerInfoText.resizeTextMaxSize = 18;
            }

            if (stationLabelRect != null)
            {
                stationLabelRect.gameObject.SetActive(false);
            }

            RefreshContextualButtons(engine);
            RefreshRelicInspectCard(engine);
            RefreshModals(engine);
            _relicPanelOverlay?.RefreshFromEngine();

            if (_swordInfoOverlay == null) _swordInfoOverlay = SwordInfoOverlay.EnsureOn(this);
            _swordInfoOverlay?.Refresh(_controller, _aimedInteractable);

            if (starterHintBanner != null)
            {
                bool inspectOpen = relicInspectCard != null && relicInspectCard.activeSelf;
                bool relicPanelOpen = _relicPanelOverlay != null && _relicPanelOverlay.IsOpen;
                bool blockingModal = _controller != null && _controller.HasBlockingModalOpen();
                // v26 immersive guidance: hide the persistent top-left banner by default.
                // Only as a 30s-idle fallback on Day 1 (never after onboarding is done / Day 2+).
                bool day1Guidance = GetDay1OnboardingStep(engine) > 0;
                bool showBanner = false;
                if (day1Guidance && !inspectOpen && !relicPanelOpen && !blockingModal && !IsMainMenuOrCodexOpen)
                {
                    if (Time.unscaledTime < _fallbackBannerUntil)
                    {
                        showBanner = true;
                        if (starterHintBannerText != null)
                            starterHintBannerText.text = GetObjectiveGuidanceText(engine, needStarter);
                        if (starterHintBannerText != null && string.IsNullOrWhiteSpace(starterHintBannerText.text))
                            showBanner = false;
                    }
                }
                if (starterHintBanner != null)
                    starterHintBanner.SetActive(showBanner);
            }

            // v24 polish: enforce title/codex HUD hiding after all per-frame banner/bar visibility decisions.
            ApplyTitleScreenHudVisibility();
        }

        /// <summary>
        /// Returns 1..5 during Day 1 first-sword onboarding, or 0 once Day 1 tribute is complete (Day >= 2).
        /// </summary>
        public int GetDay1OnboardingStep(ForgeEngine engine)
        {
            if (engine == null || engine.State == null) return 0;
            if (IsOnboardingDone()) return 0;
            var st = engine.State;
            if (st.Day > 1 || st.GameOver || st.Phase != GamePhase.Workshop) return 0;

            bool needStarter = st.StarterRelicChoices != null && st.StarterRelicChoices.Count > 0;
            if (needStarter) return 1;

            SwordCarryLocation loc = _controller != null ? _controller.SwordLocation : SwordCarryLocation.OnSwordRack;
            var sw = engine.GetSelectedSword();
            if (loc == SwordCarryLocation.OnSwordRack) return 2;
            if (loc == SwordCarryLocation.InPlayerHand && (sw == null || sw.Strikes == 0)) return 3;
            if (loc == SwordCarryLocation.OnAnvil) return 4;
            return 5;
        }

        public static bool IsOnboardingDone()
        {
            return PlayerPrefs.GetInt(OnboardingDonePrefsKey, 0) == 1;
        }

        public static void MarkOnboardingDone()
        {
            PlayerPrefs.SetInt(OnboardingDonePrefsKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>v26: short toast when a greyed-out contextual button is tapped (touch already swallowed).</summary>
        public void NotifyDisabledButtonTapped(Button btn)
        {
            if (btn == null) return;
            string reason = null;
            Text label = btn.GetComponentInChildren<Text>();
            if (label != null && !string.IsNullOrEmpty(label.text))
            {
                reason = label.text.Length <= 12 ? label.text : label.text.Substring(0, 12);
            }
            if (string.IsNullOrEmpty(reason)) reason = "现在还不能用";
            ShowToast(reason);
        }

        private void WeakenCornerStrip()
        {
            if (topCornerStripRect == null) return;
            if (_cornerStripBg == null)
                _cornerStripBg = topCornerStripRect.GetComponent<Image>();
            if (_cornerStripBg != null)
            {
                Color c = _cornerStripBg.color;
                c.a = Mathf.Min(c.a, 0.50f);
                _cornerStripBg.color = c;
            }
        }

        private string GetObjectiveGuidanceText(ForgeEngine engine, bool needStarter)
        {
            // v26: step 0 (or onboarding done) must return empty — no leftover Day-2+ banner text.
            int step = GetDay1OnboardingStep(engine);
            if (step <= 0) return string.Empty;

            switch (step)
            {
                case 1: return "选一件遗物";
                case 2: return "拿起剑";
                case 3: return "放到铁砧上";
                case 4: return "点按挥锤 · 长按连打";
                case 5: return "放上贡台";
                default: return string.Empty;
            }
        }

        /// <summary>Short diegetic approach hint shown beside the objective (once per step).</summary>
        public string GetApproachHintText(int step)
        {
            switch (step)
            {
                case 1: return "选一件遗物";
                case 2: return "拿起剑";
                case 3: return "放到铁砧上";
                case 4: return "点按挥锤 · 长按连打";
                case 5: return "放上贡台";
                default: return string.Empty;
            }
        }

        public void UpdateEdgeDirectionArrows(bool onboardingActive, float signedHorizontalAngleDeg)
        {
            // v26: permanently hide the fixed LeftTurnArrow / RightTurnArrow.
            if (leftTurnArrow != null && leftTurnArrow.activeSelf) leftTurnArrow.SetActive(false);
            if (rightTurnArrow != null && rightTurnArrow.activeSelf) rightTurnArrow.SetActive(false);

            bool blocking = _controller != null && _controller.HasBlockingModalOpen();
            bool inspectOpen = relicInspectCard != null && relicInspectCard.activeSelf;
            bool offscreen = onboardingActive && !blocking && !inspectOpen && Mathf.Abs(signedHorizontalAngleDeg) > 36f;
            if (offscreen) _offscreenSeconds += Time.unscaledDeltaTime;
            else _offscreenSeconds = 0f;

            bool showEdge = offscreen && _offscreenSeconds >= 1.0f;
            EnsureEdgeDiamond();
            if (_edgeDiamondRoot != null)
            {
                _edgeDiamondRoot.SetActive(showEdge);
                if (showEdge && _edgeDiamondRect != null)
                {
                    // Place on the side the target is on; avoid the right thumb column band (y 160–500).
                    float side = signedHorizontalAngleDeg < 0f ? -1f : 1f;
                    float x = side < 0f ? 48f : -48f;
                    float y = 120f; // above thumb column / below capsule
                    _edgeDiamondRect.anchorMin = side < 0f ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
                    _edgeDiamondRect.anchorMax = _edgeDiamondRect.anchorMin;
                    _edgeDiamondRect.pivot = new Vector2(side < 0f ? 0f : 1f, 0.5f);
                    _edgeDiamondRect.anchoredPosition = new Vector2(x, y);
                    if (_edgeDiamondLabel != null)
                        _edgeDiamondLabel.text = side < 0f ? "◆ ◀" : "▶ ◆";
                }
            }
        }

        private void EnsureEdgeDiamond()
        {
            if (_edgeDiamondRoot != null) return;
            _edgeDiamondRoot = new GameObject("OnboardingEdgeDiamond", typeof(RectTransform));
            _edgeDiamondRoot.transform.SetParent(transform, false);
            _edgeDiamondRect = _edgeDiamondRoot.GetComponent<RectTransform>();
            _edgeDiamondRect.sizeDelta = new Vector2(72f, 48f);
            Image bg = _edgeDiamondRoot.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.09f, 0.05f, 0.55f);
            bg.raycastTarget = false;
            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(_edgeDiamondRoot.transform, false);
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            _edgeDiamondLabel = labelGo.AddComponent<Text>();
            _edgeDiamondLabel.font = ForgeFontProvider.GetFont();
            _edgeDiamondLabel.fontSize = 22;
            _edgeDiamondLabel.alignment = TextAnchor.MiddleCenter;
            _edgeDiamondLabel.color = new Color(1f, 0.82f, 0.40f, 0.85f);
            _edgeDiamondLabel.raycastTarget = false;
            _edgeDiamondRoot.SetActive(false);
        }

        /// <summary>Track player activity so the 30s idle fallback banner can appear.</summary>
        public void NotifyPlayerActivity()
        {
            _idleSeconds = 0f;
            _fallbackBannerUntil = 0f;
        }

        public void TickOnboardingIdle(float dt)
        {
            if (GetDay1OnboardingStep(_controller != null ? _controller.Engine : null) <= 0)
            {
                _idleSeconds = 0f;
                return;
            }
            _idleSeconds += dt;
            if (_idleSeconds >= 30f && Time.unscaledTime >= _fallbackBannerUntil)
            {
                _fallbackBannerUntil = Time.unscaledTime + 3f;
                _idleSeconds = 0f;
            }
        }

        /// <summary>Show a one-shot approach hint for the current onboarding step (world-projected by controller).</summary>
        public void ShowApproachHint(int step, Vector2 canvasPos)
        {
            if (step <= 0 || step == _lastApproachHintStep) return;
            if (Time.unscaledTime < _approachHintUntil && _lastApproachHintStep == step) return;
            string textHint = GetApproachHintText(step);
            if (string.IsNullOrEmpty(textHint)) return;
            _lastApproachHintStep = step;
            _approachHintUntil = Time.unscaledTime + 2.5f;
            EnsureApproachHint();
            if (_approachHintRoot == null) return;
            _approachHintRoot.SetActive(true);
            if (_approachHintText != null) _approachHintText.text = textHint;
            RectTransform rt = _approachHintRoot.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = canvasPos;
            }
        }

        public void TickApproachHint()
        {
            if (_approachHintRoot != null && _approachHintRoot.activeSelf && Time.unscaledTime >= _approachHintUntil)
                _approachHintRoot.SetActive(false);
        }

        private void EnsureApproachHint()
        {
            if (_approachHintRoot != null) return;
            _approachHintRoot = new GameObject("OnboardingApproachHint", typeof(RectTransform));
            _approachHintRoot.transform.SetParent(transform, false);
            RectTransform rt = _approachHintRoot.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(280f, 40f);
            Image bg = _approachHintRoot.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.06f, 0.04f, 0.72f);
            bg.raycastTarget = false;
            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(_approachHintRoot.transform, false);
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(8f, 4f);
            lrt.offsetMax = new Vector2(-8f, -4f);
            _approachHintText = labelGo.AddComponent<Text>();
            _approachHintText.font = ForgeFontProvider.GetFont();
            _approachHintText.fontSize = 24;
            _approachHintText.alignment = TextAnchor.MiddleCenter;
            _approachHintText.color = new Color(1f, 0.90f, 0.70f, 0.95f);
            _approachHintText.raycastTarget = false;
            _approachHintRoot.SetActive(false);
        }

        /// <summary>Move aim prompt above the right thumb column when contextual buttons are visible.</summary>
        public void RepositionAimPromptForThumbColumn(bool buttonsVisible)
        {
            if (aimPromptRoot == null) return;
            RectTransform rt = aimPromptRoot.GetComponent<RectTransform>();
            if (rt == null) return;
            if (buttonsVisible)
            {
                // Sit above the column (C top ~480 from bottom => center-ish right).
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-48f, 500f);
            }
            else
            {
                // Default under reticle (scene builder used center).
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -40f);
            }
        }

        private void RefreshContextualButtons(ForgeEngine engine)
        {
            var st = engine.State;
            var sw = engine.GetSelectedSword();
            bool needStarter = st.StarterRelicChoices != null && st.StarterRelicChoices.Count > 0;
            bool blocking = _controller != null && _controller.HasBlockingModalOpen();

            // Pure proximity/aim contextual UI: hide ALL bottom-right buttons when roaming away from stations
            bool hasTarget = !blocking && _activeContextTarget != null;
            if (bottomActionBarRect != null)
            {
                bottomActionBarRect.gameObject.SetActive(hasTarget);
            }

            // Default hide all individual buttons first
            SetBtnVisible(primaryActionButton, false);
            SetBtnVisible(secondaryActionButton, false);
            SetBtnVisible(tertiaryActionButton, false);
            SetBtnVisible(cycleSwordButton, false);

            if (hasTarget)
            {
                SwordCarryLocation loc = _controller != null ? _controller.SwordLocation : SwordCarryLocation.OnSwordRack;
                switch (_activeContextTarget.kind)
                {
                    case InteractableKind.StarterRelic:
                        if (needStarter)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "选择初始遗物", true);
                        }
                        else if (bottomActionBarRect != null)
                        {
                            bottomActionBarRect.gameObject.SetActive(false);
                        }
                        break;

                    case InteractableKind.Anvil:
                        if (needStarter)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "先挑初始遗物", false);
                        }
                        else if (loc == SwordCarryLocation.InPlayerHand)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "放上铁砧", sw != null);
                        }
                        else if (loc == SwordCarryLocation.OnAnvil)
                        {
                            string forgeLabel = engine.IsFrenzyActiveOn(sw) ? "入神·连续锻造！" : "挥锤锻造";
                            SetActionBtn(primaryActionButton, primaryActionLabel, forgeLabel, sw != null && !sw.OnAltar);
                            SetActionBtn(secondaryActionButton, secondaryActionLabel, "拿起剑", sw != null);
                            int clocks = engine.GetItemCount("regret_clock");
                            if (clocks > 0)
                            {
                                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"发条回溯 ({clocks})", true);
                            }
                        }
                        else
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "先拿起剑", false);
                        }
                        break;

                    case InteractableKind.Furnace:
                    {
                        bool hasSword = (loc == SwordCarryLocation.InPlayerHand || loc == SwordCarryLocation.OnAnvil) && sw != null && !sw.OnAltar;
                        bool canHeat = hasSword && !sw.Preheated && sw.Strikes == 0;
                        string label = !hasSword ? "请先拿起剑"
                            : (sw.Preheated ? "已完成预热" : (sw.Strikes > 0 ? "已锻打不可预热" : "熔炉加热"));
                        SetActionBtn(primaryActionButton, primaryActionLabel, label, canHeat);
                        break;
                    }

                    case InteractableKind.SwordRack:
                        if (needStarter)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "先挑初始遗物", false);
                        }
                        else if (loc == SwordCarryLocation.OnSwordRack)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "拿起剑", sw != null);
                            if (st.Swords.Count > 1 && sw != null)
                            {
                                SetActionBtn(secondaryActionButton, secondaryActionLabel, $"切换剑 (+{sw.Level})", true);
                            }
                        }
                        else if (loc == SwordCarryLocation.InPlayerHand)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "放回剑架", true);
                            if (st.Swords.Count > 1 && sw != null)
                            {
                                SetActionBtn(secondaryActionButton, secondaryActionLabel, $"切换剑 (+{sw.Level})", true);
                            }
                        }
                        else
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "剑在铁砧/贡台", false);
                        }
                        break;

                    case InteractableKind.VendingSlot:
                    case InteractableKind.VendingInsert:
                        RefreshVendingContextButtons(engine, st, loc, sw);
                        break;

                    case InteractableKind.GhostMerchant:
                        SetActionBtn(primaryActionButton, primaryActionLabel, "请瞄准悬浮商品", false);
                        break;

                    case InteractableKind.GhostOffer:
                    {
                        var gm = st.GhostMerchant;
                        string id = _activeContextTarget.relicId;
                        if (string.IsNullOrEmpty(id) && gm.Offers != null && _activeContextTarget.slotIndex >= 0 && _activeContextTarget.slotIndex < gm.Offers.Count)
                            id = gm.Offers[_activeContextTarget.slotIndex];
                        GhostItemDef def = !string.IsNullOrEmpty(id) ? ForgeData.GetGhostItem(id) : null;
                        if (def != null)
                        {
                            long price = ForgeData.GetGhostItemPrice(def, st.Day);
                            if (st.Relics != null && st.Relics.Contains("underworld_regular_pass"))
                                price = (long)Math.Round(price * 0.65);
                            int stock = (gm.Stock != null && gm.Stock.TryGetValue(id, out int rem)) ? rem : 0;
                            bool canBuy = gm.Active && stock > 0 && st.Gold >= price;
                            string label = stock > 0 ? $"购买 ({ForgeData.FormatGold(price)} G)" : "已售罄";
                            SetActionBtn(primaryActionButton, primaryActionLabel, label, canBuy);
                        }
                        break;
                    }

                    case InteractableKind.DragonAltar:
                    case InteractableKind.TributeBell:
                    {
                        if (loc == SwordCarryLocation.InPlayerHand)
                        {
                            // v26: while holding a sword, only show 放上贡台 — 敲钟 appears after the sword is placed.
                            SetActionBtn(primaryActionButton, primaryActionLabel, "放上贡台", sw != null);
                        }
                        else if (loc == SwordCarryLocation.OnDragonAltar)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "敲钟", !needStarter);
                            SetActionBtn(secondaryActionButton, secondaryActionLabel, "拿起剑", true);
                        }
                        else
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "敲钟", !needStarter);
                            SetActionBtn(secondaryActionButton, secondaryActionLabel, "请先手持剑", false);
                        }
                        if (st.DragonRage > 0 && !st.AdRageForgiveUsedInRun)
                        {
                            SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"消怒广告 ({st.DragonRage}/3)", true);
                        }
                        break;
                    }

                    case InteractableKind.FloorSword:
                        SetActionBtn(primaryActionButton, primaryActionLabel, ForgeUiText.PickUpFloorSword, true);
                        break;

                    default:
                        if (_activeContextTarget.kind == EquippedRelicSlotKind)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, ForgeUiText.ViewRelicDrawer, true);
                            SetActionBtn(secondaryActionButton, secondaryActionLabel, ForgeUiText.BrowseAllShelves, true);
                        }
                        break;
                }
            }

            // Relic active buttons only appear near Anvil / DragonAltar when owned
            bool nearAnvil = hasTarget && _activeContextTarget.kind == InteractableKind.Anvil;
            bool nearAltar = hasTarget && (_activeContextTarget.kind == InteractableKind.DragonAltar || _activeContextTarget.kind == InteractableKind.TributeBell);
            bool showCrystal = nearAnvil && st.Relics.Contains("crystal_ball");
            bool showAltarDiscard = (nearAnvil || nearAltar) && st.Relics.Contains("two_faced_altar");

            if (relicActionBarRect != null)
            {
                relicActionBarRect.gameObject.SetActive(showCrystal || showAltarDiscard);
            }
            if (crystalBallActionButton != null)
            {
                crystalBallActionButton.gameObject.SetActive(showCrystal);
                if (showCrystal)
                {
                    string revealHint = engine.HasValidCrystalBallRevealFor(sw)
                        ? $" · 下一锤：{ForgeEngine.FormatOutcomeName((StrikeOutcome)st.CrystalBallReveal)}"
                        : "";
                    bool canUse = st.CrystalBallCharges > 0 && sw != null && !sw.OnAltar;
                    SetActionBtn(crystalBallActionButton, crystalBallActionLabel,
                        $"水晶球揭示 ({st.CrystalBallCharges}){revealHint}", canUse);
                }
            }
            if (discardAltarActionButton != null)
            {
                discardAltarActionButton.gameObject.SetActive(showAltarDiscard);
                if (showAltarDiscard)
                {
                    string face = st.TwoFacedAltarBreak ? "破坏" : "大成功";
                    SetActionBtn(discardAltarActionButton, discardAltarActionLabel, $"丢弃双面祭坛→强制{face}", true);
                }
            }

            bool anyThumbBtn = hasTarget && (
                (primaryActionButton != null && primaryActionButton.gameObject.activeSelf) ||
                (secondaryActionButton != null && secondaryActionButton.gameObject.activeSelf) ||
                (tertiaryActionButton != null && tertiaryActionButton.gameObject.activeSelf) ||
                (_dropButton != null && _dropButton.gameObject.activeSelf));
            RepositionAimPromptForThumbColumn(anyThumbBtn);
        }

        private static void SetBtnVisible(Button btn, bool visible)
        {
            if (btn != null && btn.gameObject.activeSelf != visible)
            {
                btn.gameObject.SetActive(visible);
            }
        }

        private static void SetActionBtn(Button btn, Text label, string text, bool interactable)
        {
            if (btn != null)
            {
                if (!btn.gameObject.activeSelf) btn.gameObject.SetActive(true);
                btn.interactable = interactable;
            }
            if (label != null) label.text = text;
        }

        private void RefreshVendingContextButtons(ForgeEngine engine, RunState st, SwordCarryLocation loc, Sword sw)
        {
            WorkshopInteractable aimed = _activeContextTarget;
            bool holdingSword = loc == SwordCarryLocation.InPlayerHand && sw != null;
            bool freeVoucher = st.WornVoucherRerollsLeft > 0;
            int rerollCost = engine.GetRerollCost();

            ShopRelicSlot shopSlot = null;
            RelicDef shopDef = null;
            if (aimed != null && aimed.kind == InteractableKind.VendingSlot
                && st.ShopRelics != null && aimed.slotIndex >= 0 && aimed.slotIndex < st.ShopRelics.Count)
            {
                shopSlot = st.ShopRelics[aimed.slotIndex];
                if (shopSlot != null && !shopSlot.Bought)
                    shopDef = ForgeData.GetRelic(shopSlot.RelicId);
            }

            bool slotsFull = _controller != null && _controller.IsRelicSlotsFull();
            bool canAfford = shopDef != null && st.VendingSwordCoins >= shopDef.CostSwords;
            bool occupies = shopDef != null && shopDef.Id != "fate_carving_knife";

            if (shopDef != null && canAfford)
            {
                string buyLabel = slotsFull && occupies
                    ? ForgeUiText.FormatBuyReplace(shopDef.CostSwords)
                    : ForgeUiText.FormatRedeemNamed(shopDef.Name, shopDef.CostSwords);
                SetActionBtn(primaryActionButton, primaryActionLabel, buyLabel, true);
            }
            else if (shopDef != null && !canAfford && holdingSword)
            {
                SetActionBtn(primaryActionButton, primaryActionLabel, ForgeUiText.InsertHeldSwordCoin, true);
            }
            else if (shopDef != null && !canAfford)
            {
                SetActionBtn(primaryActionButton, primaryActionLabel, $"剑币不足 ({st.VendingSwordCoins}/{shopDef.CostSwords})", false);
            }
            else if (aimed != null && aimed.kind == InteractableKind.VendingInsert && holdingSword)
            {
                SetActionBtn(primaryActionButton, primaryActionLabel, ForgeUiText.InsertHeldSwordCoin, true);
            }
            else
            {
                SetActionBtn(primaryActionButton, primaryActionLabel, "请先手持剑换币", false);
            }

            if (holdingSword && aimed != null && aimed.kind == InteractableKind.VendingSlot)
            {
                SetActionBtn(secondaryActionButton, secondaryActionLabel, ForgeUiText.InsertHeldSwordCoin, true);
            }
            SetActionBtn(tertiaryActionButton, tertiaryActionLabel,
                ForgeUiText.FormatRefreshContext(rerollCost, freeVoucher),
                freeVoucher || st.Gold >= rerollCost);
        }

        private void OnPrimaryAction()
        {
            if (_controller == null || _activeContextTarget == null) return;

            SwordCarryLocation loc = _controller.SwordLocation;
            if (_primaryHoldWired && primaryActionButton != null)
            {
                HoldStrikeTrigger hold = primaryActionButton.GetComponent<HoldStrikeTrigger>();
                if (hold != null)
                {
                    bool consumed = hold.ConsumeHandledOnPointerDown();
                    if (consumed && _activeContextTarget.kind == InteractableKind.Anvil && loc == SwordCarryLocation.OnAnvil)
                        return;
                }
            }

            if (_activeContextTarget.kind == EquippedRelicSlotKind)
            {
                string focusId = ResolveEquippedRelicId(_activeContextTarget);
                EnsureRuntimeUi();
                if (_relicPanelOverlay == null) _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
                _relicPanelOverlay.Bind(_controller);
                _relicPanelOverlay.OpenEquippedDrawer(focusId);
                _controller.RefreshAll();
                return;
            }

            switch (_activeContextTarget.kind)
            {
                case InteractableKind.StarterRelic:
                    _controller.InteractWith(_activeContextTarget);
                    break;
                case InteractableKind.VendingSlot:
                    OnVendingPrimaryAction();
                    break;
                case InteractableKind.VendingInsert:
                    if (loc == SwordCarryLocation.InPlayerHand)
                        _controller.OnInsertSwordToVendingClicked();
                    else
                        ShowToast("请先手持剑，再投入换取剑币");
                    break;
                case InteractableKind.SwordRack:
                case InteractableKind.Furnace:
                case InteractableKind.GhostMerchant:
                case InteractableKind.GhostOffer:
                case InteractableKind.FloorSword:
                    _controller.InteractWith(_activeContextTarget);
                    break;
                case InteractableKind.Anvil:
                    if (loc == SwordCarryLocation.InPlayerHand) _controller.OnPlaceSwordOnAnvil();
                    else if (loc == SwordCarryLocation.OnAnvil) _controller.ExecuteSingleForgeStrike();
                    break;
                case InteractableKind.DragonAltar:
                case InteractableKind.TributeBell:
                    if (loc == SwordCarryLocation.InPlayerHand) _controller.OnPlaceSwordOnAltar();
                    else _controller.OnRingBellClicked();
                    break;
            }
        }

        private void OnVendingPrimaryAction()
        {
            if (_controller == null || _activeContextTarget == null) return;
            var st = _controller.Engine.State;
            int slotIndex = _activeContextTarget.slotIndex;
            SwordCarryLocation loc = _controller.SwordLocation;
            bool holdingSword = loc == SwordCarryLocation.InPlayerHand && _controller.Engine.GetSelectedSword() != null;

            if (st.ShopRelics == null || slotIndex < 0 || slotIndex >= st.ShopRelics.Count)
            {
                ShowToast("请瞄准售卖机展窗内的遗物");
                return;
            }

            ShopRelicSlot slot = st.ShopRelics[slotIndex];
            RelicDef def = slot != null && !slot.Bought ? ForgeData.GetRelic(slot.RelicId) : null;
            if (def == null)
            {
                ShowToast("该展窗遗物已售罄");
                return;
            }

            bool canAfford = st.VendingSwordCoins >= def.CostSwords;
            bool occupies = def.Id != "fate_carving_knife";
            bool slotsFull = _controller.IsRelicSlotsFull();

            if (canAfford)
            {
                if (occupies && slotsFull)
                {
                    OpenRelicReplaceModal(slotIndex);
                    return;
                }
                _controller.OnBuyRelicClicked(slotIndex);
                return;
            }

            if (holdingSword)
            {
                _controller.OnInsertSwordToVendingClicked();
                return;
            }

            ShowToast($"剑币不足（需 {def.CostSwords} 币，当前 {st.VendingSwordCoins} 币）· 请手持剑投入换币");
        }

        private void OpenVendingShowcase()
        {
            EnsureRuntimeUi();
            if (_relicPanelOverlay == null) _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
            _relicPanelOverlay.OnClosed = OnRelicPanelClosed;
            _relicPanelOverlay.Bind(_controller);
            _relicPanelOverlay.ShowVendingShowcase();
            if (_controller != null) _controller.RefreshAll();
        }

        private void OpenStarterRelicPanel()
        {
            EnsureRuntimeUi();
            if (_relicPanelOverlay == null) _relicPanelOverlay = RelicPanelOverlay.EnsureOn(this);
            _relicPanelOverlay.OnClosed = OnRelicPanelClosed;
            _relicPanelOverlay.Bind(_controller);
            _relicPanelOverlay.ShowStarterPick();
            if (relicInspectCard != null) relicInspectCard.SetActive(false);
            if (_controller != null) _controller.RefreshAll();
        }

        private void OnSecondaryAction()
        {
            if (_controller == null || _activeContextTarget == null) return;
            SwordCarryLocation loc = _controller.SwordLocation;

            if (_activeContextTarget.kind == EquippedRelicSlotKind)
            {
                OpenVendingShowcase();
                return;
            }

            switch (_activeContextTarget.kind)
            {
                case InteractableKind.Anvil:
                    if (loc == SwordCarryLocation.OnAnvil) _controller.OnPickUpSwordFromAnvil();
                    break;
                case InteractableKind.SwordRack:
                    _controller.CycleSword(1);
                    break;
                case InteractableKind.VendingSlot:
                case InteractableKind.VendingInsert:
                    if (loc == SwordCarryLocation.InPlayerHand)
                        _controller.OnInsertSwordToVendingClicked();
                    break;
                case InteractableKind.DragonAltar:
                case InteractableKind.TributeBell:
                    if (loc == SwordCarryLocation.InPlayerHand) _controller.OnRingBellClicked();
                    else if (loc == SwordCarryLocation.OnDragonAltar) _controller.OnPickUpSwordFromAltar();
                    break;
            }
        }

        private void OnTertiaryAction()
        {
            if (_controller == null || _activeContextTarget == null) return;
            switch (_activeContextTarget.kind)
            {
                case InteractableKind.Anvil:
                    _controller.OnUseRegretClockClicked();
                    break;
                case InteractableKind.VendingSlot:
                case InteractableKind.VendingInsert:
                    _controller.OnRerollRelicsClicked();
                    break;
                case InteractableKind.DragonAltar:
                case InteractableKind.TributeBell:
                    _controller.OnForgiveRageWithAdClicked();
                    break;
            }
        }

        private void HandleAndroidBackButton()
        {
            if (_codexOverlay != null && _codexOverlay.IsOpen)
            {
                _codexOverlay.Hide();
                return;
            }
            if (_relicPanelOverlay != null && _relicPanelOverlay.IsOpen)
            {
                _relicPanelOverlay.Close();
                return;
            }
            if (_ghostModalOpen)
            {
                _ghostModalOpen = false;
                if (_controller != null) _controller.RefreshAll();
                return;
            }
            if (_mainMenuOverlay != null && _mainMenuOverlay.IsOpen)
            {
                float now = Time.unscaledTime;
                if (now - _lastBackPressTime <= 2.0f)
                {
#if UNITY_ANDROID || UNITY_STANDALONE
                    Application.Quit();
#endif
                }
                else
                {
                    _lastBackPressTime = now;
                    ShowToast("再按一次返回键退出游戏");
                }
                return;
            }
            ToggleMenuPanel();
        }

        private void OnEndRunPrimary()
        {
            if (_controller == null) return;
            var st = _controller.Engine.State;
            if (st.Phase == GamePhase.Victory)
            {
                _controller.OnStartEndlessClicked();
            }
            else if (st.GameOver && !st.AdRageForgiveUsedInRun)
            {
                _controller.OnForgiveRageWithAdClicked();
            }
            else
            {
                _controller.OnRestartRunClicked();
            }
        }

        private void RefreshModals(ForgeEngine engine)
        {
            var st = engine.State;

            bool showRescue = st.PendingShatter != null;
            if (shatterRescuePanel != null)
            {
                shatterRescuePanel.SetActive(showRescue);
                if (showRescue) shatterRescuePanel.transform.SetAsLastSibling();
            }
            if (showRescue && shatterRescueText != null)
            {
                shatterRescueText.text = $"+{st.PendingShatter.Level} 剑即将碎裂！\n裂开的龙鳞：{engine.GetItemCount("dragon_scale")}  |  悔恨的发条：{engine.GetItemCount("regret_clock")}";
                if (rescueScaleButton != null) rescueScaleButton.interactable = engine.GetItemCount("dragon_scale") > 0;
                if (rescueClockButton != null) rescueClockButton.interactable = engine.GetItemCount("regret_clock") > 0;
            }

            bool showGhost = _ghostModalOpen && st.GhostMerchant.Active && !showRescue;
            if (ghostMerchantPanel != null)
            {
                ghostMerchantPanel.SetActive(showGhost);
                if (showGhost) ghostMerchantPanel.transform.SetAsLastSibling();
            }
            if (showGhost && ghostItemButtonTexts != null)
            {
                int displaySlots = engine.GetGhostMerchantDisplaySlots();
                var offers = st.GhostMerchant.Offers;
                int buttonCount = ghostItemButtons != null ? ghostItemButtons.Length : ghostItemButtonTexts.Length;
                for (int i = 0; i < buttonCount; i++)
                {
                    bool visible = i < displaySlots && i < offers.Count;
                    if (ghostItemButtons != null && i < ghostItemButtons.Length && ghostItemButtons[i] != null)
                    {
                        ghostItemButtons[i].gameObject.SetActive(visible);
                    }
                    if (!visible || i >= ghostItemButtonTexts.Length) continue;
                    string offerId = offers[i];
                    var item = ForgeData.GetGhostItem(offerId);
                    if (item == null)
                    {
                        if (ghostItemButtonTexts[i] != null) ghostItemButtonTexts[i].text = offerId + "（未知）";
                        continue;
                    }
                    long price = ForgeData.GetGhostItemPrice(item, st.Day);
                    if (st.Relics.Contains("underworld_regular_pass"))
                        price = (long)Math.Round(price * 0.65);
                    int stock = st.GhostMerchant.Stock.TryGetValue(item.Id, out int c) ? c : 0;
                    if (ghostItemButtonTexts[i] != null)
                    {
                        Text gTxt = ghostItemButtonTexts[i];
                        gTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                        gTxt.verticalOverflow = VerticalWrapMode.Truncate;
                        gTxt.resizeTextForBestFit = true;
                        gTxt.resizeTextMinSize = 11;
                        gTxt.resizeTextMaxSize = 15;
                        gTxt.text = $"{item.Name} ({ForgeData.FormatGold(price)} G · 余 {stock})\n{item.Description}";
                    }
                    if (ghostItemButtons != null && i < ghostItemButtons.Length && ghostItemButtons[i] != null)
                    {
                        ghostItemButtons[i].interactable = stock > 0 && st.Gold >= price;
                    }
                }
            }

            bool showBoss = st.Boss.Active;
            if (bossPanel != null)
            {
                bossPanel.SetActive(showBoss);
                if (showBoss) bossPanel.transform.SetAsLastSibling();
            }
            if (showBoss && bossStatusText != null)
            {
                var bossSw = engine.GetBossSword();
                int lv = bossSw != null ? bossSw.Level : 0;
                bossStatusText.text = $"终局屠龙战\n巨龙 HP：{st.Boss.Hp} / {st.Boss.MaxHp}   |   铁匠 HP：{st.Boss.PlayerHp} / {st.Boss.PlayerMaxHp}\n持剑：+{lv}   |   {ForgeUiText.FormatSecondsLeft(st.Boss.TimeLeft)}";
                if (bossUltButton != null) bossUltButton.interactable = lv >= 30 && st.Boss.UltCooldown <= 0f;
            }

            bool showEnd = st.Phase == GamePhase.Victory || st.GameOver;
            if (endRunPanel != null)
            {
                endRunPanel.SetActive(showEnd);
                if (showEnd) endRunPanel.transform.SetAsLastSibling();
            }
            if (showEnd)
            {
                if (st.Phase == GamePhase.Victory)
                {
                    if (endRunTitleText != null) endRunTitleText.text = "屠龙胜利！24天契约已终结！";
                    if (endRunPrimaryLabel != null) endRunPrimaryLabel.text = "开启无尽模式（第25天+）";
                }
                else
                {
                    if (endRunTitleText != null) endRunTitleText.text = $"工坊覆灭（第 {st.Day} 天 · 巨龙怒气 {st.DragonRage}/3）";
                    if (endRunPrimaryLabel != null)
                        endRunPrimaryLabel.text = !st.AdRageForgiveUsedInRun ? "看广告：平息巨龙怒火，复活本局（限 1 次）" : "重新开始";
                }
            }

            bool showMenu = _menuModalOpen && !showRescue && !showEnd && !IsMainMenuOrCodexOpen;
            if (menuPanel != null)
            {
                menuPanel.SetActive(showMenu);
                if (showMenu) menuPanel.transform.SetAsLastSibling();
            }
            if (showMenu)
            {
                RefreshMenuModalVisuals();
            }

            // Modal click-through protection: disable TouchLookPad & FloatingJoystickZone raycasts
            // whenever ANY blocking modal is open so WeChat taps on modal buttons are NEVER swallowed.
            bool relicPanelOpen = _relicPanelOverlay != null && _relicPanelOverlay.IsOpen;
            bool anyBlockingModal = showRescue || showGhost || showBoss || showEnd || showMenu
                || IsMainMenuOrCodexOpen || relicPanelOpen;
            SetTouchInterceptionBlocked(anyBlockingModal);
        }
    }
}
