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

        /// <summary>True if the current press started a hold (pointer-down already struck); clears the flag.</summary>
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

        public void OnPointerUp(PointerEventData eventData)
        {
            EndHold();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            EndHold();
        }

        private void OnDisable()
        {
            EndHold();
        }

        private void EndHold()
        {
            if (!_holding) return;
            _holding = false;
            OnHoldEnd?.Invoke();
        }
    }

    /// <summary>
    /// Clean mobile-first HUD for the 3D first-person ForgeTax workshop:
    /// - Full-screen TouchLookPad behind all HUD elements (drag to look, tap to interact with 3D world).
    /// - Bottom-left MobileVirtualJoystick for free 3D roaming.
    /// - Subtle center crosshair + compact aim prompt pill when looking at a 3D relic pedestal or station.
    /// - Non-blocking top starter-relic hint banner (NO giant fullscreen black startup modal!).
    /// - Bottom-right contextual mobile touch action buttons (zero PC key hints).
    /// - Full SafeArea + WeChat top-right capsule avoidance.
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

        [Header("Mobile Touch Controls (100% UGUI EventSystem)")]
        public TouchLookPad touchLookPad;
        public MobileVirtualJoystick virtualJoystick;

        [Header("Top & Center HUD")]
        public Text cornerInfoText;
        public Text stationNameText;
        public GameObject starterHintBanner;
        public Text starterHintBannerText;
        public GameObject aimPromptRoot;
        public Text aimPromptText;
        public Text toastText;

        [Header("Bottom-Right Contextual Action Buttons")]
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

                HoldStrikeTrigger hold = primaryActionButton.GetComponent<HoldStrikeTrigger>();
                if (hold == null) hold = primaryActionButton.gameObject.AddComponent<HoldStrikeTrigger>();
                hold.CanHold = () => _controller != null
                    && (_aimedInteractable == null || _aimedInteractable.kind == InteractableKind.Anvil)
                    && _currentStation == WorkshopStation.AnvilAndProbBoard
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
            float leftInset = Mathf.Max(0f, sa.xMin / sw * canvasW);
            float rightInset = Mathf.Max(0f, (sw - sa.xMax) / sw * canvasW);
            float topInset = Mathf.Max(0f, (sh - sa.yMax) / sh * canvasH);
            float bottomInset = Mathf.Max(0f, sa.yMin / sh * canvasH);

            float capsuleRightClearance = QueryWeChatCapsuleRightClearance(canvasW);
            float topRightOffset = Mathf.Max(rightInset + 18f, capsuleRightClearance);

            if (topCornerStripRect != null)
            {
                topCornerStripRect.anchoredPosition = new Vector2(18f + leftInset, -(14f + topInset));
            }
            if (stationLabelRect != null)
            {
                stationLabelRect.anchoredPosition = new Vector2(-topRightOffset, -(14f + topInset));
            }
            if (topBannerRect != null)
            {
                topBannerRect.anchoredPosition = new Vector2(0f, -(64f + topInset));
            }
            if (virtualJoystickRect != null)
            {
                virtualJoystickRect.anchoredPosition = new Vector2(36f + leftInset, 28f + bottomInset);
            }
            if (bottomActionBarRect != null)
            {
                bottomActionBarRect.anchoredPosition = new Vector2(-(22f + rightInset), 22f + bottomInset);
            }
            if (relicActionBarRect != null)
            {
                relicActionBarRect.anchoredPosition = new Vector2(-(22f + rightInset), 108f + bottomInset);
            }
        }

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

        public void SetAimedInteractable(WorkshopInteractable aimed, ForgeEngine engine)
        {
            _aimedInteractable = aimed;
            if (aimPromptRoot != null && aimPromptText != null)
            {
                bool show = aimed != null && _controller != null && !_controller.HasBlockingModalOpen();
                aimPromptRoot.SetActive(show);
                if (show)
                {
                    aimPromptText.text = !string.IsNullOrEmpty(aimed.actionHint) ? aimed.actionHint : aimed.displayName;
                }
            }
            if (engine != null)
            {
                RefreshBottomButtons(engine, _currentStation);
            }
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
            var sw = engine.GetSelectedSword();
            bool needStarter = st.StarterRelicChoices != null && st.StarterRelicChoices.Count > 0;

            if (cornerInfoText != null)
            {
                string mode = st.EndlessMode ? "无尽" : $"契约 {st.Day}/{ForgeData.ContractDays}";
                cornerInfoText.text =
                    $"第 {st.Day} 天 ({mode})  ·  金币 {ForgeData.FormatGold(st.Gold)} G  ·  遗物 {st.Relics.Count}/{ForgeData.MaxRelicSlots}  ·  怒气 {st.DragonRage}/{ForgeData.MaxDragonRage}";
            }

            if (stationNameText != null)
            {
                switch (station)
                {
                    case WorkshopStation.AnvilAndProbBoard: stationNameText.text = "工坊 · 铁砧区"; break;
                    case WorkshopStation.FurnaceAndCalendar: stationNameText.text = "工坊 · 熔炉区"; break;
                    case WorkshopStation.DragonAltarAndBell: stationNameText.text = "工坊 · 巨龙祭坛"; break;
                    default: stationNameText.text = "工坊 · 贩卖机商摊"; break;
                }
            }

            if (starterHintBanner != null)
            {
                starterHintBanner.SetActive(needStarter);
                if (needStarter && starterHintBannerText != null)
                {
                    starterHintBannerText.text = "走向右前方遗物台，点击选择今日免费初始遗物（3选1）";
                }
            }

            if (cycleSwordButton != null && cycleSwordLabel != null)
            {
                cycleSwordButton.gameObject.SetActive(st.Swords.Count > 1);
                if (sw != null)
                {
                    cycleSwordLabel.text = $"选剑 ({st.Swords.Count}把 · +{sw.Level})";
                }
            }

            RefreshBottomButtons(engine, station);
            RefreshModals(engine);
        }

        private void RefreshBottomButtons(ForgeEngine engine, WorkshopStation station)
        {
            var st = engine.State;
            var sw = engine.GetSelectedSword();
            bool needStarter = st.StarterRelicChoices != null && st.StarterRelicChoices.Count > 0;

            if (_aimedInteractable != null && _aimedInteractable.kind == InteractableKind.StarterRelic && needStarter)
            {
                SetActionBtn(primaryActionButton, primaryActionLabel, $"拿取：{_aimedInteractable.displayName}", true);
                SetActionBtn(secondaryActionButton, secondaryActionLabel, "摇杆自由走动", false);
                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "划屏看四周", false);
            }
            else if (_aimedInteractable != null && _aimedInteractable.kind == InteractableKind.VendingSlot)
            {
                int slotIdx = _aimedInteractable.slotIndex;
                bool canBuy = slotIdx >= 0 && slotIdx < st.ShopRelics.Count && !st.ShopRelics[slotIdx].Bought;
                SetActionBtn(primaryActionButton, primaryActionLabel, canBuy ? $"购买货架{slotIdx + 1}" : "已售罄", canBuy);
                SetActionBtn(secondaryActionButton, secondaryActionLabel, $"投剑换币 ({st.VendingSwordCoins})", sw != null);
                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"刷新 ({engine.GetRerollCost()}G)", true);
            }
            else if (station == WorkshopStation.AnvilAndProbBoard)
            {
                string frenzyTag = engine.IsFrenzyActiveOn(sw) ? "入神狂敲!" : "锻造 · 长按连打";
                SetActionBtn(primaryActionButton, primaryActionLabel, needStarter ? "先选初始遗物" : frenzyTag, sw != null && !sw.OnAltar && !needStarter);
                SetActionBtn(secondaryActionButton, secondaryActionLabel, "熔炉预热", sw != null && !sw.OnAltar);
                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"发条回溯 ({engine.GetItemCount("regret_clock")})", engine.GetItemCount("regret_clock") > 0);
            }
            else if (station == WorkshopStation.FurnaceAndCalendar)
            {
                SetActionBtn(primaryActionButton, primaryActionLabel, "熔炉预热", sw != null && !sw.OnAltar);
                SetActionBtn(secondaryActionButton, secondaryActionLabel, $"发条回溯 ({engine.GetItemCount("regret_clock")})", engine.GetItemCount("regret_clock") > 0);
                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "锻造一锤", sw != null && !sw.OnAltar && !needStarter);
            }
            else if (station == WorkshopStation.DragonAltarAndBell)
            {
                bool onAltar = sw != null && sw.OnAltar;
                SetActionBtn(primaryActionButton, primaryActionLabel, "敲钟交税", !needStarter);
                SetActionBtn(secondaryActionButton, secondaryActionLabel, onAltar ? "从祭坛取回" : "放上祭坛", sw != null);
                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"消怒广告 ({st.DragonRage}/3)", st.DragonRage > 0 && !st.AdRageForgiveUsedInRun);
            }
            else
            {
                SetActionBtn(primaryActionButton, primaryActionLabel, $"投剑换币 ({st.VendingSwordCoins})", sw != null);
                SetActionBtn(secondaryActionButton, secondaryActionLabel, $"刷新 ({engine.GetRerollCost()}G)", true);
                SetActionBtn(tertiaryActionButton, tertiaryActionLabel, st.GhostMerchant.Active ? "幽灵商摊" : "广告刷新", true);
            }

            if (crystalBallActionButton != null)
            {
                bool showCrystal = station == WorkshopStation.AnvilAndProbBoard && st.Relics.Contains("crystal_ball");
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
                bool showAltarDiscard = (station == WorkshopStation.AnvilAndProbBoard || station == WorkshopStation.DragonAltarAndBell)
                    && st.Relics.Contains("two_faced_altar");
                discardAltarActionButton.gameObject.SetActive(showAltarDiscard);
                if (showAltarDiscard)
                {
                    string face = st.TwoFacedAltarBreak ? "破坏" : "大成功";
                    SetActionBtn(discardAltarActionButton, discardAltarActionLabel, $"丢弃双面祭坛→强制{face}", true);
                }
            }
        }

        private static void SetActionBtn(Button btn, Text label, string text, bool interactable)
        {
            if (btn != null) btn.interactable = interactable;
            if (label != null) label.text = text;
        }

        private void OnPrimaryAction()
        {
            if (_controller == null) return;
            // Pointer-down already struck via HoldStrikeTrigger; release fires onClick too, so don't double-strike.
            if (_primaryHoldWired && primaryActionButton != null)
            {
                HoldStrikeTrigger hold = primaryActionButton.GetComponent<HoldStrikeTrigger>();
                if (hold != null && hold.ConsumeHoldStarted()) return;
            }
            if (_aimedInteractable != null && (_aimedInteractable.kind == InteractableKind.StarterRelic || _aimedInteractable.kind == InteractableKind.VendingSlot))
            {
                _controller.InteractWith(_aimedInteractable);
                return;
            }
            if (_currentStation == WorkshopStation.AnvilAndProbBoard)
            {
                // Tap fallback (e.g. hold refused): still strike once.
                _controller.OnStrikeClicked();
            }
            else if (_currentStation == WorkshopStation.FurnaceAndCalendar) _controller.OnPreheatClicked();
            else if (_currentStation == WorkshopStation.DragonAltarAndBell) _controller.OnRingBellClicked();
            else _controller.OnInsertSwordToVendingClicked();
        }

        private void OnSecondaryAction()
        {
            if (_controller == null) return;
            if (_aimedInteractable != null && _aimedInteractable.kind == InteractableKind.VendingSlot)
            {
                _controller.OnInsertSwordToVendingClicked();
                return;
            }
            if (_currentStation == WorkshopStation.AnvilAndProbBoard) _controller.OnPreheatClicked();
            else if (_currentStation == WorkshopStation.FurnaceAndCalendar) _controller.OnUseRegretClockClicked();
            else if (_currentStation == WorkshopStation.DragonAltarAndBell) _controller.OnToggleAltarClicked();
            else _controller.OnRerollRelicsClicked();
        }

        private void OnTertiaryAction()
        {
            if (_controller == null) return;
            if (_aimedInteractable != null && _aimedInteractable.kind == InteractableKind.VendingSlot)
            {
                _controller.OnRerollRelicsClicked();
                return;
            }
            if (_currentStation == WorkshopStation.AnvilAndProbBoard) _controller.OnUseRegretClockClicked();
            else if (_currentStation == WorkshopStation.FurnaceAndCalendar) _controller.OnStrikeClicked();
            else if (_currentStation == WorkshopStation.DragonAltarAndBell) _controller.OnForgiveRageWithAdClicked();
            else
            {
                if (_controller.Engine.State.GhostMerchant.Active) ToggleGhostPanel();
                else _controller.OnFreeAdRerollClicked();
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

            // 1. Pending Shatter Rescue Modal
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

            // 2. Ghost Merchant Modal (compact)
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

            // 3. Day 24 Dragon Boss Panel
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

            // 4. Victory / Game Over Panel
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
