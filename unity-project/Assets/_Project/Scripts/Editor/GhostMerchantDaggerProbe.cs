using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.Workshop;
using ForgeTax.UI;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Targeted P1 probe for the Ghost Merchant's dagger placement and missing Assets folder .meta files.
    /// Outputs to -probeOut <dir> (defaults to project-relative <project>/Logs/ProbeOutput/).
    /// </summary>
    public static class GhostMerchantDaggerProbe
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
                if (ok) { pass++; lines.Add("[PASS] " + msg); Debug.Log("[DaggerProbe] PASS: " + msg); }
                else { fail++; lines.Add("[FAIL] " + msg); Debug.LogError("[DaggerProbe] FAIL: " + msg); }
            }

            // 1. Verify all folders under Assets/ have corresponding .meta files
            CheckAllAssetFolderMetas(Check);

            // 2. Load Workshop scene & verify Ghost Merchant dagger placement across idle/hover phases
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/WorkshopMain.unity", OpenSceneMode.Single);
            ForgeGameController ctrl = UnityEngine.Object.FindObjectOfType<ForgeGameController>();
            Check(ctrl != null, "ForgeGameController found in Workshop.unity");
            if (ctrl != null)
            {
                var engine = new ForgeEngine();
                engine.StartNewRun();
                ctrl.InitializeForProbe(engine);
                RunDaggerChecks(ctrl, Check, lines, outDir, shotPrefix);
            }

            // 3. Optional WebGL + WEIXINMINIGAME compilation check
            if (runWebgl)
            {
                CheckWebglCompile(Check);
            }

            string summary = $"SUMMARY: {pass} passed, {fail} failed";
            lines.Add(summary);
            Debug.Log("[DaggerProbe] " + summary);
            File.WriteAllLines(Path.Combine(outDir, $"{shotPrefix}_probe_report.txt"), lines);

            if (expectPass && fail > 0)
            {
                throw new Exception("[DaggerProbe] " + summary);
            }
        }

        public static void RunChecks(ForgeGameController ctrl, Action<bool, string> check)
        {
            CheckAllAssetFolderMetas(check);
            if (ctrl != null)
            {
                RunDaggerChecks(ctrl, check, null, null, null);
            }
        }

        private static void CheckAllAssetFolderMetas(Action<bool, string> check)
        {
            string assetsDir = Application.dataPath;
            string[] dirs = Directory.GetDirectories(assetsDir, "*", SearchOption.AllDirectories);
            var missing = new List<string>();
            foreach (string d in dirs)
            {
                string trimmed = d.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!File.Exists(trimmed + ".meta"))
                {
                    string rel = trimmed.Substring(assetsDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    missing.Add("Assets/" + rel.Replace('\\', '/'));
                }
            }
            check(missing.Count == 0,
                $"All {dirs.Length} folders under Assets/ have .meta files (missing={missing.Count}" +
                (missing.Count > 0 ? ": " + string.Join(", ", missing) : "") + ")");
        }

        private static void RunDaggerChecks(
            ForgeGameController ctrl,
            Action<bool, string> check,
            List<string> logLines,
            string shotOutDir,
            string shotPrefix)
        {
            ForgeEngine engine = ctrl.Engine;
            GhostMerchantPresence gp = ctrl.GhostPresence;
            check(gp != null, "GhostMerchantPresence is present");
            if (gp == null) return;

            engine.State.Day = 3;
            engine.State.Gold = 15000;
            engine.State.GhostMerchant.Active = true;
            engine.State.GhostMerchant.DisplaySlots = 3;
            engine.State.GhostMerchant.Offers = new List<string> { "cool_stardust", "ticket_success", "merchant_sword" };
            engine.State.GhostMerchant.Stock = new Dictionary<string, int>
            {
                ["cool_stardust"] = 2, ["ticket_success"] = 1, ["merchant_sword"] = 2
            };
            gp.ForceVisibleForCapture = true;
            gp.ApplyImmediate(true);
            ctrl.RefreshAll();

            GameObject ghostRoot = gp.GhostRoot;
            check(ghostRoot != null && ghostRoot.activeInHierarchy, "GhostRoot is active");
            if (ghostRoot == null) return;

            // Locate the merchant_sword slot
            int daggerSlotIdx = -1;
            GameObject daggerSlot = null;
            for (int i = 0; i < GhostMerchantPresence.MaxFloatingOffers; i++)
            {
                GameObject s = gp.GetFloatingOfferRoot(i);
                if (s == null || !s.activeInHierarchy) continue;
                WorkshopInteractable wi = s.GetComponent<WorkshopInteractable>();
                if (wi != null && wi.relicId == "merchant_sword")
                {
                    daggerSlotIdx = i;
                    daggerSlot = s;
                    break;
                }
            }
            check(daggerSlot != null && daggerSlot.transform.childCount > 0,
                $"merchant_sword offer slot active with 3D dagger child (slotIndex={daggerSlotIdx})");
            if (daggerSlot == null) return;

            // Verify interactable + collider are intact so player can still aim & buy the dagger
            BoxCollider daggerCol = daggerSlot.GetComponent<BoxCollider>();
            WorkshopInteractable daggerWi = daggerSlot.GetComponent<WorkshopInteractable>();
            check(daggerCol != null && daggerCol.enabled && daggerWi != null && daggerWi.kind == InteractableKind.GhostOffer,
                "merchant_sword dagger retains enabled BoxCollider + GhostOffer WorkshopInteractable");

            // Check attachment across 4 hover animation phases: 0, PI/2, PI, 3PI/2
            float[] phases = new[] { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f };
            float maxSurfaceGap = 0f;
            float maxRelDrift = 0f;
            float minGhostY = float.MaxValue, maxGhostY = float.MinValue;
            Vector3 firstLocalOffset = Vector3.zero;
            Quaternion firstLocalRot = Quaternion.identity;
            float maxRotDriftDeg = 0f;
            bool firstPhase = true;

            MethodInfo applyPhaseMethod = typeof(GhostMerchantPresence).GetMethod(
                "ApplyHoverPhaseForTest",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo hoverField = typeof(GhostMerchantPresence).GetField(
                "_hoverPhase",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo updateMethod = typeof(GhostMerchantPresence).GetMethod(
                "Update",
                BindingFlags.Instance | BindingFlags.NonPublic);

            foreach (float ph in phases)
            {
                if (applyPhaseMethod != null)
                {
                    applyPhaseMethod.Invoke(gp, new object[] { ph });
                }
                else
                {
                    if (hoverField != null) hoverField.SetValue(gp, ph);
                    if (updateMethod != null) updateMethod.Invoke(gp, null);
                }

                Bounds bodyBounds = ComputeMerchantBodyBounds(ghostRoot);
                Bounds daggerBounds = ComputeRendererBounds(daggerSlot);

                float gap = BoundsSurfaceGap(bodyBounds, daggerBounds);
                if (gap > maxSurfaceGap) maxSurfaceGap = gap;

                float gy = ghostRoot.transform.position.y;
                if (gy < minGhostY) minGhostY = gy;
                if (gy > maxGhostY) maxGhostY = gy;

                Vector3 relLocal = ghostRoot.transform.InverseTransformPoint(daggerBounds.center);
                Quaternion relRot = Quaternion.Inverse(ghostRoot.transform.rotation) * daggerSlot.transform.rotation;
                if (firstPhase)
                {
                    firstLocalOffset = relLocal;
                    firstLocalRot = relRot;
                    firstPhase = false;
                }
                else
                {
                    float drift = Vector3.Distance(relLocal, firstLocalOffset);
                    if (drift > maxRelDrift) maxRelDrift = drift;
                    float rotDrift = Quaternion.Angle(relRot, firstLocalRot);
                    if (rotDrift > maxRotDriftDeg) maxRotDriftDeg = rotDrift;
                }

                string diag = $"phase={ph:F2}: ghostY={gy:F4}, bodyCenter={Fmt(bodyBounds.center)}, bodySize={Fmt(bodyBounds.size)}, " +
                              $"daggerCenter={Fmt(daggerBounds.center)}, daggerSize={Fmt(daggerBounds.size)}, " +
                              $"daggerLocalPos={Fmt(daggerSlot.transform.localPosition)}, surfaceGap={gap:F4}m";
                Debug.Log("[DaggerProbe] " + diag);
                if (logLines != null) logLines.Add("[INFO] " + diag);
            }

            // Reset to neutral phase 0 for screenshots
            if (applyPhaseMethod != null) applyPhaseMethod.Invoke(gp, new object[] { 0f });

            check(maxSurfaceGap <= 0.02f,
                $"merchant_sword dagger bounds touch/attach to GhostMerchant body across all idle/hover phases (maxSurfaceGap={maxSurfaceGap:F4}m, limit<=0.02m)");
            check(maxRelDrift <= 0.005f,
                $"merchant_sword dagger moves rigidly with GhostMerchant during hover animation (maxRelDrift={maxRelDrift:F4}m, ghostBobSpan={(maxGhostY - minGhostY):F4}m)");
            check(maxRotDriftDeg <= 1.0f,
                $"merchant_sword dagger does not spin detached in mid-air during idle hover (maxRotDriftDeg={maxRotDriftDeg:F2}deg)");

            // Capture before/after screenshots at 20:9 (1600x720) and 19.5:9 (1560x720)
            if (!string.IsNullOrEmpty(shotOutDir) && !string.IsNullOrEmpty(shotPrefix))
            {
                WorkshopCameraRig camRig = ctrl.cameraRig;
                MinimalHudController hud = ctrl.minimalHud;
                if (hud != null && hud.toastText != null) hud.toastText.gameObject.SetActive(false);
                if (camRig != null)
                {
                    // Clear unobstructed view of the East Wall Ghost Merchant + dagger
                    camRig.transform.position = new Vector3(0.85f, 1.38f, -1.15f);
                    camRig.LookAtWorldPointImmediate(new Vector3(3.42f, 1.24f, -1.15f));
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

        private static Bounds ComputeMerchantBodyBounds(GameObject ghostRoot)
        {
            Bounds b = default;
            bool hasAny = false;
            Transform offersRoot = ghostRoot.transform.Find("GhostFloatingOffers_v25");
            foreach (Renderer r in ghostRoot.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer) continue;
                if (offersRoot != null && r.transform.IsChildOf(offersRoot)) continue;
                if (r.name.Contains("PortalRing")) continue;
                if (!hasAny) { b = r.bounds; hasAny = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static Bounds ComputeRendererBounds(GameObject root)
        {
            Bounds b = default;
            bool hasAny = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer) continue;
                if (!hasAny) { b = r.bounds; hasAny = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>
        /// Minimum Euclidean distance between two AABBs (0 if overlapping or touching).
        /// </summary>
        private static float BoundsSurfaceGap(Bounds a, Bounds b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
            float dy = Mathf.Max(0f, Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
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
            Debug.Log("[DaggerProbe] Saved " + path);
        }

        private static void CheckWebglCompile(Action<bool, string> check)
        {
            var opts = new UnityEditor.Build.Player.ScriptCompilationSettings
            {
                target = BuildTarget.WebGL,
                group = BuildTargetGroup.WebGL,
                extraScriptingDefines = new[] { "WEIXINMINIGAME" }
            };
            string tempOut = Path.Combine(Path.GetTempPath(), "forgetax_webgl_compile_dagger_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempOut);
            try
            {
                var res = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(opts, tempOut);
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
