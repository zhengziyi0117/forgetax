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
        private const string DefaultOutputPath = "/workspace/forge-fix-round/v16_unity_game_1280x720.png";

        [MenuItem("ForgeTax/Verify Joystick + Capture 1280x720 Game View")]
        public static void VerifyAndCapture1280x720()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 1. Force Canvas layout at 1280x720 and run 4-direction symmetric MobileVirtualJoystick verification
            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            MobileVirtualJoystick joy = UnityEngine.Object.FindObjectOfType<MobileVirtualJoystick>(true);
            if (hudCanvas == null || joy == null)
            {
                throw new Exception("[Verify] MinimalHUD_Canvas or MobileVirtualJoystick missing in WorkshopMain.unity");
            }

            // Prepare 1280x720 RenderTexture + camera
            Camera mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (mainCam == null) throw new Exception("[Verify] Main Camera not found!");

            RenderMode origRenderMode = hudCanvas.renderMode;
            Camera origWorldCam = hudCanvas.worldCamera;
            float origPlaneDist = hudCanvas.planeDistance;

            // Attach HUD canvas to MainCamera at 1280x720 so ScreenSpaceCamera renders UI into RenderTexture identically to Game view
            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;

            // Create 1280x720 RenderTexture and render once so CanvasScaler & RectTransforms compute exact 1280x720 screen geometry
            RenderTexture rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            mainCam.targetTexture = rt;
            mainCam.aspect = 1280f / 720f;
            Canvas.ForceUpdateCanvases();

            // Run 4-direction joystick test using the joystick's exact screen-space center & offsets
            RectTransform bg = joy.background != null ? joy.background : joy.GetComponent<RectTransform>();
            Vector3[] corners = new Vector3[4];
            bg.GetWorldCorners(corners);
            Vector2 sBL = RectTransformUtility.WorldToScreenPoint(mainCam, corners[0]);
            Vector2 sTR = RectTransformUtility.WorldToScreenPoint(mainCam, corners[2]);
            Vector2 sCenter = (sBL + sTR) * 0.5f;
            float halfW = Mathf.Max(20f, Mathf.Abs(sTR.x - sBL.x) * 0.5f);
            float halfH = Mathf.Max(20f, Mathf.Abs(sTR.y - sBL.y) * 0.5f);

            // Switch temporarily to ScreenSpaceOverlay math check (null camera) as used at runtime in WeChat/Unity
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.worldCamera = null;
            Canvas.ForceUpdateCanvases();

            bg.GetWorldCorners(corners);
            Vector2 oCenter = (corners[0] + corners[2]) * 0.5f;
            float oHalfW = Mathf.Max(20f, (corners[2].x - corners[0].x) * 0.5f);
            float oHalfH = Mathf.Max(20f, (corners[2].y - corners[0].y) * 0.5f);

            Vector2 Sample(Vector2 pt)
            {
                joy.ResetStick();
                joy.ExternalPointerDown(1, pt);
                Vector2 v = joy.Value;
                joy.ExternalPointerUp(1);
                return v;
            }

            Vector2 vCenter = Sample(oCenter);
            Vector2 vLeft   = Sample(oCenter + new Vector2(-oHalfW * 0.85f, 0f));
            Vector2 vRight  = Sample(oCenter + new Vector2( oHalfW * 0.85f, 0f));
            Vector2 vUp     = Sample(oCenter + new Vector2(0f,  oHalfH * 0.85f));
            Vector2 vDown   = Sample(oCenter + new Vector2(0f, -oHalfH * 0.85f));

            Debug.Log($"[Verify][Joystick] pivot={bg.pivot} anchoredPos={bg.anchoredPosition} rectCenter={bg.rect.center} overlayCenter={oCenter} half=({oHalfW:F1},{oHalfH:F1})");
            Debug.Log($"[Verify][Joystick] center=({vCenter.x:F3},{vCenter.y:F3}) left=({vLeft.x:F3},{vLeft.y:F3}) right=({vRight.x:F3},{vRight.y:F3}) up=({vUp.x:F3},{vUp.y:F3}) down=({vDown.x:F3},{vDown.y:F3})");

            if (vCenter.magnitude > 0.05f || vLeft.x > -0.9f || vRight.x < 0.9f || vUp.y < 0.9f || vDown.y > -0.9f)
            {
                throw new Exception($"[Verify][Joystick] FAILED symmetry assertion! center={vCenter} left={vLeft} right={vRight} up={vUp} down={vDown}");
            }
            Debug.Log("[Verify][Joystick] PASS: 4-direction symmetric (-1..+1) output verified!");

            // 2. Initialize real Day-1 ForgeEngine state and refresh all world + HUD visuals for Frame-1 capture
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
                if (hud.bottomActionBarRect != null) hud.bottomActionBarRect.gameObject.SetActive(false);
            }

            // Re-bind HUD Canvas to MainCamera for combined 3D + UI 1280x720 offscreen render
            hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hudCanvas.worldCamera = mainCam;
            hudCanvas.planeDistance = 0.5f;
            Canvas.ForceUpdateCanvases();

            DynamicGI.UpdateEnvironment();
            mainCam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            Directory.CreateDirectory(Path.GetDirectoryName(DefaultOutputPath));
            File.WriteAllBytes(DefaultOutputPath, tex.EncodeToPNG());
            Debug.Log("[Verify][Screenshot] Saved real 1280x720 Game View PNG to " + DefaultOutputPath);

            // Cleanup without saving dirty scene state
            mainCam.targetTexture = null;
            hudCanvas.renderMode = origRenderMode;
            hudCanvas.worldCamera = origWorldCam;
            hudCanvas.planeDistance = origPlaneDist;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
#endif
