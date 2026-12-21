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
    /// Enables press-and-hold auto-hammering on the primary forge touch button (via UGUI EventSystem).
    /// </summary>
    public sealed class HoldStrikeTrigger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action OnHoldStart;
        public Action OnHoldEnd;
        public Func<bool> CanHold;
        private bool _holding;
        private bool _holdStartedThisPress;

        public bool ConsumeHoldStarted()
        {
            bool v = _holdStartedThisPress;
            _holdStartedThisPress = false;
            return v;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _holdStartedThisPress = false;
            if (CanHold == null || !CanHold()) return;
            _holding = true;
            _holdStartedThisPress = true;
            OnHoldStart?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => EndHold();
        public void OnPointerExit(PointerEventData eventData) => EndHold();
        private void OnDisable() => EndHold();

        private void EndHold()
        {
            if (!_holding) return;
            _holding = false;
            OnHoldEnd?.Invoke();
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
        public Text toastText;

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

        public bool IsGhostModalOpen => _ghostModalOpen;

        private ForgeGameController _controller;
        private WorkshopStation _currentStation;
        private WorkshopInteractable _aimedInteractable;
        private WorkshopInteractable _proximityInteractable;
        private WorkshopInteractable _activeContextTarget;
        private float _toastTimer;
        private bool _ghostModalOpen;
        private bool _primaryHoldWired;
        private int _lastScreenW;
        private int _lastScreenH;

        private void Start()
        {
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
            ApplySafeArea();
        }

        public void Bind(ForgeGameController controller)
        {
            _controller = controller;
            ForgeFontProvider.ApplyFontToHierarchy(gameObject, true);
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
                    && !_controller.NeedsStarterRelicChoice()
                    && !_controller.HasBlockingModalOpen();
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

            if (topCornerStripRect != null)
                topCornerStripRect.anchoredPosition = new Vector2(24f + leftInset, -(18f + topInset));
            if (stationLabelRect != null)
                stationLabelRect.gameObject.SetActive(false); // Keep top-right 100% clear for WeChat capsule
            if (topBannerRect != null)
                topBannerRect.anchoredPosition = new Vector2(0f, -(14f + topInset));
            if (virtualJoystickRect != null)
                if (virtualJoystick == null || !virtualJoystick.IsFloating)
                    virtualJoystickRect.anchoredPosition = new Vector2(210f + leftInset, 175f + bottomInset);
            if (bottomActionBarRect != null)
                bottomActionBarRect.anchoredPosition = new Vector2(-(22f + rightInset), 22f + bottomInset);
            if (relicActionBarRect != null)
                relicActionBarRect.anchoredPosition = new Vector2(-(22f + rightInset), 104f + bottomInset);
        }

        /// <summary>
        /// Reads WeChat window safeArea (logical px, origin top-left) and converts to a Unity Screen.safeArea-style
        /// rect (pixels, origin bottom-left). Returns false if unavailable.
        /// </summary>
        private static bool TryGetWeChatSafeArea(out Rect result)
        {
            result = Screen.safeArea;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            try
            {
                Type wxType = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX, Assembly-CSharp");
                if (wxType == null) return false;
                object info = null;
                MethodInfo getWindow = wxType.GetMethod("GetWindowInfo", BindingFlags.Public | BindingFlags.Static);
                if (getWindow != null)
                {
                    try { info = getWindow.Invoke(null, null); } catch { info = null; }
                }
                if (info == null)
                {
                    MethodInfo getSys = wxType.GetMethod("GetSystemInfoSync", BindingFlags.Public | BindingFlags.Static);
                    if (getSys != null) info = getSys.Invoke(null, null);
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
                Type wxType = Type.GetType("WeChatWASM.WX, Wx") ?? Type.GetType("WeChatWASM.WX, Assembly-CSharp");
                if (wxType != null)
                {
                    MethodInfo getMenu = wxType.GetMethod("GetMenuButtonBoundingClientRect", BindingFlags.Public | BindingFlags.Static);
                    MethodInfo getSys = wxType.GetMethod("GetSystemInfoSync", BindingFlags.Public | BindingFlags.Static);
                    if (getMenu != null && getSys != null)
                    {
                        object menuRect = getMenu.Invoke(null, null);
                        object sysInfo = getSys.Invoke(null, null);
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
            }
            catch
            {
                // Fall back to safe static clearance.
            }
#endif
            return fallback;
        }

#if WEIXINMINIGAME && !UNITY_EDITOR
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
            if (crosshairRect != null)
            {
                crosshairRect.localScale = hasAim ? Vector3.one * 1.45f : Vector3.one;
            }
            if (crosshairImage != null)
            {
                crosshairImage.color = hasAim
                    ? new Color(1.0f, 0.88f, 0.46f, 0.95f)
                    : new Color(1.0f, 1.0f, 1.0f, 0.55f);
            }
            if (aimPromptRoot != null && aimPromptText != null)
            {
                aimPromptRoot.SetActive(hasAim);
                if (hasAim)
                {
                    aimPromptText.text = !string.IsNullOrEmpty(aimed.actionHint) ? aimed.actionHint : aimed.displayName;
                }
            }

            if (engine != null)
            {
                RefreshContextualButtons(engine);
                RefreshRelicInspectCard(engine);
            }
        }

        private void RefreshRelicInspectCard(ForgeEngine engine)
        {
            if (relicInspectCard == null) return;
            bool blocking = _controller != null && _controller.HasBlockingModalOpen();
            WorkshopInteractable target = _activeContextTarget;
            bool needStarter = engine != null && engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0;
            bool show = !blocking && needStarter && target != null && target.kind == InteractableKind.StarterRelic;
            RelicDef def = null;
            if (show)
            {
                StarterRelicTableStation table = _controller != null && _controller.starterRelicTable != null ? _controller.starterRelicTable : UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>(true);
                string id = table != null ? table.GetRelicIdForSlot(target.slotIndex) : null;
                def = !string.IsNullOrEmpty(id) ? ForgeData.GetRelic(id) : null;
                if (def == null) show = false;
            }
            if (relicInspectCard.activeSelf != show) relicInspectCard.SetActive(show);
            // Hide the top guide banner while the bottom 2D relic inspect card is open.
            if (starterHintBanner != null && needStarter)
            {
                bool wantBanner = !show;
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
            _ghostModalOpen = !_ghostModalOpen;
            _controller.RefreshAll();
        }

        public void ShowToast(string message)
        {
            if (toastText == null) return;
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            _toastTimer = 2.6f;
        }

        private void Update()
        {
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
            {
                ApplySafeArea();
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f && toastText != null)
                {
                    toastText.gameObject.SetActive(false);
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
                cornerInfoText.text =
                    $"第 {st.Day} 天  |  {ForgeData.FormatGold(st.Gold)} G  ·  遗物 {st.Relics.Count}/{ForgeData.MaxRelicSlots}  ·  怒气 {st.DragonRage}/{ForgeData.MaxDragonRage}";
            }

            if (stationLabelRect != null)
            {
                stationLabelRect.gameObject.SetActive(false);
            }

            if (starterHintBanner != null)
            {
                bool inspectOpen = relicInspectCard != null && relicInspectCard.activeSelf;
                starterHintBanner.SetActive(needStarter && !inspectOpen);
                if (needStarter && starterHintBannerText != null)
                {
                    starterHintBannerText.text = "前往遗物台 · 3选1";
                }
            }

            RefreshContextualButtons(engine);
            RefreshRelicInspectCard(engine);
            RefreshModals(engine);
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
                switch (_activeContextTarget.kind)
                {
                    case InteractableKind.StarterRelic:
                        if (needStarter)
                        {
                            SetActionBtn(primaryActionButton, primaryActionLabel, $"拿取：{_activeContextTarget.displayName}", true);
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
                        else
                        {
                            string forgeLabel = engine.IsFrenzyActiveOn(sw) ? "入神狂敲!" : "打铁锻造";
                            SetActionBtn(primaryActionButton, primaryActionLabel, forgeLabel, sw != null && !sw.OnAltar);
                            if (st.Swords.Count > 1 && sw != null)
                            {
                                SetActionBtn(cycleSwordButton, cycleSwordLabel, $"选剑 (+{sw.Level})", true);
                            }
                            int clocks = engine.GetItemCount("regret_clock");
                            if (clocks > 0)
                            {
                                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"发条回溯 ({clocks})", true);
                            }
                        }
                        break;

                    case InteractableKind.Furnace:
                        SetActionBtn(primaryActionButton, primaryActionLabel, "熔炉预热", sw != null && !sw.OnAltar);
                        break;

                    case InteractableKind.SwordRack:
                        SetActionBtn(primaryActionButton, primaryActionLabel,
                            sw != null ? $"切换剑 (+{sw.Level})" : "查看剑架", st.Swords.Count > 1);
                        break;

                    case InteractableKind.VendingSlot:
                    {
                        int slotIdx = _activeContextTarget.slotIndex;
                        bool valid = slotIdx >= 0 && slotIdx < st.ShopRelics.Count;
                        bool canBuy = valid && !st.ShopRelics[slotIdx].Bought;
                        string buyText = canBuy ? $"购买：{_activeContextTarget.displayName}" : "已售罄";
                        SetActionBtn(primaryActionButton, primaryActionLabel, buyText, canBuy);
                        SetActionBtn(secondaryActionButton, secondaryActionLabel, $"投剑换币 ({st.VendingSwordCoins})", sw != null);
                        SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"刷新 ({engine.GetRerollCost()}G)", true);
                        break;
                    }

                    case InteractableKind.VendingInsert:
                        SetActionBtn(primaryActionButton, primaryActionLabel, $"投剑换币 ({st.VendingSwordCoins})", sw != null);
                        SetActionBtn(secondaryActionButton, secondaryActionLabel, $"刷新 ({engine.GetRerollCost()}G)", true);
                        SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "广告刷新", true);
                        break;

                    case InteractableKind.GhostMerchant:
                        SetActionBtn(primaryActionButton, primaryActionLabel, "黑市交易", st.GhostMerchant.Active);
                        break;

                    case InteractableKind.DragonAltar:
                    case InteractableKind.TributeBell:
                    {
                        bool onAltar = sw != null && sw.OnAltar;
                        SetActionBtn(primaryActionButton, primaryActionLabel, "敲响纳贡钟", !needStarter);
                        SetActionBtn(secondaryActionButton, secondaryActionLabel, onAltar ? "取回纳贡剑" : "放上祭坛", sw != null);
                        if (st.DragonRage > 0 && !st.AdRageForgiveUsedInRun)
                        {
                            SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"消怒广告 ({st.DragonRage}/3)", true);
                        }
                        break;
                    }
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

        private void OnPrimaryAction()
        {
            if (_controller == null || _activeContextTarget == null) return;

            if (_primaryHoldWired && primaryActionButton != null)
            {
                HoldStrikeTrigger hold = primaryActionButton.GetComponent<HoldStrikeTrigger>();
                if (hold != null && hold.ConsumeHoldStarted()) return;
            }

            switch (_activeContextTarget.kind)
            {
                case InteractableKind.StarterRelic:
                case InteractableKind.VendingSlot:
                case InteractableKind.SwordRack:
                case InteractableKind.Furnace:
                case InteractableKind.VendingInsert:
                case InteractableKind.GhostMerchant:
                    _controller.InteractWith(_activeContextTarget);
                    break;
                case InteractableKind.Anvil:
                    _controller.OnStrikeClicked();
                    break;
                case InteractableKind.DragonAltar:
                case InteractableKind.TributeBell:
                    _controller.OnRingBellClicked();
                    break;
            }
        }

        private void OnSecondaryAction()
        {
            if (_controller == null || _activeContextTarget == null) return;
            switch (_activeContextTarget.kind)
            {
                case InteractableKind.VendingSlot:
                    _controller.OnInsertSwordToVendingClicked();
                    break;
                case InteractableKind.VendingInsert:
                    _controller.OnRerollRelicsClicked();
                    break;
                case InteractableKind.DragonAltar:
                case InteractableKind.TributeBell:
                    _controller.OnToggleAltarClicked();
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
                    _controller.OnRerollRelicsClicked();
                    break;
                case InteractableKind.VendingInsert:
                    _controller.OnFreeAdRerollClicked();
                    break;
                case InteractableKind.DragonAltar:
                case InteractableKind.TributeBell:
                    _controller.OnForgiveRageWithAdClicked();
                    break;
            }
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
                shatterRescueText.text = $"+{st.PendingShatter.Level} 剑即将碎裂！\n龙鳞：{engine.GetItemCount("dragon_scale")}  |  悔恨发条：{engine.GetItemCount("regret_clock")}";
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
                        gTxt.text = $"{item.Name} ({ForgeData.FormatGold(price)}G · 余{stock})\n{item.Description}";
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
                bossStatusText.text = $"终局屠龙战\n巨龙 HP：{st.Boss.Hp} / {st.Boss.MaxHp}   |   铁匠 HP：{st.Boss.PlayerHp} / {st.Boss.PlayerMaxHp}\n持剑：+{lv}   |   剩余时间：{st.Boss.TimeLeft:0.0}s";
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
                        endRunPrimaryLabel.text = !st.AdRageForgiveUsedInRun ? "激励视频：巨龙息怒复活（局限1次）" : "重新开始";
                }
            }
        }
    }
}
