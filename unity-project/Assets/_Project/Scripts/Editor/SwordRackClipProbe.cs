#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using ForgeTax.Core;
using ForgeTax.UI;
using ForgeTax.Workshop;
using Debug = UnityEngine.Debug;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Verifies the single-row west-wall sword rack for every sword form using actual mesh triangles.
    /// Output directory: "-probeOut &lt;dir&gt;", default &lt;project&gt;/Logs/ProbeOutput.
    /// </summary>
    public static class SwordRackClipProbe
    {
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";

        public static string ResolveOutDir(string subDir = null)
        {
            string baseDir = GetArg("-probeOut", null);
            if (string.IsNullOrWhiteSpace(baseDir))
                baseDir = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Logs", "ProbeOutput");
            return string.IsNullOrWhiteSpace(subDir) ? baseDir : Path.Combine(baseDir, subDir);
        }

        private static string GetArg(string flag, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                    return args[i + 1];
            return fallback;
        }

        private struct Tri
        {
            public Vector3 a, b, c, min, max;
            public Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                this.a = a; this.b = b; this.c = c;
                min = Vector3.Min(a, Vector3.Min(b, c));
                max = Vector3.Max(a, Vector3.Max(b, c));
            }
            public Vector3 Center => (a + b + c) / 3f;
        }

        private static bool Overlap(Vector3 amin, Vector3 amax, Vector3 bmin, Vector3 bmax)
        {
            const float e = 0.000001f;
            return amin.x <= bmax.x + e && amax.x >= bmin.x - e &&
                   amin.y <= bmax.y + e && amax.y >= bmin.y - e &&
                   amin.z <= bmax.z + e && amax.z >= bmin.z - e;
        }

        private struct Node
        {
            public Vector3 min, max;
            public int left, right, start, count;
        }

        private sealed class Geometry
        {
            public string name;
            public Tri[] tris;
            public Node[] nodes;
            public Vector3 min, max;
            public int nodeCount;

            public Geometry(string name, List<Tri> list)
            {
                this.name = name;
                tris = list.ToArray();
                min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                nodes = new Node[tris.Length * 2 + 1];
                if (tris.Length > 0)
                {
                    Build(0, tris.Length);
                    min = nodes[0].min; max = nodes[0].max;
                }
                else min = max = Vector3.zero;
            }

            private int Build(int start, int count)
            {
                int id = nodeCount++;
                Vector3 lo = tris[start].min, hi = tris[start].max;
                Vector3 clo = tris[start].Center, chi = clo;
                for (int i = start + 1; i < start + count; i++)
                {
                    lo = Vector3.Min(lo, tris[i].min);
                    hi = Vector3.Max(hi, tris[i].max);
                    Vector3 c = tris[i].Center;
                    clo = Vector3.Min(clo, c); chi = Vector3.Max(chi, c);
                }
                nodes[id].min = lo; nodes[id].max = hi;
                if (count <= 8)
                {
                    nodes[id].start = start; nodes[id].count = count;
                    return id;
                }
                Vector3 ext = chi - clo;
                int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : (ext.y >= ext.z ? 1 : 2);
                float pivot = (clo[axis] + chi[axis]) * 0.5f;
                int l = start, r = start + count - 1;
                while (l <= r)
                {
                    if (tris[l].Center[axis] < pivot)
                    {
                        l++;
                    }
                    else
                    {
                        Tri t = tris[l]; tris[l] = tris[r]; tris[r] = t;
                        r--;
                    }
                }
                int split = l;
                if (split <= start + count / 8 || split >= start + count - count / 8)
                    split = start + count / 2;
                int left = Build(start, split - start);
                int right = Build(split, start + count - split);
                nodes[id].left = left; nodes[id].right = right;
                return id;
            }
        }


        private static bool SegTri(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 d = q - p, e1 = b - a, e2 = c - a;
            Vector3 h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            float scale = d.magnitude * e1.magnitude * e2.magnitude;
            if (scale <= 1e-20f || Mathf.Abs(det) <= 1e-7f * scale) return false;
            float inv = 1f / det;
            Vector3 s = p - a;
            float u = Vector3.Dot(s, h) * inv;
            if (u < -1e-6f || u > 1f + 1e-6f) return false;
            Vector3 vq = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, vq) * inv;
            if (v < -1e-6f || u + v > 1f + 1e-6f) return false;
            float t = Vector3.Dot(e2, vq) * inv;
            return t >= -1e-6f && t <= 1f + 1e-6f;
        }

        private static Vector2 Project(Vector3 p, int axis)
        {
            if (axis == 0) return new Vector2(p.y, p.z);
            if (axis == 1) return new Vector2(p.x, p.z);
            return new Vector2(p.x, p.y);
        }

        private static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static bool Seg2(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            const float e = 1e-8f;
            if (Mathf.Max(a.x, b.x) < Mathf.Min(c.x, d.x) - e || Mathf.Max(c.x, d.x) < Mathf.Min(a.x, b.x) - e ||
                Mathf.Max(a.y, b.y) < Mathf.Min(c.y, d.y) - e || Mathf.Max(c.y, d.y) < Mathf.Min(a.y, b.y) - e)
                return false;
            float o1 = Cross2(b - a, c - a), o2 = Cross2(b - a, d - a);
            float o3 = Cross2(d - c, a - c), o4 = Cross2(d - c, b - c);
            return ((o1 <= e && o2 >= -e) || (o1 >= -e && o2 <= e)) &&
                   ((o3 <= e && o4 >= -e) || (o3 >= -e && o4 <= e));
        }

        private static bool In2(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float x = Cross2(b - a, p - a), y = Cross2(c - b, p - b), z = Cross2(a - c, p - c);
            const float e = 1e-8f;
            return (x >= -e && y >= -e && z >= -e) || (x <= e && y <= e && z <= e);
        }

        private static bool TriTri(Tri x, Tri y)
        {
            if (!Overlap(x.min, x.max, y.min, y.max)) return false;
            if (SegTri(x.a, x.b, y.a, y.b, y.c) || SegTri(x.b, x.c, y.a, y.b, y.c) || SegTri(x.c, x.a, y.a, y.b, y.c) ||
                SegTri(y.a, y.b, x.a, x.b, x.c) || SegTri(y.b, y.c, x.a, x.b, x.c) || SegTri(y.c, y.a, x.a, x.b, x.c))
                return true;

            Vector3 n = Vector3.Cross(x.b - x.a, x.c - x.a);
            Vector3 m = Vector3.Cross(y.b - y.a, y.c - y.a);
            if (n.sqrMagnitude < 1e-20f || m.sqrMagnitude < 1e-20f) return false;
            n.Normalize();
            const float eps = 0.00001f;
            if (Mathf.Abs(Vector3.Dot(n, y.a - x.a)) > eps ||
                Mathf.Abs(Vector3.Dot(n, y.b - x.a)) > eps ||
                Mathf.Abs(Vector3.Dot(n, y.c - x.a)) > eps) return false;
            Vector3 an = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            int axis = an.x >= an.y && an.x >= an.z ? 0 : (an.y >= an.z ? 1 : 2);
            Vector2 a0 = Project(x.a, axis), a1 = Project(x.b, axis), a2 = Project(x.c, axis);
            Vector2 b0 = Project(y.a, axis), b1 = Project(y.b, axis), b2 = Project(y.c, axis);
            if (In2(a0, b0, b1, b2) || In2(b0, a0, a1, a2)) return true;
            return Seg2(a0, a1, b0, b1) || Seg2(a0, a1, b1, b2) || Seg2(a0, a1, b2, b0) ||
                   Seg2(a1, a2, b0, b1) || Seg2(a1, a2, b1, b2) || Seg2(a1, a2, b2, b0) ||
                   Seg2(a2, a0, b0, b1) || Seg2(a2, a0, b1, b2) || Seg2(a2, a0, b2, b0);
        }

        private static int CountIntersections(Geometry a, Geometry b)
        {
            if (a.tris.Length == 0 || b.tris.Length == 0 || !Overlap(a.min, a.max, b.min, b.max)) return 0;
            return CountNodes(a, 0, b, 0);
        }

        private static int CountNodes(Geometry a, int ia, Geometry b, int ib)
        {
            Node na = a.nodes[ia], nb = b.nodes[ib];
            if (!Overlap(na.min, na.max, nb.min, nb.max)) return 0;
            if (na.count > 0 && nb.count > 0)
            {
                int n = 0;
                for (int i = na.start; i < na.start + na.count; i++)
                    for (int j = nb.start; j < nb.start + nb.count; j++)
                        if (TriTri(a.tris[i], b.tris[j])) n++;
                return n;
            }
            if (na.count == 0 && (nb.count > 0 || (na.max - na.min).sqrMagnitude >= (nb.max - nb.min).sqrMagnitude))
                return CountNodes(a, na.left, b, ib) + CountNodes(a, na.right, b, ib);
            return CountNodes(a, ia, b, nb.left) + CountNodes(a, ia, b, nb.right);
        }

        // Detect complete containment, where surfaces need not intersect.
        private static bool Inside(Vector3 p, Geometry g)
        {
            if (g.tris.Length == 0) return false;
            const float e = 0.0001f;
            if (p.x <= g.min.x + e || p.y <= g.min.y + e || p.z <= g.min.z + e ||
                p.x >= g.max.x - e || p.y >= g.max.y - e || p.z >= g.max.z - e) return false;
            return RayCount(p, new Vector3(0.936f, 0.238f, 0.258f).normalized, g, 0) % 2 == 1 &&
                   RayCount(p, new Vector3(-0.317f, 0.911f, 0.264f).normalized, g, 0) % 2 == 1;
        }

        private static int RayCount(Vector3 p, Vector3 d, Geometry g, int id)
        {
            Node n = g.nodes[id];
            float tmin = 0f, tmax = 100f;
            for (int k = 0; k < 3; k++)
            {
                float t1 = (n.min[k] - p[k]) / d[k], t2 = (n.max[k] - p[k]) / d[k];
                if (t1 > t2) { float t = t1; t1 = t2; t2 = t; }
                tmin = Mathf.Max(tmin, t1); tmax = Mathf.Min(tmax, t2);
                if (tmin > tmax) return 0;
            }
            if (n.count == 0) return RayCount(p, d, g, n.left) + RayCount(p, d, g, n.right);
            int count = 0;
            for (int i = n.start; i < n.start + n.count; i++)
                if (SegTri(p, p + d * 100f, g.tris[i].a, g.tris[i].b, g.tris[i].c)) count++;
            return count;
        }

        private static HashSet<string> _unreadable = new HashSet<string>();

        private sealed class MeshCacheEntry
        {
            public Vector3[] vertices;
            public int[] indices;
        }
        private static readonly Dictionary<int, MeshCacheEntry> MeshCache = new Dictionary<int, MeshCacheEntry>();

        private static void Extract(MeshFilter mf, List<Tri> list)
        {
            if (mf == null || !mf.gameObject.activeInHierarchy) return;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) return;
            Mesh mesh = mf.sharedMesh;
            if (mesh == null) return;

            int key = mesh.GetInstanceID();
            if (!MeshCache.TryGetValue(key, out MeshCacheEntry entry))
            {
                entry = new MeshCacheEntry();
                var dataArray = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
                try
                {
                    var data = dataArray[0];
                    entry.vertices = new Vector3[data.vertexCount];
                    using (var vertices = new Unity.Collections.NativeArray<Vector3>(data.vertexCount, Unity.Collections.Allocator.Temp))
                    {
                        data.GetVertices(vertices);
                        vertices.CopyTo(entry.vertices);
                    }
                    var indices = new List<int>();
                    for (int sub = 0; sub < data.subMeshCount; sub++)
                    {
                        var desc = data.GetSubMesh(sub);
                        if (desc.topology != MeshTopology.Triangles) continue;
                        using (var ix = new Unity.Collections.NativeArray<int>(desc.indexCount, Unity.Collections.Allocator.Temp))
                        {
                            data.GetIndices(ix, sub, true);
                            indices.AddRange(ix.ToArray());
                        }
                    }
                    entry.indices = indices.ToArray();
                }
                finally { dataArray.Dispose(); }
                if (entry.vertices.Length == 0 && mesh.vertexCount > 0)
                    _unreadable.Add(AssetDatabase.GetAssetPath(mesh) + ":" + mesh.name);
                MeshCache[key] = entry;
            }

            Matrix4x4 m = mf.transform.localToWorldMatrix;
            var world = new Vector3[entry.vertices.Length];
            for (int i = 0; i < world.Length; i++) world[i] = m.MultiplyPoint3x4(entry.vertices[i]);
            for (int i = 0; i + 2 < entry.indices.Length; i += 3)
            {
                Vector3 a = world[entry.indices[i]], b = world[entry.indices[i + 1]], c = world[entry.indices[i + 2]];
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-18f) continue;
                list.Add(new Tri(a, b, c));
            }
        }

        private static string HierarchyPath(Transform t)
        {
            string p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        private static bool IsSwordSlot(Transform t, SwordRackStation rack)
        {
            foreach (Transform slot in rack.slotRoots)
                if (slot != null && t.IsChildOf(slot)) return true;
            return false;
        }

        private static Geometry SlotGeometry(SwordRackStation rack, int i)
        {
            var list = new List<Tri>();
            Transform slot = rack.slotRoots[i];
            if (slot != null && slot.gameObject.activeInHierarchy)
                foreach (MeshFilter mf in slot.GetComponentsInChildren<MeshFilter>(false)) Extract(mf, list);
            return new Geometry("slot" + i, list);
        }

        private static List<Geometry> EnvironmentGeometry(SwordRackStation rack)
        {
            var result = new List<Geometry>();
            // Broad phase only: every visible mesh overlapping the west-wall rack region is extracted.
            Vector3 regionMin = new Vector3(-4.6f, -0.3f, -4.6f);
            Vector3 regionMax = new Vector3(-2.6f, 4.3f, 4.0f);
            foreach (MeshFilter mf in UnityEngine.Object.FindObjectsOfType<MeshFilter>())
            {
                if (mf.gameObject.scene != rack.gameObject.scene || IsSwordSlot(mf.transform, rack)) continue;
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || mf.sharedMesh == null) continue;
                Bounds b = mr.bounds;
                if (!Overlap(b.min, b.max, regionMin, regionMax)) continue;
                var list = new List<Tri>();
                Extract(mf, list);
                if (list.Count > 0) result.Add(new Geometry(HierarchyPath(mf.transform), list));
            }
            foreach (SkinnedMeshRenderer smr in UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>())
            {
                if (smr.gameObject.scene != rack.gameObject.scene || !smr.enabled || smr.sharedMesh == null || IsSwordSlot(smr.transform, rack)) continue;
                if (!Overlap(smr.bounds.min, smr.bounds.max, regionMin, regionMax)) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked);
                var vs = baked.vertices;
                var ix = baked.triangles;
                var list = new List<Tri>();
                for (int i = 0; i + 2 < ix.Length; i += 3)
                    list.Add(new Tri(smr.transform.position + smr.transform.rotation * vs[ix[i]],
                                     smr.transform.position + smr.transform.rotation * vs[ix[i + 1]],
                                     smr.transform.position + smr.transform.rotation * vs[ix[i + 2]]));
                UnityEngine.Object.DestroyImmediate(baked);
                if (list.Count > 0) result.Add(new Geometry(HierarchyPath(smr.transform), list));
            }
            return result;
        }

        private static Sword MakeSword(SwordFormDef form, int id)
        {
            foreach (int branch in new[] { 0, 1 })
            {
                Sword s = new Sword
                {
                    Id = id,
                    BaseValue = ForgeData.BaseSwordValue,
                    Level = form.GradeMin,
                    PeakLevel = form.GradeMin,
                    Source = form.Source,
                    Family = form.Family,
                    Lane = SwordForms.LaneForFamily(form.Family),
                    FamilyBranch = branch
                };
                if (SwordModelLibrary.ResolveFormId(s) == form.Id) return s;
            }
            throw new Exception("Cannot construct sword for form " + form.Id);
        }

        private static ForgeEngine Fill(SwordRackStation rack, SwordFormDef[] forms, int count = SwordRackStation.MaxRackSlots)
        {
            var e = new ForgeEngine();
            e.State.Swords.Clear();
            for (int i = 0; i < count; i++)
                e.State.Swords.Add(MakeSword(forms[i % forms.Length], 1000 + i));
            e.State.SelectedSwordId = count > 0 ? e.State.Swords[0].Id : -1;
            rack.RefreshRackSwords(e, SwordCarryLocation.OnSwordRack);
            return e;
        }

        private sealed class Totals
        {
            public int swordPairs, environment, containment, triangles, configurations, bad;
        }

        private static void CheckConfiguration(SwordRackStation rack, List<Geometry> env, SwordFormDef[] forms, Totals total, Action<string> info, string tag)
        {
            ForgeEngine e = Fill(rack, forms);
            var swords = new Geometry[SwordRackStation.MaxRackSlots];
            int before = total.swordPairs + total.environment + total.containment;
            for (int i = 0; i < swords.Length; i++)
            {
                string expected = forms[i % forms.Length].Id;
                Transform model = rack.slotRoots[i].Find("Sword3D_" + expected);
                if (model == null || !model.gameObject.activeInHierarchy)
                {
                    total.bad++;
                    info(tag + " slot " + i + " does not show expected model " + expected);
                }
                swords[i] = SlotGeometry(rack, i);
                Geometry g = swords[i];
                total.triangles += g.tris.Length;
                if (g.tris.Length == 0)
                {
                    total.bad++;
                    info(tag + " slot " + i + " has no triangles");
                    continue;
                }

                Vector3 localCenter = rack.transform.InverseTransformPoint((g.min + g.max) * 0.5f);
                float localWidth = g.max.z - g.min.z;
                if (Mathf.Abs(localCenter.x - SwordRackStation.WallSlotX(i)) > 0.01f ||
                    Mathf.Abs(localCenter.x) + localWidth * 0.5f > SwordRackStation.WallTotalWidth * 0.5f ||
                    Mathf.Abs(g.min.y - SwordRackStation.WallSwordBottom) > 0.015f ||
                    (g.max.y - g.min.y) < (g.max.x - g.min.x) || (g.max.y - g.min.y) < localWidth)
                {
                    total.bad++;
                    info(tag + $" slot {i} unexpected vertical placement min={g.min:F3} max={g.max:F3}");
                }

                var label = rack.GetValueLabel(i);
                string labelExpected = SwordRackStation.FormatValueLabel(e.State.Swords[i], e);
                if (label == null || !label.gameObject.activeInHierarchy || label.text != labelExpected ||
                    label.font == null || label.font != ForgeFontProvider.GetFont() ||
                    Mathf.Abs(rack.transform.InverseTransformPoint(label.transform.parent.position).x - SwordRackStation.WallSlotX(i)) > 0.001f ||
                    label.transform.parent.position.y >= g.min.y)
                {
                    total.bad++;
                    info(tag + " slot " + i + " invalid value label");
                }

                foreach (Geometry ob in env)
                {
                    if (!Overlap(g.min, g.max, ob.min, ob.max)) continue;
                    int n = CountIntersections(g, ob);
                    total.environment += n;
                    int contained = 0;
                    if (n == 0)
                    {
                        // Sample vertices throughout the sword and the obstacle.
                        int step = Mathf.Max(1, g.tris.Length / 24);
                        for (int k = 0; k < g.tris.Length; k += step)
                            if (Inside(g.tris[k].a, ob)) { contained++; break; }
                        int step2 = Mathf.Max(1, ob.tris.Length / 24);
                        for (int k = 0; k < ob.tris.Length && contained == 0; k += step2)
                            if (Inside(ob.tris[k].a, g)) { contained++; break; }
                    }
                    total.containment += contained;
                    if (n > 0 || contained > 0)
                        info(tag + $" slot{i} x {ob.name}: triangle intersections={n}, containment={contained}");
                }
            }
            for (int i = 0; i < swords.Length; i++)
                for (int j = i + 1; j < swords.Length; j++)
                {
                    int n = CountIntersections(swords[i], swords[j]);
                    total.swordPairs += n;
                    if (n > 0) info(tag + $" slot{i} x slot{j}: triangle intersections={n}");
                    if (n == 0 && swords[i].tris.Length > 0 && swords[j].tris.Length > 0 &&
                        Overlap(swords[i].min, swords[i].max, swords[j].min, swords[j].max) &&
                        (Inside(swords[i].tris[0].a, swords[j]) || Inside(swords[j].tris[0].a, swords[i])))
                    {
                        total.containment++;
                        info(tag + $" slot{i} x slot{j}: containment");
                    }
                }
            int delta = total.swordPairs + total.environment + total.containment - before;
            total.configurations++;
            info(tag + $": slots={rack.VisibleSwordCount}, intersections+containment={delta}");
        }


        public static void RunChecks(ForgeGameController ctrl, Action<bool, string> check, Action<string> info)
        {
            var rack = ctrl != null ? ctrl.swordRackStation : UnityEngine.Object.FindObjectOfType<SwordRackStation>(true);
            if (rack == null)
            {
                check(false, "P1 rack: SwordRackStation present");
                return;
            }
            rack.EnsureWallLayout();
            rack.FinishDeliveryImmediate();
            var dressing = UnityEngine.Object.FindObjectOfType<WorkshopSceneDressing>(true);
            if (dressing != null) dressing.BuildDressingIfNeeded();

            MeshCache.Clear();
            try
            {
                _unreadable.Clear();
                Tri t1 = new Tri(new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0));
                Tri t2 = new Tri(new Vector3(0, .2f, -1), new Vector3(0, .2f, 1), new Vector3(0, .8f, 0));
                Tri t3 = new Tri(new Vector3(-1, 0, 2), new Vector3(1, 0, 2), new Vector3(0, 1, 2));
                Tri t4 = new Tri(new Vector3(-.1f, .1f, 0), new Vector3(.1f, .1f, 0), new Vector3(0, .3f, 0));
                check(TriTri(t1, t2) && TriTri(t1, t4) && !TriTri(t1, t3),
                    "P1 rack: triangle detector self-test (crossing, coplanar, separated)");

                SwordFormDef[] forms = SwordForms.All;
                string[] assets = Directory.GetFiles("Assets/_Project/Resources/Models/Swords", "*.obj")
                    .Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToArray();
                string[] ids = forms.Select(f => f.Id).OrderBy(x => x).ToArray();
                int finalForms = forms.Count(f => f.GradeMin >= 30);
                check(forms.Length == 78 && assets.SequenceEqual(ids) && finalForms > 0,
                    $"P1 rack: all sword forms covered ({forms.Length} forms, {assets.Length} assets, {finalForms} final +30 forms)");

                bool fills = true;
                for (int n = 0; n <= 8; n++)
                {
                    Fill(rack, new[] { forms[0] }, n);
                    int expected = Mathf.Min(n, SwordRackStation.MaxRackSlots);
                    if (rack.VisibleSwordCount != expected) fills = false;
                    for (int i = 0; i < rack.slotRoots.Length; i++)
                    {
                        var label = rack.GetValueLabel(i);
                        bool visible = label != null && label.gameObject.activeInHierarchy;
                        if (visible != (i < expected)) fills = false;
                    }
                }
                check(fills, "P1 rack: fill 0..8 preserves capacity of 6 and matching value labels");

                bool layout = rack.slotRoots.Length == SwordRackStation.MaxRackSlots;
                float back = float.MinValue;
                foreach (string n in new[] { "Rack_Base", "Rack_PostL", "Rack_PostR", "Rack_BarTop", "Rack_BarMid" })
                {
                    Transform p = rack.transform.Find(n);
                    if (p == null) { layout = false; continue; }
                    Bounds b = p.GetComponent<Renderer>().bounds;
                    info($"P1 rack {n}: min={b.min:F3} max={b.max:F3}");
                    if (b.min.y <= 0.05f) layout = false;
                }
                Transform backing = rack.transform.Find("Rack_Base");
                if (backing != null) back = backing.GetComponent<Renderer>().bounds.min.x - SwordRackStation.WestWallX;
                for (int i = 0; i < rack.slotRoots.Length; i++)
                {
                    Vector3 l = rack.transform.InverseTransformPoint(rack.slotRoots[i].position);
                    if (Mathf.Abs(l.x - SwordRackStation.WallSlotX(i)) > .001f) layout = false;
                    if (Quaternion.Angle(rack.slotRoots[i].localRotation, Quaternion.identity) > .01f) layout = false;
                    if (i > 0)
                    {
                        float pitch = rack.transform.InverseTransformPoint(rack.slotRoots[i].position).x -
                                      rack.transform.InverseTransformPoint(rack.slotRoots[i - 1].position).x;
                        if (Mathf.Abs(pitch - SwordRackStation.WallSlotPitch) > .001f) layout = false;
                    }
                }
                check(layout && back >= -.002f && back <= .01f,
                    $"P1 rack: single wall-mounted row, {rack.slotRoots.Length} slots, pitch={SwordRackStation.WallSlotPitch:F3}m, backing-to-wall gap={back:F3}m");

                var watch = Stopwatch.StartNew();
                List<Geometry> env = EnvironmentGeometry(rack);
                info($"P1 rack environment: {env.Count} meshes, {env.Sum(g => g.tris.Length)} triangles");
                check(env.Any(g => g.name.EndsWith("Wall_West_RelicShelf")) &&
                      env.Any(g => g.name.Contains("Station_SwordChute")) &&
                      env.Any(g => g.name.EndsWith("Station_SwordRack/Rack_Base")),
                    "P1 rack: environment includes wall, chute and rack meshes");

                var total = new Totals();
                float widest = 0f;
                string widestId = "";
                int clean = 0;
                foreach (SwordFormDef form in forms)
                {
                    int before = total.swordPairs + total.environment + total.containment + total.bad;
                    CheckConfiguration(rack, env, Enumerable.Repeat(form, SwordRackStation.MaxRackSlots).ToArray(),
                        total, info, $"P1 rack form {form.Id} (+{form.GradeMin})");
                    Geometry g = SlotGeometry(rack, 0);
                    float width = g.max.z - g.min.z;
                    if (width > widest) { widest = width; widestId = form.Id; }

                    // Additional mixed racks: each form occupies every slot position across these rotations.
                    int index = Array.IndexOf(forms, form);
                    if (index % 6 == 0)
                    {
                        var mixed = new SwordFormDef[SwordRackStation.MaxRackSlots];
                        for (int i = 0; i < mixed.Length; i++)
                            mixed[i] = forms[(index + i) % forms.Length];
                        // Rotate placement so mixed forms are tested in different slots.
                        mixed = mixed.Select((f, i) => mixed[(i + index / 6) % mixed.Length]).ToArray();
                        CheckConfiguration(rack, env, mixed, total, info, $"P1 rack mixed {form.Id}");
                    }
                    if (total.swordPairs + total.environment + total.containment + total.bad == before) clean++;
                }

                var ordered = forms.OrderByDescending(f => {
                    Fill(rack, new[] { f });
                    Geometry g = SlotGeometry(rack, 0);
                    return g.max.z - g.min.z;
                }).Take(6).ToArray();
                CheckConfiguration(rack, env, ordered, total, info, "P1 rack mixed widest");
                CheckConfiguration(rack, env, ordered.Reverse().ToArray(), total, info, "P1 rack mixed widest reversed");

                check(widest < SwordRackStation.WallSlotPitch,
                    $"P1 rack: slot width {SwordRackStation.WallSlotPitch:F3}m exceeds widest sword {widestId} ({widest:F3}m)");
                check(_unreadable.Count == 0,
                    "P1 rack: all tested meshes readable" + (_unreadable.Count > 0 ? " missing=" + string.Join(",", _unreadable.ToArray()) : ""));
                check(total.swordPairs == 0, $"P1 rack: sword-to-sword triangle intersections={total.swordPairs}");
                check(total.environment == 0, $"P1 rack: sword-to-environment triangle intersections={total.environment}");
                check(total.containment == 0, $"P1 rack: contained geometry={total.containment}");
                check(total.bad == 0 && clean == forms.Length,
                    $"P1 rack: clean forms={clean}/{forms.Length}, full-rack configurations={total.configurations}, sword triangles examined={total.triangles}, placement/label errors={total.bad}, elapsed={watch.Elapsed.TotalSeconds:F1}s");

                CheckDelivery(rack, check, info);
            }
            finally
            {
                MeshCache.Clear();
                rack.FinishDeliveryImmediate();
                if (ctrl != null && ctrl.Engine != null)
                {
                    if (ctrl.FloorSwords != null)
                        rack.RefreshRackSwords(ctrl.Engine, ctrl.SwordLocation, ctrl.FloorSwords.FloorSwordIds);
                    else
                        rack.RefreshRackSwords(ctrl.Engine, ctrl.SwordLocation);
                }
                Physics.SyncTransforms();
            }
            try
            {
                var rigF = UnityEngine.Object.FindObjectOfType<WorkshopCameraRig>(true);
                var camF = rigF != null ? rigF.GetComponentInChildren<Camera>(true) : Camera.main;
                if (ctrl != null && camF != null)
                    SwordRackFollowupProbe.Run(ctrl, camF, ResolveOutDir(), "runprobe", check, info);
            }
            catch (Exception ex)
            {
                check(false, "P1 rack follow-up probe exception: " + ex);
            }
        }


        private static void CheckDelivery(SwordRackStation rack, Action<bool, string> check, Action<string> info)
        {
            string[] names = { "excalibur", "yggdrasil", "pufferfish_mace", "continent_cleaving_citadel", "gravekeepers_scythe", "worn_sword" };
            SwordFormDef[] forms = names.Select(n => SwordForms.Get(n)).ToArray();
            foreach (int n in new[] { 3, 6 })
            foreach (bool angry in new[] { false, true })
            {
                Fill(rack, forms, n);
                var rest = rack.slotRoots.Select(s => s.localPosition).ToArray();
                int animatedCount = 0;
                rack.PlayMorningDelivery(angry, null, null);
                bool moving = rack.IsDeliveryPlaying;
                foreach (float t in new[] { 0f, .2f, .4f, .6f, .9f, 1.2f, 1.4f, 2.0f })
                    rack.StepDeliveryForTest(t, angry, null);
                bool landed = rack.VisibleSwordCount == n;
                for (int i = 0; i < n; i++)
                {
                    Transform s = rack.slotRoots[i];
                    var label = rack.GetValueLabel(i);
                    if (Vector3.Distance(s.localPosition, rest[i]) > .0001f ||
                        Quaternion.Angle(s.localRotation, Quaternion.identity) > .01f ||
                        label == null || !label.gameObject.activeInHierarchy)
                        landed = false;
                    Geometry g = SlotGeometry(rack, i);
                    if (g.tris.Length == 0 || g.min.x <= SwordRackStation.WestWallX ||
                        Mathf.Abs(g.min.y - SwordRackStation.WallSwordBottom) > .015f) landed = false;
                }
                animatedCount = rack.DeliveryAnimatedSlots.Length;
                rack.FinishDeliveryImmediate();
                for (int i = 0; i < n; i++)
                    if (Vector3.Distance(rack.slotRoots[i].localPosition, rest[i]) > .0001f) landed = false;
                check(moving && landed && animatedCount == n,
                    $"P1 rack: {(angry ? "angry" : "normal")} delivery of {n} swords lands in wall slots (animated={animatedCount})");
            }

            Fill(rack, forms, 6);
            Vector3[] before = rack.slotRoots.Select(s => s.localPosition).ToArray();
            var newIds = new HashSet<int> { 1003, 1004, 1005 };
            rack.PlayMorningDelivery(false, null, newIds);
            rack.StepDeliveryForTest(.3f, false, newIds);
            bool carry = rack.DeliveryAnimatedSlots.SequenceEqual(new[] { 3, 4, 5 });
            for (int i = 0; i < 3; i++)
                if (Vector3.Distance(before[i], rack.slotRoots[i].localPosition) > .0001f) carry = false;
            rack.FinishDeliveryImmediate();
            check(carry, "P1 rack: delivery animates only newly delivered swords; carryover swords remain on wall");
        }

        private static void SelectRelic(ForgeGameController ctrl)
        {
            if (ctrl.Engine != null && ctrl.Engine.State.StarterRelicChoices != null && ctrl.Engine.State.StarterRelicChoices.Count > 0)
                ctrl.OnSelectStarterRelic(ctrl.Engine.State.StarterRelicChoices[0]);
        }

        private static WorkshopInteractable AimAt(ForgeGameController ctrl, Camera cam, Vector3 eye, Vector3 target)
        {
            var rig = ctrl.cameraRig;
            rig.transform.position = eye;
            rig.LookAtWorldPointImmediate(target);
            Vector3 delta = target - cam.transform.position;
            cam.transform.rotation = Quaternion.LookRotation(delta, Vector3.up);
            Physics.SyncTransforms();
            var m = typeof(ForgeGameController).GetMethod("RaycastCenterAim", BindingFlags.Instance | BindingFlags.NonPublic);
            return (WorkshopInteractable)m.Invoke(ctrl, null);
        }

        private static ForgeEngine SetupController(ForgeGameController ctrl, SwordFormDef[] forms, int n)
        {
            var e = new ForgeEngine();
            e.State.Swords.Clear();
            for (int i = 0; i < n; i++) e.State.Swords.Add(MakeSword(forms[i % forms.Length], 3000 + i));
            e.State.SelectedSwordId = e.State.Swords[0].Id;
            ctrl.InitializeForProbe(e);
            SelectRelic(ctrl);
            ctrl.swordRackStation.FinishDeliveryImmediate();
            ctrl.RefreshAll();
            Physics.SyncTransforms();
            return e;
        }

        private static Vector3 ReachableEye(Vector3 target, float x)
        {
            return new Vector3(x, 1.66f, Mathf.Clamp(target.z, -2.40f, 1.85f));
        }

        private static void CheckInteraction(ForgeGameController ctrl, Camera cam, Action<bool, string> check, Action<string> info)
        {
            var rack = ctrl.swordRackStation;
            Quaternion camLocal = cam.transform.localRotation;
            try
            {
                int aimCases = 0, aimFailed = 0;
                foreach (SwordFormDef form in SwordForms.All)
                {
                    Fill(rack, new[] { form });
                    Physics.SyncTransforms();
                    for (int i = 0; i < SwordRackStation.MaxRackSlots; i++)
                    {
                        BoxCollider col = rack.slotRoots[i].GetComponent<BoxCollider>();
                        Vector3[] targets =
                        {
                            col.bounds.center,
                            rack.GetValueLabel(i).transform.parent.position
                        };
                        foreach (Vector3 target in targets)
                        foreach (float x in new[] { -2.40f, -1.20f })
                        {
                            WorkshopInteractable wi = AimAt(ctrl, cam, ReachableEye(target, x), target);
                            aimCases++;
                            Ray ray = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0));
                            bool direct = Physics.Raycast(ray, out RaycastHit hit, 5.5f) && hit.collider == col;
                            if (!direct || wi == null || wi.kind != InteractableKind.SwordRack || wi.slotIndex != i)
                            {
                                aimFailed++;
                                if (aimFailed <= 40)
                                    info($"P1 rack aim failure form={form.Id} slot={i} target={target:F3} x={x:F2} direct={(hit.collider != null ? hit.collider.name : "none")} result={(wi != null ? wi.name : "none")}");
                            }
                        }
                    }
                }
                check(aimFailed == 0, $"P1 rack: crosshair and nearest direct ray hit every slot for all 78 forms ({aimCases - aimFailed}/{aimCases})");

                SwordFormDef[] mix = new[] { "excalibur", "worn_sword", "yggdrasil", "pufferfish_mace", "gravekeepers_scythe", "unstoppable_gears_of_ruin" }
                    .Select(n => SwordForms.Get(n)).ToArray();
                for (int i = 0; i < SwordRackStation.MaxRackSlots; i++)
                {
                    ForgeEngine e = SetupController(ctrl, mix, 6);
                    BoxCollider col = rack.slotRoots[i].GetComponent<BoxCollider>();
                    Vector3 target = col.bounds.center;
                    WorkshopInteractable wi = AimAt(ctrl, cam, ReachableEye(target, -2.0f), target);
                    int expected = e.State.Swords[i].Id;
                    int before = rack.VisibleSwordCount;
                    if (wi != null && wi.kind == InteractableKind.SwordRack)
                        ctrl.OnPickUpSwordFromRack(wi.slotIndex);
                    bool picked = wi != null && wi.slotIndex == i &&
                                  ctrl.SwordLocation == SwordCarryLocation.InPlayerHand &&
                                  e.State.SelectedSwordId == expected &&
                                  rack.VisibleSwordCount == before - 1;
                    bool remaining = true;
                    for (int j = 0; j < rack.slotRoots.Length; j++)
                        if (rack.slotRoots[j].gameObject.activeSelf && rack.GetSwordIdAtSlot(j) == expected) remaining = false;

                    // Return the held sword by aiming at the wooden wall panel between two slots.
                    Vector3 panel = rack.transform.TransformPoint(new Vector3(
                        SwordRackStation.WallSlotX(0) + SwordRackStation.WallSlotPitch * .5f, 2.30f, -.09f));
                    WorkshopInteractable back = AimAt(ctrl, cam, ReachableEye(panel, -2.0f), panel);
                    bool returned = false;
                    if (back != null && back.kind == InteractableKind.SwordRack)
                    {
                        ctrl.OnPickUpSwordFromRack(back.slotIndex);
                        returned = ctrl.SwordLocation == SwordCarryLocation.OnSwordRack &&
                                   rack.VisibleSwordCount == before &&
                                   rack.GetSwordIdAtSlot(i) == expected;
                    }
                    check(picked && remaining && returned,
                        $"P1 rack: slot {i} aim -> pickup exact sword {expected} -> return to wall (picked={picked}, returned={returned})");
                }

            }
            finally
            {
                cam.transform.localRotation = camLocal;
            }
        }


        private static void CheckActualMorning(ForgeGameController ctrl, Action<bool, string> check, Action<string> info)
        {
            var rack = ctrl.swordRackStation;
            ForgeEngine day = SetupController(ctrl, new[] { SwordForms.Get("excalibur") }, 3);
            ctrl.OnPickUpSwordFromRack(0);
            ctrl.OnPlaceSwordOnAltar();
            ctrl.OnRingBellClicked();
            var newIds = ctrl.LastMorningDeliveryNewSwordIds;
            int animated = rack.DeliveryAnimatedSlots.Length;
            rack.FinishDeliveryImmediate();
            ctrl.RefreshAll();

            bool ok = day.State.Day == 2 && newIds != null && newIds.Count >= 3 && animated >= 3;
            int found = 0;
            for (int i = 0; i < rack.slotRoots.Length; i++)
            {
                Transform s = rack.slotRoots[i];
                if (!s.gameObject.activeSelf) continue;
                int id = rack.GetSwordIdAtSlot(i);
                Sword sw = day.State.Swords.Find(x => x.Id == id);
                if (sw == null) { ok = false; continue; }
                if (newIds != null && newIds.Contains(id)) found++;
                Geometry g = SlotGeometry(rack, i);
                Vector3 local = rack.transform.InverseTransformPoint(s.position);
                var label = rack.GetValueLabel(i);
                bool slotOk = g.tris.Length > 0 &&
                    Mathf.Abs(local.x - SwordRackStation.WallSlotX(i)) < .001f &&
                    Mathf.Abs(g.min.y - SwordRackStation.WallSwordBottom) < .015f &&
                    g.min.x > SwordRackStation.WestWallX &&
                    Quaternion.Angle(s.localRotation, Quaternion.identity) < .01f &&
                    label != null && label.gameObject.activeInHierarchy &&
                    label.text == SwordRackStation.FormatValueLabel(sw, day);
                if (!slotOk) ok = false;
                info($"P1 rack actual morning slot={i} sword={id} form={SwordModelLibrary.ResolveFormId(sw)} new={newIds != null && newIds.Contains(id)} local={local:F3} label={(label != null ? label.text : "")} ok={slotOk}");
            }
            if (newIds == null || found != newIds.Count) ok = false;
            check(ok, $"P1 rack: actual next-morning delivery places new swords in wall slots (day={day.State.Day}, new={(newIds != null ? newIds.Count : -1)}, found={found})");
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

            try
            {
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

                var liftMethod = typeof(WorkshopSceneDressing).GetMethod("ApplyRuntimeLightingLift",
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (liftMethod != null) liftMethod.Invoke(null, null);

                var rack = ctrl.swordRackStation;
                rack.EnsureWallLayout();

                // Re-run controller caching to ensure it preserves the wall-rack colliders.
                var cache = typeof(ForgeGameController).GetMethod("CacheSceneTargets", BindingFlags.Instance | BindingFlags.NonPublic);
                BoxCollider rackCol = rack.GetComponent<BoxCollider>();
                Vector3 centerBefore = rackCol.center, sizeBefore = rackCol.size;
                var slotSizes = rack.slotRoots.Select(s => s.GetComponent<BoxCollider>().size).ToArray();
                cache.Invoke(ctrl, null);
                bool preserved = rackCol.center == centerBefore && rackCol.size == sizeBefore;
                for (int i = 0; i < rack.slotRoots.Length; i++)
                    if (rack.slotRoots[i].GetComponent<BoxCollider>().size != slotSizes[i]) preserved = false;
                Check(preserved, $"P1 rack: controller runtime caching preserves wall colliders (center={rackCol.center:F3}, size={rackCol.size:F3})");

                if (!string.Equals(GetArg("-skipGeometry", "false"), "true", StringComparison.OrdinalIgnoreCase))
                    RunChecks(ctrl, Check, Info);

                CheckInteraction(ctrl, cam, Check, Info);
                CheckActualMorning(ctrl, Check, Info);

                string[] shotForms = { "yggdrasil", "excalibur", "unstoppable_gears_of_ruin", "gravekeepers_scythe", "continent_cleaving_citadel", "pufferfish_mace" };
                SwordFormDef[] forms = shotForms.Select(n => SwordForms.Get(n)).ToArray();
                SetupController(ctrl, forms, 6);
                hud.Bind(ctrl);

                var origMode = hudCanvas.renderMode;
                var origCam = hudCanvas.worldCamera;
                var origPlane = hudCanvas.planeDistance;
                try
                {
                    void Capture(string fileName, int w, int h, Vector3 pos, Vector3 look)
                    {
                        camRig.transform.position = pos;
                        camRig.LookAtWorldPointImmediate(look);
                        cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
                        Physics.SyncTransforms();

                        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                        rt.antiAliasing = 4;
                        cam.targetTexture = rt;
                        cam.aspect = (float)w / h;
                        hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                        hudCanvas.worldCamera = cam;
                        hudCanvas.planeDistance = .5f;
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
                        Info("screenshot " + fileName);
                    }

                    float cz = SwordRackStation.WallCenterZ;
                    Vector3 front = new Vector3(-.70f, 1.75f, cz);
                    Vector3 lookAt = new Vector3(-4.08f, 1.75f, cz);
                    Capture($"{prefix}_rack_6swords_front_20x9_1600x720.png", 1600, 720, front, lookAt);
                    Capture($"{prefix}_rack_6swords_front_19p5x9_1560x720.png", 1560, 720, front, lookAt);
                    Capture($"{prefix}_rack_6swords_angle_20x9_1600x720.png", 1600, 720,
                        new Vector3(-1.0f, 1.85f, .65f), new Vector3(-4.08f, 1.65f, cz));

                    rack.PlayMorningDelivery(false, camRig, new HashSet<int> { 3003, 3004, 3005 });
                    rack.StepDeliveryForTest(.50f, false, new HashSet<int> { 3003, 3004, 3005 });
                    Capture($"{prefix}_delivery_mid_20x9_1600x720.png", 1600, 720, front, lookAt);
                    rack.FinishDeliveryImmediate();
                    Capture($"{prefix}_delivery_after_20x9_1600x720.png", 1600, 720, front, lookAt);

                    SetupController(ctrl, new[] { SwordForms.Get("excalibur") }, 6);
                    hud.Bind(ctrl);
                    Capture($"{prefix}_rack_6_excalibur_20x9_1600x720.png", 1600, 720, front, lookAt);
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
            }
            catch (Exception ex)
            {
                Check(false, "P1 rack probe exception: " + ex);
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
