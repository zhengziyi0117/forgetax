#if UNITY_EDITOR
using System.Collections.Generic;
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.UI;
using ForgeTax.VFX;
using ForgeTax.Workshop;
using ForgeTax.Audio;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Track 1 (v20) automated end-to-end probe:
    /// 1. Joystick 4-way symmetry + floating zone + TouchLookPad drag.
    /// 2. P0-1 Anti-stuck single-tap forging & WeChat dropped-OnPointerUp watchdog.
    /// 3. P0-2 Complete 1:1 physical sword carry & station loop:
    ///    Day 1 empty Anvil -> Starter Relic -> Sword Rack (拿起铁剑) -> Anvil (放上铁砧 -> 挥锤锻造 -> 拿起铁剑)
    ///    -> Furnace (熔炉加热) -> Dragon Altar (放上祭坛 -> 敲响纳贡钟 -> Day 2) -> Vending Machine (投入实体剑 -> fresh sword on rack).
    /// </summary>
    public static class WorkshopGameplayProbe
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";
        private static readonly StringBuilder Log = new StringBuilder();
        private static int _pass, _fail;

        private static void Check(bool ok, string what)
        {
            if (ok) _pass++; else _fail++;
            string line = $"[Probe] {(ok ? "PASS" : "FAIL")} {what}";
            Log.AppendLine(line);
            Debug.Log(line);
        }

        private static void Info(string s)
        {
            Log.AppendLine("[Probe] INFO " + s);
            Debug.Log("[Probe] INFO " + s);
        }

        [MenuItem("ForgeTax/Run Track 1 Physical Loop & Anti-Stuck Probe (v20)")]
        public static void RunProbe()
        {
            PlayerPrefs.DeleteKey("ForgeTax_OnboardingDone_v26");
            PlayerPrefs.Save();
            _pass = _fail = 0;
            Log.Length = 0;
            ForgeGameController.TestSimulateHardwarePress = false;
            HoldStrikeTrigger.TestSimulateHardwarePress = false;
            TouchLookPad.TestSimulateHardwarePress = false;

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            var rig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            var joy = UnityEngine.Object.FindObjectOfType<MobileVirtualJoystick>(true);
            var look = UnityEngine.Object.FindObjectOfType<TouchLookPad>(true);
            var table = UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>(true);
            var anvilVis = UnityEngine.Object.FindObjectOfType<AnvilSwordVisual>(true);
            Camera cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();

            Check(ctrl != null && rig != null && hud != null && joy != null && look != null && table != null && anvilVis != null && cam != null,
                $"scene refs ready ctrl={ctrl != null} rig={rig != null} hud={hud != null} anvilVis={anvilVis != null}");
            if (ctrl == null || rig == null || hud == null) { Finish(); return; }

            var engine = new ForgeEngine();
            engine.StartNewRun();
            hud.Bind(ctrl);
            ctrl.InitializeForProbe(engine);

            // ---------------- 1. Joystick 4-way + TouchLookPad ----------------
            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            var rm = hudCanvas.renderMode; var wc = hudCanvas.worldCamera;
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay; hudCanvas.worldCamera = null;
            Canvas.ForceUpdateCanvases();
            RectTransform bg = joy.background != null ? joy.background : joy.GetComponent<RectTransform>();
            Vector3[] corners = new Vector3[4];
            bg.GetWorldCorners(corners);
            Vector2 c = (corners[0] + corners[2]) * 0.5f;
            float hw = Mathf.Max(20f, (corners[2].x - corners[0].x) * 0.5f);
            float hh = Mathf.Max(20f, (corners[2].y - corners[0].y) * 0.5f);

            Vector2 SampleJoy(Vector2 pt)
            {
                joy.ResetStick();
                joy.ExternalPointerDown(1, pt);
                Vector2 v = joy.Value;
                joy.ExternalPointerUp(1);
                return v;
            }
            Check(SampleJoy(c + new Vector2(-hw * 0.85f, 0f)).x < -0.9f, "joystick Left");
            Check(SampleJoy(c + new Vector2(hw * 0.85f, 0f)).x > 0.9f, "joystick Right");
            Check(SampleJoy(c + new Vector2(0f, hh * 0.85f)).y > 0.9f, "joystick Up");
            Check(SampleJoy(c + new Vector2(0f, -hh * 0.85f)).y < -0.9f, "joystick Down");

            // v0.28.0 (2958595): TouchLookPad zeroes the first drag step crossing dragDeadzonePx to eliminate
            // start-of-drag jump, and WorkshopCameraRig.AddLookDelta updates _targetSmoothYaw for smooth look.
            var targetYawField = typeof(WorkshopCameraRig).GetField("_targetSmoothYaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            float yaw0 = (float)targetYawField.GetValue(rig);
            look.ExternalPointerDown(10, new Vector2(900f, 360f));
            look.ExternalDrag(10, new Vector2(945f, 360f)); // crosses deadzone cleanly (delta=0, no jump)
            look.ExternalDrag(10, new Vector2(1025f, 360f)); // continuous drag rotates _targetSmoothYaw
            look.ExternalPointerUp(10, new Vector2(1025f, 360f));
            float yaw1 = (float)targetYawField.GetValue(rig);
            Check(Mathf.Abs(Mathf.DeltaAngle(yaw0, yaw1)) > 1f, $"TouchLookPad yaw drag ({yaw0:F1} -> {yaw1:F1})");

            // ---------------- 2. Day 1 starts with EMPTY Anvil (sword on Sword Rack) ----------------
            Check(ctrl.SwordLocation == SwordCarryLocation.OnSwordRack,
                $"Day 1 starts with sword on SwordRack (actual={ctrl.SwordLocation})");
            Check(!anvilVis.IsSwordVisibleOnAnvil,
                $"Day 1 starts with Anvil EMPTY (anvilVisible={anvilVis.IsSwordVisibleOnAnvil})");
            Check(ctrl.HeldSwordVisual != null && !ctrl.HeldSwordVisual.IsVisible,
                "Day 1 starts with hands empty (FirstPersonHeldSword hidden)");

            // ---------------- 3. Pick starter relic at West Relic Shelf (0 -> 1) ----------------
            Check(table.interactables != null && table.interactables.Length >= 3 && table.interactables[0] != null,
                "West Relic Shelf has 3 starter interactables");
            ctrl.SetContextualTargetsForTest(table.interactables[0], table.interactables[0]);
            // Original ForgeTax (ref_04_relic.jpg) shows starter relic inspect/confirm card before equipping;
            // v0.28 currently hides it -> assert original behavior and keep counted as FAIL until relic-confirm PR lands.
            Check(hud.relicInspectCard != null && hud.relicInspectCard.activeSelf,
                $"[KNOWN → relic-confirm PR] Starter relic 2D inspect card visible before equipping (matches original ref_04_relic.jpg; actual activeSelf={hud.relicInspectCard != null && hud.relicInspectCard.activeSelf})");
            hud.relicInspectTakeButton.onClick.Invoke();
            Check(engine.State.Relics.Count == 1 && !ctrl.NeedsStarterRelicChoice(),
                $"Starter relic picked (relics={engine.State.Relics.Count})");
            // v0.28.0 (2958595): intrusive Day-1 step locks disabled (GetDay1OnboardingStep == 0, Steam ForgeTax free-exploration parity).
            Check(hud.GetDay1OnboardingStep(engine) == 0 && hud.GetApproachHintText(2) == "拿起剑",
                $"v28 free-exploration onboarding disabled after starter relic (step={hud.GetDay1OnboardingStep(engine)}, hint='{hud.GetApproachHintText(2)}')");

            // ---------------- 4. Walk to Sword Rack -> 拿起铁剑 ----------------
            var rackWi = GameObject.Find("Station_SwordRack")?.GetComponent<WorkshopInteractable>();
            Check(rackWi != null, "Station_SwordRack interactable present");
            ctrl.SetContextualTargetsForTest(rackWi, rackWi);
            Check(hud.primaryActionLabel != null && hud.primaryActionLabel.text == "拿起剑",
                $"SwordRack primary button is '拿起剑' (actual='{hud.primaryActionLabel?.text}')");
            hud.primaryActionButton.onClick.Invoke();
            Check(ctrl.SwordLocation == SwordCarryLocation.InPlayerHand,
                $"After SwordRack pickup: SwordLocation == InPlayerHand (actual={ctrl.SwordLocation})");
            Check(ctrl.HeldSwordVisual != null && ctrl.HeldSwordVisual.IsVisible,
                "FirstPersonHeldSword is VISIBLE in player's right hand");
            // v0.28.0 (2958595): GetDay1OnboardingStep intentionally returns 0 (no forced step locks).
            Check(hud.GetDay1OnboardingStep(engine) == 0,
                $"v28 free-exploration onboarding stays 0 after picking up sword (step={hud.GetDay1OnboardingStep(engine)})");

            // ---------------- 8. Walk to Furnace -> 熔炉加热 ----------------
            var furnaceWi = GameObject.Find("Furnace_InteractHit")?.GetComponent<WorkshopInteractable>();
            Check(furnaceWi != null, "Furnace_InteractHit interactable present");
            ctrl.SetContextualTargetsForTest(furnaceWi, furnaceWi);
            Check(hud.primaryActionLabel.text == "熔炉加热",
                $"Furnace button is '熔炉加热' (actual='{hud.primaryActionLabel.text}')");
            hud.primaryActionButton.onClick.Invoke();
            Check(engine.GetSelectedSword().Preheated, "Held sword successfully preheated at Furnace");

            // ---------------- 5. Walk to Anvil -> 放上铁砧 ----------------
            var anvilWi = GameObject.Find("Anvil_InteractHit")?.GetComponent<WorkshopInteractable>();
            Check(anvilWi != null, "Anvil_InteractHit interactable present");
            ctrl.SetContextualTargetsForTest(anvilWi, anvilWi);
            Check(hud.primaryActionLabel != null && hud.primaryActionLabel.text == "放上铁砧",
                $"Anvil primary button while holding sword is '放上铁砧' (actual='{hud.primaryActionLabel?.text}')");
            hud.primaryActionButton.onClick.Invoke();
            Check(ctrl.SwordLocation == SwordCarryLocation.OnAnvil,
                $"After placing on Anvil: SwordLocation == OnAnvil (actual={ctrl.SwordLocation})");
            Check(ctrl.HeldSwordVisual != null && !ctrl.HeldSwordVisual.IsVisible,
                "FirstPersonHeldSword hidden after placing sword on Anvil");
            Check(anvilVis.IsSwordVisibleOnAnvil, "Sword is visibly lying flat on Anvil");
            // Deterministic anvil button label checks: (a) focused on anvil -> '拿起剑离开', (b) unfocused near anvil -> '拿起剑'
            Check(rig.IsStationFocused && hud.primaryActionLabel.text == "挥锤锻造" && hud.secondaryActionLabel.text == "拿起剑离开",
                $"Anvil buttons (focused) are '挥锤锻造' + '拿起剑离开' (primary='{hud.primaryActionLabel.text}', secondary='{hud.secondaryActionLabel.text}', focused={rig.IsStationFocused})");
            rig.SetMoveInput(new Vector2(0.8f, -0.8f));
            var rigUpd = typeof(WorkshopCameraRig).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            if (rigUpd != null) rigUpd.Invoke(rig, null);
            rig.SetMoveInput(Vector2.zero);
            hud.Refresh(engine, WorkshopStation.AnvilAndProbBoard);
            Check(!rig.IsStationFocused && hud.primaryActionLabel.text == "挥锤锻造" && hud.secondaryActionLabel.text == "拿起剑",
                $"Anvil buttons (unfocused) are '挥锤锻造' + '拿起剑' (primary='{hud.primaryActionLabel.text}', secondary='{hud.secondaryActionLabel.text}', focused={rig.IsStationFocused})");
            Check(hud.aimPromptRoot != null && hud.aimPromptRoot.activeSelf && hud.aimPromptText.text == "铁砧 · 挥锤锻造",
                $"Compact 1-line crosshair hover tag active on Anvil (actual='{hud.aimPromptText?.text}')");

            // ---------------- 6. P0-1 Single-Tap Anti-Stuck Test + Hammer Swing ----------------
            var holdTrigger = hud.primaryActionButton.GetComponent<HoldStrikeTrigger>();
            Check(holdTrigger != null, "HoldStrikeTrigger attached to primaryActionButton");
            int strikesBefore = ctrl.TotalStrikesExecuted;
            int animBefore = anvilVis.StrikeAnimationCount;
            int swStrikesBefore = engine.GetSelectedSword().Strikes;

            var ped = new PointerEventData(EventSystem.current) { pointerId = 1 };
            // 6a. Clean single tap: PointerDown + PointerUp -> EXACTLY 1 strike even after advancing 5s of frames!
            holdTrigger.OnPointerDown(ped);
            holdTrigger.OnPointerUp(ped);
            for (int f = 0; f < 30; f++)
            {
                holdTrigger.TickWatchdog(0.16f);
                ctrl.TickHammerWatchdogForTest(0.16f);
            }
            Check(ctrl.TotalStrikesExecuted == strikesBefore + 1,
                $"Single tap executes EXACTLY 1 strike (delta={ctrl.TotalStrikesExecuted - strikesBefore})");
            Check(!ctrl.IsHammerHeld && !holdTrigger.IsPressing && !holdTrigger.IsHoldRepeatActive,
                $"Single tap NEVER latches hold loop (held={ctrl.IsHammerHeld}, pressing={holdTrigger.IsPressing})");
            Check(anvilVis.StrikeAnimationCount == animBefore + 1 && anvilVis.IsHammerSwinging,
                $"Hammer swing animation triggered (count={anvilVis.StrikeAnimationCount}, swinging={anvilVis.IsHammerSwinging})");
            Check(engine.GetSelectedSword().Strikes == swStrikesBefore + 1,
                $"Single tap incremented sword Strikes by exactly 1 (before={swStrikesBefore}, after={engine.GetSelectedSword().Strikes}, lv=+{engine.GetSelectedSword().Level})");

            // 6b. Dropped OnPointerUp watchdog test (WeChat touch cancel / Input.touchCount == 0)
            int strikesBeforeDrop = ctrl.TotalStrikesExecuted;
            ForgeGameController.TestSimulateHardwarePress = false;
            HoldStrikeTrigger.TestSimulateHardwarePress = false;
            holdTrigger.OnPointerDown(ped); // Deliberately NO OnPointerUp!
            // Advance frames with no hardware touch down -> watchdog MUST kill hold immediately!
            for (int f = 0; f < 30; f++)
            {
                holdTrigger.TickWatchdog(0.16f);
                ctrl.TickHammerWatchdogForTest(0.16f);
            }
            Check(ctrl.TotalStrikesExecuted == strikesBeforeDrop + 1,
                $"Dropped OnPointerUp executes ONLY 1 strike, zero auto-loop (delta={ctrl.TotalStrikesExecuted - strikesBeforeDrop})");
            Check(!ctrl.IsHammerHeld && !holdTrigger.IsPressing && !holdTrigger.IsHoldRepeatActive,
                $"Watchdog immediately cleared stuck hold state (held={ctrl.IsHammerHeld}, pressing={holdTrigger.IsPressing})");

            // ---------------- 7. Pick up forged sword from Anvil (拿起铁剑) ----------------
            hud.secondaryActionButton.onClick.Invoke();
            Check(ctrl.SwordLocation == SwordCarryLocation.InPlayerHand,
                $"Picked up forged sword from Anvil -> InPlayerHand (actual={ctrl.SwordLocation})");
            Check(!anvilVis.IsSwordVisibleOnAnvil && ctrl.HeldSwordVisual.IsVisible,
                "Anvil empty and FirstPersonHeldSword visible again");

            // ---------------- 9. Walk to Dragon Altar -> 放上祭坛 -> 敲响纳贡钟 -> Day 2 ----------------
            var altarWi = GameObject.Find("AltarTable")?.GetComponent<WorkshopInteractable>();
            var bellWi = GameObject.Find("TributeBell")?.GetComponent<WorkshopInteractable>();
            Check(altarWi != null && bellWi != null, "Dragon Altar & TributeBell interactables present");
            ctrl.SetContextualTargetsForTest(altarWi, altarWi);
            Check(hud.primaryActionLabel.text == "放上贡台",
                $"Altar primary button while holding sword is '放上贡台' (actual='{hud.primaryActionLabel.text}')");
            hud.primaryActionButton.onClick.Invoke();
            Check(ctrl.SwordLocation == SwordCarryLocation.OnDragonAltar && engine.GetSelectedSword().OnAltar,
                $"Sword placed on Dragon Altar (loc={ctrl.SwordLocation}, onAltar={engine.GetSelectedSword().OnAltar})");
            Check(!ctrl.HeldSwordVisual.IsVisible, "Hands empty after placing sword on Dragon Altar");

            ctrl.SetContextualTargetsForTest(bellWi, bellWi);
            // v0.30.0 (2396e52): multi-sword altar loop shows '取回剑 (N)' on secondary button.
            Check(hud.primaryActionLabel.text == "敲钟" && hud.secondaryActionLabel.text == "取回剑 (1)",
                $"Bell buttons are '敲钟' + '取回剑 (1)' (p='{hud.primaryActionLabel.text}', s='{hud.secondaryActionLabel.text}')");
            hud.primaryActionButton.onClick.Invoke();
            Check(engine.State.Day == 2, $"Ringing bell advanced Day 1 -> Day 2 (actual={engine.State.Day})");
            Check(ctrl.SwordLocation == SwordCarryLocation.OnSwordRack && !anvilVis.IsSwordVisibleOnAnvil,
                $"Day 2 starts with fresh sword on SwordRack and empty Anvil (loc={ctrl.SwordLocation})");

            // ---------------- 10. Day 2 Vending Machine: 投入实体剑 -> fresh sword spawns on Rack (no soft-lock) ----------------
            ctrl.SetContextualTargetsForTest(rackWi, rackWi);
            hud.primaryActionButton.onClick.Invoke();
            Check(ctrl.SwordLocation == SwordCarryLocation.InPlayerHand, "Day 2 picked up fresh sword from SwordRack");

            var vendInsertWi = GameObject.Find("VendingInsert_InteractHit")?.GetComponent<WorkshopInteractable>();
            Check(vendInsertWi != null, "VendingInsert interactable present");
            ctrl.SetContextualTargetsForTest(vendInsertWi, vendInsertWi);
            Check(hud.primaryActionLabel.text == "投入剑" || hud.primaryActionLabel.text.Contains("投手中剑换币"),
                $"VendingInsert button while holding sword is '投入剑' or v25 '投手中剑换币' (actual='{hud.primaryActionLabel.text}')");
            int coinsBefore = engine.State.VendingSwordCoins;
            hud.primaryActionButton.onClick.Invoke();
            Check(engine.State.VendingSwordCoins > coinsBefore,
                $"Vending sword credit incremented ({coinsBefore} -> {engine.State.VendingSwordCoins})");
            Check(engine.State.Swords.Count >= 1 && ctrl.SwordLocation == SwordCarryLocation.OnSwordRack,
                $"Fresh sword blank spawned on SwordRack after vending insert (swords={engine.State.Swords.Count}, loc={ctrl.SwordLocation})");
            Check(!ctrl.HeldSwordVisual.IsVisible, "Hands empty after inserting sword into vending machine");


            // ---------------- 11. v21 Crosshair Hover Ring + Station Highlight + Empty-Wall Clear ----------------
            var hoverCtrl = ctrl.EnsureHoverAndBeacon();
            ctrl.SetContextualTargetsForTest(anvilWi, anvilWi);
            Check(hud.IsCrosshairHoverActive, "Crosshair hover ring active when aiming at Anvil");
            Check(hud.crosshairImage != null && hud.crosshairImage.sprite == hud.crosshairRingSprite,
                "Crosshair sprite morphed to bright-gold ring on hover");
            Check(!string.IsNullOrEmpty(hud.CurrentHoverPromptText) && hud.CurrentHoverPromptText.Contains("铁砧"),
                $"Crosshair hover tag shows Anvil action (actual='{hud.CurrentHoverPromptText}')");
            Check(hoverCtrl != null && hoverCtrl.IsHighlightActive && hoverCtrl.HighlightedTarget == anvilWi,
                "Soft warm-gold MaterialPropertyBlock highlight active on aimed Anvil");

            ctrl.SetContextualTargetsForTest(null, null);
            Check(!hud.IsCrosshairHoverActive && string.IsNullOrEmpty(hud.CurrentHoverPromptText),
                "Crosshair hover ring & tag clear when aiming at empty wall");
            Check(hud.crosshairImage != null && hud.crosshairImage.sprite == hud.crosshairDotSprite,
                "Crosshair sprite restored to idle dot on empty wall");
            Check(hoverCtrl != null && !hoverCtrl.IsHighlightActive,
                "Station hover highlight cleanly restored when looking away (zero material leak)");

            // ---------------- 12. v21 In-Run Menu (☰) Restart + 1-Tap Confirm + Full State/Camera Reset ----------------
            // Dirty player position, yaw, sword state, and Day before clicking Menu -> Restart
            var camRig = ctrl.cameraRig;
            camRig.transform.position = new Vector3(1.80f, 1.66f, -1.20f);
            camRig.AddLookDelta(new Vector2(220f, -20f));
            Check(hud.menuButton != null && hud.menuPanel != null && hud.menuRestartButton != null,
                "Top-left Menu button & MenuModal wired");
            hud.menuButton.onClick.Invoke();
            Check(hud.IsMenuModalOpen && hud.menuPanel.activeSelf, "Clicking ☰ opens MenuModal");
            Check(!hud.touchLookPad.RaycastEnabled && (hud.floatingJoystickZone == null || !hud.floatingJoystickZone.RaycastEnabled),
                "Opening MenuModal disables TouchLookPad & FloatingJoystickZone raycast interception");

            // Audio mute toggle works & persists
            bool muteBefore = MinimalHudController.AudioMuted;
            hud.menuAudioToggleButton.onClick.Invoke();
            Check(MinimalHudController.AudioMuted != muteBefore, "Menu Audio/BGM toggle flips AudioMuted");
            hud.menuAudioToggleButton.onClick.Invoke();
            Check(MinimalHudController.AudioMuted == muteBefore, "Menu Audio/BGM toggle restores AudioMuted");

            // v21 audio integration: ☰ menu mute toggle propagates to WorkshopAudioManager (unified ForgeTax_AudioMuted key)
            var audioMgr = WorkshopAudioManager.Instance ?? UnityEngine.Object.FindObjectOfType<WorkshopAudioManager>(true);
            if (audioMgr == null)
            {
                var audioGo = new GameObject("[WorkshopAudioManager_Probe]");
                audioMgr = audioGo.AddComponent<WorkshopAudioManager>();
                // In EditMode AddComponent does not invoke Awake(); invoke BuildSources() so _sfxSource is initialized for the volume guard.
                var buildSourcesMi = typeof(WorkshopAudioManager).GetMethod("BuildSources", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (buildSourcesMi != null) buildSourcesMi.Invoke(audioMgr, null);
            }
            audioMgr.BindMenuMuteToggle();
            Check(WorkshopAudioManager.MutePrefsKey == "ForgeTax_AudioMuted", $"WorkshopAudioManager uses unified mute key ({WorkshopAudioManager.MutePrefsKey})");
            Check(audioMgr.IsMuted == MinimalHudController.AudioMuted, $"WorkshopAudioManager initial mute matches menu state (mgr={audioMgr.IsMuted}, hud={MinimalHudController.AudioMuted})");
            Check(audioMgr.SfxSourceVolume >= 0.99f,
                $"SFX AudioSource initializes at full volume (got {audioMgr.SfxSourceVolume:0.00}) — silent PlayOneShot regression guard");
            hud.menuAudioToggleButton.onClick.Invoke();
            Check(audioMgr.IsMuted == MinimalHudController.AudioMuted && audioMgr.IsMuted != muteBefore,
                $"Menu mute toggle propagates to WorkshopAudioManager (mgr={audioMgr.IsMuted}, hud={MinimalHudController.AudioMuted})");
            Check(PlayerPrefs.GetInt("ForgeTax_AudioMuted", -1) == (MinimalHudController.AudioMuted ? 1 : 0), "Unified ForgeTax_AudioMuted persisted after menu mute");
            hud.menuAudioToggleButton.onClick.Invoke();
            Check(audioMgr.IsMuted == MinimalHudController.AudioMuted && audioMgr.IsMuted == muteBefore,
                $"Menu unmute toggle propagates to WorkshopAudioManager (mgr={audioMgr.IsMuted}, hud={MinimalHudController.AudioMuted})");
            Check(audioMgr.SfxSourceVolume >= 0.99f,
                $"Unmute restores SFX AudioSource to full volume (got {audioMgr.SfxSourceVolume:0.00})");
            var bgmClipMeta = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Resources/Audio/bgm_workshop_loop.ogg");
            var ambClipMeta = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Resources/Audio/amb_furnace_fire_loop.ogg");
            var dragonClip = Resources.Load<AudioClip>("Audio/sfx_dragon_growl");
            Check(bgmClipMeta != null && ambClipMeta != null && Resources.Load<AudioClip>("Audio/sfx_bell_tribute") != null && dragonClip != null,
                "BGM / furnace ambience / SFX / dragon growl clips load from Resources/Audio");
            Check(!AssetDatabase.IsValidFolder("Assets/_Project/Audio"), "Duplicate Assets/_Project/Audio copies removed");

            // 1st click on MenuRestartBtn enters anti-misclick confirm state; does NOT wipe yet
            hud.menuRestartButton.onClick.Invoke();
            Check(engine.State.Day == 2 && hud.menuRestartLabel.text.Contains("确认"),
                $"1st click on MenuRestartBtn shows confirm state without wiping (day={engine.State.Day}, label='{hud.menuRestartLabel.text}')");

            // 2nd click executes full restart
            hud.menuRestartButton.onClick.Invoke();
            Check(!hud.IsMenuModalOpen && !hud.menuPanel.activeSelf, "MenuModal closed after in-run restart");
            Check(hud.touchLookPad.RaycastEnabled, "TouchLookPad raycast re-enabled after MenuModal closes");
            Check(engine.State.Day == 1 && engine.State.Gold == 0 && engine.State.Relics.Count == 0 && engine.State.DragonRage == 0,
                $"In-run Restart reset core run state (day={engine.State.Day}, gold={engine.State.Gold}, relics={engine.State.Relics.Count}, rage={engine.State.DragonRage})");
            Check(ctrl.SwordLocation == SwordCarryLocation.OnSwordRack && !ctrl.HeldSwordVisual.IsVisible && !anvilVis.IsSwordVisibleOnAnvil,
                "In-run Restart reset physical sword loop (OnSwordRack, hands empty, anvil empty)");
            Check(Vector3.Distance(camRig.transform.position, camRig.SpawnPosition) < 0.05f && Mathf.Abs(Mathf.DeltaAngle(camRig.Yaw, 243f)) < 6f,
                $"In-run Restart reset player position & camera yaw facing west-wall delivery chute (pos={camRig.transform.position}, yaw={camRig.Yaw:0.0})");
            Check(hud.toastText != null && hud.toastText.gameObject.activeSelf && hud.toastText.text.Contains("已重新开始第 1 天"),
                $"Restart shows visual Toast confirmation (actual='{hud.toastText?.text}')");

            // ---------------- 13. v28 Day 1 free-exploration flow (Steam ForgeTax parity, commit 2958595) ----------------
            // v0.28.0 intentionally disabled forced step locks and the Day-1 3D beacon (GetDay1OnboardingStep == 0).
            // Verify beacon stays hidden and the full Day-1 physical loop still completes cleanly.
            PlayerPrefs.DeleteKey("ForgeTax_OnboardingDone_v26");
            PlayerPrefs.Save();
            ctrl.UpdateOnboardingGuidanceVisuals();
            Check(hud.GetDay1OnboardingStep(engine) == 0,
                $"v28 Day 1 free-exploration: no forced onboarding step after restart (step={hud.GetDay1OnboardingStep(engine)})");
            Check(!hoverCtrl.IsBeaconVisible, "v28 Day 1 intrusive 3D diamond beacon stays hidden");

            // Pick starter relic
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.UpdateOnboardingGuidanceVisuals();
            Check(engine.State.Relics.Count == 1 && hud.GetDay1OnboardingStep(engine) == 0,
                $"v28 Day 1 starter relic picked cleanly without step lock (relics={engine.State.Relics.Count}, step={hud.GetDay1OnboardingStep(engine)})");

            // Pick up sword from rack
            ctrl.SetContextualTargetsForTest(rackWi, rackWi);
            hud.primaryActionButton.onClick.Invoke();
            ctrl.UpdateOnboardingGuidanceVisuals();
            Check(ctrl.SwordLocation == SwordCarryLocation.InPlayerHand && hud.GetDay1OnboardingStep(engine) == 0,
                $"v28 Day 1 sword picked from rack without step lock (loc={ctrl.SwordLocation}, step={hud.GetDay1OnboardingStep(engine)})");

            // Place sword on anvil
            ctrl.SetContextualTargetsForTest(anvilWi, anvilWi);
            hud.primaryActionButton.onClick.Invoke();
            ctrl.UpdateOnboardingGuidanceVisuals();
            Check(ctrl.SwordLocation == SwordCarryLocation.OnAnvil && hud.GetDay1OnboardingStep(engine) == 0,
                $"v28 Day 1 sword placed on anvil without step lock (loc={ctrl.SwordLocation}, step={hud.GetDay1OnboardingStep(engine)})");

            // Forge 1 strike & pick up sword
            int day1StrikesBefore = engine.GetSelectedSword().Strikes;
            ctrl.ExecuteSingleForgeStrike();
            ctrl.OnPickUpSwordFromAnvil();
            ctrl.UpdateOnboardingGuidanceVisuals();
            Check(engine.GetSelectedSword().Strikes == day1StrikesBefore + 1 && ctrl.SwordLocation == SwordCarryLocation.InPlayerHand && hud.GetDay1OnboardingStep(engine) == 0,
                $"v28 Day 1 forged & picked up sword cleanly (strikes={engine.GetSelectedSword().Strikes}, loc={ctrl.SwordLocation})");

            // Place on Dragon Altar & ring bell -> Day 2, onboarding complete (Step 0) & beacon hidden
            ctrl.OnPlaceSwordOnAltar();
            ctrl.OnRingBellClicked();
            ctrl.UpdateOnboardingGuidanceVisuals();
            Check(engine.State.Day == 2 && hud.GetDay1OnboardingStep(engine) == 0 && !hoverCtrl.IsBeaconVisible,
                $"Day 1 tribute completes onboarding and hides beacon (day={engine.State.Day}, step={hud.GetDay1OnboardingStep(engine)}, beacon={hoverCtrl.IsBeaconVisible})");
            Check(MinimalHudController.IsOnboardingDone(), "v26 onboarding_done flag persisted after Day 1 tribute");

            // ---------------- 14. v21 EndRunModal (Game Over) Restart with Time.timeScale == 0 ----------------
            engine.State.GameOver = true;
            engine.State.DragonRage = 3;
            Time.timeScale = 0f;
            ctrl.RefreshAll();
            Check(hud.endRunPanel != null && hud.endRunPanel.activeSelf, "EndRunModal visible on GameOver");
            Check(!hud.touchLookPad.RaycastEnabled && (hud.floatingJoystickZone == null || !hud.floatingJoystickZone.RaycastEnabled),
                "EndRunModal disables TouchLookPad & FloatingJoystickZone raycasts so taps cannot be swallowed");

            hud.endRunRestartButton.onClick.Invoke();
            Check(Mathf.Approximately(Time.timeScale, 1f), $"EndRunModal Restart restored Time.timeScale=1 (actual={Time.timeScale})");
            Check(!engine.State.GameOver && !hud.endRunPanel.activeSelf, "EndRunModal closed & GameOver cleared after restart");
            Check(engine.State.Day == 1 && ctrl.SwordLocation == SwordCarryLocation.OnSwordRack && hud.touchLookPad.RaycastEnabled,
                $"EndRunModal Restart started clean Day 1 run with controls restored (day={engine.State.Day}, loc={ctrl.SwordLocation})");

            // ---------------- 15. v22 3D Physical Swords (Rack + Altar), Delivery Chute, Dragon Claw Cutscene & Matte Shaders ----------------
            var rackSt = ctrl.swordRackStation ?? UnityEngine.Object.FindObjectOfType<SwordRackStation>(true);
            var altarSt = ctrl.dragonAltarStation ?? UnityEngine.Object.FindObjectOfType<DragonAltarStation>(true);
            Check(rackSt != null, "v22 SwordRackStation component present");
            Check(GameObject.Find("RackSword_Blade_0") == null && GameObject.Find("RackSword_Blade_1") == null,
                "v22 Legacy horizontal Cube placeholder bars deleted from Sword Rack");
            Check(rackSt != null && rackSt.slotRoots != null && rackSt.slotRoots.Length == SwordRackStation.MaxRackSlots,
                $"v22 Sword Rack has {SwordRackStation.MaxRackSlots} real 3D upright slots");
            Check(rackSt != null && rackSt.VisibleSwordCount == ForgeData.DailyMorningSwords,
                $"v22 Day 1 Sword Rack visibly displays all {ForgeData.DailyMorningSwords} upright 3D swords (actual={rackSt?.VisibleSwordCount})");
            Check(GameObject.Find("Station_SwordChute") != null && rackSt != null && rackSt.chuteHatchDoor != null,
                "v22 Daily Sword Delivery Chute & hinged HatchDoor present on west wall");

            // Picking up a specific sword slot reduces visible rack swords 3 -> 2, and putting it back restores 2 -> 3
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            int slot1Id = rackSt.GetSwordIdAtSlot(1);
            ctrl.OnPickUpSwordFromRack(1);
            Check(engine.State.SelectedSwordId == slot1Id && rackSt.VisibleSwordCount == 2,
                $"v22 Picking slot 1 selects exact sword & reduces visible rack swords 3 -> 2 (visible={rackSt.VisibleSwordCount})");
            ctrl.OnPickUpSwordFromRack(-1);
            Check(rackSt.VisibleSwordCount == 3, $"v22 Returning sword restores visible rack swords 2 -> 3 (visible={rackSt.VisibleSwordCount})");

            // Morning delivery animation (normal & angry throw) opens hatch and settles cleanly
            rackSt.StepDeliveryForTest(0.35f, angryThrow: true);
            Check(rackSt.IsDeliveryPlaying && rackSt.LastDeliveryWasAngry, "v22 Angry-throw morning delivery activates cleanly");
            rackSt.FinishDeliveryImmediate();
            Check(!rackSt.IsDeliveryPlaying && rackSt.VisibleSwordCount == 3, "v22 Morning delivery settles cleanly back to 3 upright slots");

            // Dragon Altar 3D physical sword (unscaled mount, NOT child of non-uniform AltarTable, zero 2D SpriteRenderer)
            ctrl.OnPickUpSwordFromRack(0);
            ctrl.OnPlaceSwordOnAltar();
            Check(altarSt != null && altarSt.altarSwordMount != null && altarSt.altarSwordMount.localScale == Vector3.one,
                $"v22 AltarSwordMount is unscaled (scale={altarSt?.altarSwordMount?.localScale})");
            Check(altarSt != null && altarSt.altarSwordMount != null && altarSt.altarSwordMount.parent != null && altarSt.altarSwordMount.parent.name != "AltarTable",
                $"v22 AltarSwordMount is NOT parented under non-uniform AltarTable (parent={altarSt?.altarSwordMount?.parent?.name})");
            Check(altarSt != null && altarSt.VisibleAltarSwordCount == 1,
                $"v22 Dragon Altar displays real 3D physical sword (visible={altarSt?.VisibleAltarSwordCount})");
            Check(altarSt != null && altarSt.altarSwordMount.GetComponentInChildren<SpriteRenderer>(true) == null,
                "v22 Legacy squashed 2D SpriteRenderer removed from Dragon Altar");

            // 3D Dragon Claw Cutscene pose: t=0.92s extends claw over 3D sword; t=1.55s drags sword into cage; EndCutsceneOverride hides claw
            Check(altarSt != null && altarSt.dragonClawRig != null && altarSt.dragonClawRig.Find("DragonClaw_Model") != null,
                "v22 3D DragonClawRig with DragonClaw.obj model present");
            altarSt.BeginCutsceneOverride(1, true);
            altarSt.ApplyCutscenePose(0.92f, true, 1);
            Check(altarSt.IsClawExtended && altarSt.VisibleAltarSwordCount == 1,
                $"v22 Cutscene t=0.92s extends Dragon Claw over 3D altar sword (extended={altarSt.IsClawExtended}, swords={altarSt.VisibleAltarSwordCount})");
            altarSt.ApplyCutscenePose(1.55f, true, 1);
            Check(altarSt.VisibleAltarSwordCount == 0,
                $"v22 Cutscene t=1.55s drags 3D sword into dragon cage (swords={altarSt.VisibleAltarSwordCount})");
            altarSt.EndCutsceneOverride();
            Check(!altarSt.dragonClawRig.gameObject.activeSelf, "v22 EndCutsceneOverride hides DragonClawRig cleanly");

            // ---------------- 16. v22 review P1-1 input lock during tribute cutscene ----------------
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.OnPickUpSwordFromRack(0);
            var locBeforeLock = ctrl.SwordLocation;
            int dayBeforeLock = engine.State.Day;
            int altarBeforeLock = engine.State.Swords.FindAll(x => x.OnAltar).Count;
            ctrl.SetTributeCutscenePlayingForTest(true);
            Check(ctrl.IsTributeCutscenePlaying, "P1-1 cutscene lock engaged for test");
            ctrl.OnPlaceSwordOnAnvil();
            ctrl.OnPlaceSwordOnAltar();
            ctrl.OnPickUpSwordFromAltar();
            ctrl.OnInsertSwordToVendingClicked();
            ctrl.OnPreheatClicked();
            ctrl.ExecuteSingleForgeStrike();
            ctrl.OnPickUpSwordFromAnvil();
            ctrl.CycleSword(1);
            ctrl.OnToggleAltarClicked();
            ctrl.OnRingBellClicked();
            var altarWiLock = GameObject.Find("AltarTable")?.GetComponent<WorkshopInteractable>();
            if (altarWiLock != null) ctrl.InteractWith(altarWiLock);
            var rackSlotLock = rackSt.slotInteractables != null && rackSt.slotInteractables.Length > 1 ? rackSt.slotInteractables[1] : null;
            if (rackSlotLock != null) ctrl.InteractWith(rackSlotLock);
            ctrl.OnTouchWorldTap(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            Check(ctrl.SwordLocation == locBeforeLock && engine.State.Day == dayBeforeLock
                  && engine.State.Swords.FindAll(x => x.OnAltar).Count == altarBeforeLock,
                $"P1-1 all station/world actions rejected while tribute cutscene plays (loc={ctrl.SwordLocation}, day={engine.State.Day})");
            Check(!ctrl.CanStartTouchHoldAt(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)), "P1-1 hammer touch-hold rejected during tribute cutscene");
            ctrl.SetTributeCutscenePlayingForTest(false);
            ctrl.OnPlaceSwordOnAnvil();
            Check(ctrl.SwordLocation == SwordCarryLocation.OnAnvil, "P1-1 actions accepted again after cutscene lock released");
            ctrl.OnPickUpSwordFromAnvil();

            // ---------------- 17. v22 review P1-4 sculpted dragon claw + cage rim light ----------------
            int cubeParts = 0, sphereParts = 0, clawMeshes = 0, clawTris = 0;
            bool hasTalonMat = false, hasScaleMat = false;
            foreach (var mf in altarSt.dragonClawRig.GetComponentsInChildren<MeshFilter>(true))
            {
                clawMeshes++;
                if (mf.sharedMesh != null)
                {
                    clawTris += mf.sharedMesh.triangles.Length / 3;
                    if (mf.sharedMesh.name == "Cube") cubeParts++;
                    if (mf.sharedMesh.name == "Sphere") sphereParts++;
                }
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                {
                    if (mr.sharedMaterial.name.Contains("DragonTalon")) hasTalonMat = true;
                    if (mr.sharedMaterial.name.Contains("DragonScale")) hasScaleMat = true;
                }
            }
            bool clawObjLoaded = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/DragonClaw.obj") != null;
            Check(clawObjLoaded && cubeParts == 0 && sphereParts == 0 && clawMeshes >= 2 && clawTris > 600 && hasTalonMat && hasScaleMat,
                $"P1-4 DragonClawRig uses continuous lofted DragonClaw.obj (hide + talons), no cube/sphere beads (obj={clawObjLoaded}, meshes={clawMeshes}, tris={clawTris}, cubes={cubeParts}, spheres={sphereParts})");
            Check(altarSt.dragonCageRimLight != null && altarSt.dragonCageRimLight.name == "DragonCage_RimLight", "P1-4 DragonCage_RimLight present");
            altarSt.BeginCutsceneOverride(1, true);
            altarSt.ApplyCutscenePose(0.92f, true, 1);
            Check(altarSt.dragonCageRimLight != null && altarSt.dragonCageRimLight.enabled && altarSt.dragonCageRimLight.intensity > 1f,
                $"P1-4 cage rim light lit during claw grab frame (intensity={altarSt.dragonCageRimLight?.intensity:0.0})");
            altarSt.EndCutsceneOverride();
            Check(altarSt.dragonCageRimLight == null || !altarSt.dragonCageRimLight.enabled, "P1-4 cage rim light off after cutscene");

            // ---------------- 18. v22 review P1-2 morning delivery animates only newly delivered swords ----------------
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            // Offer only 1 sword so 2 carry over to the next morning
            ctrl.OnPickUpSwordFromRack(0);
            ctrl.OnPlaceSwordOnAltar();
            var idsBefore = new HashSet<int>();
            foreach (var swx in engine.State.Swords) idsBefore.Add(swx.Id);
            ctrl.OnRingBellClicked();
            var newIds = ctrl.LastMorningDeliveryNewSwordIds;
            Check(engine.State.Day == 2 && newIds != null && newIds.Count >= 3 && engine.State.Swords.Count > newIds.Count,
                $"P1-2 day 2 has carryover + newly delivered swords (total={engine.State.Swords.Count}, new={newIds?.Count})");
            rackSt.FinishDeliveryImmediate();
            ctrl.RefreshAll();
            rackSt.StepDeliveryForTest(0.30f, angryThrow: false, newlyDeliveredSwordIds: newIds);
            int animatedNew = 0, animatedOld = 0, restingOld = 0;
            var animated = new HashSet<int>(rackSt.DeliveryAnimatedSlots);
            for (int i = 0; i < rackSt.slotRoots.Length; i++)
            {
                int sid = rackSt.GetSwordIdAtSlot(i);
                if (rackSt.slotRoots[i] == null || !rackSt.slotRoots[i].gameObject.activeSelf) continue;
                bool isNew = newIds != null && newIds.Contains(sid);
                if (animated.Contains(i)) { if (isNew) animatedNew++; else animatedOld++; }
                else if (!isNew) restingOld++;
            }
            Check(animatedOld == 0 && animatedNew >= 1 && restingOld >= 1,
                $"P1-2 only newly delivered swords fly from the chute; carryover swords stay in place (animatedNew={animatedNew}, animatedOld={animatedOld}, restingCarryover={restingOld})");
            rackSt.FinishDeliveryImmediate();

            // Matte PBR material bounds check (#6 de-plasticize)
            var matStone = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_DarkForgeStone.mat");
            var matWood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_AltarDarkWood.mat");
            var matAnvil = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_AnvilCastIron.mat");
            var matBrass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_Brass.mat");
            Check(matStone != null && matStone.GetFloat("_Smoothness") <= 0.10f && matWood != null && matWood.GetFloat("_Smoothness") <= 0.14f,
                $"v22 Matte stone/wood smoothness tuned (stone={matStone?.GetFloat("_Smoothness"):0.00}, wood={matWood?.GetFloat("_Smoothness"):0.00})");
            Check(matAnvil != null && matAnvil.GetFloat("_Smoothness") <= 0.24f && matBrass != null && matBrass.GetFloat("_AlbedoGain") <= 6.0f,
                $"v22 Matte cast iron & balanced brass tuned (anvilSmooth={matAnvil?.GetFloat("_Smoothness"):0.00}, brassGain={matBrass?.GetFloat("_AlbedoGain"):0.0})");

            RunV23TrackAChecks(ctrl, engine, camRig, anvilVis, rackSt);
            RunV24TrackAChecks(ctrl, engine, camRig, anvilVis);
            RunV24UnifiedContractChecks(ctrl, engine, camRig, hud, anvilVis);

            // U-12 relic shelf visuals (dark charcoal pads, hanging iron chain, reworked chalice & bent nail)
            var u12Res = U12RelicShelfProbe.RunChecks(ctrl.starterRelicTable, engine);
            foreach (var u12Line in u12Res.lines)
            {
                bool ok = u12Line.StartsWith("[PASS]");
                string msg = u12Line.Length > 7 ? u12Line.Substring(7) : u12Line;
                Check(ok, msg);
            }
            RunV25RelicChecks(ctrl, engine, camRig, hud);
            RunV26UiChecks(ctrl, engine, hud);
            RunV25kCombViewChecks(ctrl, camRig);
            RunV25lCombMaterialChecks(ctrl, camRig);

            RunP01SaveRoundTripReflectionProbe();
            RunAuditRegressionChecks(ctrl, hud);
            HammerOverexposureProbe.RunChecks(ctrl, hud, Check, Info);

            RunP02MerchantSwordValueProbe();
            RunP1AnvilGeometryProbe();
            Calendar24DayProbe.RunChecks(Check, Info);

            SwordRackClipProbe.RunChecks(ctrl, Check, Info);

            hudCanvas.renderMode = rm; hudCanvas.worldCamera = wc;
            // Run before the main probe reloads the scene.
            AnvilSwordOrientationProbe.RunChecks(ctrl, Check);
            DragonCageCounterProbe.RunChecks(ctrl, Check);
            SaveMigrationLeftoversProbe.RunChecks(Check);
            RunP1NoAdAndWxLeakProbe();
            Finish();
        }

        [MenuItem("ForgeTax/Capture v21 20:9 Verification Shots")]
        public static void CaptureV21Shots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            const int W = 1600;
            const int H = 720;
            string shotDir = ResolveProbeOutDir("v21_shots");
            Directory.CreateDirectory(shotDir);

            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            MinimalHudController hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            WorkshopCameraRig camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (hudCanvas == null || ctrl == null || hud == null || camRig == null || mainCam == null)
                throw new Exception("[V21Shots] Missing core scene components");

            var origMode = hudCanvas.renderMode;
            var origCam = hudCanvas.worldCamera;
            var origPlane = hudCanvas.planeDistance;

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            mainCam.targetTexture = rt;
            mainCam.aspect = (float)W / H;

            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;

            void Snap(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                mainCam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(82);
                UnityEngine.Object.DestroyImmediate(tex);
                string outPath = Path.Combine(shotDir, fileName);
                File.WriteAllBytes(outPath, jpg);
                Debug.Log($"[V21Shots] Saved {outPath} ({jpg.Length / 1024} KB)");
            }

            // Initialize fresh run
            var engine = new ForgeEngine(new SystemRng(42));
            hud.Bind(ctrl);
            hud.ApplySafeArea();
            ctrl.InitializeForProbe(engine);

            // Shot 1: Day 1 Step 3/4 — holding sword facing North Anvil with gold crosshair ring, hover tag, warm-gold anvil highlight, and diamond beacon!
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.OnPickUpSwordFromRack();
            camRig.transform.position = new Vector3(-0.74f, 1.66f, 0.72f);
            camRig.transform.rotation = Quaternion.Euler(14f, 0f, 0f);
            var anvilWi = GameObject.Find("Anvil_InteractHit")?.GetComponent<WorkshopInteractable>();
            ctrl.SetContextualTargetsForTest(anvilWi, anvilWi);
            hud.Refresh(engine, WorkshopStation.AnvilAndProbBoard);
            ctrl.UpdateOnboardingGuidanceVisuals();
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("01_onboarding_hover_anvil.jpg");

            // Shot 2: Immediately after clicking Restart — clean Day 1 spawn facing Starter Relic Shelf with [1/5] banner, diamond beacon, ☰ menu button, and Toast!
            ctrl.OnRestartRunClicked();
            // Clear black fade overlay so the screenshot shows the crisp post-restart Day 1 frame
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            ctrl.RefreshAll();
            Snap("02_post_restart_clean_day1.jpg");

            // Shot 3: ☰ Menu open with anti-misclick restart confirm (确认重开？（再次点击）) + 音效 / BGM mute toggle
            hud.menuButton.onClick.Invoke();
            hud.menuRestartButton.onClick.Invoke();
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Debug.Log($"[V21Shots] menu open={hud.IsMenuModalOpen} restartLabel='{(hud.menuRestartLabel != null ? hud.menuRestartLabel.text : "null")}' audioLabel='{(hud.menuAudioToggleLabel != null ? hud.menuAudioToggleLabel.text : "null")}'");
            Snap("03_menu_restart_confirm.jpg");
            hud.CloseMenuPanel();

            mainCam.targetTexture = null;
            hudCanvas.renderMode = origMode;
            hudCanvas.worldCamera = origCam;
            hudCanvas.planeDistance = origPlane;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        [MenuItem("ForgeTax/Capture v22 20:9 Verification Shots")]
        public static void CaptureV22Shots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            const int W = 1600;
            const int H = 720;
            string shotDir = ResolveProbeOutDir("v22_shots");
            Directory.CreateDirectory(shotDir);

            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            MinimalHudController hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            WorkshopCameraRig camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            DragonAltarStation altarSt = UnityEngine.Object.FindObjectOfType<DragonAltarStation>(true);
            SwordRackStation rackSt = UnityEngine.Object.FindObjectOfType<SwordRackStation>(true);
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (hudCanvas == null || ctrl == null || hud == null || camRig == null || altarSt == null || rackSt == null || mainCam == null)
                throw new Exception("[V22Shots] Missing core scene components");

            var origMode = hudCanvas.renderMode;
            var origCam = hudCanvas.worldCamera;
            var origPlane = hudCanvas.planeDistance;

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            mainCam.targetTexture = rt;
            mainCam.aspect = (float)W / H;

            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;

            void Snap(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                mainCam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(82);
                UnityEngine.Object.DestroyImmediate(tex);
                string outPath = Path.Combine(shotDir, fileName);
                File.WriteAllBytes(outPath, jpg);
                Debug.Log($"[V22Shots] Saved {outPath} ({jpg.Length / 1024} KB)");
            }

            var engine = new ForgeEngine(new SystemRng(42));
            hud.Bind(ctrl);
            hud.ApplySafeArea();
            ctrl.InitializeForProbe(engine);
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);

            // Shot 1: Standing in front of Sword Rack showing all 3 upright 3D physical swords + west-wall Delivery Chute/Hatch
            rackSt.FinishDeliveryImmediate();
            ctrl.RefreshAll();
            camRig.transform.position = new Vector3(-1.45f, 1.56f, -1.45f);
            camRig.transform.rotation = Quaternion.Euler(4f, 270f, 0f);
            ctrl.SetContextualTargetsForTest(rackSt.slotInteractables[1], rackSt.slotInteractables[1]);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("01_sword_rack_3d_swords.jpg");

            // Shot 2: Standing in front of Dragon Altar with a real 3D physical sword placed cleanly on the altar table
            ctrl.OnPickUpSwordFromRack(0);
            ctrl.OnPlaceSwordOnAltar();
            ctrl.RefreshAll();
            camRig.transform.position = new Vector3(1.52f, 1.62f, -1.05f);
            camRig.transform.rotation = Quaternion.Euler(14f, 180f, 0f);
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("02_dragon_altar_3d_sword.jpg");

            // Shot 3: Mid-cutscene frame (t = 0.92s) of the 3-second bell-ring dragon sequence:
            // 3D Dragon Claw reaching OUT through the iron bars over the 3D sword on the altar + Dragon Eyes locked on!
            altarSt.BeginCutsceneOverride(1, true);
            altarSt.ApplyCutscenePose(0.92f, true, 1);
            camRig.transform.position = new Vector3(1.38f, 1.64f, -0.92f);
            camRig.transform.rotation = Quaternion.Euler(12f, 174f, 0f);
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("03_dragon_tribute_claw_cutscene.jpg");
            altarSt.EndCutsceneOverride();

            // Shot 4: De-plasticized matte anvil, stone walls, and wood in warm forge light
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            camRig.transform.position = new Vector3(-0.74f, 1.66f, 0.72f);
            camRig.transform.rotation = Quaternion.Euler(15f, 0f, 0f);
            ctrl.SetContextualTargetsForTest(null, null);
            ctrl.RefreshAll();
            Snap("04_matte_anvil_workshop.jpg");

            mainCam.targetTexture = null;
            hudCanvas.renderMode = origMode;
            hudCanvas.worldCamera = origCam;
            hudCanvas.planeDistance = origPlane;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        #region v23 Track A Verification & 20:9 Screenshots

        private static void RunV23TrackAChecks(
            ForgeGameController ctrl,
            ForgeEngine engine,
            WorkshopCameraRig camRig,
            AnvilSwordVisual anvilVis,
            SwordRackStation rackSt)
        {
            // ---------------- 19. v23 #1 MorningDeliveryDirector ----------------
            ctrl.EnsureTrackAComponents();
            Check(ctrl.MorningDeliveryDirector != null, "v23 #1 MorningDeliveryDirector attached at runtime");
            ctrl.MorningDeliveryDirector.SetFadeAlphaImmediate(1f);
            Check(ctrl.MorningDeliveryDirector.HasFadeOverlay && ctrl.MorningDeliveryDirector.FadeAlpha > 0.99f,
                "v23 #1 MorningDeliveryDirector runtime black fade overlay reaches alpha 1.0");
            ctrl.MorningDeliveryDirector.SetFadeAlphaImmediate(0f);
            Check(ctrl.MorningDeliveryDirector.FadeAlpha < 0.01f,
                "v23 #1 MorningDeliveryDirector black fade overlay clears cleanly to 0");

            camRig.ResetToSpawn(0f, 0f);
            ctrl.MorningDeliveryDirector.AimCameraAtChuteImmediate(camRig, rackSt);
            Vector3 chuteFocus = rackSt.GetDeliveryFocusWorldPoint();
            float chuteHorizErr = Mathf.Abs(camRig.ComputeHorizontalAngleTo(chuteFocus));
            Check(chuteHorizErr < 3f,
                $"v23 #1 AimCameraAtChuteImmediate frames west-wall delivery chute dead-center (err={chuteHorizErr:0.0} deg, yaw={camRig.Yaw:0.0})");

            // ---------------- 20. v23 #2 ForgeStrikeChoreographer & AnvilSwordVisual ----------------
            Check(ctrl.StrikeChoreographer != null, "v23 #2 ForgeStrikeChoreographer attached at runtime");
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.OnPickUpSwordFromRack(0);
            ctrl.OnPlaceSwordOnAnvil();
            anvilVis.HoldFormUntilImpact();
            anvilVis.PoseHitFrameForCapture(StrikeOutcome.GreatSuccess);
            Check(Mathf.Abs(anvilVis.CurrentHammerAngle - 68f) < 1f,
                $"v23 #2 Hit-frame hammer angle strikes anvil at +68 deg (actual={anvilVis.CurrentHammerAngle:0.0})");
            anvilVis.CancelPendingFormHold();
            anvilVis.PlayShatterBurst("worn_sword");
            Check(anvilVis.ActiveShardCount == 8 && anvilVis.ActiveShardCount <= 12,
                $"v23 #2 Destroy shatter burst spawns 8 lightweight shards (<=12) (actual={anvilVis.ActiveShardCount})");

            // ---------------- 21. v23 #3 SwordInspectResolver ----------------
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.RefreshAll();
            Check(SwordInspectResolver.TryResolveAimed(ctrl, rackSt.slotInteractables[0], out SwordInspectInfo rackInfo)
                  && !string.IsNullOrEmpty(rackInfo.Name) && rackInfo.Value > 0 && rackInfo.LocationLabel == "剑架",
                $"v23 #3 SwordInspectResolver resolves SwordRack slot (name={rackInfo.Name}, +{rackInfo.Level}, val={rackInfo.Value}G)");

            ctrl.OnPickUpSwordFromRack(0);
            Check(SwordInspectResolver.TryGetHeld(ctrl, out SwordInspectInfo heldInfo)
                  && heldInfo.SwordId == rackInfo.SwordId && heldInfo.LocationLabel == "手持",
                $"v23 #3 SwordInspectResolver resolves held sword (id={heldInfo.SwordId}, name={heldInfo.Name})");

            ctrl.OnPlaceSwordOnAnvil();
            var anvilWi = GameObject.Find("Anvil_InteractHit")?.GetComponent<WorkshopInteractable>();
            Check(SwordInspectResolver.TryResolveAimed(ctrl, anvilWi, out SwordInspectInfo anvilInfo)
                  && anvilInfo.SwordId == heldInfo.SwordId && anvilInfo.LocationLabel == "铁砧",
                $"v23 #3 SwordInspectResolver resolves sword on Anvil (id={anvilInfo.SwordId}, loc={anvilInfo.LocationLabel})");

            ctrl.OnPickUpSwordFromAnvil();
            ctrl.OnPlaceSwordOnAltar();
            WorkshopInteractable altarWi = null;
            foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>(true))
            {
                if (wi != null && wi.kind == InteractableKind.DragonAltar) { altarWi = wi; break; }
            }
            Check(SwordInspectResolver.TryResolveAimed(ctrl, altarWi, out SwordInspectInfo altarInfo)
                  && altarInfo.LocationLabel == "贡台" && altarInfo.AltarSwordCount >= 1 && altarInfo.AltarTotalValue > 0 && altarInfo.DailyQuota > 0,
                $"v23 #3 SwordInspectResolver resolves DragonAltar (count={altarInfo.AltarSwordCount}, total={altarInfo.AltarTotalValue}G, quota={altarInfo.DailyQuota}G)");

            // ---------------- 22. v23 #5 FloorSwordManager ----------------
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            // Spawn 3 more swords so we can drop 6 total onto the floor and verify spacing + bounds
            for (int i = 0; i < 3; i++) engine.SpawnNewSword(i + 2);
            ctrl.RefreshAll();

            var droppedIds = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                ctrl.OnPickUpSwordFromRack(0);
                var sw = engine.GetSelectedSword();
                if (sw != null) droppedIds.Add(sw.Id);
                ctrl.OnDropSwordToFloorClicked(new Vector3(-0.6f, 0f, -0.4f));
            }
            Check(ctrl.FloorSwords.Count == 6, $"v23 #5 Dropped 6 swords onto floor (count={ctrl.FloorSwords.Count})");
            Check(rackSt.VisibleSwordCount == 0, $"v23 #5 Floor swords excluded from SwordRackStation (rackVisible={rackSt.VisibleSwordCount})");

            bool allInBounds = true;
            bool allSpaced = true;
            var positions = new List<Vector3>();
            foreach (int sid in droppedIds)
            {
                if (!ctrl.FloorSwords.TryGetFloorPosition(sid, out Vector3 p)) { allInBounds = false; continue; }
                if (p.x < FloorSwordManager.RoomMinX - 0.01f || p.x > FloorSwordManager.RoomMaxX + 0.01f
                    || p.z < FloorSwordManager.RoomMinZ - 0.01f || p.z > FloorSwordManager.RoomMaxZ + 0.01f)
                {
                    allInBounds = false;
                }
                for (int j = 0; j < positions.Count; j++)
                {
                    float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(positions[j].x, positions[j].z));
                    if (d < FloorSwordManager.SwordMinSpacing - 0.02f) allSpaced = false;
                }
                positions.Add(p);
            }
            Check(allInBounds && allSpaced, $"v23 #5 All 6 floor swords strictly inside room bounds and >=0.35m apart (inBounds={allInBounds}, spaced={allSpaced})");

            // Inspect & pick up floor sword
            WorkshopInteractable floorWi = ctrl.FloorSwords.GetInteractable(droppedIds[0]);
            Check(floorWi != null && floorWi.kind == InteractableKind.FloorSword && floorWi.swordId == droppedIds[0],
                "v23 #5 Floor sword has WorkshopInteractable(FloorSword) with exact swordId");
            Check(SwordInspectResolver.TryResolveAimed(ctrl, floorWi, out SwordInspectInfo floorInfo)
                  && floorInfo.SwordId == droppedIds[0] && floorInfo.LocationLabel == "地上",
                $"v23 #3+#5 SwordInspectResolver resolves FloorSword (id={floorInfo.SwordId}, loc={floorInfo.LocationLabel})");

            ctrl.InteractWith(floorWi);
            Check(ctrl.SwordLocation == SwordCarryLocation.InPlayerHand && engine.GetSelectedSword()?.Id == droppedIds[0] && ctrl.FloorSwords.Count == 5,
                $"v23 #5 Clicking floor sword picks it up into hand (remainingOnFloor={ctrl.FloorSwords.Count})");

            // Save/Load round-trip
            ctrl.FloorSwords.SaveToPrefs();
            ctrl.FloorSwords.LoadFromPrefs(engine);
            Check(ctrl.FloorSwords.Count == 5, $"v23 #5 PlayerPrefs round-trip preserves 5 floor swords (actual={ctrl.FloorSwords.Count})");

            // Restart clears all floor swords
            ctrl.OnRestartRunClicked();
            Check(ctrl.FloorSwords.Count == 0, $"v23 #5 Restart clears all floor swords (count={ctrl.FloorSwords.Count})");

            // ---------------- 23. v23 #6 VendingInsertSequence ----------------
            Check(ctrl.VendingSequence != null, "v23 #6 VendingInsertSequence attached at runtime");
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            GameObject previewSword = ctrl.VendingSequence.CreatePreviewPoseForCapture("worn_sword");
            Check(previewSword != null && previewSword.GetComponentsInChildren<Renderer>(true).Length > 0,
                "v23 #6 VendingInsertSequence instantiates 3D sculpted sword at vending insert slot");
            ctrl.VendingSequence.ClearPreviewForCapture();
            ctrl.OnPickUpSwordFromRack(0);
            int creditsBefore = engine.State.VendingSwordCoins;
            ctrl.OnInsertSwordToVendingClicked();
            Check(engine.State.VendingSwordCoins > creditsBefore,
                $"v23 #6 OnInsertSwordToVendingClicked awards sword credits cleanly ({creditsBefore} -> {engine.State.VendingSwordCoins})");

            // ---------------- 24. v23 #7 GhostMerchantPresence ----------------
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            Check(ctrl.GhostPresence != null && ctrl.GhostPresence.IsBound, "v23 #7 GhostMerchantPresence bound to scene GhostMerchant");
            Check(!ctrl.GhostPresence.IsVisible
                  && (ctrl.GhostPresence.GhostRoot == null || !ctrl.GhostPresence.GhostRoot.activeSelf)
                  && (ctrl.GhostPresence.EerieLightObject == null || !ctrl.GhostPresence.EerieLightObject.activeSelf)
                  && (ctrl.GhostPresence.SignCanvasObject == null || !ctrl.GhostPresence.SignCanvasObject.activeSelf),
                "v23 #7 Day 1 hides GhostMerchant, Ghost_EerieLight, and GhostSign_Canvas completely");

            // Advance to Day 3 (Day % 3 == 0 -> GhostMerchant.Active == true)
            ctrl.OnRingBellClicked(); // Day 1 -> Day 2
            Check(engine.State.Day == 2 && !engine.State.GhostMerchant.Active && !ctrl.GhostPresence.IsVisible,
                $"v23 #7 Day 2 keeps GhostMerchant hidden (day={engine.State.Day}, active={engine.State.GhostMerchant.Active})");
            ctrl.OnRingBellClicked(); // Day 2 -> Day 3
            Check(engine.State.Day == 3 && engine.State.GhostMerchant.Active && ctrl.GhostPresence.IsVisible
                  && ctrl.GhostPresence.GhostRoot != null && ctrl.GhostPresence.GhostRoot.activeSelf
                  && ctrl.GhostPresence.EerieLightObject != null && ctrl.GhostPresence.EerieLightObject.activeSelf
                  && (ctrl.GhostPresence.SignCanvasObject == null || !ctrl.GhostPresence.SignCanvasObject.activeSelf),
                $"v23 #7 Day 3 shows GhostMerchant & EerieLight with GhostSign_Canvas hidden per U-08 (day={engine.State.Day}, active={engine.State.GhostMerchant.Active})");

            // Advance to Day 4 (non-visit day -> hidden again)
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            Check(!ctrl.GhostPresence.IsVisible, "v23 #7 Restart hides GhostMerchant again");
        }

        [MenuItem("ForgeTax/Capture v23 Track A 20:9 Verification Shots")]
        public static void CaptureV23TrackAShots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            const int W = 1600;
            const int H = 720;
            string shotDir = ResolveProbeOutDir("v23_shots");
            Directory.CreateDirectory(shotDir);

            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            MinimalHudController hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            WorkshopCameraRig camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            AnvilSwordVisual anvilVis = UnityEngine.Object.FindObjectOfType<AnvilSwordVisual>(true);
            SwordRackStation rackSt = UnityEngine.Object.FindObjectOfType<SwordRackStation>(true);
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (hudCanvas == null || ctrl == null || hud == null || camRig == null || anvilVis == null || rackSt == null || mainCam == null)
                throw new Exception("[V23Shots] Missing core scene components");

            var origMode = hudCanvas.renderMode;
            var origCam = hudCanvas.worldCamera;
            var origPlane = hudCanvas.planeDistance;

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            mainCam.targetTexture = rt;
            mainCam.aspect = (float)W / H;

            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;

            void Snap(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                mainCam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(78);
                UnityEngine.Object.DestroyImmediate(tex);
                string outPath = Path.Combine(shotDir, fileName);
                File.WriteAllBytes(outPath, jpg);
                Debug.Log($"[V23Shots] Saved {outPath} ({jpg.Length / 1024} KB)");
            }

            var engine = new ForgeEngine(new SystemRng(42));
            hud.Bind(ctrl);
            hud.ApplySafeArea();
            ctrl.InitializeForProbe(engine);
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);

            // Shot 1: West-wall next-day morning sword delivery (chute open + 3 swords mid-drop onto rack)
            camRig.ResetToSpawn(243f, 0f);
            ctrl.MorningDeliveryDirector.AimCameraAtChuteImmediate(camRig, rackSt);
            rackSt.StepDeliveryForTest(0.55f, angryThrow: false, newlyDeliveredSwordIds: null);
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("01_morning_delivery_west_wall.jpg");
            rackSt.FinishDeliveryImmediate();

            // Shot 2: Hit frame on anvil showing hammer impact (+34 deg) + sparks + GreatSuccess glow synced to hit
            ctrl.OnPickUpSwordFromRack(0);
            ctrl.OnPlaceSwordOnAnvil();
            Sword anvilSw = engine.GetSelectedSword();
            if (anvilSw != null) { anvilSw.Level = 12; anvilSw.PeakLevel = 12; }
            ctrl.RefreshAll();
            anvilVis.PoseHitFrameForCapture(StrikeOutcome.GreatSuccess);
            GameObject tempVfxGo = null;
            if (ForgeVfxManager.Instance == null)
            {
                tempVfxGo = new GameObject("[TempV23ShotVfx]");
                tempVfxGo.AddComponent<ForgeVfxManager>();
            }
            if (ForgeVfxManager.Instance != null)
            {
                ForgeVfxManager.Instance.PlayHammerStrike(ForgeVfxManager.Instance.DefaultHitPosition, StrikeOutcome.GreatSuccess, 12);
                foreach (var ps in ForgeVfxManager.Instance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Simulate(0.07f, true, false);
                }
            }
            camRig.transform.position = new Vector3(-0.74f, 1.58f, 0.92f);
            camRig.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("02_forge_hit_sparks_hammer.jpg");
            if (tempVfxGo != null) UnityEngine.Object.DestroyImmediate(tempVfxGo);

            // Shot 3: Multiple 3D sculpted swords standing cleanly on the workshop floor
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            int[] levels = { 0, 5, 11, 18 };
            Vector3[] dropSpots =
            {
                new Vector3(-1.35f, 0f, -0.45f),
                new Vector3(-0.85f, 0f, -0.70f),
                new Vector3(-0.35f, 0f, -0.45f),
                new Vector3(-1.10f, 0f, -1.10f)
            };
            engine.SpawnNewSword(18);
            ctrl.RefreshAll();
            for (int i = 0; i < dropSpots.Length; i++)
            {
                ctrl.OnPickUpSwordFromRack(0);
                Sword sw = engine.GetSelectedSword();
                if (sw != null) { sw.Level = levels[i]; sw.PeakLevel = levels[i]; }
                ctrl.OnDropSwordToFloorClicked(dropSpots[i]);
            }
            camRig.transform.position = new Vector3(0.45f, 1.58f, 0.55f);
            camRig.LookAtWorldPointImmediate(new Vector3(-0.95f, 0.55f, -0.68f));
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("03_floor_swords_standing.jpg");
            ctrl.FloorSwords.ClearAll(clearPrefs: true);

            // Shot 4: Vending machine 3D sword insertion mid-animation frame (half-inserted)
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            ctrl.VendingSequence.CreatePreviewPoseForCapture("knights_sword");
            camRig.transform.position = new Vector3(-1.35f, 1.42f, -1.35f);
            camRig.LookAtWorldPointImmediate(new Vector3(-1.35f, 1.02f, -3.10f));
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("04_vending_insert_animation.jpg");
            ctrl.VendingSequence.ClearPreviewForCapture();

            // Shot 5: Day 1 east wall with NO ghost merchant, NO eerie light, NO ghost sign
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            ctrl.GhostPresence.ApplyImmediate(false);
            camRig.transform.position = new Vector3(0.35f, 1.66f, -0.65f);
            camRig.LookAtWorldPointImmediate(new Vector3(3.45f, 1.40f, -1.05f));
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("05_day1_no_ghost.jpg");

            // Shot 6: Day 3 east wall with ghost merchant arrived and clearly visible
            ctrl.OnRingBellClicked(); // Day 1 -> Day 2
            ctrl.OnRingBellClicked(); // Day 2 -> Day 3 (GhostMerchant.Active == true)
            ctrl.GhostPresence.ApplyImmediate(engine.State.GhostMerchant.Active);
            camRig.transform.position = new Vector3(0.35f, 1.66f, -0.65f);
            camRig.LookAtWorldPointImmediate(new Vector3(3.45f, 1.40f, -1.05f));
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("06_day3_ghost_arrival.jpg");

            mainCam.targetTexture = null;
            hudCanvas.renderMode = origMode;
            hudCanvas.worldCamera = origCam;
            hudCanvas.planeDistance = origPlane;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        #endregion


        #region v24 Track A Checks & Screenshot Capture

        private static void RunV24TrackAChecks(
            ForgeGameController ctrl,
            ForgeEngine engine,
            WorkshopCameraRig camRig,
            AnvilSwordVisual anvilVis)
        {
            Log.AppendLine("\n--- v24 Track A Checks ---");
            ctrl.EnsureTrackAComponents();

            // 1. Camera rig: max pitch >= 68 deg, title orbit mode, 5-tier impact kick
            Check(camRig.MaxPitch >= 68f, $"v24 Camera MaxPitch >= 68 deg (actual={camRig.MaxPitch})");
            camRig.ResetToSpawn(180f, 62f);
            Check(camRig.Pitch >= 60f, $"v24 Camera supports steep downward pitch 62 deg (actual={camRig.Pitch:F1})");

            Vector3 preOrbitPos = camRig.transform.position;
            float preOrbitYaw = camRig.Yaw;
            camRig.SetTitleOrbitMode(true);
            Check(camRig.IsTitleOrbitMode, "v24 Camera enters SetTitleOrbitMode(true)");
            camRig.SetTitleOrbitMode(false);
            Check(!camRig.IsTitleOrbitMode && Vector3.Distance(camRig.transform.position, preOrbitPos) < 0.01f && Mathf.Abs(Mathf.DeltaAngle(camRig.Yaw, preOrbitYaw)) < 0.5f,
                "v24 Camera exits SetTitleOrbitMode(false) and restores player pose cleanly");

            camRig.TriggerWindupLift();
            camRig.TriggerForgeImpactKick(StrikeOutcome.GreatSuccess);
            camRig.TriggerForgeImpactKick(StrikeOutcome.Destroy);
            Check(true, "v24 Camera TriggerWindupLift & TriggerForgeImpactKick executed cleanly");

            // 2. Floor sword enlarged collider, visibility base ring, focus light, zero material leaks, & 3-path pickup
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.FloorSwords.ClearAll(clearPrefs: true);

            ctrl.OnPickUpSwordFromRack(0);
            Sword droppedSw = engine.GetSelectedSword();
            int droppedId = droppedSw != null ? droppedSw.Id : -1;
            Vector3 dropSpot = new Vector3(-0.85f, 0f, -0.55f);
            ctrl.OnDropSwordToFloorClicked(dropSpot);
            Check(ctrl.FloorSwords.Count == 1 && ctrl.FloorSwords.IsSwordOnFloor(droppedId), "v24 Floor sword dropped successfully");

            WorkshopInteractable floorWi = ctrl.FloorSwords.GetInteractable(droppedId);
            Check(floorWi != null, "v24 Floor sword has WorkshopInteractable");
            BoxCollider floorCol = floorWi != null ? floorWi.GetComponent<BoxCollider>() : null;
            Check(floorCol != null && floorCol.size.x >= 0.57f && floorCol.size.y >= 1.27f && floorCol.size.z >= 0.57f,
                $"v24 Floor sword collider >= 0.58x1.28x0.58m (actual={floorCol?.size})");

            Transform ringTf = floorWi != null ? floorWi.transform.Find("FloorSword_AnchorRing") : null;
            Renderer ringR = ringTf != null ? ringTf.GetComponent<Renderer>() : null;
            Check(ringR != null && ringR.sharedMaterial == FloorSwordManager.SharedRingMaterial && FloorSwordManager.SharedRingMaterial != null,
                "v24 Floor sword has warm amber AnchorRing using single static SharedRingMaterial");
            Check(ctrl.FloorSwords.FocusLight != null && ctrl.FloorSwords.FocusLight.enabled,
                "v24 FloorSwordManager pooled FocusLight enabled when floor sword present");

            // Hover highlight & magnetic ray/radius lookup
            ctrl.SetContextualTargetsForTest(floorWi, floorWi);
            Check(ctrl.EnsureHoverAndBeacon().IsHighlightActive && ctrl.EnsureHoverAndBeacon().HighlightedTarget == floorWi,
                "v24 WorkshopHoverAndBeacon highlights hovered FloorSword");

            ctrl.FloorSwords.TryGetFloorPosition(droppedId, out Vector3 actualFloorPos);
            bool foundNear = ctrl.FloorSwords.TryFindNearestSword(actualFloorPos + new Vector3(0.45f, 0f, 0f), 0.60f, out WorkshopInteractable nearWi);
            Check(foundNear && nearWi == floorWi, "v24 TryFindNearestSword finds floor sword within 0.60m (prevents mis-drop)");

            Ray aimRay = new Ray(actualFloorPos + new Vector3(0f, 1.66f, 0.9f), (actualFloorPos + new Vector3(0.12f, 0.55f, 0f) - (actualFloorPos + new Vector3(0f, 1.66f, 0.9f))).normalized);
            WorkshopInteractable raySnap = ctrl.FloorSwords.FindClosestToRay(aimRay, 0.28f, 4.8f);
            Check(raySnap == floorWi, "v24 FindClosestToRay snaps to floor sword reliably");

            ctrl.InteractWith(floorWi);
            Check(ctrl.SwordLocation == SwordCarryLocation.InPlayerHand && ctrl.FloorSwords.Count == 0,
                "v24 InteractWith(FloorSword) picks up floor sword into player hand");
            Check(ctrl.FloorSwords.FocusLight != null && !ctrl.FloorSwords.FocusLight.enabled,
                "v24 FocusLight disables cleanly when 0 floor swords remain");

            // Zero material leak check across 10 drop/pickup cycles
            int matsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
            for (int cycle = 0; cycle < 10; cycle++)
            {
                ctrl.OnDropSwordToFloorClicked(new Vector3(-0.9f, 0f, -0.4f));
                WorkshopInteractable wiCycle = ctrl.FloorSwords.GetInteractable(droppedId);
                if (wiCycle != null) ctrl.InteractWith(wiCycle);
            }
            int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            Check(matsAfter <= matsBefore, $"v24 Floor sword 10x drop/pickup has ZERO material leaks (before={matsBefore}, after={matsAfter})");

            // 3. FirstPersonHammerRig & strict single-hammer mutual exclusion
            ctrl.OnPlaceSwordOnAnvil();
            camRig.transform.position = new Vector3(-0.74f, 1.66f, 1.10f);
            ctrl.UpdateFirstPersonHammerEquipState(immediate: true);
            Check(ctrl.FirstPersonHammer != null && ctrl.FirstPersonHammer.IsEquipped,
                "v24 FirstPersonHammerRig equips when near anvil with sword on anvil");
            Check(!anvilVis.IsStaticHammerVisible,
                "v24 Single-hammer mutual exclusion: static anvil hammer hidden while FirstPersonHammerRig is equipped");

            int strikesBefore = ctrl.TotalStrikesExecuted;
            ctrl.ExecuteSingleForgeStrike();
            Check(ctrl.TotalStrikesExecuted == strikesBefore + 1,
                "v24 Forge strike executes cleanly via choreographer with FirstPersonHammerRig");

            // Walk away from anvil via movement input (no manual ExitStationFocus) -> auto-exits station focus -> hammer lowers
            bool wasFocusedBeforeWalk = camRig.IsStationFocused;
            camRig.SetMoveInput(new Vector2(0.8f, -0.8f));
            var camUpdateMi = typeof(WorkshopCameraRig).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            if (camUpdateMi != null) camUpdateMi.Invoke(camRig, null);
            camRig.SetMoveInput(Vector2.zero);
            Check(!camRig.IsStationFocused,
                $"v24 Walking away from anvil via movement input auto-exits station focus (wasFocused={wasFocusedBeforeWalk}, nowFocused={camRig.IsStationFocused})");
            camRig.transform.position = new Vector3(2.10f, 1.66f, -1.55f);
            ctrl.SetContextualTargetsForTest(null, null);
            ctrl.UpdateFirstPersonHammerEquipState(immediate: true);
            Check(!ctrl.FirstPersonHammer.IsEquipped && anvilVis.IsStaticHammerVisible,
                "v24 Walking away from anvil lowers FirstPersonHammerRig and restores static anvil hammer");

            // 4. SwordCodexStore persistence across Restart (independent of single-run save)
            Check(ctrl.CodexStore != null && ctrl.CodexStore.TotalCount == 78 && ctrl.CodexStore.GetAllForms().Length == 78,
                "v24 SwordCodexStore covers all 78 SwordForms");
            ctrl.CodexStore.RecordFormDirect("key_to_the_underworld", 28, 75000, 7, saveImmediately: true);
            ctrl.OnRestartRunClicked();
            ctrl.CodexStore.ReloadFromStorage();
            SwordCodexRecord persistedRec = ctrl.CodexStore.GetRecord("key_to_the_underworld");
            Check(persistedRec != null && persistedRec.Unlocked && persistedRec.BestLevel >= 28 && persistedRec.BestValue >= 75000,
                $"v24 SwordCodexStore persists across OnRestartRunClicked (unlocked={persistedRec?.Unlocked}, lv={persistedRec?.BestLevel}, val={persistedRec?.BestValue})");

            // 5. SwordCodexPreviewRig 512x512 RenderTexture, form switching, drag rotate & clean release
            Check(ctrl.CodexPreview != null, "v24 SwordCodexPreviewRig component exists");
            ctrl.CodexPreview.ShowForm("worn_sword", true);
            Texture rtTex = ctrl.CodexPreview.PreviewTexture;
            Check(rtTex != null && rtTex.width == 512 && rtTex.height == 512 && ctrl.CodexPreview.IsActive,
                $"v24 SwordCodexPreviewRig creates active 512x512 RenderTexture (w={rtTex?.width}, h={rtTex?.height})");
            ctrl.CodexPreview.ShowForm("key_to_the_underworld", true);
            ctrl.CodexPreview.RotateByDrag(new Vector2(36f, 8f));
            Check(ctrl.CodexPreview.CurrentFormId == "key_to_the_underworld", "v24 SwordCodexPreviewRig switches forms cleanly");
            ctrl.CodexPreview.ShowForm("leviathans_fang", false);
            Check(ctrl.CodexPreview.CurrentFormId == "leviathans_fang", "v24 SwordCodexPreviewRig supports locked silhouette mode");
            ctrl.CodexPreview.Hide();
            Check(!ctrl.CodexPreview.IsActive, "v24 SwordCodexPreviewRig disables preview camera on Hide()");
            ctrl.CodexPreview.ReleaseResources();
            Check(true, "v24 SwordCodexPreviewRig ReleaseResources completed cleanly");
        }

        [MenuItem("ForgeTax/Verify/Capture v24 Track A Shots")]
        public static void CaptureV24TrackAShots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            const int W = 1600;
            const int H = 720;
            string shotDir = ResolveProbeOutDir("v24_shots");
            Directory.CreateDirectory(shotDir);

            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            MinimalHudController hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            WorkshopCameraRig camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            AnvilSwordVisual anvilVis = UnityEngine.Object.FindObjectOfType<AnvilSwordVisual>(true);
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (hudCanvas == null || ctrl == null || hud == null || camRig == null || anvilVis == null || mainCam == null)
                throw new Exception("[V24Shots] Missing core scene components");

            var origMode = hudCanvas.renderMode;
            var origCam = hudCanvas.worldCamera;
            var origPlane = hudCanvas.planeDistance;

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            mainCam.targetTexture = rt;
            mainCam.aspect = (float)W / H;

            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.45f;

            void SnapMain(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                mainCam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(82);
                UnityEngine.Object.DestroyImmediate(tex);
                string outPath = Path.Combine(shotDir, fileName);
                File.WriteAllBytes(outPath, jpg);
                Debug.Log($"[V24Shots] Saved {outPath} ({jpg.Length / 1024} KB)");
            }

            var engine = new ForgeEngine(new SystemRng(42));
            hud.Bind(ctrl);
            hud.ApplySafeArea();
            ctrl.InitializeForProbe(engine);
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);

            // Shot 1: First-person blacksmith hammer held in lower-right foreground at the anvil (static anvil hammer hidden!)
            ctrl.OnPickUpSwordFromRack(0);
            Sword anvilSw = engine.GetSelectedSword();
            if (anvilSw != null) { anvilSw.Level = 10; anvilSw.PeakLevel = 10; }
            ctrl.OnPlaceSwordOnAnvil();
            camRig.transform.position = new Vector3(-0.74f, 1.56f, 1.15f);
            camRig.SetYawPitchImmediate(0f, 22f);
            ctrl.UpdateFirstPersonHammerEquipState(immediate: true);
            ctrl.FirstPersonHammer.SetPoseForScreenshot(true, 0f);
            anvilVis.SetStaticHammerVisible(false);
            ctrl.SetContextualTargetsForTest(null, null);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            SnapMain("01_fp_hammer_idle_anvil.jpg");

            // Shot 2: Mid-swing impact frame (hammerhead pressing center of glowing blade + impact sparks!)
            GameObject tempVfxGo = null;
            if (ForgeVfxManager.Instance == null)
            {
                tempVfxGo = new GameObject("TempForgeVfxForV24Shot");
                tempVfxGo.AddComponent<ForgeVfxManager>();
            }
            if (ForgeVfxManager.Instance != null)
            {
                ForgeVfxManager.Instance.PlayHammerStrike(ForgeVfxManager.Instance.DefaultHitPosition, StrikeOutcome.GreatSuccess, 12);
                foreach (var ps in ForgeVfxManager.Instance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Simulate(0.065f, true, true);
                }
            }
            ctrl.FirstPersonHammer.SetPoseForScreenshot(true, 1f);
            anvilVis.SetStaticHammerVisible(false);
            camRig.transform.position = new Vector3(-0.74f, 1.56f, 1.15f);
            camRig.SetYawPitchImmediate(0f, 24.5f);
            SnapMain("02_fp_hammer_hit_frame.jpg");
            if (tempVfxGo != null) UnityEngine.Object.DestroyImmediate(tempVfxGo);
            ctrl.FirstPersonHammer.SetPoseForScreenshot(false, 0f);
            anvilVis.SetStaticHammerVisible(true);

            // Shot 3: Floor swords (including +0 worn sword) with warm amber anchor ring, 15-22 deg tilt,
            // warm iron emissive floor & focus light, aimed at from steep >45 deg pitch + hover highlight!
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            ctrl.FloorSwords.ClearAll(clearPrefs: true);

            Vector3[] spots =
            {
                new Vector3(-0.80f, 0f, -0.55f),
                new Vector3(-0.22f, 0f, -0.78f),
                new Vector3(-1.35f, 0f, -0.88f)
            };
            int[] lvs = { 0, 6, 15 };
            int firstFloorId = -1;
            for (int i = 0; i < spots.Length; i++)
            {
                ctrl.OnPickUpSwordFromRack(0);
                Sword s = engine.GetSelectedSword();
                if (s != null)
                {
                    s.Level = lvs[i];
                    s.PeakLevel = lvs[i];
                    if (firstFloorId < 0) firstFloorId = s.Id;
                }
                ctrl.OnDropSwordToFloorClicked(spots[i]);
            }

            // Stand close (~0.95m) and look down at steep pitch (~52 deg > 45 deg old cap!) directly at the +0 floor sword
            camRig.transform.position = new Vector3(-0.72f, 1.66f, 0.35f);
            camRig.LookAtWorldPointImmediate(new Vector3(-0.80f, 0.42f, -0.55f));
            WorkshopInteractable aimedFloor = ctrl.FloorSwords.GetInteractable(firstFloorId);
            ctrl.SetContextualTargetsForTest(aimedFloor, aimedFloor);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            SnapMain("03_floor_sword_visible_aim.jpg");
            ctrl.FloorSwords.ClearAll(clearPrefs: true);

            // Shot 4: SwordCodexPreviewRig 512x512 RenderTexture direct capture (ornate 3D sword cleanly lit & framed)
            ctrl.CodexPreview.ShowForm("key_to_the_underworld", true);
            RenderTexture previewRt = ctrl.CodexPreview.PreviewRenderTexture;
            if (previewRt != null)
            {
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = previewRt;
                Texture2D tex = new Texture2D(previewRt.width, previewRt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, previewRt.width, previewRt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(88);
                UnityEngine.Object.DestroyImmediate(tex);
                string outPath = Path.Combine(shotDir, "04_codex_3d_preview_rt.jpg");
                File.WriteAllBytes(outPath, jpg);
                Debug.Log($"[V24Shots] Saved {outPath} ({jpg.Length / 1024} KB)");
            }
            ctrl.CodexPreview.ReleaseResources();

            mainCam.targetTexture = null;
            hudCanvas.renderMode = origMode;
            hudCanvas.worldCamera = origCam;
            hudCanvas.planeDistance = origPlane;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        #endregion


        #region v24 Unified Track A + Track B Contract Checks & Screenshots

        private static void RunV24UnifiedContractChecks(
            ForgeGameController ctrl,
            ForgeEngine engine,
            WorkshopCameraRig camRig,
            MinimalHudController hud,
            AnvilSwordVisual anvilVis)
        {
            Log.AppendLine("\n--- v24 Unified Track A + Track B Contract Checks ---");
            ctrl.EnsureTrackAComponents();
            ctrl.RefreshAll(); // wires Track B contracts

            // 1. Track B menu/codex contract directly wired (no reflection)
            Check(ctrl.IsTrackBMenuContractWired, "v24U Track B main-menu/codex contract events wired on MinimalHudController");
            Check(!ctrl.IsMainMenuOrCodexOpen, "v24U main menu / codex closed during gameplay probe");

            bool opened = ctrl.OpenMainMenuOverlay();
            MainMenuOverlay menu = hud.GetComponent<MainMenuOverlay>();
            Check(opened && menu != null && menu.IsOpen, "v24U OpenMainMenuOverlay shows Track B MainMenuOverlay");
            Check(hud.IsMainMenuOrCodexOpen && ctrl.IsMainMenuOrCodexOpen && ctrl.HasBlockingModalOpen(),
                "v24U main menu open => HUD + controller report modal open (world input locked)");
            Check(camRig.IsTitleOrbitMode, "v24U SetTitleOrbitMode(true) active while main menu shown");

            SwordCodexOverlay codex = hud.GetComponent<SwordCodexOverlay>();
            Check(codex != null, "v24U SwordCodexOverlay instance created (codex callbacks bound)");
            if (codex != null)
            {
                ctrl.CodexStore.RecordFormDirect("worn_sword", 2, 320, 1, saveImmediately: true);
                hud.RefreshCodexProgress(ctrl.CodexStore.UnlockedCount, ctrl.CodexStore.TotalCount);
                codex.Show(ctrl.CodexStore.UnlockedCount, ctrl.CodexStore.TotalCount);
                Texture previewTex = ctrl.CodexPreview.PreviewTexture;
                Check(codex.IsOpen && hud.IsMainMenuOrCodexOpen, "v24U SwordCodexOverlay opens and counts as blocking overlay");
                Check(previewTex != null && previewTex.width == 512 && previewTex.height == 512 && ctrl.CodexPreview.IsActive,
                    "v24U Codex shows live 512x512 SwordCodexPreviewRig RenderTexture");
            }

            ctrl.ContinueGameFromMainMenu();
            Check(!hud.IsMainMenuOrCodexOpen && !ctrl.IsMainMenuOrCodexOpen && (menu == null || !menu.IsOpen) && (codex == null || !codex.IsOpen),
                "v24U ContinueGameFromMainMenu closes main menu + codex");
            Check(!camRig.IsTitleOrbitMode, "v24U SetTitleOrbitMode(false) restored after continue");
            Check(!ctrl.CodexPreview.IsActive, "v24U codex preview camera disabled after closing menu");

            // 2. Return to main menu keeps codex progress
            int unlockedBefore = ctrl.CodexStore.UnlockedCount;
            ctrl.ReturnToMainMenu();
            Check(hud.IsMainMenuOrCodexOpen && camRig.IsTitleOrbitMode, "v24U ReturnToMainMenu reopens title screen + orbit");
            ctrl.ContinueGameFromMainMenu();
            Check(ctrl.CodexStore.UnlockedCount >= unlockedBefore && !camRig.IsTitleOrbitMode, "v24U return/continue keeps codex progress and orbit off");

            // 3. FloorSword contextual pickup end-to-end (Track B bottom button -> controller)
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.FloorSwords.ClearAll(clearPrefs: true);
            ctrl.OnPickUpSwordFromRack(0);
            Sword fs = engine.GetSelectedSword();
            int fsId = fs != null ? fs.Id : -1;
            ctrl.OnDropSwordToFloorClicked(new Vector3(-0.8f, 0f, -0.55f));
            WorkshopInteractable fwi = ctrl.FloorSwords.GetInteractable(fsId);
            Check(fwi != null && fwi.kind == InteractableKind.FloorSword, "v24U floor sword placed for contextual pickup");
            ctrl.SetContextualTargetsForTest(fwi, fwi);
            Check(hud.primaryActionButton != null && hud.primaryActionButton.gameObject.activeInHierarchy
                  && hud.primaryActionLabel != null && hud.primaryActionLabel.text.Contains(ForgeUiText.PickUpFloorSword),
                $"v24U Track B bottom contextual button shows 捡起剑 (label='{hud.primaryActionLabel?.text}')");
            if (hud.primaryActionButton != null) hud.primaryActionButton.onClick.Invoke();
            Check(ctrl.FloorSwords.Count == 0 && ctrl.SwordLocation == SwordCarryLocation.InPlayerHand,
                "v24U pressing contextual 捡起剑 picks the floor sword into hand end-to-end");
            ctrl.FloorSwords.ClearAll(clearPrefs: true);
        }

        [MenuItem("ForgeTax/Verify/Capture v24 Unified Shots")]
        public static void CaptureV24UnifiedShots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            const int W = 1600;
            const int H = 720;
            string shotDir = ResolveProbeOutDir("v24_unified_shots");
            Directory.CreateDirectory(shotDir);

            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            MinimalHudController hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            WorkshopCameraRig camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            AnvilSwordVisual anvilVis = UnityEngine.Object.FindObjectOfType<AnvilSwordVisual>(true);
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (hudCanvas == null || ctrl == null || hud == null || camRig == null || anvilVis == null || mainCam == null)
                throw new Exception("[V24Unified] Missing core scene components");

            var origMode = hudCanvas.renderMode;
            var origCam = hudCanvas.worldCamera;
            var origPlane = hudCanvas.planeDistance;

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            mainCam.targetTexture = rt;
            mainCam.aspect = (float)W / H;
            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.45f;

            void Snap(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                mainCam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(84);
                UnityEngine.Object.DestroyImmediate(tex);
                string outPath = Path.Combine(shotDir, fileName);
                File.WriteAllBytes(outPath, jpg);
                Debug.Log($"[V24Unified] Saved {outPath} ({jpg.Length / 1024} KB)");
            }

            var engine = new ForgeEngine(new SystemRng(42));
            hud.Bind(ctrl);
            hud.ApplySafeArea();
            ctrl.InitializeForProbe(engine);
            ctrl.RefreshAll();

            // Shot 1: Main menu over 3D workshop orbit
            ctrl.OpenMainMenuOverlay();
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            Snap("01_main_menu_3d_orbit.jpg");

            // Shot 2: 78-sword codex with live 512x512 3D preview
            foreach (var f in SwordForms.All)
            {
                if (f != null) ctrl.CodexStore.RecordFormDirect(f.Id, Mathf.Max(1, f.GradeMin + 2), 1200 + f.GradeMin * 350, 3, false);
            }
            ctrl.CodexStore.FlushSave();
            hud.RefreshCodexProgress(ctrl.CodexStore.UnlockedCount, ctrl.CodexStore.TotalCount);
            SwordCodexOverlay codex = SwordCodexOverlay.EnsureOn(hud);
            hud.GetComponent<MainMenuOverlay>()?.Hide();
            codex.Show(ctrl.CodexStore.UnlockedCount, ctrl.CodexStore.TotalCount);
            Snap("02_codex_78_3d_preview.jpg");
            codex.Hide();
            ctrl.ContinueGameFromMainMenu();

            // Shot 3: Redesigned relic panel (equipped 8-slot drawer)
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            camRig.ResetToSpawn(0f, 6f);
            RelicPanelOverlay relic = RelicPanelOverlay.EnsureOn(hud);
            relic.Bind(ctrl);
            relic.OpenEquippedDrawer();
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("03_relic_panel_8slots.jpg");
            relic.Close();

            // Shot 4: FP hammer impact with 6-digit gold top bar + clean menu button + forge button
            ctrl.OnPickUpSwordFromRack(0);
            Sword anvilSw = engine.GetSelectedSword();
            if (anvilSw != null) { anvilSw.Level = 10; anvilSw.PeakLevel = 10; }
            ctrl.OnPlaceSwordOnAnvil();
            engine.State.Gold = 122413;
            ctrl.RefreshAll();
            camRig.transform.position = new Vector3(-0.74f, 1.56f, 1.15f);
            camRig.SetYawPitchImmediate(0f, 24.5f);
            ctrl.UpdateFirstPersonHammerEquipState(immediate: true);
            ctrl.FirstPersonHammer.SetPoseForScreenshot(true, 1f);
            anvilVis.SetStaticHammerVisible(false);
            WorkshopInteractable anvilWi = null;
            foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>(true))
            {
                if (wi != null && wi.kind == InteractableKind.Anvil) { anvilWi = wi; break; }
            }
            ctrl.SetContextualTargetsForTest(anvilWi, anvilWi);
            hud.SetContextualTarget(anvilWi, anvilWi, engine);
            hud.Refresh(engine, camRig.CurrentStation);
            GameObject tempVfxGo = null;
            if (ForgeVfxManager.Instance == null)
            {
                tempVfxGo = new GameObject("TempForgeVfxForV24UnifiedShot");
                tempVfxGo.AddComponent<ForgeVfxManager>();
            }
            if (ForgeVfxManager.Instance != null)
            {
                ForgeVfxManager.Instance.PlayHammerStrike(ForgeVfxManager.Instance.DefaultHitPosition, StrikeOutcome.GreatSuccess, 12);
                foreach (var ps in ForgeVfxManager.Instance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Simulate(0.065f, true, true);
                }
            }
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("04_fp_hammer_strike_hud.jpg");
            if (tempVfxGo != null) UnityEngine.Object.DestroyImmediate(tempVfxGo);
            ctrl.FirstPersonHammer.SetPoseForScreenshot(false, 0f);
            anvilVis.SetStaticHammerVisible(true);

            // Shot 5: Floor swords aimed from steep pitch with hover highlight + contextual 捡起剑 button
            ctrl.OnRestartRunClicked();
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            ctrl.FloorSwords.ClearAll(clearPrefs: true);
            Vector3[] spots = { new Vector3(-0.80f, 0f, -0.55f), new Vector3(-0.22f, 0f, -0.78f), new Vector3(-1.35f, 0f, -0.88f) };
            int[] lvs = { 0, 6, 15 };
            int firstFloorId = -1;
            for (int i = 0; i < spots.Length; i++)
            {
                ctrl.OnPickUpSwordFromRack(0);
                Sword s = engine.GetSelectedSword();
                if (s != null)
                {
                    s.Level = lvs[i];
                    s.PeakLevel = lvs[i];
                    if (firstFloorId < 0) firstFloorId = s.Id;
                }
                ctrl.OnDropSwordToFloorClicked(spots[i]);
            }
            camRig.transform.position = new Vector3(-0.72f, 1.66f, 0.35f);
            camRig.LookAtWorldPointImmediate(new Vector3(-0.80f, 0.42f, -0.55f));
            WorkshopInteractable aimedFloor = ctrl.FloorSwords.GetInteractable(firstFloorId);
            ctrl.SetContextualTargetsForTest(aimedFloor, aimedFloor);
            hud.Refresh(engine, camRig.CurrentStation);
            hud.SetContextualTarget(aimedFloor, aimedFloor, engine);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Debug.Log($"[V24Unified] shot5 pitch={camRig.Pitch:F1} primary='{hud.primaryActionLabel?.text}' active={hud.primaryActionButton?.gameObject.activeInHierarchy}");
            Snap("05_floor_sword_pickup_hud.jpg");
            ctrl.FloorSwords.ClearAll(clearPrefs: true);

            mainCam.targetTexture = null;
            hudCanvas.renderMode = origMode;
            hudCanvas.worldCamera = origCam;
            hudCanvas.planeDistance = origPlane;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        #endregion

        #region v25 Relic 1:1 Verification & Unified Screenshots

        private static void RunV25RelicChecks(
            ForgeGameController ctrl,
            ForgeEngine engine,
            WorkshopCameraRig camRig,
            MinimalHudController hud)
        {
            // 1. 81/81 RelicModelLibrary unique .obj coverage + 10/10 GhostItem coverage
            var seenKeys = new HashSet<string>();
            int missingRelicAssets = 0;
            int duplicateRelicKeys = 0;
            for (int i = 0; i < ForgeData.Relics.Length; i++)
            {
                string id = ForgeData.Relics[i].Id;
                string key = RelicModelLibrary.GetRelicMeshKey(id);
                if (!seenKeys.Add(key)) duplicateRelicKeys++;
                if (RelicModelLibrary.LoadRelicPrefab(key) == null) missingRelicAssets++;
            }
            Check(ForgeData.Relics.Length == 81, $"v25 ForgeData has 81 relics (got {ForgeData.Relics.Length})");
            Check(duplicateRelicKeys == 0 && seenKeys.Count == 81,
                $"v25 All 81 relics map to 81 unique .obj keys (unique={seenKeys.Count}, dup={duplicateRelicKeys})");
            Check(missingRelicAssets == 0, $"v25 All 81 relic .obj prefabs load via Resources.Load (missing={missingRelicAssets})");

            GameObject ghostProbeHost = new GameObject("V25GhostProbeHost");
            int ghostInstOk = 0;
            for (int i = 0; i < ForgeData.GhostItems.Length; i++)
            {
                GameObject gi = RelicModelLibrary.InstantiateGhostItem(ForgeData.GhostItems[i].Id, ghostProbeHost.transform, 0.32f);
                if (gi != null && gi.GetComponentInChildren<Renderer>(true) != null) ghostInstOk++;
            }
            UnityEngine.Object.DestroyImmediate(ghostProbeHost);
            Check(ForgeData.GhostItems.Length == 10 && ghostInstOk == 10,
                $"v25 All 10 GhostItems instantiate valid 3D models ({ghostInstOk}/{ForgeData.GhostItems.Length})");

            // 2. West shelf starter claim -> slot 0 stays visible with 3D MeshRenderer & seated flush on stone pad
            ctrl.OnRestartRunClicked();
            engine = ctrl.Engine;
            string starterId = engine.State.StarterRelicChoices[0];
            ctrl.OnSelectStarterRelic(starterId);
            var shelf = ctrl.starterRelicTable;
            GameObject slot0Root = shelf != null ? shelf.GetEquippedSlotRoot(0) : null;
            Renderer slot0Ren = slot0Root != null ? slot0Root.GetComponentInChildren<MeshRenderer>(false) : null;
            Check(slot0Root != null && slot0Root.activeInHierarchy && slot0Ren != null,
                $"v25 West shelf slot 0 remains visible with 3D model after starter claim (id={starterId})");

            // Buy 2 more relics -> slots 0, 1, 2 all seated within <0.01m of pad top
            engine.State.VendingSwordCoins = 20;
            if (engine.State.ShopRelics.Count < 3)
            {
                engine.State.ShopRelics.Clear();
                engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "dragon_signet", Bought = false });
                engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "phoenix_ash", Bought = false });
                engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "oracle_die", Bought = false });
            }
            for (int b = 0; b < engine.State.ShopRelics.Count; b++) engine.State.ShopRelics[b].Bought = false;
            ctrl.RefreshAll();
            var vending = ctrl.vendingMachineStation;
            int stockedBaysWith3D = 0;
            for (int b = 0; b < 3; b++)
            {
                GameObject bayRoot = vending != null ? vending.GetBayModelRoot(b) : null;
                if (bayRoot != null && bayRoot.activeInHierarchy && bayRoot.GetComponentInChildren<MeshRenderer>(true) != null)
                    stockedBaysWith3D++;
            }
            Check(stockedBaysWith3D == 3, $"v25 Vending 3 physical bays render 3D relic models ({stockedBaysWith3D}/3)");
            {
                var (_, _, u15Lines) = U15VendingMachineProbe.RunChecks(vending, engine);
                foreach (var ul in u15Lines) Check(ul.StartsWith("[PASS]"), ul.Length > 7 ? ul.Substring(7) : ul);
            }

            ctrl.OnBuyRelicClicked(0);
            GameObject boughtBay0 = vending != null ? vending.GetBayModelRoot(0) : null;
            Check(boughtBay0 == null || !boughtBay0.activeInHierarchy, "v25 Buying vending bay 0 hides its 3D bay model");
            ctrl.OnBuyRelicClicked(1);

            int seatedOk = 0;
            for (int s = 0; s < 3; s++)
            {
                GameObject sr = shelf != null ? shelf.GetEquippedSlotRoot(s) : null;
                Transform anchor = sr != null ? sr.transform.Find("ModelAnchor") : null;
                if (anchor != null && RelicModelLibrary.TryComputeWorldBounds(anchor.gameObject, out Bounds bb))
                {
                    float padY = shelf.GetSlotWorldPosition(s).y;
                    if (Mathf.Abs(bb.min.y - (padY + 0.002f)) < 0.01f) seatedOk++;
                }
            }
            Check(seatedOk == 3, $"v25 West shelf slots 0..2 seated flush on stone pads <0.01m ({seatedOk}/3)");

            // 3. TryQuickInsertSpareSword protects anvil/altar/floor swords and preserves SelectedSwordId
            Sword extraIdle = new Sword
            {
                Id = engine.State.NextSwordId++,
                Level = 0,
                PeakLevel = 0,
                BaseValue = 100
            };
            engine.State.Swords.Add(extraIdle);
            ctrl.OnPickUpSwordFromRack(0);
            ctrl.OnPlaceSwordOnAnvil(); // currently selected sword is on anvil
            int anvilSwordId = engine.State.SelectedSwordId;
            bool hasSpare = ctrl.HasSpareSwordForVending(out int spareCount, out int lowestLv, out bool needsConf);
            Check(hasSpare && spareCount >= 1 && lowestLv == 0 && !needsConf,
                $"v25 HasSpareSwordForVending finds idle sword excluding anvil sword (count={spareCount}, lv={lowestLv})");
            bool quickOk = ctrl.TryQuickInsertSpareSword(false, out string quickFail);
            Check(quickOk && engine.State.SelectedSwordId == anvilSwordId && engine.State.Swords.Exists(sw => sw.Id == anvilSwordId),
                $"v25 TryQuickInsertSpareSword inserts idle sword without changing SelectedSwordId or touching anvil sword (fail={quickFail})");

            // 4. Full 8-slot replacement + 0 Material leak check across 10 replace/refresh cycles + 9th slot credit stand
            var fillIds = new[] { "bent_nail", "worn_whetstone", "iron_comb", "black_knot", "golden_nail", "sealing_stone", "double_knot", "thrice_forged_crown" };
            engine.State.Relics.Clear();
            foreach (var fid in fillIds) engine.State.Relics.Add(fid);
            ctrl.RefreshAll();
            Check(ctrl.IsRelicSlotsFull(), "v25 IsRelicSlotsFull returns true at 8/8");

            // Ensure a fresh unowned shop relic in slot 0
            engine.State.VendingSwordCoins = 50;
            engine.State.ShopRelics[0].RelicId = "dragon_heart";
            engine.State.ShopRelics[0].Bought = false;
            ctrl.RefreshAll();

            // Full-slot replacement check + true zero runtime Material leak check across 10 replace cycles
            RelicPreviewRig.BindPreviewProvider();
            ctrl.OnBuyRelicWithReplaceClicked(0, fillIds[0]);
            Check(engine.State.Relics.Count == 8 && ctrl.GetEquippedRelicIdAtSlot(0) == "dragon_heart",
                $"v25 OnBuyRelicWithReplaceClicked replaces slot 0 cleanly (count={engine.State.Relics.Count}, slot0={ctrl.GetEquippedRelicIdAtSlot(0)})");
            // Warm up 2nd prefab asset once so imported .mtl sub-assets are loaded, then verify 0 new Materials over 10 replace cycles
            RelicModelLibrary.LoadRelicPrefab(RelicModelLibrary.GetRelicMeshKey("phoenix_ash"));
            int matsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
            for (int cycle = 0; cycle < 10; cycle++)
            {
                string nextId = (cycle % 2 == 0) ? "phoenix_ash" : "dragon_heart";
                engine.State.ShopRelics[0].RelicId = nextId;
                engine.State.ShopRelics[0].Bought = false;
                ctrl.OnBuyRelicWithReplaceClicked(0, ctrl.GetEquippedRelicIdAtSlot(0));
            }
            int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            Check(matsAfter == matsBefore, $"v25 Zero per-instance Material leaks over 10 replace cycles (before={matsBefore}, after={matsAfter})");

            // 9th slot credit stand check
            engine.State.ExtraRelicSlots = 1;
            engine.State.Relics.Add("phoenix_ash");
            ctrl.RefreshAll();
            GameObject slot8Root = shelf != null ? shelf.GetEquippedSlotRoot(8) : null;
            Check(slot8Root != null && slot8Root.activeInHierarchy && slot8Root.GetComponentInChildren<Renderer>(false) != null,
                "v25 Credit stand 9th slot (index 8) displays 3D relic model when ExtraRelicSlots > 0");

            // 5. 7-slot vending 2D overlay + distinct 3D preview textures via RelicPreviewRig
            engine.State.ExtraRelicSlots = 0;
            if (engine.State.Relics.Count > 8) engine.State.Relics.RemoveAt(8);
            engine.State.ShopRelics.Clear();
            var sevenIds = new[] { "dragon_signet", "perfect_mana_core", "cracked_crown", "phoenix_ash", "oracle_die", "little_wind_bell", "wandering_ghosts_ledger" };
            for (int i = 0; i < 7; i++)
            {
                engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = sevenIds[i], Bought = false });
            }
            ctrl.RefreshAll();
            RelicPanelOverlay overlay = RelicPanelOverlay.EnsureOn(hud);
            overlay.Bind(ctrl);
            overlay.ShowVendingShowcase();
            var previewTextures = new HashSet<Texture>();
            int activeCards = 0;
            foreach (var ri in overlay.GetComponentsInChildren<UnityEngine.UI.RawImage>(false))
            {
                if (ri.gameObject.activeInHierarchy && ri.texture != null)
                {
                    activeCards++;
                    previewTextures.Add(ri.texture);
                }
            }
            Check(activeCards >= 7 && previewTextures.Count >= 7,
                $"v25 7-slot vending overlay renders 7 active cards with 7 distinct 3D previews (cards={activeCards}, distinctTex={previewTextures.Count})");
            overlay.Close();

            // 6. Ghost Merchant 5 offers (wandering_ghosts_ledger): 5 3D floating goods + hide on purchase + 5 UI cards
            engine.State.GhostMerchant.Active = true;
            engine.State.GhostMerchant.DisplaySlots = 5;
            engine.State.GhostMerchant.Offers = new List<string> { "cool_stardust", "regret_clock", "dragon_scale", "ticket_great", "credit_stand" };
            engine.State.GhostMerchant.Stock = new Dictionary<string, int>
            {
                ["cool_stardust"] = 2, ["regret_clock"] = 1, ["dragon_scale"] = 2, ["ticket_great"] = 1, ["credit_stand"] = 1
            };
            ctrl.GhostPresence.ApplyImmediate(true);
            ctrl.RefreshAll();
            Check(ctrl.GhostPresence.ActiveFloatingOfferCount == 5,
                $"v25 GhostMerchant renders 5 real 3D floating goods (active={ctrl.GhostPresence.ActiveFloatingOfferCount})");
            engine.State.GhostMerchant.Stock["ticket_great"] = 0;
            ctrl.RefreshAll();
            Check(ctrl.GhostPresence.ActiveFloatingOfferCount == 4,
                $"v25 Sold-out ghost offer hides its 3D floating good immediately (active={ctrl.GhostPresence.ActiveFloatingOfferCount})");
            GhostMerchantDaggerProbe.RunChecks(ctrl, Check);

            // ---- v25 review 34c3627 fixes ----
            {
                string projRoot = Directory.GetParent(Application.dataPath).FullName;
                string rev = "unknown";
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo("git", "rev-parse --short HEAD") { WorkingDirectory = projRoot, RedirectStandardOutput = true, UseShellExecute = false };
                    var pr = System.Diagnostics.Process.Start(psi);
                    rev = pr.StandardOutput.ReadToEnd().Trim();
                    pr.WaitForExit();
                    var ps2 = new System.Diagnostics.ProcessStartInfo("git", "status --porcelain -uno -- Assets") { WorkingDirectory = projRoot, RedirectStandardOutput = true, UseShellExecute = false };
                    var p2 = System.Diagnostics.Process.Start(ps2);
                    string st = p2.StandardOutput.ReadToEnd().Trim().Replace("\n", " | ");
                    p2.WaitForExit();
                    Info($"v25i git HEAD={rev}; uncommitted Assets changes: {(st.Length == 0 ? "none" : st)}");
                }
                catch (Exception ex) { Info("v25i git rev failed: " + ex.Message); }

                // 1. iron_comb: 9 teeth, no brass
                string combObj = Path.Combine(Application.dataPath, "_Project/Resources/Models/Relics/iron_comb.obj");
                string combMtl = Path.Combine(Application.dataPath, "_Project/Resources/Models/Relics/iron_comb.mtl");
                var ys = new List<float>();
                var verts = new List<Vector3>();
                foreach (string line in File.ReadAllLines(combObj))
                {
                    if (!line.StartsWith("v ")) continue;
                    string[] p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    verts.Add(new Vector3(float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture)));
                }
                float maxY = float.MinValue;
                foreach (var v in verts) maxY = Mathf.Max(maxY, v.y);
                // v25 review c297f2a: the icon has 8 teeth and only the 3rd from the left is broken.
                // Teeth are the vertex clusters (by x) below the spine; rods only have rings at root and tip,
                // so cluster over every vertex below y=0.125 instead of a thin slice.
                var xs = new List<float>();
                foreach (var v in verts) if (v.y < 0.125f) xs.Add(v.x);
                xs.Sort();
                var toothCx = new List<float>();
                float gStart = 0f, gPrev = 0f;
                for (int i = 0; i < xs.Count; i++)
                {
                    if (i == 0) { gStart = xs[i]; }
                    else if (xs[i] - gPrev > 0.012f) { toothCx.Add((gStart + gPrev) * 0.5f); gStart = xs[i]; }
                    gPrev = xs[i];
                }
                if (xs.Count > 0) toothCx.Add((gStart + gPrev) * 0.5f);
                int teeth = toothCx.Count;
                var tipY = new List<float>();
                var rootY = new List<float>();
                foreach (float cx in toothCx)
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    foreach (var v in verts) if (Mathf.Abs(v.x - cx) < 0.012f && v.y < 0.18f) { lo = Mathf.Min(lo, v.y); hi = Mathf.Max(hi, v.y); } // root is inside the spine
                    tipY.Add(lo); rootY.Add(hi);
                }
                var brokenIdx = new List<int>();
                var lenDesc = "";
                for (int i = 0; i < teeth; i++)
                {
                    float len = rootY[i] - tipY[i];
                    lenDesc += len.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " ";
                }
                // a broken tooth is clearly shorter than the median tooth
                var lens = new List<float>();
                for (int i = 0; i < teeth; i++) lens.Add(rootY[i] - tipY[i]);
                var sortedLens = new List<float>(lens); sortedLens.Sort();
                float medLen = sortedLens.Count > 0 ? sortedLens[sortedLens.Count / 2] : 0f;
                for (int i = 0; i < teeth; i++) if (lens[i] < medLen * 0.75f) brokenIdx.Add(i + 1);
                bool onlyThirdBroken = brokenIdx.Count == 1 && brokenIdx[0] == 3;
                // the other 7 are close in length
                float minFull = float.MaxValue, maxFull = 0f;
                for (int i = 0; i < teeth; i++) if (i != 2) { minFull = Mathf.Min(minFull, lens[i]); maxFull = Mathf.Max(maxFull, lens[i]); }
                bool othersClose = teeth > 1 && maxFull - minFull < medLen * 0.12f;
                // spine slopes down toward the right: top of spine at left vs right
                float topL = float.MinValue, topR = float.MinValue, minX = float.MaxValue, maxXv = float.MinValue;
                foreach (var v in verts) { minX = Mathf.Min(minX, v.x); maxXv = Mathf.Max(maxXv, v.x); }
                foreach (var v in verts) { if (v.x < minX + 0.002f) topL = Mathf.Max(topL, v.y); if (v.x > maxXv - 0.002f) topR = Mathf.Max(topR, v.y); }
                bool slopesRight = topL - topR > 0.01f;
                // round rods: a tooth cross-section has many distinct outline points (>= 12 vertices per ring)
                int ringVerts = 0;
                if (teeth > 0) foreach (var v in verts) if (Mathf.Abs(v.x - toothCx[0]) < 0.012f && v.y < 0.18f && Mathf.Abs(v.y - rootY[0]) < 0.0005f) ringVerts++;
                bool roundRods = ringVerts >= 12;
                string objTxt = File.ReadAllText(combObj) + File.ReadAllText(combMtl);
                bool noBrass = objTxt.IndexOf("brass", StringComparison.OrdinalIgnoreCase) < 0;
                Check(teeth == 8 && noBrass, $"v25j iron_comb has 8 teeth and no brass strip/material (teeth={teeth}, noBrass={noBrass})");
                Check(onlyThirdBroken && othersClose, $"v25j iron_comb: only the 3rd tooth is broken and the other 7 are close in length (broken={string.Join(",", brokenIdx)}, lengths={lenDesc.Trim()}, othersClose={othersClose})");
                Check(slopesRight && roundRods, $"v25j iron_comb: spine slopes down to the right and teeth are round rods (topL={topL:0.000}, topR={topR:0.000}, ringVerts={ringVerts})");
                GameObject combHost = new GameObject("V25iCombHost");
                GameObject comb = RelicModelLibrary.InstantiateRelic("iron_comb", combHost.transform, 0.8f);
                RelicModelLibrary.ApplyIronCombShelfTint(comb, "iron_comb");
                int brassRend = 0, rendCount = 0; string matNames = "";
                if (comb != null) foreach (Renderer rr in comb.GetComponentsInChildren<Renderer>(true))
                {
                    rendCount++;
                    string mn = rr.sharedMaterial != null ? rr.sharedMaterial.name : "";
                    matNames += mn + ",";
                    if ((rr.gameObject.name + mn).ToLowerInvariant().Contains("brass")) brassRend++;
                    foreach (Material mm in rr.sharedMaterials) if (mm != null && mm.name.ToLowerInvariant().Contains("brass")) brassRend++;
                }
                Check(comb != null && rendCount >= 1 && brassRend == 0, $"v25i instantiated iron_comb has no brass renderer/material (renderers={rendCount}, brass={brassRend}, mats={matNames})");
                UnityEngine.Object.DestroyImmediate(combHost);

                // 2. merchant_sword ghost good uses the dagger mesh
                string mk = RelicModelLibrary.GetGhostItemMeshKey("merchant_sword");
                GameObject dgHost = new GameObject("V25iDaggerHost");
                GameObject dg = RelicModelLibrary.InstantiateGhostItem("merchant_sword", dgHost.transform, 0.32f);
                var partNames = new List<string>();
                int dgVerts = 0;
                if (dg != null) foreach (MeshFilter mf in dg.GetComponentsInChildren<MeshFilter>(true)) { partNames.Add(mf.gameObject.name); if (mf.sharedMesh != null) dgVerts += mf.sharedMesh.vertexCount; }
                // Inspect actual submeshes because Unity merges the OBJ objects into one renderer.
                bool hasGuard = false, hasBlade = false, hasGrip = false;
                bool darkBlade = true;
                int bladeCount = 0;
                if (dg != null)
                {
                    foreach (MeshFilter mf in dg.GetComponentsInChildren<MeshFilter>(true))
                    {
                        Renderer dr = mf.GetComponent<Renderer>();
                        if (mf.sharedMesh == null || dr == null) continue;
                        Material[] mats = dr.sharedMaterials;
                        for (int si = 0; si < mf.sharedMesh.subMeshCount && si < mats.Length; si++)
                        {
                            Material dm = mats[si];
                            if (dm == null || mf.sharedMesh.GetIndexCount(si) == 0) continue;
                            if (dm.name == "Mat_RelicLib_MerchantKnife_guard") hasGuard = true;
                            if (dm.name == "Mat_RelicLib_MerchantKnife_grip") hasGrip = true;
                            if (dm.name == "Mat_RelicLib_MerchantKnife_blade" || dm.name == "Mat_RelicLib_MerchantKnife_edge")
                            {
                                if (dm.name == "Mat_RelicLib_MerchantKnife_blade") hasBlade = true;
                                bladeCount++;
                                if (dm.shader == null || dm.shader.name != "ForgeTax/WorkshopLit" || !dm.HasProperty("_BaseColor"))
                                { darkBlade = false; continue; }
                                Color dc = dm.GetColor("_BaseColor");
                                float dl = 0.2126f*dc.r + 0.7152f*dc.g + 0.0722f*dc.b;
                                float upper = dm.name == "Mat_RelicLib_MerchantKnife_edge" ? 0.42f : 0.36f;
                                // ref_05: cyan-grey metal, rendered main blade ~0.24..0.28 and edge up to ~0.36.
                                if (dl < 0.12f || dl > upper || dc.g < dc.r * 1.15f || dc.b < dc.r * 1.05f
                                    || !dm.HasProperty("_Metallic") || dm.GetFloat("_Metallic") <= 0f) darkBlade = false;
                            }
                        }
                    }
                }
                darkBlade &= bladeCount > 0;
                bool daggerParts = hasGuard && hasBlade && hasGrip;
                bool swordUsed = dg != null && (dg.name.StartsWith("GhostSword_") || partNames.Exists(n => n.ToLowerInvariant().Contains("sword")));
                float tilt = dg != null ? Mathf.Abs(Mathf.DeltaAngle(0f, dg.transform.localEulerAngles.z)) : 0f;
                Check(mk == "Ghost/ghost_merchant_dagger" && daggerParts && darkBlade && dgVerts > 100 && !swordUsed && tilt > 15f && tilt < 75f,
                    $"v25i ghost merchant_sword uses dagger mesh, diagonal (key={mk}, guard={hasGuard}, darkBlade={darkBlade}, swordUsed={swordUsed}, tiltZ={tilt:0.#}, parts={string.Join(",", partNames)})");
                UnityEngine.Object.DestroyImmediate(dgHost);

                // 3. lottery sheet: symbols per row == printed number, numbers visible
                var lotTable = ctrl.starterRelicTable;
                if (lotTable != null) lotTable.Refresh(ctrl.Engine);
                Transform lotsC = lotTable != null ? lotTable.transform.Find("DrawLotsChart_Canvas") : null;
                int[] live = StarterRelicTableStation.ComputeLotCounts(ctrl.Engine);
                bool lotOk = lotsC != null; string lotDesc = "";
                for (int r = 0; r < 5 && lotsC != null; r++)
                {
                    Transform row = lotsC.Find("LotRow_" + r);
                    Transform cells = row != null ? row.Find("LotCells_v25") : null;
                    Transform num = row != null ? row.Find("LotNum_v25") : null;
                    int sym = cells != null ? cells.childCount : -1;
                    var nt = num != null ? num.GetComponent<UnityEngine.UI.Text>() : null;
                    int printed = -2;
                    if (nt != null) int.TryParse(nt.text.Trim(), out printed);
                    bool vis = nt != null && nt.enabled && nt.gameObject.activeInHierarchy && nt.color.a > 0.5f;
                    // symbols must stay left of the number
                    bool overlap = false;
                    if (cells != null && num != null)
                        foreach (RectTransform ch in cells) { float right = ch.anchoredPosition.x + ch.sizeDelta.x * 0.5f; if (right > 575f) overlap = true; }
                    // 破坏 keeps removed base tickets visible as red ×, so its printed number = live count + × marks
                    int removedShown = 0;
                    if (cells != null) foreach (Transform ch in cells) { var gt = ch.GetComponent<UnityEngine.UI.Text>(); if (ch.name == "LotRemoved" || (gt != null && gt.text == "×")) removedShown++; }
                    int expect = r == 0 ? live[r] + removedShown : live[r];
                    bool ok = sym == printed && printed == expect && vis && !overlap;
                    lotOk &= ok;
                    lotDesc += $"r{r}:sym={sym},num={printed},live={live[r]},x={removedShown},vis={vis},overlap={overlap}; ";
                }
                Check(lotOk, "v25i lottery rows: symbol count == printed number == live ticket count, number visible, no overlap (" + lotDesc + ")");

                // ---- v25 review c297f2a: long lottery rows (over 17 and over 34 symbols) ----
                {
                    var lt = ctrl.starterRelicTable;
                    Transform lc = lt != null ? lt.transform.Find("DrawLotsChart_Canvas") : null;
                    var stL = ctrl.Engine.State;
                    int saveDmg = stL.OssuaryTicketDamage, saveSuc = stL.OssuaryTicketSuccess, saveGreat = stL.OssuaryTicketGreat;
                    var dia = GameObject.Find("BeaconDiamond");
                    Renderer diaR = dia != null ? dia.GetComponent<Renderer>() : null;

                    // visible extent of a symbol in chart-canvas local units
                    Func<RectTransform, Rect> symRect = (rt) =>
                    {
                        Vector3 c = lc.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
                        Vector3 ex = lc.InverseTransformVector(rt.TransformVector(new Vector3(1f, 0f, 0f)));
                        Vector3 ey = lc.InverseTransformVector(rt.TransformVector(new Vector3(0f, 1f, 0f)));
                        float sx = new Vector2(ex.x, ex.y).magnitude, sy = new Vector2(ey.x, ey.y).magnitude;
                        float hw, hh;
                        var img = rt.GetComponent<UnityEngine.UI.Image>();
                        if (img != null) { hw = rt.rect.width * 0.5f * sx; hh = rt.rect.height * 0.5f * sy; }
                        else
                        {
                            var tx = rt.GetComponent<UnityEngine.UI.Text>();
                            float fs = tx != null ? tx.fontSize : rt.rect.height;
                            hw = fs * 0.5f * sx; hh = fs * 0.5f * sy; // glyph rect is fontSize+6; the drawn □/× is about fontSize
                        }
                        return new Rect(c.x - hw, c.y - hh, hw * 2f, hh * 2f);
                    };
                    Func<RectTransform, Rect> fullRect = (rt) =>
                    {
                        Vector3[] wc = new Vector3[4]; rt.GetWorldCorners(wc);
                        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                        foreach (var w in wc) { Vector3 p = lc.InverseTransformPoint(w); x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
                        return new Rect(x0, y0, x1 - x0, y1 - y0);
                    };
                    Func<Rect, Rect, bool> hits = (a, b) => a.xMin < b.xMax - 0.01f && b.xMin < a.xMax - 0.01f && a.yMin < b.yMax - 0.01f && b.yMin < a.yMax - 0.01f;

                    int[][] cases = { new[] { 21, 0, 0 }, new[] { 42, 0, 0 }, new[] { 42, 10, 19 } }; // 损伤 24 / 45; last: 成功 21, 大成功 21 too
                    foreach (int[] cs in cases)
                    {
                        stL.OssuaryTicketDamage = cs[0]; stL.OssuaryTicketSuccess = cs[1]; stL.OssuaryTicketGreat = cs[2];
                        lt.Refresh(ctrl.Engine);
                        Canvas.ForceUpdateCanvases();
                        int[] liveL = StarterRelicTableStation.ComputeLotCounts(ctrl.Engine);
                        Rect? diaRect = null;
                        if (diaR != null && dia.activeInHierarchy)
                        {
                            Bounds b = diaR.bounds; float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                            for (int k = 0; k < 8; k++)
                            {
                                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                                Vector3 p = lc.InverseTransformPoint(corner);
                                x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
                            }
                            diaRect = new Rect(x0, y0, x1 - x0, y1 - y0);
                        }
                        var rowRects = new List<Rect>[5];
                        var rowNums = new Rect[5];
                        var rowSyms = new int[5];
                        var rowPrinted = new int[5];
                        var rowLines = new int[5];
                        var rowBounds = new Rect[5];
                        for (int r = 0; r < 5; r++)
                        {
                            Transform row = lc != null ? lc.Find("LotRow_" + r) : null;
                            Transform cells = row != null ? row.Find("LotCells_v25") : null;
                            Transform num = row != null ? row.Find("LotNum_v25") : null;
                            rowBounds[r] = row != null ? fullRect((RectTransform)row) : new Rect();
                            rowRects[r] = new List<Rect>();
                            if (cells != null) foreach (RectTransform ch in cells) rowRects[r].Add(symRect(ch));
                            rowNums[r] = num != null ? fullRect((RectTransform)num) : new Rect();
                            if (num != null) { var nt = num.GetComponent<UnityEngine.UI.Text>(); rowNums[r] = fullRect(nt.rectTransform); int pv; int.TryParse(nt.text.Trim(), out pv); rowPrinted[r] = pv; }
                            rowSyms[r] = rowRects[r].Count;
                            var lineYs = new List<float>();
                            foreach (Rect q in rowRects[r]) { float cy = q.center.y; if (!lineYs.Exists(v => Mathf.Abs(v - cy) < 1.5f)) lineYs.Add(cy); }
                            rowLines[r] = lineYs.Count;
                        }
                        bool allOk = lc != null; string desc = "";
                        for (int r = 0; r < 5; r++)
                        {
                            int self = 0, numHit = 0, diaHit = 0, neigh = 0, outRow = 0;
                            for (int i = 0; i < rowRects[r].Count; i++)
                            {
                                Rect a = rowRects[r][i];
                                for (int j = i + 1; j < rowRects[r].Count; j++) if (hits(a, rowRects[r][j])) self++;
                                if (hits(a, rowNums[r])) numHit++;
                                if (diaRect.HasValue && hits(a, diaRect.Value)) diaHit++;
                                if (a.yMin < rowBounds[r].yMin - 0.5f || a.yMax > rowBounds[r].yMax + 0.5f) outRow++;
                                for (int o = 0; o < 5; o++) if (o != r) foreach (Rect bq in rowRects[o]) if (hits(a, bq)) neigh++;
                            }
                            // vertical gaps: between wrapped lines of this row, and to the neighbouring rows' symbols
                            var lineC = new List<float>();
                            foreach (Rect q in rowRects[r]) { float cy = q.center.y; if (!lineC.Exists(v => Mathf.Abs(v - cy) < 1.5f)) lineC.Add(cy); }
                            lineC.Sort();
                            float lineGap = float.PositiveInfinity; bool linesVOverlap = false;
                            for (int li = 0; li + 1 < lineC.Count; li++)
                            {
                                float upBot = float.MaxValue, loTop = float.MinValue;
                                foreach (Rect q in rowRects[r]) { if (Mathf.Abs(q.center.y - lineC[li + 1]) < 1.5f) upBot = Mathf.Min(upBot, q.yMin); if (Mathf.Abs(q.center.y - lineC[li]) < 1.5f) loTop = Mathf.Max(loTop, q.yMax); }
                                float g = upBot - loTop; lineGap = Mathf.Min(lineGap, g); if (g < 0.5f) linesVOverlap = true;
                            }
                            float rowTop = float.MinValue, rowBot = float.MaxValue;
                            foreach (Rect q in rowRects[r]) { rowTop = Mathf.Max(rowTop, q.yMax); rowBot = Mathf.Min(rowBot, q.yMin); }
                            float aboveGap = float.PositiveInfinity, belowGap = float.PositiveInfinity;
                            if (r > 0) foreach (Rect q in rowRects[r - 1]) aboveGap = Mathf.Min(aboveGap, q.yMin - rowTop);
                            if (r + 1 < 5) foreach (Rect q in rowRects[r + 1]) belowGap = Mathf.Min(belowGap, rowBot - q.yMax);
                            bool vOk = !linesVOverlap && aboveGap >= 0.5f && belowGap >= 0.5f;
                            string gapDesc = $"lineVGap={(float.IsInfinity(lineGap) ? "n/a" : lineGap.ToString("0.0"))},gapAbove={(float.IsInfinity(aboveGap) ? "n/a" : aboveGap.ToString("0.0"))},gapBelow={(float.IsInfinity(belowGap) ? "n/a" : belowGap.ToString("0.0"))}";
                            int removedShown = 0;
                            Transform rr = lc != null ? lc.Find("LotRow_" + r + "/LotCells_v25") : null;
                            if (rr != null) foreach (Transform ch in rr) { var gt = ch.GetComponent<UnityEngine.UI.Text>(); if (ch.name == "LotRemoved" || (gt != null && gt.text == "×")) removedShown++; }
                            int expect = r == 0 ? liveL[r] + removedShown : liveL[r];
                            bool linesOk = rowSyms[r] <= 17 ? rowLines[r] == 1 : rowLines[r] == 2;
                            bool ok = rowSyms[r] == rowPrinted[r] && rowPrinted[r] == expect && self == 0 && numHit == 0 && diaHit == 0 && neigh == 0 && outRow == 0 && linesOk && vOk;
                            allOk &= ok;
                            desc += $"r{r}:sym={rowSyms[r]},num={rowPrinted[r]},live={liveL[r]},lines={rowLines[r]},selfOverlap={self},numOverlap={numHit},diamondOverlap={diaHit},neighbourOverlap={neigh},outsideRow={outRow},{gapDesc},vGapOk={vOk}; ";
                        }
                        Check(allOk, $"v25j lottery long rows (OssuaryTicketDamage={cs[0]}): 损伤={liveL[1]} symbols, no symbol/symbol, symbol/number, symbol/diamond or neighbouring-row overlap, wrapped lines vertically separated, vertical gap to neighbouring rows, <=2 lines ({(diaRect.HasValue ? "diamond rect " + diaRect.Value : "no diamond")}) " + desc);
                    }
                    stL.OssuaryTicketDamage = saveDmg; stL.OssuaryTicketSuccess = saveSuc; stL.OssuaryTicketGreat = saveGreat;
                    lt.Refresh(ctrl.Engine);
                }
                {
                    var (_, _, glyphLines) = StarterRelicBoardGlyphProbe.RunChecks(ctrl.starterRelicTable, ctrl.Engine);
                    foreach (var gl in glyphLines) Check(gl.StartsWith("[PASS]"), gl.Length > 7 ? gl.Substring(7) : gl);
                }
            }
        }



        public static void CaptureV25TrackAShots()
        {
            string shotDir = ResolveProbeOutDir("v25_track_a_shots");
            Directory.CreateDirectory(shotDir);

            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>();
            var camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>();
            var mainCam = camRig.GetComponentInChildren<Camera>(true);
            var hudCanvas = hud.GetComponent<Canvas>();

            const int W = 1600, H = 720;
            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            RenderMode origMode = hudCanvas.renderMode;
            Camera origCam = hudCanvas.worldCamera;
            float origPlane = hudCanvas.planeDistance;
            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.35f;
            mainCam.targetTexture = rt;
            mainCam.aspect = (float)W / H;

            void Snap(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                // Render twice: in edit-mode batch capture the screen-space UI is drawn from the previous canvas
                // update, so a single render shows the hover pill one update late.
                mainCam.Render();
                mainCam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(82);
                UnityEngine.Object.DestroyImmediate(tex);
                string outPath = Path.Combine(shotDir, fileName);
                File.WriteAllBytes(outPath, jpg);
                Debug.Log($"[V25Shots] Saved {outPath} ({jpg.Length / 1024} KB)");
            }

            var engine = new ForgeEngine(new SystemRng(42));
            hud.Bind(ctrl);
            hud.ApplySafeArea();
            ctrl.InitializeForProbe(engine);
            RelicPreviewRig.BindPreviewProvider();
            hud.HideMainMenu();
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);

            // Shot 1: v25_01_west_shelf_starter_claimed.jpg (Day 1 right after claiming starter relic -> slot 0 seated on stone pad)
            ctrl.OnRestartRunClicked();
            engine = ctrl.Engine;
            string starterId = engine.State.StarterRelicChoices[0];
            ctrl.OnSelectStarterRelic(starterId);
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            camRig.transform.position = new Vector3(-1.45f, 1.72f, 1.35f);
            camRig.LookAtWorldPointImmediate(new Vector3(-3.72f, 1.66f, 1.35f));
            ctrl.RefreshAll();
            Snap("v25_01_west_shelf_starter_claimed.jpg");
            // v25 review 70c4646: enlarged crop of the shelf iron_comb from shot 01
            try
            {
                Transform combT = V25kFindComb("StarterRelicTable", true);
                if (combT != null)
                {
                    V25kView cv = V25kScreenOrientation(combT, mainCam);
                    var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(Path.Combine(shotDir, "v25_01_west_shelf_starter_claimed.jpg")));
                    int px0 = Mathf.Clamp(Mathf.FloorToInt(cv.screenRect.xMin * W) - 30, 0, W - 1);
                    int px1 = Mathf.Clamp(Mathf.CeilToInt(cv.screenRect.xMax * W) + 30, 0, W);
                    int py0 = Mathf.Clamp(Mathf.FloorToInt(cv.screenRect.yMin * H) - 30, 0, H - 1);
                    int py1 = Mathf.Clamp(Mathf.CeilToInt(cv.screenRect.yMax * H) + 30, 0, H);
                    int cw = px1 - px0, ch = py1 - py0, scale = 3;
                    Color[] cp = src.GetPixels(px0, py0, cw, ch);
                    var crop = new Texture2D(cw * scale, ch * scale, TextureFormat.RGB24, false);
                    var outPx = new Color[cw * scale * ch * scale];
                    for (int y = 0; y < ch * scale; y++) for (int x = 0; x < cw * scale; x++) outPx[y * cw * scale + x] = cp[(y / scale) * cw + (x / scale)];
                    crop.SetPixels(outPx); crop.Apply();
                    File.WriteAllBytes(Path.Combine(shotDir, "v25_01_comb_zoom.jpg"), crop.EncodeToJPG(92));
                    Debug.Log($"[V25Shots] Saved comb zoom {cw}x{ch} -> {cw * scale}x{ch * scale}; rendered view: {cv.desc}");
                    UnityEngine.Object.DestroyImmediate(src); UnityEngine.Object.DestroyImmediate(crop);
                }
            }
            catch (Exception e) { Debug.LogWarning("[V25Shots] comb zoom failed: " + e.Message); }

            // Shot 2: v25_02_west_shelf_8_relics.jpg (8 distinct relics of mixed rarities on 2x4 west shelf + crosshair hover inspect)
            engine.State.Relics.Clear();
            var showcase8 = new[]
            {
                "giants_spine", "sickle_and_hammer", "ossuary_kings_scabbard", "perfect_mana_core",
                "unyielding_cornerstone", "cracked_crown", "cracked_wristwatch", "dragon_heart"
            };
            foreach (var id in showcase8) engine.State.Relics.Add(id);
            ctrl.RefreshAll();
            camRig.transform.position = new Vector3(-1.45f, 1.72f, 1.35f);
            camRig.LookAtWorldPointImmediate(new Vector3(-3.72f, 1.66f, 1.35f));
            GameObject s3 = ctrl.starterRelicTable.GetEquippedSlotRoot(3);
            WorkshopInteractable s3Wi = s3 != null ? s3.GetComponent<WorkshopInteractable>() : null;
            ctrl.SetContextualTargetsForTest(s3Wi, s3Wi);
            hud.SetContextualTarget(s3Wi, s3Wi, engine);
            hud.Refresh(engine, camRig.CurrentStation);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_02_west_shelf_8_relics.jpg");

            // Shot 3: v25_03_vending_3d_showcase.jpg (Front of South-Wall Vending Machine with 3 distinct 3D relics + clean plaques)
            engine.State.VendingSwordCoins = 3;
            engine.State.Gold = 14186;
            engine.State.ShopRelics.Clear();
            engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "dragon_signet", Bought = false });
            engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "phoenix_ash", Bought = false });
            engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "oracle_die", Bought = false });
            ctrl.RefreshAll();
            camRig.transform.position = new Vector3(-1.68f, 1.42f, -1.15f);
            camRig.LookAtWorldPointImmediate(new Vector3(-1.68f, 1.24f, -3.55f));
            WorkshopInteractable bay1Wi = ctrl.vendingMachineStation.shopSlotInteractables[1];
            ctrl.SetContextualTargetsForTest(bay1Wi, bay1Wi);
            hud.SetContextualTarget(bay1Wi, bay1Wi, engine);
            hud.Refresh(engine, camRig.CurrentStation);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_03_vending_3d_showcase.jpg");

            // Shot 4: v25_04_vending_2d_overlay.jpg (2D Vending Showcase overlay with top badges + 3D card previews + bottom bar)
            RelicPanelOverlay overlay = RelicPanelOverlay.EnsureOn(hud);
            overlay.Bind(ctrl);
            overlay.ShowVendingShowcase();
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_04_vending_2d_overlay.jpg");

            // Shot 5: v25_05_relic_replace_modal.jpg (8 slots full -> ReplaceSelect modal with 3D card previews)
            hud.OpenRelicReplaceModal(0);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_05_relic_replace_modal.jpg");
            overlay.Close();

            // Shot 7: v25_07_vending_7_cards.jpg (Late-game 7-card vending overlay with 7 distinct 3D previews)
            engine.State.ShopRelics.Clear();
            var seven = new[] { "dragon_signet", "phoenix_ash", "oracle_die", "little_wind_bell", "wandering_ghosts_ledger", "royal_spike", "seal_of_twins" };
            for (int i = 0; i < 7; i++) engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = seven[i], Bought = false });
            ctrl.RefreshAll();
            overlay.ShowVendingShowcase();
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_07_vending_7_cards.jpg");
            overlay.Close();

            // Shot 6: v25_06_ghost_merchant_3d_and_ui.jpg (Day 3 East-Wall Ghost Merchant with real 3D floating goods + unified UI)
            engine.State.Day = 3;
            engine.State.Gold = 15000;
            engine.State.GhostMerchant.Active = true;
            engine.State.GhostMerchant.DisplaySlots = 3;
            engine.State.GhostMerchant.Offers = new List<string> { "cool_stardust", "ticket_success", "merchant_sword" };
            engine.State.GhostMerchant.Stock = new Dictionary<string, int>
            {
                ["cool_stardust"] = 2, ["ticket_success"] = 1, ["merchant_sword"] = 2
            };
            ctrl.GhostPresence.ForceVisibleForCapture = true;
            ctrl.GhostPresence.ApplyImmediate(true);
            ctrl.RefreshAll();
            camRig.transform.position = new Vector3(0.65f, 1.52f, -1.15f);
            camRig.LookAtWorldPointImmediate(new Vector3(3.42f, 1.48f, -1.15f));
            overlay.ShowGhostShop();
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_06_ghost_merchant_3d_and_ui.jpg");

            // Shot 8: v25_08_ghost_5_offers.jpg (5 Ghost Merchant offers with wandering_ghosts_ledger + 5 distinct 3D previews)
            engine.State.GhostMerchant.DisplaySlots = 5;
            engine.State.GhostMerchant.Offers = new List<string> { "cool_stardust", "regret_clock", "dragon_scale", "ticket_great", "credit_stand" };
            engine.State.GhostMerchant.Stock = new Dictionary<string, int>
            {
                ["cool_stardust"] = 2, ["regret_clock"] = 1, ["dragon_scale"] = 2, ["ticket_great"] = 1, ["credit_stand"] = 1
            };
            ctrl.RefreshAll();
            overlay.ShowGhostShop();
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_08_ghost_5_offers.jpg");
            overlay.Close();
            // v25 polish: world view of the ghost merchant + floating 3D goods, shop panel closed
            overlay.Close();
            ctrl.RefreshAll();
            camRig.transform.position = new Vector3(0.35f, 1.50f, -1.15f);
            camRig.LookAtWorldPointImmediate(new Vector3(3.42f, 1.35f, -1.15f));
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            // Show the ghost merchant's own hover prompt (not a stale vending relic tooltip) in the world-view shots
            WorkshopInteractable ghostWi = null;
            foreach (WorkshopInteractable wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                if (wi.kind == InteractableKind.GhostMerchant) { ghostWi = wi; break; }
            ctrl.SetContextualTargetsForTest(ghostWi, ghostWi);
            hud.SetContextualTarget(ghostWi, ghostWi, engine);
            hud.Refresh(engine, camRig.CurrentStation);
            Snap("v25_09_ghost_merchant_world_3d_goods.jpg");
            engine.State.GhostMerchant.DisplaySlots = 3;
            engine.State.GhostMerchant.Offers = new List<string> { "cool_stardust", "ticket_success", "merchant_sword" };
            engine.State.GhostMerchant.Stock = new Dictionary<string, int> { ["cool_stardust"] = 2, ["ticket_success"] = 1, ["merchant_sword"] = 2 };
            ctrl.RefreshAll();
            Snap("v25_10_ghost_merchant_world_3_goods.jpg");


            // Shot 11: v25_11_lottery_long_row_45.jpg — 损伤 row driven to 45 symbols (two wrapped lines, like ref_04)
            ctrl.OnRestartRunClicked();
            engine = ctrl.Engine;
            if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices.Contains("iron_comb") ? "iron_comb" : engine.State.StarterRelicChoices[0]);
            engine.State.Relics.Clear();
            engine.State.Relics.Add("iron_comb");
            engine.State.OssuaryTicketDamage = 42;
            ctrl.SetContextualTargetsForTest(null, null);
            hud.SetContextualTarget(null, null, engine);
            ctrl.RefreshAll();
            if (ctrl.starterRelicTable != null) ctrl.starterRelicTable.Refresh(engine);
            camRig.transform.position = new Vector3(-1.45f, 1.72f, 1.35f);
            camRig.LookAtWorldPointImmediate(new Vector3(-3.72f, 1.66f, 1.35f));
            if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
            if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
            Snap("v25_11_lottery_long_row_45.jpg");

            // v25 review 29923c6: zoom crops of the iron_comb in the card preview and in a vending 3D bay
            try
            {
                string cropDir = ResolveProbeOutDir("v25_track_a_shots");
                RelicPreviewRig.BindPreviewProvider();
                var rp = RelicPreviewRig.Instance;
                if (rp != null)
                {
                    Texture th = rp.GetRelicPreview("iron_comb");
                    if (th != null)
                    {
                        var prt = RenderTexture.GetTemporary(th.width, th.height, 0);
                        Graphics.Blit(th, prt);
                        var pa = RenderTexture.active; RenderTexture.active = prt;
                        var pt = new Texture2D(th.width, th.height, TextureFormat.RGB24, false);
                        pt.ReadPixels(new Rect(0, 0, th.width, th.height), 0, 0); pt.Apply();
                        RenderTexture.active = pa; RenderTexture.ReleaseTemporary(prt);
                        // crop around the comb and enlarge 4x
                        int cx0 = th.width / 4, cy0 = th.height / 6, cw = th.width / 2, ch = th.height * 2 / 3, sc = 4;
                        Color[] src = pt.GetPixels(cx0, cy0, cw, ch);
                        var big = new Texture2D(cw * sc, ch * sc, TextureFormat.RGB24, false);
                        var op = new Color[cw * sc * ch * sc];
                        for (int y = 0; y < ch * sc; y++) for (int x = 0; x < cw * sc; x++) op[y * cw * sc + x] = src[(y / sc) * cw + (x / sc)];
                        big.SetPixels(op); big.Apply();
                        File.WriteAllBytes(Path.Combine(cropDir, "v25_preview_comb_zoom.png"), big.EncodeToPNG());
                        Debug.Log($"[V25Shots] Saved preview comb zoom {cw}x{ch} -> {cw * sc}x{ch * sc}");
                        UnityEngine.Object.DestroyImmediate(pt); UnityEngine.Object.DestroyImmediate(big);
                    }
                }
                // vending bay with iron_comb
                engine.State.ShopRelics.Clear();
                for (int k = 0; k < 3; k++) engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "iron_comb", Bought = false });
                ctrl.RefreshAll();
                camRig.transform.position = new Vector3(-1.68f, 1.42f, -1.15f);
                camRig.LookAtWorldPointImmediate(new Vector3(-1.68f, 1.24f, -3.55f));
                Transform bay = null;
                foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
                    if (t.name == "RelicObj_iron_comb" && t.gameObject.activeInHierarchy && t.parent != null && t.parent.name == "BayRelicAnchor_1") bay = t;
                mainCam.Render(); mainCam.Render();
                var prevA = RenderTexture.active; RenderTexture.active = rt;
                var full = new Texture2D(W, H, TextureFormat.RGB24, false);
                full.ReadPixels(new Rect(0, 0, W, H), 0, 0); full.Apply();
                RenderTexture.active = prevA;
                File.WriteAllBytes(Path.Combine(cropDir, "v25_12_vending_bays_iron_comb.jpg"), full.EncodeToJPG(88));
                if (bay != null)
                {
                    V25kView bv = V25kScreenOrientation(bay, mainCam);
                    int px0 = Mathf.Clamp(Mathf.FloorToInt(bv.screenRect.xMin * W) - 40, 0, W - 1);
                    int px1 = Mathf.Clamp(Mathf.CeilToInt(bv.screenRect.xMax * W) + 40, 0, W);
                    int py0 = Mathf.Clamp(Mathf.FloorToInt(bv.screenRect.yMin * H) - 40, 0, H - 1);
                    int py1 = Mathf.Clamp(Mathf.CeilToInt(bv.screenRect.yMax * H) + 40, 0, H);
                    int bw = px1 - px0, bh = py1 - py0, bs = 4;
                    Color[] bp = full.GetPixels(px0, py0, bw, bh);
                    var bc = new Texture2D(bw * bs, bh * bs, TextureFormat.RGB24, false);
                    var bo = new Color[bw * bs * bh * bs];
                    for (int y = 0; y < bh * bs; y++) for (int x = 0; x < bw * bs; x++) bo[y * bw * bs + x] = bp[(y / bs) * bw + (x / bs)];
                    bc.SetPixels(bo); bc.Apply();
                    File.WriteAllBytes(Path.Combine(cropDir, "v25_vending_comb_zoom.jpg"), bc.EncodeToJPG(92));
                    Debug.Log($"[V25Shots] Saved vending comb zoom {bw}x{bh} -> {bw * bs}x{bh * bs}; rendered view: {bv.desc}");
                    UnityEngine.Object.DestroyImmediate(bc);
                }
                UnityEngine.Object.DestroyImmediate(full);
            }
            catch (Exception e) { Debug.LogWarning("[V25Shots] comb crops failed: " + e); }

            mainCam.targetTexture = null;
            hudCanvas.renderMode = origMode;
            hudCanvas.worldCamera = origCam;
            hudCanvas.planeDistance = origPlane;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        #endregion


        #region v26 UI Interaction (right-thumb column + immersive onboarding)

        private static void RunV26UiChecks(ForgeGameController ctrl, ForgeEngine engine, MinimalHudController hud)
        {
            try
            {
                string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                var psi = new System.Diagnostics.ProcessStartInfo("git", "rev-parse --short HEAD")
                {
                    WorkingDirectory = projRoot,
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    string rev = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit();
                    Info($"v26 git HEAD={rev}");
                }
            }
            catch (System.Exception ex) { Info("v26 git rev failed: " + ex.Message); }

            PlayerPrefs.DeleteKey("ForgeTax_OnboardingDone_v26");
            PlayerPrefs.Save();

            hud.Bind(ctrl);
            hud.ApplySafeArea();
            LayoutRightThumbAsserts(hud);

            MinimalHudController.MarkOnboardingDone();
            Check(string.IsNullOrEmpty(InvokeGuidance(hud, engine)), "v26 GetObjectiveGuidanceText empty when onboarding done");
            PlayerPrefs.DeleteKey("ForgeTax_OnboardingDone_v26");
            PlayerPrefs.Save();

            ctrl.OnRestartRunClicked();
            engine = ctrl.Engine;
            // v0.28.0 (2958595): Day-1 guidance banner disabled for Steam ForgeTax free-exploration parity.
            string g = InvokeGuidance(hud, engine);
            Check(string.IsNullOrEmpty(g), $"v28 Day1 guidance empty (free-exploration parity, got '{g}')");

            if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            ctrl.OnPickUpSwordFromRack();
            WorkshopInteractable altar = null;
            foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                if (wi.kind == InteractableKind.DragonAltar) { altar = wi; break; }
            if (altar != null)
            {
                ctrl.SetContextualTargetsForTest(altar, altar);
                hud.SetContextualTarget(altar, altar, engine);
                hud.Refresh(engine, default);
                bool primaryPlace = hud.primaryActionButton != null && hud.primaryActionButton.gameObject.activeSelf
                    && hud.primaryActionLabel != null && hud.primaryActionLabel.text.Contains("放上贡台");
                bool secondaryIsBell = hud.secondaryActionButton != null && hud.secondaryActionButton.gameObject.activeSelf
                    && hud.secondaryActionLabel != null && hud.secondaryActionLabel.text.Contains("敲钟");
                Check(primaryPlace && !secondaryIsBell,
                    $"v26 altar holding sword: A=放上贡台 and B is not 敲钟 (A='{hud.primaryActionLabel?.text}', B active={hud.secondaryActionButton?.gameObject.activeSelf}, B='{hud.secondaryActionLabel?.text}')");
            }
            else
            {
                Check(false, "v26 altar interactable missing");
            }

            hud.UpdateEdgeDirectionArrows(true, -80f);
            Check(hud.leftTurnArrow == null || !hud.leftTurnArrow.activeSelf, "v26 LeftTurnArrow stays hidden");
            Check(hud.rightTurnArrow == null || !hud.rightTurnArrow.activeSelf, "v26 RightTurnArrow stays hidden");
        }

        private static string InvokeGuidance(MinimalHudController hud, ForgeEngine engine)
        {
            var mi = typeof(MinimalHudController).GetMethod("GetObjectiveGuidanceText",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (mi == null) return "<missing>";
            bool needStarter = engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0;
            return mi.Invoke(hud, new object[] { engine, needStarter }) as string ?? string.Empty;
        }

        private static void LayoutRightThumbAsserts(MinimalHudController hud)
        {
            // Rule-based U-01 right-thumb action column assertions (in CanvasScaler reference units:
            // reference height = 720, so 20:9 = 1600x720 and 19.5:9 = 1560x720).
            // PR #11 (fix/ui-u01-u04) is merged (A=208x92, B=208x88, C=208x88, D=160x88).
            // These checks now pass at both 20:9 and 19.5:9 and guard against U-01 regressions.
            const float MinTouchHeight = 88f;
            const float RightThumbMinXFrac = 0.55f; // right 45% of reference canvas width
            const float RightThumbMaxYFrac = 0.72f; // bottom 72% of reference canvas height (PR #11 Slot C tops at 480/720=66.7%)
            const float TopCapsuleBand = 88f;       // WeChat top-right capsule clearance

            RectTransform bar = hud.bottomActionBarRect;
            Check(bar != null, "u01 bottomActionBarRect present");
            if (bar == null) return;

            var dropField = typeof(MinimalHudController).GetField("_dropButtonRect",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            hud.SetDropButtonVisible(true);
            RectTransform dropRt = dropField != null ? dropField.GetValue(hud) as RectTransform : null;
            Check(dropRt != null, "u01 drop button rect created");

            Canvas hudCanvas = hud.GetComponent<Canvas>();
            RectTransform canvasRt = hud.GetComponent<RectTransform>();
            Camera mainCam = Camera.main;
            var origRenderMode = hudCanvas != null ? hudCanvas.renderMode : RenderMode.ScreenSpaceOverlay;
            var origWorldCam = hudCanvas != null ? hudCanvas.worldCamera : null;
            var origTargetTex = mainCam != null ? mainCam.targetTexture : null;

            bool prevA = hud.primaryActionButton != null && hud.primaryActionButton.gameObject.activeSelf;
            bool prevB = hud.secondaryActionButton != null && hud.secondaryActionButton.gameObject.activeSelf;
            bool prevC = hud.tertiaryActionButton != null && hud.tertiaryActionButton.gameObject.activeSelf;
            bool prevD = dropRt != null && dropRt.gameObject.activeSelf;
            if (hud.primaryActionButton != null) hud.primaryActionButton.gameObject.SetActive(true);
            if (hud.secondaryActionButton != null) hud.secondaryActionButton.gameObject.SetActive(true);
            if (hud.tertiaryActionButton != null) hud.tertiaryActionButton.gameObject.SetActive(true);
            if (dropRt != null) dropRt.gameObject.SetActive(true);

            var aspects = new (string label, int w, int h)[]
            {
                ("20:9 1600x720", 1600, 720),
                ("19.5:9 1560x720", 1560, 720),
            };

            Rect GetCanvasSpaceRect(RectTransform rt, RectTransform rootRt, float cW, float cH)
            {
                Vector3[] wc = new Vector3[4];
                rt.GetWorldCorners(wc);
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 lp = rootRt.InverseTransformPoint(wc[i]);
                    float x = lp.x + cW * 0.5f;
                    float y = lp.y + cH * 0.5f;
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
                return Rect.MinMaxRect(minX, minY, maxX, maxY);
            }

            try
            {
                foreach (var asp in aspects)
                {
                    RenderTexture tmpRt = null;
                    if (hudCanvas != null && mainCam != null)
                    {
                        tmpRt = new RenderTexture(asp.w, asp.h, 16, RenderTextureFormat.ARGB32);
                        mainCam.targetTexture = tmpRt;
                        hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                        hudCanvas.worldCamera = mainCam;
                        mainCam.Render();
                    }
                    Canvas.ForceUpdateCanvases();
                    hud.ApplySafeArea();
                    Canvas.ForceUpdateCanvases();

                    float canvasW = (canvasRt != null && canvasRt.rect.width > 10f) ? canvasRt.rect.width : asp.w;
                    float canvasH = (canvasRt != null && canvasRt.rect.height > 10f) ? canvasRt.rect.height : asp.h;

                    Rect sa = Screen.safeArea;
                    float sw = Mathf.Max(1f, Screen.width);
                    float sh = Mathf.Max(1f, Screen.height);
                    float rightInset = Mathf.Max(0f, (sw - sa.xMax) / sw * canvasW);
                    float bottomInset = Mathf.Max(0f, sa.yMin / sh * canvasH);
                    float topInset = Mathf.Max(0f, (sh - sa.yMax) / sh * canvasH);

                    var btns = new List<(string name, Rect rect)>();
                    void Collect(string name, RectTransform rt)
                    {
                        if (rt == null || canvasRt == null) return;
                        btns.Add((name, GetCanvasSpaceRect(rt, canvasRt, canvasW, canvasH)));
                    }
                    Collect("A primary", hud.primaryActionButton != null ? hud.primaryActionButton.GetComponent<RectTransform>() : null);
                    Collect("B secondary", hud.secondaryActionButton != null ? hud.secondaryActionButton.GetComponent<RectTransform>() : null);
                    Collect("C tertiary", hud.tertiaryActionButton != null ? hud.tertiaryActionButton.GetComponent<RectTransform>() : null);
                    Collect("D drop", dropRt);

                    // 1) U-01 minimum touch height >= 88 in reference canvas units (height=720)
                    foreach (var b in btns)
                    {
                        Check(b.rect.height >= MinTouchHeight,
                            $"u01 ({asp.label}) {b.name} height >= {MinTouchHeight:0} ref-canvas units (got {b.rect.height:F1}, size={b.rect.width:F0}x{b.rect.height:F0})");
                    }

                    // 2) Right-thumb zone & safe-area bounds (right 45% width, bottom 72% height, inside safe area & below 88px capsule band)
                    float zoneMinX = RightThumbMinXFrac * canvasW;
                    float zoneMaxX = canvasW - rightInset + 0.5f;
                    float zoneMinY = bottomInset - 0.5f;
                    float zoneMaxY = Mathf.Min(RightThumbMaxYFrac * canvasH, canvasH - TopCapsuleBand - topInset) + 0.5f;
                    var zoneBad = new List<string>();
                    foreach (var b in btns)
                    {
                        bool inZone = b.rect.xMin >= zoneMinX - 0.5f && b.rect.xMax <= zoneMaxX
                            && b.rect.yMin >= zoneMinY && b.rect.yMax <= zoneMaxY;
                        if (!inZone)
                            zoneBad.Add($"{b.name}[x={b.rect.xMin:F0}..{b.rect.xMax:F0},y={b.rect.yMin:F0}..{b.rect.yMax:F0}]");
                    }
                    Check(btns.Count == 4 && zoneBad.Count == 0,
                        $"u01 ({asp.label}) all right-thumb buttons inside right-thumb zone [x>={zoneMinX:F0}..{zoneMaxX:F0}, y>={zoneMinY:F0}..{zoneMaxY:F0}] (count={btns.Count}, out={string.Join(",", zoneBad)})");

                    // 3) Pairwise non-overlap among visible action buttons (A/B/C/D)
                    var overlaps = new List<string>();
                    const float eps = 0.5f;
                    for (int i = 0; i < btns.Count; i++)
                    {
                        for (int j = i + 1; j < btns.Count; j++)
                        {
                            Rect r1 = btns[i].rect, r2 = btns[j].rect;
                            bool ov = r1.xMin < r2.xMax - eps && r1.xMax > r2.xMin + eps
                                   && r1.yMin < r2.yMax - eps && r1.yMax > r2.yMin + eps;
                            if (ov) overlaps.Add($"{btns[i].name}<->{btns[j].name}");
                        }
                    }
                    Check(overlaps.Count == 0,
                        $"u01 ({asp.label}) no two right-thumb buttons overlap (overlaps={string.Join(",", overlaps)})");

                    if (tmpRt != null)
                    {
                        mainCam.targetTexture = origTargetTex;
                        tmpRt.Release();
                        UnityEngine.Object.DestroyImmediate(tmpRt);
                    }
                }
            }
            finally
            {
                if (hudCanvas != null)
                {
                    hudCanvas.renderMode = origRenderMode;
                    hudCanvas.worldCamera = origWorldCam;
                }
                if (mainCam != null) mainCam.targetTexture = origTargetTex;
                if (hud.primaryActionButton != null) hud.primaryActionButton.gameObject.SetActive(prevA);
                if (hud.secondaryActionButton != null) hud.secondaryActionButton.gameObject.SetActive(prevB);
                if (hud.tertiaryActionButton != null) hud.tertiaryActionButton.gameObject.SetActive(prevC);
                if (dropRt != null) dropRt.gameObject.SetActive(prevD);
                hud.SetDropButtonVisible(false);
                Canvas.ForceUpdateCanvases();
                hud.ApplySafeArea();
            }
        }

        [MenuItem("ForgeTax/Verify/Capture v26 UI Shots")]
        public static void CaptureV26UiShots()
        {
            string shotDir = ResolveProbeOutDir("v26_ui_shots");
            Directory.CreateDirectory(shotDir);

            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>();
            var camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>();
            var mainCam = camRig.GetComponentInChildren<Camera>(true);
            var hudCanvas = hud.GetComponent<Canvas>();

            PlayerPrefs.DeleteKey("ForgeTax_OnboardingDone_v26");
            PlayerPrefs.Save();

            void CaptureAt(int W, int H, string prefix)
            {
                RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                rt.Create();
                RenderMode origMode = hudCanvas.renderMode;
                Camera origCam = hudCanvas.worldCamera;
                float origPlane = hudCanvas.planeDistance;
                hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                hudCanvas.worldCamera = mainCam;
                hudCanvas.planeDistance = 0.35f;
                mainCam.targetTexture = rt;
                mainCam.aspect = (float)W / H;

                void Snap(string fileName)
                {
                    Canvas.ForceUpdateCanvases();
                    mainCam.Render();
                    mainCam.Render();
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    byte[] jpg = tex.EncodeToJPG(85);
                    UnityEngine.Object.DestroyImmediate(tex);
                    string outPath = Path.Combine(shotDir, fileName);
                    File.WriteAllBytes(outPath, jpg);
                    Debug.Log($"[V26Shots] Saved {outPath} ({jpg.Length / 1024} KB)");
                }

                var engine = new ForgeEngine(new SystemRng(42));
                hud.Bind(ctrl);
                hud.ApplySafeArea();
                ctrl.InitializeForProbe(engine);
                RelicPreviewRig.BindPreviewProvider();
                hud.HideMainMenu();
                if (hud.fadeOverlayImage != null) hud.fadeOverlayImage.gameObject.SetActive(false);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                if (hud.leftTurnArrow != null) hud.leftTurnArrow.SetActive(false);
                if (hud.rightTurnArrow != null) hud.rightTurnArrow.SetActive(false);

                ctrl.OnRestartRunClicked();
                engine = ctrl.Engine;
                camRig.transform.position = new Vector3(0.1f, 1.55f, 0.2f);
                camRig.LookAtWorldPointImmediate(new Vector3(0.1f, 1.55f, 2.5f));
                ctrl.SetContextualTargetsForTest(null, null);
                hud.SetContextualTarget(null, null, engine);
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.starterHintBanner != null) hud.starterHintBanner.SetActive(false);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "01_roam_no_buttons_no_banner.jpg");

                WorkshopInteractable starter = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.StarterRelic) { starter = wi; break; }
                camRig.transform.position = new Vector3(-1.6f, 1.55f, 1.2f);
                camRig.LookAtWorldPointImmediate(new Vector3(-3.4f, 1.6f, 1.35f));
                ctrl.UpdateOnboardingGuidanceVisuals();
                if (starter != null)
                {
                    ctrl.SetContextualTargetsForTest(starter, starter);
                    hud.SetContextualTarget(starter, starter, engine);
                }
                hud.ShowApproachHint(1, new Vector2(80f, 40f));
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "02_day1_starter_beacon_hint.jpg");

                if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                    ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);

                WorkshopInteractable rack = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.SwordRack) { rack = wi; break; }
                camRig.transform.position = new Vector3(-1.5f, 1.55f, -1.2f);
                camRig.LookAtWorldPointImmediate(new Vector3(-3.5f, 1.55f, -1.45f));
                ctrl.SetContextualTargetsForTest(rack, rack);
                hud.SetContextualTarget(rack, rack, engine);
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "03_sword_rack_pickup.jpg");

                ctrl.OnPickUpSwordFromRack();
                ctrl.OnDropSwordToFloorClicked();
                WorkshopInteractable floor = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.FloorSword) { floor = wi; break; }
                if (floor != null)
                {
                    camRig.transform.position = new Vector3(floor.transform.position.x + 1.2f, 1.45f, floor.transform.position.z + 1.2f);
                    camRig.LookAtWorldPointImmediate(floor.transform.position + Vector3.up * 0.4f);
                    ctrl.SetContextualTargetsForTest(floor, floor);
                    hud.SetContextualTarget(floor, floor, engine);
                    hud.Refresh(engine, camRig.CurrentStation);
                }
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "04_floor_pickup.jpg");

                if (floor != null) ctrl.OnPickUpFloorSword(floor.swordId);
                else ctrl.OnPickUpSwordFromRack();

                WorkshopInteractable anvil = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.Anvil) { anvil = wi; break; }
                ctrl.OnPlaceSwordOnAnvil();
                camRig.transform.position = new Vector3(-0.2f, 1.55f, 0.6f);
                camRig.LookAtWorldPointImmediate(new Vector3(-0.74f, 1.35f, 2.48f));
                ctrl.SetContextualTargetsForTest(anvil, anvil);
                hud.SetContextualTarget(anvil, anvil, engine);
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "05_anvil_forge_buttons.jpg");

                ctrl.OnPickUpSwordFromAnvil();
                WorkshopInteractable vend = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.VendingSlot || wi.kind == InteractableKind.VendingInsert)
                    { vend = wi; break; }
                camRig.transform.position = new Vector3(0.6f, 1.55f, -0.4f);
                camRig.LookAtWorldPointImmediate(new Vector3(2.6f, 1.45f, -2.8f));
                if (vend != null)
                {
                    ctrl.SetContextualTargetsForTest(vend, vend);
                    hud.SetContextualTarget(vend, vend, engine);
                }
                hud.SetDropButtonVisible(true);
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "06_vending_thumb_column.jpg");
                hud.SetDropButtonVisible(false);

                WorkshopInteractable relicSlot = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.EquippedRelicSlot) { relicSlot = wi; break; }
                camRig.transform.position = new Vector3(-1.2f, 1.55f, 0.8f);
                camRig.LookAtWorldPointImmediate(new Vector3(-3.4f, 1.7f, 1.2f));
                if (relicSlot != null)
                {
                    ctrl.SetContextualTargetsForTest(relicSlot, relicSlot);
                    hud.SetContextualTarget(relicSlot, relicSlot, engine);
                }
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "07_relic_shelf_buttons.jpg");

                WorkshopInteractable altar = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.DragonAltar) { altar = wi; break; }
                camRig.transform.position = new Vector3(0.5f, 1.55f, -1.2f);
                camRig.LookAtWorldPointImmediate(new Vector3(1.5f, 1.5f, -3.1f));
                if (altar != null)
                {
                    ctrl.SetContextualTargetsForTest(altar, altar);
                    hud.SetContextualTarget(altar, altar, engine);
                }
                hud.SetDropButtonVisible(true);
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "08a_altar_holding_sword.jpg");

                ctrl.OnPlaceSwordOnAltar();
                if (altar != null)
                {
                    ctrl.SetContextualTargetsForTest(altar, altar);
                    hud.SetContextualTarget(altar, altar, engine);
                }
                hud.SetDropButtonVisible(false);
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "08b_altar_sword_placed.jpg");

                WorkshopInteractable furnace = null;
                foreach (var wi in UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>())
                    if (wi.kind == InteractableKind.Furnace) { furnace = wi; break; }
                camRig.transform.position = new Vector3(-1.0f, 1.55f, 1.0f);
                camRig.LookAtWorldPointImmediate(new Vector3(-2.8f, 1.4f, 2.6f));
                if (furnace != null)
                {
                    ctrl.SetContextualTargetsForTest(furnace, furnace);
                    hud.SetContextualTarget(furnace, furnace, engine);
                }
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                Snap(prefix + "09_disabled_furnace_button.jpg");

                MinimalHudController.MarkOnboardingDone();
                engine.State.Day = 2;
                ctrl.SetContextualTargetsForTest(null, null);
                hud.SetContextualTarget(null, null, engine);
                ctrl.UpdateOnboardingGuidanceVisuals();
                hud.Refresh(engine, camRig.CurrentStation);
                if (hud.starterHintBanner != null) hud.starterHintBanner.SetActive(false);
                if (hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                camRig.transform.position = new Vector3(0.1f, 1.55f, 0.2f);
                camRig.LookAtWorldPointImmediate(new Vector3(0.1f, 1.55f, 2.5f));
                Snap(prefix + "11_day2_no_guidance.jpg");

                mainCam.targetTexture = null;
                hudCanvas.renderMode = origMode;
                hudCanvas.worldCamera = origCam;
                hudCanvas.planeDistance = origPlane;
                UnityEngine.Object.DestroyImmediate(rt);
            }

            CaptureAt(1600, 720, "v26_20x9_");
            CaptureAt(1560, 720, "v26_19p5x9_");
            Debug.Log("[V26Shots] All captures complete in " + shotDir);
        }

        #endregion


        // ---- v25 review 70c4646: rendered (screen-space) orientation of the iron_comb ----
        private struct V25kView { public int teeth; public int brokenIdx; public float topLeftY; public float topRightY; public Rect screenRect; public string desc; }

        private static V25kView V25kScreenOrientation(Transform root, Camera cam)
        {
            var res = new V25kView { teeth = 0, brokenIdx = -1, desc = "no mesh" };
            MeshFilter mf = root != null ? root.GetComponentInChildren<MeshFilter>(true) : null;
            if (mf == null || mf.sharedMesh == null || cam == null) return res;
            Mesh mesh = mf.sharedMesh; Transform mt = mf.transform;
            var vs = mesh.vertices;
            var order = new List<Vector3>(vs); order.Sort((a, b) => a.x.CompareTo(b.x));
            var centres = new List<float>(); float gs = 0f, gp = 0f; bool started = false;
            foreach (var v in order)
            {
                if (v.y >= 0.125f) continue;
                if (!started) { gs = v.x; started = true; }
                else if (v.x - gp > 0.012f) { centres.Add((gs + gp) * 0.5f); gs = v.x; }
                gp = v.x;
            }
            if (started) centres.Add((gs + gp) * 0.5f);
            var tips = new List<Vector3>(); var lens = new List<float>();
            foreach (float cx in centres)
            {
                float lo = float.MaxValue, hi = float.MinValue; Vector3 lp = Vector3.zero;
                foreach (var v in vs) if (Mathf.Abs(v.x - cx) < 0.012f && v.y < 0.18f) { hi = Mathf.Max(hi, v.y); if (v.y < lo) { lo = v.y; lp = v; } }
                tips.Add(cam.WorldToViewportPoint(mt.TransformPoint(lp)));
                lens.Add(hi - lo);
            }
            var idx = new List<int>(); for (int i = 0; i < tips.Count; i++) idx.Add(i);
            idx.Sort((a, b) => tips[a].x.CompareTo(tips[b].x));
            var sorted = new List<float>(lens); sorted.Sort();
            float med = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0f;
            int broken = -1, brokenCount = 0; string d = "";
            for (int k = 0; k < idx.Count; k++)
            {
                int i = idx[k];
                d += $"#{k + 1}:len={lens[i]:0.000},sx={tips[i].x:0.000} ";
                if (lens[i] < med * 0.75f) { broken = k + 1; brokenCount++; }
            }
            // spine top edge: highest vertex at the mesh's min-x and max-x ends, projected
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var v in vs) { minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); }
            float topMin = float.MinValue, topMax = float.MinValue; Vector3 pMin = Vector3.zero, pMax = Vector3.zero;
            foreach (var v in vs) { if (v.x < minX + 0.003f && v.y > topMin) { topMin = v.y; pMin = v; } if (v.x > maxX - 0.003f && v.y > topMax) { topMax = v.y; pMax = v; } }
            Vector3 sMin = cam.WorldToViewportPoint(mt.TransformPoint(pMin)), sMax = cam.WorldToViewportPoint(mt.TransformPoint(pMax));
            res.teeth = centres.Count;
            res.brokenIdx = brokenCount == 1 ? broken : -1;
            res.topLeftY = sMin.x < sMax.x ? sMin.y : sMax.y;
            res.topRightY = sMin.x < sMax.x ? sMax.y : sMin.y;
            // screen rect of the whole mesh (viewport coords)
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var v in vs) { Vector3 sp = cam.WorldToViewportPoint(mt.TransformPoint(v)); x0 = Mathf.Min(x0, sp.x); y0 = Mathf.Min(y0, sp.y); x1 = Mathf.Max(x1, sp.x); y1 = Mathf.Max(y1, sp.y); }
            res.screenRect = new Rect(x0, y0, x1 - x0, y1 - y0);
            Vector3 toCam = (cam.transform.position - mt.position).normalized;
            res.desc = $"teeth={res.teeth}, brokenToothScreenIdxFromLeft={res.brokenIdx}, spineTopScreenLeftY={res.topLeftY:0.000}, spineTopScreenRightY={res.topRightY:0.000}, frontFacesCamera={Vector3.Dot(mt.forward, toCam) > 0f}; {d}";
            return res;
        }

        private static Transform V25kFindComb(string pathContains, bool activeOnly)
        {
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name != "RelicObj_iron_comb") continue;
                if (activeOnly && !t.gameObject.activeInHierarchy) continue;
                string path = t.name; Transform p = t.parent; while (p != null) { path = p.name + "/" + path; p = p.parent; }
                if (path.Contains(pathContains)) return t;
            }
            return null;
        }

        private static void RunV25kCombViewChecks(ForgeGameController ctrl, WorkshopCameraRig rig)
        {
            Camera cam = rig.GetComponentInChildren<Camera>(true);
            // shelf, same camera as shot 01
            ctrl.OnRestartRunClicked();
            var engine = ctrl.Engine;
            if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0) ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            engine.State.Relics.Clear();
            engine.State.Relics.Add("iron_comb");
            ctrl.RefreshAll();
            rig.transform.position = new Vector3(-1.45f, 1.72f, 1.35f);
            rig.LookAtWorldPointImmediate(new Vector3(-3.72f, 1.66f, 1.35f));
            Transform shelf = V25kFindComb("StarterRelicTable", true);
            V25kView sv = V25kScreenOrientation(shelf, cam);
            Check(shelf != null && sv.teeth == 8 && sv.brokenIdx == 3 && sv.topLeftY > sv.topRightY + 0.002f,
                $"v25k shelf iron_comb rendered view (shot-01 camera): 8 teeth on screen, broken tooth 3rd from screen left, spine slopes down to screen right ({(shelf != null ? shelf.name : "missing")}; {sv.desc})");

            // vending display, same camera as shot 03
            engine.State.ShopRelics.Clear();
            for (int k = 0; k < 3; k++) engine.State.ShopRelics.Add(new ShopRelicSlot { RelicId = "iron_comb", Bought = false });
            ctrl.RefreshAll();
            rig.transform.position = new Vector3(-1.68f, 1.42f, -1.15f);
            rig.LookAtWorldPointImmediate(new Vector3(-1.68f, 1.24f, -3.55f));
            int vend = 0, vendOk = 0; string vd = "";
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name != "RelicObj_iron_comb" || !t.gameObject.activeInHierarchy) continue;
                string path = t.name; Transform p = t.parent; while (p != null) { path = p.name + "/" + path; p = p.parent; }
                if (!path.Contains("VendingShowcase")) continue;
                V25kView vv = V25kScreenOrientation(t, cam);
                vend++;
                if (vv.teeth == 8 && vv.brokenIdx == 3 && vv.topLeftY > vv.topRightY + 0.002f) vendOk++;
                vd += $"[{t.parent.name}: {vv.desc}] ";
            }
            Check(vend >= 1 && vendOk == vend, $"v25k vending display iron_comb rendered view: broken tooth 3rd from screen left, spine slopes down to screen right (bays={vend}, ok={vendOk}) {vd}");

            // card preview thumbnail (the preview camera renders into its own RT)
            try
            {
                RelicPreviewRig.BindPreviewProvider();
                Texture2D th = RelicPreviewRig.Instance != null ? RelicPreviewRig.Instance.GetRelicPreview("iron_comb") as Texture2D : null;
                Info("v25k card preview thumbnail " + (th != null ? th.width + "x" + th.height : "null") + " saved to " + Path.Combine(ResolveProbeOutDir("v25k"), "preview_thumb.png"));
                if (th != null)
                {
                    var prt = RenderTexture.GetTemporary(th.width, th.height, 0);
                    Graphics.Blit(th, prt);
                    var pa = RenderTexture.active; RenderTexture.active = prt;
                    var pt = new Texture2D(th.width, th.height, TextureFormat.RGB24, false);
                    pt.ReadPixels(new Rect(0, 0, th.width, th.height), 0, 0); pt.Apply();
                    RenderTexture.active = pa; RenderTexture.ReleaseTemporary(prt);
                    string v25kDir = ResolveProbeOutDir("v25k"); Directory.CreateDirectory(v25kDir);
                    File.WriteAllBytes(Path.Combine(v25kDir, "preview_thumb.png"), pt.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(pt);
                }
            }
            catch (Exception e) { Info("v25k preview thumbnail failed: " + e.Message); }
        }


        // ---- v25 review 29923c6: card-preview and vending-bay iron_comb must use the shelf's plain dark iron ----
        private static string V25lMatDesc(Transform root, out bool plain, out Color col, out bool hasCol)
        {
            plain = root != null; hasCol = false; col = Color.clear; string d = "";
            if (root == null) return "missing";
            var mpb = new MaterialPropertyBlock();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material m = r.sharedMaterial;
                bool tex = m == null;
                if (m != null) foreach (string pn in new[] { "_BaseMap", "_MainTex", "_BumpMap" }) if (m.HasProperty(pn) && m.GetTexture(pn) != null) tex = true;
                r.GetPropertyBlock(mpb);
                Color c = mpb.HasProperty("_BaseColor") ? mpb.GetColor("_BaseColor") : (m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.clear);
                if (!hasCol) { col = c; hasCol = true; }
                bool same = Mathf.Abs(c.r - col.r) < 0.002f && Mathf.Abs(c.g - col.g) < 0.002f && Mathf.Abs(c.b - col.b) < 0.002f;
                if (tex || !same) plain = false;
                d += $"{r.gameObject.name}:mat={(m != null ? m.name : "null")},patternTex={tex},baseColor=({c.r:0.000},{c.g:0.000},{c.b:0.000}); ";
            }
            return d;
        }

        private static bool V25lSameColor(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.002f && Mathf.Abs(a.g - b.g) < 0.002f && Mathf.Abs(a.b - b.b) < 0.002f;

        private static void SaveV25lThumb(Texture src, string path)
        {
            if (src == null) return;
            var prt = RenderTexture.GetTemporary(src.width, src.height, 0);
            Graphics.Blit(src, prt);
            var pa = RenderTexture.active; RenderTexture.active = prt;
            var pt = new Texture2D(src.width, src.height, TextureFormat.RGB24, false);
            pt.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); pt.Apply();
            RenderTexture.active = pa; RenderTexture.ReleaseTemporary(prt);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, pt.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(pt);
        }

        private static void RunV25lCombMaterialChecks(ForgeGameController ctrl, WorkshopCameraRig rig)
        {
            string outDir = ResolveProbeOutDir("v25l");
            Directory.CreateDirectory(outDir);
            int matsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;

            // shelf reference
            Transform shelf = V25kFindComb("StarterRelicTable", true);
            bool sp, sh; Color sc;
            string sd = V25lMatDesc(shelf, out sp, out sc, out sh);

            // card preview: live preview model (same SpawnFramedModel as the thumbnail)
            RelicPreviewRig.BindPreviewProvider();
            var rigp = RelicPreviewRig.Instance;
            Transform prev = null;
            if (rigp != null)
            {
                rigp.ShowRelicLive("iron_comb");
                foreach (Transform t in rigp.GetComponentsInChildren<Transform>(true)) if (t.name == "RelicObj_iron_comb") prev = t;
                SaveV25lThumb(rigp.GetRelicPreview("iron_comb"), Path.Combine(outDir, "preview_thumb.png"));
                SaveV25lThumb(rigp.GetLivePreviewTexture(), Path.Combine(outDir, "preview_live.png"));
            }
            bool pp, ph; Color pc;
            string pd = V25lMatDesc(prev, out pp, out pc, out ph);
            Check(shelf != null && prev != null && sp && pp && sh && ph && V25lSameColor(sc, pc),
                $"v25l card-preview iron_comb uses plain iron (no _BaseMap/_MainTex/_BumpMap) with shelf colour (shelf plain={sp} [{sd}] preview plain={pp} [{pd}])");

            // a non-comb relic preview must not get the comb material
            Transform other = null;
            if (rigp != null)
            {
                rigp.ShowRelicLive("dragon_heart");
                foreach (Transform t in rigp.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("RelicObj_") && t.gameObject.activeInHierarchy) other = t;
            }
            bool otherClean = other != null;
            string od = other != null ? other.name : "missing";
            if (other != null) foreach (Renderer r in other.GetComponentsInChildren<Renderer>(true)) if (r != null && r.sharedMaterial != null && r.sharedMaterial.name.Contains("IronComb_PlainIron")) otherClean = false;
            Check(otherClean, $"v25l plain iron_comb material does not leak onto other preview relics ({od})");

            // vending bays (set up with iron_comb by RunV25kCombViewChecks)
            int vend = 0, vendOk = 0; string vd = "";
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name != "RelicObj_iron_comb" || !t.gameObject.activeInHierarchy) continue;
                string path = t.name; Transform p = t.parent; while (p != null) { path = p.name + "/" + path; p = p.parent; }
                if (!path.Contains("VendingShowcase")) continue;
                bool vp, vh; Color vc;
                string s1 = V25lMatDesc(t, out vp, out vc, out vh);
                vend++;
                if (vp && vh && sh && V25lSameColor(vc, sc)) vendOk++;
                vd += $"[{t.parent.name}: plain={vp} {s1}] ";
            }
            Check(vend >= 1 && vendOk == vend, $"v25l vending-bay iron_comb uses plain iron (no _BaseMap/_MainTex/_BumpMap) with shelf colour (bays={vend}, ok={vendOk}) {vd}");

            int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            Check(matsAfter <= matsBefore + 1, $"v25l iron_comb plain-material checks: no material leak (before={matsBefore}, after={matsAfter}; at most the one shared plain-iron material)");
        }

        /// <summary>
        /// Resolves the output directory for probe logs and screenshots.
        /// Uses CLI argument "-probeOut &lt;dir or file&gt;" when provided, otherwise defaults to
        /// "&lt;project&gt;/Logs" (project-relative and gitignored).
        /// </summary>
        public static string ResolveProbeOutDir(string defaultSubPath = null)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-probeOut", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    string p = args[i + 1];
                    string baseDir = Path.HasExtension(p) ? Path.GetDirectoryName(p) : p;
                    if (string.IsNullOrWhiteSpace(baseDir)) baseDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs");
                    Directory.CreateDirectory(baseDir);
                    return string.IsNullOrEmpty(defaultSubPath) ? baseDir : Path.Combine(baseDir, defaultSubPath);
                }
            }
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string logsDir = Path.Combine(projectRoot, "Logs");
            Directory.CreateDirectory(logsDir);
            return string.IsNullOrEmpty(defaultSubPath) ? logsDir : Path.Combine(logsDir, defaultSubPath);
        }

        [MenuItem("ForgeTax/Run P0-1 Save Round-Trip Reflection Probe")]
        public static void RunP01SaveRoundTripProbeCli()
        {
            _pass = _fail = 0;
            Log.Length = 0;
            RunP01SaveRoundTripReflectionProbe();
            string summary = $"[P0-1 Probe] SUMMARY: {_pass} passed, {_fail} failed";
            Log.AppendLine(summary);
            Debug.Log(summary);
            string outDir = ResolveProbeOutDir();
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "p0_1_reflection_probe.log"), Log.ToString());
            if (_fail > 0) throw new Exception(summary);
        }

        private static void RunP01SaveRoundTripReflectionProbe()
        {
            var engFull = new ForgeEngine(new SystemRng(101));
            engFull.StartNewRun();
            int seed = 1;
            P01PopulateNonDefault(engFull.State, ref seed, "RunState");
            string fullJson = engFull.SaveToJson();
            var engLoaded = new ForgeEngine(new SystemRng(202));
            bool loadOk = engLoaded.LoadFromJson(fullJson);
            Check(loadOk, "p0-1 reflection round-trip: LoadFromJson returned true");

            var mismatches = new List<string>();
            int fieldsChecked = 0;
            P01CompareFields(engFull.State, engLoaded.State, "RunState", mismatches, ref fieldsChecked);
            foreach (var mm in mismatches) Info("[P0-1 MISMATCH] " + mm);
            Check(fieldsChecked >= 140, $"p0-1 reflection round-trip: checked all fields (count={fieldsChecked})");
            Check(mismatches.Count == 0, $"p0-1 reflection round-trip: 0 field mismatches (actual={mismatches.Count})");

            engFull.State.PendingShatter = null;
            engFull.State.PrevStrikeSnapshot = null;
            var engNull = new ForgeEngine(new SystemRng(303));
            Check(engNull.LoadFromJson(engFull.SaveToJson())
                  && engNull.State.PendingShatter == null
                  && engNull.State.PrevStrikeSnapshot == null,
                "p0-1 reflection round-trip: null PendingShatter & PrevStrikeSnapshot round-trip cleanly");

            const string oldMainSaveJson = "{\"day\":3,\"phase\":0,\"gold\":2500,\"dragonRage\":0,\"nextSwordId\":4,\"selectedSwordId\":1,\"vendingSwordCoins\":0,\"rerollsToday\":0,\"chaliceTributeToday\":0,\"giantSpineCharge\":0,\"giantSpineShields\":0,\"wireSheathUsedToday\":false,\"twinCountToday\":0,\"smithWillLeft\":2,\"pendingInheritLevel\":0,\"dragonDefeated\":false,\"endlessMode\":false,\"gameOver\":false,\"adRageForgiveUsedInRun\":false,\"relics\":[\"iron_comb\"],\"starterRelics\":[],\"shopRelics\":[],\"swords\":[{\"id\":1,\"level\":2,\"baseValue\":320,\"greatMult\":1,\"strikes\":2,\"preheated\":true,\"preheatLeft\":1,\"frenzyPips\":2,\"damageStacks\":0,\"painBuff\":true,\"unyieldingUsed\":false,\"peakValue\":720,\"peakLevel\":2,\"source\":0,\"lane\":2,\"familyBranch\":0,\"family\":0,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0},{\"id\":2,\"level\":0,\"baseValue\":320,\"greatMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":320,\"peakLevel\":0,\"source\":0,\"lane\":1,\"familyBranch\":0,\"family\":0,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0},{\"id\":3,\"level\":0,\"baseValue\":320,\"greatMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":320,\"peakLevel\":0,\"source\":0,\"lane\":0,\"familyBranch\":1,\"family\":0,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0}],\"items\":{\"dragon_scale\":1,\"regret_clock\":0,\"cool_stardust\":0},\"dragonsPardonUsed\":false,\"extraRelicSlots\":0,\"crystalBallCharges\":0,\"crystalBallReveal\":-1,\"crystalBallSig\":\"\",\"crystalBallSwordId\":0,\"frenziesEntered\":2,\"endlessTributesMet\":1,\"ghostActive\":true,\"ghostDisplaySlots\":4,\"ghostTicketBought\":false,\"ghostStock\":{\"dragon_scale\":2},\"ghostOffers\":[\"dragon_scale\"],\"shopSeenToday\":{},\"unlockedRelics\":[],\"boss\":{\"active\":false,\"victory\":false,\"defeat\":false,\"hp\":0,\"maxHp\":0,\"playerHp\":0,\"playerMaxHp\":0,\"shield\":0,\"dragonAtkTimer\":0,\"timeLeft\":0,\"swordId\":0,\"ultCooldown\":0,\"slashes\":0,\"totalDamage\":0}}";
            var engOld = new ForgeEngine(new SystemRng(404));
            bool oldOk = engOld.LoadFromJson(oldMainSaveJson);
            Check(oldOk
                  && engOld.State.Day == 3
                  && engOld.State.Gold == 2500
                  && engOld.State.Swords.Count == 3
                  && engOld.State.Swords[0].StoredGreatLevels == 1
                  && Math.Abs(engOld.State.Swords[0].ValueMult - 1.0) < 1e-9
                  && Math.Abs(engOld.State.Swords[0].FlatBonusValue) < 1e-9
                  && engOld.State.Stats.FrenziesEntered == 2
                  && engOld.State.Stats.EndlessTributesMet == 1
                  && engOld.State.PendingShatter == null
                  && engOld.State.PrevStrikeSnapshot == null,
                "p0-1 old-save compat: authentic main a88a76b save loads cleanly with defaults");
        }

        private static bool P01IsSerializedField(FieldInfo f)
        {
            if (f.IsStatic || f.IsInitOnly || f.IsLiteral) return false;
            if (f.IsDefined(typeof(NonSerializedAttribute), true)) return false;
            if (f.IsPublic) return true;
            foreach (var attr in f.GetCustomAttributes(true))
            {
                if (attr.GetType().Name == "SerializeField") return true;
            }
            return false;
        }

        private static void P01PopulateNonDefault(object obj, ref int seed, string path)
        {
            if (obj == null) return;
            var type = obj.GetType();
            object fresh = null;
            try { fresh = Activator.CreateInstance(type); } catch { }

            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                var f = fields[i];
                if (!P01IsSerializedField(f)) continue;
                var ft = f.FieldType;
                object defVal = fresh != null ? f.GetValue(fresh) : null;
                string fPath = path + "." + f.Name;

                if (ft == typeof(bool))
                {
                    bool defBool = defVal is bool b && b;
                    f.SetValue(obj, !defBool);
                }
                else if (ft == typeof(int))
                {
                    int defInt = defVal is int iv ? iv : 0;
                    int val = 10 + (seed++);
                    if (val == defInt) val += 7;
                    f.SetValue(obj, val);
                }
                else if (ft == typeof(long))
                {
                    f.SetValue(obj, 100000L + (seed++) * 137L);
                }
                else if (ft == typeof(double))
                {
                    f.SetValue(obj, 1.125 + (seed++) * 0.37125);
                }
                else if (ft == typeof(float))
                {
                    f.SetValue(obj, 2.25f + (seed++) * 0.1375f);
                }
                else if (ft == typeof(string))
                {
                    f.SetValue(obj, "probe_str_" + (seed++));
                }
                else if (ft.IsEnum)
                {
                    var values = Enum.GetValues(ft);
                    object chosen = values.GetValue(0);
                    for (int e = 0; e < values.Length; e++)
                    {
                        var cand = values.GetValue(e);
                        if (!Equals(cand, defVal)) { chosen = cand; break; }
                    }
                    f.SetValue(obj, chosen);
                }
                else if (ft == typeof(List<string>))
                {
                    var list = new List<string>();
                    if (f.Name == "StarterRelicChoices")
                    {
                        list.Add("iron_comb");
                        list.Add("worn_whetstone");
                        list.Add("thorn_weight");
                    }
                    else
                    {
                        list.Add("s_" + (seed++));
                        list.Add("s_" + (seed++));
                    }
                    f.SetValue(obj, list);
                }
                else if (ft == typeof(Dictionary<string, int>))
                {
                    var dict = new Dictionary<string, int>();
                    dict["k_" + (seed++)] = 10 + (seed++);
                    dict["k_" + (seed++)] = 20 + (seed++);
                    f.SetValue(obj, dict);
                }
                else if (ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(List<>))
                {
                    var elemType = ft.GetGenericArguments()[0];
                    var list = (System.Collections.IList)Activator.CreateInstance(ft);
                    int count = elemType == typeof(Sword) ? 2 : 1;
                    for (int k = 0; k < count; k++)
                    {
                        var elem = Activator.CreateInstance(elemType);
                        P01PopulateNonDefault(elem, ref seed, fPath + "[" + k + "]");
                        list.Add(elem);
                    }
                    f.SetValue(obj, list);
                }
                else if (!ft.IsPrimitive && !ft.IsArray)
                {
                    var nested = f.GetValue(obj) ?? Activator.CreateInstance(ft);
                    P01PopulateNonDefault(nested, ref seed, fPath);
                    f.SetValue(obj, nested);
                }
                else
                {
                    throw new InvalidOperationException("Unhandled field type in reflection probe: " + fPath + " (" + ft.FullName + ")");
                }
            }
        }

        private static void P01CompareFields(object expected, object actual, string path, List<string> mismatches, ref int fieldsChecked)
        {
            if (expected == null && actual == null) return;
            if (expected == null || actual == null)
            {
                mismatches.Add($"{path}: expected={(expected == null ? "null" : "non-null")}, actual={(actual == null ? "null" : "non-null")}");
                return;
            }
            var type = expected.GetType();
            if (type == typeof(double))
            {
                double a = (double)expected, b = (double)actual;
                if (Math.Abs(a - b) > 1e-12) mismatches.Add($"{path}: expected={a}, actual={b}");
                return;
            }
            if (type == typeof(float))
            {
                float a = (float)expected, b = (float)actual;
                if (Math.Abs(a - b) > 1e-5f) mismatches.Add($"{path}: expected={a}, actual={b}");
                return;
            }
            if (type.IsPrimitive || type.IsEnum || type == typeof(string))
            {
                if (!Equals(expected, actual)) mismatches.Add($"{path}: expected={expected}, actual={actual}");
                return;
            }
            if (expected is System.Collections.IList eList && actual is System.Collections.IList aList)
            {
                if (eList.Count != aList.Count)
                {
                    mismatches.Add($"{path}.Count: expected={eList.Count}, actual={aList.Count}");
                    return;
                }
                for (int i = 0; i < eList.Count; i++)
                    P01CompareFields(eList[i], aList[i], $"{path}[{i}]", mismatches, ref fieldsChecked);
                return;
            }
            if (expected is System.Collections.IDictionary eDict && actual is System.Collections.IDictionary aDict)
            {
                if (eDict.Count != aDict.Count)
                {
                    mismatches.Add($"{path}.Count: expected={eDict.Count}, actual={aDict.Count}");
                    return;
                }
                foreach (System.Collections.DictionaryEntry kv in eDict)
                {
                    if (!aDict.Contains(kv.Key))
                        mismatches.Add($"{path}[{kv.Key}]: missing in actual");
                    else
                        P01CompareFields(kv.Value, aDict[kv.Key], $"{path}[{kv.Key}]", mismatches, ref fieldsChecked);
                }
                return;
            }
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                var f = fields[i];
                if (!P01IsSerializedField(f)) continue;
                fieldsChecked++;
                P01CompareFields(f.GetValue(expected), f.GetValue(actual), path + "." + f.Name, mismatches, ref fieldsChecked);
            }
        }

        /// <summary>
        /// Regression checks covering the 4 scenarios previously flagged by MainFullAuditRunner:
        /// 1. Dynamic stations (GhostMerchantPresence, MorningDeliveryDirector) exist after ForgeGameController init.
        /// 2. Frenzy triggers on the strike after 10-pip charge (11th strike), has 0 Destroy tickets, and ends after 4.0s.
        /// 3. Regret Clock (regret_clock) restores sword level when re-querying engine.GetSelectedSword() after snapshot clone.
        /// 4. RelicCodexOverlay is lazily created on demand via RelicCodexOverlay.EnsureOn(hud) and opens/closes cleanly.
        /// </summary>
        private static void RunAuditRegressionChecks(ForgeGameController ctrl, MinimalHudController hud)
        {
            // 1. Dynamic stations created by ForgeGameController.EnsureTrackAComponents()
            Check(ctrl.GhostPresence != null && ctrl.MorningDeliveryDirector != null,
                $"Audit regression: dynamic stations present after controller init (ghost={ctrl.GhostPresence != null}, morning={ctrl.MorningDeliveryDirector != null})");

            // 2. Frenzy: 10 strikes charge FrenzyPips to 10; next (11th) strike triggers 4.0s Frenzy with 0 Destroy tickets
            var eng = new ForgeEngine();
            var sw = eng.GetSelectedSword();
            sw.FrenzyPips = 9;
            var chargeStrike = eng.StrikeSword(forcedRoll: 700);
            Check(chargeStrike.Ok && sw.FrenzyPips == 10 && !eng.IsFrenzyActiveOn(sw),
                $"Audit regression: 10th strike charges FrenzyPips to 10 without prematurely starting Frenzy (pips={sw.FrenzyPips}, active={eng.IsFrenzyActiveOn(sw)})");
            var triggerStrike = eng.StrikeSword(forcedRoll: 700);
            Check(triggerStrike.Ok && triggerStrike.FrenzyJustStarted && eng.IsFrenzyActiveOn(sw),
                $"Audit regression: next strike (11th) triggers Frenzy (justStarted={triggerStrike.FrenzyJustStarted}, active={eng.IsFrenzyActiveOn(sw)}, dur={eng.State.Frenzy.TimeLeft:F2}s)");
            var frenzyOdds = eng.GetEffectiveTickets(sw);
            Check(frenzyOdds.Destroy == 0,
                $"Audit regression: Frenzy has 0 Destroy tickets (actual={frenzyOdds.Destroy})");
            bool frenzyEnded = eng.TickFrenzy(4.1f);
            Check(frenzyEnded && !eng.IsFrenzyActiveOn(sw),
                $"Audit regression: Frenzy ends after 4.0s (ended={frenzyEnded}, active={eng.IsFrenzyActiveOn(sw)})");

            // 3. Regret Clock undo restores State.Swords via Clone(); re-query engine.GetSelectedSword()
            eng.State.Items["regret_clock"] = 1;
            sw = eng.GetSelectedSword();
            sw.Level = 3;
            var beforeUndoStrike = eng.StrikeSword(forcedRoll: 999); // GreatSuccess -> +5
            int lvlAfterStrike = eng.GetSelectedSword().Level;
            var clockRes = eng.UseRegretClock();
            int lvlAfterUndo = eng.GetSelectedSword().Level;
            Check(beforeUndoStrike.Ok && clockRes.Ok && lvlAfterStrike > 3 && lvlAfterUndo == 3,
                $"Audit regression: Regret Clock undoes strike via cloned snapshot (afterStrike={lvlAfterStrike}, afterUndo={lvlAfterUndo})");

            // 4. RelicCodexOverlay lazy instantiation via EnsureOn(hud)
            var relicCodex = RelicCodexOverlay.EnsureOn(hud);
            Check(relicCodex != null && RelicCodexOverlay.TotalRelicCount == 81,
                $"Audit regression: RelicCodexOverlay lazily instantiated with 81 relics (present={relicCodex != null}, total={RelicCodexOverlay.TotalRelicCount})");
            if (relicCodex != null)
            {
                relicCodex.Show();
                Check(relicCodex.IsOpen, "Audit regression: RelicCodexOverlay opens cleanly");
                relicCodex.Hide();
                Check(!relicCodex.IsOpen, "Audit regression: RelicCodexOverlay hides cleanly");
            }
        }

        [MenuItem("ForgeTax/Run P0-2 Merchant Sword Value Probe")]
        public static void RunP02MerchantSwordProbeCli()
        {
            _pass = _fail = 0;
            Log.Length = 0;
            RunP02MerchantSwordValueProbe();
            string summary = $"[P0-2 Probe] SUMMARY: {_pass} passed, {_fail} failed";
            Log.AppendLine(summary);
            Debug.Log(summary);
            string outDir = ResolveProbeOutDir();
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "p0_2_merchant_probe.log"), Log.ToString());
            if (_fail > 0) throw new Exception(summary);
        }

        private static void RunP02MerchantSwordValueProbe()
        {
            long[] specialSwordValue = {
                640, 960, 1440, 2160, 3240, 4860, 7290, 10935, 16403, 24604,
                36906, 55358, 83038, 124556, 186835, 280252, 420378, 630567, 945851, 1418776,
                2128164, 3192246, 4788370, 7182555, 10773832, 16160748, 24241122, 36361682, 54542524, 81813785,
                122720678
            };
            int okLevels = 0, okRoundTrip = 0;
            for (int lv = 0; lv <= 30; lv++)
            {
                var eng = new ForgeEngine(new SystemRng(500 + lv));
                eng.StartNewRun();
                var ms = eng.SpawnNewSword(lv, null, SwordSource.Merchant);
                if (ms.BaseValue == 640 && Math.Abs(ms.ValueMult - 1.0) < 1e-9 && eng.GetSwordValue(ms) == specialSwordValue[lv])
                    okLevels++;
                var eng2 = new ForgeEngine(new SystemRng(600 + lv));
                if (eng2.LoadFromJson(eng.SaveToJson()))
                {
                    var ms2 = eng2.State.Swords.Find(x => x.Id == ms.Id);
                    if (ms2 != null && eng2.GetSwordValue(ms2) == specialSwordValue[lv]) okRoundTrip++;
                }
            }
            Check(okLevels == 31, $"p0-2 merchant sword +0..+30 matches grades.json specialSwordValue ({okLevels}/31)");
            Check(okRoundTrip == 31, $"p0-2 merchant sword +0..+30 preserved after save/load round-trip ({okRoundTrip}/31)");

            var engBuy = new ForgeEngine(new SystemRng(777));
            engBuy.StartNewRun();
            engBuy.State.Day = 3;
            engBuy.State.Gold = 50000;
            engBuy.State.GhostMerchant.Active = true;
            engBuy.State.GhostMerchant.Offers.Add("merchant_sword");
            engBuy.State.GhostMerchant.Stock["merchant_sword"] = 1;
            bool boughtOk = engBuy.BuyGhostItemById("merchant_sword").Ok;
            var boughtSw = engBuy.State.Swords[engBuy.State.Swords.Count - 1];
            Check(boughtOk && engBuy.GetSwordValue(boughtSw) == 640 && boughtSw.BaseValue == 640 && Math.Abs(boughtSw.ValueMult - 1.0) < 1e-9,
                $"p0-2 BuyGhostItem(merchant_sword) spawns +0 sword worth 640G (actual={engBuy.GetSwordValue(boughtSw)}G)");
            // 3-format save migration checks: a88a76b old save, PR #9 (85e25e0) save, and v2 versioned save
            const string a88Save = "{\"day\":4,\"phase\":0,\"gold\":3000,\"dragonRage\":0,\"nextSwordId\":3,\"selectedSwordId\":1,\"vendingSwordCoins\":0,\"rerollsToday\":0,\"chaliceTributeToday\":0,\"giantSpineCharge\":0,\"giantSpineShields\":0,\"wireSheathUsedToday\":false,\"twinCountToday\":0,\"smithWillLeft\":2,\"pendingInheritLevel\":0,\"dragonDefeated\":false,\"endlessMode\":false,\"gameOver\":false,\"adRageForgiveUsedInRun\":false,\"relics\":[],\"starterRelics\":[],\"shopRelics\":[],\"swords\":[{\"id\":1,\"level\":0,\"baseValue\":640,\"greatMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":640,\"peakLevel\":0,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":21,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0},{\"id\":2,\"level\":8,\"baseValue\":640,\"greatMult\":1,\"strikes\":8,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"painBuff\":false,\"unyieldingUsed\":false,\"peakValue\":16403,\"peakLevel\":8,\"source\":1,\"lane\":255,\"familyBranch\":0,\"family\":20,\"onAltar\":false,\"inherited\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0}],\"items\":{\"dragon_scale\":0,\"regret_clock\":0,\"cool_stardust\":0},\"dragonsPardonUsed\":false,\"extraRelicSlots\":0,\"crystalBallCharges\":0,\"crystalBallReveal\":-1,\"crystalBallSig\":\"\",\"crystalBallSwordId\":0,\"frenziesEntered\":0,\"endlessTributesMet\":0,\"ghostActive\":false,\"ghostDisplaySlots\":4,\"ghostTicketBought\":false,\"ghostStock\":{},\"ghostOffers\":[],\"shopSeenToday\":{},\"unlockedRelics\":[],\"boss\":{\"active\":false,\"victory\":false,\"defeat\":false,\"hp\":0,\"maxHp\":0,\"playerHp\":0,\"playerMaxHp\":0,\"shield\":0,\"dragonAtkTimer\":0,\"timeLeft\":0,\"swordId\":0,\"ultCooldown\":0,\"slashes\":0,\"totalDamage\":0}}";
            var engA88 = new ForgeEngine(new SystemRng(801));
            bool a88Ok = engA88.LoadFromJson(a88Save);
            var a0 = engA88.State.Swords.Find(x => x.Id == 1);
            var a8 = engA88.State.Swords.Find(x => x.Id == 2);
            Check(a88Ok && a0 != null && engA88.GetSwordValue(a0) == 640 && a0.PeakValue == 640
                  && a8 != null && engA88.GetSwordValue(a8) == 16403 && a8.PeakValue == 16403,
                $"p0-2 save migration (a88a76b): +0=640G/peak=640G, +8=16403G/peak=16403G");

            const string pr9Save = "{\"day\":5,\"phase\":0,\"gold\":12000,\"dragonRage\":0,\"nextSwordId\":8,\"selectedSwordId\":1,\"vendingSwordCoins\":0,\"rerollsToday\":0,\"adRerollUsedToday\":false,\"adRescueUsedToday\":false,\"adRageForgiveUsedInRun\":false,\"chaliceTributeToday\":0,\"giantSpineCharge\":0,\"giantSpineShields\":0,\"wireSheathUsedToday\":false,\"twinCountToday\":0,\"wornVoucherRerollsLeft\":0,\"collectorsHookUsedToday\":0,\"extraSwordsTomorrow\":0,\"undertakerLedgerExtra\":0,\"dragonsPardonUsed\":false,\"ossuaryTicketDamage\":0,\"ossuaryTicketMaintain\":0,\"ossuaryTicketSuccess\":0,\"ossuaryTicketGreat\":0,\"fateKnifeRemoved\":0,\"merchantExtraOffers\":0,\"extraRelicSlots\":0,\"ghostTicketBought\":false,\"royalChangeCredit\":0,\"taxTallyCredits\":0,\"chrysalisDaysLeft\":0,\"twoFacedAltarBreak\":false,\"pendingTwoFacedForce\":false,\"crystalBallCharges\":0,\"crystalBallReveal\":-1,\"crystalBallSig\":\"\",\"crystalBallSwordId\":0,\"splitTwinMirrorCount\":0,\"lastRelicValueBonus\":0,\"smithWillLeft\":2,\"pendingInheritLevel\":0,\"pendingInheritPips\":0,\"pendingDawnBreakLevels\":0,\"pendingHungryMolar\":false,\"twinMoldUsedToday\":false,\"mirrorAnvilUsedRun\":false,\"dragonDefeated\":false,\"endlessMode\":false,\"gameOver\":false,\"relics\":[\"double_knot\"],\"starterRelics\":[\"black_knot\",\"worn_whetstone\",\"undertakers_chalice\"],\"shopRelics\":[],\"swords\":[{\"id\":1,\"level\":0,\"peakLevel\":0,\"baseValue\":320,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2.2999999999999998,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":736,\"onAltar\":false,\"inherited\":false,\"source\":0,\"lane\":2,\"familyBranch\":1,\"family\":0},{\"id\":2,\"level\":0,\"peakLevel\":0,\"baseValue\":320,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":320,\"onAltar\":false,\"inherited\":false,\"source\":0,\"lane\":0,\"familyBranch\":0,\"family\":0},{\"id\":3,\"level\":0,\"peakLevel\":0,\"baseValue\":320,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":1,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":320,\"onAltar\":false,\"inherited\":false,\"source\":0,\"lane\":1,\"familyBranch\":1,\"family\":0},{\"id\":4,\"level\":0,\"peakLevel\":0,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":1280,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":21},{\"id\":5,\"level\":8,\"peakLevel\":8,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":32805,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":0,\"family\":20},{\"id\":6,\"level\":0,\"peakLevel\":0,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2.2999999999999998,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":1472,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":22},{\"id\":7,\"level\":8,\"peakLevel\":8,\"baseValue\":640,\"flatBonusValue\":0,\"greatMult\":1,\"valueMult\":2.2999999999999998,\"strikes\":0,\"preheated\":false,\"preheatLeft\":0,\"frenzyPips\":0,\"damageStacks\":0,\"storedGreatLevels\":0,\"consecutiveSuccesses\":0,\"phoenixAshUsed\":false,\"unyieldingUsed\":false,\"hungryMolarBuff\":false,\"blindDieGreatBoost\":false,\"closedThirdEyeBoost\":false,\"heavyPaperweightBoost\":false,\"scorchedStacks\":0,\"consecutiveGreats\":0,\"consecutiveHolds\":0,\"consecutiveSame\":0,\"lastOutcome\":2,\"littleWindBellStored\":0,\"sealingStoneHoldCount\":0,\"bronzeCogSuccesses\":0,\"ceaselessSuccesses\":0,\"eternalSeedHolds\":0,\"eternalSeedShields\":0,\"firstStrikeDone\":false,\"boundIdolTriggered\":false,\"dopamineStacks\":0,\"dawnInheritBreakLevels\":0,\"boundIdolMask\":0,\"strikesResolved\":0,\"skipNextEternalSeedHold\":false,\"echoPending\":0,\"peakValue\":37726,\"onAltar\":false,\"inherited\":false,\"source\":1,\"lane\":255,\"familyBranch\":1,\"family\":21}],\"items\":{\"dragon_scale\":0,\"regret_clock\":0,\"cool_stardust\":0},\"stats\":{\"totalStrikes\":0,\"totalGreat\":0,\"totalShatters\":0,\"maxSwordLevel\":8,\"maxSwordValue\":32805,\"tributesMet\":0,\"frenziesEntered\":0,\"endlessTributesMet\":0},\"frenzy\":{\"active\":false,\"swordId\":0,\"timeLeft\":0,\"duration\":0,\"tookDamage\":false,\"strikesInFrenzy\":0},\"ghostActive\":false,\"ghostDisplaySlots\":4,\"ghostStock\":{},\"ghostOffers\":[],\"shopSeenToday\":{},\"unlockedRelics\":[],\"boss\":{\"active\":false,\"victory\":false,\"defeat\":false,\"hp\":0,\"maxHp\":0,\"playerHp\":0,\"playerMaxHp\":0,\"shield\":0,\"dragonAtkTimer\":0,\"timeLeft\":0,\"swordId\":0,\"ultCooldown\":0,\"slashes\":0,\"totalDamage\":0},\"pendingShatter\":null,\"prevStrikeSnapshot\":null}";
            var engPr9 = new ForgeEngine(new SystemRng(802));
            bool pr9Ok = engPr9.LoadFromJson(pr9Save);
            var ord = engPr9.State.Swords.Find(x => x.Id == 1);
            var m0 = engPr9.State.Swords.Find(x => x.Id == 4);
            var m8 = engPr9.State.Swords.Find(x => x.Id == 5);
            var m0dk = engPr9.State.Swords.Find(x => x.Id == 6);
            var m8dk = engPr9.State.Swords.Find(x => x.Id == 7);
            Check(pr9Ok
                  && ord != null && Math.Abs(ord.ValueMult - 2.3) < 1e-9 && engPr9.GetSwordValue(ord) == 736 && ord.PeakValue == 736
                  && m0 != null && Math.Abs(m0.ValueMult - 1.0) < 1e-9 && engPr9.GetSwordValue(m0) == 640 && m0.PeakValue == 640
                  && m8 != null && Math.Abs(m8.ValueMult - 1.0) < 1e-9 && engPr9.GetSwordValue(m8) == 16403 && m8.PeakValue == 16403
                  && m0dk != null && Math.Abs(m0dk.ValueMult - 1.15) < 1e-9 && engPr9.GetSwordValue(m0dk) == 736 && m0dk.PeakValue == 736
                  && m8dk != null && Math.Abs(m8dk.ValueMult - 1.15) < 1e-9 && engPr9.GetSwordValue(m8dk) == 18863 && m8dk.PeakValue == 18863,
                "p0-2 save migration (PR #9 85e25e0): +0/+8 merchant (with & without double_knot) & peakValue halved cleanly; ordinary ValueMult=2.3 untouched");

            var mStacked = engPr9.SpawnNewSword(8, null, SwordSource.Merchant);
            mStacked.ValueMult = 2.3;
            mStacked.PeakValue = engPr9.GetSwordValue(mStacked);
            string v2Json = engPr9.SaveToJson();
            var engV2 = new ForgeEngine(new SystemRng(803));
            bool v2Ok = v2Json.Contains("\"saveVersion\":2") && engV2.LoadFromJson(v2Json);
            var v2m0 = engV2.State.Swords.Find(x => x.Id == 4);
            var v2m8 = engV2.State.Swords.Find(x => x.Id == 5);
            var v2m8dk = engV2.State.Swords.Find(x => x.Id == 7);
            var v2st = engV2.State.Swords.Find(x => x.Id == mStacked.Id);
            Check(v2Ok
                  && v2m0 != null && engV2.GetSwordValue(v2m0) == 640 && v2m0.PeakValue == 640
                  && v2m8 != null && engV2.GetSwordValue(v2m8) == 16403 && v2m8.PeakValue == 16403
                  && v2m8dk != null && engV2.GetSwordValue(v2m8dk) == 18863 && v2m8dk.PeakValue == 18863
                  && v2st != null && Math.Abs(v2st.ValueMult - 2.3) < 1e-9 && engV2.GetSwordValue(v2st) == 37726 && v2st.PeakValue == 37726,
                "p0-2 save migration (v2 saveVersion=2): +0/+8 merchant & relic-stacked ValueMult=2.3 preserved without re-halving");
        }

        [MenuItem("ForgeTax/Run P1 Anvil Horn & Base Geometry Probe")]
        public static void RunP1AnvilProbeCli()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            _pass = _fail = 0;
            Log.Length = 0;
            RunP1AnvilGeometryProbe();
            string summary = $"[P1 Anvil Probe] SUMMARY: {_pass} passed, {_fail} failed";
            Log.AppendLine(summary);
            Debug.Log(summary);
            string outDir = ResolveProbeOutDir();
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "p1_anvil_probe.log"), Log.ToString());
            if (_fail > 0) throw new Exception(summary);
        }

        private static void RunP1AnvilGeometryProbe()
        {
            GameObject anvilRoot = GameObject.Find("Anvil");
            Check(anvilRoot != null, "p1-anvil: Anvil root exists in WorkshopMain");
            if (anvilRoot == null) return;

            MeshFilter bodyMf = null, stumpMf = null, bandsMf = null;
            foreach (var mf in anvilRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string n = mf.gameObject.name.ToLowerInvariant();
                if (n == "anvil_body") bodyMf = mf;
                else if (n == "stump") stumpMf = mf;
                else if (n == "stump_bands") bandsMf = mf;
            }
            Check(bodyMf != null && stumpMf != null && bandsMf != null,
                $"p1-anvil: Anvil.obj submeshes present (body={bodyMf != null}, stump={stumpMf != null}, bands={bandsMf != null})");

            if (bodyMf != null)
            {
                var verts = bodyMf.sharedMesh.vertices;
                float minX = float.MaxValue, maxX = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 wp = bodyMf.transform.TransformPoint(verts[i]);
                    float lx = wp.x - anvilRoot.transform.position.x;
                    if (wp.y >= 0.80f)
                    {
                        if (lx < minX) minX = lx;
                        if (lx > maxX) maxX = lx;
                    }
                }
                Check(maxX > 0.85f && maxX > Math.Abs(minX) + 0.15f,
                    $"p1-anvil: horn points RIGHT (+X) relative to player view (minX={minX:F3}, maxX={maxX:F3})");
            }

            int CheckWinding(MeshFilter mf, string label)
            {
                if (mf == null || mf.sharedMesh == null) return -1;
                var m = mf.sharedMesh;
                var vs = m.vertices;
                var ns = m.normals;
                var tris = m.triangles;
                int inverted = 0;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    Vector3 a = vs[tris[i]], b = vs[tris[i + 1]], c = vs[tris[i + 2]];
                    Vector3 gn = Vector3.Cross(b - a, c - a);
                    if (gn.sqrMagnitude < 1e-12f) continue;
                    Vector3 vn = ns[tris[i]];
                    if (Vector3.Dot(gn, vn) < 0f) inverted++;
                }
                Check(inverted == 0, $"p1-anvil: {label} has 0 inverted triangles (inverted={inverted}, total={tris.Length / 3})");
                return inverted;
            }

            CheckWinding(stumpMf, "stump");
            CheckWinding(bandsMf, "stump_bands");
            CheckWinding(bodyMf, "anvil_body");
        }

        [MenuItem("ForgeTax/Run P1 No-Ad Off-WeChat & WX Leak Probe")]
        public static void RunP1NoAdProbeCli()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            _pass = _fail = 0;
            Log.Length = 0;
            RunP1NoAdAndWxLeakProbe();
            string summary = $"[P1 No-Ad Probe] SUMMARY: {_pass} passed, {_fail} failed";
            Log.AppendLine(summary);
            Debug.Log(summary);
            string outDir = ResolveProbeOutDir();
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "p1_noad_probe.log"), Log.ToString());
            if (_fail > 0) throw new Exception(summary);
        }

        private static void RunP1NoAdAndWxLeakProbe()
        {
            // (a) Off-WeChat platform flags & ad service
            Check(!PlatformFeatureFlags.UsesWeChatRewardedAds, "p1-noad: UsesWeChatRewardedAds is false in Editor/non-WeChat");
            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>();
            var adSvc = UnityEngine.Object.FindObjectOfType<WeChatAdService>();
            Check(ctrl != null && hud != null && adSvc != null, "p1-noad: scene has ForgeGameController, MinimalHudController, WeChatAdService");
            if (ctrl == null || hud == null || adSvc == null) return;

            Check(!adSvc.IsSupported, "p1-noad: WeChatAdService.IsSupported is false off-WeChat");
            Check(!ctrl.CanUseRewardedAds, "p1-noad: ForgeGameController.CanUseRewardedAds is false off-WeChat");

            // WeChatAdService.ShowRewardedVideo must NOT grant reward off-WeChat
            bool mockRewarded = false;
            string mockErr = null;
            adSvc.ShowRewardedVideo(AdPlacement.ForgiveDragonRage, () => mockRewarded = true, err => mockErr = err);
            Check(!mockRewarded && !string.IsNullOrEmpty(mockErr), $"p1-noad: ShowRewardedVideo rejects off-WeChat (rewarded={mockRewarded}, err={mockErr})");

            // (b) Game-over & Altar UI show no ad button off-WeChat; ad handlers grant nothing (even with adService == null)
            var eng = new ForgeEngine(new SystemRng(2027));
            eng.StartNewRun();
            eng.State.DragonRage = 3;
            eng.State.GameOver = true;
            eng.State.Phase = GamePhase.GameOver;
            eng.State.AdRageForgiveUsedInRun = false;
            typeof(ForgeGameController).GetProperty("Engine").SetValue(ctrl, eng);
            hud.Bind(ctrl);
            hud.Refresh(eng, WorkshopStation.DragonAltarAndBell );

            string primaryLabel = hud.endRunPrimaryLabel != null ? hud.endRunPrimaryLabel.text : "";
            Check(primaryLabel == "重新开始" && !primaryLabel.Contains("广告") && !primaryLabel.Contains("复活"),
                $"p1-noad: GameOver primary button is '重新开始' with no ad-revive text (actual='{primaryLabel}')");

            bool altarHasAdBtn = hud.tertiaryActionButton != null && hud.tertiaryActionButton.gameObject.activeSelf
                                 && hud.tertiaryActionLabel != null && hud.tertiaryActionLabel.text.Contains("广告");
            Check(!altarHasAdBtn, "p1-noad: Dragon Altar does not show 消怒广告 button off-WeChat");

            // Vending machine popup must hide the 「广告免费刷新」 button off-WeChat
            var vendingOverlay = RelicPanelOverlay.EnsureOn(hud);
            vendingOverlay.Bind(ctrl);
            eng.State.AdRerollUsedToday = false;
            vendingOverlay.ShowVendingShowcase();
            var adRefreshField = typeof(RelicPanelOverlay).GetField("_adRefreshBtn", BindingFlags.Instance | BindingFlags.NonPublic);
            var adRefreshBtn = adRefreshField != null ? adRefreshField.GetValue(vendingOverlay) as UnityEngine.UI.Button : null;
            bool vendingAdBtnVisible = adRefreshBtn != null && adRefreshBtn.gameObject.activeSelf;
            Check(adRefreshBtn != null && !vendingAdBtnVisible,
                $"p1-noad: Vending popup hides 广告免费刷新 button off-WeChat (exists={adRefreshBtn != null}, activeSelf={vendingAdBtnVisible})");
            vendingOverlay.Close();

            // Calling ad handlers grants NO reward (both with adService and with adService == null)
            ctrl.OnForgiveRageWithAdClicked();
            Check(eng.State.DragonRage == 3 && eng.State.GameOver && !eng.State.AdRageForgiveUsedInRun,
                "p1-noad: OnForgiveRageWithAdClicked grants no reward off-WeChat");
            var prevAdSvc = ctrl.adService;
            ctrl.adService = null;
            ctrl.OnForgiveRageWithAdClicked();
            ctrl.OnFreeAdRerollClicked();
            ctrl.adService = prevAdSvc;
            Check(eng.State.DragonRage == 3 && eng.State.GameOver && !eng.State.AdRageForgiveUsedInRun && !eng.State.AdRerollUsedToday,
                "p1-noad: ad handlers grant no reward off-WeChat even when adService == null");

            // (c) Two-part WXTouchInputOverride acceptance:
            //     (c1) Source scene WorkshopMain.unity has WXTouchInputOverride attached on EventSystem (disabled in Editor to avoid teardown leak)
            //     (c2) Build-time WeChatTouchSceneProcessor enables WXTouchInputOverride for WebGL/WeChat builds
            var es = UnityEngine.Object.FindObjectOfType<EventSystem>();
            var wxTouch = es != null ? es.GetComponent<WXTouchInputOverride>() : null;
            Check(es != null && wxTouch != null && !wxTouch.enabled,
                $"p1-noad: source scene EventSystem has WXTouchInputOverride attached & disabled in Editor (present={wxTouch != null}, enabled={wxTouch != null && wxTouch.enabled})");

            int enabledByProcessor = WeChatTouchSceneProcessor.EnableWxTouchInputOverrideInScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), requireOnEventSystem: true);
            Check(enabledByProcessor >= 1 && wxTouch != null && wxTouch.enabled,
                $"p1-noad: WeChatTouchSceneProcessor enables WXTouchInputOverride for WebGL build (enabledCount={enabledByProcessor}, enabled={wxTouch != null && wxTouch.enabled})");

            int errorCount = 0;
            void OnLog(string cond, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || cond.Contains("Some objects were not cleaned up") || cond.Contains("WXSDKManagerHandler"))
                    errorCount++;
            }
            Application.logMessageReceived += OnLog;
            try
            {
                for (int r = 0; r < 3; r++)
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
            var wxHandlers = Resources.FindObjectsOfTypeAll<GameObject>();
            int leakedHandlers = 0;
            foreach (var go in wxHandlers)
            {
                if (go != null && go.name == "WXSDKManagerHandler") leakedHandlers++;
            }
            Check(leakedHandlers == 0, $"p1-noad: 3 consecutive scene reloads leave 0 WXSDKManagerHandler objects (actual={leakedHandlers})");
            Check(errorCount == 0, $"p1-noad: 3 consecutive scene reloads emit 0 errors/WX leak logs (actual={errorCount})");
        }

        private static void Finish()
        {
            string summary = $"[Probe] SUMMARY: {_pass} passed, {_fail} failed";
            Log.AppendLine(summary);
            Debug.Log(summary);
            string probeOutDir = ResolveProbeOutDir(); Directory.CreateDirectory(probeOutDir);
            string probeLogPath = Path.Combine(probeOutDir, "v20_gameplay_probe.log");
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-probeOut", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    string p = args[i + 1];
                    if (Path.HasExtension(p))
                    {
                        // A file-style -probeOut names the gameplay log; artifacts stay in its directory.
                        probeLogPath = Path.Combine(probeOutDir, Path.GetFileName(p));
                    }
                    break;
                }
            }
            File.WriteAllText(probeLogPath, Log.ToString());
            if (_fail > 0) throw new Exception(summary);
        }
    }
}
#endif
