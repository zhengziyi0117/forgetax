using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.UI;
using ForgeTax.VFX;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Central MonoBehaviour bridging ForgeEngine (pure C# core) to the 3D first-person workshop,
    /// in-world 3D interactables, proximity/aim contextual HUD, and dual-path WeChat mobile touch.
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
        public StarterRelicTableStation starterRelicTable;

        [Header("UI & Platform")]
        public MinimalHudController minimalHud;
        public RelicTriggerPopupController relicTriggerPopups;
        public WeChatAdService adService;
        public WorkshopAudio workshopAudio;

        public ForgeEngine Engine { get; private set; }
        public WorkshopInteractable CurrentAimedInteractable { get; private set; }
        public WorkshopInteractable CurrentProximityInteractable { get; private set; }

        [Header("Hammer Timing & Proximity")]
        [Tooltip("Base seconds between auto-strikes while holding the forge button / anvil.")]
        public float baseHammerInterval = 0.64f;
        public float proximityInteractRadius = 2.8f;

        private readonly List<WorkshopInteractable> _allInteractables = new List<WorkshopInteractable>(24);
        private bool _hammerHeld;
        private bool _holdFromSpace;
        private bool _holdFromUiButton;
        private float _holdRepeatTimer;

        private void Awake()
        {
            Input.simulateMouseWithTouches = true;
            Input.multiTouchEnabled = true;

            Engine = new ForgeEngine();
            string metaJson = SaveService.LoadMetaJson();
            if (!string.IsNullOrEmpty(metaJson)) Engine.LoadMetaUnlocksFromJson(metaJson);

            string savedJson = SaveService.LoadJson();
            if (string.IsNullOrEmpty(savedJson) || !Engine.LoadFromJson(savedJson))
            {
                Engine.StartNewRun();
                SaveService.SaveJson(Engine.SaveToJson());
            }
        }

        private void Start()
        {
            DynamicGI.UpdateEnvironment();
            EnsureEventSystemReady();
            CacheInteractables();

            if (cameraRig != null)
            {
                cameraRig.OnStationChanged += OnCameraStationChanged;
            }
            if (minimalHud != null)
            {
                minimalHud.Bind(this);
                minimalHud.ApplySafeArea();

                WeChatTouchBridge bridge = minimalHud.GetComponent<WeChatTouchBridge>();
                if (bridge == null) bridge = minimalHud.gameObject.AddComponent<WeChatTouchBridge>();
                bridge.virtualJoystick = minimalHud.virtualJoystick;
                bridge.touchLookPad = minimalHud.touchLookPad;
            }
            RefreshAll();
        }

        private void CacheInteractables()
        {
            _allInteractables.Clear();
            WorkshopInteractable[] found = FindObjectsOfType<WorkshopInteractable>(true);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null) _allInteractables.Add(found[i]);
            }
        }

        private void OnDestroy()
        {
            if (cameraRig != null)
            {
                cameraRig.OnStationChanged -= OnCameraStationChanged;
            }
        }

        private void OnCameraStationChanged(WorkshopStation next)
        {
            if (next != WorkshopStation.AnvilAndProbBoard && _hammerHeld)
            {
                StopHammering();
            }
            if (minimalHud != null)
            {
                minimalHud.Refresh(Engine, next);
            }
        }

        private static void EnsureEventSystemReady()
        {
            EventSystem es = EventSystem.current ?? FindObjectOfType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
            }

            StandaloneInputModule sim = es.GetComponent<StandaloneInputModule>();
            if (sim == null)
            {
                es.gameObject.AddComponent<StandaloneInputModule>();
            }

#if UNITY_WEBGL || WEIXINMINIGAME || UNITY_EDITOR
            WXTouchInputOverride wxTouch = es.GetComponent<WXTouchInputOverride>();
            if (wxTouch == null)
            {
                es.gameObject.AddComponent<WXTouchInputOverride>();
            }
