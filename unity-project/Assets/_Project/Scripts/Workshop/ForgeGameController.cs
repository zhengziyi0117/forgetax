using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using ForgeTax.Audio;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.UI;
using ForgeTax.VFX;

namespace ForgeTax.Workshop
{
    public enum SwordCarryLocation
    {
        OnSwordRack = 0,
        InPlayerHand = 1,
        OnAnvil = 2,
        InFurnace = 3,
        OnDragonAltar = 4
    }

    /// <summary>
    /// Central MonoBehaviour bridging ForgeEngine (pure C# core) to the 3D first-person workshop,
    /// 1:1 physical sword carry & station loop, anti-stuck mobile forge input, and WeChat touch.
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
        public SwordRackStation swordRackStation;

        [Header("UI & Platform")]
        public MinimalHudController minimalHud;
        public RelicTriggerPopupController relicTriggerPopups;
        public WeChatAdService adService;
        public WorkshopAudio workshopAudio;
        public WorkshopHoverAndBeacon hoverAndBeacon;

        public ForgeEngine Engine { get; private set; }
        public WorkshopInteractable CurrentAimedInteractable { get; private set; }
        public WorkshopInteractable CurrentProximityInteractable { get; private set; }
        public SwordCarryLocation SwordLocation { get; private set; } = SwordCarryLocation.OnSwordRack;
        public FirstPersonHeldSword HeldSwordVisual { get; private set; }

        /// <summary>Only set true inside automated probes simulating a continuous hardware touch.</summary>
        public static bool TestSimulateHardwarePress;

        public bool IsHammerHeld => _hammerHeld || _holdFromUiButton || _holdFromSpace;
        public bool IsTributeCutscenePlaying => _isTributeCutscenePlaying;

        /// <summary>Probe-only: simulate the tribute cutscene input lock in EditMode (where the coroutine never runs).</summary>
        public void SetTributeCutscenePlayingForTest(bool playing) => _isTributeCutscenePlaying = playing;

        /// <summary>Ids of swords delivered on the most recent tribute settlement (carryover swords excluded).</summary>
        public HashSet<int> LastMorningDeliveryNewSwordIds { get; private set; }
        public int TotalStrikesExecuted { get; private set; }

        [Header("Hammer Timing & Proximity")]
        [Tooltip("Base seconds between auto-strikes while holding the forge button past the hold threshold.")]
        public float baseHammerInterval = 0.64f;
        public float proximityInteractRadius = 2.8f;

        private readonly List<WorkshopInteractable> _allInteractables = new List<WorkshopInteractable>(24);
        private bool _hammerHeld;
        private bool _holdFromSpace;
        private bool _holdFromUiButton;
        private float _holdRepeatTimer;
        private bool _isTributeCutscenePlaying;
        private Coroutine _tributeCutsceneRoutine;
        private BellSettlementResult _pendingCutsceneResult;
        private readonly HashSet<int> _swordIdsBeforeTribute = new HashSet<int>();
        private Transform _rackTransform;
        private Transform _anvilHitTransform;
        private Transform _tributeBellTransform;
        private SwordHeatVfx _swordHeatVfx;
        private TributeVfxController _tributeVfx;
        private float _realtimeUiTimer;
        private const float RealtimeUiRefreshInterval = 0.1f;
        private bool _saveDirty;
        private bool _metaDirty;
        private float _saveDebounceTimer;
        private const float SaveDebounceInterval = 1.5f;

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

