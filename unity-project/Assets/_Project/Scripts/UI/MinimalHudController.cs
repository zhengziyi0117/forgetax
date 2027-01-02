using System.Collections.Generic;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Platform;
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
            || (_codexOverlay != null && _codexOverlay.IsOpen)
            || (_relicCodexOverlay != null && _relicCodexOverlay.IsOpen)
            || (_settingsOverlay != null && _settingsOverlay.IsOpen)
            || (_complianceOverlay != null && _complianceOverlay.IsOpen)
            || (_coopLobbyOverlay != null && _coopLobbyOverlay.IsOpen);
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
        private Rect _lastSafeArea;
        private StarterRelicTableStation _cachedStarterTable;
        private bool _starterTableLookupDone;
        private SwordInfoOverlay _swordInfoOverlay;
        private MainMenuOverlay _mainMenuOverlay;
        private SwordCodexOverlay _codexOverlay;
        private RelicCodexOverlay _relicCodexOverlay;
        private SettingsOverlay _settingsOverlay;
        private ComplianceOverlay _complianceOverlay;
        private CoopLobbyOverlay _coopLobbyOverlay;
        private CoopHudOverlay _coopHudOverlay;
        private RelicPanelOverlay _relicPanelOverlay;
        private GameObject _menuUpdateDot;
        private GameObject _menuSettingsUpdateDot;
        private Text _menuStatusSubtitle;
        private Image _menuRestartBg;
        private bool _notifiedUpdateToast;
        private bool _subscribedUpdateMgr;
        private Button _dropButton;
        private Text _dropButtonLabel;
        private RectTransform _dropButtonRect;
        private bool _dropButtonVisible;
        private bool _primaryActsAsDrop;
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
        private GameObject _frenzyStripRoot;
        private Image _frenzyStripBorder;
        private Image _frenzyStripFill;
        private Text _frenzyStripText;
        private int _lastFrenzyTextTenths = int.MinValue;
        private bool _lastFrenzyTextUrgent;
        private bool _lastFrenzyStripLockout;
        private GameObject _replaceStripRoot;
        private Text _replaceStripText;
        private string _pendingDiscardRelicId;
        private float _pendingDiscardUntil;

        private void Awake()
        {
            Instance = this;
            AudioMuted = ForgeTax.Platform.SaveService.GetInt(AudioMutedPrefsKey, 0) == 1;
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
            if (_subscribedUpdateMgr && ForgeTax.Platform.AppUpdateManager.Instance != null)
            {
                ForgeTax.Platform.AppUpdateManager.Instance.OnStateChanged -= OnAppUpdateStateChanged;
                _subscribedUpdateMgr = false;
            }
            if (Instance == this) Instance = null;
        }

        private void EnsureUpdateSubscription()
        {
            if (!ForgeTax.Platform.AppUpdateManager.IsSupportedOnCurrentPlatform) return;
            if (_subscribedUpdateMgr || ForgeTax.Platform.AppUpdateManager.Instance == null) return;
            ForgeTax.Platform.AppUpdateManager.Instance.OnStateChanged += OnAppUpdateStateChanged;
            _subscribedUpdateMgr = true;
            OnAppUpdateStateChanged();
        }

        private void OnAppUpdateStateChanged()
        {
            if (!ForgeTax.Platform.AppUpdateManager.IsSupportedOnCurrentPlatform)
            {
                if (_menuUpdateDot != null) _menuUpdateDot.SetActive(false);
                if (_menuSettingsUpdateDot != null) _menuSettingsUpdateDot.SetActive(false);
                return;
            }
            var mgr = ForgeTax.Platform.AppUpdateManager.Instance;
            bool hasUpd = mgr != null && mgr.HasUpdateAvailable;
            if (_menuUpdateDot != null) _menuUpdateDot.SetActive(hasUpd);
            if (_menuSettingsUpdateDot != null) _menuSettingsUpdateDot.SetActive(hasUpd);
            if (_mainMenuOverlay != null) _mainMenuOverlay.RefreshUpdateBadge(hasUpd, mgr?.LatestInfo?.TagName);
            if (hasUpd && !_notifiedUpdateToast && mgr.LatestInfo != null)
            {
                _notifiedUpdateToast = true;
                ShowToast($"发现新版本 {mgr.LatestInfo.TagName}，可在「工坊设置 → 版本与更新」一键更新");
            }
        }

        private void Start()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            ForgeUiText.ApplySceneStaticTextOverrides();
            EnsureRuntimeUi();
            _swordInfoOverlay = SwordInfoOverlay.EnsureOn(this);
            EnsureDropButton();
            EnsureFrenzyCountdownStrip();
            ApplySafeArea();
        }

        /// <summary>
        /// Track A contract: drives the unified primary button fallback 「丢在地上」 when roaming empty-target with a held sword.
        /// Separate floating DropToFloorBtn stays permanently hidden so two bottom-right buttons never overlap.
        /// </summary>
        public void SetDropButtonVisible(bool visible)
        {
            _dropButtonVisible = visible && !IsMainMenuOrCodexOpen;
            if (_controller != null && _controller.Engine != null)
                RefreshContextualButtons(_controller.Engine);
            else if (_dropButton != null && !visible && _dropButton.gameObject.activeSelf)
                _dropButton.gameObject.SetActive(false);
        }

        public void ShowMainMenu(bool hasSave, int savedDay, long savedGold, int savedRelics, int codexUnlocked, int codexTotal)
        {
            EnsureRuntimeUi();
            CloseMenuPanel();
            if (_relicPanelOverlay != null) _relicPanelOverlay.CloseSilent();
            _pendingDiscardRelicId = null;
            if (_replaceStripRoot != null) _replaceStripRoot.SetActive(false);
            _codexOverlay?.Hide();
            _relicCodexOverlay?.Hide();
            _settingsOverlay?.Hide();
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
            else SyncOverlayAndCutsceneHudVisibility();
        }

        private bool _overlayChromeHidden;
        private bool _cutsceneTopChromeHidden;

        /// <summary>
        /// True when any cutscene (dragon intro, tribute settlement, morning delivery, vending sequence) is playing.
        /// </summary>
        public bool IsAnyCutscenePlaying()
        {
            if (_controller == null) return false;
            return _controller.IsInputLocked
                || (_controller.MorningDeliveryDirector != null && _controller.MorningDeliveryDirector.IsDayStartRoutinePlaying);
        }

        /// <summary>
        /// True when any blocking modal overlay is open (title/codex/settings/relic panel/menu/ghost/shatter/boss/end-run).
        /// </summary>
        public bool IsAnyBlockingModalOpen()
        {
            if (IsMenuModalOpen || _ghostModalOpen) return true;
            if (_controller != null && _controller.HasBlockingModalOpen()) return true;
            if (shatterRescuePanel != null && shatterRescuePanel.activeSelf) return true;
            if (bossPanel != null && bossPanel.activeSelf) return true;
            if (endRunPanel != null && endRunPanel.activeSelf) return true;
            if (ghostMerchantPanel != null && ghostMerchantPanel.activeSelf) return true;
            if (menuPanel != null && menuPanel.activeSelf) return true;
            return false;
        }

        /// <summary>
        /// Uniformly hides joystick, action bars, crosshair/prompts and blocks TouchLookPad + FloatingJoystickZone
        /// whenever any modal popup or cutscene is active; hides top-left status/menu chrome during cutscenes too.
        /// Restores cleanly when closed/finished.
        /// </summary>
        private void SyncOverlayAndCutsceneHudVisibility()
        {
            ApplyTitleScreenHudVisibility();
            bool cutscene = IsAnyCutscenePlaying();
            bool modal = IsAnyBlockingModalOpen();
            bool blockGameplayChrome = cutscene || modal;

            SetTouchInterceptionBlocked(blockGameplayChrome);

            if (blockGameplayChrome)
            {
                if (virtualJoystick != null) virtualJoystick.ResetStick();
                if (virtualJoystickRect != null && virtualJoystickRect.gameObject.activeSelf)
                    virtualJoystickRect.gameObject.SetActive(false);
                if (floatingJoystickZone != null && floatingJoystickZone.gameObject.activeSelf)
                    floatingJoystickZone.gameObject.SetActive(false);
                if (bottomActionBarRect != null && bottomActionBarRect.gameObject.activeSelf)
                    bottomActionBarRect.gameObject.SetActive(false);
                if (relicActionBarRect != null && relicActionBarRect.gameObject.activeSelf)
                    relicActionBarRect.gameObject.SetActive(false);
                if (_dropButton != null && _dropButton.gameObject.activeSelf)
                    _dropButton.gameObject.SetActive(false);
                if (aimPromptRoot != null && aimPromptRoot.activeSelf)
                    aimPromptRoot.SetActive(false);
                if (_approachHintRoot != null && _approachHintRoot.activeSelf)
                    _approachHintRoot.SetActive(false);
                if (_edgeDiamondRoot != null && _edgeDiamondRoot.activeSelf)
                    _edgeDiamondRoot.SetActive(false);
                if (crosshairRect != null && crosshairRect.gameObject.activeSelf)
                    crosshairRect.gameObject.SetActive(false);
                if (relicInspectCard != null && relicInspectCard.activeSelf)
                    relicInspectCard.SetActive(false);
                _swordInfoOverlay?.HideAllForOverlayOrCutscene();
                _overlayChromeHidden = true;
            }
            else if (_overlayChromeHidden)
            {
                _overlayChromeHidden = false;
                if (!IsMainMenuOrCodexOpen)
                {
                    if (virtualJoystickRect != null) virtualJoystickRect.gameObject.SetActive(true);
                    if (floatingJoystickZone != null) floatingJoystickZone.gameObject.SetActive(true);
                    if (crosshairRect != null) crosshairRect.gameObject.SetActive(true);
                    if (_controller != null && _controller.Engine != null)
                    {
                        RefreshContextualButtons(_controller.Engine);
                        _swordInfoOverlay?.Refresh(_controller, null);
                    }
                }
            }

            // During cutscenes (dragon intro, tribute, morning delivery), also hide top-left HUD bar & menu button
            if (cutscene && !IsMainMenuOrCodexOpen)
            {
                if (menuButtonRect != null && menuButtonRect.gameObject.activeSelf)
                    menuButtonRect.gameObject.SetActive(false);
                if (topCornerStripRect != null && topCornerStripRect.gameObject.activeSelf)
                    topCornerStripRect.gameObject.SetActive(false);
                if (topBannerRect != null && topBannerRect.gameObject.activeSelf)
                    topBannerRect.gameObject.SetActive(false);
                if (toastText != null && toastText.gameObject.activeSelf)
                    toastText.gameObject.SetActive(false);
                _cutsceneTopChromeHidden = true;
            }
            else if (_cutsceneTopChromeHidden)
            {
                _cutsceneTopChromeHidden = false;
                if (!IsMainMenuOrCodexOpen)
                {
                    if (menuButtonRect != null) menuButtonRect.gameObject.SetActive(true);
                    if (topCornerStripRect != null) topCornerStripRect.gameObject.SetActive(true);
                }
            }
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
            _relicCodexOverlay?.Hide();
            _settingsOverlay?.Hide();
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
            _mainMenuOverlay.OnOpenRelicCodex = OpenRelicCodexFromMenu;
            _mainMenuOverlay.OnOpenSettings = () => OpenSettingsOverlay(0);
            _mainMenuOverlay.OnOpenCoopLobby = OpenCoopLobbyOverlay;
            _mainMenuOverlay.OnOpenAgeRating = OpenAgeRatingOverlay;
            _mainMenuOverlay.OnOpenPrivacyPolicy = OpenPrivacyPolicyOverlay;
        }

        public void OpenCoopLobbyOverlay()
        {
            if (!ForgeTax.Platform.PlatformFeatureFlags.SupportsCoopMultiplayer) return;
            EnsureRuntimeUi();
            if (_coopLobbyOverlay == null) _coopLobbyOverlay = CoopLobbyOverlay.EnsureOn(this);
            _coopLobbyOverlay.OnClosed = OnCodexOverlayClosed;
            _coopLobbyOverlay.OnEnterWorkshop = () =>
            {
                if (_mainMenuOverlay != null && _mainMenuOverlay.IsOpen)
                {
                    HideMainMenu();
                    ContinueGameRequested?.Invoke();
                }
            };
            _coopLobbyOverlay.Show();
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        public void OpenAgeRatingOverlay()
        {
            EnsureRuntimeUi();
            if (_complianceOverlay == null) _complianceOverlay = ComplianceOverlay.EnsureOn(this);
            _complianceOverlay.OnClosed = OnCodexOverlayClosed;
            _complianceOverlay.ShowAgeRating();
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        public void OpenPrivacyPolicyOverlay()
        {
            EnsureRuntimeUi();
            if (_complianceOverlay == null) _complianceOverlay = ComplianceOverlay.EnsureOn(this);
            _complianceOverlay.OnClosed = OnCodexOverlayClosed;
            _complianceOverlay.ShowPrivacyPolicy();
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        public void OpenSettingsOverlay(int initialTab = 0)
        {
            EnsureRuntimeUi();
            if (_settingsOverlay == null) _settingsOverlay = SettingsOverlay.EnsureOn(this);
            _settingsOverlay.OnClosed = OnCodexOverlayClosed;
            _settingsOverlay.Show(initialTab);
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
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

        private void OpenRelicCodexFromMenu()
        {
            EnsureRuntimeUi();
            if (_relicCodexOverlay == null) _relicCodexOverlay = RelicCodexOverlay.EnsureOn(this);
            _relicCodexOverlay.OnClosed = OnCodexOverlayClosed;
            _relicCodexOverlay.Show();
            ApplyTitleScreenHudVisibility();
            if (_controller != null) _controller.RefreshAll();
        }

        private void EnsureFrenzyCountdownStrip()
        {
            if (_frenzyStripRoot != null) return;
            Transform parent = transform;

            var root = new GameObject("FrenzyCountdownStrip_v29", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -66f);
            rt.sizeDelta = new Vector2(280f, 34f);

            var borderImg = root.GetComponent<Image>();
            borderImg.color = new Color(0.37f, 0.95f, 0.62f, 0.92f);
            borderImg.raycastTarget = false;
            _frenzyStripBorder = borderImg;

            var bgGo = new GameObject("BG", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(root.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = new Vector2(2f, 2f);
            bgRt.offsetMax = new Vector2(-2f, -2f);
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.08f, 0.07f, 0.07f, 0.88f);
            bgImg.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bgGo.transform, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.color = new Color(0.22f, 0.78f, 0.48f, 0.50f);
            fillImg.raycastTarget = false;
            _frenzyStripFill = fillImg;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(bgGo.transform, false);
            var txtRt = textGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 0f);
            txtRt.offsetMax = new Vector2(-8f, 0f);
            var txt = textGo.GetComponent<Text>();
            txt.alignment = TextAnchor.MiddleCenter;
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.84f, 1.0f, 0.90f, 1f);
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            _frenzyStripText = txt;

            ForgeFontProvider.ApplyFontToHierarchy(root, true);
            root.SetActive(false);
            _frenzyStripRoot = root;
        }

        private void EnsureReplaceStrip()
        {
            if (_replaceStripRoot != null) return;
            Font font = ForgeFontProvider.GetFont();
            GameObject root = new GameObject("PendingRelicReplaceStrip", typeof(RectTransform), typeof(Image), typeof(Outline));
            root.transform.SetParent(transform, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -58f);
            rt.sizeDelta = new Vector2(540f, 38f);
            Image bg = root.GetComponent<Image>();
            bg.color = new Color(0.14f, 0.10f, 0.05f, 0.90f);
            bg.raycastTarget = true;
            Outline ol = root.GetComponent<Outline>();
            ol.effectColor = new Color(0.98f, 0.72f, 0.24f, 0.95f);
            ol.effectDistance = new Vector2(1.4f, -1.4f);

            GameObject textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(root.transform, false);
            RectTransform trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = new Vector2(14f, 2f);
            trt.offsetMax = new Vector2(-88f, -2f);
            Text txt = textGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.color = new Color(1.0f, 0.90f, 0.62f, 1f);
            txt.raycastTarget = false;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 11;
            txt.resizeTextMaxSize = 16;
            _replaceStripText = txt;

            GameObject cancelGo = new GameObject("CancelBtn", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            cancelGo.transform.SetParent(root.transform, false);
            RectTransform crt = cancelGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 0.5f);
            crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = new Vector2(-8f, 0f);
            crt.sizeDelta = new Vector2(72f, 26f);
            Image cbg = cancelGo.GetComponent<Image>();
            cbg.color = new Color(0.32f, 0.16f, 0.12f, 0.96f);
            Outline col = cancelGo.GetComponent<Outline>();
            col.effectColor = new Color(0.95f, 0.62f, 0.34f, 0.90f);
            col.effectDistance = new Vector2(1f, -1f);
            cancelGo.GetComponent<Button>().onClick.AddListener(() => _controller?.CancelPendingRelicReplace(true));

            GameObject clGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            clGo.transform.SetParent(cancelGo.transform, false);
            RectTransform clrt = clGo.GetComponent<RectTransform>();
            clrt.anchorMin = Vector2.zero; clrt.anchorMax = Vector2.one;
            clrt.offsetMin = Vector2.zero; clrt.offsetMax = Vector2.zero;
            Text cl = clGo.GetComponent<Text>();
            cl.font = font;
            cl.fontSize = 13;
            cl.fontStyle = FontStyle.Bold;
            cl.alignment = TextAnchor.MiddleCenter;
            cl.color = new Color(1.0f, 0.92f, 0.80f, 1f);
            cl.text = "取消";
            cl.raycastTarget = false;

            ForgeFontProvider.ApplyFontToHierarchy(root, true);
            root.SetActive(false);
            _replaceStripRoot = root;
        }

        private void UpdateReplaceStrip()
        {
            RelicDef pendingDef = _controller != null ? _controller.GetPendingReplaceRelicDef() : null;
            bool show = pendingDef != null
                && !IsMainMenuOrCodexOpen
                && (_controller == null || !_controller.HasBlockingModalOpen());

            if (!show)
            {
                if (_replaceStripRoot != null && _replaceStripRoot.activeSelf)
                    _replaceStripRoot.SetActive(false);
                return;
            }

            EnsureReplaceStrip();
            if (_replaceStripRoot == null) return;
            if (!_replaceStripRoot.activeSelf) _replaceStripRoot.SetActive(true);
            if (_replaceStripText != null)
            {
                _replaceStripText.text = $"待购入「{pendingDef.Name}」· 请面向西墙遗物架点选要替换的旧遗物";
            }
            if (_replaceStripRoot.TryGetComponent<RectTransform>(out RectTransform rt))
            {
                float topInset = _lastSafeArea.height > 0 && Screen.height > 0
                    ? Mathf.Max(0f, (Screen.height - _lastSafeArea.yMax) / Screen.height * 720f)
                    : 0f;
                rt.anchoredPosition = new Vector2(0f, -(58f + topInset));
            }
        }

        private void ClearPendingDiscardIfNeeded(WorkshopInteractable aimed)
        {
            if (string.IsNullOrEmpty(_pendingDiscardRelicId)) return;
            if (Time.unscaledTime > _pendingDiscardUntil)
            {
                _pendingDiscardRelicId = null;
                return;
            }
            if (aimed == null || aimed.kind != EquippedRelicSlotKind)
            {
                _pendingDiscardRelicId = null;
                return;
            }
            string id = ResolveEquippedRelicId(aimed);
            if (id != _pendingDiscardRelicId)
            {
                _pendingDiscardRelicId = null;
            }
        }

        private void UpdateFrenzyCountdownStrip()
        {
            if (_frenzyStripRoot == null)
            {
                if (_controller != null && _controller.Engine != null && _controller.Engine.State != null
                    && (_controller.Engine.State.Frenzy.Active || _controller.IsPostFrenzyLocked))
                {
                    EnsureFrenzyCountdownStrip();
                }
                else
                {
                    return;
                }
            }

            if (_controller == null || _controller.Engine == null || _controller.Engine.State == null
                || _controller.IsMainMenuOrCodexOpen)
            {
                if (_frenzyStripRoot.activeSelf) _frenzyStripRoot.SetActive(false);
                return;
            }

            var st = _controller.Engine.State;
            bool active = st.Frenzy.Active;
            bool lockout = !active && _controller.IsPostFrenzyLocked;

            if (!active && !lockout)
            {
                if (_frenzyStripRoot.activeSelf) _frenzyStripRoot.SetActive(false);
                return;
            }

            if (!_frenzyStripRoot.activeSelf) _frenzyStripRoot.SetActive(true);

            if (active)
            {
                _lastFrenzyStripLockout = false;
                float rem = Mathf.Max(0f, (float)st.Frenzy.TimeLeft);
                float total = Mathf.Max(0.5f, _controller.Engine.GetFrenzyDuration());
                float frac = Mathf.Clamp01(rem / total);
                bool urgent = rem <= 1.25f;
                int tenths = Mathf.RoundToInt(rem * 10f);

                if (_frenzyStripFill != null)
                {
                    _frenzyStripFill.rectTransform.anchorMax = new Vector2(frac, 1f);
                }

                if (urgent)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 20f);
                    Color warn = Color.Lerp(new Color(1.0f, 0.68f, 0.24f, 0.96f), new Color(1.0f, 0.30f, 0.26f, 0.98f), pulse);
                    if (_frenzyStripBorder != null) _frenzyStripBorder.color = warn;
                    if (_frenzyStripFill != null) _frenzyStripFill.color = new Color(warn.r, warn.g, warn.b, 0.52f);
                    if (_frenzyStripText != null)
                    {
                        if (tenths != _lastFrenzyTextTenths || !_lastFrenzyTextUrgent)
                        {
                            _frenzyStripText.text = $"即将结束  {rem:0.0}s";
                            _lastFrenzyTextTenths = tenths;
                            _lastFrenzyTextUrgent = true;
                        }
                        _frenzyStripText.color = Color.Lerp(new Color(1f, 0.95f, 0.78f, 1f), new Color(1f, 0.74f, 0.72f, 1f), pulse);
                    }
                }
                else
                {
                    if (_frenzyStripBorder != null) _frenzyStripBorder.color = new Color(0.37f, 0.95f, 0.62f, 0.92f);
                    if (_frenzyStripFill != null) _frenzyStripFill.color = new Color(0.22f, 0.78f, 0.48f, 0.50f);
                    if (_frenzyStripText != null)
                    {
                        if (tenths != _lastFrenzyTextTenths || _lastFrenzyTextUrgent)
                        {
                            _frenzyStripText.text = $"入神免碎  {rem:0.0}s";
                            _lastFrenzyTextTenths = tenths;
                            _lastFrenzyTextUrgent = false;
                        }
                        _frenzyStripText.color = new Color(0.84f, 1.0f, 0.90f, 1f);
                    }
                }
            }
            else
            {
                if (_frenzyStripFill != null)
                {
                    _frenzyStripFill.rectTransform.anchorMax = new Vector2(0f, 1f);
                }
                if (_frenzyStripBorder != null) _frenzyStripBorder.color = new Color(0.78f, 0.60f, 0.32f, 0.85f);
                if (_frenzyStripText != null && !_lastFrenzyStripLockout)
                {
                    _frenzyStripText.text = "入神结束 · 已自动停锤";
                    _frenzyStripText.color = new Color(0.95f, 0.84f, 0.62f, 1f);
                    _lastFrenzyStripLockout = true;
                    _lastFrenzyTextTenths = int.MinValue;
                }
            }
        }

        private void EnsureDropButton()
        {
            if (_dropButton != null)
            {
                if (_dropButtonRect != null)
                {
                    _dropButtonRect.anchorMin = new Vector2(1f, 0f);
                    _dropButtonRect.anchorMax = new Vector2(1f, 0f);
                    _dropButtonRect.pivot = new Vector2(1f, 0f);
                    _dropButtonRect.anchoredPosition = new Vector2(-288f, 180f);
                    _dropButtonRect.sizeDelta = new Vector2(160f, 88f);
                }
                if (_dropButtonLabel != null)
                {
                    _dropButtonLabel.text = ForgeUiText.DropToFloor;
                    _dropButtonLabel.fontSize = 20;
                }
                StyleSecondaryForgeButton(_dropButton, _dropButtonLabel, minHeight: 88f);
                Outline dropOutline = _dropButton.GetComponent<Outline>();
                if (dropOutline != null) dropOutline.effectColor = new Color(0.55f, 0.24f, 0.18f, 0.85f);
                _dropButton.gameObject.SetActive(false);
                return;
            }

            GameObject go = new GameObject("DropToFloorBtn", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _dropButtonRect = go.GetComponent<RectTransform>();
            _dropButtonRect.anchorMin = new Vector2(1f, 0f);
            _dropButtonRect.anchorMax = new Vector2(1f, 0f);
            _dropButtonRect.pivot = new Vector2(1f, 0f);
            _dropButtonRect.anchoredPosition = new Vector2(-288f, 180f);
            _dropButtonRect.sizeDelta = new Vector2(160f, 88f);

            Image bg = go.AddComponent<Image>();
            bg.color = SecondaryForgeFill;
            bg.raycastTarget = true;
            _dropButton = go.AddComponent<Button>();
            _dropButton.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
            _dropButton.onClick.AddListener(() => DropRequested?.Invoke());

            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            RectTransform labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(8f, 6f);
            labelRt.offsetMax = new Vector2(-8f, -6f);
            _dropButtonLabel = labelGo.AddComponent<Text>();
            _dropButtonLabel.font = ForgeFontProvider.GetFont();
            _dropButtonLabel.fontSize = 20;
            _dropButtonLabel.resizeTextForBestFit = true;
            _dropButtonLabel.resizeTextMinSize = 14;
            _dropButtonLabel.resizeTextMaxSize = 22;
            _dropButtonLabel.alignment = TextAnchor.MiddleCenter;
            _dropButtonLabel.color = SecondaryForgeText;
            _dropButtonLabel.raycastTarget = false;
            _dropButtonLabel.text = ForgeUiText.DropToFloor;

            StyleSecondaryForgeButton(_dropButton, _dropButtonLabel, minHeight: 88f);
            Outline outline = _dropButton.GetComponent<Outline>();
            if (outline != null) outline.effectColor = new Color(0.55f, 0.18f, 0.16f, 0.9f);
            go.SetActive(false);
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
            SanitizeSceneUnicodeGlyphs();
            RestyleObjectiveGuideBanner();
            EnsureRelicStripHitTarget();
            EnsureReturnToMainMenuButton();
            ApplyForgeThemeToSceneModal(shatterRescuePanel);
            ApplyForgeThemeToSceneModal(bossPanel);
            ApplyForgeThemeToSceneModal(endRunPanel);
            foreach (var p in new[] { menuPanel, shatterRescuePanel, bossPanel, endRunPanel })
            {
                if (p == null) continue;
                foreach (Button b in p.GetComponentsInChildren<Button>(true))
                    EnsureMinTouchHitArea(b, 88f, 88f);
            }
            StyleWorkshopActionButtons();

            _mainMenuOverlay = MainMenuOverlay.EnsureOn(this);
            WireMainMenuCallbacks();
            _codexOverlay = SwordCodexOverlay.EnsureOn(this);
            _codexOverlay.OnClosed = OnCodexOverlayClosed;
            if (ForgeTax.Platform.PlatformFeatureFlags.SupportsCoopMultiplayer)
            {
                _coopHudOverlay = CoopHudOverlay.EnsureOn(this);
            }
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

            if (menuButton.transform.Find("MenuHitArea") == null)
            {
                GameObject hitArea = new GameObject("MenuHitArea", typeof(RectTransform));
                hitArea.transform.SetParent(menuButton.transform, false);
                RectTransform hrt = hitArea.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0.5f, 0.5f);
                hrt.anchorMax = new Vector2(0.5f, 0.5f);
                hrt.pivot = new Vector2(0.5f, 0.5f);
                hrt.anchoredPosition = Vector2.zero;
                hrt.sizeDelta = new Vector2(92f, 92f);
                Image himg = hitArea.AddComponent<Image>();
                himg.color = new Color(1f, 1f, 1f, 0.001f);
                himg.raycastTarget = true;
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

        /// <summary>U-11: replaces any baked scene Unicode arrow glyphs (◀/▶) with clean Chinese labels.</summary>
        private void SanitizeSceneUnicodeGlyphs()
        {
            if (leftTurnArrow != null)
            {
                Text t = leftTurnArrow.GetComponentInChildren<Text>(true);
                if (t != null && (t.text.Contains("◀") || t.text.Contains("◄"))) t.text = "向左";
            }
            if (rightTurnArrow != null)
            {
                Text t = rightTurnArrow.GetComponentInChildren<Text>(true);
                if (t != null && (t.text.Contains("▶") || t.text.Contains("►"))) t.text = "向右";
            }
        }

        private static void EnsureMinTouchHitArea(Button btn, float minW = 88f, float minH = 88f)
        {
            if (btn == null || btn.transform.Find("TouchHitArea") != null) return;
            RectTransform brt = btn.GetComponent<RectTransform>();
            float w = brt != null ? Mathf.Max(brt.sizeDelta.x, minW) : minW;
            float h = brt != null ? Mathf.Max(brt.sizeDelta.y, minH) : minH;
            GameObject hit = new GameObject("TouchHitArea", typeof(RectTransform), typeof(Image));
            hit.transform.SetParent(btn.transform, false);
            RectTransform rt = hit.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
            Image img = hit.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.001f);
            img.raycastTarget = true;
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
            // v28: remove invisible top-strip button that opened the full-screen Relic Drawer on accidental taps.
            if (topCornerStripRect != null)
            {
                Transform oldHit = topCornerStripRect.Find("RelicStripHit");
                if (oldHit != null) oldHit.gameObject.SetActive(false);
            }

            if (cornerInfoText != null)
            {
                cornerInfoText.resizeTextForBestFit = true;
                cornerInfoText.resizeTextMinSize = 11;
                cornerInfoText.resizeTextMaxSize = 16;
                cornerInfoText.raycastTarget = false;
            }
        }

        private void EnsureReturnToMainMenuButton()
        {
            if (_returnToMenuButton != null || menuPanel == null) return;

            Font font = ForgeFontProvider.GetFont();
            Color panelBg = new Color(0.088f, 0.074f, 0.066f, 0.98f);
            Color headerBg = new Color(0.066f, 0.056f, 0.050f, 0.98f);
            Color brass = new Color(0.77f, 0.60f, 0.29f, 1f);
            Color crimson = new Color(0.725f, 0.11f, 0.11f, 1f);
            Color parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
            Color muted = new Color(0.70f, 0.64f, 0.56f, 1f);
            Color dangerFill = new Color(0.26f, 0.10f, 0.09f, 0.96f);
            Color dangerBorder = new Color(0.70f, 0.28f, 0.24f, 1f);

            // Consistent dark scrim on backdrop
            Image scrimImg = menuPanel.GetComponent<Image>();
            if (scrimImg != null)
            {
                scrimImg.color = new Color(0.03f, 0.025f, 0.022f, 0.78f);
                scrimImg.raycastTarget = true;
            }

            Transform cardBgTf = menuPanel.transform.Find("ModalCardBg");
            Transform modalParent = cardBgTf != null ? cardBgTf : menuPanel.transform;

            // Search both ModalCardBg and backdrop to fix legacy ModalTitle parent bug.
            Transform titleTf = cardBgTf != null ? cardBgTf.Find("ModalTitle") : null;
            if (titleTf == null) titleTf = menuPanel.transform.Find("ModalTitle");

            if (cardBgTf != null)
            {
                RectTransform cardRt = cardBgTf.GetComponent<RectTransform>();
                if (cardRt != null) cardRt.sizeDelta = new Vector2(520f, 540f);
                Image cardImg = cardBgTf.GetComponent<Image>();
                if (cardImg != null)
                {
                    cardImg.color = panelBg;
                    cardImg.raycastTarget = true;
                }
                Outline cardOl = cardBgTf.GetComponent<Outline>();
                if (cardOl == null) cardOl = cardBgTf.gameObject.AddComponent<Outline>();
                cardOl.effectColor = brass;
                cardOl.effectDistance = new Vector2(2f, -2f);
            }

            // Crimson forge top accent bar (4px)
            if (modalParent.Find("TopAccent") == null)
            {
                GameObject topAccent = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
                topAccent.transform.SetParent(modalParent, false);
                RectTransform taRt = topAccent.GetComponent<RectTransform>();
                taRt.anchorMin = new Vector2(0f, 1f);
                taRt.anchorMax = new Vector2(1f, 1f);
                taRt.pivot = new Vector2(0.5f, 1f);
                taRt.anchoredPosition = Vector2.zero;
                taRt.sizeDelta = new Vector2(0f, 4f);
                Image taImg = topAccent.GetComponent<Image>();
                taImg.color = crimson;
                taImg.raycastTarget = false;
            }

            // Header bar (72px) containing title, live run status subtitle, and version pill
            GameObject headerGo;
            Transform existingHeader = modalParent.Find("MenuHeaderBar");
            if (existingHeader != null)
            {
                headerGo = existingHeader.gameObject;
            }
            else
            {
                headerGo = new GameObject("MenuHeaderBar", typeof(RectTransform), typeof(Image));
                headerGo.transform.SetParent(modalParent, false);
                RectTransform hRt = headerGo.GetComponent<RectTransform>();
                hRt.anchorMin = new Vector2(0f, 1f);
                hRt.anchorMax = new Vector2(1f, 1f);
                hRt.pivot = new Vector2(0.5f, 1f);
                hRt.anchoredPosition = new Vector2(0f, -4f);
                hRt.sizeDelta = new Vector2(0f, 72f);
                Image hImg = headerGo.GetComponent<Image>();
                hImg.color = headerBg;
                hImg.raycastTarget = false;
            }

            if (titleTf != null)
            {
                titleTf.SetParent(headerGo.transform, false);
                RectTransform tRt = titleTf.GetComponent<RectTransform>();
                if (tRt != null)
                {
                    tRt.anchorMin = new Vector2(0f, 0.5f);
                    tRt.anchorMax = new Vector2(1f, 1f);
                    tRt.pivot = new Vector2(0f, 1f);
                    tRt.offsetMin = new Vector2(26f, 0f);
                    tRt.offsetMax = new Vector2(-128f, -8f);
                }
                Text tTxt = titleTf.GetComponent<Text>();
                if (tTxt != null)
                {
                    tTxt.font = font;
                    tTxt.text = "工坊暂停";
                    tTxt.fontSize = 26;
                    tTxt.fontStyle = FontStyle.Bold;
                    tTxt.alignment = TextAnchor.MiddleLeft;
                    tTxt.color = parchment;
                    tTxt.raycastTarget = false;
                    tTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                    tTxt.verticalOverflow = VerticalWrapMode.Truncate;
                    tTxt.resizeTextForBestFit = true;
                    tTxt.resizeTextMinSize = 18;
                    tTxt.resizeTextMaxSize = 26;
                }
            }
            else
            {
                GameObject newTitle = new GameObject("ModalTitle", typeof(RectTransform), typeof(Text));
                newTitle.transform.SetParent(headerGo.transform, false);
                RectTransform tRt = newTitle.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.5f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.offsetMin = new Vector2(26f, 0f);
                tRt.offsetMax = new Vector2(-128f, -8f);
                Text tTxt = newTitle.GetComponent<Text>();
                tTxt.font = font;
                tTxt.text = "工坊暂停";
                tTxt.fontSize = 26;
                tTxt.fontStyle = FontStyle.Bold;
                tTxt.alignment = TextAnchor.MiddleLeft;
                tTxt.color = parchment;
                tTxt.raycastTarget = false;
            }

            // Live run status subtitle
            GameObject subGo = new GameObject("MenuStatusSubtitle", typeof(RectTransform), typeof(Text));
            subGo.transform.SetParent(headerGo.transform, false);
            RectTransform subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 0f);
            subRt.anchorMax = new Vector2(1f, 0.5f);
            subRt.offsetMin = new Vector2(26f, 8f);
            subRt.offsetMax = new Vector2(-128f, 2f);
            _menuStatusSubtitle = subGo.GetComponent<Text>();
            _menuStatusSubtitle.font = font;
            _menuStatusSubtitle.fontSize = 14;
            _menuStatusSubtitle.alignment = TextAnchor.MiddleLeft;
            _menuStatusSubtitle.color = muted;
            _menuStatusSubtitle.text = "铸剑纳贡进行中";
            _menuStatusSubtitle.raycastTarget = false;
            _menuStatusSubtitle.resizeTextForBestFit = true;
            _menuStatusSubtitle.resizeTextMinSize = 11;
            _menuStatusSubtitle.resizeTextMaxSize = 14;

            // Right-aligned version pill
            GameObject verPill = new GameObject("VersionPill", typeof(RectTransform), typeof(Image), typeof(Outline));
            verPill.transform.SetParent(headerGo.transform, false);
            RectTransform vpRt = verPill.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(1f, 0.5f);
            vpRt.anchorMax = new Vector2(1f, 0.5f);
            vpRt.pivot = new Vector2(1f, 0.5f);
            vpRt.anchoredPosition = new Vector2(-24f, 0f);
            vpRt.sizeDelta = new Vector2(88f, 28f);
            Image vpImg = verPill.GetComponent<Image>();
            vpImg.color = new Color(0.20f, 0.14f, 0.08f, 0.96f);
            vpImg.raycastTarget = false;
            Outline vpOl = verPill.GetComponent<Outline>();
            vpOl.effectColor = brass;
            vpOl.effectDistance = new Vector2(1f, -1f);
            GameObject vpLblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            vpLblGo.transform.SetParent(verPill.transform, false);
            RectTransform vpLblRt = vpLblGo.GetComponent<RectTransform>();
            vpLblRt.anchorMin = Vector2.zero; vpLblRt.anchorMax = Vector2.one;
            vpLblRt.offsetMin = new Vector2(4f, 0f); vpLblRt.offsetMax = new Vector2(-4f, 0f);
            Text vpTxt = vpLblGo.GetComponent<Text>();
            vpTxt.font = font;
            vpTxt.fontSize = 13;
            vpTxt.alignment = TextAnchor.MiddleCenter;
            vpTxt.color = PrimaryForgeHighlight;
            vpTxt.text = "v" + Application.version;
            vpTxt.raycastTarget = false;

            // VerticalLayoutGroup stack for all pause menu actions (zero overlap guarantee)
            GameObject stackGo = new GameObject("MenuBodyStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stackGo.transform.SetParent(modalParent, false);
            RectTransform stackRt = stackGo.GetComponent<RectTransform>();
            stackRt.anchorMin = Vector2.zero;
            stackRt.anchorMax = Vector2.one;
            stackRt.offsetMin = new Vector2(28f, 18f);
            stackRt.offsetMax = new Vector2(-28f, -88f);
            VerticalLayoutGroup vlg = stackGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 1. Primary CTA: 继续锻造 (54px)
            if (menuCloseButton != null)
            {
                menuCloseButton.transform.SetParent(stackGo.transform, false);
                LayoutElement le = menuCloseButton.GetComponent<LayoutElement>() ?? menuCloseButton.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 54f;
                le.minHeight = 54f;
                StyleMenuButton(menuCloseButton, font, PrimaryForgeFill, PrimaryForgeBorder, PrimaryForgeText, "继续锻造", 22, true, true);
            }

            // 2. Quick Codex row: 剑图鉴 | 遗物图鉴 (48px)
            GameObject codexRow = CreateHorizontalMenuRow("MenuCodexRow", stackGo.transform, 48f, 12f);
            Button swordCodexBtn = CreateMenuRowButton(codexRow.transform, "MenuSwordCodexBtn", ForgeUiText.SwordCodex, font, SecondaryForgeFill, SecondaryForgeBorder, SecondaryForgeText, 18, false);
            swordCodexBtn.onClick.AddListener(() => { CloseMenuPanel(); OpenCodexFromMenu(); });
            Button relicCodexBtn = CreateMenuRowButton(codexRow.transform, "MenuRelicCodexBtn", ForgeUiText.RelicCodex, font, SecondaryForgeFill, SecondaryForgeBorder, SecondaryForgeText, 18, false);
            relicCodexBtn.onClick.AddListener(() => { CloseMenuPanel(); OpenRelicCodexFromMenu(); });

            // 3. Settings (& Co-op on Android/Desktop; pure single-player Settings on WeChat)
            Transform settingsParent = stackGo.transform;
            if (ForgeTax.Platform.PlatformFeatureFlags.SupportsCoopMultiplayer)
            {
                settingsParent = CreateHorizontalMenuRow("MenuSettingsCoopRow", stackGo.transform, 48f, 12f).transform;
            }
            Button settingsBtn = CreateMenuRowButton(settingsParent, "MenuSettingsBtn_v31", ForgeUiText.Settings, font,
                new Color(0.24f, 0.17f, 0.11f, 0.96f), PrimaryForgeHighlight, PrimaryForgeText, 18, true,
                ForgeTax.Platform.PlatformFeatureFlags.SupportsCoopMultiplayer ? 0f : 48f);
            settingsBtn.onClick.AddListener(() => { CloseMenuPanel(); OpenSettingsOverlay(0); });
            if (ForgeTax.Platform.PlatformFeatureFlags.SupportsCoopMultiplayer)
            {
                Button coopBtn = CreateMenuRowButton(settingsParent, "MenuCoopBtn", "多人共锻", font,
                    new Color(0.18f, 0.14f, 0.11f, 0.96f), PrimaryForgeHighlight, PrimaryForgeText, 18, true);
                coopBtn.onClick.AddListener(() => { CloseMenuPanel(); OpenCoopLobbyOverlay(); });
            }
            if (ForgeTax.Platform.AppUpdateManager.IsSupportedOnCurrentPlatform)
            {
                _menuSettingsUpdateDot = new GameObject("SettingsUpdateDot", typeof(RectTransform), typeof(Image));
                _menuSettingsUpdateDot.transform.SetParent(settingsBtn.transform, false);
                RectTransform sdrt = _menuSettingsUpdateDot.GetComponent<RectTransform>();
                sdrt.anchorMin = sdrt.anchorMax = new Vector2(1f, 0.5f);
                sdrt.pivot = new Vector2(1f, 0.5f);
                sdrt.anchoredPosition = new Vector2(-16f, 0f);
                sdrt.sizeDelta = new Vector2(10f, 10f);
                Image sdImg = _menuSettingsUpdateDot.GetComponent<Image>();
                sdImg.color = new Color(1.0f, 0.72f, 0.22f, 1f);
                sdImg.raycastTarget = false;
                _menuSettingsUpdateDot.SetActive(false);
            }

            // 4. Full-width Audio toggle button (48px)
            if (menuAudioToggleButton != null)
            {
                menuAudioToggleButton.transform.SetParent(stackGo.transform, false);
                LayoutElement le = menuAudioToggleButton.GetComponent<LayoutElement>() ?? menuAudioToggleButton.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 48f;
                le.minHeight = 48f;
                StyleMenuButton(menuAudioToggleButton, font, SecondaryForgeFill, SecondaryForgeBorder, SecondaryForgeText, null, 18, false, false);
                if (menuAudioToggleLabel == null) menuAudioToggleLabel = menuAudioToggleButton.GetComponentInChildren<Text>(true);
            }

            // 5. Subtle brass divider
            GameObject divGo = new GameObject("MenuDivider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            divGo.transform.SetParent(stackGo.transform, false);
            Image divImg = divGo.GetComponent<Image>();
            divImg.color = new Color(brass.r, brass.g, brass.b, 0.35f);
            divImg.raycastTarget = false;
            LayoutElement divLe = divGo.GetComponent<LayoutElement>();
            divLe.preferredHeight = 1.5f;
            divLe.minHeight = 1.5f;

            // 6. Danger / exit row: 重新开始本局 | 返回主界面 (46px)
            GameObject dangerRow = CreateHorizontalMenuRow("MenuDangerRow", stackGo.transform, 46f, 12f);
            if (menuRestartButton != null)
            {
                menuRestartButton.transform.SetParent(dangerRow.transform, false);
                LayoutElement le = menuRestartButton.GetComponent<LayoutElement>() ?? menuRestartButton.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 46f;
                le.minHeight = 46f;
                le.flexibleWidth = 1f;
                StyleMenuButton(menuRestartButton, font, dangerFill, dangerBorder, new Color(0.99f, 0.88f, 0.86f, 1f), "重新开始本局", 17, false, false);
                _menuRestartBg = menuRestartButton.GetComponent<Image>();
                if (menuRestartLabel == null) menuRestartLabel = menuRestartButton.GetComponentInChildren<Text>(true);
                if (menuRestartLabel != null)
                {
                    menuRestartLabel.resizeTextMinSize = 12;
                    menuRestartLabel.resizeTextMaxSize = 17;
                }
            }
            _returnToMenuButton = CreateMenuRowButton(dangerRow.transform, "MenuReturnMainBtn", ForgeUiText.ReturnToMainMenu, font,
                SecondaryForgeFill, SecondaryForgeBorder, SecondaryForgeText, 17, false);
            _returnToMenuButton.onClick.AddListener(() =>
            {
                CloseMenuPanel();
                ReturnToMainMenuRequested?.Invoke();
            });

            // 7. Compliance footer links (32px)
            GameObject footerRow = CreateHorizontalMenuRow("MenuComplianceFooter", stackGo.transform, 32f, 16f);
            Color linkBg = new Color(0.10f, 0.085f, 0.075f, 0.60f);
            Color linkBorder = new Color(brass.r, brass.g, brass.b, 0.30f);
            Button ageBtn = CreateMenuRowButton(footerRow.transform, "MenuAgeRatingBtn", "适龄提示 (8+)", font, linkBg, linkBorder, muted, 13, false, 32f);
            ageBtn.onClick.AddListener(() => { CloseMenuPanel(); OpenAgeRatingOverlay(); });
            Button privBtn = CreateMenuRowButton(footerRow.transform, "MenuPrivacyBtn", "隐私保护指引", font, linkBg, linkBorder, muted, 13, false, 32f);
            privBtn.onClick.AddListener(() => { CloseMenuPanel(); OpenPrivacyPolicyOverlay(); });

            // Corner HUD button update dot (Android only)
            if (_qualityToggleButton != null)
            {
                _qualityToggleButton.gameObject.SetActive(false);
            }
            if (menuButton != null && _menuUpdateDot == null)
            {
                _menuUpdateDot = new GameObject("MenuUpdateDot", typeof(RectTransform), typeof(Image));
                _menuUpdateDot.transform.SetParent(menuButton.transform, false);
                RectTransform drt = _menuUpdateDot.GetComponent<RectTransform>();
                drt.anchorMin = drt.anchorMax = new Vector2(1f, 1f);
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.anchoredPosition = new Vector2(-4f, -4f);
                drt.sizeDelta = new Vector2(12f, 12f);
                Image dimg = _menuUpdateDot.GetComponent<Image>();
                dimg.color = new Color(1.0f, 0.72f, 0.22f, 1f);
                dimg.raycastTarget = false;
                _menuUpdateDot.SetActive(false);
            }
            RefreshMenuModalVisuals();
        }

        private static GameObject CreateHorizontalMenuRow(string name, Transform parent, float height, float spacing)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return row;
        }

        private static Button CreateMenuRowButton(Transform parent, string name, string label, Font font, Color fill, Color border, Color textColor, int maxFontSize, bool bold, float height = 0f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(parent, false);
            if (height > 0f)
            {
                LayoutElement le = go.AddComponent<LayoutElement>();
                le.preferredHeight = height;
                le.minHeight = height;
            }
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(go.transform, false);
            StyleMenuButton(btn, font, fill, border, textColor, label, maxFontSize, bold, false);
            return btn;
        }

        private static void StyleMenuButton(Button btn, Font font, Color fill, Color border, Color textColor, string labelOverride, int maxFontSize, bool bold, bool topHighlight)
        {
            if (btn == null) return;
            Image bg = btn.GetComponent<Image>();
            if (bg != null) bg.color = fill;
            btn.targetGraphic = bg;
            Outline ol = btn.GetComponent<Outline>();
            if (ol == null) ol = btn.gameObject.AddComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            ButtonPressFeedback fb = btn.GetComponent<ButtonPressFeedback>();
            if (fb == null) fb = btn.gameObject.AddComponent<ButtonPressFeedback>();
            fb.pressedScale = 0.95f;
            if (topHighlight) EnsureTopHighlight(btn.transform, PrimaryForgeHighlight);

            Text txt = btn.GetComponentInChildren<Text>(true);
            if (txt != null)
            {
                RectTransform lrt = txt.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(10f, 3f);
                lrt.offsetMax = new Vector2(-10f, -3f);
                txt.font = font;
                txt.color = textColor;
                txt.fontSize = maxFontSize;
                txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                txt.verticalOverflow = VerticalWrapMode.Truncate;
                txt.resizeTextForBestFit = true;
                txt.resizeTextMinSize = Mathf.Min(13, maxFontSize);
                txt.resizeTextMaxSize = maxFontSize;
                txt.raycastTarget = false;
                if (labelOverride != null) txt.text = labelOverride;
            }
        }

        /// <summary>
        /// Applies unified forged dark-iron + brass + crimson accent styling to legacy serialized modals
        /// without modifying WorkshopMain.unity on disk.
        /// </summary>
        private static void ApplyForgeThemeToSceneModal(GameObject panel)
        {
            if (panel == null) return;
            Font font = ForgeFontProvider.GetFont();
            Color panelBg = new Color(0.088f, 0.074f, 0.066f, 0.98f);
            Color brass = new Color(0.77f, 0.60f, 0.29f, 1f);
            Color crimson = new Color(0.725f, 0.11f, 0.11f, 1f);
            Color parchment = new Color(0.96f, 0.91f, 0.84f, 1f);

            Image scrim = panel.GetComponent<Image>();
            if (scrim != null)
            {
                scrim.color = new Color(0.03f, 0.025f, 0.022f, 0.78f);
                scrim.raycastTarget = true;
            }

            Transform cardTf = panel.transform.Find("ModalCardBg");
            if (cardTf == null) return;

            Image cardImg = cardTf.GetComponent<Image>();
            if (cardImg != null) cardImg.color = panelBg;
            Outline cardOl = cardTf.GetComponent<Outline>();
            if (cardOl == null) cardOl = cardTf.gameObject.AddComponent<Outline>();
            cardOl.effectColor = brass;
            cardOl.effectDistance = new Vector2(2f, -2f);

            if (cardTf.Find("TopAccent") == null)
            {
                GameObject topAccent = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
                topAccent.transform.SetParent(cardTf, false);
                RectTransform taRt = topAccent.GetComponent<RectTransform>();
                taRt.anchorMin = new Vector2(0f, 1f);
                taRt.anchorMax = new Vector2(1f, 1f);
                taRt.pivot = new Vector2(0.5f, 1f);
                taRt.anchoredPosition = Vector2.zero;
                taRt.sizeDelta = new Vector2(0f, 4f);
                Image taImg = topAccent.GetComponent<Image>();
                taImg.color = crimson;
                taImg.raycastTarget = false;
            }

            // Re-parent stray ModalTitle inside ModalCardBg and anchor cleanly at card top
            Transform titleTf = cardTf.Find("ModalTitle") ?? panel.transform.Find("ModalTitle");
            if (titleTf != null)
            {
                if (titleTf.parent != cardTf) titleTf.SetParent(cardTf, false);
                RectTransform tRt = titleTf.GetComponent<RectTransform>();
                if (tRt != null)
                {
                    tRt.anchorMin = new Vector2(0f, 1f);
                    tRt.anchorMax = new Vector2(1f, 1f);
                    tRt.pivot = new Vector2(0.5f, 1f);
                    tRt.anchoredPosition = new Vector2(0f, -14f);
                    tRt.sizeDelta = new Vector2(-40f, 40f);
                }
                Text tTxt = titleTf.GetComponent<Text>();
                if (tTxt != null)
                {
                    tTxt.font = font;
                    tTxt.fontStyle = FontStyle.Bold;
                    tTxt.color = parchment;
                    tTxt.alignment = TextAnchor.MiddleCenter;
                    tTxt.raycastTarget = false;
                    tTxt.resizeTextForBestFit = true;
                    tTxt.resizeTextMinSize = 18;
                    tTxt.resizeTextMaxSize = 26;
                }
            }

            Button[] buttons = panel.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = buttons[i];
                if (b == null) continue;
                Outline bol = b.GetComponent<Outline>();
                if (bol == null) bol = b.gameObject.AddComponent<Outline>();
                bol.effectColor = new Color(brass.r, brass.g, brass.b, 0.72f);
                bol.effectDistance = new Vector2(1.5f, -1.5f);
                Text bl = b.GetComponentInChildren<Text>(true);
                if (bl != null)
                {
                    RectTransform brt = bl.rectTransform;
                    brt.anchorMin = Vector2.zero;
                    brt.anchorMax = Vector2.one;
                    brt.offsetMin = new Vector2(10f, 3f);
                    brt.offsetMax = new Vector2(-10f, -3f);
                    bl.font = font;
                    bl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    bl.verticalOverflow = VerticalWrapMode.Truncate;
                    bl.resizeTextForBestFit = true;
                    bl.resizeTextMinSize = 13;
                    bl.resizeTextMaxSize = Mathf.Clamp(bl.fontSize, 16, 22);
                    bl.raycastTarget = false;
                }
            }
        }

        private void OnQualityToggleClicked()
        {
            ForgeVisualProfile next = ForgeQualityProfile.ToggleProfile();
            RefreshQualityToggleLabel();
            ShowToast(next == ForgeVisualProfile.AppHigh
                ? "已切换：高精材质（60fps · 高质感）"
                : "已切换：轻量材质（60fps · 流畅省电）");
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
            StylePrimaryForgeButton(relicInspectTakeButton, relicInspectTakeLabel, minHeight: 88f);
            LayoutRightThumbActionColumn();
        }

        /// <summary>
        /// v28: compact low-profile bottom-right action column (zero overlap with RelicActionBar & popups).
        /// </summary>
        private void LayoutRightThumbActionColumn()
        {
            if (bottomActionBarRect != null)
            {
                bottomActionBarRect.anchorMin = new Vector2(1f, 0f);
                bottomActionBarRect.anchorMax = new Vector2(1f, 0f);
                bottomActionBarRect.pivot = new Vector2(1f, 0f);
                bottomActionBarRect.sizeDelta = new Vector2(208f, 300f);
                Image barBg = bottomActionBarRect.GetComponent<Image>();
                if (barBg != null)
                {
                    barBg.color = new Color(0f, 0f, 0f, 0f);
                    barBg.raycastTarget = false;
                }
            }

            // v26 right-thumb natural rest (BottomActionBar anchored at X=-(48+rightInset), Y=180+bottomInset):
            // Slot A: 0..92 (canvas Y=180..272), Slot B: 108..196 (Y=288..376), Slot C: 212..300 (Y=392..480)
            LayoutThumbSlot(primaryActionButton, 0f, 208f, 92f);
            LayoutThumbSlot(secondaryActionButton, 108f, 208f, 88f);
            LayoutThumbSlot(tertiaryActionButton, 212f, 208f, 88f);
            LayoutThumbSlot(cycleSwordButton, 108f, 208f, 88f);

            if (relicActionBarRect != null)
            {
                relicActionBarRect.anchorMin = new Vector2(1f, 0f);
                relicActionBarRect.anchorMax = new Vector2(1f, 0f);
                relicActionBarRect.pivot = new Vector2(1f, 0f);
                relicActionBarRect.sizeDelta = new Vector2(160f, 192f);
                Image relicBg = relicActionBarRect.GetComponent<Image>();
                if (relicBg != null)
                {
                    relicBg.color = new Color(0f, 0f, 0f, 0f);
                    relicBg.raycastTarget = false;
                }
            }
            // Relative to RelicActionBar (anchored at X=-(288+rightInset), Y=288+bottomInset — beside B/C, above Slot D):
            LayoutThumbSlot(crystalBallActionButton, 0f, 160f, 88f);
            LayoutThumbSlot(discardAltarActionButton, 104f, 160f, 88f);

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
            Image btnImg = btn.targetGraphic as Image ?? btn.GetComponent<Image>();
            if (btnImg != null) btnImg.raycastTarget = true;

            // Convert baked point-anchored Label children to stretch anchors with BestFit to prevent clipping.
            Text label = btn.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                RectTransform lrt = label.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(10f, 4f);
                lrt.offsetMax = new Vector2(-10f, -4f);
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = 20;
            }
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
            EnsureFrenzyCountdownStrip();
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

        public void SetAudioMuted(bool muted)
        {
            AudioMuted = muted;
            try
            {
                ForgeTax.Platform.SaveService.SetInt(AudioMutedPrefsKey, AudioMuted ? 1 : 0);
            }
            catch { /* Ignore storage error */ }
            RefreshMenuAudioLabel();
            OnAudioMutedChanged?.Invoke(AudioMuted);
            ShowToast(AudioMuted ? "已静音音乐与音效" : "已开启音乐与音效");
        }

        private void OnMenuAudioToggleClicked()
        {
            SetAudioMuted(!AudioMuted);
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
                menuRestartLabel.text = _menuRestartConfirmPending ? "再次点击确认重开" : "重新开始本局";
            }
            if (_menuRestartBg != null)
            {
                _menuRestartBg.color = _menuRestartConfirmPending
                    ? new Color(0.56f, 0.14f, 0.12f, 0.98f)
                    : new Color(0.26f, 0.10f, 0.09f, 0.96f);
            }
            if (_menuStatusSubtitle != null && _controller != null && _controller.Engine != null && _controller.Engine.State != null)
            {
                var st = _controller.Engine.State;
                int relicCount = st.Relics != null ? st.Relics.Count : 0;
                _menuStatusSubtitle.text = $"第 {st.Day} 天 · {ForgeUiText.FormatGoldCompact(st.Gold)} G · 遗物 {relicCount}/8";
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
            if (_relicPanelOverlay != null) _relicPanelOverlay.CloseSilent();
            _pendingDiscardRelicId = null;
            if (_replaceStripRoot != null) _replaceStripRoot.SetActive(false);
            _codexOverlay?.Hide();
            _complianceOverlay?.Hide();
            _coopLobbyOverlay?.Hide();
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
            _lastSafeArea = Screen.safeArea;
            float leftInset = Mathf.Max(0f, sa.xMin / sw * canvasW);
            float rightInset = Mathf.Max(0f, (sw - sa.xMax) / sw * canvasW);
            float topInset = Mathf.Max(0f, (sh - sa.yMax) / sh * canvasH);
            float bottomInset = Mathf.Max(0f, sa.yMin / sh * canvasH);

            float capsuleRightClearance = QueryWeChatCapsuleRightClearance(canvasW);
            float topRightOffset = Mathf.Max(rightInset + 18f, capsuleRightClearance);

            if (menuButtonRect != null)
            {
                menuButtonRect.sizeDelta = new Vector2(46f, 46f);
                menuButtonRect.anchoredPosition = new Vector2(20f + leftInset, -(16f + topInset));
            }
            if (topCornerStripRect != null)
                topCornerStripRect.anchoredPosition = new Vector2(menuButtonRect != null ? (78f + leftInset) : (20f + leftInset), -(18f + topInset));
            if (stationLabelRect != null)
                stationLabelRect.gameObject.SetActive(false);

            if (topBannerRect != null)
            {
                if (topBannerRect.anchorMin.x > 0.1f || topBannerRect.pivot.x > 0.1f)
                    RestyleObjectiveGuideBanner();
                topBannerRect.anchoredPosition = new Vector2(20f + leftInset, -(topInset + 69f));
                if (topBannerRect.sizeDelta.x > 360f)
                    topBannerRect.sizeDelta = new Vector2(360f, 32f);
            }

            // U-04: Left-side floating joystick capture zone (left 40% width, lower 78% height) + 20:9 thumb comfort zone.
            if (floatingJoystickZone != null)
            {
                RectTransform fzRt = floatingJoystickZone.GetComponent<RectTransform>();
                if (fzRt != null)
                {
                    fzRt.anchorMin = Vector2.zero;
                    fzRt.anchorMax = new Vector2(0.40f, 0.78f);
                    fzRt.offsetMin = Vector2.zero;
                    fzRt.offsetMax = Vector2.zero;
                }
            }
            if (virtualJoystickRect != null)
            {
                virtualJoystickRect.sizeDelta = new Vector2(140f, 140f);
                if (virtualJoystick != null) virtualJoystick.handleRange = 46f;
                if (virtualJoystick == null || !virtualJoystick.IsFloating)
                    virtualJoystickRect.anchoredPosition = new Vector2(210f + leftInset, 175f + bottomInset);
            }
            if (!_rightThumbLayoutApplied)
                LayoutRightThumbActionColumn();

            // U-01: v26 right-thumb natural rest column (A/B/C at rightInset+48, Y=180+bottomInset; Slot D 32px left of A).
            if (bottomActionBarRect != null)
                bottomActionBarRect.anchoredPosition = new Vector2(-(48f + rightInset), 180f + bottomInset);
            if (_dropButtonRect != null)
                _dropButtonRect.anchoredPosition = new Vector2(-(48f + 208f + 32f + rightInset), 180f + bottomInset);
            if (relicActionBarRect != null)
                relicActionBarRect.anchoredPosition = new Vector2(-(48f + 208f + 32f + rightInset), 288f + bottomInset);

            // Toast sits at bottom-center above gesture bar so it NEVER blocks the 3D probability board or west-wall lottery board.
            if (toastText != null)
            {
                RectTransform toastRt = toastText.GetComponent<RectTransform>();
                if (toastRt != null)
                {
                    toastRt.anchorMin = new Vector2(0.5f, 0f);
                    toastRt.anchorMax = new Vector2(0.5f, 0f);
                    toastRt.pivot = new Vector2(0.5f, 0f);
                    toastRt.anchoredPosition = new Vector2(0f, 36f + bottomInset);
                    toastRt.sizeDelta = new Vector2(Mathf.Min(540f, canvasW - 560f), 40f);
                }
                toastText.fontSize = 20;
                toastText.resizeTextForBestFit = true;
                toastText.resizeTextMinSize = 14;
                toastText.resizeTextMaxSize = 20;
            }

            // Soften the persistent top status strip.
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

        /// <summary>
        /// Queries WeChat top-right capsule bottom clearance (in canvas logical px from top edge)
        /// plus safe-area insets so overlays like DragonIntroDialogueController never collide with the capsule.
        /// </summary>
        public static void GetSafeAreaAndCapsuleClearance(
            float canvasW,
            float canvasH,
            out float leftInset,
            out float rightInset,
            out float topInset,
            out float bottomInset,
            out float capsuleRightClearance,
            out float capsuleBottomClearance)
        {
            int sw = Screen.width;
            int sh = Screen.height;
            leftInset = rightInset = topInset = bottomInset = 0f;
            if (sw > 0 && sh > 0)
            {
                Rect sa = Screen.safeArea;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
                Rect wxSa;
                if (TryGetWeChatSafeArea(out wxSa)) sa = wxSa;
#endif
                leftInset = Mathf.Max(0f, sa.xMin / sw * canvasW);
                rightInset = Mathf.Max(0f, (sw - sa.xMax) / sw * canvasW);
                topInset = Mathf.Max(0f, (sh - sa.yMax) / sh * canvasH);
                bottomInset = Mathf.Max(0f, sa.yMin / sh * canvasH);
            }
            capsuleRightClearance = QueryWeChatCapsuleRightClearance(canvasW);
            capsuleBottomClearance = QueryWeChatCapsuleBottomClearance(canvasH);
        }

        private static float QueryWeChatCapsuleBottomClearance(float canvasH)
        {
            // Reserve 88px capsule band even in Editor so top-right controls never overlap WeChat capsule on device.
            float fallback = 88f;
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
                        double bottom = ReadNumericMember(menuRect, "bottom");
                        double winH = ReadNumericMember(sysInfo, "windowHeight");
                        if (winH > 100.0 && bottom > 0.0 && bottom < winH)
                        {
                            float occupiedTop = (float)(bottom / winH) * canvasH;
                            return Mathf.Max(fallback, occupiedTop + 12f);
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

        private static float QueryWeChatCapsuleRightClearance(float canvasW)
        {
#if WEIXINMINIGAME && !UNITY_EDITOR
            float fallback = 188f;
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
            return fallback;
#else
            return 0f;
#endif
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
                crosshairRect.sizeDelta = hasAim ? new Vector2(16f, 16f) : new Vector2(7f, 7f);
                crosshairRect.localScale = Vector3.one;
            }
            if (crosshairImage != null)
            {
                if (hasAim && crosshairRingSprite != null)
                    crosshairImage.sprite = crosshairRingSprite;
                else if (crosshairDotSprite != null)
                    crosshairImage.sprite = crosshairDotSprite;

                crosshairImage.color = hasAim
                    ? new Color(1.0f, 0.84f, 0.44f, 0.92f)
                    : new Color(1.0f, 0.97f, 0.88f, 0.68f);
            }
            if (aimPromptRoot != null && aimPromptText != null)
            {
                string hoverTag = hasAim ? BuildHoverPromptLabel(aimed, engine) : string.Empty;
                bool showPrompt = hasAim && !string.IsNullOrEmpty(hoverTag);
                aimPromptRoot.SetActive(showPrompt);
                if (showPrompt && topBannerRect != null && topBannerRect.gameObject.activeSelf)
                    topBannerRect.gameObject.SetActive(false);
                if (showPrompt)
                {
                    aimPromptText.supportRichText = true;
                    aimPromptText.horizontalOverflow = HorizontalWrapMode.Wrap;
                    aimPromptText.verticalOverflow = VerticalWrapMode.Overflow;
                    aimPromptText.alignment = TextAnchor.MiddleCenter;
                    aimPromptText.lineSpacing = 1.18f;
                    aimPromptText.fontSize = 15;
                    aimPromptText.text = hoverTag;
                    RepositionAimPromptForThumbColumn(false);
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
            // v28: permanently hide the bulky bottom 600x150 RelicInspectCard; AimPromptPill + 3D tap handles starter relics directly.
            if (relicInspectCard != null && relicInspectCard.activeSelf)
                relicInspectCard.SetActive(false);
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
            if (toastText == null || IsAnyCutscenePlaying()) return;
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            _toastTimer = 2.2f;
        }

        private string BuildHoverPromptLabel(WorkshopInteractable aimed, ForgeEngine engine)
        {
            if (aimed == null) return string.Empty;
            bool visiting = _controller != null && _controller.IsVisitingTeammate;
            string owner = visiting && !string.IsNullOrEmpty(_controller.VisitingOwnerName) ? _controller.VisitingOwnerName : "队友";
            SwordCarryLocation loc = _controller != null ? _controller.SwordLocation : SwordCarryLocation.OnSwordRack;
            var sw = engine != null ? engine.GetSelectedSword() : null;
            bool needStarter = engine != null && engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0;

            if (aimed.kind == InteractableKind.WorkshopDoor)
            {
                if (visiting) return "工坊大门 · 推门回家 / 去别家串门";
                bool inRoom = _controller != null && _controller.CoopBridge != null && _controller.CoopBridge.IsInRoom;
                return inRoom ? "工坊大门 · 推门去队友工坊串门" : "工坊大门 · 打开多人串门联机";
            }

            if (visiting)
            {
                switch (aimed.kind)
                {
                    case InteractableKind.SwordRack:
                        return $"{owner}的剑架 · 顺走这把剑";
                    case InteractableKind.FloorSword:
                        return string.IsNullOrEmpty(aimed.displayName)
                            ? $"{owner}地上 · 顺走这把剑"
                            : $"{aimed.displayName} · 顺走这把剑";
                    case InteractableKind.Anvil:
                        return (loc == SwordCarryLocation.OnAnvil && sw != null && !sw.OnAltar)
                            ? $"{owner}的铁砧 · 顺走铁砧上的剑"
                            : $"{owner}的铁砧 · 仅查看";
                    case InteractableKind.DragonAltar:
                        return (engine != null && engine.State != null && engine.State.Swords.Exists(s => s != null && s.OnAltar))
                            ? $"{owner}的贡台 · 顺走贡台上的剑"
                            : $"{owner}的贡台 · 仅查看";
                    case InteractableKind.TributeBell:
                        return $"{owner}的纳贡金钟 · 需回自己工坊敲钟";
                    case InteractableKind.StarterRelic:
                        return needStarter ? $"{BuildStarterRelicHover(aimed)}\n（{owner}的遗物 · 仅查看）" : string.Empty;
                    case InteractableKind.VendingSlot:
                        return $"{BuildVendingSlotHover(aimed, engine)}\n（{owner}的遗物 · 仅查看）";
                    case InteractableKind.GhostOffer:
                        return $"{BuildGhostOfferHover(aimed, engine)}\n（{owner}的商品 · 仅查看）";
                    default:
                        if (aimed.kind == EquippedRelicSlotKind)
                            return $"{BuildEquippedRelicHover(aimed, engine)}\n（{owner}的遗物 · 仅查看）";
                        return $"{owner}的设施 · 仅查看不可动";
                }
            }

            switch (aimed.kind)
            {
                case InteractableKind.StarterRelic:
                    if (!needStarter) return string.Empty;
                    return BuildStarterRelicHover(aimed);
                case InteractableKind.SwordRack:
                    return loc == SwordCarryLocation.InPlayerHand ? "剑架 · 放回剑" : "剑架 · 拿起剑";
                case InteractableKind.Anvil:
                    if (loc == SwordCarryLocation.InPlayerHand) return "铁砧 · 放上剑";
                    if (loc == SwordCarryLocation.OnAnvil) return "铁砧 · 挥锤锻造";
                    return "铁砧 · 先拿起剑";
                case InteractableKind.Furnace:
                    if (sw != null && sw.Preheated) return "熔炉 · 已完成预热";
                    return "熔炉 · 熔炉加热";
                case InteractableKind.VendingInsert:
                    return loc == SwordCarryLocation.InPlayerHand ? "遗物售卖机 · 投入剑" : "遗物售卖机 · 拿剑投入换币";
                case InteractableKind.VendingReroll:
                    return $"刷新遗物 · {engine.GetRerollCost()} G";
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
                {
                    if (_controller != null && _controller.CoopBridge != null && _controller.CoopBridge.RequiresMultiBellSync)
                        return _controller.CoopBridge.LocalBellReady ? "纳贡金钟 · 已就绪（点击取消）" : "纳贡金钟 · 敲钟等待全员";
                    return "纳贡金钟 · 敲钟";
                }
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

        private static string GetRarityTagRich(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Legendary: return "<color=#fbbf24><b>【传说】</b></color>";
                case RelicRarity.Rare: return "<color=#60a5fa><b>【稀有】</b></color>";
                default: return "<color=#e5e7eb><b>【普通】</b></color>";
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
            if (slot.Bought) return $"{GetRarityTagRich(def.Rarity)}{def.Name} · 已售罄";
            string desc = !string.IsNullOrEmpty(def.ShortDesc) ? def.ShortDesc : def.Description;
            return $"{GetRarityTagRich(def.Rarity)}{def.Name} · {def.CostSwords} 剑币（余 {engine.State.VendingSwordCoins}）\n{desc}";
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
            string desc = string.IsNullOrEmpty(def.Description) ? def.ShortDesc : def.Description;
            RelicDef pendingNew = _controller.GetPendingReplaceRelicDef();
            if (pendingNew != null)
            {
                return $"<color=#fbbf24><b>【点击替换】</b></color>{def.Name} → {pendingNew.Name}\n{desc}";
            }
            return $"{GetRarityTagRich(def.Rarity)}{def.Name} · 槽位 #{aimed.slotIndex + 1}/{max}\n{desc}";
        }

        private string BuildStarterRelicHover(WorkshopInteractable aimed)
        {
            StarterRelicTableStation table = _controller != null && _controller.starterRelicTable != null
                ? _controller.starterRelicTable
                : _cachedStarterTable;
            string id = table != null ? table.GetRelicIdForSlot(aimed.slotIndex) : null;
            RelicDef def = !string.IsNullOrEmpty(id) ? ForgeData.GetRelic(id) : null;
            if (def == null) return "初始遗物 · 拿取遗物";
            string desc = !string.IsNullOrEmpty(def.ShortDesc) ? def.ShortDesc : def.Description;
            return $"{GetRarityTagRich(def.Rarity)}{def.Name} · 免费初始遗物\n{desc}";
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
            return $"<color=#73dcff><b>【幽灵商品】</b></color>{def.Name} · {ForgeData.FormatGold(price)} G（余 {stock}）\n{def.Description}";
        }

        private string ResolveEquippedRelicId(WorkshopInteractable aimed)
        {
            if (aimed == null) return null;
            if (!string.IsNullOrEmpty(aimed.relicId)) return aimed.relicId;
            return _controller != null ? _controller.GetEquippedRelicIdAtSlot(aimed.slotIndex) : null;
        }

        private void Update()
        {
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH || Screen.safeArea != _lastSafeArea)
            {
                ApplySafeArea();
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleAndroidBackButton();
            }

            float udt = Time.unscaledDeltaTime;
            SyncOverlayAndCutsceneHudVisibility();

            if (_toastTimer > 0f)
            {
                _toastTimer -= udt;
                if (_toastTimer <= 0f && toastText != null)
                {
                    toastText.gameObject.SetActive(false);
                }
            }

            // v26: idle fallback banner + approach-hint lifetime.
            EnsureUpdateSubscription();
            TickOnboardingIdle(udt);
            TickApproachHint();
            UpdateFrenzyCountdownStrip();
            UpdateReplaceStrip();

            // Detect activity so the 30s idle banner resets.
            // Skip keyboard axes on WeChat MiniGame — they never fire and avoid useless Input Manager lookups.
            bool moved = Input.touchCount > 0 || Input.GetMouseButton(0) || Input.anyKey;
            if (!moved && !PlatformFeatureFlags.IsWeChatMiniGame)
            {
                moved = Input.GetAxisRaw("Horizontal") != 0f || Input.GetAxisRaw("Vertical") != 0f;
            }
            if (moved)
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
                    $"第{st.Day}天 · {ForgeUiText.FormatGoldCompact(st.Gold)} G · 遗物 {st.Relics.Count}/{relicSlots}";
                cornerInfoText.resizeTextForBestFit = true;
                cornerInfoText.resizeTextMinSize = 11;
                cornerInfoText.resizeTextMaxSize = 16;
            }

            if (stationLabelRect != null)
            {
                stationLabelRect.gameObject.SetActive(false);
            }

            RefreshContextualButtons(engine);
            RefreshRelicInspectCard(engine);
            RefreshModals(engine);
            UpdateFrenzyCountdownStrip();
            UpdateReplaceStrip();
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
            // v28: disable intrusive Day-1 3D beacon, edge arrows, banners, and forced step locks (Steam ForgeTax parity).
            return 0;
        }

        public static bool IsOnboardingDone()
        {
            if (SaveService.GetInt(OnboardingDonePrefsKey, 0) == 1) return true;
            // One-time migrate legacy raw PlayerPrefs written before SaveService routing.
            try
            {
                if (PlayerPrefs.GetInt(OnboardingDonePrefsKey, 0) == 1)
                {
                    SaveService.SetInt(OnboardingDonePrefsKey, 1);
                    return true;
                }
            }
            catch { /* ignore storage errors */ }
            return false;
        }

        public static void MarkOnboardingDone()
        {
            SaveService.SetInt(OnboardingDonePrefsKey, 1);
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
                        _edgeDiamondLabel.text = side < 0f ? "向左" : "向右";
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

        /// <summary>v28/v30: single authoritative multi-line AimPromptPill placement directly beneath the center dot.</summary>
        public void RepositionAimPromptForThumbColumn(bool buttonsVisible)
        {
            if (aimPromptRoot == null) return;
            RectTransform rt = aimPromptRoot.GetComponent<RectTransform>();
            if (rt == null) return;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -24f);
            float width = 260f;
            float height = 34f;
            if (aimPromptText != null)
            {
                bool hasNewline = !string.IsNullOrEmpty(aimPromptText.text) && aimPromptText.text.Contains("\n");
                float prefW = aimPromptText.preferredWidth + 28f;
                width = hasNewline ? Mathf.Clamp(prefW, 280f, 520f) : Mathf.Clamp(prefW, 140f, 440f);
                rt.sizeDelta = new Vector2(width, height);
                // Measure wrapped height with explicit width via TextGenerator
                TextGenerationSettings settings = aimPromptText.GetGenerationSettings(new Vector2(width - 24f, 0f));
                float genH = aimPromptText.cachedTextGeneratorForLayout.GetPreferredHeight(aimPromptText.text, settings) / aimPromptText.pixelsPerUnit;
                height = Mathf.Clamp(Mathf.Max(genH, aimPromptText.preferredHeight) + 16f, 34f, 132f);
            }
            rt.sizeDelta = new Vector2(width, height);
        }

        private void RefreshContextualButtons(ForgeEngine engine)
        {
            var st = engine.State;
            var sw = engine.GetSelectedSword();
            bool needStarter = st.StarterRelicChoices != null && st.StarterRelicChoices.Count > 0;
            bool blocking = (_controller != null && _controller.HasBlockingModalOpen()) || IsAnyCutscenePlaying();
            _primaryActsAsDrop = false;
            bool canDropHeld = !blocking && !IsMainMenuOrCodexOpen
                && ((_controller != null && _controller.CanDropHeldSword) || _dropButtonVisible);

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

            bool visiting = _controller != null && _controller.IsVisitingTeammate;
            if (hasTarget)
            {
                SwordCarryLocation loc = _controller != null ? _controller.SwordLocation : SwordCarryLocation.OnSwordRack;
                if (_activeContextTarget.kind == InteractableKind.WorkshopDoor)
                {
                    bool inRoom = _controller != null && _controller.CoopBridge != null && _controller.CoopBridge.IsInRoom;
                    string doorLabel = visiting ? "推门回家 / 串门" : (inRoom ? "推门串门" : "多人联机");
                    SetActionBtn(primaryActionButton, primaryActionLabel, doorLabel, true);
                }
                else if (visiting)
                {
                    switch (_activeContextTarget.kind)
                    {
                        case InteractableKind.SwordRack:
                        {
                            int rackCount = 0;
                            if (st.Swords != null)
                            {
                                for (int i = 0; i < st.Swords.Count; i++)
                                {
                                    Sword s = st.Swords[i];
                                    if (s == null || s.OnAltar) continue;
                                    if (_controller != null && _controller.IsSwordOnFloor(s.Id)) continue;
                                    if (loc == SwordCarryLocation.OnAnvil && sw != null && s.Id == sw.Id) continue;
                                    rackCount++;
                                }
                            }
                            SetActionBtn(primaryActionButton, primaryActionLabel, rackCount > 0 ? "顺走这把剑" : "剑架已空", rackCount > 0);
                            break;
                        }
                        case InteractableKind.FloorSword:
                            SetActionBtn(primaryActionButton, primaryActionLabel, "顺走这把剑", true);
                            break;
                        case InteractableKind.Anvil:
                            SetActionBtn(primaryActionButton, primaryActionLabel,
                                (loc == SwordCarryLocation.OnAnvil && sw != null && !sw.OnAltar) ? "顺走铁砧剑" : "队友的铁砧",
                                loc == SwordCarryLocation.OnAnvil && sw != null && !sw.OnAltar);
                            break;
                        case InteractableKind.DragonAltar:
                        {
                            int altarCnt = engine.GetAltarSummary().AltarCount;
                            SetActionBtn(primaryActionButton, primaryActionLabel,
                                altarCnt > 0 ? "顺走贡台剑" : "队友的贡台",
                                altarCnt > 0);
                            break;
                        }
                        case InteractableKind.TributeBell:
                            SetActionBtn(primaryActionButton, primaryActionLabel, "回自家敲钟", false);
                            break;
                        default:
                            SetActionBtn(primaryActionButton, primaryActionLabel, "仅可查看", false);
                            break;
                    }
                }
                else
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
                        if (loc == SwordCarryLocation.InPlayerHand)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "放上铁砧", sw != null);
                        }
                        else if (loc == SwordCarryLocation.OnAnvil)
                        {
                            string forgeLabel = engine.IsFrenzyActiveOn(sw) ? "入神·连续锻造！" : "挥锤锻造";
                            SetActionBtn(primaryActionButton, primaryActionLabel, forgeLabel, sw != null && !sw.OnAltar);
                            bool focused = _controller != null && _controller.cameraRig != null && _controller.cameraRig.IsStationFocused;
                            SetActionBtn(secondaryActionButton, secondaryActionLabel, focused ? "拿起剑离开" : "拿起剑", sw != null);
                            int clocks = engine.GetItemCount("regret_clock");
                            if (clocks > 0)
                            {
                                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"发条回溯 ({clocks})", true);
                            }
                            else if (focused)
                            {
                                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "放下并离开", true);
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
                    {
                        int rackCount = 0;
                        if (st.Swords != null)
                        {
                            for (int i = 0; i < st.Swords.Count; i++)
                            {
                                Sword s = st.Swords[i];
                                if (s == null || s.OnAltar) continue;
                                if (_controller != null && _controller.IsSwordOnFloor(s.Id)) continue;
                                if ((loc == SwordCarryLocation.InPlayerHand || loc == SwordCarryLocation.OnAnvil) && sw != null && s.Id == sw.Id) continue;
                                rackCount++;
                            }
                        }
                        if (loc == SwordCarryLocation.InPlayerHand)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "放回剑架", true);
                            if (st.Swords.Count > 1 && sw != null)
                            {
                                SetActionBtn(secondaryActionButton, secondaryActionLabel, $"切换剑 (+{sw.Level})", true);
                            }
                        }
                        else if (loc == SwordCarryLocation.OnAnvil)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, "先取回铁砧上的剑", false);
                        }
                        else
                        {
                            if (rackCount > 0)
                            {
                                SetActionBtn(primaryActionButton, primaryActionLabel, "拿起剑", true);
                                if (rackCount > 1)
                                {
                                    SetActionBtn(secondaryActionButton, secondaryActionLabel, "切换剑", true);
                                }
                            }
                            else
                            {
                                SetActionBtn(primaryActionButton, primaryActionLabel, "剑架已空", false);
                            }
                        }
                        break;
                    }

                    case InteractableKind.VendingSlot:
                    case InteractableKind.VendingInsert:
                    case InteractableKind.VendingReroll:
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
                        int altarCount = engine.GetAltarSummary().AltarCount;
                        if (loc == SwordCarryLocation.InPlayerHand)
                        {
                            // v26: while holding a sword, only show 放上贡台 — 敲钟 appears after the sword is placed.
                            SetActionBtn(primaryActionButton, primaryActionLabel, "放上贡台", sw != null);
                        }
                        else
                        {
                            string bellLabel = "敲钟";
                            if (_controller != null && _controller.CoopBridge != null && _controller.CoopBridge.RequiresMultiBellSync)
                            {
                                bellLabel = _controller.CoopBridge.LocalBellReady ? "取消敲钟等待" : "敲钟就绪";
                            }
                            SetActionBtn(primaryActionButton, primaryActionLabel, bellLabel, true);
                            SetActionBtn(secondaryActionButton, secondaryActionLabel,
                                altarCount > 0 ? $"取回剑 ({altarCount})" : "请先手持剑",
                                altarCount > 0);
                        }
                        if (st.DragonRage > 0 && !st.AdRageForgiveUsedInRun && _controller != null && _controller.CanUseRewardedAds)
                        {
                            SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"消怒广告 ({st.DragonRage}/3)", true);
                        }
                        break;
                    }

                    case InteractableKind.FloorSword:
                        SetActionBtn(primaryActionButton, primaryActionLabel, ForgeUiText.PickUpFloorSword, true);
                        break;

                    case EquippedRelicSlotKind:
                    {
                        ClearPendingDiscardIfNeeded(_activeContextTarget);
                        string eqId = ResolveEquippedRelicId(_activeContextTarget);
                        RelicDef pendingNew = _controller != null ? _controller.GetPendingReplaceRelicDef() : null;
                        if (pendingNew != null && !string.IsNullOrEmpty(eqId))
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, $"替换为「{pendingNew.Name}」", true);
                            SetActionBtn(secondaryActionButton, secondaryActionLabel, "取消替换", true);
                        }
                        else if (!string.IsNullOrEmpty(eqId))
                        {
                            bool armed = _pendingDiscardRelicId == eqId && Time.unscaledTime <= _pendingDiscardUntil;
                            SetActionBtn(primaryActionButton, primaryActionLabel, armed ? "确认丢弃？" : "丢弃此遗物", true);
                        }
                        break;
                    }

                    default:
                        break;
                }
            }

            // Relic active buttons only appear near Anvil / DragonAltar when owned (never while visiting)
            bool nearAnvil = !visiting && hasTarget && _activeContextTarget.kind == InteractableKind.Anvil;
            bool nearAltar = !visiting && hasTarget && (_activeContextTarget.kind == InteractableKind.DragonAltar || _activeContextTarget.kind == InteractableKind.TributeBell);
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

            bool hasStationPrimary = primaryActionButton != null && primaryActionButton.gameObject.activeSelf;
            bool showDropInSlotD = false;
            string dropLabel = visiting ? "留在对方地上" : ForgeUiText.DropToFloor;
            if (canDropHeld && (!hasTarget || !hasStationPrimary))
            {
                if (bottomActionBarRect != null)
                    bottomActionBarRect.gameObject.SetActive(true);
                SetActionBtn(primaryActionButton, primaryActionLabel, dropLabel, true);
                _primaryActsAsDrop = true;
            }
            else if (canDropHeld && hasTarget && hasStationPrimary)
            {
                // U-01 v26 Slot D: show 「丢到地上」 (160x88) 32px to the left of Slot A
                showDropInSlotD = true;
                if (_dropButton != null)
                {
                    Text dropBtnText = _dropButton.GetComponentInChildren<Text>(true);
                    if (dropBtnText != null && dropBtnText.text != dropLabel) dropBtnText.text = dropLabel;
                }
            }
            else if (!hasTarget && bottomActionBarRect != null)
            {
                bottomActionBarRect.gameObject.SetActive(false);
            }

            if (_dropButton != null && _dropButton.gameObject.activeSelf != showDropInSlotD)
                _dropButton.gameObject.SetActive(showDropInSlotD);

            bool anyThumbBtn = bottomActionBarRect != null && bottomActionBarRect.gameObject.activeSelf;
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
                bool isThisPending = _controller != null && aimed != null && _controller.PendingReplaceVendingSlot == aimed.slotIndex;
                string buyLabel = isThisPending
                    ? "取消替换"
                    : (slotsFull && occupies
                        ? $"选旧遗物替换 ({shopDef.CostSwords} 币)"
                        : ForgeUiText.FormatRedeemNamed(shopDef.Name, shopDef.CostSwords));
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
            else if (aimed != null && aimed.kind == InteractableKind.VendingReroll)
            {
                SetActionBtn(primaryActionButton, primaryActionLabel,
                    ForgeUiText.FormatRefreshContext(rerollCost, freeVoucher),
                    freeVoucher || st.Gold >= rerollCost);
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
            if (_controller == null) return;
            if (_primaryActsAsDrop)
            {
                DropRequested?.Invoke();
                return;
            }
            if (_activeContextTarget == null) return;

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

            if (_activeContextTarget.kind == InteractableKind.WorkshopDoor || _controller.IsVisitingTeammate)
            {
                _controller.InteractWith(_activeContextTarget);
                return;
            }

            if (_activeContextTarget.kind == EquippedRelicSlotKind)
            {
                string eqId = ResolveEquippedRelicId(_activeContextTarget);
                if (string.IsNullOrEmpty(eqId)) return;
                if (_controller.IsPendingRelicReplace)
                {
                    _controller.InteractWith(_activeContextTarget);
                    return;
                }
                if (_pendingDiscardRelicId == eqId && Time.unscaledTime <= _pendingDiscardUntil)
                {
                    _pendingDiscardRelicId = null;
                    _controller.OnDiscardEquippedRelicClicked(eqId);
                }
                else
                {
                    _pendingDiscardRelicId = eqId;
                    _pendingDiscardUntil = Time.unscaledTime + 3.5f;
                    ShowToast("再次点击确认丢弃此遗物");
                    RefreshContextualButtons(_controller.Engine);
                }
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
                case InteractableKind.VendingReroll:
                    _controller.OnRerollRelicsClicked();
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
            if (_controller == null || _activeContextTarget == null || _controller.IsVisitingTeammate) return;
            SwordCarryLocation loc = _controller.SwordLocation;

            if (_activeContextTarget.kind == EquippedRelicSlotKind)
            {
                if (_controller.IsPendingRelicReplace)
                {
                    _controller.CancelPendingRelicReplace(true);
                }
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
                    else _controller.OnPickUpSwordFromAltar();
                    break;
            }
        }

        private void OnTertiaryAction()
        {
            if (_controller == null || _activeContextTarget == null || _controller.IsVisitingTeammate) return;
            switch (_activeContextTarget.kind)
            {
                case InteractableKind.Anvil:
                    if (_controller.Engine.GetItemCount("regret_clock") > 0)
                        _controller.OnUseRegretClockClicked();
                    else if (_controller.cameraRig != null && _controller.cameraRig.IsStationFocused)
                        _controller.ExitAnvilFocusLeavingSword();
                    break;
                case InteractableKind.VendingSlot:
                case InteractableKind.VendingInsert:
                case InteractableKind.VendingReroll:
                    _controller.OnRerollRelicsClicked();
                    break;
                case InteractableKind.DragonAltar:
                case InteractableKind.TributeBell:
                    if (_controller.CanUseRewardedAds) _controller.OnForgiveRageWithAdClicked();
                    break;
            }
        }

        private void HandleAndroidBackButton()
        {
            if (CoopHudOverlay.Instance != null && CoopHudOverlay.Instance.IsVisitModalOpen)
            {
                CoopHudOverlay.Instance.CloseVisitDoorModal();
                return;
            }
            if (_coopLobbyOverlay != null && _coopLobbyOverlay.IsOpen)
            {
                _coopLobbyOverlay.Hide();
                return;
            }
            if (_complianceOverlay != null && _complianceOverlay.IsOpen)
            {
                _complianceOverlay.Hide();
                return;
            }
            if (_codexOverlay != null && _codexOverlay.IsOpen)
            {
                _codexOverlay.Hide();
                return;
            }
            if (_relicCodexOverlay != null && _relicCodexOverlay.IsOpen)
            {
                _relicCodexOverlay.Hide();
                return;
            }
            if (_settingsOverlay != null && _settingsOverlay.IsOpen)
            {
                _settingsOverlay.Hide();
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
            else if (st.GameOver && !st.AdRageForgiveUsedInRun && _controller.CanUseRewardedAds)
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
                        endRunPrimaryLabel.text = (!st.AdRageForgiveUsedInRun && _controller != null && _controller.CanUseRewardedAds) ? "看广告：平息巨龙怒火，复活本局（限 1 次）" : "重新开始";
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
            SyncOverlayAndCutsceneHudVisibility();
        }
    }
}
