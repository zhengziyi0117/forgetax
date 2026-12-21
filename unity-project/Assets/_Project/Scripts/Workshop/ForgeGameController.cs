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
        public WeChatAdService adService;
        public WorkshopAudio workshopAudio;

        public ForgeEngine Engine { get; private set; }

        private void Awake()
        {
            Engine = new ForgeEngine();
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
            if (Engine.State.Frenzy.Active || frenzyEnded || Engine.State.Boss.Active)
            {
                RefreshAll();
            }

            HandleKeyboardInput();
            HandleWorldClick();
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
            if (cameraRig != null) cameraRig.TurnLeft();
            RefreshAll();
        }

        public void TurnRight()
        {
            if (cameraRig != null) cameraRig.TurnRight();
            RefreshAll();
        }

        public void CycleSword(int delta)
        {
            var list = Engine.State.Swords;
            if (list.Count <= 1) return;
            int idx = list.FindIndex(s => s.Id == Engine.State.SelectedSwordId);
            if (idx < 0) idx = 0;
            idx = (idx + delta + list.Count) % list.Count;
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