            SyncInitialSwordLocation();
        }

        private void Start()
        {
            DynamicGI.UpdateEnvironment();
            EnsureEventSystemReady();
            CacheInteractables();
            CacheSceneTargets();
            EnsureHeldSwordVisual();
            EnsureHoverAndBeacon();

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
            if (Application.isPlaying && swordRackStation != null && Engine != null && Engine.State != null && Engine.State.Day == 1)
            {
                swordRackStation.PlayMorningDelivery(false, cameraRig);
            }
        }

        public void InitializeForProbe(ForgeEngine engine)
        {
            Engine = engine;
            TotalStrikesExecuted = 0;
            StopHammering();
            CacheInteractables();
            CacheSceneTargets();
            EnsureHeldSwordVisual();
            EnsureHoverAndBeacon();
            SyncInitialSwordLocation();
            RefreshAll();
        }

        private void SyncInitialSwordLocation()
        {
            if (Engine == null || Engine.State == null) return;
            EnsureFreshSwordAvailable();
            var sw = Engine.GetSelectedSword();
            if (sw != null && sw.OnAltar)
                SwordLocation = SwordCarryLocation.OnDragonAltar;
            else
                SwordLocation = SwordCarryLocation.OnSwordRack;
        }

        private void EnsureFreshSwordAvailable()
        {
            if (Engine == null || Engine.State == null) return;
            if (Engine.State.Swords.Count == 0)
            {
                Engine.SpawnNewSword(0);
            }
            if (Engine.GetSelectedSword() == null && Engine.State.Swords.Count > 0)
            {
                Engine.SelectSword(Engine.State.Swords[0].Id);
            }
        }

        public FirstPersonHeldSword EnsureHeldSwordVisual()
        {
            if (HeldSwordVisual != null) return HeldSwordVisual;
            Camera cam = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>(true) : null;
            if (cam == null) cam = Camera.main ?? FindObjectOfType<Camera>();
            if (cam == null) return null;

            HeldSwordVisual = cam.GetComponent<FirstPersonHeldSword>();
            if (HeldSwordVisual == null)
            {
                HeldSwordVisual = cam.gameObject.AddComponent<FirstPersonHeldSword>();
            }
            HeldSwordVisual.Initialize(cameraRig);
            return HeldSwordVisual;
        }

        private void CacheSceneTargets()
        {
            GameObject rack = GameObject.Find("Station_SwordRack");
            if (rack != null)
            {
                _rackTransform = rack.transform;
                if (swordRackStation == null) swordRackStation = rack.GetComponent<SwordRackStation>();
            }
            else
            {
                _rackTransform = null;
            }

            GameObject anvilHit = GameObject.Find("Anvil_InteractHit");
            _anvilHitTransform = anvilHit != null ? anvilHit.transform : null;

            GameObject bell = GameObject.Find("TributeBell");
            _tributeBellTransform = bell != null ? bell.transform : null;

            _swordHeatVfx = FindObjectOfType<SwordHeatVfx>(true);
            _tributeVfx = FindObjectOfType<TributeVfxController>(true);
        }

        private void RefreshRackSwords()
        {
            if (swordRackStation != null)
            {
                swordRackStation.RefreshRackSwords(Engine, SwordLocation);
            }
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

        private void OnDisable()
        {
            AbortTributeCutsceneIfPlaying();
            StopHammering();
            FlushPendingSave();
        }

        /// <summary>
        /// P1 safety: if the tribute cutscene is interrupted (component disabled, coroutine exception),
        /// release the input lock, restore the altar/claw rig and finish settlement so state never desyncs.
        /// </summary>
        private void AbortTributeCutsceneIfPlaying()
        {
            if (!_isTributeCutscenePlaying && _tributeCutsceneRoutine == null) return;
            if (_tributeCutsceneRoutine != null)
            {
                StopCoroutine(_tributeCutsceneRoutine);
                _tributeCutsceneRoutine = null;
            }
            _isTributeCutscenePlaying = false;
            if (dragonAltarStation != null) dragonAltarStation.EndCutsceneOverride();
            if (_pendingCutsceneResult != null)
            {
                var pending = _pendingCutsceneResult;
                _pendingCutsceneResult = null;
                CompleteTributeSettlement(pending, triggerMorningDelivery: false);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                StopHammering();
                FlushPendingSave();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                StopHammering();
                FlushPendingSave();
            }
        }

        private void OnDestroy()
        {
            StopHammering();
            FlushPendingSave();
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
                || (minimalHud != null && (minimalHud.IsGhostModalOpen || minimalHud.IsMenuModalOpen));
        }

        private void Update()
        {
            if (Engine == null) return;

            bool frenzyEnded = Engine.TickFrenzy(Time.deltaTime);
            if (cameraRig != null)
            {
                cameraRig.SetFrenzy(Engine.State.Frenzy.Active);
            }

            if (_saveDirty)
            {
                _saveDebounceTimer += Time.deltaTime;
                if (_saveDebounceTimer >= SaveDebounceInterval)
                {
                    FlushPendingSave();
                }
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
                    _realtimeUiTimer = 0f;
                    SaveAndRefresh();
                }
                else
                {
                    _realtimeUiTimer += Time.deltaTime;
                    if (_realtimeUiTimer >= RealtimeUiRefreshInterval)
                    {
                        _realtimeUiTimer = 0f;
                        RefreshRealtimeTimers();
                    }
                }
            }
            else if (frenzyEnded)
            {
                _realtimeUiTimer = 0f;
                RefreshAll();
            }
            else if (Engine.State.Frenzy.Active)
            {
                _realtimeUiTimer += Time.deltaTime;
                if (_realtimeUiTimer >= RealtimeUiRefreshInterval)
                {
                    _realtimeUiTimer = 0f;
                    RefreshRealtimeTimers();
                }
            }
            else
            {
                _realtimeUiTimer = 0f;
            }

            if (_isTributeCutscenePlaying || HasBlockingModalOpen())
            {
                if (_hammerHeld) StopHammering();
                if (cameraRig != null) cameraRig.SetMoveInput(Vector2.zero);
                UpdateContextualTargets(null, null);
                return;
            }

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
                ExecuteSingleForgeStrike();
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
            UpdateOnboardingGuidanceVisuals();

            if (_hammerHeld || _holdFromUiButton || _holdFromSpace)
            {
                HandleHammerHold(Time.deltaTime);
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

        public WorkshopHoverAndBeacon EnsureHoverAndBeacon()
        {
            if (hoverAndBeacon == null)
            {
                hoverAndBeacon = GetComponent<WorkshopHoverAndBeacon>() ?? gameObject.AddComponent<WorkshopHoverAndBeacon>();
            }
            return hoverAndBeacon;
        }

        public void SetContextualTargetsForTest(WorkshopInteractable aimed, WorkshopInteractable nearby)
        {
            CurrentAimedInteractable = aimed;
            CurrentProximityInteractable = nearby;
            EnsureHoverAndBeacon().SetHoveredInteractable(HasBlockingModalOpen() ? null : aimed);
            if (minimalHud != null)
            {
                minimalHud.SetContextualTarget(aimed, nearby, Engine);
                minimalHud.Refresh(Engine, cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard);
            }
            UpdateOnboardingGuidanceVisuals();
        }

        private void UpdateContextualTargets(WorkshopInteractable aimed, WorkshopInteractable nearby)
        {
            if (CurrentAimedInteractable == aimed && CurrentProximityInteractable == nearby) return;
            CurrentAimedInteractable = aimed;
            CurrentProximityInteractable = nearby;
            EnsureHoverAndBeacon().SetHoveredInteractable(HasBlockingModalOpen() ? null : aimed);
            if (minimalHud != null)
            {
                minimalHud.SetContextualTarget(aimed, nearby, Engine);
            }
        }

        public void UpdateOnboardingGuidanceVisuals()
        {
            int step = minimalHud != null ? minimalHud.GetDay1OnboardingStep(Engine) : 0;
            bool active = step > 0 && !HasBlockingModalOpen();
            Vector3 targetPos = ResolveOnboardingTargetWorldPos(step);
            EnsureHoverAndBeacon().UpdateOnboardingBeacon(targetPos, active);
            if (minimalHud != null && cameraRig != null)
            {
                float angle = active ? cameraRig.ComputeHorizontalAngleTo(targetPos) : 0f;
                minimalHud.UpdateEdgeDirectionArrows(active, angle);
            }
        }

        private Vector3 ResolveOnboardingTargetWorldPos(int step)
        {
            switch (step)
            {
                case 1:
                    if (starterRelicTable != null) return starterRelicTable.transform.position + new Vector3(0.18f, 2.02f, 0f);
                    return new Vector3(-3.54f, 2.02f, 1.35f);
                case 2:
                {
                    if (_rackTransform != null) return _rackTransform.position + new Vector3(0.18f, 2.05f, 0f);
                    return new Vector3(-3.54f, 2.05f, -1.45f);
                }
                case 3:
                case 4:
                {
                    if (_anvilHitTransform != null) return _anvilHitTransform.position + new Vector3(0f, 0.95f, 0f);
                    return new Vector3(-0.74f, 1.95f, 2.48f);
                }
                case 5:
                    if (SwordLocation == SwordCarryLocation.OnDragonAltar)
                    {
                        if (_tributeBellTransform != null) return _tributeBellTransform.position + new Vector3(0f, 0.95f, 0f);
                        return new Vector3(2.38f, 1.85f, -2.68f);
                    }
                    if (dragonAltarStation != null) return dragonAltarStation.transform.position + new Vector3(0f, 1.85f, 0.35f);
                    return new Vector3(1.42f, 1.85f, -3.15f);
                default:
                    return Vector3.zero;
            }
        }

        // -------------------- UGUI TouchLookPad & WeChatTouchBridge Callbacks --------------------

        public void OnTouchLookDelta(Vector2 delta)
        {
            if (_isTributeCutscenePlaying || HasBlockingModalOpen() || cameraRig == null) return;
            cameraRig.AddLookDelta(delta);
        }

        public bool CanStartTouchHoldAt(Vector2 screenPos)
        {
            if (_isTributeCutscenePlaying) return false;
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
            if (_isTributeCutscenePlaying) return;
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
                if (hitName.Contains("Anvil") || hitName.Contains("SwordBlade"))
                {
                    if (SwordLocation == SwordCarryLocation.InPlayerHand) OnPlaceSwordOnAnvil();
                    else if (SwordLocation == SwordCarryLocation.OnAnvil) ExecuteSingleForgeStrike();
                    else ShowToast("请先前往西南剑架拿起铁剑");
                    return;
                }
                if (hitName.Contains("Furnace")) { OnPreheatClicked(); return; }
                if (hitName.Contains("TributeBell")) { OnRingBellClicked(); return; }
                if (hitName.Contains("AltarTable"))
                {
                    if (SwordLocation == SwordCarryLocation.InPlayerHand) OnPlaceSwordOnAltar();
                    else if (SwordLocation == SwordCarryLocation.OnDragonAltar) OnPickUpSwordFromAltar();
                    else ShowToast("请先手持铁剑，再放上巨龙祭坛");
                    return;
                }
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
            if (wi == null || _isTributeCutscenePlaying) return;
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
                    if (SwordLocation == SwordCarryLocation.InPlayerHand) OnPlaceSwordOnAnvil();
                    else if (SwordLocation == SwordCarryLocation.OnAnvil) ExecuteSingleForgeStrike();
                    else ShowToast("请先前往西南剑架拿起铁剑");
                    break;
                case InteractableKind.Furnace:
                    OnPreheatClicked();
                    break;
                case InteractableKind.DragonAltar:
                    if (SwordLocation == SwordCarryLocation.InPlayerHand) OnPlaceSwordOnAltar();
                    else if (SwordLocation == SwordCarryLocation.OnDragonAltar) OnPickUpSwordFromAltar();
                    else ShowToast("请先手持铁剑，再放上巨龙祭坛");
                    break;
                case InteractableKind.TributeBell:
                    OnRingBellClicked();
                    break;
                case InteractableKind.SwordRack:
                    OnPickUpSwordFromRack(wi.slotIndex);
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

        // -------------------- Anti-Stuck Hammer Hold Loop (P0-1) --------------------

        public float GetHammerInterval()
        {
            float mult = Engine.GetForgeSpeedMult(Engine.GetSelectedSword());
            if (mult <= 0.01f) mult = 0.01f;
            return Mathf.Max(0.05f, baseHammerInterval / mult);
        }

        public bool CanHammerHere()
        {
            return !HasBlockingModalOpen()
                && !NeedsStarterRelicChoice()
                && SwordLocation == SwordCarryLocation.OnAnvil;
        }

        private void BeginHammerHold(bool fromSpace, bool fromUiButton)
        {
            if (_isTributeCutscenePlaying) return;
            if (!CanHammerHere()) return;
            if (!_hammerHeld) _holdRepeatTimer = 0f;
            _hammerHeld = true;
            if (fromSpace) _holdFromSpace = true;
            if (fromUiButton) _holdFromUiButton = true;
        }

        /// <summary>
        /// Called ONLY after continuous hold exceeds the threshold (>= 0.45s).
        /// Single tap NEVER calls this — single tap calls ExecuteSingleForgeStrike() directly.
        /// </summary>
        public void BeginButtonHammerHold()
        {
            if (!CanHammerHere()) return;
            BeginHammerHold(false, true);
        }

        public void EndButtonHammerHold()
        {
            if (!_holdFromUiButton && !_hammerHeld) return;
            _holdFromUiButton = false;
            if (!_holdFromSpace)
            {
                _hammerHeld = false;
                _holdRepeatTimer = 0f;
                ReleaseHammerAndSave();
            }
        }

        public void TickHammerWatchdogForTest(float dt)
        {
            HandleHammerHold(dt);
        }

        private void HandleHammerHold(float dt)
        {
            if (!_hammerHeld && !_holdFromUiButton && !_holdFromSpace) return;
            if (_holdFromSpace && !Input.GetKey(KeyCode.Space)) _holdFromSpace = false;

            // Per-frame watchdog failsafe: if no touch or mouse button is actually down,
            // immediately cancel any UI button hold so WeChat can NEVER get stuck auto-forging.
            bool hardwarePressed = Input.GetMouseButton(0)
                || Input.touchCount > 0
                || WeChatTouchBridge.HasActiveDirectTouch
                || TestSimulateHardwarePress
                || HoldStrikeTrigger.TestSimulateHardwarePress;
            if (_holdFromUiButton && !hardwarePressed)
            {
                StopHammering();
                return;
            }

            if (!_holdFromSpace && !_holdFromUiButton)
            {
                StopHammering();
                return;
            }

            if (!CanHammerHere() || Engine.State.PendingShatter != null || Engine.State.GameOver)
            {
                StopHammering();
                return;
            }

            _holdRepeatTimer += dt;
            float interval = GetHammerInterval();
            int guard = 0;
            while (_hammerHeld && _holdRepeatTimer >= interval && guard++ < 4)
            {
                _holdRepeatTimer -= interval;
                ExecuteSingleForgeStrike();
                if (!CanHammerHere() || Engine.State.PendingShatter != null) break;
                interval = GetHammerInterval();
            }
        }

        public void StopHammering()
        {
            bool wasActive = _hammerHeld || _holdFromSpace || _holdFromUiButton;
            _hammerHeld = false;
            _holdFromSpace = false;
            _holdFromUiButton = false;
            _holdRepeatTimer = 0f;
            if (wasActive) ReleaseHammerAndSave();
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
            else if (_saveDirty)
            {
                FlushPendingSave();
            }
        }

        // -------------------- Station Navigation --------------------

        public void TurnLeft()
        {
            if (_isTributeCutscenePlaying) return;
            if (cameraRig != null) cameraRig.TurnLeft();
            RefreshAll();
        }

        public void TurnRight()
        {
            if (_isTributeCutscenePlaying) return;
            if (cameraRig != null) cameraRig.TurnRight();
            RefreshAll();
        }

        public void CycleSword(int delta)
        {
            if (_isTributeCutscenePlaying) return;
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
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayUiClick();
            var sw = Engine.GetSelectedSword();
            if (sw != null) ShowToast($"已切换至：+{sw.Level} 剑");
            RefreshAll();
        }

        // -------------------- 1:1 Physical Sword Carry Actions (P0-2) --------------------

        public void OnPickUpSwordFromRack(int slotIndex = -1)
        {
            if (_isTributeCutscenePlaying) return;
            if (NeedsStarterRelicChoice())
            {
                ShowToast("请先前往西墙遗物架选择 1 件免费初始遗物！");
                return;
            }
            EnsureFreshSwordAvailable();

            if (SwordLocation == SwordCarryLocation.InPlayerHand)
            {
                SwordLocation = SwordCarryLocation.OnSwordRack;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                ShowToast("已将铁剑放回剑架");
                RefreshAll();
                return;
            }

            if (SwordLocation == SwordCarryLocation.OnSwordRack || SwordLocation == SwordCarryLocation.OnDragonAltar)
            {
                int pickedId = swordRackStation != null ? swordRackStation.GetSwordIdAtSlot(slotIndex) : -1;
                if (pickedId >= 0)
                {
                    Engine.SelectSword(pickedId);
                }
                else
                {
                    var fallback = Engine.State.Swords.Find(s => !s.OnAltar);
                    if (fallback != null) Engine.SelectSword(fallback.Id);
                    else
                    {
                        ShowToast("剑架上已无剩余铁剑");
                        return;
                    }
                }
                var sw = Engine.GetSelectedSword();
                if (sw == null) return;
                SwordLocation = SwordCarryLocation.InPlayerHand;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
                ShowToast($"已拿起 +{sw.Level} 铁剑，前往北墙铁砧放下锻造");
                RefreshAll();
                return;
            }

            ShowToast("当前铁剑已在铁砧上");
        }

        public void OnPlaceSwordOnAnvil()
        {
            if (_isTributeCutscenePlaying) return;
            if (NeedsStarterRelicChoice())
            {
                ShowToast("请先前往西墙遗物架选择 1 件免费初始遗物！");
                return;
            }
            if (SwordLocation != SwordCarryLocation.InPlayerHand)
            {
                ShowToast("请先前往西南剑架拿起铁剑");
                return;
            }
            var sw = Engine.GetSelectedSword();
            if (sw == null) return;

            SwordLocation = SwordCarryLocation.OnAnvil;
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            ShowToast($"已将 +{sw.Level} 铁剑放上铁砧，点击挥锤锻造");
            RefreshAll();
        }

        public void OnPickUpSwordFromAnvil()
        {
            if (_isTributeCutscenePlaying) return;
            if (SwordLocation != SwordCarryLocation.OnAnvil)
            {
                ShowToast("铁砧上当前没有铁剑");
                return;
            }
            StopHammering();
            SwordLocation = SwordCarryLocation.InPlayerHand;
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
            var sw = Engine.GetSelectedSword();
            ShowToast(sw != null
                ? $"已拿起 +{sw.Level} 铁剑，可前往熔炉、售货机或南墙龙祭坛"
                : "已拿起铁剑");
            RefreshAll();
        }

        public void OnPlaceSwordOnAltar()
        {
            if (_isTributeCutscenePlaying) return;
            if (SwordLocation != SwordCarryLocation.InPlayerHand)
            {
                ShowToast("请先手持铁剑，再放上巨龙祭坛");
                return;
            }
            var sw = Engine.GetSelectedSword();
            if (sw == null) return;

            var res = Engine.SubmitSwordToTribute(sw.Id, true);
            if (res.Ok)
            {
                SwordLocation = SwordCarryLocation.OnDragonAltar;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            }
            ShowToast(res.Ok ? "已将铁剑放上祭坛，敲响金钟完成纳贡" : res.Reason);
            SaveAndRefresh();
        }

        public void OnPickUpSwordFromAltar()
        {
            if (_isTributeCutscenePlaying) return;
            var sw = Engine.State.Swords.Find(s => s.OnAltar);
            if (sw == null)
            {
                ShowToast("祭坛上没有可取回的铁剑");
                return;
            }
            Engine.SelectSword(sw.Id);
            var res = Engine.SubmitSwordToTribute(sw.Id, false);
            if (res.Ok)
            {
                SwordLocation = SwordCarryLocation.InPlayerHand;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
            }
            ShowToast(res.Ok ? $"已从祭坛拿起 +{sw.Level} 铁剑" : res.Reason);
            SaveAndRefresh();
        }

        // -------------------- Core Gameplay Actions --------------------

        public void OnSelectStarterRelic(string relicId)
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.SelectStarterRelic(relicId);
            if (res.Ok && WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayRelicPickup();
            ShowToast(res.Ok ? res.Message + " · 请前往西南剑架拿起铁剑" : res.Reason);
            SaveAndRefresh();
        }

        public void OnPreheatClicked()
        {
            if (_isTributeCutscenePlaying) return;
            if (SwordLocation != SwordCarryLocation.InPlayerHand && SwordLocation != SwordCarryLocation.OnAnvil)
            {
                ShowToast("请先从西南剑架拿起铁剑，再到熔炉加热");
                return;
            }
            var res = Engine.PreheatSword();
            if (res.Ok)
            {
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayPreheat();
                if (_swordHeatVfx != null) _swordHeatVfx.NotifyPreheated();
            }
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        /// <summary>
        /// Executes strictly ONE crisp hammer strike on the sword resting on the Anvil.
        /// Never latches into continuous auto-forging.
        /// </summary>
        public void ExecuteSingleForgeStrike()
        {
            if (_isTributeCutscenePlaying) return;
            if (NeedsStarterRelicChoice())
            {
                ShowToast("请先前往西墙遗物架选择免费初始遗物！");
                return;
            }
            if (SwordLocation != SwordCarryLocation.OnAnvil)
            {
                ShowToast(SwordLocation == SwordCarryLocation.InPlayerHand
                    ? "请先点击「放上铁砧」再挥锤锻造"
                    : "请先前往西南剑架拿起铁剑，再放到铁砧上锻造");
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

            TotalStrikesExecuted++;

            if (WorkshopAudioManager.Instance != null)
            {
                WorkshopAudioManager.Instance.PlayStrike(res.Outcome);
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

            if (res.Outcome == StrikeOutcome.Destroy)
            {
                StopHammering();
                EnsureFreshSwordAvailable();
                SwordLocation = SwordCarryLocation.OnSwordRack;
            }

            string msg;
            switch (res.Outcome)
            {
                case StrikeOutcome.GreatSuccess: msg = $"大成功！+{res.SwordLevel}（剑值×2.5）"; break;
                case StrikeOutcome.Success: msg = $"锻造成功！+{res.SwordLevel}"; break;
                case StrikeOutcome.Maintain: msg = $"维持不变 (+{res.SwordLevel})"; break;
                case StrikeOutcome.Damage: msg = $"损伤降级 (+{res.SwordLevel})"; break;
                case StrikeOutcome.PendingShatter: msg = "剑胚即将碎裂！请选择是否使用道具挽回"; break;
                default: msg = "剑胚碎裂！新剑胚已送至西南剑架"; break;
            }

            if (!string.IsNullOrEmpty(res.RelicTriggered)) msg = res.RelicTriggered;
            else if (res.FrenzyJustStarted) msg = "入神开启！4秒免碎狂敲！";
            else if (res.Duplicated) msg += " · 双生印复制成功！";

            if (relicTriggerPopups != null)
            {
                relicTriggerPopups.ShowFromStrike(res, Engine);
            }

            ShowToast(msg);
            if (res.Outcome == StrikeOutcome.Destroy || res.Outcome == StrikeOutcome.PendingShatter)
            {
                MarkSaveDirty(true);
                FlushPendingSave();
                RefreshAll();
            }
            else
            {
                MarkSaveDirty(true);
                RefreshAll();
            }
        }

        public void OnStrikeClicked() => ExecuteSingleForgeStrike();

        public void OnUseRegretClockClicked()
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.UseRegretClock();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRescueWithDragonScaleClicked()
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.RescueShatterWithDragonScale();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnConfirmShatterClicked()
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.ConfirmPendingShatter();
            if (res.Ok)
            {
                StopHammering();
                EnsureFreshSwordAvailable();
                SwordLocation = SwordCarryLocation.OnSwordRack;
            }
            ShowToast(res.Ok ? res.Message + " · 新剑胚已送至西南剑架" : res.Reason);
            SaveAndRefresh();
        }

        public void OnToggleAltarClicked()
        {
            if (_isTributeCutscenePlaying) return;
            if (SwordLocation == SwordCarryLocation.InPlayerHand)
                OnPlaceSwordOnAltar();
            else if (SwordLocation == SwordCarryLocation.OnDragonAltar)
                OnPickUpSwordFromAltar();
            else
                ShowToast("请先手持铁剑，再放上巨龙祭坛");
        }

        public void OnRingBellClicked()
        {
            if (_isTributeCutscenePlaying) return;
            StopHammering();

            // Snapshot how many 3D swords are resting on the altar BEFORE Engine settles & clears them
            int altarCountSnapshot = 0;
            if (Engine != null && Engine.State != null && Engine.State.Swords != null)
            {
                for (int i = 0; i < Engine.State.Swords.Count; i++)
                {
                    if (Engine.State.Swords[i].OnAltar) altarCountSnapshot++;
                }
            }

            _swordIdsBeforeTribute.Clear();
            if (Engine != null && Engine.State != null && Engine.State.Swords != null)
            {
                for (int i = 0; i < Engine.State.Swords.Count; i++) _swordIdsBeforeTribute.Add(Engine.State.Swords[i].Id);
            }

            var res = Engine.RingTributeBell();
            if (!res.Ok)
            {
                ShowToast(res.Reason);
                return;
            }

            // Runtime PlayMode: play the full ~3.0s dragon tribute cutscene + next-morning 3-sword delivery
            if (Application.isPlaying && isActiveAndEnabled)
            {
                if (_tributeCutsceneRoutine != null) StopCoroutine(_tributeCutsceneRoutine);
                _tributeCutsceneRoutine = StartCoroutine(PlayTributeCutsceneRoutine(res, altarCountSnapshot));
                return;
            }

            // EditMode / headless probe fallback: immediate audio + VFX + settlement
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayBell();
            else if (workshopAudio != null) workshopAudio.PlayBellChime();
            if (!res.Passed || res.BossStarted)
            {
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayDragonGrowl();
                else if (workshopAudio != null) workshopAudio.PlayDragonGrowl();
            }
            if (_tributeVfx != null) _tributeVfx.PlayBellStrike(res);
            CompleteTributeSettlement(res, triggerMorningDelivery: false);
        }

        private IEnumerator PlayTributeCutsceneRoutine(BellSettlementResult res, int altarCountSnapshot)
        {
            _isTributeCutscenePlaying = true;
            _pendingCutsceneResult = res;
            try
            {
                if (cameraRig != null) cameraRig.SetMoveInput(Vector2.zero);

                // 0.0s: Bell strike sound + shockwave + lock altar visuals to pre-settlement sword snapshot
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayBell();
                else if (workshopAudio != null) workshopAudio.PlayBellChime();
                if (_tributeVfx != null) _tributeVfx.PlayBellStrike(res);
                if (dragonAltarStation != null)
                {
                    dragonAltarStation.BeginCutsceneOverride(altarCountSnapshot, res.Passed);
                }

                bool reactionPlayed = false;
                bool fadeTriggered = false;
                bool settled = false;
                float elapsed = 0f;
                const float totalDuration = 3.05f;

                while (elapsed < totalDuration)
                {
                    elapsed += Time.deltaTime;

                    if (dragonAltarStation != null && !settled)
                    {
                        dragonAltarStation.ApplyCutscenePose(elapsed, res.Passed, altarCountSnapshot);
                    }

                    // 1.45s: Dragon reaction (gold coin spray if passed, growl + shake + red seal if missed)
                    if (!reactionPlayed && elapsed >= 1.45f)
                    {
                        reactionPlayed = true;
                        if (res.Passed)
                        {
                            if (dragonAltarStation != null) dragonAltarStation.PlayCoinBurst();
                            ShowToast($"巨龙收下贡品！+{ForgeData.FormatGold(res.GoldEarned)} G");
                        }
                        else
                        {
                            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayDragonGrowl();
                            else if (workshopAudio != null) workshopAudio.PlayDragonGrowl();
                            if (cameraRig != null) cameraRig.TriggerShake(0.18f, 0.35f);
                            if (dragonAltarStation != null) dragonAltarStation.Refresh(Engine);
                            ShowToast($"纳贡不足！巨龙震怒 ({res.DragonRage}/3)");
                        }
                    }

                    // 2.15s: 0.35s black screen fade to next morning
                    if (!fadeTriggered && elapsed >= 2.15f)
                    {
                        fadeTriggered = true;
                        if (minimalHud != null) minimalHud.PlayRestartFadeTransition(0.45f);
                    }

                    // 2.48s: Settle next-day state & kick off morning 3-sword delivery (angry throw if missed quota!)
                    if (!settled && elapsed >= 2.48f)
                    {
                        settled = true;
                        if (dragonAltarStation != null) dragonAltarStation.EndCutsceneOverride();
                        _pendingCutsceneResult = null;
                        CompleteTributeSettlement(res, triggerMorningDelivery: !res.GameOver && !res.BossStarted);
                    }

                    yield return null;
                }

                if (!settled)
                {
                    settled = true;
                    if (dragonAltarStation != null) dragonAltarStation.EndCutsceneOverride();
                    _pendingCutsceneResult = null;
                        CompleteTributeSettlement(res, triggerMorningDelivery: !res.GameOver && !res.BossStarted);
                }

            }
            finally
            {
                // Always release the input lock and restore altar/claw state, even if the routine throws or is stopped.
                if (dragonAltarStation != null) dragonAltarStation.EndCutsceneOverride();
                if (_pendingCutsceneResult != null)
                {
                    var pending = _pendingCutsceneResult;
                    _pendingCutsceneResult = null;
                    CompleteTributeSettlement(pending, triggerMorningDelivery: !pending.GameOver && !pending.BossStarted);
                }
                _isTributeCutscenePlaying = false;
                _tributeCutsceneRoutine = null;
            }
        }

        private void CompleteTributeSettlement(BellSettlementResult res, bool triggerMorningDelivery)
        {
            EnsureFreshSwordAvailable();
            SwordLocation = SwordCarryLocation.OnSwordRack;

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
            var newIds = new HashSet<int>();
            if (Engine != null && Engine.State != null && Engine.State.Swords != null)
            {
                for (int i = 0; i < Engine.State.Swords.Count; i++)
                {
                    int id = Engine.State.Swords[i].Id;
                    if (!_swordIdsBeforeTribute.Contains(id)) newIds.Add(id);
                }
            }
            LastMorningDeliveryNewSwordIds = newIds;
            if (triggerMorningDelivery && swordRackStation != null)
            {
                swordRackStation.PlayMorningDelivery(!res.Passed, cameraRig, newIds);
            }
        }

        public void OnInsertSwordToVendingClicked()
        {
            if (_isTributeCutscenePlaying) return;
            if (SwordLocation != SwordCarryLocation.InPlayerHand)
            {
                ShowToast("请先手持铁剑，再投入售货机投剑槽");
                return;
            }
            var res = Engine.InsertSwordToVendingMachine();
            if (res.Ok)
            {
                EnsureFreshSwordAvailable();
                SwordLocation = SwordCarryLocation.OnSwordRack;
                ShowToast(res.Message + " · 新剑胚已送至西南剑架");
            }
            else
            {
                ShowToast(res.Reason);
            }
            SaveAndRefresh();
        }

        public void OnBuyRelicClicked(int slotIndex)
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.BuyRelic(slotIndex);
            if (res.Ok && WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayRelicPickup();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRerollRelicsClicked()
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.RerollRelics(false);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnFreeAdRerollClicked()
        {
            if (_isTributeCutscenePlaying) return;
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
            if (_isTributeCutscenePlaying) return;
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
            if (_isTributeCutscenePlaying) return;
            var res = Engine.BuyGhostItem(index);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnUseCrystalBallClicked()
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.UseCrystalBall();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnDiscardTwoFacedAltarClicked()
        {
            if (_isTributeCutscenePlaying) return;
            var res = Engine.DiscardTwoFacedAltar();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnAttackBossClicked(bool useUltimate)
        {
            if (_isTributeCutscenePlaying) return;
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
            if (_isTributeCutscenePlaying) return;
            var res = Engine.StartEndlessMode();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRestartRunClicked()
        {
            // 1. Always restore unpaused timeScale first so restarting from a paused/Game-Over state works immediately.
            Time.timeScale = 1f;
            StopHammering();
            if (_tributeCutsceneRoutine != null) { StopCoroutine(_tributeCutsceneRoutine); _tributeCutsceneRoutine = null; }
            _isTributeCutscenePlaying = false;
            if (dragonAltarStation != null) dragonAltarStation.EndCutsceneOverride();
            if (swordRackStation != null) swordRackStation.FinishDeliveryImmediate();

            // 2. Clear any stuck touch/hold/drag states across mobile controls.
            if (minimalHud != null)
            {
                if (minimalHud.primaryActionButton != null)
                {
                    HoldStrikeTrigger hold = minimalHud.primaryActionButton.GetComponent<HoldStrikeTrigger>();
                    if (hold != null) hold.EndHold();
                }
                if (minimalHud.touchLookPad != null) minimalHud.touchLookPad.ForceEndPointer();
                if (minimalHud.virtualJoystick != null) minimalHud.virtualJoystick.ResetStick();
                minimalHud.CloseAllModalsForRestart();
            }

            // 3. Clear save & reset core engine cleanly to Day 1.
            SaveService.ClearSave();
            Engine.StartNewRun();
            TotalStrikesExecuted = 0;

            // 4. Reset physical sword carry loop, visuals, hover highlight, and contextual targets.
            SyncInitialSwordLocation();
            CurrentAimedInteractable = null;
            CurrentProximityInteractable = null;
            EnsureHoverAndBeacon().ClearHoverHighlight();

            EnsureHeldSwordVisual();
            if (HeldSwordVisual != null) HeldSwordVisual.UpdateHeldSword(null, false);
            if (anvilSwordVisual != null) anvilSwordVisual.SetSwordVisible(false);

            // 5. Reset player spawn position & camera yaw/pitch facing Step 1 (Starter Relic Shelf).
            if (cameraRig != null)
            {
                cameraRig.ResetToSpawn(290f, 6f);
            }

            // 6. Crisp 0.35s black fade transition + clear Toast confirmation.
            if (minimalHud != null)
            {
                minimalHud.PlayRestartFadeTransition(0.35f);
            }
            ShowToast("已重新开始第 1 天");
            SaveAndRefresh();
            if (Application.isPlaying && swordRackStation != null) swordRackStation.PlayMorningDelivery(false, cameraRig);
        }

        private void MarkSaveDirty(bool metaDirty = false)
        {
            _saveDirty = true;
            if (metaDirty) _metaDirty = true;
            _saveDebounceTimer = 0f;
        }

        public void FlushPendingSave()
        {
            if (Engine == null) return;
            if (_saveDirty)
            {
                SaveService.SaveJson(Engine.SaveToJson());
                _saveDirty = false;
            }
            if (_metaDirty)
            {
                SaveService.SaveMetaJson(Engine.SaveMetaUnlocksToJson());
                _metaDirty = false;
            }
            _saveDebounceTimer = 0f;
        }

        private void RefreshRealtimeTimers()
        {
            if (wallProbBoard != null) wallProbBoard.Refresh(Engine);
            if (minimalHud != null)
            {
                minimalHud.Refresh(Engine, cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard);
            }
        }

        private void SaveAndRefresh()
        {
            MarkSaveDirty(true);
            FlushPendingSave();
            RefreshAll();
        }

        public void RefreshAll()
        {
            var sw = Engine.GetSelectedSword();
            EnsureHeldSwordVisual();

            bool swordOnAnvil = SwordLocation == SwordCarryLocation.OnAnvil && sw != null && !sw.OnAltar;
            if (anvilSwordVisual != null)
            {
                anvilSwordVisual.SetSwordVisible(swordOnAnvil);
                if (swordOnAnvil)
                {
                    anvilSwordVisual.UpdateSwordAppearance(sw, Engine.IsFrenzyActiveOn(sw));
                }
            }

            if (HeldSwordVisual != null)
            {
                bool showHeld = SwordLocation == SwordCarryLocation.InPlayerHand && sw != null && !HasBlockingModalOpen();
                HeldSwordVisual.UpdateHeldSword(sw, showHeld);
            }

            RefreshRackSwords();

            if (wallProbBoard != null) wallProbBoard.Refresh(Engine);
            if (calendarBoard != null) calendarBoard.Refresh(Engine);
            if (dragonAltarStation != null) dragonAltarStation.Refresh(Engine);
            if (vendingMachineStation != null) vendingMachineStation.Refresh(Engine);
            if (starterRelicTable != null) starterRelicTable.Refresh(Engine);
            if (minimalHud != null)
            {
                minimalHud.Refresh(Engine, cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard);
                minimalHud.SetContextualTarget(CurrentAimedInteractable, CurrentProximityInteractable, Engine);
            }
            UpdateOnboardingGuidanceVisuals();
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
