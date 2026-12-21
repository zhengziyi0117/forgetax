using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Pointer hold listener attached to the primary forge button so mobile players can
    /// tap to strike once or press-and-hold for continuous forging (including 多巴胺注射器 stacks).
    /// </summary>
    public sealed class HoldStrikeTrigger : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action OnHoldStart;
        public Action OnHoldEnd;
        public Func<bool> CanHold;
        private bool _holding;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (CanHold == null || !CanHold()) return;
            _holding = true;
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
    /// Mobile-first WeChat Mini Game HUD:
    /// - Full touch interaction (zero PC keyboard hints)
    /// - Safe area + WeChat top-right capsule avoidance
    /// - Hold-to-forge support on the primary strike button
    /// - Wrapped, legible Chinese starter relic cards &amp; modals always layered on top
    /// </summary>
    public sealed class MinimalHudController : MonoBehaviour
    {
        [Header("Safe-Area Layout Containers")]
        public RectTransform topCornerStripRect;
        public RectTransform stationLabelRect;
        public RectTransform bottomActionBarRect;
        public RectTransform relicActionBarRect;
        public RectTransform turnLeftButtonRect;
        public RectTransform turnRightButtonRect;

        [Header("Corner HUD")]
        public Text cornerInfoText;
        public Text stationNameText;
        public Text toastText;
        public Button turnLeftButton;
        public Button turnRightButton;

        [Header("Compact Contextual Action Bar (Bottom)")]
        public Button primaryActionButton;
        public Text primaryActionLabel;
        public Button secondaryActionButton;
        public Text secondaryActionLabel;
        public Button tertiaryActionButton;
        public Text tertiaryActionLabel;
        public Button cycleSwordButton;
        public Text cycleSwordLabel;

        [Header("Dedicated Relic Action Buttons (Non-conflicting)")]
        public Button crystalBallActionButton;
        public Text crystalBallActionLabel;
        public Button discardAltarActionButton;
        public Text discardAltarActionLabel;

        [Header("Modal Panels")]
        public GameObject starterRelicPanel;
        public Button[] starterRelicButtons;
        public Text[] starterRelicButtonTexts;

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

            if (turnLeftButton != null)
            {
                turnLeftButton.onClick.RemoveAllListeners();
                turnLeftButton.onClick.AddListener(() => _controller.TurnLeft());
            }
            if (turnRightButton != null)
            {
                turnRightButton.onClick.RemoveAllListeners();
                turnRightButton.onClick.AddListener(() => _controller.TurnRight());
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
                    && _currentStation == WorkshopStation.AnvilAndProbBoard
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
                closeGhostButton.onClick.AddListener(() => { _ghostModalOpen = false; _controller.RefreshAll(); });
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

            if (endRunRestartButton != null)
            {
                endRunRestartButton.onClick.RemoveAllListeners();
                endRunRestartButton.onClick.AddListener(() => _controller.OnRestartRunClicked());
            }
            if (endRunPrimaryButton != null)
            {
                endRunPrimaryButton.onClick.RemoveAllListeners();
                endRunPrimaryButton.onClick.AddListener(OnEndRunPrimary);
            }

            if (ghostItemButtons != null)
            {
                for (int i = 0; i < ghostItemButtons.Length; i++)
                {
                    int idx = i;
                    if (ghostItemButtons[i] != null)
                    {
                        ghostItemButtons[i].onClick.RemoveAllListeners();
                        ghostItemButtons[i].onClick.AddListener(() => _controller.OnBuyGhostItemClicked(idx));
                    }
                }
            }
        }

        /// <summary>
        /// Insets top/side/bottom HUD strips for mobile notches, home indicators, and the
        /// WeChat Mini Game top-right capsule button (••• / ◎).
        /// </summary>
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

            // Compute WeChat capsule right clearance so the top-right station badge sits cleanly to its left.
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
            if (turnLeftButtonRect != null)
            {
                turnLeftButtonRect.anchoredPosition = new Vector2(44f + leftInset, 0f);
            }
            if (turnRightButtonRect != null)
            {
                turnRightButtonRect.anchoredPosition = new Vector2(-(44f + rightInset), 0f);
            }
            if (bottomActionBarRect != null)
            {
                bottomActionBarRect.anchoredPosition = new Vector2(0f, 16f + bottomInset);
            }
            if (relicActionBarRect != null)
            {
                relicActionBarRect.anchoredPosition = new Vector2(0f, 96f + bottomInset);
            }
        }

        private static float QueryWeChatCapsuleRightClearance(float canvasW)
        {
            // Default generous clearance for WeChat Mini Game top-right capsule (••• / ◎)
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

            if (cornerInfoText != null)
            {
                string mode = st.EndlessMode ? "无尽" : $"契约 {st.Day}/{ForgeData.ContractDays}";
                cornerInfoText.text = $"第 {st.Day} 天 ({mode})  ·  金币 {ForgeData.FormatGold(st.Gold)} G  ·  遗物 {st.Relics.Count}/{ForgeData.MaxRelicSlots}  ·  怒气 {st.DragonRage}/{ForgeData.MaxDragonRage}";
            }

            if (stationNameText != null)
            {
                switch (station)
                {
                    case WorkshopStation.AnvilAndProbBoard: stationNameText.text = "工位 1/4 · 铁砧"; break;
                    case WorkshopStation.FurnaceAndCalendar: stationNameText.text = "工位 2/4 · 熔炉日历"; break;
                    case WorkshopStation.DragonAltarAndBell: stationNameText.text = "工位 3/4 · 巨龙贡台"; break;
                    case WorkshopStation.VendingAndGhost: stationNameText.text = "工位 4/4 · 遗物商店"; break;
                }
            }

            if (cycleSwordLabel != null)
            {
                cycleSwordLabel.text = sw != null
                    ? $"选剑 ({st.Swords.Count}把 · +{sw.Level})"
                    : "无可用剑";
            }

            RefreshBottomButtons(engine, station);
            RefreshModals(engine);
        }

        private void RefreshBottomButtons(ForgeEngine engine, WorkshopStation station)
        {
            var sw = engine.GetSelectedSword();
            switch (station)
            {
                case WorkshopStation.AnvilAndProbBoard:
                    SetActionBtn(primaryActionButton, primaryActionLabel, "锻造 · 长按连打", true);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, "熔炉预热", true);
                    // Tertiary stays dedicated to Regret Clockwork (never hijacked by Crystal Ball or Two-Faced Altar).
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"发条回溯 ({engine.GetItemCount("regret_clock")})", engine.GetItemCount("regret_clock") > 0);
                    break;
                case WorkshopStation.FurnaceAndCalendar:
                    SetActionBtn(primaryActionButton, primaryActionLabel, "熔炉预热", true);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, $"星屑充能 ({engine.GetItemCount("cool_stardust")})", engine.GetItemCount("cool_stardust") > 0);
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "返回铁砧", true);
                    break;
                case WorkshopStation.DragonAltarAndBell:
                    string altarText = (sw != null && sw.OnAltar) ? "取回当前剑" : "放上贡台";
                    SetActionBtn(primaryActionButton, primaryActionLabel, altarText, sw != null);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, "摇铃纳贡（结算）", true);
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "返回铁砧", true);
                    break;
                case WorkshopStation.VendingAndGhost:
                    SetActionBtn(primaryActionButton, primaryActionLabel, $"投剑换币 (+1 · 现有{engine.State.VendingSwordCoins})", sw != null);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, $"购遗物 / 刷新({engine.GetRerollCost()}G)", true);
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, engine.State.GhostMerchant.Active ? "幽灵货摊 (已到访)" : "免费刷新", true);
                    break;
            }

            // Dedicated Crystal Ball button on Anvil (shows exact revealed outcome name, never blocks Regret Clockwork).
            if (crystalBallActionButton != null)
            {
                bool showCrystal = station == WorkshopStation.AnvilAndProbBoard && engine.State.Relics.Contains("ownerless_crystal_ball");
                crystalBallActionButton.gameObject.SetActive(showCrystal);
                if (showCrystal)
                {
                    string revealHint = engine.HasValidCrystalBallRevealFor(sw)
                        ? $" · 下一锤：{ForgeEngine.FormatOutcomeName((StrikeOutcome)engine.State.CrystalBallReveal)}"
                        : "";
                    bool canUse = engine.State.CrystalBallCharges > 0 && sw != null && !sw.OnAltar;
                    SetActionBtn(crystalBallActionButton, crystalBallActionLabel,
                        $"水晶球揭示 ({engine.State.CrystalBallCharges}){revealHint}", canUse);
                }
            }

            // Dedicated Two-Faced Altar discard button on Anvil & Dragon Altar (non-conflicting with Crystal Ball & Regret Clockwork).
            if (discardAltarActionButton != null)
            {
                bool showAltarDiscard = (station == WorkshopStation.AnvilAndProbBoard || station == WorkshopStation.DragonAltarAndBell)
                    && engine.State.Relics.Contains("two_faced_altar");
                discardAltarActionButton.gameObject.SetActive(showAltarDiscard);
                if (showAltarDiscard)
                {
                    string face = engine.State.TwoFacedAltarBreak ? "破坏" : "大成功";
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
            switch (_currentStation)
            {
                case WorkshopStation.AnvilAndProbBoard:
                    // When HoldStrikeTrigger is wired, OnPointerDown already fired the strike + hold.
                    if (!_primaryHoldWired) _controller.OnStrikeClicked();
                    break;
                case WorkshopStation.FurnaceAndCalendar: _controller.OnPreheatClicked(); break;
                case WorkshopStation.DragonAltarAndBell: _controller.OnToggleAltarClicked(); break;
                case WorkshopStation.VendingAndGhost: _controller.OnInsertSwordToVendingClicked(); break;
            }
        }

        private void OnSecondaryAction()
        {
            if (_controller == null) return;
            switch (_currentStation)
            {
                case WorkshopStation.AnvilAndProbBoard: _controller.OnPreheatClicked(); break;
                case WorkshopStation.FurnaceAndCalendar:
                    var r = _controller.Engine.UseCoolStardust();
                    ShowToast(r.Ok ? r.Message : r.Reason);
                    _controller.RefreshAll();
                    break;
                case WorkshopStation.DragonAltarAndBell: _controller.OnRingBellClicked(); break;
                case WorkshopStation.VendingAndGhost:
                    bool bought = false;
                    for (int i = 0; i < _controller.Engine.State.ShopRelics.Count; i++)
                    {
                        var slot = _controller.Engine.State.ShopRelics[i];
                        var def = ForgeData.GetRelic(slot.RelicId);
                        if (!slot.Bought && def != null && _controller.Engine.State.VendingSwordCoins >= def.CostSwords)
                        {
                            _controller.OnBuyRelicClicked(i);
                            bought = true;
                            break;
                        }
                    }
                    if (!bought) _controller.OnRerollRelicsClicked();
                    break;
            }
        }

        private void OnTertiaryAction()
        {
            if (_controller == null) return;
            switch (_currentStation)
            {
                case WorkshopStation.AnvilAndProbBoard:
                    _controller.OnUseRegretClockClicked();
                    break;
                case WorkshopStation.FurnaceAndCalendar:
                case WorkshopStation.DragonAltarAndBell:
                    if (_controller.cameraRig != null) _controller.cameraRig.SetStation(WorkshopStation.AnvilAndProbBoard);
                    _controller.RefreshAll();
                    break;
                case WorkshopStation.VendingAndGhost:
                    if (_controller.Engine.State.GhostMerchant.Active) ToggleGhostPanel();
                    else _controller.OnFreeAdRerollClicked();
                    break;
            }
        }

        private void OnEndRunPrimary()
        {
            if (_controller == null) return;
            if (_controller.Engine.State.Phase == GamePhase.Victory)
            {
                _controller.OnStartEndlessClicked();
            }
            else if (_controller.Engine.State.GameOver && !_controller.Engine.State.AdRageForgiveUsedInRun)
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

            // 1. Starter Relic Modal (Day 1 free 3-choose-1)
            bool showStarter = st.StarterRelicChoices.Count > 0;
            if (starterRelicPanel != null)
            {
                starterRelicPanel.SetActive(showStarter);
                if (showStarter) starterRelicPanel.transform.SetAsLastSibling();
            }
            if (showStarter && starterRelicButtons != null)
            {
                // Defensively deduplicate choices when rendering cards.
                var uniqueChoices = new List<string>(st.StarterRelicChoices.Count);
                for (int c = 0; c < st.StarterRelicChoices.Count; c++)
                {
                    string candidate = st.StarterRelicChoices[c];
                    if (!string.IsNullOrEmpty(candidate) && !uniqueChoices.Contains(candidate))
                    {
                        uniqueChoices.Add(candidate);
                    }
                }

                for (int i = 0; i < starterRelicButtons.Length; i++)
                {
                    if (starterRelicButtons[i] == null) continue;
                    bool has = i < uniqueChoices.Count;
                    starterRelicButtons[i].gameObject.SetActive(has);
                    if (!has) continue;
                    string rId = uniqueChoices[i];
                    var def = ForgeData.GetRelic(rId);
                    if (starterRelicButtonTexts != null && i < starterRelicButtonTexts.Length && starterRelicButtonTexts[i] != null && def != null)
                    {
                        Text cardTxt = starterRelicButtonTexts[i];
                        cardTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                        cardTxt.verticalOverflow = VerticalWrapMode.Truncate;
                        cardTxt.resizeTextForBestFit = true;
                        cardTxt.resizeTextMinSize = 13;
                        cardTxt.resizeTextMaxSize = 20;
                        cardTxt.raycastTarget = false;
                        cardTxt.text = $"<b><color=#ffd966>{def.Name}</color></b>\n\n{def.ShortDesc}";
                    }
                    starterRelicButtons[i].onClick.RemoveAllListeners();
                    starterRelicButtons[i].onClick.AddListener(() => _controller.OnSelectStarterRelic(rId));
                }
            }

            // 2. Pending Shatter Rescue Modal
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

            // 3. Ghost Merchant Modal
            bool showGhost = _ghostModalOpen && st.GhostMerchant.Active && !showStarter && !showRescue;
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
                    else if (i < ghostItemButtonTexts.Length && ghostItemButtonTexts[i] != null)
                    {
                        ghostItemButtonTexts[i].gameObject.SetActive(visible);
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
                    if (engine.State.Relics.Contains("underworld_regular_pass"))
                        price = (long)Math.Round(price * 0.65);
                    int stock = st.GhostMerchant.Stock.TryGetValue(item.Id, out int c) ? c : 0;
                    if (ghostItemButtonTexts[i] != null)
                    {
                        ghostItemButtonTexts[i].text = $"{item.Name} ({ForgeData.FormatGold(price)}G · 余{stock})\n{item.Description}";
                    }
                    if (ghostItemButtons != null && i < ghostItemButtons.Length && ghostItemButtons[i] != null)
                    {
                        ghostItemButtons[i].interactable = stock > 0 && st.Gold >= price;
                    }
                }
            }

            // 4. Day 24 Dragon Boss Panel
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

            // 5. Victory / Game Over Panel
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
