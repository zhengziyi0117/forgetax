using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Ultra-minimal ForgeTax-style corner HUD keeping the 3D workshop front and center:
    /// Corner Gold/Day/Relics readout, Left/Right station turn arrows, compact station action bar,
    /// and contextual modals only for Starter Relic Pick / Shatter Rescue / Ghost Merchant / Dragon Boss / Endings.
    /// </summary>
    public sealed class MinimalHudController : MonoBehaviour
    {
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

        private ForgeGameController _controller;
        private WorkshopStation _currentStation;
        private float _toastTimer;
        private bool _ghostModalOpen;

        public void Bind(ForgeGameController controller)
        {
            _controller = controller;

            if (turnLeftButton != null) turnLeftButton.onClick.AddListener(() => _controller.TurnLeft());
            if (turnRightButton != null) turnRightButton.onClick.AddListener(() => _controller.TurnRight());
            if (cycleSwordButton != null) cycleSwordButton.onClick.AddListener(() => _controller.CycleSword(1));

            if (primaryActionButton != null) primaryActionButton.onClick.AddListener(OnPrimaryAction);
            if (secondaryActionButton != null) secondaryActionButton.onClick.AddListener(OnSecondaryAction);
            if (tertiaryActionButton != null) tertiaryActionButton.onClick.AddListener(OnTertiaryAction);
            if (crystalBallActionButton != null) crystalBallActionButton.onClick.AddListener(() => _controller.OnUseCrystalBallClicked());
            if (discardAltarActionButton != null) discardAltarActionButton.onClick.AddListener(() => _controller.OnDiscardTwoFacedAltarClicked());

            if (rescueScaleButton != null) rescueScaleButton.onClick.AddListener(() => _controller.OnRescueWithDragonScaleClicked());
            if (rescueClockButton != null) rescueClockButton.onClick.AddListener(() => _controller.OnUseRegretClockClicked());
            if (acceptShatterButton != null) acceptShatterButton.onClick.AddListener(() => _controller.OnConfirmShatterClicked());

            if (closeGhostButton != null) closeGhostButton.onClick.AddListener(() => { _ghostModalOpen = false; _controller.RefreshAll(); });

            if (bossSlashButton != null) bossSlashButton.onClick.AddListener(() => _controller.OnAttackBossClicked(false));
            if (bossUltButton != null) bossUltButton.onClick.AddListener(() => _controller.OnAttackBossClicked(true));

            if (endRunRestartButton != null) endRunRestartButton.onClick.AddListener(() => _controller.OnRestartRunClicked());
            if (endRunPrimaryButton != null) endRunPrimaryButton.onClick.AddListener(OnEndRunPrimary);

            if (ghostItemButtons != null)
            {
                for (int i = 0; i < ghostItemButtons.Length; i++)
                {
                    int idx = i;
                    if (ghostItemButtons[i] != null)
                        ghostItemButtons[i].onClick.AddListener(() => _controller.OnBuyGhostItemClicked(idx));
                }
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
                cornerInfoText.text = $"第 {st.Day} 天 ({mode})   |   金币 {ForgeData.FormatGold(st.Gold)} G   |   遗物 {st.Relics.Count}/{ForgeData.MaxRelicSlots}   |   怒气 {st.DragonRage}/{ForgeData.MaxDragonRage}";
            }

            if (stationNameText != null)
            {
                switch (station)
                {
                    case WorkshopStation.AnvilAndProbBoard: stationNameText.text = "工位 1/4 · 铁砧与概率黑板"; break;
                    case WorkshopStation.FurnaceAndCalendar: stationNameText.text = "工位 2/4 · 熔炉与24天日历"; break;
                    case WorkshopStation.DragonAltarAndBell: stationNameText.text = "工位 3/4 · 巨龙铁栏与贡铃"; break;
                    case WorkshopStation.VendingAndGhost: stationNameText.text = "工位 4/4 · 遗物售卖机与幽灵角"; break;
                }
            }

            if (cycleSwordLabel != null)
            {
                cycleSwordLabel.text = sw != null
                    ? $"换剑 ({st.Swords.Count}把 · +{sw.Level})"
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
                    SetActionBtn(primaryActionButton, primaryActionLabel, "落锤锻造 [Space]", true);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, "熔炉预热 [F]", true);
                    // Tertiary stays dedicated to Regret Clockwork (never hijacked by Crystal Ball or Two-Faced Altar).
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, $"发条回溯 ({engine.GetItemCount("regret_clock")})", engine.GetItemCount("regret_clock") > 0);
                    break;
                case WorkshopStation.FurnaceAndCalendar:
                    SetActionBtn(primaryActionButton, primaryActionLabel, "放入熔炉预热 [F]", true);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, $"星屑充能 ({engine.GetItemCount("cool_stardust")})", engine.GetItemCount("cool_stardust") > 0);
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "返回铁砧", true);
                    break;
                case WorkshopStation.DragonAltarAndBell:
                    string altarText = (sw != null && sw.OnAltar) ? "从贡台取回当前剑" : "将当前剑放上贡台";
                    SetActionBtn(primaryActionButton, primaryActionLabel, altarText, sw != null);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, "摇响黄铜贡铃（结算今日）", true);
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, "返回铁砧", true);
                    break;
                case WorkshopStation.VendingAndGhost:
                    SetActionBtn(primaryActionButton, primaryActionLabel, $"投入当前剑 (+1剑币, 现有{engine.State.VendingSwordCoins})", sw != null);
                    SetActionBtn(secondaryActionButton, secondaryActionLabel, $"购买1号遗物 / 刷新({engine.GetRerollCost()}G)", true);
                    SetActionBtn(tertiaryActionButton, tertiaryActionLabel, engine.State.GhostMerchant.Active ? "幽灵商人货摊 (已到访)" : "激励视频免费刷新", true);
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
                case WorkshopStation.AnvilAndProbBoard: _controller.OnStrikeClicked(); break;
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
                    // Buy first affordable unbought relic, otherwise reroll with gold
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
            if (starterRelicPanel != null) starterRelicPanel.SetActive(showStarter);
            if (showStarter && starterRelicButtons != null)
            {
                for (int i = 0; i < starterRelicButtons.Length; i++)
                {
                    if (starterRelicButtons[i] == null) continue;
                    bool has = i < st.StarterRelicChoices.Count;
                    starterRelicButtons[i].gameObject.SetActive(has);
                    if (!has) continue;
                    string rId = st.StarterRelicChoices[i];
                    var def = ForgeData.GetRelic(rId);
                    if (starterRelicButtonTexts != null && i < starterRelicButtonTexts.Length && starterRelicButtonTexts[i] != null && def != null)
                    {
                        starterRelicButtonTexts[i].text = $"{def.Name}\n{def.ShortDesc}";
                    }
                    starterRelicButtons[i].onClick.RemoveAllListeners();
                    starterRelicButtons[i].onClick.AddListener(() => _controller.OnSelectStarterRelic(rId));
                }
            }

            // 2. Pending Shatter Rescue Modal
            bool showRescue = st.PendingShatter != null;
            if (shatterRescuePanel != null) shatterRescuePanel.SetActive(showRescue);
            if (showRescue && shatterRescueText != null)
            {
                shatterRescueText.text = $"+{st.PendingShatter.Level} 剑即将碎裂！\n龙鳞：{engine.GetItemCount("dragon_scale")}  |  悔恨发条：{engine.GetItemCount("regret_clock")}";
                if (rescueScaleButton != null) rescueScaleButton.interactable = engine.GetItemCount("dragon_scale") > 0;
                if (rescueClockButton != null) rescueClockButton.interactable = engine.GetItemCount("regret_clock") > 0;
            }

            // 3. Ghost Merchant Modal
            bool showGhost = _ghostModalOpen && st.GhostMerchant.Active && !showStarter && !showRescue;
            if (ghostMerchantPanel != null) ghostMerchantPanel.SetActive(showGhost);
            if (showGhost && ghostItemButtonTexts != null)
            {
                // Offers are the rolled display list; show at most DisplaySlots and buttonCount.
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
                        price = (long)System.Math.Round(price * 0.65);
                    int stock = st.GhostMerchant.Stock.TryGetValue(item.Id, out int c) ? c : 0;
                    if (ghostItemButtonTexts[i] != null)
                    {
                        ghostItemButtonTexts[i].text = $"{item.Name} ({ForgeData.FormatGold(price)}G · 余{stock})
{item.Description}";
                    }
                    if (ghostItemButtons != null && i < ghostItemButtons.Length && ghostItemButtons[i] != null)
                    {
                        ghostItemButtons[i].interactable = stock > 0 && st.Gold >= price;
                    }
                }
            }

            // 4. Day 24 Dragon Boss Panel
            bool showBoss = st.Boss.Active;
            if (bossPanel != null) bossPanel.SetActive(showBoss);
            if (showBoss && bossStatusText != null)
            {
                var bossSw = engine.GetBossSword();
                int lv = bossSw != null ? bossSw.Level : 0;
                bossStatusText.text = $"终局屠龙战\n巨龙 HP：{st.Boss.Hp} / {st.Boss.MaxHp}   |   铁匠 HP：{st.Boss.PlayerHp} / {st.Boss.PlayerMaxHp}\n持剑：+{lv}   |   剩余时间：{st.Boss.TimeLeft:0.0}s";
                if (bossUltButton != null) bossUltButton.interactable = lv >= 30 && st.Boss.UltCooldown <= 0f;
            }

            // 5. Victory / Game Over Panel
            bool showEnd = st.Phase == GamePhase.Victory || st.GameOver;
            if (endRunPanel != null) endRunPanel.SetActive(showEnd);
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
