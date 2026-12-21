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

namespace ForgeTax.Editor
{
    public static class WorkshopScreenshotVerifier
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";
        private const int W = 1600;
        private const int H = 720;
        private const string SpawnPath = "/workspace/forge-fix-round/v17_unity_spawn_1600x720.png";
        private const string InspectPath = "/workspace/forge-fix-round/v17_unity_relic_inspect_1600x720.png";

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

            // ---------- 1. Joystick 4-direction symmetry (overlay math, as at runtime) ----------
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
            Debug.Log($"[Verify][Joystick] pivot={bg.pivot} restAnchoredPos={bg.anchoredPosition} overlayCenter={oCenter} half=({oHalfW:F1},{oHalfH:F1})");
            Debug.Log($"[Verify][Joystick] center=({vCenter.x:F3},{vCenter.y:F3}) left=({vLeft.x:F3},{vLeft.y:F3}) right=({vRight.x:F3},{vRight.y:F3}) up=({vUp.x:F3},{vUp.y:F3}) down=({vDown.x:F3},{vDown.y:F3})");
            if (vCenter.magnitude > 0.05f || vLeft.x > -0.9f || vRight.x < 0.9f || vUp.y < 0.9f || vDown.y > -0.9f)
                throw new Exception($"[Verify][Joystick] FAILED symmetry! center={vCenter} left={vLeft} right={vRight} up={vUp} down={vDown}");
            Debug.Log("[Verify][Joystick] PASS: 4-direction symmetric (-1..+1) output verified!");

            // Floating: press in the left zone away from the ring, ring snaps to touch, drag right -> +1, release -> returns to rest
            Vector2 restPos = bg.anchoredPosition;
            RectTransform zone = joy.floatZone;
            if (zone != null)
            {
                zone.GetWorldCorners(corners);
                Debug.Log($"[Verify][FloatZone] screen rect min={corners[0]} max={corners[2]}");
            }
            Vector2 floatTouch = new Vector2(oCenter.x + oHalfW * 2.2f, oCenter.y + oHalfH * 1.3f);
            joy.ResetStick();
            joy.BeginFloating(2, floatTouch, null);
            bg.GetWorldCorners(corners);
            Vector2 snapped = (corners[0] + corners[2]) * 0.5f;
            Vector2 fRight = Vector2.zero;
            joy.ExternalDrag(2, snapped + new Vector2(oHalfW * 0.85f, 0f));
            fRight = joy.Value;
            Vector2 fDown = Vector2.zero;
            joy.ExternalDrag(2, snapped + new Vector2(0f, -oHalfH * 0.85f));
            fDown = joy.Value;
            bool zoneHit = joy.ContainsScreenPoint(floatTouch);
            joy.ExternalPointerUp(2);
            Debug.Log($"[Verify][Floating] touch={floatTouch} snappedCenter={snapped} zoneContains={zoneHit} dragRight=({fRight.x:F3},{fRight.y:F3}) dragDown=({fDown.x:F3},{fDown.y:F3}) afterReleasePos={bg.anchoredPosition} rest={restPos} floating={joy.IsFloating}");
            if ((snapped - floatTouch).magnitude > 3f || fRight.x < 0.9f || fDown.y > -0.9f || (bg.anchoredPosition - restPos).magnitude > 0.5f)
                throw new Exception("[Verify][Floating] FAILED floating joystick snap/return check");
            Debug.Log("[Verify][Floating] PASS: floating snap-to-touch, symmetric drag, return-to-rest verified!");

            // ---------- 2. Day-1 state ----------
            ForgeEngine engine = new ForgeEngine();
            engine.StartNewRun();
            var starterTable = UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>(true);
            var wallProb = UnityEngine.Object.FindObjectOfType<DiegeticWallProbBoard>(true);
            var calBoard = UnityEngine.Object.FindObjectOfType<DiegeticCalendarBoard>(true);
            var anvilVis = UnityEngine.Object.FindObjectOfType<AnvilSwordVisual>(true);
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);

            if (starterTable != null) starterTable.Refresh(engine);
            if (wallProb != null) wallProb.Refresh(engine);
            if (calBoard != null) calBoard.Refresh(engine);
            if (anvilVis != null) { var sw = engine.GetSelectedSword(); anvilVis.UpdateSwordAppearance(sw, engine.IsFrenzyActiveOn(sw)); }
            if (hud != null)
            {
                hud.Refresh(engine, WorkshopStation.AnvilAndProbBoard);
                hud.SetContextualTarget(null, null, engine);
                if (hud.bottomActionBarRect != null) hud.bottomActionBarRect.gameObject.SetActive(false);
            }
            if (starterTable != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    string id = starterTable.GetRelicIdForSlot(i);
                    string nm = starterTable.nameTexts != null && starterTable.nameTexts[i] != null ? starterTable.nameTexts[i].text : "?";
                    Transform anchor = starterTable.floatingCrystals != null ? starterTable.floatingCrystals[i] : null;
                    int kids = anchor != null ? anchor.childCount : -1;
                    string kidName = kids > 0 ? anchor.GetChild(0).name : "-";
                    int rends = anchor != null ? anchor.GetComponentsInChildren<Renderer>().Length : 0;
                    Debug.Log($"[Verify][Relic] slot={i} id={id} meshKey={StarterRelicTableStation.GetRelicMeshKey(id)} plaque='{nm}' children={kids} firstChild={kidName} renderers={rends}");
                }
            }

            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;
            Canvas.ForceUpdateCanvases();
            DynamicGI.UpdateEnvironment();

            // ---------- Screenshot 1: spawn view ----------
            Capture(mainCam, rt, SpawnPath);

            // ---------- Screenshot 2: aim at starter relic pedestal 0 ----------
            Transform rig = mainCam.transform.parent != null ? mainCam.transform.parent : mainCam.transform;
            Vector3 savedRigPos = rig.position;
            Quaternion savedRigRot = rig.rotation;
            Quaternion savedCamLocal = mainCam.transform.localRotation;

            WorkshopInteractable target = null;
            if (starterTable != null && starterTable.interactables != null && starterTable.interactables.Length > 0) target = starterTable.interactables[0];
            if (target != null)
            {
                Vector3 aimPoint = target.transform.position + new Vector3(0f, 0.42f, 0f);
                // Stand a bit closer & face the pedestal so the center ray hits it.
                Vector3 dir = aimPoint - rig.position; dir.y = 0f;
                Vector3 standPos = aimPoint - dir.normalized * 1.9f;
                standPos.y = rig.position.y;
                rig.position = standPos;
                Vector3 look = aimPoint - mainCam.transform.position;
                rig.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                mainCam.transform.localRotation = Quaternion.identity;

                // Real contextual raycast from screen center
                Ray ray = mainCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                WorkshopInteractable aimed = null;
                if (Physics.Raycast(ray, out RaycastHit hit, 6f)) aimed = hit.collider.GetComponentInParent<WorkshopInteractable>();
                Debug.Log($"[Verify][Inspect] rig={rig.position} aimed={(aimed != null ? aimed.kind.ToString() + "#" + aimed.slotIndex : "none")} target={target.kind}#{target.slotIndex}");
                if (hud != null) hud.SetContextualTarget(aimed ?? target, target, engine);
                Canvas.ForceUpdateCanvases();
                if (hud != null && hud.relicInspectCard != null)
                    Debug.Log($"[Verify][Inspect] cardActive={hud.relicInspectCard.activeSelf} name='{hud.relicInspectNameText?.text}' desc='{hud.relicInspectDescText?.text}'");
            }
            Capture(mainCam, rt, InspectPath);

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
