#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Follow-up checks for PR #17 review: wall-sword part colours vs the same form on the anvil,
    /// value-label format/glyph, and relic-shelf adjacency, aiming and vending spacing.
    /// </summary>
    public static class SwordRackFollowupProbe
    {
        private const bool DebugDumps = false;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private sealed class Shot
        {
            public Texture2D tex;
            public Camera cam;
        }

        public static void Run(ForgeGameController ctrl, Camera cam, string outDir, string prefix,
            Action<bool, string> check, Action<string> info)
        {
            var rack = ctrl.swordRackStation;
            CheckColours(ctrl, rack, cam, outDir, prefix, check, info);
            CheckLabels(ctrl, rack, cam, outDir, prefix, check, info);
            CheckShelf(ctrl, rack, cam, check, info);
        }

        // ---------------- colours ----------------

        private static Camera _shotCam;
        private static Camera ShotCam(Camera like)
        {
            if (_shotCam == null)
            {
                var go = new GameObject("RackFollowupProbeCamera");
                _shotCam = go.AddComponent<Camera>();
                _shotCam.CopyFrom(like);
                _shotCam.enabled = false;
                _shotCam.targetTexture = null;
            }
            _shotCam.fieldOfView = like.fieldOfView;
            _shotCam.nearClipPlane = 0.05f;
            return _shotCam;
        }

        private static Texture2D Render(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = prevTarget;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        private static void PlaceCamera(ForgeGameController ctrl, Camera cam, Vector3 pos, Vector3 look)
        {
            var rig = ctrl.cameraRig;
            rig.transform.position = pos;
            rig.LookAtWorldPointImmediate(look);
            cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
            var sc = ShotCam(cam);
            sc.transform.position = cam.transform.position;
            sc.transform.rotation = cam.transform.rotation;
            Physics.SyncTransforms();
        }

        private static string PartKey(Renderer r)
        {
            string n = r.gameObject.name.ToLowerInvariant();
            return n;
        }

        /// <summary>Median rendered colour of one part, measured with every other renderer of the sword hidden.</summary>
        private static Color? MeasurePart(Camera cam, Renderer[] all, Renderer part, int w, int h)
        {
            var saved = all.Select(r => r.enabled).ToArray();
            for (int i = 0; i < all.Length; i++) all[i].enabled = all[i] == part;
            Texture2D only = Render(cam, w, h);
            part.enabled = false;
            Texture2D none = Render(cam, w, h);
            if (part.name == "green" || part.name == "silver")
            {
                Debug.Log($"[RackProbe] DBG cam {cam.name} parent={(cam.transform.parent!=null?cam.transform.parent.name:"")} localPos={cam.transform.localPosition:F2} localRot={cam.transform.localEulerAngles:F1} worldRot={cam.transform.eulerAngles:F1} fov={cam.fieldOfView} mask={cam.cullingMask} rect={cam.rect} enabled={cam.enabled} target={(cam.targetTexture!=null?cam.targetTexture.width+"x"+cam.targetTexture.height:"null")}");
                if (DebugDumps) File.WriteAllBytes("/workspace/forgetax-fix/p1-rack-evidence-3/dbg_" + part.name + "_" + cam.transform.position.x.ToString("F2") + "_only.png", only.EncodeToPNG());
                if (DebugDumps) File.WriteAllBytes("/workspace/forgetax-fix/p1-rack-evidence-3/dbg_" + part.name + "_" + cam.transform.position.x.ToString("F2") + "_none.png", none.EncodeToPNG());
            }
            for (int i = 0; i < all.Length; i++) all[i].enabled = saved[i];

            Color32[] a = only.GetPixels32();
            Color32[] b = none.GetPixels32();
            var rs = new List<float>(); var gs = new List<float>(); var bs = new List<float>();
            for (int i = 0; i < a.Length; i++)
            {
                int d = Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
                if (d > 12) { rs.Add(a[i].r); gs.Add(a[i].g); bs.Add(a[i].b); }
            }
            UnityEngine.Object.DestroyImmediate(only);
            UnityEngine.Object.DestroyImmediate(none);
            if (rs.Count < 30) { Debug.Log($"[RackProbe] DBG part {part.name} diffpx={rs.Count} camPos={cam.transform.position:F2} fwd={cam.transform.forward:F2} aspect={cam.aspect} enabled={part.enabled} visible={part.isVisible} bounds={part.bounds}"); return null; }
            rs.Sort(); gs.Sort(); bs.Sort();
            int m = rs.Count / 2;
            return new Color(rs[m] / 255f, gs[m] / 255f, bs[m] / 255f, rs.Count);
        }

        private static float Dist(Color a, Color b)
        {
            return Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b)) * 255f;
        }

        private static Vector3 ChromaV(Color c)
        {
            float sum = c.r + c.g + c.b;
            if (sum < 1e-4f) return Vector3.zero;
            return new Vector3(c.r / sum, c.g / sum, c.b / sum);
        }
        private static string Chroma(Color c) { Vector3 v = ChromaV(c); return $"({v.x:F2},{v.y:F2},{v.z:F2})"; }
        private static float ChromaDist(Color a, Color b) => Vector3.Distance(ChromaV(a), ChromaV(b));

        private static string F(Color c) => $"({Mathf.RoundToInt(c.r * 255)},{Mathf.RoundToInt(c.g * 255)},{Mathf.RoundToInt(c.b * 255)})";

        private static void CheckColours(ForgeGameController ctrl, SwordRackStation rack, Camera cam, string outDir, string prefix,
            Action<bool, string> check, Action<string> info)
        {
            string[] forms = { "yggdrasil", "excalibur", "worn_sword", "continent_cleaving_citadel" };
            bool anvilTierWash = false;
            var hudCanvas = GameObject.Find("MinimalHUD_Canvas");
            bool hudWas = hudCanvas != null && hudCanvas.activeSelf;
            if (hudCanvas != null) hudCanvas.SetActive(false);
            var hover = ctrl.hoverAndBeacon;
            if (hover != null) hover.ClearHoverHighlight();
            try
            {
                foreach (string formId in forms)
                {
                    var form = SwordForms.Get(formId);
                    // Wall
                    SetupOne(ctrl, form);
                    int slot = -1;
                    for (int i = 0; i < rack.slotRoots.Length; i++)
                        if (rack.slotRoots[i].gameObject.activeSelf && slot < 0) slot = i;
                    Transform slotRoot = rack.slotRoots[slot];
                    Renderer[] wallR = slotRoot.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
                    Bounds wb = wallR[0].bounds; foreach (var r in wallR) wb.Encapsulate(r.bounds);
                    Vector3 wallEye = new Vector3(-0.70f, 1.75f, SwordRackStation.WallCenterZ);
                    PlaceCamera(ctrl, cam, wallEye, new Vector3(-4.08f, 1.75f, SwordRackStation.WallCenterZ));
                    if (hover != null) hover.ClearHoverHighlight();
                    info($"P1 rack colour {formId}: slotRoot active={slotRoot.gameObject.activeInHierarchy} children=[{string.Join(",", slotRoot.GetComponentsInChildren<Transform>(true).Select(t => t.name + (t.gameObject.activeSelf ? "" : "(off)")))}]");

                    bool noBlock = true;
                    foreach (var r in wallR)
                    {
                        if (!r.HasPropertyBlock()) continue;
                        var mpb = new MaterialPropertyBlock();
                        r.GetPropertyBlock(mpb);
                        Color e = mpb.GetColor(EmissionId);
                        Color baseE = r.sharedMaterial.HasProperty(EmissionId) ? r.sharedMaterial.GetColor(EmissionId) : Color.black;
                        if (e.maxColorComponent > baseE.maxColorComponent + 0.01f) noBlock = false;
                    }
                    check(noBlock, $"P1 rack colour: wall {formId} (+{form.GradeMin}) renderers carry no tier/heat emission wash");

                    var wallTex = Render(cam, 1600, 720);
                    if (DebugDumps) File.WriteAllBytes("/workspace/forgetax-fix/p1-rack-evidence-3/dbg_wallfull_" + formId + ".png", wallTex.EncodeToPNG());
                    var wallCols = new Dictionary<string, Color>();
                    foreach (var r in wallR)
                    {
                        Color? c = MeasurePart(cam, wallR, r, 1600, 720);
                        if (c.HasValue) wallCols[PartKey(r)] = c.Value;
                        else info($"P1 rack colour {formId} wall part {r.name} too few pixels");
                    }
                    info($"P1 rack colour {formId}: slot={slot} wallRenderers={wallR.Length} [{string.Join(",", wallR.Select(r => r.name))}] eye={wallEye:F2} loc={ctrl.SwordLocation}");

                    // Same form on the anvil
                    ctrl.OnPickUpSwordFromRack(slot);
                    ctrl.OnPlaceSwordOnAnvil();
                    ctrl.RefreshAll();
                    var anvil = ctrl.anvilSwordVisual;
                    Transform model = null;
                    foreach (var t in anvil.GetComponentsInChildren<Transform>(false))
                        if (t.name == "Sword3D_" + formId) { model = t; break; }
                    if (model == null)
                    {
                        check(false, $"P1 rack colour: anvil shows 3D model of {formId} (location={ctrl.SwordLocation})");
                        UnityEngine.Object.DestroyImmediate(wallTex);
                        continue;
                    }
                    Renderer[] anvilR = model.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
                    Bounds ab = anvilR[0].bounds; foreach (var r in anvilR) ab.Encapsulate(r.bounds);
                    // Look straight down onto the anvil sword from above, matching the wall's straight-on view of the blade face.
                    Vector3 anvilEye = ab.center + Vector3.up * 1.6f;
                    var rig = ctrl.cameraRig;
                    rig.transform.position = anvilEye;
                    cam.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    Physics.SyncTransforms();
                    if (hover != null) hover.ClearHoverHighlight();
                    var anvilTex = Render(cam, 1600, 720);
                    if (DebugDumps) File.WriteAllBytes("/workspace/forgetax-fix/p1-rack-evidence-3/dbg_anvilfull_" + formId + ".png", anvilTex.EncodeToPNG());
                    var anvilCols = new Dictionary<string, Color>();
                    foreach (var r in anvilR)
                    {
                        Color? c = MeasurePart(cam, anvilR, r, 1600, 720);
                        if (c.HasValue) anvilCols[PartKey(r)] = c.Value;
                        else info($"P1 rack colour {formId} anvil part {r.name} too few pixels");
                    }
                    info($"P1 rack colour {formId}: anvilRenderers={anvilR.Length} [{string.Join(",", anvilR.Select(r => r.name))}] bounds={ab} loc={ctrl.SwordLocation}");

                    // Anvil as displayed may carry the tier glow (ApplyForgeState) for +30 swords; also measure the
                    // anvil model with its property blocks cleared, i.e. the plain sculpted part materials.
                    var savedBlocks = new MaterialPropertyBlock[anvilR.Length];
                    var hadBlock = new bool[anvilR.Length];
                    for (int i = 0; i < anvilR.Length; i++)
                    {
                        hadBlock[i] = anvilR[i].HasPropertyBlock();
                        savedBlocks[i] = new MaterialPropertyBlock();
                        anvilR[i].GetPropertyBlock(savedBlocks[i]);
                        Color e = savedBlocks[i].GetColor(EmissionId);
                        if (hadBlock[i] && e.maxColorComponent > 0.1f) anvilTierWash = true;
                    }
                    for (int i = 0; i < anvilR.Length; i++) anvilR[i].SetPropertyBlock(null);
                    var anvilMatTex = Render(cam, 1600, 720);
                    var anvilMatCols = new Dictionary<string, Color>();
                    foreach (var r in anvilR)
                    {
                        Color? c = MeasurePart(cam, anvilR, r, 1600, 720);
                        if (c.HasValue) anvilMatCols[PartKey(r)] = c.Value;
                    }
                    for (int i = 0; i < anvilR.Length; i++) if (hadBlock[i]) anvilR[i].SetPropertyBlock(savedBlocks[i]);

                    int compared = 0, bad = 0;
                    foreach (var kv in wallCols)
                    {
                        if (!anvilMatCols.TryGetValue(kv.Key, out Color am)) continue;
                        anvilCols.TryGetValue(kv.Key, out Color ad);
                        compared++;
                        float cd = ChromaDist(kv.Value, am);
                        bool ok = cd <= 0.18f;
                        if (!ok) bad++;
                        info($"P1 rack colour {formId} part={kv.Key}: wall={F(kv.Value)} anvilDisplayed={F(ad)} anvilPlainMaterial={F(am)} wallChroma={Chroma(kv.Value)} anvilPlainChroma={Chroma(am)} chromaDist={cd:F3} {(ok ? "ok" : "DIFF")}");
                    }
                    check(compared >= 3 && bad == 0,
                        $"P1 rack colour: wall {formId} (+{form.GradeMin}) part colours match the same form's plain materials on the anvil ({compared - bad}/{compared} parts within chroma distance 0.18; residual is wall-vs-anvil light colour)");

                    // Close-up comparison strip: wall crop | anvil crop
                    SavePair(wallTex, wb, cam, anvilMatTex, ab, Path.Combine(outDir, $"{prefix}_colour_{formId}_wall_vs_anvil.png"), ctrl, wallEye, new Vector3(-4.08f, 1.75f, SwordRackStation.WallCenterZ), anvilEye);
                    UnityEngine.Object.DestroyImmediate(wallTex);
                    UnityEngine.Object.DestroyImmediate(anvilTex);
                    UnityEngine.Object.DestroyImmediate(anvilMatTex);
                }
                info($"P1 rack colour: anvil +30 swords carry tier-glow emission wash on the anvil too = {anvilTierWash}");
            }
            finally
            {
                if (hudCanvas != null) hudCanvas.SetActive(hudWas);
            }
        }

        private static void SavePair(Texture2D wall, Bounds wb, Camera cam, Texture2D anvil, Bounds ab, string path,
            ForgeGameController ctrl, Vector3 wallEye, Vector3 wallLook, Vector3 anvilEye)
        {
            // Re-render is not needed; crops are taken from the saved full frames using projected bounds.
            PlaceCamera(ctrl, cam, wallEye, wallLook);
            cam.aspect = (float)wall.width / wall.height;
            Rect wr = ProjectRect(cam, wb, wall.width, wall.height);
            var rig = ctrl.cameraRig;
            rig.transform.position = anvilEye;
            cam.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            cam.aspect = (float)anvil.width / anvil.height;
            Rect ar = ProjectRect(cam, ab, anvil.width, anvil.height);
            Texture2D wc = Crop(wall, wr);
            Texture2D ac = Crop(anvil, ar);
            int h = 520;
            Texture2D wcs = Scale(wc, h);
            Texture2D acs = Scale(ac, h);
            var outTex = new Texture2D(wcs.width + acs.width + 12, h, TextureFormat.RGB24, false);
            var fill = Enumerable.Repeat(new Color(0.08f, 0.08f, 0.08f), outTex.width * h).ToArray();
            outTex.SetPixels(fill);
            outTex.SetPixels(0, 0, wcs.width, h, wcs.GetPixels());
            outTex.SetPixels(wcs.width + 12, 0, acs.width, h, acs.GetPixels());
            outTex.Apply();
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            foreach (var t in new[] { wc, ac, wcs, acs, outTex }) UnityEngine.Object.DestroyImmediate(t);
        }

        private static Rect ProjectRect(Camera cam, Bounds b, int w, int h)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 v = cam.WorldToViewportPoint(p);
                Vector3 s = new Vector3(v.x * w, v.y * h, v.z);
                minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x);
                minY = Mathf.Min(minY, s.y); maxY = Mathf.Max(maxY, s.y);
            }
            float pad = 20f;
            minX = Mathf.Clamp(minX - pad, 0, w - 1); maxX = Mathf.Clamp(maxX + pad, 1, w);
            minY = Mathf.Clamp(minY - pad, 0, h - 1); maxY = Mathf.Clamp(maxY + pad, 1, h);
            return new Rect(minX, minY, Mathf.Max(1, maxX - minX), Mathf.Max(1, maxY - minY));
        }

        private static Texture2D Crop(Texture2D src, Rect r)
        {
            int x = (int)r.x, y = (int)r.y, w = (int)r.width, h = (int)r.height;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.SetPixels(src.GetPixels(x, y, w, h));
            t.Apply();
            return t;
        }

        private static Texture2D Scale(Texture2D src, int h)
        {
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * (h / (float)src.height)));
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    t.SetPixel(x, y, src.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h));
            t.Apply();
            return t;
        }

        private static void SetupOne(ForgeGameController ctrl, SwordFormDef form)
        {
            var e = new ForgeEngine();
            e.State.Swords.Clear();
            foreach (int branch in new[] { 0, 1 })
            {
                var s = new Sword
                {
                    Id = 7000, BaseValue = ForgeData.BaseSwordValue, Level = form.GradeMin, PeakLevel = form.GradeMin,
                    Source = form.Source, Family = form.Family, Lane = SwordForms.LaneForFamily(form.Family), FamilyBranch = branch
                };
                if (SwordModelLibrary.ResolveFormId(s) == form.Id) { e.State.Swords.Add(s); break; }
            }
            e.State.SelectedSwordId = e.State.Swords[0].Id;
            ctrl.InitializeForProbe(e);
            var sel = typeof(ForgeGameController).GetMethod("OnSelectStarterRelic", BindingFlags.Instance | BindingFlags.Public);
            if (ctrl.Engine.State.StarterRelicChoices != null && ctrl.Engine.State.StarterRelicChoices.Count > 0)
                ctrl.OnSelectStarterRelic(ctrl.Engine.State.StarterRelicChoices[0]);
            ctrl.swordRackStation.FinishDeliveryImmediate();
            ctrl.RefreshAll();
            Physics.SyncTransforms();
        }

        // ---------------- labels ----------------

        private static void CheckLabels(ForgeGameController ctrl, SwordRackStation rack, Camera cam, string outDir, string prefix,
            Action<bool, string> check, Action<string> info)
        {
            Font font = ForgeTax.UI.ForgeFontProvider.GetFont();
            bool hasDot = font != null && font.HasCharacter('\u00b7');
            check(hasDot, $"P1 rack label: separator U+00B7 MIDDLE DOT exists in {(font != null ? font.name : "null")} (procedural dot not needed)");

            var form = SwordForms.Get("excalibur");
            SetupOne(ctrl, form);
            bool format = true, noPlate = true, white = true;
            var texts = new List<string>();
            for (int i = 0; i < rack.slotRoots.Length; i++)
            {
                if (!rack.slotRoots[i].gameObject.activeSelf) continue;
                Text t = rack.GetValueLabel(i);
                if (t == null) { format = false; continue; }
                texts.Add(t.text);
                if (!System.Text.RegularExpressions.Regex.IsMatch(t.text, @"^\+\d+ \u00b7 [0-9][0-9,\.E\+]* G$")) format = false;
                foreach (char c in t.text)
                    if (c > 127 && c != '\u00b7') format = false;
                if (t.font != font) format = false;
                var canvas = t.transform.parent;
                if (canvas.GetComponent<Image>() != null || canvas.GetComponentsInChildren<Image>(true).Length > 0) noPlate = false;
                if (canvas.GetComponentsInChildren<RawImage>(true).Length > 0) noPlate = false;
                Color c2 = t.color;
                if (c2.r < 0.85f || c2.g < 0.85f || c2.b < 0.8f) white = false;
            }
            check(format && texts.Count > 0, $"P1 rack label: format '+N · amount G' with U+00B7 on every slot ({string.Join(" | ", texts)})");
            check(noPlate, "P1 rack label: no backing plate (no Image/RawImage behind the text)");
            check(white, "P1 rack label: text colour is white");

            // Rendered size: glyph height relative to the slot pitch, front view at 1600x720.
            var hudCanvas = GameObject.Find("MinimalHUD_Canvas");
            bool hudWas = hudCanvas != null && hudCanvas.activeSelf;
            if (hudCanvas != null) hudCanvas.SetActive(false);
            try
            {
                float cz = SwordRackStation.WallCenterZ;
                PlaceCamera(ctrl, cam, new Vector3(-.70f, 1.75f, cz), new Vector3(-4.08f, 1.75f, cz));
                Texture2D withText = Render(cam, 1600, 720);
                var labels = new List<Text>();
                for (int i = 0; i < rack.slotRoots.Length; i++)
                {
                    var t = rack.GetValueLabel(i);
                    if (t != null && t.gameObject.activeInHierarchy) labels.Add(t);
                }
                foreach (var t in labels) t.enabled = false;
                Texture2D without = Render(cam, 1600, 720);
                foreach (var t in labels) t.enabled = true;
                Color32[] a = withText.GetPixels32();
                Color32[] b = without.GetPixels32();
                // Use slot 1 label region.
                Text lab = labels[0];
                Vector3 lp = lab.transform.parent.position;
                Vector3 spv = cam.WorldToViewportPoint(lp); Vector3 sp = new Vector3(spv.x * 1600f, spv.y * 720f, spv.z);
                int cx = Mathf.RoundToInt(sp.x), cy = Mathf.RoundToInt(sp.y);
                int minY = int.MaxValue, maxY = int.MinValue, count = 0;
                for (int y = Mathf.Max(0, cy - 60); y < Mathf.Min(720, cy + 60); y++)
                    for (int x = Mathf.Max(0, cx - 200); x < Mathf.Min(1600, cx + 200); x++)
                    {
                        int k = y * 1600 + x;
                        int d = Math.Abs(a[k].r - b[k].r) + Math.Abs(a[k].g - b[k].g) + Math.Abs(a[k].b - b[k].b);
                        if (d > 60) { minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); count++; }
                    }
                Vector3 p0v = cam.WorldToViewportPoint(rack.transform.TransformPoint(new Vector3(SwordRackStation.WallSlotX(0), 0.59f, -0.094f)));
                Vector3 p1v = cam.WorldToViewportPoint(rack.transform.TransformPoint(new Vector3(SwordRackStation.WallSlotX(1), 0.59f, -0.094f)));
                float pitchPx = Mathf.Abs(p1v.x - p0v.x) * 1600f;
                float glyphH = count > 0 ? maxY - minY + 1 : 0;
                info($"P1 rack label rendered: text='{lab.text}' glyphHeight={glyphH}px slotPitch={pitchPx:F1}px ratio={glyphH / pitchPx:F3} pixels={count} fontSize={lab.fontSize} bestFit={lab.resizeTextForBestFit}");
                // ugc_03 / ugc_10 label glyph height is about 7-8 px at 576p; see evidence label_metrics.txt.
                check(count > 0 && glyphH >= 6f && glyphH <= 16f, $"P1 rack label: rendered glyph height {glyphH}px at 1600x720 is small painted text");
                File.WriteAllBytes(Path.Combine(outDir, prefix + "_label_front_1600x720.png"), withText.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(withText);
                UnityEngine.Object.DestroyImmediate(without);
            }
            finally
            {
                if (hudCanvas != null) hudCanvas.SetActive(hudWas);
            }
        }

        // ---------------- relic shelf ----------------

        private static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static void CheckShelf(ForgeGameController ctrl, SwordRackStation rack, Camera cam,
            Action<bool, string> check, Action<string> info)
        {
            SetupOne(ctrl, SwordForms.Get("excalibur"));
            rack.EnsureWallLayout();
            Physics.SyncTransforms();
            GameObject shelf = GameObject.Find("Station_StarterRelicTable");
            if (shelf == null) { check(false, "P1 rack shelf: Station_StarterRelicTable present"); return; }
            Bounds sb = RendererBounds(shelf);
            float boardRight = float.MinValue;
            foreach (string n in new[] { "Rack_Base", "Rack_PostR", "Rack_BarTop", "Rack_BarMid" })
            {
                Transform p = rack.transform.Find(n);
                if (p != null) boardRight = Mathf.Max(boardRight, p.GetComponent<Renderer>().bounds.max.z);
            }
            float gap = sb.min.z - boardRight;
            info($"P1 rack shelf: shelf pos={shelf.transform.position:F3} shelf z=[{sb.min.z:F3},{sb.max.z:F3}] board right edge z={boardRight:F3} gap={gap:F3}m shift={SwordRackStation.RelicShelfShift:F2}");
            check(Mathf.Abs(gap) <= 0.02f, $"P1 rack shelf: relic shelf sits directly beside the right side of the sword board, no wall gap (gap={gap:F3}m)");
            check(sb.min.z >= boardRight - 0.02f, $"P1 rack shelf: relic shelf does not overlap the sword board (shelf south z={sb.min.z:F3}, board right z={boardRight:F3})");

            int slots = SwordRackStation.MaxRackSlots;
            check(slots == 6 && rack.slotRoots.Length == 6, $"P1 rack shelf: sword rack still has 6 slots ({rack.slotRoots.Length})");
            bool scale = true;
            for (int i = 0; i < rack.slotRoots.Length; i++)
            {
                Transform m = rack.slotRoots[i].Find("Sword3D_excalibur");
                if (m != null && Mathf.Abs(m.localScale.x - SwordRackStation.WallSwordScale) > 0.001f) scale = false;
            }
            check(scale, $"P1 rack shelf: wall swords keep display scale {SwordRackStation.WallSwordScale}");

            // Vending machine spacing: shelf north end vs vending machine on the south/west corner.
            GameObject vend = GameObject.Find("VendingMachine");
            if (vend != null)
            {
                Bounds vb = RendererBounds(vend);
                float dz = sb.max.z - vb.max.z;
                bool overlap = sb.Intersects(vb);
                info($"P1 rack shelf: vending bounds x=[{vb.min.x:F3},{vb.max.x:F3}] z=[{vb.min.z:F3},{vb.max.z:F3}], shelf north z={sb.max.z:F3}, overlap={overlap}");
                check(!overlap, "P1 rack shelf: relic shelf does not intersect the vending machine");
            }
            else info("P1 rack shelf: VendingMachine object not found by name");

            // Spacing to the vending machine: the rack's south end vs the vending machine at the south-west corner.
            float boardLeft = float.MaxValue;
            foreach (string n in new[] { "Rack_Base", "Rack_PostL", "Rack_BarTop", "Rack_BarMid" })
            {
                Transform p = rack.transform.Find(n);
                if (p != null) boardLeft = Mathf.Min(boardLeft, p.GetComponent<Renderer>().bounds.min.z);
            }
            if (vend != null)
            {
                Bounds vb = RendererBounds(vend);
                Bounds rb = RendererBounds(rack.gameObject);
                // The vending machine stands on the south wall and reaches into the room, so compare in the
                // horizontal plane: distance between the two footprints (0 when they overlap).
                float dx = Mathf.Max(0f, Mathf.Max(vb.min.x - rb.max.x, rb.min.x - vb.max.x));
                float dz = Mathf.Max(0f, Mathf.Max(vb.min.z - rb.max.z, rb.min.z - vb.max.z));
                float gapV = Mathf.Sqrt(dx * dx + dz * dz);
                bool overlapRack = rb.min.x < vb.max.x && rb.max.x > vb.min.x && rb.min.z < vb.max.z && rb.max.z > vb.min.z;
                info($"P1 rack shelf: rack bounds x=[{rb.min.x:F3},{rb.max.x:F3}] z=[{rb.min.z:F3},{rb.max.z:F3}], vending bounds x=[{vb.min.x:F3},{vb.max.x:F3}] z=[{vb.min.z:F3},{vb.max.z:F3}], footprint distance={gapV:F3}m, overlap={overlapRack}");
                check(!overlapRack && gapV >= 0f, $"P1 rack shelf: sword rack does not overlap the vending machine (footprint distance={gapV:F3}m)");
                check(!sb.Intersects(vb) && sb.min.z > vb.max.z, $"P1 rack shelf: relic shelf stays clear of the vending machine (shelf south z={sb.min.z:F3}, vending north z={vb.max.z:F3})");
            }

            // Relic shelf aiming and interaction.
            var aim = typeof(ForgeGameController).GetMethod("RaycastCenterAim", BindingFlags.Instance | BindingFlags.NonPublic);
            var e0 = new ForgeEngine();
            ctrl.InitializeForProbe(e0);
            rack.FinishDeliveryImmediate();
            ctrl.RefreshAll();
            Physics.SyncTransforms();
            bool needsChoice = ctrl.NeedsStarterRelicChoice();
            int hits = 0, tries = 0;
            var details = new List<string>();
            var starter = shelf.GetComponentsInChildren<WorkshopInteractable>(false)
                .Where(w => w.kind == InteractableKind.StarterRelic && w.enabled && w.gameObject.activeInHierarchy).ToArray();
            WorkshopInteractable firstStarter = null;
            foreach (var t in starter)
            {
                Collider col = t.GetComponent<Collider>();
                Vector3 target = col != null ? col.bounds.center : t.transform.position;
                PlaceCamera(ctrl, cam, new Vector3(-1.6f, 1.66f, target.z), target);
                var wi = (WorkshopInteractable)aim.Invoke(ctrl, null);
                tries++;
                bool ok = wi == t;
                if (ok) { hits++; if (firstStarter == null) firstStarter = t; }
                details.Add($"{t.name}#{t.slotIndex}:{(wi != null ? wi.name + "#" + wi.slotIndex : "none")}");
            }
            info($"P1 rack shelf starter aim (needsChoice={needsChoice}): " + string.Join(", ", details));
            check(needsChoice && starter.Length == 3 && hits == tries,
                $"P1 rack shelf: before choosing, aiming at each of the 3 starter relics resolves to that relic ({hits}/{tries})");

            bool picked = false;
            if (firstStarter != null)
            {
                var table = ctrl.starterRelicTable;
                string relicId = table != null ? table.GetRelicIdForSlot(firstStarter.slotIndex) : null;
                ctrl.OnSelectStarterRelic(relicId);
                ctrl.RefreshAll();
                Physics.SyncTransforms();
                picked = !ctrl.NeedsStarterRelicChoice();
            }
            check(picked, $"P1 rack shelf: selecting the aimed starter relic works after the shelf move (choiceDone={picked})");

            int ehits = 0, etries = 0;
            var edetails = new List<string>();
            foreach (var t in shelf.GetComponentsInChildren<WorkshopInteractable>(true)
                         .Where(w => w.gameObject.name.StartsWith("EquippedRelicSlot_") && w.enabled && w.gameObject.activeInHierarchy))
            {
                Collider col = t.GetComponent<Collider>();
                Vector3 target = col != null ? col.bounds.center : t.transform.position;
                PlaceCamera(ctrl, cam, new Vector3(-1.6f, 1.66f, target.z), target);
                var wi = (WorkshopInteractable)aim.Invoke(ctrl, null);
                etries++;
                if (wi == t) ehits++;
                edetails.Add($"{t.name}:{(wi != null ? wi.name : "none")}");
            }
            info("P1 rack shelf equipped aim: " + string.Join(", ", edetails));
            check(etries > 0 && ehits == etries, $"P1 rack shelf: aiming at each equipped relic slot resolves to that slot ({ehits}/{etries})");
        }
    }
}
#endif