#endif
        }

        public bool NeedsStarterRelicChoice()
        {
            return Engine != null && Engine.State != null
                && Engine.State.StarterRelicChoices != null
                && Engine.State.StarterRelicChoices.Count > 0;
        }

        public bool HasBlockingModalOpen()
        {
            if (Engine == null || Engine.State == null) return false;
            var st = Engine.State;
            return st.PendingShatter != null
                || st.Boss.Active
                || st.Phase == GamePhase.Victory
                || st.GameOver
                || (minimalHud != null && minimalHud.IsGhostModalOpen);
        }

        private void Update()
        {
            if (Engine == null) return;

            bool frenzyEnded = Engine.TickFrenzy(Time.deltaTime);
            if (cameraRig != null)
            {
                cameraRig.SetFrenzy(Engine.State.Frenzy.Active);
            }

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
                    SaveService.SaveJson(Engine.SaveToJson());
                }
                RefreshAll();
            }
            else if (Engine.State.Frenzy.Active || frenzyEnded)
            {
                RefreshAll();
            }

            if (HasBlockingModalOpen())
            {
                if (_hammerHeld) StopHammering();
                if (cameraRig != null) cameraRig.SetMoveInput(Vector2.zero);
                UpdateContextualTargets(null, null);
                return;
            }

            // Combine virtual joystick (mobile UGUI / WeChatTouchBridge) + optional WASD (Editor/desktop)
            Vector2 move = Vector2.zero;
            if (minimalHud != null && minimalHud.virtualJoystick != null)
            {
                move = minimalHud.virtualJoystick.Value;
            }
#if UNITY_EDITOR || UNITY_STANDALONE
            float kbX = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float kbY = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            if (Mathf.Abs(kbX) > 0.01f || Mathf.Abs(kbY) > 0.01f)
            {
                move = new Vector2(kbX, kbY);
            }
            if (Input.GetKeyDown(KeyCode.Space) && CanHammerHere())
            {
                OnStrikeClicked();
                BeginHammerHold(true, false);
            }
