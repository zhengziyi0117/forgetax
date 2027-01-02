using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using ForgeTax.Audio;
using ForgeTax.Core;
using ForgeTax.Multiplayer;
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
        OnDragonAltar = 4,
        OnFloor = 5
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

        public MorningDeliveryDirector MorningDeliveryDirector { get; private set; }
        public ForgeStrikeChoreographer StrikeChoreographer { get; private set; }
        public FloorSwordManager FloorSwords { get; private set; }
        public VendingInsertSequence VendingSequence { get; private set; }
        public GhostMerchantPresence GhostPresence { get; private set; }
        public FirstPersonHammerRig FirstPersonHammer { get; private set; }
        public SwordCodexStore CodexStore { get; private set; }
        public SwordCodexPreviewRig CodexPreview { get; private set; }
        public DragonIntroDialogueController DragonIntro { get; private set; }
        public WorkshopSceneDressing SceneDressing { get; private set; }
        public CoopWorkshopBridge CoopBridge { get; private set; }

        public bool IsHammerHeld => _hammerHeld || _holdFromUiButton || _holdFromSpace;
        public bool IsTributeCutscenePlaying => _isTributeCutscenePlaying;
        public bool IsStationSequencePlaying => VendingSequence != null && VendingSequence.IsPlaying;
        public bool IsInputLocked => _isTributeCutscenePlaying || IsStationSequencePlaying || (DragonIntro != null && DragonIntro.IsPlaying);
        public bool IsPostFrenzyLocked => _postFrenzyLockoutTimer > 0f;
        public float PostFrenzyLockoutRemaining => _postFrenzyLockoutTimer;
        public bool IsVisitingTeammate => CoopBridge != null && CoopBridge.IsVisitingTeammate;
        public string VisitingOwnerName => CoopBridge != null ? CoopBridge.CurrentWorkshopOwnerName : string.Empty;
        public bool CanDropHeldSword => !IsInputLocked && !HasBlockingModalOpen()
            && (IsVisitingTeammate
                ? (CoopBridge != null && CoopBridge.HasCarriedVisitingSword)
                : (SwordLocation == SwordCarryLocation.InPlayerHand && Engine != null && Engine.GetSelectedSword() != null));
        public bool IsSwordOnFloor(int swordId) => FloorSwords != null && FloorSwords.IsSwordOnFloor(swordId);

        /// <summary>Probe-only: simulate the tribute cutscene input lock in EditMode (where the coroutine never runs).</summary>
        public void SetTributeCutscenePlayingForTest(bool playing) => _isTributeCutscenePlaying = playing;

        /// <summary>Ids of swords delivered on the most recent tribute settlement (carryover swords excluded).</summary>
        public HashSet<int> LastMorningDeliveryNewSwordIds { get; private set; }
        public List<int> LastMorningOverflowSwordIds { get; private set; } = new List<int>(4);
        private readonly List<int> _pendingMorningOverflowIds = new List<int>(4);
        public int TotalStrikesExecuted { get; private set; }

        [Header("Hammer Timing & Proximity")]
        [Tooltip("Base seconds between auto-strikes while holding the forge button past the hold threshold.")]
        public float baseHammerInterval = 0.64f;
        public float proximityInteractRadius = 2.8f;

        private readonly List<WorkshopInteractable> _allInteractables = new List<WorkshopInteractable>(24);
        private readonly Dictionary<int, WorkshopInteractable> _interactableByColliderId = new Dictionary<int, WorkshopInteractable>(64);
        private readonly RaycastHit[] _rayHitBuffer = new RaycastHit[8];
        private Camera _cachedViewCam;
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
        private float _postFrenzyLockoutTimer;
        private int _frenzyWarningStage;
        private bool _onboardingVisualsCleared = true;

        private void Awake()
        {
            Input.simulateMouseWithTouches = true;
            Input.multiTouchEnabled = true;

            Engine = new ForgeEngine();
            Engine.LocalBlacksmithName = ForgeSettingsStore.PlayerNickname;
            string metaJson = SaveService.LoadMetaJson();
            if (!string.IsNullOrEmpty(metaJson)) Engine.LoadMetaUnlocksFromJson(metaJson);

            string savedJson = SaveService.LoadJson();
            if (string.IsNullOrEmpty(savedJson) || !Engine.LoadFromJson(savedJson))
            {
                Engine.StartNewRun();
                // Do not auto-write an empty Day 1 save on first launch so brand-new players
                // don't see "继续游戏" or the overwrite-save warning before playing.
            }

            SyncInitialSwordLocation();
        }

        private void Start()
        {
            DynamicGI.UpdateEnvironment();
            ForgeQualityProfile.Initialize();
            EnsureEventSystemReady();
            EnsureTrackAComponents();
            if (PlatformFeatureFlags.SupportsCoopMultiplayer)
            {
                CoopBridge = CoopWorkshopBridge.EnsureOn(this);
                EnsureWorkshopDoorInteractable();
            }
            CacheInteractables();
            CacheSceneTargets();
            EnsureHeldSwordVisual();
            EnsureHoverAndBeacon();

            if (FloorSwords != null) FloorSwords.LoadFromPrefs(Engine);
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
            if (GhostPresence != null && Engine != null && Engine.State != null)
            {
                GhostPresence.ApplyImmediate(Engine.State.GhostMerchant.Active);
            }
            if (CodexStore != null) CodexStore.SyncInventory(Engine);
            RelicCodexOverlay.SyncFromEngine(Engine);
            RefreshAll();

            bool showTitleMenu = Application.isPlaying && TryOpenMainMenuOnStartup();
            if (showTitleMenu)
            {
                _pendingDay1MorningDelivery = swordRackStation != null && Engine != null && Engine.State != null && Engine.State.Day == 1;
            }
            else if (Application.isPlaying && swordRackStation != null && Engine != null && Engine.State != null && Engine.State.Day == 1)
            {
                if (MorningDeliveryDirector != null)
                    MorningDeliveryDirector.PlayDayStartDelivery(cameraRig, swordRackStation);
                else
                    swordRackStation.PlayMorningDelivery(false, cameraRig);
            }
        }

        private MinimalHudController _dropSubscribedHud;
        private bool _pendingDay1MorningDelivery;
        private bool _titleMenuActiveInternal;

        // v24: Track B MinimalHudController (PR #6 on main) wired with direct typed calls — no reflection (WebGL/IL2CPP safe).
        private MinimalHudController _v24MenuWiredHud;

        /// <summary>True once the v24 Track B main-menu / codex contract events are subscribed on the HUD.</summary>
        public bool IsTrackBMenuContractWired => _v24MenuWiredHud != null;

        /// <summary>
        /// Track B integration: route SwordInfoOverlay aiming through SwordInspectResolver (rack / anvil /
        /// furnace / altar / floor swords) and subscribe the HUD drop-to-floor button to the floor drop action.
        /// </summary>
        private void WireTrackBContracts()
        {
            SwordInfoOverlay.ExternalAimedResolver = SwordInspectResolver.ResolveForOverlay;
            if (minimalHud == null) minimalHud = MinimalHudController.Instance;
            if (minimalHud != null && _dropSubscribedHud != minimalHud)
            {
                if (_dropSubscribedHud != null) _dropSubscribedHud.DropRequested -= OnDropButtonRequested;
                minimalHud.DropRequested += OnDropButtonRequested;
                _dropSubscribedHud = minimalHud;
            }

            if (minimalHud != null && _v24MenuWiredHud != minimalHud)
            {
                UnwireV24HudContracts();
                _v24MenuWiredHud = minimalHud;
                _v24MenuWiredHud.ContinueGameRequested += ContinueGameFromMainMenu;
                _v24MenuWiredHud.NewGameRequested += StartNewGameFromMainMenu;
                _v24MenuWiredHud.ReturnToMainMenuRequested += ReturnToMainMenu;
                BindCodexCallbacksToHud();
            }
        }

        private void UnwireTrackBContracts()
        {
            if (_dropSubscribedHud != null)
            {
                _dropSubscribedHud.DropRequested -= OnDropButtonRequested;
                _dropSubscribedHud = null;
            }
            UnwireV24HudContracts();
        }

        private void UnwireV24HudContracts()
        {
            if (_v24MenuWiredHud == null) return;
            _v24MenuWiredHud.ContinueGameRequested -= ContinueGameFromMainMenu;
            _v24MenuWiredHud.NewGameRequested -= StartNewGameFromMainMenu;
            _v24MenuWiredHud.ReturnToMainMenuRequested -= ReturnToMainMenu;
            _v24MenuWiredHud = null;
        }

        private void BindCodexCallbacksToHud()
        {
            if (_v24MenuWiredHud == null || CodexStore == null || CodexPreview == null) return;
            _v24MenuWiredHud.BindCodexCallbacks(
                () => CodexStore.GetAllForms(),
                formId =>
                {
                    SwordCodexRecord r = CodexStore.GetRecord(formId);
                    return (r.Unlocked, r.BestLevel, r.BestValue, r.TimesSeen);
                },
                (formId, unlocked) => CodexPreview.ShowForm(formId, unlocked),
                delta => CodexPreview.RotateByDrag(delta),
                () => CodexPreview.Hide(),
                () => CodexPreview.PreviewTexture);
            NotifyHudCodexProgress();
        }

        private void NotifyHudCodexProgress()
        {
            if (_v24MenuWiredHud == null || CodexStore == null) return;
            _v24MenuWiredHud.RefreshCodexProgress(CodexStore.UnlockedCount, CodexStore.TotalCount);
        }

        private bool TryOpenMainMenuOnStartup()
        {
            WireTrackBContracts();
            if (_v24MenuWiredHud == null) return false;
            return OpenMainMenuOverlay();
        }

        /// <summary>Opens the v24 title screen over the slow 3D workshop orbit (also used by 返回主界面).</summary>
        public bool OpenMainMenuOverlay()
        {
            if (minimalHud == null) minimalHud = MinimalHudController.Instance;
            WireTrackBContracts();
            if (_v24MenuWiredHud == null) return false;
            EnsureTrackAComponents();
            bool hasSave = TryGetSavedRunSummary(out int day, out long gold, out int relics);
            int unlocked = CodexStore != null ? CodexStore.UnlockedCount : 0;
            int total = CodexStore != null ? CodexStore.TotalCount : SwordForms.All.Length;

            _titleMenuActiveInternal = true;
            if (cameraRig != null)
            {
                cameraRig.ExitStationFocus();
                cameraRig.SetTitleOrbitMode(true);
            }
            UpdateFirstPersonHammerEquipState(immediate: true);

            _v24MenuWiredHud.ShowMainMenu(hasSave, day, gold, relics, unlocked, total);
            NotifyHudCodexProgress();
            return true;
        }

        public bool TryGetSavedRunSummary(out int day, out long gold, out int relicCount)
        {
            EnsureTrackAComponents();
            if (CodexStore != null)
            {
                return CodexStore.TryGetSavedRunSummary(out day, out gold, out relicCount);
            }
            day = 1;
            gold = 0;
            relicCount = 0;
            return false;
        }

        public void ContinueGameFromMainMenu()
        {
            _titleMenuActiveInternal = false;
            if (CodexPreview != null) CodexPreview.Hide();
            if (cameraRig != null) cameraRig.SetTitleOrbitMode(false);
            if (_v24MenuWiredHud != null)
            {
                _v24MenuWiredHud.HideMainMenu();
            }
            RefreshAll();
            if (_pendingDay1MorningDelivery && Application.isPlaying && swordRackStation != null)
            {
                _pendingDay1MorningDelivery = false;
                if (DragonIntro != null && !DragonIntroDialogueController.HasSeenIntro())
                {
                    DragonIntro.PlayIntro(cameraRig, dragonAltarStation, () =>
                    {
                        if (MorningDeliveryDirector != null)
                            MorningDeliveryDirector.PlayDayStartDelivery(cameraRig, swordRackStation);
                        else if (swordRackStation != null)
                            swordRackStation.PlayMorningDelivery(false, cameraRig);
                    });
                }
                else if (MorningDeliveryDirector != null)
                    MorningDeliveryDirector.PlayDayStartDelivery(cameraRig, swordRackStation);
                else
                    swordRackStation.PlayMorningDelivery(false, cameraRig);
            }
        }

        public void StartNewGameFromMainMenu()
        {
            _titleMenuActiveInternal = false;
            _pendingDay1MorningDelivery = false;
            if (CodexPreview != null) CodexPreview.Hide();
            if (cameraRig != null) cameraRig.SetTitleOrbitMode(false);
            if (_v24MenuWiredHud != null)
            {
                _v24MenuWiredHud.HideMainMenu();
            }
            DragonIntroDialogueController.MarkIntroSeen(false);
            OnRestartRunClicked();
        }

        public void ReturnToMainMenu()
        {
            StopHammering();
            FlushPendingSave();
            if (CodexStore != null) CodexStore.FlushSave();
            OpenMainMenuOverlay();
        }

        private void OnDropButtonRequested()
        {
            OnDropSwordToFloorClicked();
        }

        public void EnsureTrackAComponents()
        {
            if (MorningDeliveryDirector == null)
                MorningDeliveryDirector = GetComponent<MorningDeliveryDirector>() ?? gameObject.AddComponent<MorningDeliveryDirector>();
            if (StrikeChoreographer == null)
                StrikeChoreographer = GetComponent<ForgeStrikeChoreographer>() ?? gameObject.AddComponent<ForgeStrikeChoreographer>();
            if (FloorSwords == null)
                FloorSwords = GetComponent<FloorSwordManager>() ?? gameObject.AddComponent<FloorSwordManager>();
            if (VendingSequence == null)
                VendingSequence = GetComponent<VendingInsertSequence>() ?? gameObject.AddComponent<VendingInsertSequence>();
            if (GhostPresence == null)
                GhostPresence = GetComponent<GhostMerchantPresence>() ?? gameObject.AddComponent<GhostMerchantPresence>();
            RelicPreviewRig.BindPreviewProvider();
            if (GetComponent<ModalHudOcclusionGuard>() == null) gameObject.AddComponent<ModalHudOcclusionGuard>();
            if (CodexStore == null)
                CodexStore = GetComponent<SwordCodexStore>() ?? gameObject.AddComponent<SwordCodexStore>();
            if (CodexPreview == null)
                CodexPreview = GetComponent<SwordCodexPreviewRig>() ?? gameObject.AddComponent<SwordCodexPreviewRig>();
            if (DragonIntro == null)
                DragonIntro = GetComponent<DragonIntroDialogueController>() ?? gameObject.AddComponent<DragonIntroDialogueController>();
            if (SceneDressing == null)
                SceneDressing = GetComponent<WorkshopSceneDressing>() ?? gameObject.AddComponent<WorkshopSceneDressing>();
            EnsureFirstPersonHammerRig();
        }

        private static readonly Vector3 AnvilFocusPos = new Vector3(-0.74f, 1.72f, 0.95f);

        public void ExitAnvilFocusLeavingSword()
        {
            StopHammering();
            if (cameraRig != null) cameraRig.ExitStationFocus();
            RefreshAll();
        }

        public FirstPersonHammerRig EnsureFirstPersonHammerRig()
        {
            if (FirstPersonHammer != null) return FirstPersonHammer;
            Camera cam = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>(true) : null;
            if (cam == null) cam = Camera.main ?? FindObjectOfType<Camera>();
            if (cam == null) return null;

            FirstPersonHammer = cam.GetComponent<FirstPersonHammerRig>();
            if (FirstPersonHammer == null)
            {
                FirstPersonHammer = cam.gameObject.AddComponent<FirstPersonHammerRig>();
            }
            FirstPersonHammer.Initialize(cameraRig);
            return FirstPersonHammer;
        }

        /// <summary>
        /// v24 #3: Enforces strict single-hammer exclusivity between FirstPersonHammerRig and the static hammer beside the anvil.
        /// </summary>
        public void UpdateFirstPersonHammerEquipState(bool immediate = false)
        {
            FirstPersonHammerRig fpHammer = EnsureFirstPersonHammerRig();
            bool shouldEquip = false;

            if (SwordLocation == SwordCarryLocation.OnAnvil
                && Engine != null && Engine.GetSelectedSword() != null
                && !IsInputLocked && !HasBlockingModalOpen())
            {
                bool focused = cameraRig != null && cameraRig.IsStationFocused;
                bool aimingAnvil = CurrentAimedInteractable != null && CurrentAimedInteractable.kind == InteractableKind.Anvil;
                bool nearAndFacingAnvil = false;
                if (cameraRig != null)
                {
                    Vector3 anvilPos = _anvilHitTransform != null ? _anvilHitTransform.position : new Vector3(-0.74f, 1.0f, 2.48f);
                    Vector2 camXZ = new Vector2(cameraRig.transform.position.x, cameraRig.transform.position.z);
                    Vector2 anvilXZ = new Vector2(anvilPos.x, anvilPos.z);
                    Vector2 toAnvil = anvilXZ - camXZ;
                    float dist = toAnvil.magnitude;
                    float threshold = (fpHammer != null && fpHammer.IsEquipped) ? 2.45f : 2.25f;
                    float yawRad = cameraRig.Yaw * Mathf.Deg2Rad;
                    Vector2 lookXZ = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
                    float dot = dist > 0.01f ? Vector2.Dot(lookXZ, toAnvil / dist) : 1f;
                    nearAndFacingAnvil = dist <= threshold && dot >= 0.65f;
                }
                else
                {
                    nearAndFacingAnvil = true;
                }

                shouldEquip = focused || nearAndFacingAnvil || aimingAnvil;
            }

            if (fpHammer != null)
            {
                fpHammer.SetEquipped(shouldEquip, immediate);
            }
            if (anvilSwordVisual != null)
            {
                anvilSwordVisual.SetStaticHammerVisible(!shouldEquip);
            }
        }

        public void InitializeForProbe(ForgeEngine engine)
        {
            Engine = engine;
            TotalStrikesExecuted = 0;
            StopHammering();
            EnsureTrackAComponents();
            if (FloorSwords != null) FloorSwords.ClearAll(clearPrefs: false);
            CacheInteractables();
            CacheSceneTargets();
            EnsureHeldSwordVisual();
            EnsureHoverAndBeacon();
            SyncInitialSwordLocation();
            if (GhostPresence != null && Engine != null && Engine.State != null)
            {
                GhostPresence.ApplyImmediate(Engine.State.GhostMerchant.Active);
            }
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

                // SwordRackStation owns the wall layout and its runtime interaction colliders.
                if (swordRackStation != null) swordRackStation.EnsureWallLayout();
            }
            else
            {
                _rackTransform = null;
            }

            // Disable raycast-blocking colliders on decorative delivery-chute parts above the sword rack
            string[] chuteParts =
            {
                "Chute_Lip", "Chute_Opening", "Chute_FrameL", "Chute_FrameR",
                "Chute_FrameTop", "Chute_FrameBot", "Chute_HatchPlate", "Chute_HatchHandle"
            };
            for (int i = 0; i < chuteParts.Length; i++)
            {
                GameObject part = GameObject.Find(chuteParts[i]);
                if (part == null) continue;
                Collider partCol = part.GetComponent<Collider>();
                if (partCol != null) partCol.enabled = false;
            }

            GameObject anvilHit = GameObject.Find("Anvil_InteractHit");
            _anvilHitTransform = anvilHit != null ? anvilHit.transform : null;

            GameObject bell = GameObject.Find("TributeBell");
            _tributeBellTransform = bell != null ? bell.transform : null;
            if (bell != null)
            {
                BoxCollider bbc = bell.GetComponent<BoxCollider>();
                if (bbc != null)
                {
                    bbc.size = new Vector3(
                        Mathf.Max(bbc.size.x, 0.62f),
                        Mathf.Max(bbc.size.y, 0.50f),
                        Mathf.Max(bbc.size.z, 0.62f));
                }
            }

            _swordHeatVfx = FindObjectOfType<SwordHeatVfx>(true);
            _tributeVfx = FindObjectOfType<TributeVfxController>(true);
        }

        private void RefreshRackSwords()
        {
            if (FloorSwords != null && Engine != null && Engine.State != null)
            {
                int activeNonFloorId = (SwordLocation == SwordCarryLocation.InPlayerHand || SwordLocation == SwordCarryLocation.OnAnvil)
                    ? Engine.State.SelectedSwordId
                    : -1;
                FloorSwords.SyncWithEngine(Engine, activeNonFloorId);
            }
            if (swordRackStation != null)
            {
                swordRackStation.RefreshRackSwords(Engine, SwordLocation, FloorSwords != null ? FloorSwords.FloorSwordIds : null);
                SpillNonPendingOverflowSwordsToFloor();
            }
        }

        private void SpillNonPendingOverflowSwordsToFloor()
        {
            if (FloorSwords == null || swordRackStation == null || Engine == null || Engine.State == null || Engine.State.Swords == null)
                return;

            int selectedId = Engine.State.SelectedSwordId;
            bool selectedAway = SwordLocation == SwordCarryLocation.InPlayerHand
                             || SwordLocation == SwordCarryLocation.OnAnvil;
            Vector3 chuteExit = swordRackStation.GetChuteExitWorldPoint();
            int spilled = 0;

            for (int i = 0; i < Engine.State.Swords.Count; i++)
            {
                Sword s = Engine.State.Swords[i];
                if (s == null || s.OnAltar) continue;
                if (selectedAway && s.Id == selectedId) continue;
                if (FloorSwords.IsSwordOnFloor(s.Id)) continue;
                if (swordRackStation.HasSwordOnRack(s.Id)) continue;
                if (_pendingMorningOverflowIds.Contains(s.Id)) continue;

                FloorSwords.DropSwordFromChute(s, Engine, chuteExit, spilled, angryThrow: false, animate: false, savePrefs: !IsVisitingTeammate);
                spilled++;
            }
        }

        private int LaunchPendingMorningOverflowToFloor(bool angryThrow)
        {
            if (_pendingMorningOverflowIds.Count == 0 || FloorSwords == null || swordRackStation == null || Engine == null || Engine.State == null)
            {
                _pendingMorningOverflowIds.Clear();
                return 0;
            }

            Vector3 chuteExit = swordRackStation.GetChuteExitWorldPoint();
            int launched = 0;
            for (int k = 0; k < _pendingMorningOverflowIds.Count; k++)
            {
                int id = _pendingMorningOverflowIds[k];
                Sword sw = Engine.State.Swords.Find(s => s != null && s.Id == id && !s.OnAltar);
                if (sw == null) continue;
                if (FloorSwords.DropSwordFromChute(sw, Engine, chuteExit, launched, angryThrow, animate: Application.isPlaying, savePrefs: true))
                {
                    launched++;
                }
            }
            _pendingMorningOverflowIds.Clear();
            return launched;
        }

        private void EnsureWorkshopDoorInteractable()
        {
            if (!PlatformFeatureFlags.SupportsCoopMultiplayer) return;
            GameObject doorGo = GameObject.Find("NorthWall_ArchedDoor");
            if (doorGo == null) return;

            WorkshopInteractable wi = doorGo.GetComponent<WorkshopInteractable>();
            if (wi == null) wi = doorGo.AddComponent<WorkshopInteractable>();
            wi.kind = InteractableKind.WorkshopDoor;
            wi.displayName = "工坊大门";
            wi.actionHint = "推门串门";

            BoxCollider box = doorGo.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = doorGo.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.35f, -0.15f);
                box.size = new Vector3(1.65f, 2.7f, 0.75f);
            }
        }

        private void CacheInteractables()
        {
            _allInteractables.Clear();
            _interactableByColliderId.Clear();
            WorkshopInteractable[] found = FindObjectsOfType<WorkshopInteractable>(true);
            for (int i = 0; i < found.Length; i++)
            {
                WorkshopInteractable wi = found[i];
                if (wi == null) continue;
                _allInteractables.Add(wi);
                Collider[] cols = wi.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++)
                {
                    Collider col = cols[c];
                    if (col == null) continue;
                    _interactableByColliderId[col.GetInstanceID()] = wi;
                }
            }
        }

        private Camera GetViewCamera()
        {
            if (_cachedViewCam != null) return _cachedViewCam;
            if (cameraRig != null)
            {
                _cachedViewCam = cameraRig.GetComponentInChildren<Camera>(true);
            }
            if (_cachedViewCam == null) _cachedViewCam = Camera.main;
            return _cachedViewCam;
        }

        private WorkshopInteractable ResolveInteractable(Collider col)
        {
            if (col == null) return null;
            int id = col.GetInstanceID();
            if (_interactableByColliderId.TryGetValue(id, out WorkshopInteractable cached) && cached != null)
            {
                return cached;
            }
            WorkshopInteractable wi = col.GetComponentInParent<WorkshopInteractable>();
            if (wi != null) _interactableByColliderId[id] = wi;
            return wi;
        }

        private void OnDisable()
        {
            UnwireTrackBContracts();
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
            if (MorningDeliveryDirector != null) MorningDeliveryDirector.AbortImmediate(swordRackStation);
            if (StrikeChoreographer != null) StrikeChoreographer.CancelPendingStrike();
            if (VendingSequence != null) VendingSequence.AbortImmediate();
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
            UnwireTrackBContracts();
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

#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            WXTouchInputOverride wxTouch = es.GetComponent<WXTouchInputOverride>();
            if (wxTouch == null)
            {
                wxTouch = es.gameObject.AddComponent<WXTouchInputOverride>();
            }
            if (!wxTouch.enabled)
            {
                wxTouch.enabled = true;
            }
#elif UNITY_EDITOR
            // Keep WXTouchInputOverride attached on EventSystem for scene parity, but disabled in Editor
            // so the 3rd-party SDK's OnDisable() never spawns WXSDKManagerHandler during scene unload.
            WXTouchInputOverride wxTouch = es.GetComponent<WXTouchInputOverride>();
            if (wxTouch != null && wxTouch.enabled)
            {
                wxTouch.enabled = false;
                GameObject leakedWx = GameObject.Find("WXSDKManagerHandler");
                if (leakedWx != null) Destroy(leakedWx);
            }
#endif
        }

        public bool NeedsStarterRelicChoice()
        {
            return Engine != null && Engine.State != null
                && Engine.State.StarterRelicChoices != null
                && Engine.State.StarterRelicChoices.Count > 0;
        }

        public bool IsMainMenuOrCodexOpen
        {
            get
            {
                if (_titleMenuActiveInternal) return true;
                if (_v24MenuWiredHud != null)
                {
                    return _v24MenuWiredHud.IsMainMenuOrCodexOpen;
                }
                return false;
            }
        }

        public bool HasBlockingModalOpen()
        {
            if (IsMainMenuOrCodexOpen) return true;
            if (CoopHudOverlay.Instance != null && CoopHudOverlay.Instance.IsVisitModalOpen) return true;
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

            if (_postFrenzyLockoutTimer > 0f)
            {
                _postFrenzyLockoutTimer = Mathf.Max(0f, _postFrenzyLockoutTimer - Time.deltaTime);
            }

            bool frenzyEnded = Engine.TickFrenzy(Time.deltaTime);
            if (cameraRig != null)
            {
                cameraRig.SetFrenzy(Engine.State.Frenzy.Active);
            }

            if (frenzyEnded)
            {
                // Anti-over-strike safety: stop holding, cancel any in-flight swing, and apply 0.55s lockout
                StopHammering();
                if (minimalHud != null)
                {
                    if (minimalHud.primaryActionButton != null)
                    {
                        HoldStrikeTrigger hold = minimalHud.primaryActionButton.GetComponent<HoldStrikeTrigger>();
                        if (hold != null) hold.EndHold();
                    }
                    if (minimalHud.touchLookPad != null)
                    {
                        minimalHud.touchLookPad.ForceEndPointer();
                    }
                }
                if (StrikeChoreographer != null && StrikeChoreographer.IsStrikePendingImpact)
                {
                    StrikeChoreographer.CancelPendingStrike();
                }
                _postFrenzyLockoutTimer = 0.55f;
                _frenzyWarningStage = 0;
                WorkshopAudioManager.Instance?.PlayFrenzyEnd();
                ShowToast("入神结束！已自动停锤保护");
            }
            else if (Engine.State.Frenzy.Active)
            {
                float rem = (float)Engine.State.Frenzy.TimeLeft;
                if (rem <= 0.45f && _frenzyWarningStage > 1)
                {
                    _frenzyWarningStage = 1;
                    WorkshopAudioManager.Instance?.PlayFrenzyCountdownTick(3);
                }
                else if (rem <= 0.85f && _frenzyWarningStage > 2)
                {
                    _frenzyWarningStage = 2;
                    WorkshopAudioManager.Instance?.PlayFrenzyCountdownTick(2);
                }
                else if (rem <= 1.25f && _frenzyWarningStage > 3)
                {
                    _frenzyWarningStage = 3;
                    WorkshopAudioManager.Instance?.PlayFrenzyCountdownTick(1);
                }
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

            if (IsInputLocked || HasBlockingModalOpen())
            {
                if (_hammerHeld) StopHammering();
                if (cameraRig != null) cameraRig.SetMoveInput(Vector2.zero);
                UpdateContextualTargets(null, null);
                UpdateFirstPersonHammerEquipState();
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
            if (Input.GetMouseButtonDown(1))
            {
                if (SwordLocation == SwordCarryLocation.InPlayerHand)
                    OnDropSwordToFloorClicked();
                else if (SwordLocation == SwordCarryLocation.OnAnvil)
                    OnPickUpSwordFromAnvil();
            }
#endif
            if (cameraRig != null)
            {
                cameraRig.SetMoveInput(move);
            }

            WorkshopInteractable aimed = RaycastCenterAim();
            WorkshopInteractable nearby = FindNearestInteractableInRange();
            UpdateContextualTargets(aimed, nearby);
            UpdateFirstPersonHammerEquipState();
            UpdateOnboardingGuidanceVisuals();

            if (_hammerHeld || _holdFromUiButton || _holdFromSpace)
            {
                HandleHammerHold(Time.deltaTime);
            }
        }

        private WorkshopInteractable RaycastCenterAim()
        {
            Camera cam = GetViewCamera();
            if (cam == null) return null;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            // RaycastNonAlloc does not sort by distance — pick the nearest hit to match Physics.Raycast.
            int hitCount = Physics.RaycastNonAlloc(ray, _rayHitBuffer, 5.5f);
            if (hitCount > 0)
            {
                int nearest = 0;
                float nearestDist = _rayHitBuffer[0].distance;
                for (int i = 1; i < hitCount; i++)
                {
                    float d = _rayHitBuffer[i].distance;
                    if (d < nearestDist)
                    {
                        nearestDist = d;
                        nearest = i;
                    }
                }
                WorkshopInteractable direct = ResolveInteractable(_rayHitBuffer[nearest].collider);
                if (direct != null && (direct.kind != InteractableKind.StarterRelic || NeedsStarterRelicChoice()))
                    return direct;
            }

            // Generous SphereCast + FloorSword ray snap so floor swords and the sword rack are effortlessly aimable
            if (Physics.SphereCast(ray, 0.16f, out RaycastHit sphereHit, 5.5f))
            {
                WorkshopInteractable snapped = ResolveInteractable(sphereHit.collider);
                if (snapped != null && (snapped.kind == InteractableKind.FloorSword || snapped.kind == InteractableKind.SwordRack))
                {
                    return snapped;
                }
            }

            if (FloorSwords != null && FloorSwords.Count > 0)
            {
                WorkshopInteractable floorSnap = FloorSwords.FindClosestToRay(ray, maxRayDist: 0.28f, maxRange: 4.8f);
                if (floorSnap != null) return floorSnap;
            }
            return null;
        }

        private WorkshopInteractable FindNearestInteractableInRange()
        {
            if (cameraRig == null) return null;
            Vector3 playerPos = cameraRig.transform.position;
            float yawRad = cameraRig.Yaw * Mathf.Deg2Rad;
            Vector2 lookXZ = new Vector2(Mathf.Sin(yawRad), Mathf.Cos(yawRad));
            const float coneMaxDist = 2.15f;
            float bestScore = float.MaxValue;
            WorkshopInteractable best = null;

            for (int i = 0; i < _allInteractables.Count; i++)
            {
                WorkshopInteractable wi = _allInteractables[i];
                if (wi == null || !wi.gameObject.activeInHierarchy || !wi.enabled) continue;
                if (wi.kind == InteractableKind.StarterRelic && !NeedsStarterRelicChoice()) continue;

                Vector3 p = wi.transform.position;
                float dx = p.x - playerPos.x;
                float dz = p.z - playerPos.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float maxDist = wi.kind == InteractableKind.WorkshopDoor
                    ? 3.25f
                    : (wi.kind == InteractableKind.SwordRack
                        ? 2.65f
                        : (wi.kind == InteractableKind.StarterRelic ? 1.85f : coneMaxDist));
                if (dist > maxDist) continue;

                float dot = dist > 0.01f ? Vector2.Dot(lookXZ, new Vector2(dx / dist, dz / dist)) : 1f;
                float minDot = wi.kind == InteractableKind.StarterRelic
                    ? 0.78f
                    : (wi.kind == InteractableKind.WorkshopDoor ? 0.45f : (wi.kind == InteractableKind.SwordRack ? 0.50f : 0.48f));
                if (dot < minDot) continue;

                float score = dist - dot * 0.6f;
                if (wi.kind == InteractableKind.FloorSword && dist <= 1.85f)
                {
                    score -= 0.35f;
                }
                else if (wi.kind == InteractableKind.SwordRack && SwordLocation != SwordCarryLocation.InPlayerHand)
                {
                    score -= 0.25f;
                }
                if (score < bestScore)
                {
                    bestScore = score;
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
            WorkshopInteractable hoverTarget = HasBlockingModalOpen() ? null : aimed;
            EnsureHoverAndBeacon().SetHoveredInteractable(hoverTarget);
            if (FloorSwords != null)
                FloorSwords.SetHoveredSwordId(hoverTarget != null && hoverTarget.kind == InteractableKind.FloorSword ? hoverTarget.swordId : -1);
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
            WorkshopInteractable hoverTarget = HasBlockingModalOpen() ? null : aimed;
            EnsureHoverAndBeacon().SetHoveredInteractable(hoverTarget);
            if (FloorSwords != null)
                FloorSwords.SetHoveredSwordId(hoverTarget != null && hoverTarget.kind == InteractableKind.FloorSword ? hoverTarget.swordId : -1);
            if (minimalHud != null)
            {
                minimalHud.SetContextualTarget(aimed, nearby, Engine);
                minimalHud.SetDropButtonVisible(CanDropHeldSword);
            }
        }

        public void UpdateOnboardingGuidanceVisuals()
        {
            int step = minimalHud != null ? minimalHud.GetDay1OnboardingStep(Engine) : 0;
            bool active = step > 0 && !HasBlockingModalOpen();
            // v28 disables Day-1 beacons; skip the per-frame beacon/arrow work after a one-shot clear.
            if (!active)
            {
                if (_onboardingVisualsCleared) return;
                EnsureHoverAndBeacon().UpdateOnboardingBeacon(Vector3.zero, false, null);
                if (minimalHud != null) minimalHud.UpdateEdgeDirectionArrows(false, 0f);
                _onboardingVisualsCleared = true;
                return;
            }
            _onboardingVisualsCleared = false;
            Vector3 targetPos = ResolveOnboardingTargetWorldPos(step);
            WorkshopInteractable glowTarget = ResolveOnboardingTargetInteractable(step);
            EnsureHoverAndBeacon().UpdateOnboardingBeacon(targetPos, active, glowTarget);
            if (minimalHud != null && cameraRig != null)
            {
                float angle = cameraRig.ComputeHorizontalAngleTo(targetPos);
                minimalHud.UpdateEdgeDirectionArrows(active, angle);

                // Approach hint: once per step when player is within ~2.5m or aiming the target.
                Camera cam = GetViewCamera();
                if (glowTarget != null && cam != null)
                {
                    Vector3 camPos = cam.transform.position;
                    float dist = Vector3.Distance(camPos, targetPos);
                    bool aimed = CurrentAimedInteractable != null && CurrentAimedInteractable == glowTarget;
                    if (dist <= 2.5f || aimed)
                    {
                        Vector3 sp = cam.WorldToScreenPoint(targetPos + Vector3.up * 0.35f);
                        if (sp.z > 0f)
                        {
                            RectTransform canvasRt = minimalHud.transform as RectTransform;
                            Vector2 canvasPos = Vector2.zero;
                            if (canvasRt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                                    canvasRt, new Vector2(sp.x, sp.y), null, out canvasPos))
                            {
                                // Nudge above the projected point so text doesn't cover the object.
                                canvasPos.y += 36f;
                                minimalHud.ShowApproachHint(step, canvasPos);
                            }
                        }
                    }
                }
            }
        }

        private WorkshopInteractable ResolveOnboardingTargetInteractable(int step)
        {
            InteractableKind want;
            switch (step)
            {
                case 1: want = InteractableKind.StarterRelic; break;
                case 2: want = InteractableKind.SwordRack; break;
                case 3:
                case 4: want = InteractableKind.Anvil; break;
                case 5:
                    want = SwordLocation == SwordCarryLocation.OnDragonAltar
                        ? InteractableKind.TributeBell
                        : InteractableKind.DragonAltar;
                    break;
                default: return null;
            }
            for (int i = 0; i < _allInteractables.Count; i++)
            {
                WorkshopInteractable wi = _allInteractables[i];
                if (wi != null && wi.kind == want) return wi;
            }
            return null;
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
            if (IsInputLocked || HasBlockingModalOpen() || cameraRig == null) return;
            cameraRig.AddLookDelta(delta);
        }

        public bool CanStartTouchHoldAt(Vector2 screenPos)
        {
            if (IsInputLocked || _postFrenzyLockoutTimer > 0f) return false;
            Camera cam = GetViewCamera();
            if (!CanHammerHere() || cam == null) return false;
            if (cameraRig != null && cameraRig.IsStationFocused) return true;
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 8f))
            {
                WorkshopInteractable wi = ResolveInteractable(hit.collider);
                if (wi != null) return wi.kind == InteractableKind.Anvil;
                string n = hit.collider.gameObject.name;
                if (n.Contains("Anvil") || n.Contains("SwordBlade")) return true;
            }
            return false;
        }

        public void OnTouchWorldTap(Vector2 screenPos)
        {
            if (IsInputLocked) return;
            Camera cam = GetViewCamera();
            if (HasBlockingModalOpen() || cam == null) return;

            // In Anvil focus mode, tapping anywhere on screen strikes the sword directly.
            if (cameraRig != null && cameraRig.IsStationFocused && SwordLocation == SwordCarryLocation.OnAnvil)
            {
                ExecuteSingleForgeStrike();
                return;
            }

            Ray ray = cam.ScreenPointToRay(screenPos);
            bool hasDirectHit = Physics.Raycast(ray, out RaycastHit hit, 12f);
            if (hasDirectHit)
            {
                WorkshopInteractable wi = ResolveInteractable(hit.collider);
                if (wi != null)
                {
                    InteractWith(wi);
                    return;
                }
            }

            // v24 #1 Path B: Prioritize picking up any floor sword within 0.60m of tap point or 0.24m SphereCast
            // (NEVER mis-triggers drop-sword when tapping near a floor sword!)
            if (FloorSwords != null && FloorSwords.Count > 0)
            {
                if (hasDirectHit && FloorSwords.TryFindNearestSword(hit.point, 0.60f, out WorkshopInteractable nearFloor))
                {
                    OnPickUpFloorSword(nearFloor.swordId);
                    return;
                }
                if (Physics.SphereCast(ray, 0.24f, out RaycastHit sphereHit, 10f))
                {
                    WorkshopInteractable sphereWi = ResolveInteractable(sphereHit.collider);
                    if (sphereWi != null && sphereWi.kind == InteractableKind.FloorSword)
                    {
                        OnPickUpFloorSword(sphereWi.swordId);
                        return;
                    }
                }
                WorkshopInteractable rayFloor = FloorSwords.FindClosestToRay(ray, maxRayDist: 0.30f, maxRange: 10f);
                if (rayFloor != null)
                {
                    OnPickUpFloorSword(rayFloor.swordId);
                    return;
                }
            }

            if (hasDirectHit)
            {
                string hitName = hit.collider.gameObject.name;
                if (PlatformFeatureFlags.SupportsCoopMultiplayer
                    && (hitName.Contains("ArchedDoor") || hitName.Contains("Door")))
                {
                    OnWorkshopDoorClicked();
                    return;
                }
                if (IsVisitingTeammate)
                {
                    if (hitName.Contains("Anvil") || hitName.Contains("SwordBlade"))
                    {
                        if (SwordLocation == SwordCarryLocation.OnAnvil && Engine != null && Engine.GetSelectedSword() != null && !Engine.GetSelectedSword().OnAltar)
                            CoopBridge.RequestStealSword(Engine.GetSelectedSword().Id);
                        else
                            ShowToast($"这是 {VisitingOwnerName} 的铁砧");
                        return;
                    }
                    if (hitName.Contains("AltarTable"))
                    {
                        Sword altarSw = Engine != null && Engine.State != null ? Engine.State.Swords.Find(s => s != null && s.OnAltar) : null;
                        if (altarSw != null) CoopBridge.RequestStealSword(altarSw.Id);
                        else ShowToast($"这是 {VisitingOwnerName} 的贡台，目前空着");
                        return;
                    }
                    if (hitName.Contains("TributeBell"))
                    {
                        ShowToast($"不能敲 {VisitingOwnerName} 家的钟，请推门回自己工坊敲钟！");
                        return;
                    }
                    if (hitName.Contains("Furnace") || hitName.Contains("Vending"))
                    {
                        ShowToast($"这是 {VisitingOwnerName} 的专属设施，只能查看不能动！");
                        return;
                    }
                    return;
                }
                if (hitName.Contains("Anvil") || hitName.Contains("SwordBlade"))
                {
                    if (SwordLocation == SwordCarryLocation.InPlayerHand) OnPlaceSwordOnAnvil();
                    else if (SwordLocation == SwordCarryLocation.OnAnvil) ExecuteSingleForgeStrike();
                    else ShowToast("请先前往西墙剑架拿起剑");
                    return;
                }
                if (hitName.Contains("Furnace")) { OnPreheatClicked(); return; }
                if (hitName.Contains("TributeBell")) { OnRingBellClicked(); return; }
                if (hitName.Contains("AltarTable"))
                {
                    if (SwordLocation == SwordCarryLocation.InPlayerHand) OnPlaceSwordOnAltar();
                    else if (SwordLocation == SwordCarryLocation.OnDragonAltar) OnPickUpSwordFromAltar();
                    else ShowToast("请先手持剑，再放上贡台");
                    return;
                }
                if (hitName.Contains("VendingInsert")) { OnInsertSwordToVendingClicked(); return; }
                // v28: Ghost Merchant is pure 3D gaze-to-buy (floating offers around the figure); never pop a 2D modal.
            }
        }

        public void OnWorkshopDoorClicked()
        {
            if (IsInputLocked || !PlatformFeatureFlags.SupportsCoopMultiplayer) return;
            if (CoopBridge != null && CoopBridge.IsInRoom)
            {
                if (CoopHudOverlay.Instance != null)
                {
                    CoopHudOverlay.Instance.OpenVisitDoorModal();
                }
                else
                {
                    minimalHud?.OpenCoopLobbyOverlay();
                }
            }
            else
            {
                minimalHud?.OpenCoopLobbyOverlay();
            }
        }

        public void InteractWith(WorkshopInteractable wi)
        {
            if (wi == null || IsInputLocked) return;
            if (wi.kind == InteractableKind.WorkshopDoor)
            {
                OnWorkshopDoorClicked();
                return;
            }
            if (IsVisitingTeammate)
            {
                InteractWhileVisiting(wi);
                return;
            }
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
                    else ShowToast("请先前往"+ForgeUiText.WestSwordRack+"拿起剑");
                    break;
                case InteractableKind.Furnace:
                    OnPreheatClicked();
                    break;
                case InteractableKind.DragonAltar:
                    if (SwordLocation == SwordCarryLocation.InPlayerHand) OnPlaceSwordOnAltar();
                    else if (Engine != null && Engine.State != null && Engine.State.Swords.Exists(s => s.OnAltar)) OnPickUpSwordFromAltar();
                    else ShowToast("请先手持剑，再放上"+ForgeUiText.Altar);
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
                case InteractableKind.VendingReroll:
                    OnRerollRelicsClicked();
                    break;
                case InteractableKind.VendingSlot:
                    OnBuyRelicClicked(wi.slotIndex);
                    break;
                case InteractableKind.GhostMerchant:
                    if (Engine != null && Engine.State != null && Engine.State.GhostMerchant.Active)
                        ShowToast("请面向商人周围的悬浮商品，瞄准即可直接购买");
                    break;
                case InteractableKind.GhostOffer:
                    OnBuyGhostItemClicked(wi.slotIndex);
                    break;
                case InteractableKind.FloorSword:
                    OnPickUpFloorSword(wi.swordId);
                    break;
                case InteractableKind.EquippedRelicSlot:
                    if (PendingReplaceVendingSlot >= 0)
                    {
                        string replaceRelicId = !string.IsNullOrEmpty(wi.relicId)
                            ? wi.relicId
                            : GetEquippedRelicIdAtSlot(wi.slotIndex);
                        if (!string.IsNullOrEmpty(replaceRelicId))
                        {
                            int buySlot = PendingReplaceVendingSlot;
                            PendingReplaceVendingSlot = -1;
                            OnBuyRelicWithReplaceClicked(buySlot, replaceRelicId);
                        }
                    }
                    break;
            }
        }

        private void InteractWhileVisiting(WorkshopInteractable wi)
        {
            if (wi == null || CoopBridge == null) return;
            string owner = string.IsNullOrEmpty(VisitingOwnerName) ? "队友" : VisitingOwnerName;
            switch (wi.kind)
            {
                case InteractableKind.SwordRack:
                {
                    int targetId = swordRackStation != null ? swordRackStation.GetSwordIdAtSlot(wi.slotIndex) : -1;
                    if (targetId < 0 && Engine != null && Engine.State != null && Engine.State.Swords != null)
                    {
                        for (int i = 0; i < Engine.State.Swords.Count; i++)
                        {
                            Sword s = Engine.State.Swords[i];
                            if (s == null || s.OnAltar) continue;
                            if (IsSwordOnFloor(s.Id)) continue;
                            if (SwordLocation == SwordCarryLocation.OnAnvil && Engine.State.SelectedSwordId == s.Id) continue;
                            targetId = s.Id;
                            break;
                        }
                    }
                    if (targetId >= 0) CoopBridge.RequestStealSword(targetId);
                    else ShowToast($"{owner} 的剑架空了");
                    break;
                }
                case InteractableKind.FloorSword:
                    CoopBridge.RequestStealSword(wi.swordId);
                    break;
                case InteractableKind.Anvil:
                {
                    Sword anvilSw = SwordLocation == SwordCarryLocation.OnAnvil && Engine != null ? Engine.GetSelectedSword() : null;
                    if (anvilSw != null && !anvilSw.OnAltar)
                        CoopBridge.RequestStealSword(anvilSw.Id);
                    else
                        ShowToast($"这是 {owner} 的铁砧");
                    break;
                }
                case InteractableKind.DragonAltar:
                {
                    Sword altarSw = Engine != null && Engine.State != null ? Engine.State.Swords.Find(s => s != null && s.OnAltar) : null;
                    if (altarSw != null)
                        CoopBridge.RequestStealSword(altarSw.Id);
                    else
                        ShowToast($"这是 {owner} 的贡台，目前空着");
                    break;
                }
                case InteractableKind.TributeBell:
                    ShowToast($"不能敲 {owner} 家的钟，请推门回自己工坊敲钟！");
                    break;
                case InteractableKind.StarterRelic:
                case InteractableKind.VendingSlot:
                case InteractableKind.VendingInsert:
                case InteractableKind.VendingReroll:
                case InteractableKind.EquippedRelicSlot:
                case InteractableKind.GhostMerchant:
                case InteractableKind.GhostOffer:
                case InteractableKind.Furnace:
                    ShowToast($"这是 {owner} 的专属遗物与设施，只能查看不能动！");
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
            return !IsVisitingTeammate
                && !HasBlockingModalOpen()
                && SwordLocation == SwordCarryLocation.OnAnvil;
        }

        private void BeginHammerHold(bool fromSpace, bool fromUiButton)
        {
            if (IsInputLocked) return;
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
            if (_postFrenzyLockoutTimer > 0f) return;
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
                ExecuteForgeStrikeInternal(isHoldRepeat: true);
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
            if (IsInputLocked) return;
            if (cameraRig != null) cameraRig.TurnLeft();
            RefreshAll();
        }

        public void TurnRight()
        {
            if (IsInputLocked) return;
            if (cameraRig != null) cameraRig.TurnRight();
            RefreshAll();
        }

        public void CycleSword(int delta)
        {
            if (IsInputLocked) return;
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
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("pick_rack", slotIndex);
                return;
            }
            EnsureFreshSwordAvailable();

            if (SwordLocation == SwordCarryLocation.InPlayerHand)
            {
                SwordLocation = SwordCarryLocation.OnSwordRack;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                RefreshAll();
                return;
            }

            if (SwordLocation == SwordCarryLocation.OnSwordRack || SwordLocation == SwordCarryLocation.OnDragonAltar || SwordLocation == SwordCarryLocation.OnFloor)
            {
                int pickedId = swordRackStation != null ? swordRackStation.GetSwordIdAtSlot(slotIndex) : -1;
                if (pickedId >= 0)
                {
                    Engine.SelectSword(pickedId);
                }
                else
                {
                    var fallback = Engine.State.Swords.Find(s => !s.OnAltar && (FloorSwords == null || !FloorSwords.IsSwordOnFloor(s.Id)));
                    if (fallback != null) Engine.SelectSword(fallback.Id);
                    else
                    {
                        ShowToast("剑架上已无剩余的剑");
                        return;
                    }
                }
                var sw = Engine.GetSelectedSword();
                if (sw == null) return;
                SwordLocation = SwordCarryLocation.InPlayerHand;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
                ShowToast($"已拿起 +{sw.Level} 剑，前往北墙铁砧放上锻造");
                if (CoopBridge != null && CoopBridge.IsInRoom && !CoopBridge.IsApplyingSnapshot) CoopBridge.MarkOwnWorkshopDirty(immediate: true);
                RefreshAll();
                return;
            }

            ShowToast("当前这把剑已在铁砧上");
        }

        public void OnDropSwordToFloorClicked(Vector3? customTargetWorldPos = null)
        {
            if (IsInputLocked) return;
            if (IsVisitingTeammate)
            {
                CoopBridge.DropCarriedSwordInVisitedWorkshop();
                return;
            }
            if (SwordLocation != SwordCarryLocation.InPlayerHand)
            {
                ShowToast("请先手持一把剑，再放到地上");
                return;
            }
            Sword sw = Engine.GetSelectedSword();
            if (sw == null || sw.OnAltar) return;

            EnsureTrackAComponents();
            Camera cam = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>(true) : Camera.main;
            if (FloorSwords != null && FloorSwords.DropSword(sw, Engine, cam, customTargetWorldPos, animate: Application.isPlaying))
            {
                Sword nextRack = Engine.State.Swords.Find(s => s != null && !s.OnAltar && !FloorSwords.IsSwordOnFloor(s.Id));
                if (nextRack != null)
                {
                    Engine.SelectSword(nextRack.Id);
                    SwordLocation = SwordCarryLocation.OnSwordRack;
                }
                else
                {
                    SwordLocation = SwordCarryLocation.OnFloor;
                }
                CacheInteractables();
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                SwordFormDef form = sw.GetCurrentForm();
                string name = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "剑";
                ShowToast($"已将 {name} (+{sw.Level}) 放在地上");
                RefreshAll();
                if (CoopBridge != null && CoopBridge.IsInRoom && !CoopBridge.IsApplyingSnapshot)
                    CoopBridge.MarkOwnWorkshopDirty(immediate: true);
            }
        }

        public void OnPickUpFloorSword(int swordId)
        {
            if (IsInputLocked) return;
            if (IsVisitingTeammate)
            {
                CoopBridge.RequestStealSword(swordId);
                return;
            }
            EnsureTrackAComponents();
            if (FloorSwords == null || !FloorSwords.IsSwordOnFloor(swordId)) return;

            Sword target = Engine.State.Swords.Find(s => s != null && s.Id == swordId && !s.OnAltar);
            if (target == null)
            {
                FloorSwords.PickUpFloorSword(swordId);
                CacheInteractables();
                RefreshAll();
                return;
            }

            Vector3 targetPos = Vector3.zero;
            FloorSwords.TryGetFloorPosition(swordId, out targetPos);

            // If player is already holding a sword, cleanly set it down beside the target sword first
            if (SwordLocation == SwordCarryLocation.InPlayerHand)
            {
                Sword held = Engine.GetSelectedSword();
                if (held != null && held.Id != swordId && !held.OnAltar)
                {
                    Camera cam = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>(true) : Camera.main;
                    FloorSwords.DropSword(held, Engine, cam, targetPos + new Vector3(0.38f, 0f, 0.12f), animate: false);
                }
            }

            FloorSwords.PickUpFloorSword(swordId);
            Engine.SelectSword(swordId);
            SwordLocation = SwordCarryLocation.InPlayerHand;
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
            CacheInteractables();
            SwordFormDef form = target.GetCurrentForm();
            string name = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "剑";
            ShowToast($"已捡起 {name} (+{target.Level})");
            RefreshAll();
            if (CoopBridge != null && CoopBridge.IsInRoom && !CoopBridge.IsApplyingSnapshot)
                CoopBridge.MarkOwnWorkshopDirty(immediate: true);
        }

        public void OnPlaceSwordOnAnvil()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("place_anvil");
                return;
            }
            if (SwordLocation != SwordCarryLocation.InPlayerHand)
            {
                ShowToast("请先前往"+ForgeUiText.WestSwordRack+"拿起剑");
                return;
            }
            var sw = Engine.GetSelectedSword();
            if (sw == null) return;

            SwordLocation = SwordCarryLocation.OnAnvil;
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            if (cameraRig != null)
            {
                cameraRig.EnterStationFocus(AnvilFocusPos, 0f, 2f, 62f);
            }
            if (CoopBridge != null && CoopBridge.IsInRoom && !CoopBridge.IsApplyingSnapshot) CoopBridge.MarkOwnWorkshopDirty(immediate: true);
            RefreshAll();
        }

        public void OnPickUpSwordFromAnvil()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("pick_anvil");
                return;
            }
            if (SwordLocation != SwordCarryLocation.OnAnvil)
            {
                ShowToast("铁砧上当前没有剑");
                return;
            }
            StopHammering();
            SwordLocation = SwordCarryLocation.InPlayerHand;
            if (cameraRig != null) cameraRig.ExitStationFocus();
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
            if (CoopBridge != null && CoopBridge.IsInRoom && !CoopBridge.IsApplyingSnapshot) CoopBridge.MarkOwnWorkshopDirty(immediate: true);
            RefreshAll();
        }

        public void OnPlaceSwordOnAltar()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("place_altar");
                return;
            }
            if (SwordLocation != SwordCarryLocation.InPlayerHand)
            {
                ShowToast("请先手持剑，再放上"+ForgeUiText.Altar);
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
            if (res.Ok)
            {
                int rackLeft = 0;
                for (int i = 0; i < Engine.State.Swords.Count; i++)
                {
                    Sword s = Engine.State.Swords[i];
                    if (s != null && !s.OnAltar && !IsSwordOnFloor(s.Id)) rackLeft++;
                }
                if (rackLeft > 0 && !Engine.GetAltarSummary().Met)
                    ShowToast("已放上"+ForgeUiText.Altar+" · 可去"+ForgeUiText.WestSwordRack+"继续拿剑锻造，或直接"+ForgeUiText.BellAction);
                else
                    ShowToast("已将剑放上"+ForgeUiText.Altar+"，"+ForgeUiText.BellAction+"完成纳贡");
            }
            else
            {
                ShowToast(res.Reason);
            }
            SaveAndRefresh();
        }

        public void OnPickUpSwordFromAltar()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("pick_altar");
                return;
            }
            if (SwordLocation == SwordCarryLocation.InPlayerHand)
            {
                ShowToast("手中已拿着剑，请先放下或放上"+ForgeUiText.Altar);
                return;
            }
            var sw = Engine.State.Swords.FindLast(s => s.OnAltar);
            if (sw == null)
            {
                ShowToast("贡台上没有可取回的剑");
                return;
            }
            Engine.SelectSword(sw.Id);
            var res = Engine.SubmitSwordToTribute(sw.Id, false);
            if (res.Ok)
            {
                SwordLocation = SwordCarryLocation.InPlayerHand;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
            }
            ShowToast(res.Ok ? $"已从"+ForgeUiText.Altar+"拿起 +{sw.Level} 剑" : res.Reason);
            SaveAndRefresh();
        }

        // -------------------- Core Gameplay Actions --------------------

        public void OnSelectStarterRelic(string relicId)
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("select_starter", 0, relicId);
                return;
            }
            var res = Engine.SelectStarterRelic(relicId);
            if (res.Ok && WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayRelicPickup();
            ShowToast(res.Ok ? res.Message + " · 请前往"+ForgeUiText.WestSwordRack+"拿起剑" : res.Reason);
            SaveAndRefresh();
        }

        public void OnPreheatClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("preheat");
                return;
            }
            if (SwordLocation != SwordCarryLocation.InPlayerHand && SwordLocation != SwordCarryLocation.OnAnvil)
            {
                ShowToast("请先从"+ForgeUiText.WestSwordRack+"拿起剑，再到熔炉加热");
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
            ExecuteForgeStrikeInternal(isHoldRepeat: false);
        }

        private void ExecuteForgeStrikeInternal(bool isHoldRepeat)
        {
            if (IsInputLocked || _postFrenzyLockoutTimer > 0f) return;
            if (SwordLocation != SwordCarryLocation.OnAnvil)
            {
                ShowToast(SwordLocation == SwordCarryLocation.InPlayerHand
                    ? "请先点击「放上铁砧」再挥锤锻造"
                    : "请先前往西墙剑架拿起剑，再放到铁砧上锻造");
                return;
            }
            if (Engine.State.PendingShatter != null)
            {
                return;
            }

            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                // Optimistic local swing animation while Host resolves authoritative strike
                EnsureTrackAComponents();
                UpdateFirstPersonHammerEquipState(immediate: true);
                CoopBridge.NotifyLocalSwing();
                if (FirstPersonHammer != null) FirstPersonHammer.BeginChoreographedSwing(isHoldRepeat, () => CoopBridge.ForwardGuestAction("strike"));
                else CoopBridge.ForwardGuestAction("strike");
                return;
            }

            EnsureTrackAComponents();
            UpdateFirstPersonHammerEquipState(immediate: true);
            if (StrikeChoreographer != null)
            {
                StrikeChoreographer.TriggerStrike(anvilSwordVisual, FirstPersonHammer, cameraRig, isHoldRepeat, ExecuteForgeStrikeAtImpact);
            }
            else
            {
                StrikeOutcome? outcome = ExecuteForgeStrikeAtImpact();
                if (outcome.HasValue)
                {
                    if (anvilSwordVisual != null) anvilSwordVisual.PlayHammerStrike(outcome.Value);
                    if (cameraRig != null) cameraRig.TriggerForgeImpactKick(outcome.Value);
                }
            }
        }

        private StrikeOutcome? ExecuteForgeStrikeAtImpact()
        {
            bool syncRes = CoopBridge != null && CoopBridge.EvaluateLocalHostSyncResonance();
            var session = CoopSessionManager.Instance;
            string actorId = session != null && session.IsInRoom ? session.LocalPlayerId : "";
            string actorName = session != null && session.IsInRoom ? session.LocalNickname : "";
            if (CoopBridge != null && CoopBridge.IsInRoom) CoopBridge.NotifyLocalSwing();
            return ExecuteForgeStrikeCore(syncRes, actorId, actorName);
        }

        public void ExecuteCoopStrikeFromRemote(bool syncResonance, string actorPlayerId, string actorName)
        {
            ExecuteForgeStrikeCore(syncResonance, actorPlayerId, actorName);
        }

        private StrikeOutcome? ExecuteForgeStrikeCore(bool syncResonance, string actorPlayerId, string actorName)
        {
            if (SwordLocation != SwordCarryLocation.OnAnvil || Engine.State.PendingShatter != null)
            {
                return null;
            }

            Sword preStrikeSword = Engine.GetSelectedSword();
            string preStrikeFormId = preStrikeSword != null ? SwordModelLibrary.ResolveFormId(preStrikeSword) : "worn_sword";

            var res = Engine.StrikeSword(coopSyncResonance: syncResonance);
            if (!res.Ok)
            {
                ShowToast(res.Reason);
                return null;
            }

            TotalStrikesExecuted++;
            if (CodexStore != null && Engine != null && Engine.State != null)
            {
                Sword forged = Engine.GetSelectedSword();
                if (forged != null && CodexStore.RecordForgeResult(forged, Engine.State.Day, Engine))
                {
                    NotifyHudCodexProgress();
                }
            }

            if (WorkshopAudioManager.Instance != null)
            {
                WorkshopAudioManager.Instance.PlayStrike(res.Outcome);
                if (res.FrenzyJustStarted)
                {
                    _frenzyWarningStage = 4;
                    WorkshopAudioManager.Instance.PlayFrenzyStart();
                }
                else if (Engine.IsFrenzyActiveOn(Engine.GetSelectedSword()))
                {
                    WorkshopAudioManager.Instance.PlayFrenzyStrikeShimmer(1.0f + Mathf.Min(0.28f, res.SwordLevel * 0.015f));
                }
            }
            else if (res.FrenzyJustStarted)
            {
                _frenzyWarningStage = 4;
            }

            // ForgeTax VFX pack (self-contained; auto-boots if missing from scene) — now synced to exact impact frame!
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
                if (anvilSwordVisual != null && !Application.isPlaying)
                {
                    anvilSwordVisual.PlayShatterBurst(preStrikeFormId);
                }
                EnsureFreshSwordAvailable();
                SwordLocation = SwordCarryLocation.OnSwordRack;
            }

            string msg;
            switch (res.Outcome)
            {
                case StrikeOutcome.GreatSuccess: msg = $"大成功！+{res.SwordLevel}（剑值 ×2.5）"; break;
                case StrikeOutcome.Success: msg = $"锻造成功！+{res.SwordLevel}"; break;
                case StrikeOutcome.Maintain: msg = $"维持 (+{res.SwordLevel})"; break;
                case StrikeOutcome.Damage: msg = $"损伤 (+{res.SwordLevel})"; break;
                case StrikeOutcome.PendingShatter: msg = "剑即将破坏！请选择是否使用道具挽回"; break;
                default: msg = "剑已破坏！请前往西墙剑架取下一把剑"; break;
            }

            if (!string.IsNullOrEmpty(res.RelicTriggered)) msg = res.RelicTriggered;
            else if (res.FrenzyJustStarted) msg = "入神开启！4 秒免碎连续锻造！";
            else if (res.Duplicated) msg += " · 双生印复制成功！";
            if (syncResonance)
            {
                int combo = CoopSessionManager.Instance != null ? Mathf.Max(1, CoopSessionManager.Instance.SyncComboCount) : 1;
                msg = $"双锤合鸣 ×{combo}！{msg}";
            }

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
            if (CoopBridge != null && CoopBridge.IsInRoom && !IsVisitingTeammate)
            {
                CoopBridge.BroadcastStrikeFx(actorPlayerId, actorName, res.Outcome, syncResonance, msg);
            }
            return res.Outcome;
        }

        public void OnStrikeClicked() => ExecuteSingleForgeStrike();

        public void OnUseRegretClockClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("rescue_clock");
                return;
            }
            var res = Engine.UseRegretClock();
            if (res.Ok && anvilSwordVisual != null) anvilSwordVisual.ClearPendingShatterGlow();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRescueWithDragonScaleClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("rescue_scale");
                return;
            }
            var res = Engine.RescueShatterWithDragonScale();
            if (res.Ok && anvilSwordVisual != null) anvilSwordVisual.ClearPendingShatterGlow();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnConfirmShatterClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("confirm_shatter");
                return;
            }
            Sword cur = Engine.GetSelectedSword();
            string oldFormId = cur != null ? SwordModelLibrary.ResolveFormId(cur) : "worn_sword";
            var res = Engine.ConfirmPendingShatter();
            if (res.Ok)
            {
                StopHammering();
                if (cameraRig != null) cameraRig.ExitStationFocus();
                if (anvilSwordVisual != null) anvilSwordVisual.PlayShatterBurst(oldFormId);
                EnsureFreshSwordAvailable();
                SwordLocation = SwordCarryLocation.OnSwordRack;
            }
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnToggleAltarClicked()
        {
            if (IsInputLocked) return;
            if (SwordLocation == SwordCarryLocation.InPlayerHand)
                OnPlaceSwordOnAltar();
            else if (SwordLocation == SwordCarryLocation.OnDragonAltar)
                OnPickUpSwordFromAltar();
            else
                ShowToast("请先手持剑，再放上"+ForgeUiText.Altar);
        }

        public void OnRingBellClicked()
        {
            if (IsInputLocked) return;
            if (IsVisitingTeammate)
            {
                ShowToast($"不能敲 {VisitingOwnerName} 家的钟，请推门回自己工坊敲钟！");
                return;
            }
            if (CoopBridge != null && CoopBridge.TryHandleMultiBellRing())
            {
                return;
            }
            ExecuteAuthorizedBellSettlement();
        }

        public void ExecuteAuthorizedBellSettlement()
        {
            if (IsInputLocked || Engine == null) return;
            PendingReplaceVendingSlot = -1;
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
                float elapsed = 0f;
                const float dragonPhaseDuration = 2.15f;

                // 0.00 - 2.15s: Dragon claw reaches out, grabs swords, coin burst or growl + shake
                while (elapsed < dragonPhaseDuration)
                {
                    elapsed += Time.deltaTime;

                    if (dragonAltarStation != null)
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

                    yield return null;
                }

                // 2.15 - 5.10s: Fade to full black -> settle day & snap camera to west wall -> fade from black -> 3-sword delivery -> 0.50s settle
                EnsureTrackAComponents();
                bool triggerDelivery = !res.GameOver && !res.BossStarted;
                if (MorningDeliveryDirector != null)
                {
                    yield return MorningDeliveryDirector.RunNextDayDeliveryPhase(
                        cameraRig,
                        swordRackStation,
                        triggerDelivery,
                        !res.Passed,
                        () =>
                        {
                            if (dragonAltarStation != null) dragonAltarStation.EndCutsceneOverride();
                            _pendingCutsceneResult = null;
                            CompleteTributeSettlement(res, triggerMorningDelivery: false, deferOverflowLaunch: triggerDelivery);
                            return LastMorningDeliveryNewSwordIds;
                        },
                        angry => LaunchPendingMorningOverflowToFloor(angry));
                }
                else
                {
                    if (dragonAltarStation != null) dragonAltarStation.EndCutsceneOverride();
                    _pendingCutsceneResult = null;
                    CompleteTributeSettlement(res, triggerMorningDelivery: triggerDelivery, deferOverflowLaunch: false);
                }

                // Transition Ghost Merchant presence after morning delivery completes
                if (GhostPresence != null && Engine != null && Engine.State != null)
                {
                    if (Engine.State.GhostMerchant.Active)
                    {
                        if (cameraRig != null)
                            cameraRig.LookAtWorldPointSmooth(GhostPresence.WorldFocusPoint, 4.6f);
                        GhostPresence.TransitionTo(true, 0.15f);
                        ShowToast($"幽灵商人现身东墙！（第 {Engine.State.Day} 天）");
                        yield return new WaitForSeconds(1.65f);
                    }
                    else
                    {
                        GhostPresence.TransitionTo(false, 0f);
                    }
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

        private void CompleteTributeSettlement(BellSettlementResult res, bool triggerMorningDelivery, bool deferOverflowLaunch = false)
        {
            // v26: first Day-1 tribute permanently ends immersive onboarding (even on later restarts).
            if (Engine != null && Engine.State != null && Engine.State.Day <= 1)
            {
                ForgeTax.UI.MinimalHudController.MarkOnboardingDone();
            }
            // Also mark when advancing into Day 2+ (res.NextDay), in case Day was already incremented.
            if (res != null && res.NextDay >= 2)
            {
                ForgeTax.UI.MinimalHudController.MarkOnboardingDone();
            }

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

            var newIds = new HashSet<int>();
            _pendingMorningOverflowIds.Clear();
            LastMorningOverflowSwordIds.Clear();
            if (Engine != null && Engine.State != null && Engine.State.Swords != null)
            {
                for (int i = 0; i < Engine.State.Swords.Count; i++)
                {
                    int id = Engine.State.Swords[i].Id;
                    if (!_swordIdsBeforeTribute.Contains(id)) newIds.Add(id);
                }
            }
            LastMorningDeliveryNewSwordIds = newIds;

            // Pre-mark new swords as pending overflow while refreshing the 6 rack slots so they animate out of the chute
            // onto the floor instead of teleporting silently during the black screen.
            if (deferOverflowLaunch || triggerMorningDelivery)
            {
                foreach (int id in newIds) _pendingMorningOverflowIds.Add(id);
            }

            SaveAndRefresh();

            // Keep only newly delivered swords that did NOT fit onto the 6 wall rack slots.
            _pendingMorningOverflowIds.RemoveAll(id => swordRackStation != null && swordRackStation.HasSwordOnRack(id));
            LastMorningOverflowSwordIds.AddRange(_pendingMorningOverflowIds);

            if (triggerMorningDelivery && swordRackStation != null)
            {
                int overflowCount = LaunchPendingMorningOverflowToFloor(!res.Passed);
                swordRackStation.PlayMorningDelivery(!res.Passed, cameraRig, newIds, overflowCount);
            }
            else if (!deferOverflowLaunch && _pendingMorningOverflowIds.Count > 0)
            {
                LaunchPendingMorningOverflowToFloor(!res.Passed);
            }
            if (!Application.isPlaying && GhostPresence != null && Engine != null && Engine.State != null)
            {
                GhostPresence.ApplyImmediate(Engine.State.GhostMerchant.Active);
            }
        }

        public void OnInsertSwordToVendingClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("insert_vending");
                return;
            }
            if (SwordLocation != SwordCarryLocation.InPlayerHand)
            {
                ShowToast("请先手持剑，再投入遗物售卖机投剑口");
                return;
            }
            Sword held = Engine.GetSelectedSword();
            string formId = held != null ? SwordModelLibrary.ResolveFormId(held) : "worn_sword";
            Camera cam = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>(true) : Camera.main;
            Vector3 handWorldPos = cam != null
                ? cam.transform.TransformPoint(new Vector3(0.38f, -0.25f, 0.78f))
                : new Vector3(-1.4f, 1.35f, -2.5f);

            var res = Engine.InsertSwordToVendingMachine();
            if (res.Ok)
            {
                EnsureFreshSwordAvailable();
                SwordLocation = SwordCarryLocation.OnSwordRack;
                ShowToast(res.Message);
                SaveAndRefresh();
                EnsureTrackAComponents();
                if (VendingSequence != null && Application.isPlaying)
                {
                    VendingSequence.PlayInsertSword(formId, handWorldPos, () => RefreshAll());
                }
            }
            else
            {
                ShowToast(res.Reason);
                SaveAndRefresh();
            }
        }

        // -------------------- v25 Section 4.2 Track A <-> Track B Contract --------------------



        public bool IsRelicSlotsFull()
        {
            if (Engine == null || Engine.State == null) return false;
            int maxSlots = ForgeData.GetMaxRelicSlots(Engine.State.ExtraRelicSlots);
            int count = Engine.State.Relics != null ? Engine.State.Relics.Count : 0;
            return count >= maxSlots;
        }

        public string GetEquippedRelicIdAtSlot(int slotIndex)
        {
            if (Engine == null || Engine.State == null || Engine.State.Relics == null) return null;
            if (slotIndex < 0 || slotIndex >= Engine.State.Relics.Count) return null;
            return Engine.State.Relics[slotIndex];
        }

        private bool IsSwordProtectedFromQuickInsert(Sword s)
        {
            if (s == null) return true;
            if (FloorSwords != null && FloorSwords.IsSwordOnFloor(s.Id)) return true;
            if (Engine != null && Engine.State != null && s.Id == Engine.State.SelectedSwordId)
            {
                if (SwordLocation == SwordCarryLocation.OnAnvil || SwordLocation == SwordCarryLocation.OnDragonAltar)
                {
                    return true;
                }
            }
            return false;
        }

        private Sword FindCandidateSwordForQuickInsert(out bool wasHeld)
        {
            wasHeld = false;
            if (Engine == null || Engine.State == null || Engine.State.Swords == null) return null;

            // Prioritize currently held sword in player's hand
            if (SwordLocation == SwordCarryLocation.InPlayerHand)
            {
                Sword held = Engine.GetSelectedSword();
                if (held != null && !IsSwordProtectedFromQuickInsert(held))
                {
                    wasHeld = true;
                    return held;
                }
            }

            Sword best = null;
            for (int i = 0; i < Engine.State.Swords.Count; i++)
            {
                Sword cand = Engine.State.Swords[i];
                if (IsSwordProtectedFromQuickInsert(cand)) continue;
                if (best == null || cand.Level < best.Level) best = cand;
            }
            return best;
        }

        public bool HasSpareSwordForVending(out int spareCount, out int lowestLevel, out bool needsConfirm)
        {
            spareCount = 0;
            lowestLevel = int.MaxValue;
            needsConfirm = false;
            if (Engine == null || Engine.State == null || Engine.State.Swords == null) return false;

            for (int i = 0; i < Engine.State.Swords.Count; i++)
            {
                Sword s = Engine.State.Swords[i];
                if (IsSwordProtectedFromQuickInsert(s)) continue;
                spareCount++;
                if (s.Level < lowestLevel) lowestLevel = s.Level;
            }

            if (spareCount <= 0)
            {
                lowestLevel = 0;
                return false;
            }

            Sword candidate = FindCandidateSwordForQuickInsert(out _);
            if (candidate != null) lowestLevel = candidate.Level;
            needsConfirm = lowestLevel >= 3;
            return true;
        }

        /// <summary>
        /// One-click sword insertion into the vending machine: prioritizes held sword, otherwise
        /// inserts the lowest-level idle sword (never anvil, altar, or floor swords), preserves the
        /// previously selected sword when inserting an idle sword, and plays the 3D insertion animation.
        /// </summary>
        public bool TryQuickInsertSpareSword(bool confirmedHighLevel, out string failReason)
        {
            failReason = null;
            if (IsInputLocked || Engine == null || Engine.State == null)
            {
                failReason = "当前无法投入剑";
                return false;
            }

            Sword target = FindCandidateSwordForQuickInsert(out bool wasHeld);
            if (target == null)
            {
                failReason = "没有可投入的闲置剑";
                ShowToast(failReason);
                return false;
            }
            if (target.Level >= 3 && !confirmedHighLevel)
            {
                failReason = $"仅剩强化 +{target.Level} 剑，请确认后再投入";
                ShowToast(failReason);
                return false;
            }

            int prevSelectedId = Engine.State.SelectedSwordId;
            string formId = SwordModelLibrary.ResolveFormId(target);
            Camera cam = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>(true) : Camera.main;
            Vector3 handWorldPos = cam != null
                ? cam.transform.TransformPoint(new Vector3(0.38f, -0.25f, 0.78f))
                : new Vector3(-1.4f, 1.35f, -2.5f);

            var res = Engine.InsertSwordToVendingMachine(target.Id);
            if (!res.Ok)
            {
                failReason = res.Reason;
                ShowToast(res.Reason);
                SaveAndRefresh();
                return false;
            }

            // Preserve the player's previously selected sword if we inserted a different idle sword
            if (!wasHeld && prevSelectedId > 0 && prevSelectedId != target.Id
                && Engine.State.Swords.Exists(s => s != null && s.Id == prevSelectedId))
            {
                Engine.State.SelectedSwordId = prevSelectedId;
            }

            EnsureFreshSwordAvailable();
            if (wasHeld) SwordLocation = SwordCarryLocation.OnSwordRack;
            ShowToast(res.Message);
            SaveAndRefresh();
            EnsureTrackAComponents();
            if (VendingSequence != null && Application.isPlaying)
            {
                VendingSequence.PlayInsertSword(formId, handWorldPos, () => RefreshAll());
            }
            return true;
        }

        public int PendingReplaceVendingSlot { get; private set; } = -1;
        public bool IsPendingRelicReplace => GetPendingReplaceRelicDef() != null;

        public RelicDef GetPendingReplaceRelicDef()
        {
            if (PendingReplaceVendingSlot < 0 || Engine == null || Engine.State == null || Engine.State.ShopRelics == null)
            {
                PendingReplaceVendingSlot = -1;
                return null;
            }
            if (PendingReplaceVendingSlot >= Engine.State.ShopRelics.Count)
            {
                PendingReplaceVendingSlot = -1;
                return null;
            }
            ShopRelicSlot slot = Engine.State.ShopRelics[PendingReplaceVendingSlot];
            if (slot == null || slot.Bought)
            {
                PendingReplaceVendingSlot = -1;
                return null;
            }
            RelicDef def = ForgeData.GetRelic(slot.RelicId);
            if (def == null || Engine.State.VendingSwordCoins < def.CostSwords)
            {
                PendingReplaceVendingSlot = -1;
                return null;
            }
            return def;
        }

        public void CancelPendingRelicReplace(bool notify = true)
        {
            if (PendingReplaceVendingSlot < 0) return;
            PendingReplaceVendingSlot = -1;
            if (notify) ShowToast("已取消替换遗物");
            RefreshAll();
        }

        public void OnDiscardEquippedRelicClicked(string relicId)
        {
            if (IsInputLocked || Engine == null || string.IsNullOrEmpty(relicId)) return;
            PendingReplaceVendingSlot = -1;
            var res = Engine.DiscardRelic(relicId);
            if (res.Ok)
            {
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                ShowToast(res.Message);
            }
            else
            {
                ShowToast(res.Reason);
            }
            SaveAndRefresh();
        }

        private bool TryOpenRelicReplaceModalOnHud(int vendingSlotIndex)
        {
            if (minimalHud == null) return false;
            RelicPreviewRig.BindPreviewProvider();
            minimalHud.OpenRelicReplaceModal(vendingSlotIndex);
            return true;
        }

        public void OnBuyRelicClicked(int slotIndex)
        {
            if (IsInputLocked || Engine == null || Engine.State == null) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("buy_relic", slotIndex);
                return;
            }

            if (Engine.State.ShopRelics == null || slotIndex < 0 || slotIndex >= Engine.State.ShopRelics.Count)
            {
                ShowToast("该货架不存在");
                return;
            }

            ShopRelicSlot slot = Engine.State.ShopRelics[slotIndex];
            if (slot.Bought)
            {
                ShowToast("该遗物已售罄");
                return;
            }

            RelicDef def = ForgeData.GetRelic(slot.RelicId);
            if (def == null)
            {
                ShowToast("未知遗物");
                return;
            }

            // Immersive gaze-to-buy flow: insert held sword if holding one, otherwise show crisp toast (no forced popup)
            if (Engine.State.VendingSwordCoins < def.CostSwords)
            {
                if (SwordLocation == SwordCarryLocation.InPlayerHand)
                {
                    OnInsertSwordToVendingClicked();
                }
                else
                {
                    ShowToast($"剑币不足（需 {def.CostSwords} 币，当前 {Engine.State.VendingSwordCoins} 币）· 请手持剑投入换币");
                }
                return;
            }

            // Diegetic 3D shelf replacement: never pop a blocking modal when slots are full
            if (IsRelicSlotsFull() && def.Id != "fate_carving_knife")
            {
                if (PendingReplaceVendingSlot == slotIndex)
                {
                    CancelPendingRelicReplace(true);
                    return;
                }
                PendingReplaceVendingSlot = slotIndex;
                ShowToast("遗物架已满 · 请面向西墙遗物架选择要替换的旧遗物");
                RefreshAll();
                return;
            }

            ExecuteRelicPurchaseAndAnimate(slotIndex, null, -1);
        }

        /// <summary>
        /// Purchases a relic from vending slotIndex while discarding discardRelicId when slots are full,
        /// preserving the exact shelf slot index for the replacement 3D model arrival animation.
        /// </summary>
        public void OnBuyRelicWithReplaceClicked(int slotIndex, string discardRelicId)
        {
            if (IsInputLocked || Engine == null || Engine.State == null) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("buy_relic_replace", slotIndex, discardRelicId);
                return;
            }
            int replaceSlotIndex = -1;
            if (!string.IsNullOrEmpty(discardRelicId) && Engine.State.Relics != null)
            {
                replaceSlotIndex = Engine.State.Relics.IndexOf(discardRelicId);
            }
            ExecuteRelicPurchaseAndAnimate(slotIndex, discardRelicId, replaceSlotIndex);
        }

        private void ExecuteRelicPurchaseAndAnimate(int slotIndex, string discardRelicId, int replaceSlotIndex)
        {
            PendingReplaceVendingSlot = -1;
            string boughtRelicId = (Engine.State.ShopRelics != null && slotIndex >= 0 && slotIndex < Engine.State.ShopRelics.Count)
                ? Engine.State.ShopRelics[slotIndex].RelicId
                : null;
            RelicDef boughtDef = !string.IsNullOrEmpty(boughtRelicId) ? ForgeData.GetRelic(boughtRelicId) : null;

            var res = Engine.BuyRelic(slotIndex, discardRelicId);
            if (!res.Ok)
            {
                ShowToast(res.Reason);
                SaveAndRefresh();
                return;
            }

            // If replacing an old relic, move the newly appended relic into the replaced slot index so the west shelf updates in place
            int targetShelfSlot = -1;
            if (!string.IsNullOrEmpty(boughtRelicId) && Engine.State.Relics != null)
            {
                int currentIdx = Engine.State.Relics.IndexOf(boughtRelicId);
                if (currentIdx >= 0 && replaceSlotIndex >= 0 && replaceSlotIndex < Engine.State.Relics.Count && currentIdx != replaceSlotIndex)
                {
                    Engine.State.Relics.RemoveAt(currentIdx);
                    Engine.State.Relics.Insert(replaceSlotIndex, boughtRelicId);
                    targetShelfSlot = replaceSlotIndex;
                }
                else
                {
                    targetShelfSlot = currentIdx;
                }
            }

            ShowToast(res.Message);
            EnsureTrackAComponents();

            bool playFlight = targetShelfSlot >= 0 && starterRelicTable != null && VendingSequence != null && Application.isPlaying;
            if (playFlight)
            {
                starterRelicTable.SetSlotPendingArrival(targetShelfSlot, true);
                SaveAndRefresh();
                Vector3 targetWorldPos = starterRelicTable.GetSlotWorldPosition(targetShelfSlot);
                Color rarityCol = boughtDef != null ? RelicModelLibrary.GetRarityColor(boughtDef.Rarity) : new Color(1f, 0.82f, 0.35f, 1f);
                int capturedSlot = targetShelfSlot;
                VendingSequence.PlayRelicPurchase(slotIndex, targetWorldPos, rarityCol, () =>
                {
                    if (starterRelicTable != null)
                    {
                        starterRelicTable.SetSlotPendingArrival(capturedSlot, false);
                        starterRelicTable.PlaySlotArrivalPop(capturedSlot);
                    }
                    RefreshAll();
                });
            }
            else
            {
                SaveAndRefresh();
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayRelicPickup();
            }
        }

        public void OnRerollRelicsClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("reroll_shop");
                return;
            }
            PendingReplaceVendingSlot = -1;
            var res = Engine.RerollRelics(false);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        /// <summary>True only on WeChat MiniGame where rewarded video ads are supported.</summary>
        public bool CanUseRewardedAds => PlatformFeatureFlags.UsesWeChatRewardedAds && (adService == null || adService.IsSupported);

        public void OnFreeAdRerollClicked()
        {
            if (IsInputLocked) return;
            if (!CanUseRewardedAds)
            {
                ShowToast("当前平台不支持激励视频广告");
                return;
            }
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
            if (IsInputLocked) return;
            if (!CanUseRewardedAds)
            {
                ShowToast("当前平台不支持激励视频广告");
                return;
            }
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
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("buy_ghost", index);
                return;
            }
            var res = Engine.BuyGhostItem(index);
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnUseCrystalBallClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("crystal_ball");
                return;
            }
            var res = Engine.UseCrystalBall();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnDiscardTwoFacedAltarClicked()
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("discard_altar");
                return;
            }
            var res = Engine.DiscardTwoFacedAltar();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnAttackBossClicked(bool useUltimate)
        {
            if (IsInputLocked) return;
            if (CoopBridge != null && CoopBridge.IsActiveGuest && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.ForwardGuestAction("boss_attack", useUltimate ? 1 : 0);
                return;
            }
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
            if (IsInputLocked) return;
            var res = Engine.StartEndlessMode();
            ShowToast(res.Ok ? res.Message : res.Reason);
            SaveAndRefresh();
        }

        public void OnRestartRunClicked()
        {
            // 1. Always restore unpaused timeScale first so restarting from a paused/Game-Over state works immediately.
            Time.timeScale = 1f;
            PendingReplaceVendingSlot = -1;
            StopHammering();
            _postFrenzyLockoutTimer = 0f;
            _frenzyWarningStage = 0;
            if (_tributeCutsceneRoutine != null) { StopCoroutine(_tributeCutsceneRoutine); _tributeCutsceneRoutine = null; }
            _isTributeCutscenePlaying = false;
            EnsureTrackAComponents();
            if (DragonIntro != null) DragonIntro.AbortImmediate();
            if (MorningDeliveryDirector != null) MorningDeliveryDirector.AbortImmediate(swordRackStation);
            if (StrikeChoreographer != null) StrikeChoreographer.CancelPendingStrike();
            if (VendingSequence != null) VendingSequence.AbortImmediate();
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

            // 3. Clear save, floor swords & reset core engine cleanly to Day 1.
            SaveService.ClearSave();
            if (FloorSwords != null) FloorSwords.ClearAll(clearPrefs: true);
            if (CodexStore != null) CodexStore.ResetSessionSeenKeys();
            Engine.StartNewRun();
            TotalStrikesExecuted = 0;
            CacheInteractables();

            // 4. Reset physical sword carry loop, visuals, hover highlight, and contextual targets.
            SyncInitialSwordLocation();
            CurrentAimedInteractable = null;
            CurrentProximityInteractable = null;
            EnsureHoverAndBeacon().ClearHoverHighlight();

            EnsureHeldSwordVisual();
            if (HeldSwordVisual != null) HeldSwordVisual.UpdateHeldSword(null, false);
            if (anvilSwordVisual != null) anvilSwordVisual.SetSwordVisible(false);

            // 5. Hide Ghost Merchant immediately on Day 1 and reset player spawn position.
            if (GhostPresence != null) GhostPresence.ApplyImmediate(false);
            if (cameraRig != null)
            {
                cameraRig.ResetToSpawn(243f, 0f);
            }

            // 6. Crisp 0.35s black fade transition + clear Toast confirmation + west-wall morning delivery.
            if (minimalHud != null)
            {
                minimalHud.PlayRestartFadeTransition(0.35f);
            }
            ShowToast("已重新开始第 1 天");
            SaveAndRefresh();
            if (Application.isPlaying && DragonIntro != null && !DragonIntroDialogueController.HasSeenIntro())
            {
                DragonIntro.PlayIntro(cameraRig, dragonAltarStation, () =>
                {
                    if (MorningDeliveryDirector != null)
                        MorningDeliveryDirector.PlayDayStartDelivery(cameraRig, swordRackStation);
                    else if (swordRackStation != null)
                        swordRackStation.PlayMorningDelivery(false, cameraRig);
                });
            }
            else if (MorningDeliveryDirector != null)
                MorningDeliveryDirector.PlayDayStartDelivery(cameraRig, swordRackStation);
            else if (Application.isPlaying && swordRackStation != null)
                swordRackStation.PlayMorningDelivery(false, cameraRig);
        }

        private void MarkSaveDirty(bool metaDirty = false)
        {
            _saveDirty = true;
            if (metaDirty) _metaDirty = true;
            _saveDebounceTimer = 0f;
        }

        public void FlushPendingSave()
        {
            if (Engine == null || IsVisitingTeammate) return;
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
            if (IsVisitingTeammate)
            {
                RefreshAll();
                return;
            }
            MarkSaveDirty(true);
            FlushPendingSave();
            RefreshAll();
            if (CoopBridge != null && CoopBridge.IsInRoom && !CoopBridge.IsApplyingSnapshot)
            {
                CoopBridge.MarkOwnWorkshopDirty(immediate: true);
            }
        }

        public void ShowCoopToast(string message)
        {
            ShowToast(message);
        }

        public void SetSwordLocationForCoop(SwordCarryLocation loc)
        {
            SwordLocation = loc;
        }

        public void SaveAndRefreshFromCoop()
        {
            SaveAndRefresh();
        }

        public void ApplyCoopSnapshot(string engineJson, int swordLocationInt, int selectedSwordId)
        {
            ApplyVisitedWorkshopSnapshot(engineJson, swordLocationInt, selectedSwordId, string.Empty);
        }

        public void ApplyVisitedWorkshopSnapshot(string engineJson, int swordLocationInt, int selectedSwordId, string floorSwordsData)
        {
            if (Engine == null || string.IsNullOrEmpty(engineJson)) return;
            if (Engine.LoadFromJson(engineJson))
            {
                if (selectedSwordId > 0 && Engine.State != null)
                {
                    Engine.SelectSword(selectedSwordId);
                }
                if (Enum.IsDefined(typeof(SwordCarryLocation), swordLocationInt))
                {
                    SwordLocation = (SwordCarryLocation)swordLocationInt;
                }
                if (FloorSwords != null)
                {
                    FloorSwords.ImportPositionsString(floorSwordsData ?? string.Empty, Engine, savePrefs: false);
                }
                CacheInteractables();
                RefreshAll();
            }
        }

        public void RefreshAll()
        {
            if (!IsVisitingTeammate && Engine != null)
            {
                Engine.LocalBlacksmithName = ForgeSettingsStore.PlayerNickname;
            }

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
                Sword heldDisplay = IsVisitingTeammate
                    ? (CoopBridge != null ? CoopBridge.CarriedVisitingSword : null)
                    : (SwordLocation == SwordCarryLocation.InPlayerHand ? sw : null);
                bool showHeld = heldDisplay != null && !HasBlockingModalOpen();
                HeldSwordVisual.UpdateHeldSword(heldDisplay, showHeld);
            }

            RefreshRackSwords();

            if (wallProbBoard != null) wallProbBoard.Refresh(Engine);
            if (calendarBoard != null) calendarBoard.Refresh(Engine);
            if (dragonAltarStation != null) dragonAltarStation.Refresh(Engine);
            if (vendingMachineStation != null) vendingMachineStation.Refresh(Engine);
            if (starterRelicTable != null)
            {
                starterRelicTable.Refresh(Engine);
                starterRelicTable.SetReplaceHighlightActive(IsPendingRelicReplace);
            }
            if (GhostPresence != null)
            {
                GhostPresence.SyncOffers(Engine);
                if (GhostPresence.HasNewOfferInteractables)
                {
                    GhostPresence.ConsumeNewOfferFlag();
                    CacheInteractables();
                }
                bool shouldGhostShow = Engine != null && Engine.State != null && Engine.State.GhostMerchant.Active;
                if (!GhostPresence.IsTransitioning && GhostPresence.IsVisible != shouldGhostShow)
                {
                    GhostPresence.ApplyImmediate(shouldGhostShow);
                }
            }
            if (minimalHud != null)
            {
                minimalHud.Refresh(Engine, cameraRig != null ? cameraRig.CurrentStation : WorkshopStation.AnvilAndProbBoard);
                minimalHud.SetContextualTarget(CurrentAimedInteractable, CurrentProximityInteractable, Engine);
            }
            WireTrackBContracts();
            if (minimalHud != null)
            {
                minimalHud.SetDropButtonVisible(CanDropHeldSword);
            }
            RelicCodexOverlay.SyncFromEngine(Engine);
            if (CodexStore != null && Engine != null)
            {
                if (CodexStore.SyncInventory(Engine))
                {
                    NotifyHudCodexProgress();
                }
            }
            UpdateFirstPersonHammerEquipState();
            UpdateOnboardingGuidanceVisuals();
            SwordInspectResolver.NotifyChanged();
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
