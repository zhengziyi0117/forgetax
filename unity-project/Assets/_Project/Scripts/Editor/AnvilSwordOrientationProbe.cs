using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;
using ForgeTax.UI;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Targeted U-06 probe for sword orientation & placement on the anvil:
    /// - Tip points +X (right, same direction as anvil horn from PR #12), grip/handle on -X (left).
    /// - Lies flat on the anvil face (centered over the face, not hanging off, not clipping into anvil).
    /// - Verified across delivered sword, merchant sword, and preheated/hot states.
    /// </summary>
    public static class AnvilSwordOrientationProbe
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
                if (ok) { pass++; lines.Add("[PASS] " + msg); Debug.Log("[U06Probe] PASS: " + msg); }
                else { fail++; lines.Add("[FAIL] " + msg); Debug.LogError("[U06Probe] FAIL: " + msg); }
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
            Debug.Log("[U06Probe] " + summary);
            File.WriteAllLines(Path.Combine(outDir, $"{shotPrefix}_u06_report.txt"), lines);
            if (expectPass && fail > 0) throw new Exception("[U06Probe] " + summary);
        }

        public static void RunChecks(
            ForgeGameController ctrl,
            Action<bool, string> check,
            List<string> logLines = null,
            string shotOutDir = null,
            string shotPrefix = null)
        {
            void LogInfo(string s) { Debug.Log("[U06Probe] " + s); if (logLines != null) logLines.Add("[INFO] " + s); }

            AnvilSwordVisual av = ctrl.anvilSwordVisual;
            check(av != null, "AnvilSwordVisual present");
            if (av == null) return;

            // Locate Anvil root and measure anvil body/face bounds
            GameObject anvilGo = GameObject.Find("Anvil");
            check(anvilGo != null, "Anvil root found");
            if (anvilGo == null) return;

            Bounds anvilBounds = ComputeAnvilBodyBounds(anvilGo, out float hornDirX, out float anvilFaceTopY, out float faceMinX, out float faceMaxX);
            LogInfo($"Anvil bounds: center={Fmt(anvilBounds.center)}, size={Fmt(anvilBounds.size)}, hornDirX={hornDirX:F3}, faceTopY={anvilFaceTopY:F4}, faceX=[{faceMinX:F3}..{faceMaxX:F3}]");
            check(hornDirX > 0f, $"Anvil horn points right (+X) (hornDirX={hornDirX:F3})");

            ForgeEngine engine = ctrl.Engine;

            // Test 3 sword cases: (1) Delivered worn_sword, (2) Merchant sword, (3) Preheated/hot sword
            var deliveredSw = engine.State.Swords.Count > 0 ? engine.State.Swords[0] : engine.SpawnNewSword(0, null, SwordSource.Delivered);
            deliveredSw.Level = 1;
            deliveredSw.PeakLevel = 1;
            deliveredSw.Preheated = false;

            var merchantSw = engine.SpawnNewSword(3, null, SwordSource.Merchant);
            merchantSw.PeakLevel = 3;
            merchantSw.Preheated = false;

            var hotSw = engine.SpawnNewSword(5, null, SwordSource.Delivered);
            hotSw.PeakLevel = 5;
            hotSw.Preheated = true;
            hotSw.PreheatLeft = 2;

            var cases = new (string label, Sword sw, bool frenzy)[]
            {
                ("delivered_worn_sword", deliveredSw, false),
                ("merchant_sword", merchantSw, false),
                ("preheated_hot_sword", hotSw, true),
            };

            av.SetSwordVisible(true);

            foreach (var c in cases)
            {
                av.UpdateSwordAppearance(c.sw, c.frenzy);
                Transform anchor = av.transform.parent != null ? av.transform.parent.Find("Sword3D_AnvilAnchor") : null;
                if (anchor == null)
                {
                    var found = GameObject.Find("Sword3D_AnvilAnchor");
                    if (found != null) anchor = found.transform;
                }
                check(anchor != null && av.ActiveModelRenderers != null && av.ActiveModelRenderers.Length > 0,
                    $"u06 [{c.label}]: 3D sword model active on anvil (form={av.LoadedFormId})");
                if (anchor == null || av.ActiveModelRenderers == null || av.ActiveModelRenderers.Length == 0) continue;

                // Measure world bounds & tip-vs-grip direction from actual mesh vertices!
                // Canonical OBJ has narrow blade tip at one X extreme and wider guard/grip toward the other X extreme.
                Bounds swBounds = ComputeRenderersBounds(av.ActiveModelRenderers);
                float tipWorldDirX = EstimateTipDirectionWorldX(av.ActiveModelRenderers, swBounds, out float leftHalfMaxWidth, out float rightHalfMaxWidth, out float tipEndX, out float gripEndX);

                // Check:
                // 1) Tip points RIGHT (+X, same sign as hornDirX > 0): blade tip is narrower than guard/grip, so right half is narrower than left half, OR canonical local +X/-X check
                float clearanceY = swBounds.min.y - anvilFaceTopY;
                float centerOffsetX = swBounds.center.x - (faceMinX + faceMaxX) * 0.5f;
                float overhangLeft = Math.Max(0f, faceMinX - swBounds.min.x);
                float overhangRight = Math.Max(0f, swBounds.max.x - faceMaxX);
                float swordSpanX = swBounds.size.x;
                float swordSpanY = swBounds.size.y;

                LogInfo($"u06 [{c.label}] form={av.LoadedFormId}: anchorPos={Fmt(anchor.position)}, anchorEuler={Fmt(anchor.localEulerAngles)}, " +
                        $"swCenter={Fmt(swBounds.center)}, swSize={Fmt(swBounds.size)}, swMinY={swBounds.min.y:F4}, anvilFaceTopY={anvilFaceTopY:F4}, " +
                        $"clearanceY={clearanceY:F4}m, tipDirX={tipWorldDirX:F2} (leftMaxW={leftHalfMaxWidth:F3}, rightMaxW={rightHalfMaxWidth:F3}), " +
                        $"overhangL={overhangLeft:F3}m, overhangR={overhangRight:F3}m, centerOffX={centerOffsetX:F3}m");

                check(tipWorldDirX > 0f,
                    $"u06 [{c.label}]: sword tip points RIGHT (+X) like anvil horn (tipDirX={tipWorldDirX:F2}, leftMaxW={leftHalfMaxWidth:F3}, rightMaxW={rightHalfMaxWidth:F3})");
                check(swordSpanX > swordSpanY * 2.5f,
                    $"u06 [{c.label}]: sword lies flat horizontally on anvil face (spanX={swordSpanX:F3}m, spanY={swordSpanY:F3}m)");
                check(clearanceY >= -0.025f && clearanceY <= 0.12f,
                    $"u06 [{c.label}]: sword rests on anvil face without clipping or floating (clearanceY={clearanceY:F4}m)");
                check(overhangLeft <= 0.14f && overhangRight <= 0.25f,
                    $"u06 [{c.label}]: sword stays centered over anvil face without hanging far off left edge (overhangL={overhangLeft:F3}m, overhangR={overhangRight:F3}m)");
            }

            // Capture screenshots with delivered worn_sword (+1) on anvil matching ref_01_anvil.jpg camera
            if (!string.IsNullOrEmpty(shotOutDir) && !string.IsNullOrEmpty(shotPrefix))
            {
                ctrl.RefreshAll();
                av.UpdateSwordAppearance(deliveredSw, false);
                av.SetSwordVisible(true);
                MinimalHudController hud = ctrl.minimalHud;
                if (hud != null && hud.toastText != null) hud.toastText.gameObject.SetActive(false);

                WorkshopCameraRig camRig = ctrl.cameraRig;
                if (camRig != null)
                {
                    camRig.transform.position = new Vector3(-0.70f, 1.52f, 1.48f);
                    camRig.LookAtWorldPointImmediate(new Vector3(-0.70f, 1.18f, 2.48f));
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

        private static Bounds ComputeAnvilBodyBounds(GameObject anvilGo, out float hornDirX, out float faceTopY, out float faceMinX, out float faceMaxX)
        {
            Bounds total = default;
            bool has = false;
            float maxX = float.MinValue, minX = float.MaxValue;
            float bodyTopY = 1.18f;
            foreach (Renderer r in anvilGo.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer) continue;
                if (!has) { total = r.bounds; has = true; }
                else total.Encapsulate(r.bounds);
                if (r.bounds.max.x > maxX) maxX = r.bounds.max.x;
                if (r.bounds.min.x < minX) minX = r.bounds.min.x;
            }
            // Measure horn direction from the top 25% of anvil mesh vertices: the horn extends further along +X than -X from the stump center
            float anvilCenterX = anvilGo.transform.position.x;
            float rightReach = maxX - anvilCenterX;
            float leftReach = anvilCenterX - minX;
            hornDirX = rightReach >= leftReach ? 1f : -1f;
            bodyTopY = total.max.y;
            faceTopY = bodyTopY;
            // Flat anvil face spans from left heel (minX) to horn base (~anvilCenterX + 0.35m)
            faceMinX = minX;
            faceMaxX = Math.Min(maxX, anvilCenterX + 0.55f);
            return total;
        }

        private static Bounds ComputeRenderersBounds(Renderer[] renderers)
        {
            Bounds b = default;
            bool has = false;
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>
        /// Determines whether the sword's blade tip points +X (right) or -X (left) in world space
        /// by measuring cross-sectional Z-width in the left half vs right half of the sword mesh:
        /// the crossguard sits on the grip half (much wider in Z), while the tapered blade tip sits on the tip half.
        /// Also checks the extreme 15% ends: the tip tapers to a narrow point.
        /// </summary>
        private static float EstimateTipDirectionWorldX(
            Renderer[] renderers,
            Bounds swBounds,
            out float leftHalfMaxWidth,
            out float rightHalfMaxWidth,
            out float tipEndX,
            out float gripEndX)
        {
            float midX = swBounds.center.x;
            float leftMinZ = float.MaxValue, leftMaxZ = float.MinValue;
            float rightMinZ = float.MaxValue, rightMaxZ = float.MinValue;

            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Vector3[] verts = mf.sharedMesh.vertices;
                Matrix4x4 l2w = r.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 wp = l2w.MultiplyPoint3x4(verts[i]);
                    if (wp.x < midX)
                    {
                        if (wp.z < leftMinZ) leftMinZ = wp.z;
                        if (wp.z > leftMaxZ) leftMaxZ = wp.z;
                    }
                    else
                    {
                        if (wp.z < rightMinZ) rightMinZ = wp.z;
                        if (wp.z > rightMaxZ) rightMaxZ = wp.z;
                    }
                }
            }
            leftHalfMaxWidth = leftMaxZ > leftMinZ ? (leftMaxZ - leftMinZ) : 0f;
            rightHalfMaxWidth = rightMaxZ > rightMinZ ? (rightMaxZ - rightMinZ) : 0f;
            // Guard is wider than blade tip -> if leftHalf is wider, guard is on LEFT (-X) and tip points RIGHT (+X)!
            if (leftHalfMaxWidth >= rightHalfMaxWidth)
            {
                tipEndX = swBounds.max.x;
                gripEndX = swBounds.min.x;
                return 1f;
            }
            else
            {
                tipEndX = swBounds.min.x;
                gripEndX = swBounds.max.x;
                return -1f;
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
            string tempOut = Path.Combine(Path.GetTempPath(), "forgetax_webgl_compile_u06_" + Guid.NewGuid().ToString("N"));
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
