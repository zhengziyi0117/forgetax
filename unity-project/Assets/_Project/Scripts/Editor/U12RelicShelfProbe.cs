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
    public static class U12RelicShelfProbe
    {
        // Exact PR #17 SwordRackStation.Wall.cs constants (WallLeftZ=-3.82, WallTotalWidth=4.56 => right frame Z=0.740, RelicShelfShift=0.58m)
        private const float Pr17RelicShelfShiftZ = 0.58f;
        private static readonly Bounds Pr17WallBoardBounds = new Bounds(
            new Vector3(-4.05f, 1.44f, -1.54f),
            new Vector3(0.20f, 2.04f, 4.56f)
        );

        private static string GetArg(string flag, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return fallback;
        }

        private static void SetupShelfWithShowcaseRelics(out ForgeGameController ctrl, out StarterRelicTableStation station, out ForgeEngine engine)
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            engine = new ForgeEngine();
            engine.StartNewRun();
            if (engine.State.StarterRelicChoices != null) engine.State.StarterRelicChoices.Clear();
            engine.State.Relics.Clear();
            engine.State.Relics.Add("undertakers_chalice");
            engine.State.Relics.Add("bent_nail");
            engine.State.Relics.Add("sealing_stone");
            engine.State.Relics.Add("perfect_mana_core");
            ctrl.InitializeForProbe(engine);
            station = ctrl.starterRelicTable != null
                ? ctrl.starterRelicTable
                : UnityEngine.Object.FindObjectOfType<StarterRelicTableStation>();
            if (station != null) station.Refresh(engine);
            Canvas.ForceUpdateCanvases();
        }

        private static int CountTriangles(GameObject go)
        {
            if (go == null) return 0;
            int tris = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
            return tris;
        }

        private static float BoundsDistance(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
            float dy = Mathf.Max(0f, Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static Rect ProjectBoundsToScreenRect(Camera cam, Bounds b, int width, int height)
        {
            Vector3 mn = b.min, mx = b.max;
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                    for (int iz = 0; iz < 2; iz++)
                    {
                        Vector3 corner = new Vector3(ix == 0 ? mn.x : mx.x, iy == 0 ? mn.y : mx.y, iz == 0 ? mn.z : mx.z);
                        Vector3 sp = cam.WorldToViewportPoint(corner);
                        float px = sp.x * width;
                        float py = sp.y * height;
                        if (px < minX) minX = px;
                        if (px > maxX) maxX = px;
                        if (py < minY) minY = py;
                        if (py > maxY) maxY = py;
                    }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static Rect ProjectRectTransformToScreenRect(Camera cam, RectTransform rt, int width, int height)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                Vector3 sp = cam.WorldToViewportPoint(corners[i]);
                float px = sp.x * width;
                float py = sp.y * height;
                if (px < minX) minX = px;
                if (px > maxX) maxX = px;
                if (py < minY) minY = py;
                if (py > maxY) maxY = py;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static List<RectTransform> FindDrawLotsCountRects(StarterRelicTableStation station)
        {
            var result = new List<RectTransform>();
            Transform lots = station.transform.Find("DrawLotsChart_Canvas");
            if (lots == null) return result;
            for (int r = 0; r < 5; r++)
            {
                Transform row = lots.Find("LotRow_" + r);
                if (row == null) continue;
                Text best = null;
                float bestX = float.NegativeInfinity;
                foreach (Text t in row.GetComponentsInChildren<Text>(true))
                {
                    if (t == null || string.IsNullOrWhiteSpace(t.text)) continue;
                    string s = t.text.Trim();
                    bool allDigits = true;
                    for (int k = 0; k < s.Length; k++)
                        if (!char.IsDigit(s[k])) { allDigits = false; break; }
                    if (allDigits && t.rectTransform.localPosition.x > bestX)
                    {
                        bestX = t.rectTransform.localPosition.x;
                        best = t;
                    }
                }
                if (best != null) result.Add(best.rectTransform);
            }
            // Fallback: scan all Text components under DrawLotsChart_Canvas with pure digits
            if (result.Count == 0)
            {
                foreach (Text t in lots.GetComponentsInChildren<Text>(true))
                {
                    if (t == null || string.IsNullOrWhiteSpace(t.text)) continue;
                    string s = t.text.Trim();
                    bool allDigits = s.Length > 0;
                    for (int k = 0; k < s.Length; k++)
                        if (!char.IsDigit(s[k])) { allDigits = false; break; }
                    if (allDigits) result.Add(t.rectTransform);
                }
            }
            return result;
        }

        private static (bool ok, string report) EvaluateChainClearance(StarterRelicTableStation station, Transform chainTf, bool includePr17BoardBounds, string label)
        {
            Renderer chainR = chainTf.GetComponentInChildren<Renderer>(true);
            if (chainR == null) return (false, $"{label}: chain renderer missing");
            Bounds chainBounds = chainR.bounds;

            // 1. 3D bounds clearance vs all SwordRackStation renderers (+ PR #17 wall board bounds when simulating #17)
            int rackHits = 0;
            float minRackGap = float.PositiveInfinity;
            SwordRackStation rack = UnityEngine.Object.FindObjectOfType<SwordRackStation>();
            if (rack != null)
            {
                foreach (Renderer r in rack.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (chainBounds.Intersects(r.bounds)) rackHits++;
                    float d = BoundsDistance(chainBounds, r.bounds);
                    if (d < minRackGap) minRackGap = d;
                }
            }
            if (includePr17BoardBounds)
            {
                if (chainBounds.Intersects(Pr17WallBoardBounds)) rackHits++;
                float dBoard = BoundsDistance(chainBounds, Pr17WallBoardBounds);
                if (dBoard < minRackGap) minRackGap = dBoard;
            }
            if (float.IsPositiveInfinity(minRackGap)) minRackGap = -1f;

            // 2. Screen-space clearance vs 抽签表 counts at 1600x720 (20:9) and 1560x720 (19.5:9)
            List<RectTransform> countRects = FindDrawLotsCountRects(station);
            GameObject camGo = new GameObject("U12ClearanceCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            Transform st = station.transform;
            cam.transform.position = st.TransformPoint(new Vector3(-0.08f, 1.82f, -3.10f));
            cam.transform.LookAt(st.TransformPoint(new Vector3(-0.08f, 1.72f, 0.0f)), Vector3.up);

            int[] widths = { 1600, 1560 };
            int[] overlaps = new int[2];
            float[] minGapPx = { float.PositiveInfinity, float.PositiveInfinity };
            for (int wi = 0; wi < widths.Length; wi++)
            {
                int w = widths[wi], h = 720;
                cam.aspect = (float)w / h;
                Rect chainScreen = ProjectBoundsToScreenRect(cam, chainBounds, w, h);
                foreach (RectTransform rt in countRects)
                {
                    Rect cntScreen = ProjectRectTransformToScreenRect(cam, rt, w, h);
                    if (chainScreen.Overlaps(cntScreen)) overlaps[wi]++;
                    float gapX = Mathf.Max(chainScreen.xMin - cntScreen.xMax, cntScreen.xMin - chainScreen.xMax);
                    if (gapX < minGapPx[wi]) minGapPx[wi] = gapX;
                }
            }
            UnityEngine.Object.DestroyImmediate(camGo);

            bool ok = rackHits == 0 && countRects.Count >= 5 && overlaps[0] == 0 && overlaps[1] == 0;
            string report = $"{label}: rackIntersects={rackHits} (minGap3D={minRackGap:0.000}m), counts={countRects.Count}, " +
                            $"1600x720(overlaps={overlaps[0]}, minGapX={minGapPx[0]:0.0}px), " +
                            $"1560x720(overlaps={overlaps[1]}, minGapX={minGapPx[1]:0.0}px)";
            return (ok, report);
        }

        public static void CaptureScreenshots()
        {
            string outDir = GetArg("-shotOut", WorkshopGameplayProbe.ResolveProbeOutDir("u12_shots"));
            string prefix = GetArg("-shotPrefix", "shelf");
            Directory.CreateDirectory(outDir);

            SetupShelfWithShowcaseRelics(out _, out var station, out _);
            if (station == null) throw new Exception("StarterRelicTableStation not found");

            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c.renderMode != RenderMode.WorldSpace) c.enabled = false;

            Transform st = station.transform;
            Vector3 lookTarget = st.TransformPoint(new Vector3(-0.08f, 1.72f, 0.0f));
            Vector3 camPos = st.TransformPoint(new Vector3(-0.08f, 1.82f, -3.10f));

            GameObject camGo = new GameObject("U12ShelfShotCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.04f, 1f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.transform.position = camPos;
            cam.transform.LookAt(lookTarget, Vector3.up);

            RenderToPng(cam, 1600, 720, Path.Combine(outDir, $"{prefix}_20x9_1600x720.png"));
            RenderToPng(cam, 1560, 720, Path.Combine(outDir, $"{prefix}_195x9_1560x720.png"));

            cam.fieldOfView = 30f;
            Vector3 closeTarget = st.TransformPoint(new Vector3(-0.56f, 1.48f, 0.0f));
            cam.transform.position = st.TransformPoint(new Vector3(-0.56f, 1.58f, -1.35f));
            cam.transform.LookAt(closeTarget, Vector3.up);
            RenderToPng(cam, 1600, 720, Path.Combine(outDir, $"{prefix}_closeup_1600x720.png"));

            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log($"[U12RelicShelfProbe] Captured screenshots prefix={prefix} in {outDir}");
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

        public static (int passed, int failed, List<string> lines) RunChecks(StarterRelicTableStation existingStation = null, ForgeEngine existingEngine = null)
        {
            int passed = 0, failed = 0;
            var lines = new List<string>();
            void Check(bool ok, string msg)
            {
                if (ok) { passed++; lines.Add($"[PASS] {msg}"); }
                else { failed++; lines.Add($"[FAIL] {msg}"); }
            }

            StarterRelicTableStation station = existingStation;
            ForgeEngine engine = existingEngine;
            if (station == null || engine == null)
            {
                SetupShelfWithShowcaseRelics(out _, out station, out engine);
            }
            else
            {
                station.Refresh(engine);
                Canvas.ForceUpdateCanvases();
            }

            Check(station != null, "u12: StarterRelicTableStation exists");
            if (station == null) return (passed, failed, lines);

            // 1. Pad colour & luminance in dark charcoal range (0.04 <= lum <= 0.24) across all 8 pads
            int padCount = 0, darkPads = 0;
            float maxLum = 0f;
            foreach (var r in station.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string n = r.gameObject.name;
                if (!(n.StartsWith("RelicPad_T") || n.StartsWith("EquippedTopPad_") || n.StartsWith("StarterRelicPad_"))) continue;
                padCount++;
                Material m = r.sharedMaterial;
                Color c = m != null ? (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color) : Color.white;
                float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                if (lum > maxLum) maxLum = lum;
                if (lum >= 0.04f && lum <= 0.24f && Mathf.Abs(c.r - c.b) < 0.06f) darkPads++;
            }
            Check(padCount >= 8 && darkPads == padCount,
                $"u12: all shelf pads use dark charcoal felt/stone material ({darkPads}/{padCount}, maxLum={maxLum:0.000})");

            // 2. Hanging iron chain present as child of StarterRelicTableStation with modest triangle budget
            Transform chainTf = station.transform.Find("RelicShelf_HangingChain_U12");
            int chainTris = chainTf != null ? CountTriangles(chainTf.gameObject) : 0;
            Check(chainTf != null && chainTf.gameObject.activeInHierarchy && chainTris >= 300 && chainTris <= 2500,
                $"u12: hanging iron chain present with modest triangle budget (present={chainTf != null}, tris={chainTris})");

            // 3. Reworked chalice & bent_nail meshes replaced & within sensible triangle budget
            GameObject chaliceGo = RelicModelLibrary.InstantiateRelic("undertakers_chalice", null, 0.36f);
            GameObject nailGo = RelicModelLibrary.InstantiateRelic("bent_nail", null, 0.36f);
            int chaliceTris = CountTriangles(chaliceGo);
            int nailTris = CountTriangles(nailGo);
            if (chaliceGo != null) UnityEngine.Object.DestroyImmediate(chaliceGo);
            if (nailGo != null) UnityEngine.Object.DestroyImmediate(nailGo);
            int netDelta = (chaliceTris - 4232) + (nailTris - 1625) + chainTris;
            Check(chaliceTris >= 400 && chaliceTris <= 2400 && nailTris >= 200 && nailTris <= 1400,
                $"u12: reworked chalice ({chaliceTris} tris vs old 4232) & bent_nail ({nailTris} tris vs old 1625) within budget; net delta vs main = {netDelta:+#;-#;0} tris");

            // 4. Relic pick & aim interactables still present and enabled
            int interactableCount = station.GetComponentsInChildren<WorkshopInteractable>(true).Length;
            Check(interactableCount >= 3, $"u12: shelf relic pick/aim interactables preserved (count={interactableCount})");

            // 5. No new realtime lights added under StarterRelicTableStation
            int shelfLights = 0;
            foreach (var lt in station.GetComponentsInChildren<Light>(true))
                if (lt != null && lt.enabled) shelfLights++;
            Check(shelfLights <= 3, $"u12: no new realtime lights added on shelf (enabledLights={shelfLights} <= 3)");

            // 6. Chain clearance (current layout: 0.00m shift) vs sword rack/board & 抽签表 counts at 1600x720 and 1560x720
            if (chainTf != null)
            {
                var (okCur, repCur) = EvaluateChainClearance(station, chainTf, includePr17BoardBounds: false, "u12 chain clearance [current]");
                Check(okCur, repCur);

                // 7. Chain clearance (simulated PR #17 north shift +0.58m along +Z & PR #17 wall sword-board bounds)
                Vector3 origPos = station.transform.position;
                try
                {
                    station.transform.position = origPos + new Vector3(0f, 0f, Pr17RelicShelfShiftZ);
                    Canvas.ForceUpdateCanvases();
                    var (okPr17, repPr17) = EvaluateChainClearance(station, chainTf, includePr17BoardBounds: true, "u12 chain clearance [PR#17 +0.58m north]");
                    Check(okPr17, repPr17);
                }
                finally
                {
                    station.transform.position = origPos;
                    Canvas.ForceUpdateCanvases();
                }
            }
            else
            {
                Check(false, "u12 chain clearance [current]: chain missing");
                Check(false, "u12 chain clearance [PR#17 +0.58m north]: chain missing");
            }

            return (passed, failed, lines);
        }

        public static void RunAll()
        {
            string outDir = GetArg("-probeOut", WorkshopGameplayProbe.ResolveProbeOutDir("u12_probe"));
            string outPath = outDir.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                ? outDir
                : Path.Combine(outDir, "u12_probe.txt");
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
            string outDir = Path.Combine(Path.GetTempPath(), "forgetax_u12_webgl_check");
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
