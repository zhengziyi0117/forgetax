#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;
using ForgeTax.Workshop;
using ForgeTax.VFX;

namespace ForgeTax.Editor
{
    public static class WorkshopScreenshotVerifier
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";
        private const int W = 1600;
        private const int H = 720;
        private static string OutDir => WorkshopGameplayProbe.ResolveProbeOutPath();

        [MenuItem("ForgeTax/Verify Joystick + Capture 1600x720 (20:9) Game Views")]
        public static void VerifyAndCapture1600x720()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            MobileVirtualJoystick joy = UnityEngine.Object.FindObjectOfType<MobileVirtualJoystick>(true);
            if (hudCanvas == null || joy == null) throw new Exception("[Verify] HUD canvas or joystick missing");
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (mainCam == null) throw new Exception("[Verify] Main Camera not found!");

            RenderMode origRenderMode = hudCanvas.renderMode;
            Camera origWorldCam = hudCanvas.worldCamera;
            float origPlaneDist = hudCanvas.planeDistance;

            RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            mainCam.targetTexture = rt;
            mainCam.aspect = (float)W / H;

            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;
            Canvas.ForceUpdateCanvases();

            // ---------- 1. Joystick 4-direction symmetry & floating snap check ----------
            RectTransform bg = joy.background != null ? joy.background : joy.GetComponent<RectTransform>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.worldCamera = null;
            Canvas.ForceUpdateCanvases();

            Vector3[] corners = new Vector3[4];
            bg.GetWorldCorners(corners);
            Vector2 oCenter = (corners[0] + corners[2]) * 0.5f;
            float oHalfW = Mathf.Max(20f, (corners[2].x - corners[0].x) * 0.5f);
            float oHalfH = Mathf.Max(20f, (corners[2].y - corners[0].y) * 0.5f);

            Vector2 Sample(Vector2 pt)
            {
                joy.ResetStick();
                joy.ExternalPointerDown(1, pt);
                Vector2 val = joy.Value;
                joy.ExternalPointerUp(1);
                return val;
            }

            Vector2 vCenter = Sample(oCenter);
            Vector2 vLeft = Sample(oCenter + new Vector2(-oHalfW * 0.85f, 0f));
            Vector2 vRight = Sample(oCenter + new Vector2(oHalfW * 0.85f, 0f));
            Vector2 vUp = Sample(oCenter + new Vector2(0f, oHalfH * 0.85f));
            Vector2 vDown = Sample(oCenter + new Vector2(0f, -oHalfH * 0.85f));
            Debug.Log($"[Verify][Joystick] pivot={bg.pivot} restAnchoredPos={bg.anchoredPosition} center={vCenter} L={vLeft} R={vRight} U={vUp} D={vDown}");
            if (vCenter.magnitude > 0.05f || vLeft.x > -0.9f || vRight.x < 0.9f || vUp.y < 0.9f || vDown.y > -0.9f)
                throw new Exception($"[Verify][Joystick] FAILED symmetry! center={vCenter} left={vLeft} right={vRight} up={vUp} down={vDown}");
            Debug.Log("[Verify][Joystick] PASS: 4-direction symmetric (-1..+1) output verified!");

            Vector2 restPos = bg.anchoredPosition;
            Vector2 floatTouch = new Vector2(oCenter.x + oHalfW * 2.2f, oCenter.y + oHalfH * 1.3f);
            joy.ResetStick();
            joy.BeginFloating(2, floatTouch, null);
            bg.GetWorldCorners(corners);
            Vector2 snapped = (corners[0] + corners[2]) * 0.5f;
            joy.ExternalDrag(2, snapped + new Vector2(oHalfW * 0.85f, 0f));
            Vector2 fRight = joy.Value;
            joy.ExternalDrag(2, snapped + new Vector2(0f, -oHalfH * 0.85f));
            Vector2 fDown = joy.Value;
            joy.ExternalPointerUp(2);
            if ((snapped - floatTouch).magnitude > 3f || fRight.x < 0.9f || fDown.y > -0.9f || (bg.anchoredPosition - restPos).magnitude > 0.5f)
                throw new Exception("[Verify][Floating] FAILED floating joystick snap/return check");
            Debug.Log("[Verify][Floating] PASS: floating snap-to-touch, symmetric drag, return-to-rest verified!");

