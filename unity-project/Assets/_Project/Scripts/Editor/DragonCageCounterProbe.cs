using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;
using ForgeTax.UI;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Targeted U-09 probe for the 3D in-world Dragon Cage, Altar, Red-Copper Bell & Slanted Tribute Counter Sign:
    /// - Slanted dark counter sign mounted in front of AltarTable, tilted upward toward the player.
    /// - Status dot semantics (verified vs Steam SS2, frame_003, frame_023): unlit dark when unmet, lit green when met (never red).
    /// - Floating world-space altar summary label above table (Chinese + digits + procedural dot Sprite, zero Unicode glyphs).
    /// - Dark-grey cage interior + bright carved stone top lintel + flat wide dimmer orange-red slit dragon eye (~1/3 cage width, aspect ~3.1).
    /// - 3 red dragon-head silhouette marks on right pillar.
    /// - Red-copper TributeBell_Dome (reddish at base, not bright yellow-gold).
    /// </summary>
    public static class DragonCageCounterProbe
    {
        public static void RunStandaloneCli()
        {
            string outDir = GetArg("-probeOut");
            if (string.IsNullOrEmpty(outDir))
            {
                string projRoot = Directory.GetParent(Application.dataPath).FullName;
                outDir = Path.Combine(projRoot, "Logs", "ProbeOutput");
            }
            Directory.CreateDirectory(outDir);
            string shotPrefix = GetArg("-shotPrefix");
            if (string.IsNullOrEmpty(shotPrefix)) shotPrefix = "after";
            bool expectPass = !string.Equals(GetArg("-expectPass"), "false", StringComparison.OrdinalIgnoreCase);
            bool runWebgl = string.Equals(GetArg("-webglCompile"), "true", StringComparison.OrdinalIgnoreCase);

            var lines = new List<string>();
            int pass = 0, fail = 0;
            void Check(bool ok, string msg)
            {
                if (ok) { pass++; lines.Add("[PASS] " + msg); Debug.Log("[U09Probe] PASS: " + msg); }
                else { fail++; lines.Add("[FAIL] " + msg); Debug.LogError("[U09Probe] FAIL: " + msg); }
            }

            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            Check(ctrl != null, "ForgeGameController found in WorkshopMain.unity");
            if (ctrl != null)
            {
                var engine = new ForgeEngine();
                engine.StartNewRun();
                ctrl.InitializeForProbe(engine);
                if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                    ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);

                RunChecks(ctrl, Check, lines, outDir, shotPrefix);
            }

            if (runWebgl)
            {
                CheckWebglCompile(Check);
            }

            string summary = $"SUMMARY: {pass} passed, {fail} failed";
            lines.Add(summary);
            Debug.Log("[U09Probe] " + summary);
            File.WriteAllLines(Path.Combine(outDir, $"{shotPrefix}_u09_report.txt"), lines);
            if (expectPass && fail > 0) throw new Exception("[U09Probe] " + summary);
        }

        public static void RunChecks(
            ForgeGameController ctrl,
            Action<bool, string> check,
            List<string> logLines = null,
            string shotOutDir = null,
            string shotPrefix = null)
        {
            void LogInfo(string s) { Debug.Log("[U09Probe] " + s); if (logLines != null) logLines.Add("[INFO] " + s); }

            DragonAltarStation das = ctrl.dragonAltarStation;
            check(das != null, "DragonAltarStation present");
            if (das == null) return;

            ForgeEngine engine = ctrl.Engine;
            // Put a +3 sword on the altar (unmet vs 1,800 G Day 1 quota)
            var sw = engine.State.Swords.Count > 0 ? engine.State.Swords[0] : engine.SpawnNewSword(3, null, SwordSource.Delivered);
            sw.Level = 3;
            sw.PeakLevel = 3;
            sw.OnAltar = true;
            engine.State.DragonRage = 2;
            das.Refresh(engine);

            // 1. TributeSign_Canvas: world-space, in front of AltarTable, slanted upward, labels + status dot semantics
            GameObject signGo = GameObject.Find("TributeSign_Canvas");
            GameObject tableGo = GameObject.Find("AltarTable");
            check(signGo != null && tableGo != null, "TributeSign_Canvas and AltarTable found");
            if (signGo != null && tableGo != null)
            {
                Canvas c = signGo.GetComponent<Canvas>();
                check(c != null && c.renderMode == RenderMode.WorldSpace, "TributeSign_Canvas is 3D WorldSpace (not HUD)");

                Renderer tableR = tableGo.GetComponent<Renderer>();
                float tableFrontZ = tableR != null ? tableR.bounds.max.z : -2.23f;
                Vector3 signPos = signGo.transform.position;
                Vector3 frontNormal = -signGo.transform.forward;
                float zClearance = signPos.z - tableFrontZ;
                LogInfo($"TributeSign pos={Fmt(signPos)}, euler={Fmt(signGo.transform.eulerAngles)}, zClearance={zClearance:F4}m");

                check(zClearance >= 0.04f, $"u09: TributeSign sits clearly in front of AltarTable (zClearance={zClearance:F4}m >= 0.04m)");
                check(frontNormal.z > 0.7f && frontNormal.y > 0.15f,
                    $"u09: TributeSign faces player (+Z) and slants upward (+Y) (normal={Fmt(frontNormal)})");

                bool hasReqLabel = false, hasOffLabel = false, hasUnicodeGlyph = false;
                foreach (Text t in signGo.GetComponentsInChildren<Text>(false))
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    if (t.text.Contains("要求价值")) hasReqLabel = true;
                    if (t.text.Contains("已献上价值")) hasOffLabel = true;
                    foreach (char ch in t.text)
                    {
                        if (ch == '●' || ch == '■' || ch == '▶' || ch == '◀' || ch == '★' || ch == '✦' || ch == '·')
                            hasUnicodeGlyph = true;
                    }
                }
                Transform statusDot = signGo.transform.Find("TributeStatusDot");
                Image dotImg = statusDot != null ? statusDot.GetComponent<Image>() : null;
                check(hasReqLabel && hasOffLabel, $"u09: TributeSign shows 要求价值 and 已献上价值 (req={hasReqLabel}, off={hasOffLabel})");
                check(!hasUnicodeGlyph, "u09: TributeSign uses zero Unicode symbol glyphs");

                // Unmet quota -> unlit dark lamp socket (not red, not green)
                Color unmetCol = dotImg != null ? dotImg.color : Color.magenta;
                bool unmetDark = dotImg != null && dotImg.sprite != null && unmetCol.r < 0.30f && unmetCol.g < 0.30f && unmetCol.b < 0.30f;

                // Met quota (+9 sword >= 1,800 G) -> lit bright green lamp
                int prevLvl = sw.Level;
                int prevPeak = sw.PeakLevel;
                sw.Level = 9;
                sw.PeakLevel = 9;
                das.Refresh(engine);
                Color metCol = dotImg != null ? dotImg.color : Color.black;
                bool metGreen = dotImg != null && metCol.g > 0.75f && metCol.g > metCol.r * 1.25f;

                // Restore +3 sword for screenshot capture
                sw.Level = prevLvl;
                sw.PeakLevel = prevPeak;
                das.Refresh(engine);

                check(unmetDark && metGreen,
                    $"u09: TributeStatusDot is unlit dark when unmet ({unmetCol.r:F2},{unmetCol.g:F2},{unmetCol.b:F2}) and lit green when met ({metCol.r:F2},{metCol.g:F2},{metCol.b:F2})");
            }

            // 2. Floating world-space altar summary label above table (Chinese + digits + procedural dot, no Unicode middle dot)
            GameObject floatGo = GameObject.Find("AltarFloatingSummary_Canvas");
            bool floatOk = false;
            if (floatGo != null)
            {
                Canvas fc = floatGo.GetComponent<Canvas>();
                Transform midDot = floatGo.transform.Find("FloatingMidDot");
                Image midDotImg = midDot != null ? midDot.GetComponent<Image>() : null;
                bool hasNoMidDotUnicode = true;
                bool hasCountText = false;
                foreach (Text t in floatGo.GetComponentsInChildren<Text>(true))
                {
                    if (t.text != null && t.text.Contains("已献上")) hasCountText = true;
                    if (t.text != null && t.text.Contains("·")) hasNoMidDotUnicode = false;
                }
                floatOk = fc != null && fc.renderMode == RenderMode.WorldSpace && floatGo.activeSelf && hasCountText && hasNoMidDotUnicode && midDotImg != null && midDotImg.sprite != null;
            }
            check(floatOk, $"u09: Floating world-space altar summary label active with procedural dot (ok={floatOk})");

            // 3. Dragon Eye: flat wide dimmer orange-red slit (~1/3 cage width, aspect ~3.1) + dark-grey cage interior + bright stone lintel
            GameObject eyeQuad = GameObject.Find("DragonEye_SlitQuad");
            Renderer eyeQuadR = eyeQuad != null ? eyeQuad.GetComponent<Renderer>() : null;
            bool eyeTextured = eyeQuadR != null && eyeQuadR.enabled && eyeQuadR.sharedMaterial != null && eyeQuadR.sharedMaterial.mainTexture != null;
            float eyeAspect = eyeQuad != null && eyeQuad.transform.localScale.y > 0.001f
                ? eyeQuad.transform.localScale.x / eyeQuad.transform.localScale.y
                : 0f;
            float eyeWidthRatio = eyeQuad != null ? eyeQuad.transform.localScale.x / 2.65f : 0f;
            check(eyeTextured && eyeAspect >= 2.6f && eyeAspect <= 3.8f && eyeWidthRatio <= 0.40f,
                $"u09: DragonEye is flat wide horizontal slit (textured={eyeTextured}, aspect={eyeAspect:F2}, widthRatio={eyeWidthRatio:F3})");

            GameObject backdrop = GameObject.Find("DragonBackdrop_PitchBlack");
            Renderer bkR = backdrop != null ? backdrop.GetComponent<Renderer>() : null;
            Color bkCol = bkR != null && bkR.sharedMaterial != null
                ? (bkR.sharedMaterial.HasProperty("_BaseColor") ? bkR.sharedMaterial.GetColor("_BaseColor") : bkR.sharedMaterial.color)
                : Color.black;
            float bkLum = 0.2126f * bkCol.r + 0.7152f * bkCol.g + 0.0722f * bkCol.b;

            GameObject lintel = GameObject.Find("DragonCage_TopStoneLintel") ?? GameObject.Find("StoneFrame_TopLintel");
            Renderer lintR = lintel != null ? lintel.GetComponent<Renderer>() : null;
            Color lintCol = lintR != null && lintR.sharedMaterial != null
                ? (lintR.sharedMaterial.HasProperty("_BaseColor") ? lintR.sharedMaterial.GetColor("_BaseColor") : lintR.sharedMaterial.color)
                : Color.black;
            float lintLum = 0.2126f * lintCol.r + 0.7152f * lintCol.g + 0.0722f * lintCol.b;
            check(bkLum > 0.03f && bkLum < 0.14f && lintLum >= 0.35f,
                $"u09: Cage interior is dark grey (bkLum={bkLum:F3}) with bright top stone lintel (lintLum={lintLum:F3})");

            // 4. 3 right-pillar dragon-head silhouettes
            int dragonHeadCount = 0;
            if (das.clawMarkRenderers != null)
            {
                foreach (Renderer r in das.clawMarkRenderers)
                {
                    if (r != null && r.enabled && r.sharedMaterial != null && r.sharedMaterial.mainTexture != null)
                        dragonHeadCount++;
                }
            }
            check(dragonHeadCount == 3, $"u09: 3 right-pillar red dragon-head silhouette textures active (count={dragonHeadCount})");

            // 5. Red-copper TributeBell_Dome (reddish copper, NOT bright yellow-gold)
            Color bellCol = Color.gray;
            bool bellHasCopperTex = false;
            if (das.tributeBellTransform != null)
            {
                foreach (Renderer r in das.tributeBellTransform.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.sharedMaterial == null) continue;
                    if (r.name.IndexOf("Base", StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("Plunger", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    bellCol = r.sharedMaterial.HasProperty("_BaseColor")
                        ? r.sharedMaterial.GetColor("_BaseColor")
                        : (r.sharedMaterial.HasProperty("_Color") ? r.sharedMaterial.GetColor("_Color") : Color.gray);
                    bellHasCopperTex = r.sharedMaterial.mainTexture != null;
                    break;
                }
            }
            LogInfo($"TributeBell_Dome red-copper color=({bellCol.r:F2},{bellCol.g:F2},{bellCol.b:F2}), gradTex={bellHasCopperTex}");
            check(bellCol.r > 0.60f && bellCol.g < 0.50f && bellCol.r > bellCol.g * 1.5f && bellCol.r > bellCol.b * 2.5f && bellHasCopperTex,
                $"u09: TributeBell_Dome uses red-copper dome with reddish base gradient ({bellCol.r:F2},{bellCol.g:F2},{bellCol.b:F2}, tex={bellHasCopperTex})");

            // 6. Screen-rect non-overlap check with sword on altar at BOTH 20:9 (1600x720) and 19.5:9 (1560x720):
            // TributeSign_Canvas and AltarFloatingSummary_Canvas must NOT intersect station prompt, aimed altar card, or bottom status line (toast)
            MinimalHudController hud = ctrl.minimalHud;
            WorkshopCameraRig camRig = ctrl.cameraRig;
            Camera cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindObjectOfType<Camera>();
            if (signGo != null && cam != null)
            {
                if (camRig != null)
                {
                    // Exact roam-at-altar framing (sword on altar) from UX review
                    camRig.transform.position = new Vector3(1.55f, 1.66f, -0.35f);
                    camRig.LookAtWorldPointImmediate(new Vector3(1.55f, 0.90f, -2.67f));
                }

                // Ensure station prompt, aimed altar info card, and bottom status toast are active for real overlap test
                if (hud != null)
                {
                    if (hud.aimPromptRoot != null)
                    {
                        hud.aimPromptRoot.SetActive(true);
                        if (hud.aimPromptText != null) hud.aimPromptText.text = "贡台 · 敲钟纳贡";
                    }
                    if (hud.toastText != null)
                    {
                        hud.toastText.gameObject.SetActive(true);
                        hud.toastText.text = "已放上贡台 · 可去西墙剑架继续拿剑锻造，或直接敲钟";
                    }
                }
                SwordInfoOverlay overlay = UnityEngine.Object.FindObjectOfType<SwordInfoOverlay>(true);
                RectTransform aimedCardRt = FindAimedOverlayRect(overlay);
                if (aimedCardRt != null) aimedCardRt.gameObject.SetActive(true);

                bool noOverlap20x9 = CheckNoHudOverlap(cam, signGo, floatGo, hud, aimedCardRt, 1600, 720, out string ov20,
                    !string.IsNullOrEmpty(shotOutDir) ? Path.Combine(shotOutDir, "sword_on_altar_20x9_1600x720.png") : null);
                bool noOverlap195x9 = CheckNoHudOverlap(cam, signGo, floatGo, hud, aimedCardRt, 1560, 720, out string ov195,
                    !string.IsNullOrEmpty(shotOutDir) ? Path.Combine(shotOutDir, "sword_on_altar_19p5x9_1560x720.png") : null);
                LogInfo($"HUD non-overlap 20:9 => {ov20}");
                LogInfo($"HUD non-overlap 19.5:9 => {ov195}");
                check(noOverlap20x9 && noOverlap195x9,
                    $"u09: TributeSign & floating label do not intersect station prompt, aimed card, or toast at 20:9 & 19.5:9 (20x9={noOverlap20x9}, 19.5x9={noOverlap195x9})");
            }

            // Capture clean author-framing screenshots facing South at the Dragon Cage + Tribute Altar + Counter Sign
            if (!string.IsNullOrEmpty(shotOutDir) && !string.IsNullOrEmpty(shotPrefix))
            {
                if (hud != null && hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                if (hud != null && hud.aimPromptRoot != null) hud.aimPromptRoot.SetActive(false);

                if (camRig != null)
                {
                    camRig.transform.position = new Vector3(1.55f, 1.56f, -0.35f);
                    camRig.LookAtWorldPointImmediate(new Vector3(1.55f, 1.24f, -3.20f));
                }
                if (cam != null)
                {
                    CaptureCamera(cam, 1600, 720, Path.Combine(shotOutDir, $"{shotPrefix}_20x9_1600x720.png"));
                    CaptureCamera(cam, 1560, 720, Path.Combine(shotOutDir, $"{shotPrefix}_19p5x9_1560x720.png"));
                }
            }
        }

        private static RectTransform FindAimedOverlayRect(SwordInfoOverlay overlay)
        {
            if (overlay == null) return null;
            var f = typeof(SwordInfoOverlay).GetField("_aimedPanel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (f != null)
            {
                var go = f.GetValue(overlay) as GameObject;
                if (go != null) return go.GetComponent<RectTransform>();
            }
            return null;
        }

        private static bool CheckNoHudOverlap(
            Camera cam,
            GameObject signGo,
            GameObject floatGo,
            MinimalHudController hud,
            RectTransform aimedCardRt,
            int w,
            int h,
            out string detail,
            string capturePath)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();

            Rect signRect = ProjectWorldRectToScreen(cam, signGo.GetComponent<RectTransform>(), w, h);
            Rect floatRect = floatGo != null && floatGo.activeInHierarchy
                ? ProjectWorldRectToScreen(cam, floatGo.GetComponent<RectTransform>(), w, h)
                : Rect.zero;

            Rect promptRect = hud != null && hud.aimPromptRoot != null && hud.aimPromptRoot.activeInHierarchy
                ? GetOverlayScreenRect(hud.aimPromptRoot.GetComponent<RectTransform>(), w, h)
                : Rect.zero;
            Rect aimedRect = aimedCardRt != null && aimedCardRt.gameObject.activeInHierarchy
                ? GetOverlayScreenRect(aimedCardRt, w, h)
                : Rect.zero;
            Rect toastRect = hud != null && hud.toastText != null && hud.toastText.gameObject.activeInHierarchy
                ? GetOverlayScreenRect(hud.toastText.GetComponent<RectTransform>(), w, h)
                : Rect.zero;

            bool signHitsPrompt = promptRect.width > 0 && signRect.Overlaps(promptRect);
            bool signHitsAimed = aimedRect.width > 0 && signRect.Overlaps(aimedRect);
            bool signHitsToast = toastRect.width > 0 && signRect.Overlaps(toastRect);
            bool floatHitsPrompt = floatRect.width > 0 && promptRect.width > 0 && floatRect.Overlaps(promptRect);
            bool floatHitsAimed = floatRect.width > 0 && aimedRect.width > 0 && floatRect.Overlaps(aimedRect);

            if (!string.IsNullOrEmpty(capturePath))
            {
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(capturePath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(rt);

            detail = $"signY=[{signRect.yMin:F0}..{signRect.yMax:F0}] promptY=[{promptRect.yMin:F0}..{promptRect.yMax:F0}] aimedY=[{aimedRect.yMin:F0}..{aimedRect.yMax:F0}] toastY=[{toastRect.yMin:F0}..{toastRect.yMax:F0}] floatY=[{floatRect.yMin:F0}..{floatRect.yMax:F0}]";
            return !signHitsPrompt && !signHitsAimed && !signHitsToast && !floatHitsPrompt && !floatHitsAimed;
        }

        private static Rect ProjectWorldRectToScreen(Camera cam, RectTransform rt, int w, int h)
        {
            if (rt == null) return Rect.zero;
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 sp = cam.WorldToViewportPoint(corners[i]);
                float px = sp.x * w;
                float py = sp.y * h;
                if (px < minX) minX = px;
                if (py < minY) minY = py;
                if (px > maxX) maxX = px;
                if (py > maxY) maxY = py;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static Rect GetOverlayScreenRect(RectTransform rt, int w, int h)
        {
            if (rt == null) return Rect.zero;
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Canvas c = rt.GetComponentInParent<Canvas>();
            float sx = 1f, sy = 1f;
            if (c != null && c.pixelRect.width > 1f && c.pixelRect.height > 1f)
            {
                sx = w / c.pixelRect.width;
                sy = h / c.pixelRect.height;
            }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                float px = corners[i].x * sx;
                float py = corners[i].y * sy;
                if (px < minX) minX = px;
                if (py < minY) minY = py;
                if (px > maxX) maxX = px;
                if (py > maxY) maxY = py;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static void CaptureCamera(Camera cam, int w, int h, string path)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void CheckWebglCompile(Action<bool, string> check)
        {
            var opts = new ScriptCompilationSettings
            {
                target = BuildTarget.WebGL,
                group = BuildTargetGroup.WebGL,
                extraScriptingDefines = new[] { "WEIXINMINIGAME" }
            };
            string tempOut = Path.Combine(Path.GetTempPath(), "forgetax_webgl_compile_u09_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempOut);
            try
            {
                var res = PlayerBuildInterface.CompilePlayerScripts(opts, tempOut);
                bool ok = res.assemblies != null && res.assemblies.Count > 0;
                check(ok, $"WebGL+WEIXINMINIGAME player script compile succeeded (assemblies={(res.assemblies != null ? res.assemblies.Count : 0)})");
            }
            finally
            {
                try { Directory.Delete(tempOut, true); } catch { }
            }
        }

        private static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }

        private static string Fmt(Vector3 v) => $"({v.x:F3},{v.y:F3},{v.z:F3})";
    }
}
