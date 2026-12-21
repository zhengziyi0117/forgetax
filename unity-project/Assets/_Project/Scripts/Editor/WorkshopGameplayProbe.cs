#if UNITY_EDITOR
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
            Check(hud.aimPromptRoot == null || !hud.aimPromptRoot.activeSelf,
                "No 3D floating aimPrompt banner slicing across the anvil sword");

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

            hudCanvas.renderMode = rm; hudCanvas.worldCamera = wc;
            Finish();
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