            // ---------- 2. Populate live Day-1 state ----------
            ForgeEngine engine = new ForgeEngine();
            engine.StartNewRun();
            var starterTable = UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>(true);
            var wallProb = UnityEngine.Object.FindObjectOfType<DiegeticWallProbBoard>(true);
            var calBoard = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            var vendStation = UnityEngine.Object.FindObjectOfType<VendingMachineStation>(true);
            var dragonStation = UnityEngine.Object.FindObjectOfType<DragonAltarStation>(true);
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);

            if (starterTable != null) starterTable.Refresh(engine);
            if (wallProb != null) wallProb.Refresh(engine);
            if (calBoard != null) calBoard.Refresh(engine);
            if (vendStation != null) vendStation.Refresh(engine);
            if (dragonStation != null) dragonStation.Refresh(engine);
            if (hud != null)
            {
                hud.Refresh(engine, WorkshopStation.AnvilAndProbBoard);
                if (hud.relicInspectCard != null) hud.relicInspectCard.SetActive(false);
            }

            if (starterTable != null && starterTable.floatingCrystals != null)
            {
                for (int i = 0; i < starterTable.floatingCrystals.Length; i++)
                {
                    string id = starterTable.GetRelicIdForSlot(i);
                    Transform tr = starterTable.floatingCrystals[i];
                    int kids = tr != null ? tr.childCount : 0;
                    string kidName = kids > 0 ? tr.GetChild(0).name : "none";
                    int rends = tr != null ? tr.GetComponentsInChildren<Renderer>(true).Length : 0;
                    Debug.Log($"[Verify][Relic] slot={i} id={id} meshKey={StarterRelicTableStation.GetRelicMeshKey(id)} children={kids} firstChild={kidName} renderers={rends}");
                }
            }

            // Switch HUD canvas to ScreenSpaceCamera so mainCam.Render() composites HUD cleanly into 1600x720 RT
            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;
            Canvas.ForceUpdateCanvases();

            Transform rig = mainCam.transform.parent != null ? mainCam.transform.parent : mainCam.transform;
            Vector3 savedRigPos = rig.position;
            Quaternion savedRigRot = rig.rotation;
            Quaternion savedCamLocal = mainCam.transform.localRotation;

            void Shoot(Vector3 pos, Vector3 lookAt, string filename, bool showRelicCard = false)
            {
                rig.position = pos;
                Vector3 dir = (lookAt - pos).normalized;
                rig.rotation = Quaternion.LookRotation(dir, Vector3.up);
                mainCam.transform.localRotation = Quaternion.identity;
                if (hud != null)
                {
                    if (showRelicCard && starterTable != null && starterTable.interactables != null && starterTable.interactables.Length > 1 && starterTable.interactables[1] != null)
                    {
                        hud.SetContextualTarget(starterTable.interactables[1], starterTable.interactables[1], engine);
                    }
                    else
                    {
                        hud.SetContextualTarget(null, null, engine);
                        if (hud.relicInspectCard != null) hud.relicInspectCard.SetActive(false);
                    }
                }
                Canvas.ForceUpdateCanvases();
                Capture(mainCam, rt, Path.Combine(OutDir, filename));
            }

            // Shot 1: Anvil Forging Station (Spawn POV facing North +Z — Calendar + ProbBoard + Anvil + Sword + Hammer + Arched Door edge)
            Canvas.ForceUpdateCanvases();
            Capture(mainCam, rt, Path.Combine(OutDir, "v18_01_anvil_1600x720.png"));

            // Shot 2: Arched Wooden Door + Stone Arch Furnace (facing NE, matching ref_02_furnace.jpg)
            Shoot(new Vector3(0.55f, 1.66f, 0.85f), new Vector3(2.35f, 1.42f, 3.45f), "v18_02_furnace_1600x720.png");

            // Shot 3: Relic Vending Machine on South Wall (with Dragon Cage & 3 red marks peeking left, matching ref_03_vending.jpg)
            Shoot(new Vector3(-1.15f, 1.66f, -0.35f), new Vector3(-1.35f, 1.48f, -3.55f), "v18_03_vending_1600x720.png");

            // Shot 4: West Wall 2-Tier 8-Slot Wooden Relic Shelf + 抽签表 + sculpted 3D relics + 2D inspect card (matching ref_04_relic.jpg)
            Shoot(new Vector3(-1.25f, 1.66f, 1.35f), new Vector3(-3.72f, 1.56f, 1.35f), "v19_04_relic_1600x720.png", true);

            // Shot 5: East Wall Ghost Merchant + Furnace on left + SE Dragon Bell corner on right (matching ref_05_ghost_merchant.jpg)
            // v23 #7: Ghost Merchant is hidden on Day 1 by default; force visible strictly for this capture shot.
            var ghostPresence = UnityEngine.Object.FindObjectOfType<GhostMerchantPresence>(true);
            bool prevForceGhost = ghostPresence != null && ghostPresence.ForceVisibleForCapture;
            if (ghostPresence != null)
            {
                ghostPresence.ForceVisibleForCapture = true;
                ghostPresence.ApplyImmediate(true);
            }
            Shoot(new Vector3(0.35f, 1.66f, -0.65f), new Vector3(3.45f, 1.40f, -0.75f), "v18_05_ghost_merchant_1600x720.png");
            if (ghostPresence != null)
            {
                ghostPresence.ForceVisibleForCapture = prevForceGhost;
                ghostPresence.ApplyImmediate(engine.State.GhostMerchant.Active);
            }

            // Shot 6: South Wall Dragon Cage / Tribute Window + Gold Bell left + 3 Red Marks + Vending edge right (matching ref_06_dragon_tribute.jpg)
            Shoot(new Vector3(1.55f, 1.66f, -0.75f), new Vector3(1.45f, 1.52f, -3.72f), "v18_06_dragon_tribute_1600x720.png");

            // Track 1 (v20) Shot 1: Holding sword visibly in first-person right hand while approaching EMPTY Anvil ('放上铁砧')
            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            var anvilHit = GameObject.Find("Anvil_InteractHit") != null ? GameObject.Find("Anvil_InteractHit").GetComponent<WorkshopInteractable>() : null;
            if (ctrl != null)
            {
                if (hud != null) hud.Bind(ctrl);
                ctrl.InitializeForProbe(engine);
                if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                {
                    ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
                }
                ctrl.OnPickUpSwordFromRack();
            }
            rig.position = new Vector3(-0.62f, 1.66f, 0.22f);
            rig.rotation = Quaternion.Euler(5f, 0f, 0f);
            mainCam.transform.localRotation = Quaternion.identity;
            if (ctrl != null) ctrl.SetContextualTargetsForTest(anvilHit, anvilHit);
            if (hud != null && hud.relicInspectCard != null) hud.relicInspectCard.SetActive(false);
            Canvas.ForceUpdateCanvases();
            Capture(mainCam, rt, Path.Combine(OutDir, "v20_01_held_sword_1600x720.png"));

            // Track 1 (v20) Shot 2: Sword placed flat on Anvil + live PR #1 VFX spark burst + clean buttons
            GameObject tempVfxGo = null;
            if (ctrl != null)
            {
                ctrl.OnPlaceSwordOnAnvil();
                if (ForgeVfxManager.Instance == null)
                {
                    tempVfxGo = new GameObject("[TempVerifyVfx]");
                    tempVfxGo.AddComponent<ForgeVfxManager>();
                }
                if (ForgeVfxManager.Instance != null)
                {
                    Vector3 hitPos = ForgeVfxManager.Instance.DefaultHitPosition;
                    ForgeVfxManager.Instance.PlayHammerStrike(hitPos, StrikeOutcome.GreatSuccess, 3);
                    foreach (var ps in ForgeVfxManager.Instance.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ps.Simulate(0.08f, true, false);
                    }
                }
            }
            if (ctrl != null) ctrl.SetContextualTargetsForTest(anvilHit, anvilHit);
            if (hud != null && hud.relicInspectCard != null) hud.relicInspectCard.SetActive(false);
            Canvas.ForceUpdateCanvases();
            Capture(mainCam, rt, Path.Combine(OutDir, "v20_02_anvil_forging_1600x720.png"));
            if (tempVfxGo != null) UnityEngine.Object.DestroyImmediate(tempVfxGo);

            // Restore camera rig & canvas
            rig.position = savedRigPos;
            rig.rotation = savedRigRot;
            mainCam.transform.localRotation = savedCamLocal;

            mainCam.targetTexture = null;
            hudCanvas.renderMode = origRenderMode;
            hudCanvas.worldCamera = origWorldCam;
            hudCanvas.planeDistance = origPlaneDist;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void Capture(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log($"[Verify][Screenshot] Saved real {W}x{H} (20:9) PNG to " + path);
        }
    }
}
#endif