#endif
            if (cameraRig != null)
            {
                cameraRig.SetMoveInput(move);
            }

            WorkshopInteractable aimed = RaycastCenterAim();
            WorkshopInteractable nearby = FindNearestInteractableInRange();
            UpdateContextualTargets(aimed, nearby);

            if (_hammerHeld)
            {
                HandleHammerHold();
            }
        }

        private WorkshopInteractable RaycastCenterAim()
        {
            Camera cam = Camera.main;
            if (cam == null) return null;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, 5.5f))
            {
                return hit.collider.GetComponentInParent<WorkshopInteractable>();
            }
            return null;
        }

        private WorkshopInteractable FindNearestInteractableInRange()
        {
            if (cameraRig == null) return null;
            Vector3 playerPos = cameraRig.transform.position;
            float maxDistSq = proximityInteractRadius * proximityInteractRadius;
            float bestDistSq = maxDistSq;
            WorkshopInteractable best = null;

            for (int i = 0; i < _allInteractables.Count; i++)
            {
                WorkshopInteractable wi = _allInteractables[i];
                if (wi == null || !wi.gameObject.activeInHierarchy || !wi.enabled) continue;
                if (wi.kind == InteractableKind.StarterRelic && !NeedsStarterRelicChoice()) continue;

                Vector3 p = wi.transform.position;
                float dx = p.x - playerPos.x;
                float dz = p.z - playerPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = wi;
                }
            }
            return best;
        }

        private void UpdateContextualTargets(WorkshopInteractable aimed, WorkshopInteractable nearby)
        {
            if (CurrentAimedInteractable == aimed && CurrentProximityInteractable == nearby) return;
            CurrentAimedInteractable = aimed;
            CurrentProximityInteractable = nearby;
            if (minimalHud != null)
            {
                minimalHud.SetContextualTarget(aimed, nearby, Engine);
            }
        }

        // -------------------- UGUI TouchLookPad & WeChatTouchBridge Callbacks --------------------

        public void OnTouchLookDelta(Vector2 delta)
        {
            if (HasBlockingModalOpen() || cameraRig == null) return;
            cameraRig.AddLookDelta(delta);
        }

        public bool CanStartTouchHoldAt(Vector2 screenPos)
        {
            if (!CanHammerHere() || Camera.main == null) return false;
            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 8f))
            {
                WorkshopInteractable wi = hit.collider.GetComponentInParent<WorkshopInteractable>();
                if (wi != null) return wi.kind == InteractableKind.Anvil;
                string n = hit.collider.gameObject.name;
                if (n.Contains("Anvil") || n.Contains("SwordBlade")) return true;
            }
            return false;
        }

        public void OnTouchWorldTap(Vector2 screenPos)
        {
            if (HasBlockingModalOpen() || Camera.main == null) return;

            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 12f))
            {
                WorkshopInteractable wi = hit.collider.GetComponentInParent<WorkshopInteractable>();
                if (wi != null)
                {
                    InteractWith(wi);
                    return;
                }

                string hitName = hit.collider.gameObject.name;
                if (hitName.Contains("Anvil") || hitName.Contains("SwordBlade")) { OnStrikeClicked(); return; }
                if (hitName.Contains("Furnace")) { OnPreheatClicked(); return; }
                if (hitName.Contains("TributeBell")) { OnRingBellClicked(); return; }
                if (hitName.Contains("AltarTable")) { OnToggleAltarClicked(); return; }
                if (hitName.Contains("VendingSlot") || hitName.Contains("VendingInsert")) { OnInsertSwordToVendingClicked(); return; }
                if (hitName.Contains("GhostCorner") || hitName.Contains("GhostMerchant"))
                {
                    if (minimalHud != null) minimalHud.ToggleGhostPanel();
                    return;
                }
            }
        }

        public void InteractWith(WorkshopInteractable wi)
        {
            if (wi == null) return;
            switch (wi.kind)
            {
                case InteractableKind.StarterRelic:
                    if (starterRelicTable != null)
                    {
                        string relicId = starterRelicTable.GetRelicIdForSlot(wi.slotIndex);
                        if (!string.IsNullOrEmpty(relicId))
                        {
                            OnSelectStarterRelic(relicId);
                        }
                    }
                    break;
                case InteractableKind.Anvil:
                    OnStrikeClicked();
                    break;
                case InteractableKind.Furnace:
                    OnPreheatClicked();
                    break;
                case InteractableKind.DragonAltar:
                    OnToggleAltarClicked();
                    break;
                case InteractableKind.TributeBell:
                    OnRingBellClicked();
                    break;
                case InteractableKind.SwordRack:
                    CycleSword(1);
                    break;
                case InteractableKind.VendingInsert:
                    OnInsertSwordToVendingClicked();
                    break;
                case InteractableKind.VendingSlot:
                    OnBuyRelicClicked(wi.slotIndex);
                    break;
                case InteractableKind.GhostMerchant:
                    if (minimalHud != null) minimalHud.ToggleGhostPanel();
                    break;
            }
        }

        // -------------------- Hammer Hold Loop --------------------

        public float GetHammerInterval()
        {
            float mult = Engine.GetForgeSpeedMult(Engine.GetSelectedSword());
            if (mult <= 0.01f) mult = 0.01f;
            return Mathf.Max(0.05f, baseHammerInterval / mult);
        }

        private bool CanHammerHere()
        {
            return !HasBlockingModalOpen() && !NeedsStarterRelicChoice();
        }

        private void BeginHammerHold(bool fromSpace, bool fromUiButton)
        {
            if (!CanHammerHere()) return;
            if (!_hammerHeld) _holdRepeatTimer = 0f;
            _hammerHeld = true;
            if (fromSpace) _holdFromSpace = true;
            if (fromUiButton) _holdFromUiButton = true;
        }

        public void BeginButtonHammerHold()
        {
            if (!CanHammerHere()) return;
            OnStrikeClicked();
            BeginHammerHold(false, true);
        }

        public void EndButtonHammerHold()
        {
            if (!_holdFromUiButton) return;
            _holdFromUiButton = false;
            if (!_holdFromSpace)
            {
                _hammerHeld = false;
                _holdRepeatTimer = 0f;
                ReleaseHammerAndSave();
            }
        }

        private void HandleHammerHold()
        {
            if (!_hammerHeld) return;
            if (_holdFromSpace && !Input.GetKey(KeyCode.Space)) _holdFromSpace = false;

            if (!_holdFromSpace && !_holdFromUiButton)
            {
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

        private void StopHammering()
        {
            _hammerHeld = false;
            _holdFromSpace = false;
            _holdFromUiButton = false;
            _holdRepeatTimer = 0f;
            ReleaseHammerAndSave();
        }

        private void ReleaseHammerAndSave()
        {
            if (Engine == null) return;
            bool hadStacks = false;
            for (int i = 0; i < Engine.State.Swords.Count; i++)
            {
                if (Engine.State.Swords[i].DopamineStacks != 0) { hadStacks = true; break; }
            }
            Engine.ReleaseHammer();
            if (hadStacks)
            {
                SaveAndRefresh();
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
            if (list.Count <= 1)
            {
                ShowToast("当前仅有 1 把剑");
                return;
            }
            int idx = list.FindIndex(s => s.Id == Engine.State.SelectedSwordId);
            if (idx < 0) idx = 0;
            idx = (idx + delta + list.Count) % list.Count;
            StopHammering();
            Engine.SelectSword(list[idx].Id);
            var sw = Engine.GetSelectedSword();
            if (sw != null) ShowToast($"已切换至：+{sw.Level} 剑");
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
            if (res.Ok)
            {
                var heat = FindObjectOfType<SwordHeatVfx>();
                if (heat != null) heat.NotifyPreheated();
            }
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnStrikeClicked()
        {
            if (NeedsStarterRelicChoice())
            {
                ShowToast("请先走向右前方遗物台，点击选择免费初始遗物！");
                return;
            }
            if (Engine.State.PendingShatter != null)
            {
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

            // ForgeTax VFX pack (self-contained; auto-boots if missing from scene)
            if (ForgeVfxManager.Instance != null)
            {
                int level = Engine.GetSelectedSword() != null ? Engine.GetSelectedSword().Level : 0;
                Vector3 hit = ForgeVfxManager.Instance.DefaultHitPosition;
                ForgeVfxManager.Instance.PlayHammerStrike(hit, res.Outcome, level);
                ForgeVfxManager.Instance.PlayImpactFeel(res.Outcome);
            }
            else if (cameraRig != null)
            {
                float mag = res.Outcome == StrikeOutcome.GreatSuccess ? 0.08f
                          : (res.Outcome == StrikeOutcome.Destroy || res.Outcome == StrikeOutcome.PendingShatter ? 0.12f : 0.03f);
                cameraRig.TriggerShake(mag, 0.12f);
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
            if (res.Ok && workshopAudio != null)
            {
                workshopAudio.PlayBellChime();
                if (!res.Passed || res.BossStarted) workshopAudio.PlayDragonGrowl();
            }
            if (res.Ok)
            {
                var tributeVfx = FindObjectOfType<TributeVfxController>();
                if (tributeVfx != null) tributeVfx.PlayBellStrike(res);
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

            if (cameraRig != null) cameraRig.TriggerShake(useUltimate ? 0.14f : 0.06f, 0.14f);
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
            ShowToast("新轮回开启：请到右前方遗物台选择免费初始遗物");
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
            if (starterRelicTable != null) starterRelicTable.Refresh(Engine);
            if (workshopAudio == null) workshopAudio = GetComponent<WorkshopAudio>() ?? gameObject.AddComponent<WorkshopAudio>();
            if (minimalHud != null)
            {
                minimalHud.Refresh(Engine, cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard);
                minimalHud.SetContextualTarget(CurrentAimedInteractable, CurrentProximityInteractable, Engine);
            }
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
