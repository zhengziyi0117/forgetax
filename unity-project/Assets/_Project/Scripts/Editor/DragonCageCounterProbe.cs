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
    /// Targeted U-09 probe for the 3D in-world Dragon Cage & Slanted Tribute Counter Sign:
    /// - Slanted dark counter sign mounted in front of AltarTable, tilted upward toward the player (no clipping into table).
    /// - Displays 要求价值 (target) and 已献上价值 (offered) with live updates when swords are placed/removed and status dot (Sprite, no Unicode glyphs).
    /// - Pitch-black cage interior + textured glowing vertical-slit dragon eye.
    /// - 3 red dragon-head silhouette marks on right pillar (textured, no Unicode).
    /// - Warm polished brass TributeBell_Dome.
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
            // Put a +3 sword on the altar so tribute counter has a real non-zero offered value
            var sw = engine.State.Swords.Count > 0 ? engine.State.Swords[0] : engine.SpawnNewSword(3, null, SwordSource.Delivered);
            sw.Level = 3;
            sw.PeakLevel = 3;
            sw.OnAltar = true;
            engine.State.DragonRage = 2;
            das.Refresh(engine);

            // 1. Verify TributeSign_Canvas is world-space, in front of AltarTable, tilted upward toward player (+Z camera)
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
                // With Canvas rotated Y=180, its front normal (-transform.forward) should face +Z and tilt upward (+Y) toward player
                Vector3 frontNormal = -signGo.transform.forward;
                float zClearance = signPos.z - tableFrontZ;
                LogInfo($"TributeSign pos={Fmt(signPos)}, euler={Fmt(signGo.transform.eulerAngles)}, frontNormal={Fmt(frontNormal)}, tableFrontZ={tableFrontZ:F3}, zClearance={zClearance:F4}m");

                check(zClearance >= 0.04f, $"u09: TributeSign sits clearly in front of AltarTable (zClearance={zClearance:F4}m >= 0.04m)");
                check(frontNormal.z > 0.7f && frontNormal.y > 0.15f,
                    $"u09: TributeSign faces player (+Z) and slants upward (+Y) (normal={Fmt(frontNormal)})");

                // Check labels: 要求价值 & 已献上价值 & status indicator Sprite (no Unicode symbol glyphs)
                bool hasReqLabel = false, hasOffLabel = false, hasUnicodeGlyph = false;
                foreach (Text t in signGo.GetComponentsInChildren<Text>(false))
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    if (t.text.Contains("要求价值")) hasReqLabel = true;
                    if (t.text.Contains("已献上价值")) hasOffLabel = true;
                    foreach (char ch in t.text)
                    {
                        if (ch == '●' || ch == '■' || ch == '▶' || ch == '◀' || ch == '★' || ch == '✦')
                            hasUnicodeGlyph = true;
                    }
                }
                Transform statusDot = signGo.transform.Find("TributeStatusDot");
                Image dotImg = statusDot != null ? statusDot.GetComponent<Image>() : null;
                check(hasReqLabel && hasOffLabel, $"u09: TributeSign shows 要求价值 and 已献上价值 (req={hasReqLabel}, off={hasOffLabel})");
                check(!hasUnicodeGlyph, "u09: TributeSign uses zero Unicode symbol glyphs");
                check(dotImg != null && dotImg.sprite != null, "u09: TributeSign has Sprite-based status indicator dot");
            }

            // 2. Verify Dragon Eye uses procedural slit-pupil texture (not flat pink sphere)
            GameObject eyeQuad = GameObject.Find("DragonEye_SlitQuad");
            Renderer eyeQuadR = eyeQuad != null ? eyeQuad.GetComponent<Renderer>() : null;
            bool eyeTextured = eyeQuadR != null && eyeQuadR.enabled && eyeQuadR.sharedMaterial != null && eyeQuadR.sharedMaterial.mainTexture != null;
            check(eyeTextured, $"u09: DragonEye uses textured glowing vertical-slit quad (found={eyeQuad != null}, textured={eyeTextured})");

            // 3. Verify 3 right-pillar dragon-head silhouettes exist and are textured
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

            // 4. Verify TributeBell_Dome has warm golden-brass color (R > B * 1.6)
            Color bellCol = Color.gray;
            if (das.tributeBellTransform != null)
            {
                foreach (Renderer r in das.tributeBellTransform.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.sharedMaterial == null) continue;
                    Color c = r.sharedMaterial.HasProperty("_BaseColor")
                        ? r.sharedMaterial.GetColor("_BaseColor")
                        : (r.sharedMaterial.HasProperty("_Color") ? r.sharedMaterial.GetColor("_Color") : Color.gray);
                    if (c.r > 0.75f && c.g > 0.55f && c.r > c.b * 1.6f) { bellCol = c; break; }
                    bellCol = c;
                }
            }
            LogInfo($"TributeBell_Dome color=({bellCol.r:F2},{bellCol.g:F2},{bellCol.b:F2})");
            check(bellCol.r > 0.75f && bellCol.g > 0.55f && bellCol.r > bellCol.b * 1.6f,
                $"u09: TributeBell_Dome uses warm golden-brass color ({bellCol.r:F2},{bellCol.g:F2},{bellCol.b:F2})");

            // Capture before/after screenshots facing South at the Dragon Cage + Tribute Altar + Counter Sign
            if (!string.IsNullOrEmpty(shotOutDir) && !string.IsNullOrEmpty(shotPrefix))
            {
                MinimalHudController hud = ctrl.minimalHud;
                if (hud != null && hud.toastText != null) hud.toastText.gameObject.SetActive(false);

                WorkshopCameraRig camRig = ctrl.cameraRig;
                if (camRig != null)
                {
                    // Framed to show Dragon Cage, Red Eye, 3 Right-Pillar Dragon Marks, Altar Table + Sword + Bell, AND Slanted Counter Sign below table lip
                    camRig.transform.position = new Vector3(1.55f, 1.56f, -0.35f);
                    camRig.LookAtWorldPointImmediate(new Vector3(1.55f, 1.32f, -3.20f));
                }
                Camera cam = Camera.main;
                if (cam == null) cam = UnityEngine.Object.FindObjectOfType<Camera>();
                if (cam != null)
                {
                    CaptureCamera(cam, 1600, 720, Path.Combine(shotOutDir, $"{shotPrefix}_20x9_1600x720.png"));
                    CaptureCamera(cam, 1560, 720, Path.Combine(shotOutDir, $"{shotPrefix}_19p5x9_1560x720.png"));
                }
            }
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
