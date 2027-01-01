#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using ForgeTax.Core;
using ForgeTax.Workshop;
using Debug = UnityEngine.Debug;

namespace ForgeTax.Editor
{
    /// <summary>
    /// U-17: staggered brick walls, baked warm falloff and unchanged rendering budget.
    /// -u17RecordBaseline records the same measurements on an unmodified checkout.
    /// </summary>
    public static class BrickWallProbe
    {
        [Serializable]
        public class Sample
        {
            public string pose;
            public int width, height;
            public int drawCalls, batches, setPassCalls, triangles;
            public int visibleDrawCalls, visibleTriangles;
            public int estimatedBatches, estimatedSetPassCalls;
            public int glDrawCalls, glTriangles, glProgramChanges;
            public long textureBytes, wallTextureBytes;
            public double frameMs;
        }

        [Serializable]
        public class Report
        {
            public int lights, activeLights, materials, colliderCount;
            public List<Sample> samples = new List<Sample>();
        }

        private static readonly string[] Walls =
        {
            "Wall_North_Anvil", "Wall_East_FurnaceGhost", "Wall_South_DragonVending", "Wall_West_RelicShelf"
        };

        // Measurements recorded on main 18f92a0.
        private const string MainBaselineJson = @"{""lights"":25,""activeLights"":18,""materials"":57,""colliderCount"":157,""samples"":[{""pose"":""north"",""width"":1600,""height"":720,""drawCalls"":0,""batches"":0,""setPassCalls"":0,""triangles"":0,""visibleDrawCalls"":105,""visibleTriangles"":12564,""estimatedBatches"":3,""estimatedSetPassCalls"":2,""glDrawCalls"":105,""glTriangles"":12564,""glProgramChanges"":2,""textureBytes"":21511256,""wallTextureBytes"":4196488,""frameMs"":173.633},{""pose"":""furnace"",""width"":1600,""height"":720,""drawCalls"":0,""batches"":0,""setPassCalls"":0,""triangles"":0,""visibleDrawCalls"":60,""visibleTriangles"":19660,""estimatedBatches"":2,""estimatedSetPassCalls"":2,""glDrawCalls"":60,""glTriangles"":19660,""glProgramChanges"":4,""textureBytes"":21511256,""wallTextureBytes"":4196488,""frameMs"":183.7724},{""pose"":""corner"",""width"":1600,""height"":720,""drawCalls"":0,""batches"":0,""setPassCalls"":0,""triangles"":0,""visibleDrawCalls"":69,""visibleTriangles"":5420,""estimatedBatches"":15,""estimatedSetPassCalls"":2,""glDrawCalls"":69,""glTriangles"":5420,""glProgramChanges"":2,""textureBytes"":21511256,""wallTextureBytes"":4196488,""frameMs"":160.92305},{""pose"":""north"",""width"":1560,""height"":720,""drawCalls"":0,""batches"":0,""setPassCalls"":0,""triangles"":0,""visibleDrawCalls"":104,""visibleTriangles"":12552,""estimatedBatches"":3,""estimatedSetPassCalls"":2,""glDrawCalls"":104,""glTriangles"":12552,""glProgramChanges"":2,""textureBytes"":21511256,""wallTextureBytes"":4196488,""frameMs"":179.8042},{""pose"":""furnace"",""width"":1560,""height"":720,""drawCalls"":0,""batches"":0,""setPassCalls"":0,""triangles"":0,""visibleDrawCalls"":60,""visibleTriangles"":19660,""estimatedBatches"":2,""estimatedSetPassCalls"":2,""glDrawCalls"":60,""glTriangles"":19660,""glProgramChanges"":4,""textureBytes"":21511256,""wallTextureBytes"":4196488,""frameMs"":177.48705},{""pose"":""corner"",""width"":1560,""height"":720,""drawCalls"":0,""batches"":0,""setPassCalls"":0,""triangles"":0,""visibleDrawCalls"":67,""visibleTriangles"":5396,""estimatedBatches"":15,""estimatedSetPassCalls"":2,""glDrawCalls"":67,""glTriangles"":5396,""glProgramChanges"":2,""textureBytes"":21511256,""wallTextureBytes"":4196488,""frameMs"":176.37445000000002}]}";

