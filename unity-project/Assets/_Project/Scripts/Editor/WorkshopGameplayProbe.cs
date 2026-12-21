#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    /// <summary>v19 P0-2: automated end-to-end mobile gameplay & touch loop probe (edit-mode, real scene objects).</summary>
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

        private static void Info(string s) { Log.AppendLine("[Probe] INFO " + s); Debug.Log("[Probe] INFO " + s); }

        private static T Field<T>(object o, string name)
        {
            var f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            return (T)f.GetValue(o);
        }

        [MenuItem("ForgeTax/Run Mobile Gameplay Loop Probe (v19 P0-2)")]
        public static void RunProbe()
        {
            _pass = _fail = 0; Log.Length = 0;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            var rig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            var joy = UnityEngine.Object.FindObjectOfType<MobileVirtualJoystick>(true);
            var zone = UnityEngine.Object.FindObjectOfType<FloatingJoystickZone>(true);
            var look = UnityEngine.Object.FindObjectOfType<TouchLookPad>(true);
            var table = UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>(true);
            Camera cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            Check(ctrl != null && rig != null && hud != null && joy != null && look != null && table != null && cam != null,
                $"scene refs ctrl={ctrl} rig={rig} hud={hud} joy={joy} zone={zone} look={look} table={table} cam={cam}");
            if (ctrl == null || rig == null) { Finish(); return; }

            // Fresh engine (avoid persisted save state)
            var engine = new ForgeEngine();
            engine.StartNewRun();
            typeof(ForgeGameController).GetProperty("Engine").SetValue(ctrl, engine);
            hud.Bind(ctrl);
            table.Refresh(engine);
            hud.Refresh(engine, WorkshopStation.AnvilAndProbBoard);
            Info($"day1 starter choices = {string.Join(",", engine.State.StarterRelicChoices)}");

            // ---------------- 1. Joystick 4-way + floating zone ----------------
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
            Func<int, Vector2, Vector2> sample = (id, pt) => { joy.ResetStick(); joy.ExternalPointerDown(id, pt); Vector2 v = joy.Value; joy.ExternalPointerUp(id); return v; };
            Vector2 vL = sample(1, c + new Vector2(-hw * 0.85f, 0)), vR = sample(1, c + new Vector2(hw * 0.85f, 0));
            Vector2 vU = sample(1, c + new Vector2(0, hh * 0.85f)), vD = sample(1, c + new Vector2(0, -hh * 0.85f));
            Check(vL.x < -0.9f && vR.x > 0.9f && vU.y > 0.9f && vD.y < -0.9f && !joy.IsActive && joy.Value == Vector2.zero,
                $"joystick 4-way L={vL} R={vR} U={vU} D={vD}; released value={joy.Value} active={joy.IsActive}");

            if (zone != null)
            {
                Vector2 rest = bg.anchoredPosition;
                Vector2 touch = c + new Vector2(hw * 2.0f, hh * 1.2f);
                var ped = new PointerEventData(EventSystem.current) { pointerId = 7, position = touch };
                zone.OnPointerDown(ped);
                bg.GetWorldCorners(corners);
                Vector2 snapped = (corners[0] + corners[2]) * 0.5f;
                bool floating = joy.IsFloating;
                ped.position = snapped + new Vector2(0, hh * 0.85f); zone.OnDrag(ped);
                Vector2 fUp = joy.Value;
                ped.position = snapped + new Vector2(-hw * 0.85f, 0); zone.OnDrag(ped);
                Vector2 fLeft = joy.Value;
                zone.OnPointerUp(ped);
                Check((snapped - touch).magnitude < 3f && floating && fUp.y > 0.9f && fLeft.x < -0.9f && !joy.IsActive && joy.Value == Vector2.zero && (bg.anchoredPosition - rest).magnitude < 0.5f && !joy.IsFloating,
                    $"floating left-half zone snap={(snapped - touch).magnitude:F2}px floating={floating} up={fUp} left={fLeft} afterRelease active={joy.IsActive} value={joy.Value} backToRest={(bg.anchoredPosition - rest).magnitude:F2}px");
            }
            else Check(false, "FloatingJoystickZone missing");

            // ---------------- 2. Right-half look pad ----------------
            {
                Vector2 accum = Vector2.zero;
                Action<Vector2> h = d => accum += d;
                look.OnLookDelta += h;
                Vector2 start = new Vector2(1200, 360);
                look.ExternalPointerDown(9, start);
                look.ExternalDrag(9, start + new Vector2(60, 0));
                look.ExternalDrag(9, start + new Vector2(60, 30));
                look.ExternalPointerUp(9, start + new Vector2(60, 30));
                look.OnLookDelta -= h;
                float yaw0 = Field<float>(rig, "_yaw");
                rig.AddLookDelta(new Vector2(60, 30));
                float yaw1 = Field<float>(rig, "_yaw");
                rig.AddLookDelta(new Vector2(-60, -30));
                Check(Mathf.Abs(accum.x - 60f) < 0.01f && Mathf.Abs(accum.y - 30f) < 0.01f && Mathf.Abs(Mathf.DeltaAngle(yaw0, yaw1)) > 5f,
                    $"TouchLookPad drag emits delta={accum}; rig yaw {yaw0:F1}->{yaw1:F1}");
            }
            hudCanvas.renderMode = rm; hudCanvas.worldCamera = wc;

            // ---------------- 3. Walk simulation (rig movement + clamp) ----------------
            float minX = Field<float>(rig, "_minX"), maxX = Field<float>(rig, "_maxX"), minZ = Field<float>(rig, "_minZ"), maxZ = Field<float>(rig, "_maxZ");
            float speed = Field<float>(rig, "_moveSpeed");
            var clampMi = typeof(WorkshopCameraRig).GetMethod("ClampToWorkshop", BindingFlags.NonPublic | BindingFlags.Instance);
            Vector3 spawn = rig.transform.position;
            Info($"walkable bounds x[{minX},{maxX}] z[{minZ},{maxZ}] speed={speed} spawn={spawn}");

            Vector3 Walk(Vector3 from, float yaw, Vector2 input, float seconds)
            {
                float yr = yaw * Mathf.Deg2Rad;
                Vector3 fwd = new Vector3(Mathf.Sin(yr), 0, Mathf.Cos(yr));
                Vector3 right = new Vector3(Mathf.Cos(yr), 0, -Mathf.Sin(yr));
                Vector3 p = from;
                int steps = Mathf.CeilToInt(seconds / 0.02f);
                for (int i = 0; i < steps; i++)
                {
                    Vector3 mv = (fwd * input.y + right * input.x) * (speed * 0.02f);
                    Vector3 np = p + mv; np.y = spawn.y;
                    p = (Vector3)clampMi.Invoke(rig, new object[] { np });
                }
                return p;
            }

            // ---------------- 4. Station inventory ----------------
            var all = UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>(true);
            var byKind = new Dictionary<InteractableKind, List<WorkshopInteractable>>();
            foreach (var wi in all)
            {
                if (!byKind.ContainsKey(wi.kind)) byKind[wi.kind] = new List<WorkshopInteractable>();
                byKind[wi.kind].Add(wi);
                var cols = wi.GetComponentsInChildren<Collider>(true);
                int enabledCols = 0; foreach (var cc in cols) if (cc.enabled && cc.gameObject.activeInHierarchy) enabledCols++;
                Info($"interactable {wi.name} kind={wi.kind} slot={wi.slotIndex} pos={wi.transform.position} active={wi.gameObject.activeInHierarchy} colliders={cols.Length} enabled={enabledCols}");
            }
            foreach (InteractableKind k in Enum.GetValues(typeof(InteractableKind)))
            {
                bool has = byKind.ContainsKey(k) && byKind[k].Count > 0;
                bool colOk = has;
                if (has) foreach (var wi in byKind[k]) { bool any = false; foreach (var cc in wi.GetComponentsInChildren<Collider>(true)) if (cc.enabled) any = true; if (!any) colOk = false; }
                Check(colOk, $"station kind {k} present with enabled collider (count={(has ? byKind[k].Count : 0)})");
            }
            foreach (string hit in new[] { "Anvil_InteractHit", "Furnace_InteractHit", "VendingInsert_InteractHit", "GhostMerchant_InteractHit" })
            {
                var g = GameObject.Find(hit);
                var bc = g != null ? g.GetComponent<Collider>() : null;
                Check(bc != null && bc.enabled, $"{hit} exists & enabled bounds={(bc != null ? bc.bounds.ToString() : "none")}");
            }

            // Reachability: nearest walkable point (grid) to each station kind, XZ distance vs proximity radius
            float radius = ctrl.proximityInteractRadius;
            Func<InteractableKind, Tuple<float, Vector3, WorkshopInteractable>> nearest = kind =>
            {
                float best = float.MaxValue; Vector3 bp = Vector3.zero; WorkshopInteractable bw = null;
                if (!byKind.ContainsKey(kind)) return Tuple.Create(best, bp, bw);
                for (float x = minX; x <= maxX + 1e-3f; x += 0.05f)
                    for (float z = minZ; z <= maxZ + 1e-3f; z += 0.05f)
                    {
                        Vector3 p = (Vector3)clampMi.Invoke(rig, new object[] { new Vector3(x, spawn.y, z) });
                        if (Mathf.Abs(p.x - x) > 1e-3f || Mathf.Abs(p.z - z) > 1e-3f) continue; // pushed out by obstacle
                        foreach (var wi in byKind[kind])
                        {
                            if (!wi.gameObject.activeInHierarchy) continue;
                            float dx = wi.transform.position.x - p.x, dz = wi.transform.position.z - p.z;
                            float d = Mathf.Sqrt(dx * dx + dz * dz);
                            if (d < best) { best = d; bp = p; bw = wi; }
                        }
                    }
                return Tuple.Create(best, bp, bw);
            };

            var standPoints = new Dictionary<InteractableKind, Vector3>();
            foreach (var k in new[] { InteractableKind.StarterRelic, InteractableKind.Anvil, InteractableKind.Furnace, InteractableKind.VendingInsert, InteractableKind.VendingSlot, InteractableKind.GhostMerchant, InteractableKind.DragonAltar, InteractableKind.TributeBell, InteractableKind.SwordRack })
            {
                var t = nearest(k);
                standPoints[k] = t.Item2;
                Check(t.Item3 != null && t.Item1 <= radius, $"reach {k}: nearest walkable stand {t.Item2} -> {t.Item3?.name} dist={t.Item1:F2}m (radius {radius})");
                if (t.Item3 != null)
                {
                    // Walk from spawn toward the stand point using joystick-like input (forward only + yaw), ensure we can get within radius
                    Vector3 p = spawn;
                    Vector3 goal = t.Item2;
                    for (int iter = 0; iter < 400; iter++)
                    {
                        Vector3 d = goal - p; d.y = 0;
                        if (d.magnitude < 0.03f) break;
                        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                        p = Walk(p, yaw, new Vector2(0, 1), 0.02f);
                    }
                    Vector3 dd = t.Item3.transform.position - p;
                    float dist = new Vector2(dd.x, dd.z).magnitude;
                    Check(dist <= radius, $"walk from spawn to {k} stand: arrived {p}, dist to station={dist:F2}m");
                }
            }

            // Aim raycast from stand point toward station collider
            Action<InteractableKind, string> aimCheck = (k, label) =>
            {
                if (!byKind.ContainsKey(k)) { Check(false, $"aim {label}: none"); return; }
                Vector3 stand = standPoints[k];
                WorkshopInteractable target = null; float bd = float.MaxValue;
                foreach (var wi in byKind[k]) { if (wi == null || !wi.gameObject.activeInHierarchy) continue; float d = Vector3.Distance(wi.transform.position, stand); if (d < bd) { bd = d; target = wi; } }
                if (target == null) { Check(false, "aim " + label + ": no active interactable"); return; }
                var col = target.GetComponentInChildren<Collider>();
                Vector3 aimPt = col != null ? col.bounds.center : target.transform.position;
                Vector3 origin = new Vector3(stand.x, spawn.y, stand.z);
                Vector3 dir = (aimPt - origin).normalized;
                var hits = Physics.RaycastAll(origin, dir, 12f);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                WorkshopInteractable firstWi = null; string firstName = "none";
                foreach (var h in hits) { firstName = h.collider.name; firstWi = h.collider.GetComponentInParent<WorkshopInteractable>(); break; }
                bool hitTarget = false, firstIsTarget = false; string blockers = "";
                { var w0 = hits.Length > 0 ? hits[0].collider.GetComponentInParent<WorkshopInteractable>() : null; firstIsTarget = w0 != null && w0.kind == k; }
                foreach (var h in hits)
                {
                    var w = h.collider.GetComponentInParent<WorkshopInteractable>();
                    if (w != null && w.kind == k) { hitTarget = true; break; }
                    blockers += h.collider.name + " ";
                }
                Check(hitTarget && firstIsTarget, $"aim ray {label} from {origin} -> first hit '{firstName}' (wi={firstWi?.kind}); target reached={hitTarget}; in front: {blockers}");
            };

            // ---------------- 5. Starter relic selection ----------------
            table.Refresh(engine);
            Physics.SyncTransforms();
            aimCheck(InteractableKind.StarterRelic, "StarterRelic");
            // relic seating check
            for (int i = 0; i < 3; i++)
            {
                Transform anchor = table.floatingCrystals[i];
                Transform ped = anchor.parent;
                Transform pad = ped.Find("StarterRelicPad_" + i);
                bool any = false; Bounds b = new Bounds();
                foreach (var r in anchor.GetComponentsInChildren<Renderer>(true)) { if (!r.enabled) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                float padTop = pad != null ? pad.GetComponent<Renderer>().bounds.max.y : float.NaN;
                float gap = b.min.y - padTop;
                Check(pad != null && any && Mathf.Abs(gap - 0.002f) < 0.0015f, $"relic slot {i} id={table.GetRelicIdForSlot(i)} padTop={padTop:F4} meshMinY={b.min.y:F4} gap={gap:F4}m padSize={(pad != null ? pad.GetComponent<Renderer>().bounds.size.ToString() : "-")}");
                var plaque = ped.Find("RelicPlaque_" + i);
                Check(plaque == null || !plaque.gameObject.activeInHierarchy, $"relic slot {i} name plaque hidden");
            }
            Check(table.tableSignRoot == null || !table.tableSignRoot.activeInHierarchy, "shelf front sign hidden");
            var relicWi = table.interactables[1];
            hud.SetContextualTarget(relicWi, relicWi, engine);
            Canvas.ForceUpdateCanvases();
            Check(hud.relicInspectCard != null && hud.relicInspectCard.activeSelf, "2D relic inspect card opens when aiming starter relic");
            Check(hud.starterHintBanner == null || !hud.starterHintBanner.activeSelf, "top banner hidden while relic inspect card open");
            Check(hud.relicInspectTakeButton != null && hud.relicInspectTakeButton.gameObject.activeInHierarchy, "inspect card 拿取遗物 button present");
            int relicsBefore = engine.State.Relics.Count;
            if (hud.relicInspectTakeButton != null) hud.relicInspectTakeButton.onClick.Invoke();
            Check(engine.State.StarterRelicChoices.Count == 0 && engine.State.Relics.Count == relicsBefore + 1,
                $"拿取遗物 -> starter choices={engine.State.StarterRelicChoices.Count} relics {relicsBefore}->{engine.State.Relics.Count} ({string.Join(",", engine.State.Relics)})");
            table.Refresh(engine);
            hud.SetContextualTarget(null, null, engine);
            hud.Refresh(engine, WorkshopStation.AnvilAndProbBoard);
            Check(hud.relicInspectCard == null || !hud.relicInspectCard.activeSelf, "inspect card closed after taking relic");
            Check(hud.cornerInfoText == null || !hud.cornerInfoText.text.Contains("区"), $"top-left pill text='{hud.cornerInfoText?.text}'");
            Physics.SyncTransforms();

            // ---------------- 6. Furnace ----------------
            aimCheck(InteractableKind.Furnace, "Furnace");
            var furnace = byKind[InteractableKind.Furnace][0];
            hud.SetContextualTarget(furnace, furnace, engine);
            string furnaceBtn = ButtonLabel(hud.primaryActionButton, hud.primaryActionLabel);
            var sw0 = engine.GetSelectedSword();
            ctrl.InteractWith(furnace);
            Check(furnaceBtn.Contains("预热"), $"furnace contextual button='{furnaceBtn}'");

            // ---------------- 7. Anvil ----------------
            aimCheck(InteractableKind.Anvil, "Anvil");
            var anvil = GameObject.Find("Anvil_InteractHit").GetComponent<WorkshopInteractable>();
            hud.SetContextualTarget(anvil, anvil, engine);
            string anvilBtn = ButtonLabel(hud.primaryActionButton, hud.primaryActionLabel);
            Check(hud.primaryActionButton != null && hud.primaryActionButton.gameObject.activeInHierarchy && hud.primaryActionButton.interactable, $"anvil contextual primary button visible label='{anvilBtn}'");
            int lvlBefore = engine.GetSelectedSword()?.Level ?? -1;
            int strikes = 0;
            for (int i = 0; i < 40 && engine.GetSelectedSword() != null && engine.GetSelectedSword().Level == lvlBefore && engine.State.PendingShatter == null; i++)
            {
                hud.primaryActionButton.onClick.Invoke();
                strikes++;
            }
            var swA = engine.GetSelectedSword();
            Check(strikes > 0 && (swA == null || swA.Level != lvlBefore || engine.State.PendingShatter != null || engine.State.Swords.Count > 0),
                $"anvil button strikes={strikes} sword level {lvlBefore}->{swA?.Level} pendingShatter={engine.State.PendingShatter != null} swords={engine.State.Swords.Count}");
            if (engine.State.PendingShatter != null) { engine.ConfirmPendingShatter(); Info("resolved pending shatter via confirm"); }

            // ---------------- 8. Vending & Ghost ----------------
            aimCheck(InteractableKind.VendingInsert, "VendingInsert");
            Info($"shop relics stocked = {engine.State.ShopRelics.Count}");
            if (engine.State.ShopRelics.Count > 0)
            {
                var vend2 = UnityEngine.Object.FindObjectOfType<VendingMachineStation>(true);
                if (vend2 != null) vend2.Refresh(engine);
                byKind[InteractableKind.VendingSlot] = new List<WorkshopInteractable>(UnityEngine.Object.FindObjectsOfType<WorkshopInteractable>(true)).FindAll(w => w.kind == InteractableKind.VendingSlot);
                Physics.SyncTransforms();
                aimCheck(InteractableKind.VendingSlot, "VendingSlot");
            }
            aimCheck(InteractableKind.GhostMerchant, "GhostMerchant");
            var vend = byKind[InteractableKind.VendingInsert][0];
            hud.SetContextualTarget(vend, vend, engine);
            Check(hud.primaryActionButton.gameObject.activeInHierarchy, $"vending contextual button='{ButtonLabel(hud.primaryActionButton, hud.primaryActionLabel)}'");

            // ---------------- 9. Dragon altar / bell & day advance ----------------
            aimCheck(InteractableKind.DragonAltar, "DragonAltar");
            aimCheck(InteractableKind.TributeBell, "TributeBell");
            var altar = byKind[InteractableKind.DragonAltar][0];
            hud.SetContextualTarget(altar, altar, engine);
            Info($"altar buttons primary='{ButtonLabel(hud.primaryActionButton, hud.primaryActionLabel)}' secondary='{ButtonLabel(hud.secondaryActionButton, hud.secondaryActionLabel)}'");
            // forge until sword value can matter, then put on altar via secondary button
            int dayBefore = engine.State.Day;
            if (hud.secondaryActionButton != null && hud.secondaryActionButton.gameObject.activeInHierarchy) hud.secondaryActionButton.onClick.Invoke();
            else ctrl.OnToggleAltarClicked();
            var sel = engine.GetSelectedSword();
            bool anyOnAltar = engine.State.Swords.Exists(s => s.OnAltar);
            Check(anyOnAltar, $"放上祭坛 -> any sword on altar={anyOnAltar}");
            if (hud.primaryActionButton != null && hud.primaryActionButton.gameObject.activeInHierarchy) hud.primaryActionButton.onClick.Invoke();
            else ctrl.OnRingBellClicked();
            Check(engine.State.Day == dayBefore + 1 || engine.State.GameOver || engine.State.Boss.Active, $"敲响纳贡钟 -> day {dayBefore}->{engine.State.Day} gameOver={engine.State.GameOver} boss={engine.State.Boss.Active}");

            Finish();
        }

        private static string ButtonLabel(Button b, Text t) => (b != null && b.gameObject.activeInHierarchy && t != null) ? t.text : "<hidden>";

        private static void Finish()
        {
            string summary = $"[Probe] SUMMARY {_pass} passed / {_fail} failed";
            Log.AppendLine(summary); Debug.Log(summary);
            File.WriteAllText("/workspace/forge-fix-round/v19_gameplay_probe.txt", Log.ToString());
            if (_fail > 0) throw new Exception(summary);
        }
    }
}
#endif
