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

        private static void SetupDay1Vending(out ForgeGameController ctrl, out VendingMachineStation vending)
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            var engine = new ForgeEngine();
            engine.StartNewRun(); // Day 1 fresh run
            ctrl.InitializeForProbe(engine);
            vending = ctrl.vendingMachineStation != null
                ? ctrl.vendingMachineStation
                : UnityEngine.Object.FindObjectOfType<VendingMachineStation>();
            if (vending != null) vending.Refresh(engine);
            Canvas.ForceUpdateCanvases();
        }

        public static void CaptureScreenshots()
        {
            string outDir = GetArg("-shotOut", WorkshopGameplayProbe.ResolveProbeOutDir("u15_shots"));
            string prefix = GetArg("-shotPrefix", "vending");
            Directory.CreateDirectory(outDir);

            SetupDay1Vending(out _, out var vending);
            if (vending == null) throw new Exception("VendingMachineStation not found");
            Transform vm = vending.transform.Find("VendingMachine") ?? GameObject.Find("VendingMachine")?.transform;
            if (vm == null) throw new Exception("VendingMachine root not found");

            // Dump geometry bounds of key vending children for exact layout diagnostics
            var geomSb = new StringBuilder();
            geomSb.AppendLine($"VendingMachine worldPos={vm.position} rot={vm.eulerAngles} forward={vm.forward}");
            foreach (Transform t in vm.GetComponentsInChildren<Transform>(true))
            {
                if (t == vm) continue;
                var r = t.GetComponent<Renderer>();
                if (r != null && (t.name.Contains("Vending") || t.name.Contains("Bay") || t.name.Contains("Refresh") || t.name.Contains("Insert") || t.name.Contains("Glass")))
                {
                    Bounds wb = r.bounds;
                    Vector3 lMin = vm.InverseTransformPoint(wb.min);
                    Vector3 lMax = vm.InverseTransformPoint(wb.max);
                    geomSb.AppendLine($"  R {t.name} active={t.gameObject.activeInHierarchy} lPos={t.localPosition} lMin={lMin} lMax={lMax} mat={r.sharedMaterial?.name}");
                }
            }
            for (int i = 0; i < 3; i++)
            {
                var bay = vending.GetBayModelRoot(i);
                int rCount = bay != null ? bay.GetComponentsInChildren<Renderer>(true).Length : 0;
                geomSb.AppendLine($"  Bay[{i}] active={bay?.activeInHierarchy} childCount={bay?.transform.childCount} renderers={rCount} lPos={bay?.transform.localPosition}");
            }
            File.WriteAllText(Path.Combine(outDir, $"{prefix}_geom.txt"), geomSb.ToString());
            Debug.Log(geomSb.ToString());

            // Hide screen-space HUD overlays so the 3D vending machine is completely unobstructed
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (c.renderMode != RenderMode.WorldSpace) c.enabled = false;
            }

            // Camera directly in front of VendingMachine (+Z in VendingMachine local space faces workshop center)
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
            Debug.Log($"[U15VendingMachineProbe] Captured screenshots prefix={prefix} in {outDir}");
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

        public static (int passed, int failed, List<string> lines) RunChecks(VendingMachineStation existingVending = null, ForgeEngine existingEngine = null)
        {
            int passed = 0, failed = 0;
            var lines = new List<string>();
            void Check(bool ok, string msg)
            {
                if (ok) { passed++; lines.Add($"[PASS] {msg}"); }
                else { failed++; lines.Add($"[FAIL] {msg}"); }
            }

            VendingMachineStation vending = existingVending;
            ForgeEngine engine = existingEngine;
            if (vending == null || engine == null)
            {
                SetupDay1Vending(out var ctrl, out vending);
                engine = ctrl.Engine;
            }
            else
            {
                vending.Refresh(engine);
                Canvas.ForceUpdateCanvases();
            }

            Transform vm = vending != null ? (vending.transform.Find("VendingMachine") ?? GameObject.Find("VendingMachine")?.transform) : null;
            Check(vending != null && vm != null, "u15: VendingMachineStation and VendingMachine root exist");
            if (vending == null || vm == null) return (passed, failed, lines);

            // 1. All 3 cases hold visible 3D relic models on Day 1 (when standalone / unbought)
            int stockedWith3D = 0;
            int visibleBaysExpected = 0;
            int shopCount = engine.State.ShopRelics != null ? engine.State.ShopRelics.Count : 0;
            for (int b = 0; b < VendingMachineStation.PhysicalBayCount; b++)
            {
                bool shouldBeVisible = b < shopCount && !engine.State.ShopRelics[b].Bought;
                if (shouldBeVisible) visibleBaysExpected++;
                GameObject bayRoot = vending.GetBayModelRoot(b);
                if (bayRoot != null && bayRoot.activeInHierarchy && bayRoot.GetComponentsInChildren<Renderer>(true).Length > 0)
                    stockedWith3D++;
            }
            if (existingVending == null)
                Check(shopCount >= 3 && stockedWith3D == 3, $"u15: Day 1 stocks 3D relic models in all 3 glass cases (shopCount={shopCount}, stocked3D={stockedWith3D}/3)");
            else
                Check(stockedWith3D == visibleBaysExpected, $"u15: active unbought vending cases render 3D relic models ({stockedWith3D}/{visibleBaysExpected})");

            // 2. Warm-lit grass-green glass cases (bay top lights + grass-green bay backplate)
            int bayWarmLights = 0;
            foreach (var lt in vm.GetComponentsInChildren<Light>(true))
                if (lt.enabled && lt.intensity > 0.5f && lt.color.r > 0.8f && lt.color.g > 0.7f) bayWarmLights++;
            Transform backWall = vm.Find("Vending_SageBayBackWall");
            var backR = backWall != null ? backWall.GetComponent<Renderer>() : null;
            bool backHasGreenGlow = backR != null && backR.sharedMaterial != null &&
                (backR.sharedMaterial.mainTexture != null || (backR.sharedMaterial.HasProperty("_BaseColor") && backR.sharedMaterial.GetColor("_BaseColor").g > backR.sharedMaterial.GetColor("_BaseColor").r));
            Check(bayWarmLights >= 3 && backHasGreenGlow, $"u15: warm-lit grass-green cases (warmLights={bayWarmLights}, greenBack={backHasGreenGlow})");

            // 3. Each case has a [sword icon] N price tag (procedural Sprite, no missing glyphs)
            Transform showcase = vm.Find("VendingShowcase_v25");
            int validPriceTags = 0;
            for (int b = 0; b < VendingMachineStation.PhysicalBayCount; b++)
            {
                Transform plaque = showcase != null ? showcase.Find($"BayPlaque_{b}") : null;
                var icon = plaque != null ? plaque.Find("SwordIcon")?.GetComponent<Image>() : null;
                var price = plaque != null ? plaque.Find("Price")?.GetComponent<Text>() : null;
                if (icon != null && icon.sprite != null && price != null && !string.IsNullOrEmpty(price.text))
                    validPriceTags++;
            }
            Check(validPriceTags == 3, $"u15: all 3 cases have [sword icon] N price tags ({validPriceTags}/3)");

            // 4. Red refresh button has a procedural white double-arrow loop icon
            Transform refreshIconTf = null; foreach (var tf in vm.GetComponentsInChildren<Transform>(true)) { if (tf.name == "VendingRefreshIcon_U15") { refreshIconTf = tf; break; } }
            var refreshIconImg = refreshIconTf != null ? refreshIconTf.Find("LoopIcon")?.GetComponent<Image>() : null;
            Check(refreshIconImg != null && refreshIconImg.sprite != null && refreshIconImg.gameObject.activeInHierarchy,
                $"u15: red refresh button has procedural white double-arrow loop icon (present={refreshIconImg != null && refreshIconImg.sprite != null})");

            // 5. Lower 00 counter has a procedural sword icon to its left
            Transform coinPlaque = showcase != null ? showcase.Find("LowerCoinCounter_v25") : null;
            var counterIcon = coinPlaque != null ? coinPlaque.Find("CounterSwordIcon")?.GetComponent<Image>() : null;
            var counterTxt = coinPlaque != null ? coinPlaque.Find("Counter")?.GetComponent<Text>() : null;
            bool iconLeftOfCounter = counterIcon != null && counterIcon.sprite != null && counterTxt != null
                && counterIcon.rectTransform.anchoredPosition.x < counterTxt.rectTransform.anchoredPosition.x;
            Check(iconLeftOfCounter, $"u15: 00 counter has procedural sword icon to its left (icon={counterIcon != null && counterIcon.sprite != null}, iconX={counterIcon?.rectTransform.anchoredPosition.x}, txtX={counterTxt?.rectTransform.anchoredPosition.x})");

            // 6. 0 Text components under VendingMachineStation with missing ForgeChinese.otf glyphs
            var texts = vending.GetComponentsInChildren<Text>(true);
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
            string outDir = GetArg("-probeOut", WorkshopGameplayProbe.ResolveProbeOutDir("u15_probe"));
            string outPath = outDir.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                ? outDir
                : Path.Combine(outDir, "u15_probe.txt");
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