        public static void RunStandaloneCli()
        {
            string outDir = WorkshopGameplayProbe.ResolveProbeOutDir();
            Directory.CreateDirectory(outDir);
            bool baselineMode = HasArg("-u17RecordBaseline");
            string prefix = Arg("-shotPrefix") ?? (baselineMode ? "before" : "after");
            var lines = new List<string>();
            int pass = 0, fail = 0;
            Action<bool, string> check = (ok, msg) =>
            {
                if (ok) pass++; else fail++;
                lines.Add((ok ? "[PASS] " : "[FAIL] ") + msg);
            };
            Action<string> info = msg => lines.Add("[INFO] " + msg);

            CultureInfo oldCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
                UnityEngine.Random.InitState(17017);
                ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
                if (ctrl == null) throw new Exception("ForgeGameController not found");
                var engine = new ForgeEngine();
                engine.StartNewRun();
                ctrl.InitializeForProbe(engine);
                if (engine.State.StarterRelicChoices != null && engine.State.StarterRelicChoices.Count > 0)
                    ctrl.OnSelectStarterRelic(engine.State.StarterRelicChoices[0]);
                if (ctrl.SceneDressing != null) ctrl.SceneDressing.BuildDressingIfNeeded();
                ctrl.RefreshAll();

                Camera cam = Camera.main;
                WorkshopCameraRig rig = ctrl.cameraRig;
                if (cam == null || rig == null) throw new Exception("Camera or camera rig not found");

                Material wallMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_DarkForgeStone.mat");
                check(wallMat != null, "Wall material exists");
                if (wallMat == null) return;

                Shader shader = wallMat.shader;
                check(shader != null && shader.name == "ForgeTax/WorkshopLit" && shader.isSupported,
                    "Existing ForgeTax/WorkshopLit shader is supported");
                if (shader != null)
                {
                    ShaderUtil.CompilePass(wallMat, 0, true);
                    bool shaderError = false;
                    foreach (var m in ShaderUtil.GetShaderMessages(shader))
                    {
                        info("Shader message: " + m.severity + " " + m.message + " line " + m.line);
                        if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) shaderError = true;
                    }
                    check(!shaderError, "Wall shader has no compilation errors");
                }

                foreach (string wall in Walls)
                {
                    GameObject go = GameObject.Find(wall);
                    Renderer r = go != null ? go.GetComponent<Renderer>() : null;
                    check(r != null && r.enabled && r.sharedMaterials.Length == 1 && r.sharedMaterial == wallMat
                        && !r.HasPropertyBlock(), wall + " uses the shared wall material without a property block");
                }

                string[] props = { "_BaseMap", "_BumpMap", "_RoughnessMap" };
                string[] suffixes = { "albedo", "normal", "roughness" };
                for (int i = 0; i < props.Length; i++)
                {
                    string path = "Assets/_Project/Textures/Stylized/stone_block_" + suffixes[i] + ".jpg";
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    check(tex != null && wallMat.GetTexture(props[i]) == tex && tex.width == 1024 && tex.height == 1024,
                        props[i] + " uses existing 1024x1024 texture slot");
                    check(importer != null && importer.maxTextureSize <= 1024 && !importer.isReadable && !importer.mipmapEnabled
                        && importer.wrapMode == TextureWrapMode.Repeat,
                        props[i] + " preserves size limit, non-readable import, no mipmaps and repeat wrapping");
                }

