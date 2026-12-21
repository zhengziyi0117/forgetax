using UnityEngine;
using UnityEngine.EventSystems;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Central MonoBehaviour bridging ForgeEngine (Pure C#) to all 4 diegetic 3D workshop stations,
    /// camera rig, minimal HUD, mobile touch gestures (tap, hold-to-forge, horizontal swipe),
    /// WeChat rewarded video ads, and cross-platform save service.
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

        [Header("Hammer Timing & Mobile Touch")]
        [Tooltip("Seconds between hammer strikes while holding, before speed relics (原作约 0.64 秒/锤).")]
        public float baseHammerInterval = 0.64f;
        [Tooltip("Minimum horizontal swipe distance (pixels) to switch workshop stations.")]
        public float swipeThresholdPixels = 80f;

        // 多巴胺注射器: hold-to-forge state. Stacks build while the hammer is held and reset on release.
        private bool _hammerHeld;
        private bool _holdFromMouse;
        private bool _holdFromSpace;
        private bool _holdFromTouch;
        private bool _holdFromUiButton;
        private float _holdRepeatTimer;

        // Mobile single-finger touch tracking (tap / long-press hold / horizontal swipe)
        private bool _touchActive;
        private bool _touchIgnoredUi;
        private int _touchFingerId = -1;
        private Vector2 _touchStartPos;
        private float _touchStartTime;
        private bool _touchSwiped;
        private bool _touchStartedAnvilHold;

        private void Awake()
        {
            Input.simulateMouseWithTouches = true;
            Input.multiTouchEnabled = true;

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
            EnsureEventSystemReady();
            ForgeFontProvider.EnsureRuntimeChineseFont(_ =>
            {
                if (minimalHud != null) ForgeFontProvider.ApplyFontToHierarchy(minimalHud.gameObject, false);
                if (wallProbBoard != null) ForgeFontProvider.ApplyFontToHierarchy(wallProbBoard.gameObject, true);
                if (calendarBoard != null) ForgeFontProvider.ApplyFontToHierarchy(calendarBoard.gameObject, true);
            });

            if (workshopAudio == null) workshopAudio = GetComponent<WorkshopAudio>() ?? gameObject.AddComponent<WorkshopAudio>();
            if (minimalHud != null)
            {
                minimalHud.Bind(this);
            }
            RefreshAll();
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
                sim = es.gameObject.AddComponent<StandaloneInputModule>();
            }
            sim.forceModuleActive = true;
        }

        public bool HasBlockingModalOpen()
        {
            if (Engine == null || Engine.State == null) return false;
            var st = Engine.State;
            return st.StarterRelicChoices.Count > 0
                || st.PendingShatter != null
                || st.Boss.Active
                || st.Phase == GamePhase.Victory
                || st.GameOver
                || (minimalHud != null && minimalHud.IsGhostModalOpen);
        }

        private static bool IsPointerOverUi(int fingerId = -1)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;

            if (fingerId >= 0 && es.IsPointerOverGameObject(fingerId)) return true;

            int tc = Input.touchCount;
            for (int i = 0; i < tc; i++)
            {
                if (es.IsPointerOverGameObject(Input.GetTouch(i).fingerId)) return true;
            }

            if (tc == 0 && es.IsPointerOverGameObject()) return true;
            return false;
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
                    SaveService.SaveJson(Engine.SaveToJson());
                }
                RefreshAll();
            }
            else if (Engine.State.Frenzy.Active || frenzyEnded)
            {
                RefreshAll();
            }

            HandleKeyboardInput();
            HandleTouchInput();
            HandleMouseWorldClick();
            HandleHammerHold();
            HandleHammerReleaseWithoutHold();
        }

        /// <summary>
        /// Single taps (HUD strike button, quick clicks) are press + release too: once the input is up
        /// and nothing is being held, 多巴胺注射器 stacks reset.
        /// </summary>
        private void HandleHammerReleaseWithoutHold()
        {
            if (_hammerHeld) return;
            if (Input.touchCount == 0 && (Input.GetMouseButtonUp(0) || Input.GetKeyUp(KeyCode.Space)))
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
            return !HasBlockingModalOpen()
                && (cameraRig == null || cameraRig.CurrentStation == WorkshopStation.AnvilAndProbBoard);
        }

        private void BeginHammerHold(bool fromMouse, bool fromSpace, bool fromTouch = false, bool fromUiButton = false)
        {
            if (!CanHammerHere()) return;
            if (!_hammerHeld) _holdRepeatTimer = 0f;
            _hammerHeld = true;
            if (fromMouse) _holdFromMouse = true;
            if (fromSpace) _holdFromSpace = true;
            if (fromTouch) _holdFromTouch = true;
            if (fromUiButton) _holdFromUiButton = true;
        }

        public void BeginButtonHammerHold()
        {
            if (!CanHammerHere()) return;
            OnStrikeClicked();
            BeginHammerHold(false, false, false, true);
        }

        public void EndButtonHammerHold()
        {
            if (!_holdFromUiButton) return;
            _holdFromUiButton = false;
            if (!_holdFromMouse && !_holdFromSpace && !_holdFromTouch)
            {
                _hammerHeld = false;
                _holdRepeatTimer = 0f;
                ReleaseHammerAndSave();
            }
        }

        private void HandleHammerHold()
        {
            if (!_hammerHeld) return;

            if (_holdFromMouse && !Input.GetMouseButton(0)) _holdFromMouse = false;
            if (_holdFromSpace && !Input.GetKey(KeyCode.Space)) _holdFromSpace = false;
            if (_holdFromTouch && Input.touchCount == 0) _holdFromTouch = false;

            if (!_holdFromMouse && !_holdFromSpace && !_holdFromTouch && !_holdFromUiButton)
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

        /// <summary>Stops any hold and resets 多巴胺注射器 stacks (switch sword, leave anvil, ring bell...).</summary>
        private void StopHammering()
        {
            _hammerHeld = false;
            _holdFromMouse = false;
            _holdFromSpace = false;
            _holdFromTouch = false;
            _holdFromUiButton = false;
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

        // -------------------- Mobile Touch Gestures & 3D World Interaction --------------------

        private void HandleTouchInput()
        {
            int tc = Input.touchCount;
            if (tc <= 0)
            {
                _touchActive = false;
                _touchIgnoredUi = false;
                _touchStartedAnvilHold = false;
                return;
            }

            if (HasBlockingModalOpen())
            {
                _touchActive = false;
                _touchIgnoredUi = true;
                if (_holdFromTouch) StopHammering();
                return;
            }

            Touch t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began)
            {
                if (IsPointerOverUi(t.fingerId))
                {
                    _touchActive = false;
                    _touchIgnoredUi = true;
                    return;
                }
                _touchActive = true;
                _touchIgnoredUi = false;
                _touchFingerId = t.fingerId;
                _touchStartPos = t.position;
                _touchStartTime = Time.unscaledTime;
                _touchSwiped = false;
                _touchStartedAnvilHold = false;
                return;
            }

            if (!_touchActive || _touchIgnoredUi || t.fingerId != _touchFingerId) return;

            if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                Vector2 delta = t.position - _touchStartPos;
                float absX = Mathf.Abs(delta.x);
                float absY = Mathf.Abs(delta.y);

                if (!_touchSwiped && absX >= swipeThresholdPixels && absX > absY * 1.15f)
                {
                    _touchSwiped = true;
                    if (_touchStartedAnvilHold)
                    {
                        _touchStartedAnvilHold = false;
                        StopHammering();
                    }
                    if (delta.x > 0f) TurnLeft();
                    else TurnRight();
                    return;
                }

                // Long-press on the anvil/sword area triggers continuous hold-to-forge
                if (!_touchSwiped && !_touchStartedAnvilHold && CanHammerHere()
                    && (Time.unscaledTime - _touchStartTime) >= 0.22f && delta.magnitude < 45f)
                {
                    _touchStartedAnvilHold = true;
                    OnStrikeClicked();
                    BeginHammerHold(false, false, true, false);
                }
                return;
            }

            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (_touchStartedAnvilHold)
                {
                    _touchStartedAnvilHold = false;
                    _holdFromTouch = false;
                    if (!_holdFromMouse && !_holdFromSpace && !_holdFromUiButton)
                    {
                        _hammerHeld = false;
                        ReleaseHammerAndSave();
                    }
                }
                else if (!_touchSwiped && t.phase == TouchPhase.Ended)
                {
                    HandleWorldTapAt(t.position, false);
                }

                _touchActive = false;
                _touchIgnoredUi = false;
                _touchFingerId = -1;
            }
        }

        private void HandleKeyboardInput()
        {
            if (HasBlockingModalOpen()) return;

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

        private void HandleMouseWorldClick()
        {
            // When real touch input is active, HandleTouchInput owns all 3D taps & swipes.
            if (Input.touchCount > 0) return;
            if (HasBlockingModalOpen()) return;
            if (!Input.GetMouseButtonDown(0)) return;
            if (IsPointerOverUi()) return;

            HandleWorldTapAt(Input.mousePosition, true);
        }

        private void HandleWorldTapAt(Vector2 screenPos, bool allowMouseHold)
        {
            if (Camera.main == null) return;

            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 25f))
            {
                string hitName = hit.collider.gameObject.name;
                if (hitName.Contains("Anvil") || hitName.Contains("SwordBlade"))
                {
                    OnStrikeClicked();
                    if (allowMouseHold) BeginHammerHold(true, false);
                    return;
                }
                if (hitName.Contains("Furnace"))
                {
                    OnPreheatClicked();
                    return;
                }
                if (hitName.Contains("TributeBell"))
                {
                    OnRingBellClicked();
                    return;
                }
                if (hitName.Contains("AltarTable"))
                {
                    OnToggleAltarClicked();
                    return;
                }
                if (hitName.Contains("VendingSlot"))
                {
                    OnInsertSwordToVendingClicked();
                    return;
                }
                if (hitName.Contains("GhostCorner"))
                {
                    if (workshopAudio == null) workshopAudio = GetComponent<WorkshopAudio>() ?? gameObject.AddComponent<WorkshopAudio>();
                    if (minimalHud != null) minimalHud.ToggleGhostPanel();
                    return;
                }
            }

            // Friendly mobile fallback: tapping the center 2D sword sprite on the Anvil station strikes even if outside the 3D anvil collider.
            if (CanHammerHere()
                && screenPos.x > Screen.width * 0.14f && screenPos.x < Screen.width * 0.86f
                && screenPos.y > Screen.height * 0.20f && screenPos.y < Screen.height * 0.82f)
            {
                OnStrikeClicked();
                if (allowMouseHold) BeginHammerHold(true, false);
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
            if (res.Ok && workshopAudio != null)
            {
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
