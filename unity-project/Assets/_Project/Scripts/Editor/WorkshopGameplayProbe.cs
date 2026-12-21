#if UNITY_EDITOR
using System.Collections.Generic;
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using ForgeTax.Core;
using ForgeTax.UI;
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

            var yawField = typeof(WorkshopCameraRig).GetField("_yaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            float yaw0 = (float)yawField.GetValue(rig);
            look.ExternalPointerDown(10, new Vector2(900f, 360f));
            look.ExternalDrag(10, new Vector2(980f, 360f));
            look.ExternalPointerUp(10, new Vector2(980f, 360f));
            float yaw1 = (float)yawField.GetValue(rig);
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
            Check(hud.relicInspectCard != null && hud.relicInspectCard.activeSelf, "Starter relic 2D inspect card visible");
            hud.relicInspectTakeButton.onClick.Invoke();
            Check(engine.State.Relics.Count == 1 && !ctrl.NeedsStarterRelicChoice(),
                $"Starter relic picked (relics={engine.State.Relics.Count})");
            Check(hud.starterHintBannerText != null && hud.starterHintBannerText.text.Contains("剑架"),
                $"Top guidance points to Sword Rack (text='{hud.starterHintBannerText?.text}')");

            // ---------------- 4. Walk to Sword Rack -> 拿起铁剑 ----------------
            var rackWi = GameObject.Find("Station_SwordRack")?.GetComponent<WorkshopInteractable>();
            Check(rackWi != null, "Station_SwordRack interactable present");
            ctrl.SetContextualTargetsForTest(rackWi, rackWi);
            Check(hud.primaryActionLabel != null && hud.primaryActionLabel.text == "拿起铁剑",
                $"SwordRack primary button is '拿起铁剑' (actual='{hud.primaryActionLabel?.text}')");
            hud.primaryActionButton.onClick.Invoke();
            Check(ctrl.SwordLocation == SwordCarryLocation.InPlayerHand,
                $"After SwordRack pickup: SwordLocation == InPlayerHand (actual={ctrl.SwordLocation})");
            Check(ctrl.HeldSwordVisual != null && ctrl.HeldSwordVisual.IsVisible,
                "FirstPersonHeldSword is VISIBLE in player's right hand");
            Check(hud.starterHintBannerText != null && hud.starterHintBannerText.text.Contains("铁砧"),
                $"Top guidance points to Anvil (text='{hud.starterHintBannerText?.text}')");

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
            Check(hud.primaryActionLabel.text == "挥锤锻造" && hud.secondaryActionLabel.text == "拿起铁剑",
                $"Anvil buttons are '挥锤锻造' + '拿起铁剑' (primary='{hud.primaryActionLabel.text}', secondary='{hud.secondaryActionLabel.text}')");
            Check(hud.aimPromptRoot != null && hud.aimPromptRoot.activeSelf && hud.aimPromptText.text == "工坊铁砧 · 挥锤锻造",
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
            Check(hud.primaryActionLabel.text == "放上祭坛",
                $"Altar primary button while holding sword is '放上祭坛' (actual='{hud.primaryActionLabel.text}')");
            hud.primaryActionButton.onClick.Invoke();
            Check(ctrl.SwordLocation == SwordCarryLocation.OnDragonAltar && engine.GetSelectedSword().OnAltar,
                $"Sword placed on Dragon Altar (loc={ctrl.SwordLocation}, onAltar={engine.GetSelectedSword().OnAltar})");
            Check(!ctrl.HeldSwordVisual.IsVisible, "Hands empty after placing sword on Dragon Altar");

            ctrl.SetContextualTargetsForTest(bellWi, bellWi);
            Check(hud.primaryActionLabel.text == "敲响纳贡钟" && hud.secondaryActionLabel.text == "拿起铁剑",
                $"Bell buttons are '敲响纳贡钟' + '拿起铁剑' (p='{hud.primaryActionLabel.text}', s='{hud.secondaryActionLabel.text}')");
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
            Check(hud.primaryActionLabel.text == "投入实体剑",
                $"VendingInsert button while holding sword is '投入实体剑' (actual='{hud.primaryActionLabel.text}')");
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
            Check(!string.IsNullOrEmpty(hud.CurrentHoverPromptText) && hud.CurrentHoverPromptText.Contains("工坊铁砧"),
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
            Check(Vector3.Distance(camRig.transform.position, camRig.SpawnPosition) < 0.05f && Mathf.Abs(Mathf.DeltaAngle(camRig.Yaw, 290f)) < 2f,
                $"In-run Restart reset player position & camera yaw facing Step 1 (pos={camRig.transform.position}, yaw={camRig.Yaw:0.0})");
            Check(hud.toastText != null && hud.toastText.gameObject.activeSelf && hud.toastText.text.Contains("已重新开始第 1 天"),
                $"Restart shows visual Toast confirmation (actual='{hud.toastText?.text}')");

            // ---------------- 13. v21 Day 1 5-Step Onboarding Progression (Steps 1 -> 2 -> 3 -> 4 -> 5 -> Done) ----------------
            Check(hud.GetDay1OnboardingStep(engine) == 1 && hud.starterHintBannerText.text.StartsWith("[1/5]"),
                $"Onboarding Step 1 active after restart (step={hud.GetDay1OnboardingStep(engine)}, text='{hud.starterHintBannerText.text}')");
            Check(hoverCtrl.IsBeaconVisible, "Warm-gold pulsing diamond beacon visible on Day 1 Step 1");

            // Step 1 -> 2: pick starter relic
            ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            Check(hud.GetDay1OnboardingStep(engine) == 2 && hud.starterHintBannerText.text.StartsWith("[2/5]"),
                $"Onboarding Step 2 active after starter relic (step={hud.GetDay1OnboardingStep(engine)}, text='{hud.starterHintBannerText.text}')");

            // Step 2 -> 3: pick up sword from rack
            ctrl.SetContextualTargetsForTest(rackWi, rackWi);
            hud.primaryActionButton.onClick.Invoke();
            Check(hud.GetDay1OnboardingStep(engine) == 3 && hud.starterHintBannerText.text.StartsWith("[3/5]"),
                $"Onboarding Step 3 active after picking up sword (step={hud.GetDay1OnboardingStep(engine)}, text='{hud.starterHintBannerText.text}')");

            // Step 3 -> 4: place sword on anvil
            ctrl.SetContextualTargetsForTest(anvilWi, anvilWi);
            hud.primaryActionButton.onClick.Invoke();
            Check(hud.GetDay1OnboardingStep(engine) == 4 && hud.starterHintBannerText.text.StartsWith("[4/5]"),
                $"Onboarding Step 4 active after placing sword on anvil (step={hud.GetDay1OnboardingStep(engine)}, text='{hud.starterHintBannerText.text}')");

            // Forge 1 strike & pick up sword -> Step 5
            ctrl.ExecuteSingleForgeStrike();
            ctrl.OnPickUpSwordFromAnvil();
            Check(hud.GetDay1OnboardingStep(engine) == 5 && hud.starterHintBannerText.text.StartsWith("[5/5]"),
                $"Onboarding Step 5 active after forging & picking up sword (step={hud.GetDay1OnboardingStep(engine)}, text='{hud.starterHintBannerText.text}')");

            // Place on Dragon Altar & ring bell -> Day 2, onboarding complete (Step 0) & beacon hidden
            ctrl.OnPlaceSwordOnAltar();
            ctrl.OnRingBellClicked();
            Check(engine.State.Day == 2 && hud.GetDay1OnboardingStep(engine) == 0 && !hoverCtrl.IsBeaconVisible,
                $"Day 1 tribute completes onboarding and hides beacon (day={engine.State.Day}, step={hud.GetDay1OnboardingStep(engine)}, beacon={hoverCtrl.IsBeaconVisible})");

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

            hudCanvas.renderMode = rm; hudCanvas.worldCamera = wc;
            Finish();
        }

        [MenuItem("ForgeTax/Capture v21 20:9 Verification Shots")]
        public static void CaptureV21Shots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            const int W = 1600;
            const int H = 720;
            const string shotDir = "/workspace/forge-fix-round/v21_shots";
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
            const string shotDir = "/workspace/forge-fix-round/v22_shots";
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

        private static void Finish()
        {
            string summary = $"[Probe] SUMMARY: {_pass} passed, {_fail} failed";
            Log.AppendLine(summary);
            Debug.Log(summary);
            Directory.CreateDirectory("/workspace/forge-fix-round");
            File.WriteAllText("/workspace/forge-fix-round/v20_gameplay_probe.log", Log.ToString());
            if (_fail > 0) throw new Exception(summary);
        }
    }
}
#endif
