#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.UI;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    /// <summary>
    /// P1 regression probe for Station_SwordRack 4th-sword (and 1..6 slot) clipping fix.
    /// Verifies that for every fill count 1..MaxRackSlots, no sword bounds overlap
    /// Rack_BarTop, Rack_BarMid, Rack_PostL, Rack_PostR, Wall_West_RelicShelf, or any other rack sword.
    /// Output directory is controlled via "-probeOut &lt;dir&gt;" (defaults to &lt;project&gt;/Logs/ProbeOutput).
    /// </summary>
    public static class SwordRackClipProbe
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";

        public static string ResolveOutDir(string subDir = null)
        {
            string baseDir = null;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-probeOut", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    baseDir = args[i + 1];
                    break;
                }
            }
            if (string.IsNullOrWhiteSpace(baseDir))
            {
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                baseDir = Path.Combine(projectRoot, "Logs", "ProbeOutput");
            }
            return string.IsNullOrWhiteSpace(subDir) ? baseDir : Path.Combine(baseDir, subDir);
        }

        private static string GetArg(string flag, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                    return args[i + 1];
            }
            return fallback;
        }

        private static bool TryComputeWorldBounds(Transform root, out Bounds b)
        {
            b = default;
            if (root == null) return false;
            bool has = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return has;
        }

        private static float OverlapVolume(Bounds a, Bounds b, float margin = 0.002f)
        {
            float ox = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x) - margin;
            float oy = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y) - margin;
            float oz = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z) - margin;
            if (ox <= 0f || oy <= 0f || oz <= 0f) return 0f;
            return ox * oy * oz;
        }

        /// <summary>Runs the P1 sword-rack clipping checks across fill counts 1..MaxRackSlots.</summary>
        public static void RunChecks(ForgeGameController ctrl, Action<bool, string> check, Action<string> info)
        {
            var rackSt = ctrl != null ? ctrl.swordRackStation : UnityEngine.Object.FindObjectOfType<SwordRackStation>(true);
            if (rackSt == null)
            {
                check(false, "P1 rack: SwordRackStation present");
                return;
            }

            // Collect obstacle bounds: rack frame parts (excluding Rack_Base which swords stand above) + west wall
            string[] obstacleNames = { "Rack_BarTop", "Rack_BarMid", "Rack_PostL", "Rack_PostR", "Chute_FrameBot", "Chute_Lip" };
            var obstacles = new List<(string name, Bounds bounds)>();
            foreach (string n in obstacleNames)
            {
                Transform t = rackSt.transform.Find(n);
                if (t == null)
                {
                    // Search nested under Station_SwordChute
                    foreach (Transform ch in rackSt.GetComponentsInChildren<Transform>(true))
                    {
                        if (ch.name == n) { t = ch; break; }
                    }
                }
                if (t != null && TryComputeWorldBounds(t, out Bounds ob))
                {
                    obstacles.Add((n, ob));
                    info($"P1 rack obstacle {n}: min={ob.min:F3} max={ob.max:F3}");
                }
            }
            var wallGo = GameObject.Find("Wall_West_RelicShelf");
            if (wallGo != null && TryComputeWorldBounds(wallGo.transform, out Bounds wallB))
            {
                obstacles.Add(("Wall_West_RelicShelf", wallB));
                info($"P1 rack obstacle Wall_West_RelicShelf: max.x={wallB.max.x:F3}");
            }
            Bounds rackBaseB = default;
            bool hasBase = TryComputeWorldBounds(rackSt.transform.Find("Rack_Base"), out rackBaseB);
            if (hasBase) info($"P1 rack base: min={rackBaseB.min:F3} max={rackBaseB.max:F3}");

            // Create a dedicated test engine and fill 1..MaxRackSlots swords
            var testEng = new ForgeEngine();
            while (testEng.State.Swords.Count < SwordRackStation.MaxRackSlots)
            {
                testEng.State.Swords.Add(new Sword
                {
                    Id = 1000 + testEng.State.Swords.Count,
                    BaseValue = ForgeData.BaseSwordValue,
                    Level = testEng.State.Swords.Count,
                    PeakLevel = testEng.State.Swords.Count,
                    Lane = (DeliveryLane)(testEng.State.Swords.Count % 3)
                });
            }

            // Test fill counts 1..6
            bool allFillCountsMatch = true;
            for (int n = 1; n <= SwordRackStation.MaxRackSlots; n++)
            {
                var subEng = new ForgeEngine();
                subEng.State.Swords.Clear();
                for (int k = 0; k < n; k++) subEng.State.Swords.Add(testEng.State.Swords[k].Clone());
                rackSt.RefreshRackSwords(subEng, SwordCarryLocation.OnSwordRack);
                if (rackSt.VisibleSwordCount != n) allFillCountsMatch = false;
            }
            check(allFillCountsMatch, $"P1 rack: fill 1..{SwordRackStation.MaxRackSlots} swords shows exact visible count");

            // Full 6-sword rack geometry & non-overlap verification
            rackSt.RefreshRackSwords(testEng, SwordCarryLocation.OnSwordRack);
            Physics.SyncTransforms();

            var swordBounds = new List<(int slot, Bounds bounds)>();
            int frameClipCount = 0;
            int wallClipCount = 0;
            int baseClipCount = 0;
            var clipDetails = new List<string>();

            for (int s = 0; s < SwordRackStation.MaxRackSlots; s++)
            {
                Transform slotRoot = rackSt.slotRoots[s];
                if (!TryComputeWorldBounds(slotRoot, out Bounds sb))
                {
                    check(false, $"P1 rack: slot {s} has visible renderer bounds");
                    continue;
                }
                swordBounds.Add((s, sb));
                info($"P1 rack slot[{s}] local={slotRoot.localPosition:F3} worldMin={sb.min:F3} worldMax={sb.max:F3} size={sb.size:F3}");

                foreach (var ob in obstacles)
                {
                    float ov = OverlapVolume(sb, ob.bounds);
                    if (ov > 0f)
                    {
                        if (ob.name == "Wall_West_RelicShelf") wallClipCount++;
                        else frameClipCount++;
                        clipDetails.Add($"slot[{s}]x{ob.name}(vol={ov:F5})");
                    }
                }
                if (hasBase && sb.min.y < rackBaseB.max.y - 0.02f)
                {
                    baseClipCount++;
                    clipDetails.Add($"slot[{s}] below Rack_Base top ({sb.min.y:F3} < {rackBaseB.max.y:F3})");
                }
            }

            int swordOverlapCount = 0;
            for (int i = 0; i < swordBounds.Count; i++)
            {
                for (int j = i + 1; j < swordBounds.Count; j++)
                {
                    float ov = OverlapVolume(swordBounds[i].bounds, swordBounds[j].bounds);
                    if (ov > 0f)
                    {
                        swordOverlapCount++;
                        clipDetails.Add($"slot[{swordBounds[i].slot}]xslot[{swordBounds[j].slot}](vol={ov:F5})");
                    }
                }
            }

            string detailStr = clipDetails.Count > 0 ? string.Join(", ", clipDetails) : "none";
            check(frameClipCount == 0, $"P1 rack: 0 swords clip into rack bars/posts/chute (clips={frameClipCount}; {detailStr})");
            check(wallClipCount == 0, $"P1 rack: 0 swords clip into west wall (clips={wallClipCount})");
            check(baseClipCount == 0, $"P1 rack: all swords sit cleanly above Rack_Base (clips={baseClipCount})");
            check(swordOverlapCount == 0, $"P1 rack: 0 sword-to-sword bounds overlaps across all {SwordRackStation.MaxRackSlots} slots (overlaps={swordOverlapCount}; {detailStr})");

            // Restore controller's live engine rack state
            if (ctrl != null && ctrl.Engine != null)
                rackSt.RefreshRackSwords(ctrl.Engine, ctrl.SwordLocation);
        }


        /// <summary>Updates ONLY Station_SwordRack frame & slot transforms in WorkshopMain.unity to match BuildSwordRack().</summary>
        public static void ApplyRackLayoutToScene()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var rackGo = GameObject.Find("Station_SwordRack");
            if (rackGo == null) throw new Exception("Station_SwordRack not found");

            var baseCol = rackGo.GetComponent<BoxCollider>();
            if (baseCol != null)
            {
                baseCol.center = new Vector3(0f, 0.45f, 0.04f);
                baseCol.size = new Vector3(1.82f, 0.90f, 0.52f);
            }

            void SetPart(string name, Vector3 pos, Vector3 scale)
            {
                Transform t = rackGo.transform.Find(name);
                if (t == null) throw new Exception(name + " not found");
                t.localPosition = pos;
                t.localScale = scale;
            }
            SetPart("Rack_Base",   new Vector3(0f,     0.08f, 0f),    new Vector3(1.82f, 0.16f, 0.52f));
            SetPart("Rack_PostL",  new Vector3(-0.84f, 0.85f, 0.18f), new Vector3(0.10f, 1.56f, 0.12f));
            SetPart("Rack_PostR",  new Vector3(0.84f,  0.85f, 0.18f), new Vector3(0.10f, 1.56f, 0.12f));
            SetPart("Rack_BarTop", new Vector3(0f,     1.24f, 0.18f), new Vector3(1.70f, 0.08f, 0.08f));
            SetPart("Rack_BarMid", new Vector3(0f,     0.56f, 0.18f), new Vector3(1.70f, 0.08f, 0.08f));

            float[] xs = new float[] { -0.52f, 0.00f, 0.52f };
            for (int i = 0; i < SwordRackStation.MaxRackSlots; i++)
            {
                Transform slot = rackGo.transform.Find("RackSwordSlot_" + i);
                if (slot == null) throw new Exception("RackSwordSlot_" + i + " not found");
                bool front = i < 3;
                slot.localPosition = new Vector3(xs[i % 3], 0.78f, front ? -0.17f : 0.02f);
                var sc = slot.GetComponent<BoxCollider>();
                if (sc != null)
                {
                    sc.center = new Vector3(0f, 0.14f, 0f);
                    sc.size = new Vector3(0.36f, 1.24f, 0.16f);
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[RackProbe] Saved updated Station_SwordRack layout to WorkshopMain.unity");
        }

        public static void RunStandaloneCli()
        {
            string outDir = ResolveOutDir();
            Directory.CreateDirectory(outDir);
            string prefix = GetArg("-shotPrefix", "after");
            bool allowFail = string.Equals(GetArg("-allowFail", "false"), "true", StringComparison.OrdinalIgnoreCase);
            bool runWebglCompile = string.Equals(GetArg("-webglCompile", "false"), "true", StringComparison.OrdinalIgnoreCase);

            var log = new StringBuilder();
            int pass = 0, fail = 0;
            void Check(bool ok, string what)
            {
                if (ok) pass++; else fail++;
                string line = $"[RackProbe] {(ok ? "PASS" : "FAIL")} {what}";
                log.AppendLine(line);
                Debug.Log(line);
            }
            void Info(string s)
            {
                log.AppendLine("[RackProbe] INFO " + s);
                Debug.Log("[RackProbe] INFO " + s);
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            var camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            var cam = camRig != null ? camRig.GetComponentInChildren<Camera>(true) : Camera.main;
            var hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();

            var engine = new ForgeEngine();
            ctrl.InitializeForProbe(engine);
            hud.Bind(ctrl);
            hud.ApplySafeArea();

            // Apply runtime lighting lift for realistic screenshots
            var liftMethod = typeof(WorkshopSceneDressing).GetMethod("ApplyRuntimeLightingLift",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (liftMethod != null) liftMethod.Invoke(null, null);

            RunChecks(ctrl, Check, Info);

            // Populate 6 swords on the rack and capture 20:9 (1600x720) & 19.5:9 (1560x720) screenshots (front & angled)
            while (engine.State.Swords.Count < SwordRackStation.MaxRackSlots)
            {
                engine.State.Swords.Add(new Sword
                {
                    Id = 2000 + engine.State.Swords.Count,
                    BaseValue = ForgeData.BaseSwordValue,
                    Level = engine.State.Swords.Count * 2,
                    PeakLevel = engine.State.Swords.Count * 2,
                    Lane = (DeliveryLane)(engine.State.Swords.Count % 3)
                });
            }
            ctrl.swordRackStation.RefreshRackSwords(engine, SwordCarryLocation.OnSwordRack);

            var origMode = hudCanvas.renderMode;
            var origCam = hudCanvas.worldCamera;
            var origPlane = hudCanvas.planeDistance;
            try
            {
                void Capture(string fileName, int w, int h)
                {
                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    rt.antiAliasing = 4;
                    cam.targetTexture = rt;
                    cam.aspect = (float)w / h;
                    hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    hudCanvas.worldCamera = cam;
                    hudCanvas.planeDistance = 0.5f;
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                    RenderTexture.active = prev;
                    UnityEngine.Object.DestroyImmediate(tex);
                    cam.targetTexture = null;
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }

                // 1) Front view of full 6-sword rack
                camRig.transform.position = new Vector3(-1.85f, 1.25f, -1.45f);
                camRig.LookAtWorldPointImmediate(new Vector3(-3.72f, 0.95f, -1.45f));
                ctrl.RefreshAll();
                Capture($"{prefix}_rack_6swords_front_20x9_1600x720.png", 1600, 720);
                Capture($"{prefix}_rack_6swords_front_19p5x9_1560x720.png", 1560, 720);

                // 2) Angled side-3/4 view clearly showing bar/sword/wall clearance
                camRig.transform.position = new Vector3(-2.35f, 1.28f, -0.15f);
                camRig.LookAtWorldPointImmediate(new Vector3(-3.72f, 0.92f, -1.45f));
                ctrl.RefreshAll();
                Capture($"{prefix}_rack_6swords_angle_20x9_1600x720.png", 1600, 720);
            }
            finally
            {
                cam.targetTexture = null;
                hudCanvas.renderMode = origMode;
                hudCanvas.worldCamera = origCam;
                hudCanvas.planeDistance = origPlane;
            }

            if (runWebglCompile)
            {
                string compileDir = Path.Combine(Path.GetTempPath(), "forgetax_p1_rack_webgl_compile");
                if (Directory.Exists(compileDir)) Directory.Delete(compileDir, true);
                Directory.CreateDirectory(compileDir);
                var settings = new ScriptCompilationSettings
                {
                    group = BuildTargetGroup.WebGL,
                    target = BuildTarget.WebGL,
                    extraScriptingDefines = new[] { "WEIXINMINIGAME" }
                };
                var compRes = PlayerBuildInterface.CompilePlayerScripts(settings, compileDir);
                int asmCount = compRes.assemblies != null ? compRes.assemblies.Count : 0;
                Check(asmCount > 0, $"WebGL + WEIXINMINIGAME CompilePlayerScripts succeeded (assemblies={asmCount})");
                if (Directory.Exists(compileDir)) Directory.Delete(compileDir, true);
            }

            string summary = $"[RackProbe] SUMMARY ({prefix}): {pass} passed, {fail} failed";
            log.AppendLine(summary);
            Debug.Log(summary);
            File.WriteAllText(Path.Combine(outDir, $"p1_rack_probe_{prefix}.log"), log.ToString());
            if (!allowFail && fail > 0) throw new Exception(summary);
        }
    }
}
#endif