                Vector2 tiling = wallMat.GetTextureScale("_BaseMap");
                check(tiling == new Vector2(2.8f, 1.6f), "Wall tiling preserved: " + tiling);
                check(wallMat.GetFloat("_Smoothness") <= 0.10f && wallMat.GetFloat("_Metallic") == 0f,
                    "Wall material remains matte and non-metallic");
                check(wallMat.passCount == 1, "Wall material has one forward pass (passes=" + wallMat.passCount + ")");

                if (!baselineMode)
                {
                    check(wallMat.HasProperty("_WallBakedLight") && Mathf.Approximately(wallMat.GetFloat("_WallBakedLight"), 1f),
                        "Baked-style warm falloff enabled on wall material");

                    // Decode the source without changing the non-readable runtime texture.
                    var source = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    try
                    {
                        source.LoadImage(File.ReadAllBytes("Assets/_Project/Textures/Stylized/stone_block_albedo.jpg"));
                        int staggered = 0;
                        string pattern = "";
                        Vector2[] joints = new Vector2[6];
                        for (int row = 0; row < 6; row++)
                        {
                            float v = 1f - (row + 0.5f) / 6f;
                            // Find the strongest periodic mortar pattern: period 1/4 of the texture.
                            float bestPhase = 0f, bestScore = float.MinValue;
                            for (int phase = 0; phase < 256; phase++)
                            {
                                float p = phase / 1024f;
                                float low = 0f, high = 0f;
                                for (int c = 0; c < 4; c++)
                                {
                                    low += source.GetPixelBilinear(Mathf.Repeat(p + c * .25f, 1f), v).grayscale;
                                    high += source.GetPixelBilinear(Mathf.Repeat(p + c * .25f + .125f, 1f), v).grayscale;
                                }
                                float score = high - low;
                                if (score > bestScore) { bestScore = score; bestPhase = p; }
                            }
                            joints[row] = new Vector2(bestPhase, bestScore);
                            pattern += " " + bestPhase.ToString("F3") + "/" + bestScore.ToString("F3");
                            if (row > 0)
                            {
                                float d = Mathf.Abs(joints[row].x - joints[row - 1].x);
                                d = Mathf.Min(d, .25f - d);
                                if (d > .08f && d < .17f && joints[row].y > .15f && joints[row - 1].y > .15f)
                                    staggered++;
                            }
                        }
                        info("Mortar joint phase/contrast per row:" + pattern);
                        check(staggered == 5, "Adjacent brick courses are offset by half a brick (" + staggered + "/5)");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(source); }
                }

