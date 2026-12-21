using UnityEngine;
using UnityEngine.EventSystems;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Central MonoBehaviour bridging ForgeEngine (Pure C#) to all 4 diegetic 3D workshop stations,
    /// camera rig, minimal HUD, WeChat rewarded video ads, and cross-platform save service.
    /// </summary>
    public sealed class ForgeGameController : MonoBehaviour
    {
        [Header("3D Workshop References")]
        public WorkshopCameraRig cameraRig;
        public AnvilSwordVisual anvilSwordVisual;
        public DiegeticWallProbBoard wallProbBoard;
        public DiegeticCalendarBoard calendarBoard;
        public DragonAltarStation dragonAltarStation;
        public VendingMachineStation vendingMachineStation;

        [Header("UI & Platform References")]
        public MinimalHudController minimalHud;
        public RelicTriggerPopupController relicTriggerPopups;
        public WeChatAdService adService;
        public WorkshopAudio workshopAudio;

        public ForgeEngine Engine { get; private set; }

        [Header("Hammer Timing")]
        [Tooltip("Seconds between hammer strikes while holding, before speed relics (原作约 0.64 秒/锤).")]
        public float baseHammerInterval = 0.64f;

        // 多巴胺注射器: hold-to-forge state. Stacks build while the hammer is held and reset on release.
        private bool _hammerHeld;
        private bool _holdFromMouse;
        private bool _holdFromSpace;
        private float _holdRepeatTimer;

        private void Awake()
        {
            Engine = new ForgeEngine();
            string meta = SaveService.LoadMetaJson();
            if (!string.IsNullOrEmpty(meta))
            {
                Engine.LoadMetaUnlocksFromJson(meta);
            }
            string saved = SaveService.LoadJson();
            if (!string.IsNullOrEmpty(saved))
            {
                Engine.LoadFromJson(saved);
            }
        }

        private void Start()
        {
            if (workshopAudio == null) workshopAudio = GetComponent<WorkshopAudio>() ?? gameObject.AddComponent<WorkshopAudio>();
            if (minimalHud != null)
            {
                minimalHud.Bind(this);
            }
            RefreshAll();
        }

        private void Update()
        {
            if (Engine == null) return;

            bool frenzyEnded = Engine.TickFrenzy(Time.deltaTime);
            if (cameraRig != null)
            {
                cameraRig.SetFrenzyVisual(Engine.State.Frenzy.Active);
            }
            // 巨龙赦免状 / Day 24 boss: run the dragon attacks and the 120 s timer.
            // Core applies the pardon itself on defeat (fight restarts) or ends the run.
            if (Engine.State.Boss.Active)
            {
                bool pardonHeld = Engine.State.Relics.Contains("dragons_pardon") && !Engine.State.DragonsPardonUsed;
                Engine.TickDragonBoss(Time.deltaTime);
                bool pardonGone = !Engine.State.Relics.Contains("dragons_pardon") || Engine.State.DragonsPardonUsed;
                if (pardonHeld && pardonGone && Engine.State.Boss.Active)
                {
                    ShowToast("巨龙赦免状生效：免除一次败北，战斗重新开始！");
                }
                if (!Engine.State.Boss.Active)
                {
                    // Fight ended (victory or defeat): persist the result.
                    SaveService.SaveJson(Engine.SaveToJson());
                }
                RefreshAll();
            }
            else if (Engine.State.Frenzy.Active || frenzyEnded)
            {
                RefreshAll();
            }

            HandleKeyboardInput();
            HandleWorldClick();
            HandleHammerHold();
            HandleHammerReleaseWithoutHold();
        }

        /// <summary>
        /// Single taps (HUD "落锤锻造" button, quick clicks) are press + release too: once the input is up
        /// and nothing is being held, 多巴胺注射器 stacks reset.
        /// </summary>
        private void HandleHammerReleaseWithoutHold()
        {
            if (_hammerHeld) return;
            if (Input.GetMouseButtonUp(0) || Input.GetKeyUp(KeyCode.Space))
            {
                ReleaseHammerAndSave();
            }
        }

        // -------------------- Hold-to-forge (多巴胺注射器 stacks / forge speed) --------------------

        /// <summary>Interval between strikes while holding: base interval divided by the relic speed multiplier.</summary>
        public float GetHammerInterval()
        {
            float mult = Engine.GetForgeSpeedMult(Engine.GetSelectedSword());
            if (mult <= 0.01f) mult = 0.01f;
            return Mathf.Max(0.05f, baseHammerInterval / mult);
        }

        private bool CanHammerHere()
        {
            return !Engine.State.Boss.Active
                && (cameraRig == null || cameraRig.CurrentStation == WorkshopStation.AnvilAndProbBoard);
        }

        private void BeginHammerHold(bool fromMouse, bool fromSpace)
        {
            if (!CanHammerHere()) return;
            if (!_hammerHeld) _holdRepeatTimer = 0f;
            _hammerHeld = true;
            if (fromMouse) _holdFromMouse = true;
            if (fromSpace) _holdFromSpace = true;
        }

        private void HandleHammerHold()
        {
            if (!_hammerHeld) return;

            if (_holdFromMouse && !Input.GetMouseButton(0)) _holdFromMouse = false;
            if (_holdFromSpace && !Input.GetKey(KeyCode.Space)) _holdFromSpace = false;
            if (!_holdFromMouse && !_holdFromSpace)
            {
                // Hammer input released: 多巴胺注射器 stacks reset.
                _hammerHeld = false;
                ReleaseHammerAndSave();
                return;
            }

            if (!CanHammerHere() || Engine.State.PendingShatter != null || Engine.State.GameOver)
            {
                StopHammering();
                return;
            }

            _holdRepeatTimer += Time.deltaTime;
            float interval = GetHammerInterval();
            int guard = 0;
            while (_hammerHeld && _holdRepeatTimer >= interval && guard++ < 4)
            {
                _holdRepeatTimer -= interval;
                OnStrikeClicked();
                if (Engine.State.PendingShatter != null) break;
                interval = GetHammerInterval();
            }
        }

        /// <summary>Stops any hold and resets 多巴胺注射器 stacks (switch sword, leave anvil, ring bell...).</summary>
        private void StopHammering()
        {
            _hammerHeld = false;
            _holdFromMouse = false;
            _holdFromSpace = false;
            _holdRepeatTimer = 0f;
            ReleaseHammerAndSave();
        }

        private void ReleaseHammerAndSave()
        {
            bool hadStacks = false;
            for (int i = 0; i < Engine.State.Swords.Count; i++)
            {
                if (Engine.State.Swords[i].DopamineStacks != 0) { hadStacks = true; break; }
            }
            Engine.ReleaseHammer();
            if (hadStacks) SaveAndRefresh();
        }

        private void HandleKeyboardInput()
        {
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            {
                TurnLeft();
            }
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                TurnRight();
            }
            else if (Input.GetKeyDown(KeyCode.Q))
            {
                CycleSword(-1);
            }
            else if (Input.GetKeyDown(KeyCode.E))
            {
                CycleSword(1);
            }
            else if (Input.GetKeyDown(KeyCode.F))
            {
                OnPreheatClicked();
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                OnUseRegretClockClicked();
            }
            else if (Input.GetKeyDown(KeyCode.Space))
            {
                if (Engine.State.Boss.Active)
                {
                    OnAttackBossClicked(false);
                }
                else if (cameraRig == null || cameraRig.CurrentStation == WorkshopStation.AnvilAndProbBoard)
                {
                    OnStrikeClicked();
                    BeginHammerHold(false, true);
                }
            }
        }

        private void HandleWorldClick()
        {
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (Camera.main == null) return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, 25f)) return;

            string hitName = hit.collider.gameObject.name;
            if (hitName.Contains("Anvil") || hitName.Contains("SwordBlade"))
            {
                OnStrikeClicked();
                BeginHammerHold(true, false);
            }
            else if (hitName.Contains("Furnace"))
            {
                OnPreheatClicked();
            }
            else if (hitName.Contains("TributeBell"))
            {
                OnRingBellClicked();
            }
            else if (hitName.Contains("AltarTable"))
            {
                OnToggleAltarClicked();
            }
            else if (hitName.Contains("VendingSlot"))
            {
                OnInsertSwordToVendingClicked();
            }
            else if (hitName.Contains("GhostCorner"))
            {
                if (workshopAudio == null) workshopAudio = GetComponent<WorkshopAudio>() ?? gameObject.AddComponent<WorkshopAudio>();
            if (minimalHud != null) minimalHud.ToggleGhostPanel();
            }
        }

        // -------------------- Station Navigation --------------------

        public void TurnLeft()
        {
            var before = cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard;
            if (cameraRig != null) cameraRig.TurnLeft();
            if (cameraRig != null && before == WorkshopStation.AnvilAndProbBoard && cameraRig.CurrentStation != before) StopHammering();
            RefreshAll();
        }

        public void TurnRight()
        {
            var before = cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard;
            if (cameraRig != null) cameraRig.TurnRight();
            if (cameraRig != null && before == WorkshopStation.AnvilAndProbBoard && cameraRig.CurrentStation != before) StopHammering();
            RefreshAll();
        }

        public void CycleSword(int delta)
        {
            var list = Engine.State.Swords;
            if (list.Count <= 1) return;
            int idx = list.FindIndex(s => s.Id == Engine.State.SelectedSwordId);
            if (idx < 0) idx = 0;
            idx = (idx + delta + list.Count) % list.Count;
            StopHammering();
            Engine.SelectSword(list[idx].Id);
            RefreshAll();
        }

        // -------------------- Core Gameplay Actions --------------------

        public void OnSelectStarterRelic(string relicId)
        {
            var res = Engine.SelectStarterRelic(relicId);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnPreheatClicked()
        {
            var res = Engine.PreheatSword();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnStrikeClicked()
        {
            if (Engine.State.PendingShatter != null)
            {
                // Waiting on the shatter rescue choice: don't hammer through the modal.
                return;
            }
            var res = Engine.StrikeSword();
            if (!res.Ok)
            {
                ShowToast(res.Reason);
                return;
            }

            if (anvilSwordVisual != null)
            {
                anvilSwordVisual.PlayHammerStrike(res.Outcome);
            }

            if (cameraRig != null)
            {
                float mag = res.Outcome == StrikeOutcome.GreatSuccess ? 0.08f
                          : (res.Outcome == StrikeOutcome.Destroy || res.Outcome == StrikeOutcome.PendingShatter ? 0.12f : 0.03f);
                cameraRig.TriggerShake(0.12f, mag);
            }

            string msg;
            switch (res.Outcome)
            {
                case StrikeOutcome.GreatSuccess: msg = $"大成功！+{res.SwordLevel}（剑值×2.5）"; break;
                case StrikeOutcome.Success: msg = $"锻造成功！+{res.SwordLevel}"; break;
                case StrikeOutcome.Maintain: msg = $"维持不变 (+{res.SwordLevel})"; break;
                case StrikeOutcome.Damage: msg = $"损伤降级 (+{res.SwordLevel})"; break;
                case StrikeOutcome.PendingShatter: msg = "剑胚即将碎裂！请选择是否使用道具挽回"; break;
                default: msg = "剑胚碎裂！"; break;
            }

            if (!string.IsNullOrEmpty(res.RelicTriggered)) msg = res.RelicTriggered;
            else if (res.FrenzyJustStarted) msg = "入神开启！4秒免碎狂敲！";
            else if (res.Duplicated) msg += " · 双生印复制成功！";

            if (relicTriggerPopups != null)
            {
                relicTriggerPopups.ShowFromStrike(res, Engine);
            }

            ShowToast(msg);
            SaveAndRefresh();
        }

        public void OnUseRegretClockClicked()
        {
            var res = Engine.UseRegretClock();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRescueWithDragonScaleClicked()
        {
            var res = Engine.RescueShatterWithDragonScale();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnConfirmShatterClicked()
        {
            var res = Engine.ConfirmPendingShatter();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnToggleAltarClicked()
        {
            var res = Engine.SubmitSwordToTribute();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRingBellClicked()
        {
            StopHammering();
            var res = Engine.RingTributeBell();
            if (res.Ok && workshopAudio != null) {
                workshopAudio.PlayBellChime();
                if (!res.Passed || res.BossStarted) workshopAudio.PlayDragonGrowl();
            }
            if (!res.Ok)
            {
                ShowToast(res.Reason);
                return;
            }

            if (res.BossStarted)
            {
                ShowToast("第24天纳贡完成！巨龙终局战开启！");
            }
            else if (res.GameOver)
            {
                ShowToast("巨龙怒气已满 (3/3)，工坊被毁！");
            }
            else if (res.Passed)
            {
                ShowToast($"纳贡达标！获得 {ForgeData.FormatGold(res.GoldEarned)} G，进入第 {res.NextDay} 天");
            }
            else
            {
                ShowToast($"纳贡未达标！巨龙怒气 {res.DragonRage}/3，进入第 {res.NextDay} 天");
            }
            SaveAndRefresh();
        }

        public void OnInsertSwordToVendingClicked()
        {
            var res = Engine.InsertSwordToVendingMachine();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnBuyRelicClicked(int slotIndex)
        {
            var res = Engine.BuyRelic(slotIndex);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRerollRelicsClicked()
        {
            var res = Engine.RerollRelics(false);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnFreeAdRerollClicked()
        {
            if (adService == null)
            {
                var r = Engine.RerollRelics(true);
                ShowToast(r.Ok ? r.Message : r.Reason);
                SaveAndRefresh();
                return;
            }

            adService.ShowRewardedVideo(AdPlacement.ExtraRelicReroll,
                () =>
                {
                    var r = Engine.RerollRelics(true);
                    ShowToast(r.Ok ? r.Message : r.Reason);
                    SaveAndRefresh();
                },
                (err) => ShowToast(err));
        }

        public void OnForgiveRageWithAdClicked()
        {
            if (adService == null)
            {
                var r = Engine.ForgiveOneDragonRageViaAd();
                ShowToast(r.Ok ? r.Message : r.Reason);
                SaveAndRefresh();
                return;
            }

            adService.ShowRewardedVideo(AdPlacement.ForgiveDragonRage,
                () =>
                {
                    var r = Engine.ForgiveOneDragonRageViaAd();
                    ShowToast(r.Ok ? r.Message : r.Reason);
                    SaveAndRefresh();
                },
                (err) => ShowToast(err));
        }

        public void OnBuyGhostItemClicked(int index)
        {
            var res = Engine.BuyGhostItem(index);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnUseCrystalBallClicked()
        {
            var res = Engine.UseCrystalBall();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnDiscardTwoFacedAltarClicked()
        {
            var res = Engine.DiscardTwoFacedAltar();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnAttackBossClicked(bool useUltimate)
        {
            var res = Engine.AttackDragonBoss(useUltimate);
            if (!res.Ok)
            {
                ShowToast(res.Reason);
                return;
            }

            if (cameraRig != null) cameraRig.TriggerShake(0.14f, useUltimate ? 0.14f : 0.06f);
            ShowToast(res.Victory ? "屠龙成功！" : $"对巨龙造成 {res.Damage} 伤害！");
            SaveAndRefresh();
        }

        public void OnStartEndlessClicked()
        {
            var res = Engine.StartEndlessMode();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRestartRunClicked()
        {
            SaveService.ClearSave();
            Engine.StartNewRun();
            ShowToast("新轮回开启：第1天免费三选一初始遗物");
            SaveAndRefresh();
        }

        private void SaveAndRefresh()
        {
            SaveService.SaveJson(Engine.SaveToJson());
            SaveService.SaveMetaJson(Engine.SaveMetaUnlocksToJson());
            RefreshAll();
        }

        public void RefreshAll()
        {
            var sw = Engine.GetSelectedSword();
            if (anvilSwordVisual != null) anvilSwordVisual.UpdateSwordAppearance(sw, Engine.IsFrenzyActiveOn(sw));
            if (wallProbBoard != null) wallProbBoard.Refresh(Engine);
            if (calendarBoard != null) calendarBoard.Refresh(Engine);
            if (dragonAltarStation != null) dragonAltarStation.Refresh(Engine);
            if (vendingMachineStation != null) vendingMachineStation.Refresh(Engine);
            if (workshopAudio == null) workshopAudio = GetComponent<WorkshopAudio>() ?? gameObject.AddComponent<WorkshopAudio>();
            if (minimalHud != null) minimalHud.Refresh(Engine, cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard);
        }

        private void ShowToast(string message)
        {
            if (minimalHud != null && !string.IsNullOrEmpty(message))
            {
                minimalHud.ShowToast(message);
            }
        }
    }
}
