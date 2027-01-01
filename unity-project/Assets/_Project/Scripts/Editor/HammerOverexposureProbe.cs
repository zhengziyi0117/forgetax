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
    /// P1 regression probe for FirstPersonHammerRig overexposure fix.
    /// Verifies all multi-submesh materials on BlacksmithHammer3D are mapped to ForgeTax/WorkshopLit,
    /// checks material emission/albedo/smoothness bounds, and measures rendered hammer-head luminance
    /// in the live forging camera view with a preheated hot sword on the anvil.
    /// Output directory is controlled via "-probeOut &lt;dir&gt;" (defaults to &lt;project&gt;/Logs/ProbeOutput).
    /// </summary>
    public static class HammerOverexposureProbe
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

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

        /// <summary>Runs the P1 hammer material + rendered luminance checks using an already-open scene/controller.</summary>
        public static void RunChecks(ForgeGameController ctrl, MinimalHudController hud, Action<bool, string> check, Action<string> info)
        {
            if (ctrl == null || ctrl.FirstPersonHammer == null)
            {
                check(false, "P1 hammer: FirstPersonHammerRig present");
                return;
            }

            // Prepare forging view with preheated hot sword on anvil and hammer equipped
            var eng = ctrl.Engine;
            var sw = eng.GetSelectedSword();
            if (sw != null)
            {
                sw.Preheated = true;
                sw.PreheatLeft = 3;
            }
            if (ctrl.SwordLocation == SwordCarryLocation.OnSwordRack)
                ctrl.OnPickUpSwordFromRack();
            ctrl.OnPlaceSwordOnAnvil();
            var dressingType = typeof(WorkshopSceneDressing);
            var liftMethod = dressingType.GetMethod("ApplyRuntimeLightingLift", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (liftMethod != null) liftMethod.Invoke(null, null);
            var camRig = ctrl.cameraRig;
            var anvilVis = ctrl.anvilSwordVisual;
            if (camRig != null)
            {
                camRig.transform.position = new Vector3(-0.74f, 1.66f, 1.15f);
                camRig.LookAtWorldPointImmediate(new Vector3(-0.74f, 1.05f, 2.48f));
            }
            var fpHammer = ctrl.FirstPersonHammer;
            ctrl.UpdateFirstPersonHammerEquipState(immediate: true);
            fpHammer.SetPoseForScreenshot(true, 0f);
            ctrl.RefreshAll();

            // 1. Verify EVERY submesh material slot on FirstPersonHammerRig uses ForgeTax/WorkshopLit (no leftover URP Lit .mtl)
            Transform vmRoot = fpHammer.transform.Find("FirstPersonHammer_Viewmodel");
            var renderers = vmRoot != null ? vmRoot.GetComponentsInChildren<Renderer>(true) : fpHammer.GetComponentsInChildren<Renderer>(true);
            int totalSlots = 0;
            int workshopLitSlots = 0;
            var slotSummary = new List<string>();
            Material ironMat = null;
            Material brassMat = null;

            foreach (var r in renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    totalSlots++;
                    Material m = mats[i];
                    string shName = m != null && m.shader != null ? m.shader.name : "null";
                    string mName = m != null ? m.name : "null";
                    slotSummary.Add($"{r.gameObject.name}[{i}]={mName}({shName})");
                    if (shName == "ForgeTax/WorkshopLit") workshopLitSlots++;
                    if (mName.IndexOf("Iron", StringComparison.OrdinalIgnoreCase) >= 0) ironMat = m;
                    if (mName.IndexOf("Brass", StringComparison.OrdinalIgnoreCase) >= 0) brassMat = m;
                }
            }
            info("P1 hammer material slots: " + string.Join("; ", slotSummary));
            check(totalSlots >= 4 && workshopLitSlots == totalSlots,
                $"P1 hammer: all submesh material slots mapped to ForgeTax/WorkshopLit ({workshopLitSlots}/{totalSlots})");

            // 2. Material emission/color/smoothness checks on ForgedIron & BrassCollar
            if (ironMat != null)
            {
                Color c = ironMat.HasProperty(BaseColorId) ? ironMat.GetColor(BaseColorId) : ironMat.GetColor(ColorId);
                Color em = ironMat.HasProperty(EmissionColorId) ? ironMat.GetColor(EmissionColorId) : Color.black;
                float sm = ironMat.HasProperty(SmoothnessId) ? ironMat.GetFloat(SmoothnessId) : 0f;
                float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                float emMax = Mathf.Max(em.r, Mathf.Max(em.g, em.b));
                check(emMax <= 0.01f && lum <= 0.20f && sm <= 0.36f,
                    $"P1 hammer iron material dark & non-emissive (lum={lum:F3}, emMax={emMax:F3}, smooth={sm:F2})");
            }
            else
            {
                check(false, "P1 hammer: Mat_FPHammer_ForgedIron assigned to hammer head submesh");
            }

            if (brassMat != null)
            {
                Color em = brassMat.HasProperty(EmissionColorId) ? brassMat.GetColor(EmissionColorId) : Color.black;
                float emMax = Mathf.Max(em.r, Mathf.Max(em.g, em.b));
                check(emMax <= 0.01f, $"P1 hammer brass material non-emissive (emMax={emMax:F3})");
            }
            else
            {
                check(false, "P1 hammer: Mat_FPHammer_BrassCollar assigned to brass submesh");
            }

            // 3. Rendered frame hammer-head luminance measurement (1600x720)
            Camera cam = camRig != null ? camRig.GetComponentInChildren<Camera>(true) : Camera.main;
            Canvas hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();
            if (cam != null)
            {
                MeasureHammerLuminance(cam, hudCanvas, fpHammer, out float avgLum, out float whiteFrac, out int sampledPx);
                info($"P1 hammer rendered head luminance: avgLum={avgLum:F3}, whiteFrac(>0.90)={whiteFrac:P1}, sampledPx={sampledPx}");
                check(sampledPx >= 200 && avgLum >= 0.05f && avgLum <= 0.45f && whiteFrac < 0.05f,
                    $"P1 hammer rendered head is dark forged iron (avgLum={avgLum:F3}, whiteFrac={whiteFrac:P1}, px={sampledPx})");
            }
            else
            {
                check(false, "P1 hammer: camera available for luminance check");
            }

            // 4. Heated sword preheat state remains active
            check(sw != null && sw.Preheated && anvilVis != null && anvilVis.IsSwordVisibleOnAnvil,
                $"P1 hammer: preheated sword remains visible & hot on anvil (preheated={sw?.Preheated}, visible={anvilVis?.IsSwordVisibleOnAnvil})");
        }

        private static void MeasureHammerLuminance(
            Camera cam,
            Canvas hudCanvas,
            FirstPersonHammerRig fpHammer,
            out float avgLum,
            out float whiteFrac,
            out int sampledPx)
        {
            const int W = 1600, H = 720;
            var origMode = hudCanvas != null ? hudCanvas.renderMode : RenderMode.ScreenSpaceOverlay;
            var origCam = hudCanvas != null ? hudCanvas.worldCamera : null;
            var origPlane = hudCanvas != null ? hudCanvas.planeDistance : 1f;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.aspect = (float)W / H;
            // Render pure 3D view without HUD/modal occlusion so luminance reflects actual hammer shading
            if (hudCanvas != null) hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            // Project the actual iron hammer-head submesh vertices under FirstPersonHammer_Viewmodel to screen space
            Transform vmRoot = fpHammer.transform.Find("FirstPersonHammer_Viewmodel");
            var mf = vmRoot != null ? vmRoot.GetComponentInChildren<MeshFilter>(true) : fpHammer.GetComponentInChildren<MeshFilter>(true);
            var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            float minX = W, minY = H, maxX = 0, maxY = 0;
            if (mf != null && mf.sharedMesh != null)
            {
                var mesh = mf.sharedMesh;
                var verts = mesh.vertices;
                Transform tr = mf.transform;
                int ironSubmesh = mesh.subMeshCount > 3 ? 3 : 0;
                if (mr != null && mr.sharedMaterials != null)
                {
                    for (int s = 0; s < mr.sharedMaterials.Length && s < mesh.subMeshCount; s++)
                    {
                        if (mr.sharedMaterials[s] != null && mr.sharedMaterials[s].name.IndexOf("iron", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ironSubmesh = s;
                            break;
                        }
                    }
                }
                int[] tris = mesh.GetTriangles(ironSubmesh);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 vp = cam.WorldToViewportPoint(tr.TransformPoint(verts[tris[i]]));
                    if (vp.z <= 0f) continue;
                    float sx = vp.x * W;
                    float sy = vp.y * H;
                    if (sx < minX) minX = sx;
                    if (sx > maxX) maxX = sx;
                    if (sy < minY) minY = sy;
                    if (sy > maxY) maxY = sy;
                }
            }

            // Inset slightly to sample interior hammer head pixels rather than background border
            float padX = (maxX - minX) * 0.18f;
            float padY = (maxY - minY) * 0.18f;
            int x0 = Mathf.Clamp(Mathf.RoundToInt(minX + padX), 0, W - 1);
            int x1 = Mathf.Clamp(Mathf.RoundToInt(maxX - padX), 0, W - 1);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(minY + padY), 0, H - 1);
            int y1 = Mathf.Clamp(Mathf.RoundToInt(maxY - padY), 0, H - 1);

            double sumLum = 0;
            int count = 0;
            int white = 0;
            for (int y = y0; y <= y1; y += 2)
            {
                for (int x = x0; x <= x1; x += 2)
                {
                    Color c = tex.GetPixel(x, y);
                    float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                    sumLum += lum;
                    count++;
                    if (lum > 0.90f) white++;
                }
            }
            avgLum = count > 0 ? (float)(sumLum / count) : 0f;
            whiteFrac = count > 0 ? (float)white / count : 0f;
            sampledPx = count;

            UnityEngine.Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            if (hudCanvas != null)
            {
                hudCanvas.renderMode = origMode;
                hudCanvas.worldCamera = origCam;
                hudCanvas.planeDistance = origPlane;
            }
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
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
                string line = $"[HammerProbe] {(ok ? "PASS" : "FAIL")} {what}";
                log.AppendLine(line);
                Debug.Log(line);
            }
            void Info(string s)
            {
                log.AppendLine("[HammerProbe] INFO " + s);
                Debug.Log("[HammerProbe] INFO " + s);
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();

            var ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>(true);
            var hud = UnityEngine.Object.FindObjectOfType<MinimalHudController>(true);
            var camRig = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
            var anvilVis = UnityEngine.Object.FindObjectOfType<AnvilSwordVisual>(true);
            var cam = camRig != null ? camRig.GetComponentInChildren<Camera>(true) : Camera.main;
            var hudCanvas = GameObject.Find("MinimalHUD_Canvas")?.GetComponent<Canvas>();

            var engine = new ForgeEngine();
            ctrl.InitializeForProbe(engine);
            hud.Bind(ctrl);
            hud.ApplySafeArea();

            // Select a starter relic and preheat sword on anvil
            if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
            var sw = engine.GetSelectedSword();
            sw.Preheated = true;
            sw.PreheatLeft = 3;
            ctrl.OnPickUpSwordFromRack();
            ctrl.OnPlaceSwordOnAnvil();

            RunChecks(ctrl, hud, Check, Info);

            // Capture 20:9 (1600x720) and 19.5:9 (1560x720) shots: idle preheat & mid-strike with hot sword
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

                // 1) Idle preheat forging view (hot sword on anvil)
                camRig.transform.position = new Vector3(-0.74f, 1.66f, 1.15f);
                camRig.LookAtWorldPointImmediate(new Vector3(-0.74f, 1.05f, 2.48f));
                ctrl.UpdateFirstPersonHammerEquipState(immediate: true);
                ctrl.RefreshAll();
                Capture($"{prefix}_anvil_idle_20x9_1600x720.png", 1600, 720);
                Capture($"{prefix}_anvil_idle_19p5x9_1560x720.png", 1560, 720);

                // 2) Mid-strike forging view with hot sword & spark burst
                anvilVis.PoseHitFrameForCapture(StrikeOutcome.GreatSuccess);
                ctrl.FirstPersonHammer.SetPoseForScreenshot(true, 0.72f);
                ctrl.RefreshAll();
                Capture($"{prefix}_anvil_midstrike_20x9_1600x720.png", 1600, 720);
                Capture($"{prefix}_anvil_midstrike_19p5x9_1560x720.png", 1560, 720);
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
                string compileDir = Path.Combine(Path.GetTempPath(), "forgetax_p1_hammer_webgl_compile");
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

            string summary = $"[HammerProbe] SUMMARY ({prefix}): {pass} passed, {fail} failed";
            log.AppendLine(summary);
            Debug.Log(summary);
            File.WriteAllText(Path.Combine(outDir, $"p1_hammer_probe_{prefix}.log"), log.ToString());
            if (!allowFail && fail > 0) throw new Exception(summary);
        }
    }
}
#endif