                var report = new Report();
                foreach (Light l in UnityEngine.Object.FindObjectsOfType<Light>(true))
                {
                    report.lights++;
                    if (l.enabled && l.gameObject.activeInHierarchy) report.activeLights++;
                }
                report.colliderCount = UnityEngine.Object.FindObjectsOfType<Collider>(true).Length;
                var materials = new HashSet<Material>();
                var textures = new HashSet<Texture>();
                Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
                foreach (Renderer r in renderers)
                {
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null || !materials.Add(m)) continue;
                        foreach (string prop in m.GetTexturePropertyNames())
                        {
                            Texture t = m.GetTexture(prop);
                            if (t != null) textures.Add(t);
                        }
                    }
                }
                report.materials = materials.Count;
                long textureBytes = 0;
                foreach (Texture t in textures) textureBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
                long wallBytes = 0;
                var wallTextures = new HashSet<Texture>();
                for (int i = 0; i < props.Length; i++)
                {
                    Texture t = wallMat.GetTexture(props[i]);
                    if (t != null && wallTextures.Add(t))
                        wallBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
                }
                info($"Scene lights={report.lights}, active lights={report.activeLights}, materials={report.materials}, colliders={report.colliderCount}");
                info($"Scene material texture memory={textureBytes} bytes; wall texture memory={wallBytes} bytes");
                info("Graphics device: " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")");

                var urp = GraphicsSettings.currentRenderPipeline;
                if (urp != null)
                {
                    var so = new SerializedObject(urp);
                    SerializedProperty srp = so.FindProperty("m_UseSRPBatcher");
                    SerializedProperty limit = so.FindProperty("m_AdditionalLightsPerObjectLimit");
                    SerializedProperty shadows = so.FindProperty("m_AdditionalLightShadowsSupported");
                    check(srp != null && srp.boolValue, "SRP batcher remains enabled");
                    if (limit != null)
                        info("Current pipeline " + urp.name + ": additional lights per object=" + limit.intValue);
                    UniversalLiteCheck(check);
                }

                string[] poseNames = { "north", "furnace", "corner" };
                Vector3[] positions =
                {
                    new Vector3(0.1f, 1.65f, -1.0f),
                    new Vector3(-0.8f, 1.65f, -1.4f),
                    new Vector3(0.0f, 1.75f, 0.0f)
                };
                Vector3[] targets =
                {
                    new Vector3(0.0f, 2.15f, 4.08f),
                    new Vector3(4.08f, 2.0f, 1.8f),
                    new Vector3(-4.08f, 2.2f, -4.08f)
                };

                var canvases = new List<Canvas>();
                foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                {
                    if (c.enabled) { canvases.Add(c); c.enabled = false; }
                }

                RenderTexture oldTarget = cam.targetTexture;
                RenderTexture oldActive = RenderTexture.active;
                float oldAspect = cam.aspect;
                try
                {
                    for (int a = 0; a < 2; a++)
                    {
                        int w = a == 0 ? 1600 : 1560;
                        int h = 720;
                        for (int p = 0; p < poseNames.Length; p++)
                        {
                            rig.transform.position = positions[p];
                            rig.LookAtWorldPointImmediate(targets[p]);
                            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                            Texture2D sync = new Texture2D(1, 1, TextureFormat.RGB24, false);
                            try
                            {
                                cam.targetTexture = rt;
                                cam.aspect = (float)w / h;
                                for (int warm = 0; warm < 4; warm++)
                                {
                                    cam.Render();
                                    RenderTexture.active = rt;
                                    sync.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                                }

                                var times = new List<double>();
                                var sample = new Sample { pose = poseNames[p], width = w, height = h };
                                var recorderNames = new[] { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count" };
                                var recorders = new ProfilerRecorder[recorderNames.Length];
                                Action<ScriptableRenderContext, Camera> captureStats = (ctx, c) =>
                                {
                                    if (c != cam) return;
                                    RecordUnityStats(sample);
                                };
                                RenderPipelineManager.endCameraRendering += captureStats;
                                UnityEngine.Profiling.Profiler.SetAreaEnabled(UnityEngine.Profiling.ProfilerArea.Rendering, true);
                                bool previousProfiler = UnityEngine.Profiling.Profiler.enabled;
                                try
                                {
                                    for (int k = 0; k < recorders.Length; k++)
                                        recorders[k] = ProfilerRecorder.StartNew(ProfilerCategory.Render, recorderNames[k], 1,
                                            ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame);

                                    for (int f = 0; f < 12; f++)
                                    {
                                        var sw = Stopwatch.StartNew();
                                        cam.Render();
                                        RenderTexture.active = rt;
                                        sync.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                                        sw.Stop();
                                        times.Add(sw.Elapsed.TotalMilliseconds);

                                        sample.drawCalls = Mathf.Max(sample.drawCalls, UnityStats.drawCalls);
                                        sample.batches = Mathf.Max(sample.batches, UnityStats.batches);
                                        sample.setPassCalls = Mathf.Max(sample.setPassCalls, UnityStats.setPassCalls);
                                        sample.triangles = Mathf.Max(sample.triangles, UnityStats.triangles);
                                    }
                                    if (a == 0 && p == 0)
                                    {
                                        for (int k = 0; k < recorders.Length; k++)
                                            info($"Profiler {recorderNames[k]}: valid={recorders[k].Valid}, current={(recorders[k].Valid ? recorders[k].CurrentValue : 0)}, last={(recorders[k].Valid ? recorders[k].LastValue : 0)}");
                                    }
                                }
                                finally
                                {
                                    RenderPipelineManager.endCameraRendering -= captureStats;
                                    UnityEngine.Profiling.Profiler.enabled = previousProfiler;
                                    for (int k = 0; k < recorders.Length; k++)
                                        if (recorders[k].Valid) recorders[k].Dispose();
                                }

                                if (HasGlCounter())
                                {
                                    ft_gl_reset();
                                    cam.Render();
                                    RenderTexture.active = rt;
                                    sync.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                                    sample.glDrawCalls = (int)ft_gl_get(0);
                                    sample.glTriangles = (int)ft_gl_get(1);
                                    sample.glProgramChanges = (int)ft_gl_get(2);
                                }

                                times.Sort();
                                sample.frameMs = (times[times.Count / 2 - 1] + times[times.Count / 2]) * .5;
                                sample.textureBytes = textureBytes;
                                sample.wallTextureBytes = wallBytes;
                                CountVisible(cam, renderers, out sample.visibleDrawCalls, out sample.visibleTriangles);
                                EstimateBatches(cam, renderers, out sample.estimatedBatches, out sample.estimatedSetPassCalls);
                                report.samples.Add(sample);

                                Texture2D shot = new Texture2D(w, h, TextureFormat.RGB24, false);
                                RenderTexture.active = rt;
                                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                                shot.Apply();
                                File.WriteAllBytes(Path.Combine(outDir, $"{prefix}_{poseNames[p]}_{(a == 0 ? "20x9" : "19p5x9")}.png"), shot.EncodeToPNG());
                                UnityEngine.Object.DestroyImmediate(shot);
                                info(Describe(sample));
                            }
                            finally
                            {
                                cam.targetTexture = oldTarget;
                                RenderTexture.active = oldActive;
                                UnityEngine.Object.DestroyImmediate(sync);
                                UnityEngine.Object.DestroyImmediate(rt);
                            }
                        }
                    }
                }
                finally
                {
                    cam.targetTexture = oldTarget;
                    RenderTexture.active = oldActive;
                    cam.ResetAspect();
                    if (oldAspect > 0f) cam.aspect = oldAspect;
                    foreach (Canvas c in canvases) if (c != null) c.enabled = true;
                }

                File.WriteAllText(Path.Combine(outDir, prefix + "_u17_metrics.json"), JsonUtility.ToJson(report, true));
                if (!baselineMode)
                {
                    string external = Arg("-u17Baseline");
                    string json = !string.IsNullOrEmpty(external) ? File.ReadAllText(external) : MainBaselineJson;
                    Report baseline = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Report>(json);
                    check(baseline != null && baseline.samples.Count == report.samples.Count, "Main performance baseline available for all camera poses");
                    if (baseline != null && baseline.samples.Count == report.samples.Count)
                    {
                        check(report.lights == baseline.lights && report.activeLights == baseline.activeLights,
                            $"Light counts unchanged ({baseline.lights}/{baseline.activeLights} -> {report.lights}/{report.activeLights})");
                        check(report.materials <= baseline.materials,
                            $"No additional scene materials ({baseline.materials} -> {report.materials})");
                        check(report.colliderCount == baseline.colliderCount,
                            $"Collider count unchanged ({baseline.colliderCount} -> {report.colliderCount})");
                        for (int i = 0; i < report.samples.Count; i++)
                        {
                            Sample b = baseline.samples[i], s = report.samples[i];
                            string key = s.pose + " " + s.width + "x" + s.height;
                            check(b.pose == s.pose && b.width == s.width && b.height == s.height, key + ": same camera pose");
                            bool nativeStats = b.drawCalls > 0 && b.batches > 0 && b.setPassCalls > 0 && b.triangles > 0;
                            if (nativeStats)
                            {
                                check(s.drawCalls > 0 && s.batches > 0 && s.setPassCalls > 0 && s.triangles > 0,
                                    key + ": Unity rendering statistics are available");
                                check(s.drawCalls <= b.drawCalls && s.batches <= b.batches && s.setPassCalls <= b.setPassCalls,
                                    key + $": draw calls/batches/set-pass calls <= main ({b.drawCalls}/{b.batches}/{b.setPassCalls} -> {s.drawCalls}/{s.batches}/{s.setPassCalls})");
                            }
                            else
                            {
                                info(key + ": Unity editor statistics are unavailable in this batch-mode render; using visible geometry and separate estimates.");
                            }
                            check(s.visibleDrawCalls > 0 && s.estimatedBatches > 0
                                && s.estimatedBatches <= b.estimatedBatches && s.estimatedSetPassCalls <= b.estimatedSetPassCalls,
                                key + $": estimated SRP batches/shader passes <= main ({b.estimatedBatches}/{b.estimatedSetPassCalls} -> {s.estimatedBatches}/{s.estimatedSetPassCalls})");
                            if (b.glDrawCalls > 0 && HasGlCounter())
                            {
                                check(s.glDrawCalls > 0 && s.glDrawCalls <= b.glDrawCalls
                                    && s.glTriangles <= b.glTriangles && s.glProgramChanges <= b.glProgramChanges,
                                    key + $": OpenGL draw calls/triangles/program changes <= main ({b.glDrawCalls}/{b.glTriangles}/{b.glProgramChanges} -> {s.glDrawCalls}/{s.glTriangles}/{s.glProgramChanges})");
                            }
                            check(s.triangles <= b.triangles && s.visibleTriangles <= b.visibleTriangles && s.visibleDrawCalls <= b.visibleDrawCalls,
                                key + $": triangles and visible geometry <= main ({b.triangles} -> {s.triangles})");
                            check(s.textureBytes <= b.textureBytes && s.wallTextureBytes > 0 && s.wallTextureBytes <= b.wallTextureBytes,
                                key + $": texture memory <= main ({b.textureBytes} -> {s.textureBytes} bytes)");
                            double timeLimit = Math.Max(b.frameMs * 1.50, b.frameMs + 10.0);
                            check(s.frameMs > 0 && s.frameMs <= timeLimit,
                                key + $": editor frame time {s.frameMs:F2} ms <= {timeLimit:F2} ms (main {b.frameMs:F2} ms; tolerance +50% or +10 ms)");
                            check(Mathf.Max(s.drawCalls, s.visibleDrawCalls, s.glDrawCalls) <= 1000
                                && Mathf.Max(s.batches, s.estimatedBatches) <= 1000
                                && Mathf.Max(s.triangles, s.visibleTriangles, s.glTriangles) <= 500000
                                && s.wallTextureBytes <= 8L * 1024 * 1024,
                                key + ": within absolute budget (1000 draws, 1000 batches, 500000 triangles, 8 MiB wall textures)");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                check(false, "U-17 probe exception: " + e);
            }
            finally
            {
                string summary = $"SUMMARY: {pass} passed, {fail} failed";
                lines.Add(summary);
                File.WriteAllLines(Path.Combine(outDir, prefix + "_u17_report.txt"), lines);
                Debug.Log("[U17Probe] " + summary);
                CultureInfo.CurrentCulture = oldCulture;
            }
            if (fail > 0) throw new Exception($"[U17Probe] SUMMARY: {pass} passed, {fail} failed");
        }

        private static void UniversalLiteCheck(Action<bool, string> check)
        {
            RenderPipelineAsset lite = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/_Project/Settings/ForgeTax_URP_Asset.asset");
            if (lite == null) { check(false, "Lite URP asset exists"); return; }
            var so = new SerializedObject(lite);
            check(so.FindProperty("m_UseSRPBatcher").boolValue
                && so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue == 4
                && !so.FindProperty("m_MainLightShadowsSupported").boolValue
                && !so.FindProperty("m_AdditionalLightShadowsSupported").boolValue,
                "Lite URP preserves SRP batching, four additional lights per object and disabled shadows");
        }

        private static void RecordUnityStats(Sample sample)
        {
            sample.drawCalls = Mathf.Max(sample.drawCalls, UnityStats.drawCalls);
            sample.batches = Mathf.Max(sample.batches, UnityStats.batches);
            sample.setPassCalls = Mathf.Max(sample.setPassCalls, UnityStats.setPassCalls);
            sample.triangles = Mathf.Max(sample.triangles, UnityStats.triangles);
        }

        private delegate void GlReset();
        private delegate long GlGet(int index);
        [System.Runtime.InteropServices.DllImport("libdl.so.2")]
        private static extern IntPtr dlopen(string filename, int flags);
        [System.Runtime.InteropServices.DllImport("libdl.so.2")]
        private static extern IntPtr dlsym(IntPtr handle, string symbol);
        private static GlReset _glReset;
        private static GlGet _glGet;

        private static void ft_gl_reset() { _glReset(); }
        private static long ft_gl_get(int index) { return _glGet(index); }

        private static bool HasGlCounter()
        {
            string path = Environment.GetEnvironmentVariable("FT_GL_COUNT");
            if (string.IsNullOrEmpty(path)) return false;
            if (_glReset == null)
            {
                IntPtr h = dlopen(path, 2);
                if (h == IntPtr.Zero) throw new Exception("Cannot load OpenGL counter: " + path);
                _glReset = (GlReset)System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer(dlsym(h, "ft_gl_reset"), typeof(GlReset));
                _glGet = (GlGet)System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer(dlsym(h, "ft_gl_get"), typeof(GlGet));
            }
            return true;
        }

        // Conservative scene-based estimate for SRP batching: one batch per distinct shader/material
        // property-block group. This is reported separately from Unity's native editor statistics.
        private static void EstimateBatches(Camera cam, Renderer[] renderers, out int batches, out int setPasses)
        {
            var groups = new HashSet<string>();
            var shaders = new HashSet<string>();
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if ((cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.shader == null) continue;
                    string shader = m.shader.name + ":" + m.renderQueue;
                    shaders.Add(shader);
                    string group = shader;
                    if (r.HasPropertyBlock() || !(r is MeshRenderer))
                        group += ":" + m.GetInstanceID() + ":" + r.GetInstanceID();
                    groups.Add(group);
                }
            }
            batches = groups.Count;
            setPasses = shaders.Count;
        }

        private static void CountVisible(Camera cam, Renderer[] renderers, out int draws, out int triangles)
        {
            draws = 0;
            triangles = 0;
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if ((cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
                else
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                if (mesh == null) continue;
                int count = Math.Min(mesh.subMeshCount, r.sharedMaterials.Length);
                for (int i = 0; i < count; i++)
                {
                    draws++;
                    if (mesh.GetTopology(i) == MeshTopology.Triangles)
                        triangles += (int)mesh.GetIndexCount(i) / 3;
                }
            }
        }

        private static string Describe(Sample s)
        {
            return $"{s.pose} {s.width}x{s.height}: drawCalls={s.drawCalls}, batches={s.batches}, setPassCalls={s.setPassCalls}, "
                + $"triangles={s.triangles}, textureBytes={s.textureBytes}, wallTextureBytes={s.wallTextureBytes}, "
                + $"frameMs={s.frameMs:F2}, visibleSubmeshes={s.visibleDrawCalls}, visibleTriangles={s.visibleTriangles}, "
                + $"estimatedSrpBatches={s.estimatedBatches}, estimatedShaderPasses={s.estimatedSetPassCalls}, "
                + $"glDrawCalls={s.glDrawCalls}, glTriangles={s.glTriangles}, glProgramChanges={s.glProgramChanges}";
        }

        private static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
#endif
