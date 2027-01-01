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
    /// Targeted P1 probe for the Ghost Merchant's floating dagger model and missing Assets folder .meta files.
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

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type gpType = typeof(GhostMerchantPresence);
            Vector3[] slots = (Vector3[])gpType.GetField("OfferLocalPositions", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            MethodInfo advance = gpType.GetMethod("AdvanceHover", flags);
            FieldInfo hoverField = gpType.GetField("_hoverPhase", flags);

            bool attachmentRemoved = gpType.GetField("AttachedDaggerLocalPosition", flags) == null
                && gpType.GetMethod("IsAttachedDaggerSlot", flags) == null;
            bool parentOk = daggerSlot.transform.parent != null
                && daggerSlot.transform.parent.name == "GhostFloatingOffers_v25"
                && daggerSlot.transform.parent.parent == ghostRoot.transform;

            DaggerPart blade = FindPart(daggerSlot, "ghost_dagger_blade");
            DaggerPart guard = FindPart(daggerSlot, "ghost_dagger_guard");
            DaggerPart grip = FindPart(daggerSlot, "ghost_dagger_grip");
            DaggerPart pommel = FindPart(daggerSlot, "ghost_dagger_pommel");

            void Info(string msg)
            {
                Debug.Log("[DaggerProbe] " + msg);
                if (logLines != null) logLines.Add("[INFO] " + msg);
            }
            Info($"merchant position={Fmt(ghostRoot.transform.position)}, forward={Fmt(ghostRoot.transform.forward)}, right={Fmt(ghostRoot.transform.right)}, scale={Fmt(ghostRoot.transform.lossyScale)}");
            foreach (MeshFilter mf in daggerSlot.GetComponentsInChildren<MeshFilter>(true))
            {
                Renderer rr = mf.GetComponent<Renderer>();
                string boundsText = mf.sharedMesh != null ? Fmt(mf.sharedMesh.bounds.center) + " size " + Fmt(mf.sharedMesh.bounds.size) : "none";
                string mats = rr != null ? string.Join(",", Array.ConvertAll(rr.sharedMaterials, m => m == null ? "null" : m.name + "/" + m.shader.name)) : "none";
                Info($"part={mf.name}, bounds={boundsText}, submeshes={(mf.sharedMesh != null ? mf.sharedMesh.subMeshCount : 0)}, localEuler={Fmt(mf.transform.localEulerAngles)}, materials={mats}");
            }

            bool partsOk = blade != null && guard != null && grip != null && pommel != null;
            bool guardOk = false;
            if (partsOk)
            {
                float bladeMaxWidth = blade.bounds.size.x;
                float guardWidth = guard.bounds.size.x;
                guardOk = guard.vertices.Count > 0 && guard.indexCount > 0 && guard.renderer != null && guard.renderer.enabled
                    && guardWidth > bladeMaxWidth && grip.bounds.size.y > 0.08f;
                Info($"guard width={guardWidth:F3}, blade envelope width={bladeMaxWidth:F3}, grip length={grip.bounds.size.y:F3}");
            }
            check(guardOk, "merchant_sword dagger has a distinct crossguard wider than the blade, plus a blade, grip and pommel");

            bool handleOk = false;
            if (partsOk)
            {
                DaggerPart wraps = FindPart(daggerSlot, "ghost_dagger_wrap");
                Vector3 ps = pommel.bounds.size;
                float aspect = ps.y > 0f ? ps.x / ps.y : 0f;
                bool pommelAtEnd = pommel.bounds.max.y <= grip.bounds.center.y;
                // Count distinct raised binding bands from the wrap geometry.
                int bands = 0;
                if (wraps != null)
                {
                    var ys = new List<float>();
                    // Follow one raised side of the grip so diagonal bands do not overlap in the count.
                        foreach (Vector3 v in wraps.vertices)
                            if (v.x >= wraps.bounds.max.x - 0.001f) ys.Add(v.y);
                    ys.Sort();
                    for (int i = 0; i < ys.Count; i++)
                        if (i == 0 || ys[i] - ys[i-1] > 0.008f) bands++;
                }
                handleOk = wraps != null && wraps.indexCount > 0 && bands >= 5
                    && wraps.bounds.size.x > 0.039f
                    && aspect >= 0.85f && aspect <= 1.15f && pommelAtEnd
                    && ps.x > 0.039f;
                Info($"handle: wrap bands={bands}, pommel size={Fmt(ps)}, pommel aspect={aspect:F2}");
            }
            check(handleOk, "dagger grip has raised binding bands and ends in a distinct square pommel block");

            bool materialsOk = partsOk;
            bool dark = blade != null;
            float maxBladeLum = 0f;
            int bladeMaterialCount = 0;
            foreach (Renderer r in daggerSlot.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                if (mats.Length == 0) materialsOk = false;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    Material m = mats[mi];
                    bool isBlade = MaterialKind(r, m) == "blade" || MaterialKind(r, m) == "edge";
                    if (m == null || m.shader == null || m.shader.name != "ForgeTax/WorkshopLit")
                    {
                        materialsOk = false;
                        if (isBlade) dark = false;
                        continue;
                    }
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
                    Color e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                    MaterialPropertyBlock block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block);
                    if (block.isEmpty) r.GetPropertyBlock(block, mi);
                    if (!block.isEmpty)
                    {
                        Color overridden = block.GetColor("_BaseColor");
                        if (overridden.a > 0f || overridden.maxColorComponent > 0f) c = overridden;
                        Color emissionOverride = block.GetColor("_EmissionColor");
                        e = new Color(Mathf.Max(e.r, emissionOverride.r), Mathf.Max(e.g, emissionOverride.g), Mathf.Max(e.b, emissionOverride.b), 1f);
                    }
                    float lum = 0.2126f*c.r + 0.7152f*c.g + 0.0722f*c.b;
                    Info($"material {r.name}[{mi}]: {m.name}, color=({c.r:F3},{c.g:F3},{c.b:F3}), luminance={lum:F3}");
                    if (isBlade)
                    {
                        bladeMaterialCount++;
                        maxBladeLum = Mathf.Max(maxBladeLum, lum);
                        // ref_05 rendered crop: main blade ~0.24, brighter lower blade ~0.28,
                        // cutting-edge highlight up to ~0.36 (sRGB luminance).
                        // Material albedo is slightly lower than the rendered value under scene lighting.
                        // 0.12..0.40 keeps the blade visibly metallic-grey without becoming pale or white.
                        float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                        bool cyanGrey = c.g >= c.r * 1.15f && c.b >= c.r * 1.05f;
                        bool isEdge = MaterialKind(r, m) == "edge";
                        float upper = isEdge ? 0.42f : 0.36f;
                        if (lum < 0.12f || lum > upper || !cyanGrey || metallic <= 0f
                            || Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 0.48f || e.maxColorComponent > 0.08f)
                            dark = false;
                    }
                }
            }
            dark &= bladeMaterialCount > 0;
            check(dark && blade != null, $"dagger blade is cyan-grey metal, not white (max luminance={maxBladeLum:F3}; blade 0.12..0.36, edge 0.12..0.42; ref_05 rendered blade ~0.24..0.28, edge <= ~0.36; emission <= 0.08)");
            check(materialsOk, "all dagger parts use ForgeTax/WorkshopLit materials");

            Transform merchant = ghostRoot.transform;
            float headSize = ComputeMerchantHeadSize(ghostRoot, out string headInfo);
            Info(headInfo);

            Vector3 tipLocal = Vector3.zero, buttLocal = Vector3.zero;
            if (partsOk)
            {
                tipLocal = ExtremeY(blade.vertices, true);
                buttLocal = ExtremeY(pommel.vertices, false);
            }

            bool slotOk = attachmentRemoved && parentOk;
            bool directionOk = partsOk;
            bool bobOnly = partsOk;
            bool rotationStable = partsOk;
            float minY = float.MaxValue, maxY = float.MinValue;
            float maxRot = 0f;
            Vector3 tipDir = Vector3.zero;
            Quaternion[] firstRot = null;
            Vector3 firstCenter = Vector3.zero;
            float daggerLength = 0f;

            Transform[] daggerTransforms = daggerSlot.GetComponentsInChildren<Transform>(true);
            const float step = 0.25f;
            if (advance != null && hoverField != null) hoverField.SetValue(gp, 0f);

            // 24 seconds covers several hover cycles and, at the old 32 deg/s, more than two full turns.
            for (int n = 0; n <= 96; n++)
            {
                if (advance == null) { slotOk = false; bobOnly = false; rotationStable = false; break; }
                if (n > 0) advance.Invoke(gp, new object[] { step });

                Vector3 local = daggerSlot.transform.localPosition;
                Vector3 expected = slots[daggerSlotIdx];
                if (Mathf.Abs(local.x-expected.x) > 0.001f || Mathf.Abs(local.z-expected.z) > 0.001f
                    || Mathf.Abs(local.y-expected.y) > 0.061f)
                    slotOk = false;
                minY = Mathf.Min(minY, local.y);
                maxY = Mathf.Max(maxY, local.y);

                Quaternion[] rotations = new Quaternion[daggerTransforms.Length];
                for (int t = 0; t < daggerTransforms.Length; t++)
                {
                    rotations[t] = Quaternion.Inverse(merchant.rotation) * daggerTransforms[t].rotation;
                    if (firstRot != null)
                        maxRot = Mathf.Max(maxRot, Quaternion.Angle(firstRot[t], rotations[t]));
                }
                if (firstRot == null) firstRot = rotations;

                if (partsOk)
                {
                    Vector3 tip = merchant.InverseTransformPoint(blade.transform.TransformPoint(tipLocal));
                    Vector3 butt = merchant.InverseTransformPoint(pommel.transform.TransformPoint(buttLocal));
                    tipDir = (tip-butt).normalized;
                    daggerLength = Vector3.Distance(blade.transform.TransformPoint(tipLocal), pommel.transform.TransformPoint(buttLocal));

                    // The player faces the merchant. Viewer's right is the merchant's local -X.
                    // In ref_05 the tip points to the viewer's upper left, i.e. the merchant's own upper right (+X).
                    float angle = Mathf.Atan2(tipDir.x, tipDir.y) * Mathf.Rad2Deg;
                    if (!(tipDir.x > 0.25f && tipDir.y > 0.25f && Mathf.Abs(tipDir.z) < 0.2f && angle >= 20f && angle <= 70f))
                        directionOk = false;

                    Vector3 center = merchant.InverseTransformPoint(ComputeRendererBounds(daggerSlot).center);
                    if (n == 0) firstCenter = center;
                    else if (Mathf.Abs(center.x-firstCenter.x) > 0.004f || Mathf.Abs(center.z-firstCenter.z) > 0.004f)
                        bobOnly = false;
                }
                if (n % 8 == 0 && n <= 24)
                    Info($"t={n*step:F2}s: slotLocal={Fmt(local)}, tipDirection(merchant)={Fmt(tipDir)}, daggerLength={daggerLength:F3}m");
            }
            rotationStable &= maxRot <= 0.1f;

            check(slotOk, $"merchant_sword dagger floats at OfferLocalPositions[{daggerSlotIdx}]={Fmt(slots[daggerSlotIdx])} under GhostFloatingOffers_v25, not attached to the hand");
            float bobSpan = maxY-minY;
            check(bobOnly && bobSpan >= 0.01f && bobSpan <= 0.12f,
                $"merchant_sword dagger retains gentle vertical hover bob (span={bobSpan:F4}m)");
            check(directionOk, $"dagger tip points diagonally upward to merchant local +X / viewer's upper left, matching ref_05 (direction={Fmt(tipDir)})");
            check(rotationStable, $"dagger does not self-rotate over 24 seconds of animation (max rotation drift={maxRot:F3}deg)");

            float ratio = headSize > 0f ? daggerLength/headSize : 0f;
            check(ratio >= 0.75f && ratio <= 1.40f,
                $"dagger pommel-to-tip length is comparable to merchant head (dagger={daggerLength:F3}m, head={headSize:F3}m, ratio={ratio:F3}, range=0.75..1.40)");

            if (advance != null && hoverField != null)
            {
                hoverField.SetValue(gp, 0f);
                advance.Invoke(gp, new object[] { 0f });
            }

            Physics.SyncTransforms();
            bool colliderOk = daggerCol != null && daggerCol.enabled && daggerWi != null
                && daggerWi.kind == InteractableKind.GhostOffer && daggerWi.relicId == "merchant_sword"
                && daggerWi.slotIndex == daggerSlotIdx;
            int outside = 0;
            if (colliderOk)
            {
                Bounds cb = new Bounds(daggerCol.center, daggerCol.size);
                cb.Expand(0.004f);
                foreach (MeshFilter mf in daggerSlot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        Vector3 p = daggerSlot.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                        if (!cb.Contains(p)) outside++;
                    }
                }
                Vector3 center = daggerSlot.transform.TransformPoint(daggerCol.center);
                Vector3 front = merchant.forward;
                Ray ray = new Ray(center + front*1.5f, -front);
                bool hit = daggerCol.Raycast(ray, out RaycastHit _, 3f);
                colliderOk = outside == 0 && hit;
                Info($"collider center={Fmt(daggerCol.center)}, size={Fmt(daggerCol.size)}, outsideVertices={outside}, raycastHit={hit}");
            }
            check(colliderOk, $"dagger interaction collider covers the visible dagger and is hittable by raycast (outside vertices={outside})");

            // The dagger must float correctly regardless of which offer slot contains it,
            // and replacing it with another good must restore that good's original collider.
            List<string> originalOffers = new List<string>(engine.State.GhostMerchant.Offers);
            int originalDisplaySlots = engine.State.GhostMerchant.DisplaySlots;
            bool allSlotsOk = true;
            for (int target = 0; target < 3; target++)
            {
                var testOffers = new List<string> { "cool_stardust", "ticket_success", "cool_stardust" };
                testOffers[target] = "merchant_sword";
                engine.State.GhostMerchant.DisplaySlots = 3;
                engine.State.GhostMerchant.Offers = testOffers;
                gp.SyncOffers(engine);
                GameObject s = gp.GetFloatingOfferRoot(target);
                if (s == null || !s.activeInHierarchy || FindPart(s, "ghost_dagger_blade") == null)
                {
                    allSlotsOk = false;
                    continue;
                }
                Vector3 p = s.transform.localPosition;
                if (Mathf.Abs(p.x-slots[target].x)>0.001f || Mathf.Abs(p.z-slots[target].z)>0.001f
                    || Mathf.Abs(p.y-slots[target].y)>0.061f || Quaternion.Angle(s.transform.localRotation, Quaternion.identity)>0.1f)
                    allSlotsOk = false;
            }
            engine.State.GhostMerchant.Offers = new List<string> { "cool_stardust", "ticket_success", "ticket_success" };
            gp.SyncOffers(engine);
            GameObject replaced = gp.GetFloatingOfferRoot(2);
            BoxCollider replacedCol = replaced != null ? replaced.GetComponent<BoxCollider>() : null;
            bool restored = replacedCol != null && replacedCol.enabled
                && Vector3.Distance(replacedCol.center, new Vector3(0f,0.14f,0f)) < 0.001f
                && Vector3.Distance(replacedCol.size, new Vector3(0.42f,0.48f,0.42f)) < 0.001f;

            engine.State.GhostMerchant.Offers = originalOffers;
            engine.State.GhostMerchant.DisplaySlots = originalDisplaySlots;
            gp.SyncOffers(engine);
            ctrl.RefreshAll();
            if (advance != null && hoverField != null)
            {
                hoverField.SetValue(gp, 0f);
                advance.Invoke(gp, new object[] { 0f });
            }
            check(allSlotsOk && restored,
                $"dagger uses each tested floating offer slot and leaves other offers' colliders unchanged (allSlots={allSlotsOk}, restoredCollider={restored})");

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

        private sealed class DaggerPart
        {
            public Transform transform;
            public Renderer renderer;
            public Bounds bounds;
            public int indexCount;
            public readonly List<Vector3> vertices = new List<Vector3>();
        }

        private static string MaterialKind(Renderer r, Material m)
        {
            string n = m != null ? m.name.ToLowerInvariant() : "";
            const string a = "merchant_knife_";
            const string b = "merchantknife_";
            int i = n.IndexOf(a, StringComparison.Ordinal);
            int len = a.Length;
            if (i < 0) { i = n.IndexOf(b, StringComparison.Ordinal); len = b.Length; }
            if (i < 0) return "";
            string kind = n.Substring(i+len);
            int end = kind.IndexOf(' ');
            return end >= 0 ? kind.Substring(0,end) : kind;
        }

        // Supports both Unity import modes: separate OBJ objects and one mesh with material submeshes.
        private static DaggerPart FindPart(GameObject root, string name)
        {
            string wanted = name.Substring("ghost_dagger_".Length);
            DaggerPart result = null;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.activeSelf || mf.sharedMesh == null) continue;
                Renderer r = mf.GetComponent<Renderer>();
                if (r == null) continue;
                Mesh mesh = mf.sharedMesh;
                Material[] mats = r.sharedMaterials;
                Vector3[] vs = mesh.vertices;
                for (int submesh = 0; submesh < mesh.subMeshCount && submesh < mats.Length; submesh++)
                {
                    string kind = MaterialKind(r, mats[submesh]);
                    bool match = wanted == kind
                        || (wanted == "blade" && kind == "edge")
                        || (wanted == "grip" && kind == "wrap")
                        || (wanted == "pommel" && kind == "guard");
                    if (!match) continue;
                    if (result == null) result = new DaggerPart { transform = mf.transform, renderer = r };
                    if (result.transform != mf.transform)
                    {
                        // Separate imported pommel is handled below; separate guard keeps its own transform.
                        if (wanted == "pommel") continue;
                        continue;
                    }
                    int[] indices = mesh.GetTriangles(submesh);
                    result.indexCount += indices.Length;
                    foreach (int index in new HashSet<int>(indices))
                    {
                        Vector3 v = vs[index];
                        if (result.vertices.Count == 0) result.bounds = new Bounds(v, Vector3.zero);
                        else result.bounds.Encapsulate(v);
                        result.vertices.Add(v);
                    }
                }
            }

            if (result != null && (wanted == "guard" || wanted == "pommel"))
            {
                // Pommel and crossguard share a material. Separate them by their geometry
                // when Unity merges the model; the crossguard is the upper metal piece.
                float minY = result.bounds.min.y, maxY = result.bounds.max.y;
                bool separatePommel = false, separateGuard = false;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "ghost_dagger_pommel") separatePommel = true;
                    if (t.name == "ghost_dagger_guard") separateGuard = true;
                }
                if (wanted == "pommel" && separatePommel)
                {
                    foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.name != "ghost_dagger_pommel" || mf.sharedMesh == null) continue;
                        result = new DaggerPart { transform = mf.transform, renderer = mf.GetComponent<Renderer>(), bounds = mf.sharedMesh.bounds };
                        result.vertices.AddRange(mf.sharedMesh.vertices);
                        result.indexCount = (int)mf.sharedMesh.GetIndexCount(0);
                    }
                }
                else if (!separatePommel && !separateGuard && maxY > minY)
                {
                    float middle = (minY+maxY)*0.5f;
                    var kept = new List<Vector3>();
                    foreach (Vector3 v in result.vertices)
                        if (wanted == "guard" ? v.y >= middle : v.y < middle) kept.Add(v);
                    result.vertices.Clear();
                    result.vertices.AddRange(kept);
                    for (int i = 0; i < kept.Count; i++)
                    {
                        if (i == 0) result.bounds = new Bounds(kept[i], Vector3.zero);
                        else result.bounds.Encapsulate(kept[i]);
                    }
                }
            }
            return result;
        }

        private static Vector3 ExtremeY(List<Vector3> vs, bool maximum)
        {
            Vector3 best = vs.Count > 0 ? vs[0] : Vector3.zero;
            foreach (Vector3 v in vs)
                if (maximum ? v.y > best.y : v.y < best.y) best = v;
            if (!maximum)
            {
                // Center of the flat pommel end cap.
                Vector3 sum = Vector3.zero;
                int count = 0;
                foreach (Vector3 v in vs)
                {
                    if (Mathf.Abs(v.y-best.y) < 0.0005f) { sum += v; count++; }
                }
                if (count > 0) best = sum/count;
            }
            return best;
        }

        private static float ComputeMerchantHeadSize(GameObject ghostRoot, out string info)
        {
            Transform root = ghostRoot.transform;
            MeshFilter cloak = null, face = null;
            Transform offers = root.Find("GhostFloatingOffers_v25");
            foreach (MeshFilter mf in ghostRoot.GetComponentsInChildren<MeshFilter>(false))
            {
                if (offers != null && mf.transform.IsChildOf(offers)) continue;
                Renderer r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled || mf.sharedMesh == null) continue;
                string n = mf.name.ToLowerInvariant();
                if (n.Contains("hood_void") || n.Contains("hoodfacevoid")) face = mf;
                if (n == "cloak") cloak = mf;
            }
            if (cloak == null || face == null)
            {
                info = "merchant head: cloak or hood face not found";
                return 0f;
            }

            float faceMin = float.MaxValue, faceMax = float.MinValue;
            foreach (Vector3 v in face.sharedMesh.vertices)
            {
                float y = root.InverseTransformPoint(face.transform.TransformPoint(v)).y;
                faceMin = Mathf.Min(faceMin, y);
                faceMax = Mathf.Max(faceMax, y);
            }
            float top = float.MinValue;
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (Vector3 v in cloak.sharedMesh.vertices)
            {
                Vector3 p = root.InverseTransformPoint(cloak.transform.TransformPoint(v));
                top = Mathf.Max(top, p.y);
                if (p.y >= (faceMin+faceMax)*0.5f)
                {
                    minX = Mathf.Min(minX, p.x);
                    maxX = Mathf.Max(maxX, p.x);
                }
            }
            float height = (top-faceMin)*Mathf.Abs(root.lossyScale.y);
            float width = (maxX-minX)*Mathf.Abs(root.lossyScale.x);
            info = $"merchant head height={height:F3}m, hood width={width:F3}m";
            return height;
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
