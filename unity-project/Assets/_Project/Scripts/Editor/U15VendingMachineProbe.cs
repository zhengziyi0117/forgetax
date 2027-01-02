using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ForgeTax.Core;
using ForgeTax.Workshop;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeTax.Editor
{
    public static class U15VendingMachineProbe
    {
        private static string GetArg(string flag, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return fallback;
        }

        private static void SetupVendingForDay(int day, out ForgeGameController ctrl, out VendingMachineStation vending, out ForgeEngine engine)
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            engine = new ForgeEngine();
            engine.StartNewRun();
            if (day >= 2)
            {
                engine.State.Day = day;
                // Trigger Day 2 shop roll by advancing/re-rolling via SelectStarterRelic if choices exist, else RollShop via reroll
                if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                    engine.SelectStarterRelic(engine.State.StarterRelicChoices[0]);
                else
                {
                    engine.State.Gold = 10000;
                    /* StarterRelicChoices always populated on StartNewRun */
                }
            }
            ctrl.InitializeForProbe(engine);
            vending = ctrl.vendingMachineStation != null
                ? ctrl.vendingMachineStation
                : UnityEngine.Object.FindObjectOfType<VendingMachineStation>();
            if (vending != null) vending.Refresh(engine);
            Canvas.ForceUpdateCanvases();
        }

        public static void CaptureScreenshots()
        {
            string outDir = GetArg("-shotOut", WorkshopGameplayProbe.ResolveProbeOutDir("u15_shots_v2"));
            Directory.CreateDirectory(outDir);

            // Capture Day 1 (empty) and Day 2 (stocked) at both 20:9 (1600x720) and 19.5:9 (1560x720)
            CaptureForDay(1, outDir, "day1_empty");
            CaptureForDay(2, outDir, "day2_stocked");
        }

        private static void CaptureForDay(int day, string outDir, string prefix)
        {
            SetupVendingForDay(day, out _, out var vending, out _);
            if (vending == null) throw new Exception("VendingMachineStation not found");
            Transform vm = vending.transform.Find("VendingMachine") ?? GameObject.Find("VendingMachine")?.transform;
            if (vm == null) throw new Exception("VendingMachine root not found");

            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c.renderMode != RenderMode.WorldSpace) c.enabled = false;

            Vector3 lookTarget = vm.TransformPoint(new Vector3(0f, 1.18f, 0.30f));
            Vector3 camPos = vm.TransformPoint(new Vector3(0f, 1.24f, 3.05f));

            GameObject camGo = new GameObject("U15VendingShotCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.04f, 1f);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.transform.position = camPos;
            cam.transform.LookAt(lookTarget, Vector3.up);

            RenderToPng(cam, 1600, 720, Path.Combine(outDir, $"{prefix}_20x9_1600x720.png"));
            RenderToPng(cam, 1560, 720, Path.Combine(outDir, $"{prefix}_195x9_1560x720.png"));

            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log($"[U15VendingMachineProbe] Captured Day {day} screenshots prefix={prefix} in {outDir}");
        }

        private static void RenderToPng(Camera cam, int w, int h, string path)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var tf in root.GetComponentsInChildren<Transform>(true))
                if (tf.name == name) return tf;
            return null;
        }

        public static (int passed, int failed, List<string> lines) RunChecks(VendingMachineStation existingVending = null, ForgeEngine existingEngine = null)
        {
            int passed = 0, failed = 0;
            var lines = new List<string>();
            void Check(bool ok, string msg)
            {
                if (ok) { passed++; lines.Add($"[PASS] {msg}"); }
                else { failed++; lines.Add($"[FAIL] {msg}"); }
            }

            // When running standalone, verify BOTH Day 1 (empty) and Day 2 (stocked)
            if (existingVending == null || existingEngine == null)
            {
                SetupVendingForDay(1, out _, out var d1Vending, out var d1Engine);
                Transform d1Vm = d1Vending != null ? (d1Vending.transform.Find("VendingMachine") ?? GameObject.Find("VendingMachine")?.transform) : null;
                int d1Shop = d1Engine.State.ShopRelics != null ? d1Engine.State.ShopRelics.Count : 0;
                int d1Models = 0, d1DimmedPlaques = 0;
                Transform d1Show = d1Vm != null ? d1Vm.Find("VendingShowcase_v25") : null;
                for (int b = 0; b < VendingMachineStation.PhysicalBayCount; b++)
                {
                    var br = d1Vending.GetBayModelRoot(b);
                    if (br != null && br.activeInHierarchy && br.GetComponentsInChildren<Renderer>(true).Length > 0) d1Models++;
                    var pq = d1Show != null ? d1Show.Find($"BayPlaque_{b}") : null;
                    var ic = pq != null ? pq.Find("SwordIcon") : null;
                    var pr = pq != null ? pq.Find("Price")?.GetComponent<Text>() : null;
                    if (pq != null && pq.gameObject.activeInHierarchy && (ic == null || !ic.gameObject.activeSelf) && (pr == null || string.IsNullOrEmpty(pr.text)))
                        d1DimmedPlaques++;
                }
                Check(d1Shop == 0 && d1Models == 0 && d1DimmedPlaques == 3,
                    $"u15: Day 1 vending is empty with 3 dimmed dark plaques and 0 placeholder models (shop={d1Shop}, models={d1Models}, dimmedPlaques={d1DimmedPlaques}/3)");

                SetupVendingForDay(2, out var ctrl, out existingVending, out existingEngine);
            }
            else
            {
                existingVending.Refresh(existingEngine);
                Canvas.ForceUpdateCanvases();
            }

            Transform vm = existingVending != null ? (existingVending.transform.Find("VendingMachine") ?? GameObject.Find("VendingMachine")?.transform) : null;
            Check(existingVending != null && vm != null, "u15: VendingMachineStation and VendingMachine root exist");
            if (existingVending == null || vm == null) return (passed, failed, lines);

            // 1. Day 2+ stocked cases render 3D relic models
            int stockedWith3D = 0, expectedVisible = 0;
            int shopCount = existingEngine.State.ShopRelics != null ? existingEngine.State.ShopRelics.Count : 0;
            for (int b = 0; b < VendingMachineStation.PhysicalBayCount; b++)
            {
                bool vis = b < shopCount && !existingEngine.State.ShopRelics[b].Bought;
                if (vis) expectedVisible++;
                var br = existingVending.GetBayModelRoot(b);
                if (br != null && br.activeInHierarchy && br.GetComponentsInChildren<Renderer>(true).Length > 0) stockedWith3D++;
            }
            Check(expectedVisible > 0 && stockedWith3D == expectedVisible,
                $"u15: Day 2+ stocked cases render 3D relic models ({stockedWith3D}/{expectedVisible})");

            // 2. Zero extra realtime Point lights added under VendingMachine (faked via emissive/unlit gradient texture)
            int vendingRealtimeLights = 0;
            foreach (var lt in vm.GetComponentsInChildren<Light>(true))
                if (lt != null && lt.enabled) vendingRealtimeLights++;
            Check(vendingRealtimeLights == 0,
                $"u15: 0 realtime Point lights added under VendingMachine (count={vendingRealtimeLights}; warm light faked via gradient texture)");

            // 3. Light cyan-green semi-transparent glass panes + warm-top gradient bay backplate
            Transform showcase = vm.Find("VendingShowcase_v25");
            int glassPanes = 0;
            for (int b = 0; b < VendingMachineStation.PhysicalBayCount; b++)
            {
                Transform g = showcase != null ? showcase.Find($"VendingBayGlass_{b}") : null;
                var gr = g != null ? g.GetComponent<Renderer>() : null;
                if (gr != null && gr.sharedMaterial != null)
                {
                    Color gc = gr.sharedMaterial.HasProperty("_BaseColor") ? gr.sharedMaterial.GetColor("_BaseColor") : gr.sharedMaterial.color;
                    if (gc.a > 0.05f && gc.a < 0.65f && gc.g >= gc.r) glassPanes++;
                }
            }
            Transform backWall = vm.Find("Vending_SageBayBackWall");
            var backR = backWall != null ? backWall.GetComponent<Renderer>() : null;
            bool hasGradBack = backR != null && backR.sharedMaterial != null && backR.sharedMaterial.mainTexture != null;
            Check(glassPanes == 3 && hasGradBack,
                $"u15: 3 light cyan-green semi-transparent glass panes + warm-top gradient backplate (glass={glassPanes}/3, gradBack={hasGradBack})");

            // 4. Stocked price tags: red sword icon + WHITE number
            int validRedWhiteTags = 0;
            for (int b = 0; b < VendingMachineStation.PhysicalBayCount; b++)
            {
                if (b >= shopCount || existingEngine.State.ShopRelics[b].Bought) continue;
                Transform plaque = showcase != null ? showcase.Find($"BayPlaque_{b}") : null;
                var icon = plaque != null ? plaque.Find("SwordIcon")?.GetComponent<Image>() : null;
                var price = plaque != null ? plaque.Find("Price")?.GetComponent<Text>() : null;
                bool redIcon = icon != null && icon.sprite != null && icon.sprite.texture != null && icon.sprite.texture.name.Contains("Red");
                bool whiteNum = price != null && !string.IsNullOrEmpty(price.text) && price.color.r > 0.85f && price.color.g > 0.85f && price.color.b > 0.85f;
                if (redIcon && whiteNum) validRedWhiteTags++;
            }
            Check(validRedWhiteTags == expectedVisible,
                $"u15: stocked price tags use red sword icon + white number ({validRedWhiteTags}/{expectedVisible})");

            // 5. Red refresh button has procedural white double-arrow loop icon
            Transform refreshIconTf = FindDeep(vm, "VendingRefreshIcon_U15");
            var refreshIconImg = refreshIconTf != null ? refreshIconTf.Find("LoopIcon")?.GetComponent<Image>() : null;
            Check(refreshIconImg != null && refreshIconImg.sprite != null && refreshIconImg.gameObject.activeInHierarchy,
                $"u15: red refresh button has procedural white double-arrow loop icon (present={refreshIconImg != null && refreshIconImg.sprite != null})");

            // 6. Lower 00 counter has procedural sword icon to its left
            Transform coinPlaque = showcase != null ? showcase.Find("LowerCoinCounter_v25") : null;
            var counterIcon = coinPlaque != null ? coinPlaque.Find("CounterSwordIcon")?.GetComponent<Image>() : null;
            var counterTxt = coinPlaque != null ? coinPlaque.Find("Counter")?.GetComponent<Text>() : null;
            bool iconLeft = counterIcon != null && counterIcon.sprite != null && counterTxt != null
                && counterIcon.rectTransform.anchoredPosition.x < counterTxt.rectTransform.anchoredPosition.x;
            Check(iconLeft, $"u15: 00 counter has procedural sword icon to its left (icon={counterIcon != null && counterIcon.sprite != null})");

            // 7. 0 Text components with missing glyphs
            var texts = existingVending.GetComponentsInChildren<Text>(true);
            var missingHits = new List<string>();
            foreach (var tx in texts)
            {
                if (tx == null || !tx.gameObject.activeInHierarchy || string.IsNullOrEmpty(tx.text)) continue;
                Font f = tx.font;
                if (f == null) continue;
                foreach (char ch in tx.text)
                {
                    if (char.IsWhiteSpace(ch) || ch == '\n' || ch == '\r') continue;
                    if (!f.HasCharacter(ch))
                        missingHits.Add($"{tx.gameObject.name}:U+{(int)ch:X4}('{ch}')");
                }
            }
            Check(missingHits.Count == 0,
                missingHits.Count == 0
                    ? $"u15: 0 Text components with missing glyphs across {texts.Length} VendingMachineStation Texts"
                    : $"u15: missing glyphs: {string.Join(", ", missingHits)}");

            return (passed, failed, lines);
        }

        public static void RunAll()
        {
            string outDir = GetArg("-probeOut", WorkshopGameplayProbe.ResolveProbeOutDir("u15_probe_v2"));
            string outPath = outDir.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                ? outDir
                : Path.Combine(outDir, "u15_probe_v2.txt");
            string dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var (passed, failed, lines) = RunChecks();
            var sb = new StringBuilder();
            foreach (var l in lines) sb.AppendLine(l);
            sb.AppendLine($"SUMMARY: {passed} passed, {failed} failed");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log(sb.ToString());
            if (failed > 0) EditorApplication.Exit(1);
        }

        public static void VerifyWebGLCompile()
        {
            string outDir = Path.Combine(Path.GetTempPath(), "forgetax_u15_webgl_check");
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var settings = new ScriptCompilationSettings
            {
                group = BuildTargetGroup.WebGL,
                target = BuildTarget.WebGL,
                extraScriptingDefines = new[] { "WEIXINMINIGAME" },
                options = ScriptCompilationOptions.None
            };
            var res = PlayerBuildInterface.CompilePlayerScripts(settings, outDir);
            int asmCount = res.assemblies != null ? res.assemblies.Count : 0;
            Debug.Log($"[WebGL+WEIXINMINIGAME Compile] assemblies={asmCount}");
            if (asmCount == 0)
            {
                Debug.LogError("[WebGL+WEIXINMINIGAME Compile] FAILED: 0 assemblies compiled.");
                EditorApplication.Exit(1);
            }
        }
    }
}
