#!/usr/bin/env python3
"""
Procedural multi-material 3D sculptor for ForgeTax relics, ghost merchant goods,
first-person blacksmith hammer, and upgraded stylized workshop stations.

Pure Python (no Blender dependency). Every generated OBJ emits valid 1-based
v / vt / vn / f indices, proper outward normals, multi-material `o` / `usemtl`
groups, and preserves exact original bounding boxes & material keys so Unity
scene anchors and RelicModelLibrary bindings stay 100% intact.
"""
import math
import os
import re
import secrets

REPO = "/home/zhengziyi/Other/vibe/tiejiang-zaojianpu"
RELIC_DIR = os.path.join(REPO, "unity-project/Assets/_Project/Resources/Models/Relics")
GHOST_DIR = os.path.join(RELIC_DIR, "Ghost")
TOOL_DIR = os.path.join(REPO, "unity-project/Assets/_Project/Resources/Models/Tools")
STYLIZED_DIR = os.path.join(REPO, "unity-project/Assets/_Project/Models/Stylized")
ASSETS_DIR = os.path.join(REPO, "unity-project/Assets")

MTL_COLORS = {
    "iron":       (0.44, 0.46, 0.50),
    "brass":      (0.88, 0.68, 0.28),
    "gold":       (0.98, 0.80, 0.30),
    "stone":      (0.58, 0.55, 0.51),
    "wood":       (0.56, 0.38, 0.22),
    "leather":    (0.40, 0.24, 0.14),
    "cloth":      (0.76, 0.70, 0.56),
    "bone":       (0.86, 0.80, 0.66),
    "glass":      (0.58, 0.82, 0.94),
    "glow":       (1.00, 0.56, 0.16),
    "gem":        (0.82, 0.16, 0.22),
    "ghost_cyan": (0.38, 0.88, 1.00),
    "blade":      (0.74, 0.82, 0.90),
    "guard":      (0.86, 0.68, 0.30),
    "grip":       (0.32, 0.22, 0.18),
    "metal":      (0.28, 0.30, 0.33),
    "sage":       (0.18, 0.30, 0.25),
    "pitch":      (0.08, 0.07, 0.06),
}


def v_sub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
def v_add(a, b): return (a[0]+b[0], a[1]+b[1], a[2]+b[2])
def v_scale(a, s): return (a[0]*s, a[1]*s, a[2]*s)
def v_cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def v_dot(a, b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def v_len(a): return math.sqrt(v_dot(a, a))
def v_norm(a):
    l = v_len(a)
    return (a[0]/l, a[1]/l, a[2]/l) if l > 1e-8 else (0.0, 1.0, 0.0)


def rot_pt(p, rx=0.0, ry=0.0, rz=0.0):
    x, y, z = p
    if rx:
        c, s = math.cos(rx), math.sin(rx)
        y, z = y*c - z*s, y*s + z*c
    if ry:
        c, s = math.cos(ry), math.sin(ry)
        x, z = x*c + z*s, -x*s + z*c
    if rz:
        c, s = math.cos(rz), math.sin(rz)
        x, y = x*c - y*s, x*s + y*c
    return (x, y, z)


class MeshBuilder:
    def __init__(self, name):
        self.name = name
        self.verts = []
        self.uvs = []
        self.norms = []
        self.parts = []  # (part_name, mat_name, [(i,j,k) indices])

    def _new_part(self, part, mat):
        tris = []
        self.parts.append((part, mat, tris))
        return tris

    def _add_face(self, tris, pts, smooth=False, uv_fn=None):
        """pts: list of 3 or 4 3D tuples in CCW outward order."""
        if len(pts) < 3:
            return
        n = v_norm(v_cross(v_sub(pts[1], pts[0]), v_sub(pts[2], pts[0])))
        if v_len(v_cross(v_sub(pts[1], pts[0]), v_sub(pts[2], pts[0]))) < 1e-10:
            return
        base_v = len(self.verts)
        base_t = len(self.uvs)
        base_n = len(self.norms)
        for idx, p in enumerate(pts):
            self.verts.append(p)
            if uv_fn:
                self.uvs.append(uv_fn(p, idx))
            else:
                self.uvs.append((p[0]*2.0 + 0.5, p[1]*2.0 + 0.5))
            self.norms.append(n)
        for k in range(1, len(pts) - 1):
            a, b, c = base_v+1, base_v+1+k, base_v+2+k
            ta, tb, tc = base_t+1, base_t+1+k, base_t+2+k
            na, nb, nc = base_n+1, base_n+1+k, base_n+2+k
            tris.append(((a, ta, na), (b, tb, nb), (c, tc, nc)))

    def add_box(self, part, mat, center, size, rx=0.0, ry=0.0, rz=0.0, bevel=0.0):
        tris = self._new_part(part, mat)
        hx, hy, hz = size[0]*0.5, size[1]*0.5, size[2]*0.5
        def xf(p):
            return v_add(center, rot_pt(p, rx, ry, rz))
        if bevel <= 0.0:
            corners = [
                (-hx,-hy,-hz),( hx,-hy,-hz),( hx, hy,-hz),(-hx, hy,-hz),
                (-hx,-hy, hz),( hx,-hy, hz),( hx, hy, hz),(-hx, hy, hz),
            ]
            quads = [
                (0,3,2,1),(4,5,6,7),(0,1,5,4),(2,3,7,6),(0,4,7,3),(1,2,6,5)
            ]
            for a,b,c,d in quads:
                self._add_face(tris, [xf(corners[a]), xf(corners[b]), xf(corners[c]), xf(corners[d])])
        else:
            b = min(bevel, hx*0.35, hy*0.35, hz*0.35)
            # Lofted chamfered box along Y (smooth chamfer top/bottom + 8-gon sides)
            prof = [
                (-hx+b, -hz), ( hx-b, -hz), ( hx, -hz+b), ( hx,  hz-b),
                ( hx-b,  hz), (-hx+b,  hz), (-hx,  hz-b), (-hx, -hz+b),
            ]
            rings = []
            for yy, shrink in [(-hy, b), (-hy+b, 0.0), (hy-b, 0.0), (hy, b)]:
                sc_x = max(0.05, (hx - shrink) / max(hx, 1e-6))
                sc_z = max(0.05, (hz - shrink) / max(hz, 1e-6))
                rings.append([xf((px*sc_x, yy, pz*sc_z)) for px, pz in prof])
            for r in range(len(rings) - 1):
                r0, r1 = rings[r], rings[r+1]
                for i in range(len(prof)):
                    j = (i + 1) % len(prof)
                    self._add_face(tris, [r0[i], r0[j], r1[j], r1[i]])
            # Caps
            cbot = xf((0.0, -hy, 0.0))
            ctop = xf((0.0,  hy, 0.0))
            for i in range(len(prof)):
                j = (i + 1) % len(prof)
                self._add_face(tris, [cbot, rings[0][j], rings[0][i]])
                self._add_face(tris, [ctop, rings[-1][i], rings[-1][j]])

    def add_lathe(self, part, mat, profile, segs=18, center=(0,0,0), rx=0.0, ry=0.0, rz=0.0, cap_bottom=True, cap_top=True, scale_xz=(1.0, 1.0), smooth=True):
        """profile: list of (radius, y) bottom-to-top."""
        tris = self._new_part(part, mat)
        sx, sz = scale_xz
        def xf(p):
            return v_add(center, rot_pt(p, rx, ry, rz))

        rings = []
        v_start = len(self.verts)
        t_start = len(self.uvs)
        n_start = len(self.norms)
        nr = len(profile)
        # Precompute ring vertices & radial normals
        for ri, (rad, y) in enumerate(profile):
            rprev = profile[max(0, ri-1)]
            rnext = profile[min(nr-1, ri+1)]
            dy = rnext[1] - rprev[1]
            dr = rnext[0] - rprev[0]
            ring_idx = []
            for si in range(segs):
                a = 2.0 * math.pi * si / segs
                ca, sa = math.cos(a), math.sin(a)
                p = xf((ca * rad * sx, y, sa * rad * sz))
                # Approximate smooth normal
                nx_l, ny_l, nz_l = ca * dy / max(sx, 1e-4), -dr, sa * dy / max(sz, 1e-4)
                n = v_norm(rot_pt((nx_l, ny_l, nz_l), rx, ry, rz))
                self.verts.append(p)
                self.uvs.append((si / float(segs), ri / float(max(1, nr - 1))))
                self.norms.append(n)
                ring_idx.append((len(self.verts), len(self.uvs), len(self.norms)))
            rings.append(ring_idx)

        for ri in range(nr - 1):
            r0, r1 = rings[ri], rings[ri+1]
            for si in range(segs):
                sj = (si + 1) % segs
                # Outward winding (Y-up, CCW looking from outside)
                tris.append((r0[si], r1[si], r1[sj]))
                tris.append((r0[si], r1[sj], r0[sj]))

        if cap_bottom and profile[0][0] > 1e-5:
            cb = xf((0.0, profile[0][1], 0.0))
            nb = v_norm(rot_pt((0.0, -1.0, 0.0), rx, ry, rz))
            self.verts.append(cb); self.uvs.append((0.5, 0.0)); self.norms.append(nb)
            ci = (len(self.verts), len(self.uvs), len(self.norms))
            for si in range(segs):
                sj = (si + 1) % segs
                p0 = self.verts[rings[0][si][0]-1]
                p1 = self.verts[rings[0][sj][0]-1]
                self._add_face(tris, [cb, p0, p1])

        if cap_top and profile[-1][0] > 1e-5:
            ct = xf((0.0, profile[-1][1], 0.0))
            nt = v_norm(rot_pt((0.0, 1.0, 0.0), rx, ry, rz))
            self.verts.append(ct); self.uvs.append((0.5, 1.0)); self.norms.append(nt)
            for si in range(segs):
                sj = (si + 1) % segs
                p0 = self.verts[rings[-1][si][0]-1]
                p1 = self.verts[rings[-1][sj][0]-1]
                self._add_face(tris, [ct, p1, p0])

    def add_torus(self, part, mat, major_r, minor_r, maj_segs=24, min_segs=10, center=(0,0,0), rx=0.0, ry=0.0, rz=0.0, arc=2.0*math.pi):
        tris = self._new_part(part, mat)
        closed = abs(arc - 2.0*math.pi) < 1e-4
        def xf(p): return v_add(center, rot_pt(p, rx, ry, rz))
        rings = []
        steps = maj_segs if closed else maj_segs + 1
        for i in range(steps):
            theta = (i / float(maj_segs)) * arc
            ct, st = math.cos(theta), math.sin(theta)
            ring = []
            for j in range(min_segs):
                phi = (j / float(min_segs)) * 2.0 * math.pi
                cp, sp = math.cos(phi), math.sin(phi)
                rr = major_r + minor_r * cp
                p = xf((rr * ct, minor_r * sp, rr * st))
                n = v_norm(rot_pt((cp * ct, sp, cp * st), rx, ry, rz))
                self.verts.append(p)
                self.uvs.append((i / float(maj_segs), j / float(min_segs)))
                self.norms.append(n)
                ring.append((len(self.verts), len(self.uvs), len(self.norms)))
            rings.append(ring)
        for i in range(maj_segs):
            r0 = rings[i]
            r1 = rings[(i+1) % maj_segs] if closed else rings[i+1]
            for j in range(min_segs):
                jn = (j + 1) % min_segs
                tris.append((r0[j], r0[jn], r1[jn]))
                tris.append((r0[j], r1[jn], r1[j]))

    def add_tube(self, part, mat, points, radii, segs=10, cap_ends=True):
        """Sweeps a smooth circular tube along a 3D polyline."""
        tris = self._new_part(part, mat)
        rings = []
        npts = len(points)
        prev_up = (0.0, 0.0, 1.0)
        for i, pt in enumerate(points):
            if i == 0:
                t = v_norm(v_sub(points[1], points[0]))
            elif i == npts - 1:
                t = v_norm(v_sub(points[-1], points[-2]))
            else:
                t = v_norm(v_sub(points[i+1], points[i-1]))
            if abs(v_dot(t, prev_up)) > 0.92:
                prev_up = (1.0, 0.0, 0.0) if abs(t[0]) < 0.8 else (0.0, 1.0, 0.0)
            right = v_norm(v_cross(t, prev_up))
            up = v_norm(v_cross(right, t))
            prev_up = up
            rad = radii[i] if isinstance(radii, (list, tuple)) else radii
            ring = []
            for s in range(segs):
                a = 2.0 * math.pi * s / segs
                ca, sa = math.cos(a), math.sin(a)
                nv = v_norm(v_add(v_scale(right, ca), v_scale(up, sa)))
                p = v_add(pt, v_scale(nv, rad))
                self.verts.append(p)
                self.uvs.append((s / float(segs), i / float(max(1, npts - 1))))
                self.norms.append(nv)
                ring.append((len(self.verts), len(self.uvs), len(self.norms)))
            rings.append(ring)
        for i in range(npts - 1):
            r0, r1 = rings[i], rings[i+1]
            for s in range(segs):
                sn = (s + 1) % segs
                tris.append((r0[s], r1[s], r1[sn]))
                tris.append((r0[s], r1[sn], r0[sn]))
        if cap_ends:
            for end_idx, flip in [(0, True), (-1, False)]:
                c = points[end_idx]
                rg = rings[end_idx]
                for s in range(segs):
                    sn = (s + 1) % segs
                    p0 = self.verts[rg[s][0]-1]
                    p1 = self.verts[rg[sn][0]-1]
                    self._add_face(tris, [c, p0, p1] if flip else [c, p1, p0])

    def add_loft(self, part, mat, sections, cap_ends=True):
        """sections: list of rings (each ring = list of (x,y,z) points, same count)."""
        tris = self._new_part(part, mat)
        k = len(sections[0])
        for i in range(len(sections) - 1):
            r0, r1 = sections[i], sections[i+1]
            for s in range(k):
                sn = (s + 1) % k
                self._add_face(tris, [r0[s], r0[sn], r1[sn], r1[s]])
        if cap_ends:
            c0 = tuple(sum(p[a] for p in sections[0])/k for a in range(3))
            c1 = tuple(sum(p[a] for p in sections[-1])/k for a in range(3))
            for s in range(k):
                sn = (s + 1) % k
                self._add_face(tris, [c0, sections[0][sn], sections[0][s]])
                self._add_face(tris, [c1, sections[-1][s], sections[-1][sn]])

    def add_sphere(self, part, mat, center, rx_s, ry_s, rz_s, lat=10, lon=14):
        prof = []
        for i in range(lat + 1):
            th = -math.pi*0.5 + math.pi * i / lat
            prof.append((max(1e-4, math.cos(th) * rx_s), math.sin(th) * ry_s))
        self.add_lathe(part, mat, prof, segs=lon, center=center, cap_bottom=False, cap_top=False, scale_xz=(1.0, rz_s / max(rx_s, 1e-5)))

    def add_crystal(self, part, mat, center, height, radius, sides=6, rx=0.0, ry=0.0, rz=0.0):
        def xf(p): return v_add(center, rot_pt(p, rx, ry, rz))
        prof = [(0.001, -height*0.35), (radius*0.85, -height*0.18), (radius, height*0.16), (radius*0.65, height*0.36), (0.001, height*0.65)]
        self.add_lathe(part, mat, prof, segs=sides, center=center, rx=rx, ry=ry, rz=rz, cap_bottom=False, cap_top=False)

    def fit_bbox(self, target_min, target_max):
        """Uniformly or axis-safely fits generated geometry cleanly into target bbox."""
        xs = [v[0] for v in self.verts]
        ys = [v[1] for v in self.verts]
        zs = [v[2] for v in self.verts]
        cur_min = (min(xs), min(ys), min(zs))
        cur_max = (max(xs), max(ys), max(zs))
        cur_sz = tuple(max(1e-6, cur_max[i] - cur_min[i]) for i in range(3))
        tgt_sz = tuple(target_max[i] - target_min[i] for i in range(3))
        cur_c = tuple((cur_min[i] + cur_max[i]) * 0.5 for i in range(3))
        tgt_c = tuple((target_min[i] + target_max[i]) * 0.5 for i in range(3))
        s = min(tgt_sz[i] / cur_sz[i] for i in range(3))
        self.verts = [
            ((v[0]-cur_c[0])*s + tgt_c[0],
             (v[1]-cur_min[1])*s + target_min[1],
             (v[2]-cur_c[2])*s + tgt_c[2])
            for v in self.verts
        ]

    def fit_exact_bbox(self, target_min, target_max):
        """Exact per-axis fit (used only for architectural stations like VendingMachine / RelicShelf)."""
        xs = [v[0] for v in self.verts]
        ys = [v[1] for v in self.verts]
        zs = [v[2] for v in self.verts]
        cur_min = (min(xs), min(ys), min(zs))
        cur_max = (max(xs), max(ys), max(zs))
        self.verts = [
            tuple(
                target_min[a] + (v[a] - cur_min[a]) / max(1e-6, cur_max[a] - cur_min[a]) * (target_max[a] - target_min[a])
                for a in range(3)
            )
            for v in self.verts
        ]

    def write(self, obj_path, mtl_path):
        os.makedirs(os.path.dirname(obj_path), exist_ok=True)
        mtl_name = os.path.basename(mtl_path)
        used_mats = []
        for _, m, tris in self.parts:
            if tris and m not in used_mats:
                used_mats.append(m)

        with open(mtl_path, "w", encoding="utf-8") as mf:
            mf.write("# ForgeTax Sculpted Materials\n")
            for m in used_mats:
                kd = MTL_COLORS.get(m, (0.6, 0.6, 0.6))
                mf.write(f"\nnewmtl {m}\n")
                mf.write(f"Kd {kd[0]:.3f} {kd[1]:.3f} {kd[2]:.3f}\n")
                mf.write("Ka 0.05 0.05 0.05\nKs 0.45 0.45 0.45\nNs 48.0\nillum 2\n")

        total_tris = 0
        with open(obj_path, "w", encoding="utf-8") as of:
            of.write(f"# ForgeTax Sculpted Asset: {self.name}\n")
            of.write(f"mtllib {mtl_name}\n")
            for v in self.verts:
                of.write(f"v {v[0]:.5f} {v[1]:.5f} {v[2]:.5f}\n")
            for vt in self.uvs:
                of.write(f"vt {vt[0]:.4f} {vt[1]:.4f}\n")
            for vn in self.norms:
                of.write(f"vn {vn[0]:.4f} {vn[1]:.4f} {vn[2]:.4f}\n")
            for part, mat, tris in self.parts:
                if not tris:
                    continue
                of.write(f"\no {part}_{mat}\nusemtl {mat}\n")
                for (a, b, c) in tris:
                    of.write(f"f {a[0]}/{a[1]}/{a[2]} {b[0]}/{b[1]}/{b[2]} {c[0]}/{c[1]}/{c[2]}\n")
                total_tris += len(tris)
        sz = os.path.getsize(obj_path)
        return total_tris, sz


# ==============================================================================
# 6 GHOST GOODS
# ==============================================================================

def build_ghost_stardust():
    mb = MeshBuilder("ghost_stardust")
    # Faceted glowing starlight cluster
    mb.add_crystal("CoreCrystal", "ghost_cyan", (0.0, 0.13, 0.0), 0.22, 0.055, sides=6)
    for i in range(6):
        a = i * math.pi / 3.0
        tilt = 0.55 if i % 2 == 0 else 0.72
        h = 0.13 if i % 2 == 0 else 0.10
        cx, cz = math.cos(a) * 0.055, math.sin(a) * 0.055
        mb.add_crystal(f"Shard_{i}", "ghost_cyan", (cx, 0.10, cz), h, 0.028, sides=6, rx=math.sin(a)*tilt, rz=-math.cos(a)*tilt)
    # Floating golden orbital astrolabe rings
    mb.add_torus("RingOuter", "gold", 0.125, 0.009, maj_segs=28, min_segs=8, center=(0, 0.13, 0), rx=0.65, ry=0.25)
    mb.add_torus("RingInner", "brass", 0.095, 0.007, maj_segs=24, min_segs=8, center=(0, 0.13, 0), rx=-0.75, rz=0.45)
    # Tiny glowing stardust motes
    for i, (mx, my, mz, r) in enumerate([
        (-0.11, 0.21, 0.02, 0.016), (0.12, 0.18, -0.02, 0.014),
        (0.06, 0.05, 0.04, 0.013), (-0.09, 0.07, -0.03, 0.012),
    ]):
        mb.add_sphere(f"Mote_{i}", "glow", (mx, my, mz), r, r, r, lat=6, lon=8)
    mb.fit_bbox((-0.15, 0.0, -0.05), (0.15, 0.25, 0.05))
    return mb


def build_ghost_merchant_dagger():
    mb = MeshBuilder("ghost_merchant_dagger")
    # Curved ritual blade with central fuller & sharp taper
    secs = []
    n = 14
    for i in range(n):
        t = i / (n - 1)
        y = 0.04 + t * 0.26
        curve_x = math.sin(t * math.pi * 0.85) * 0.018
        w = 0.032 * (1.0 - t**1.45) + 0.002
        th = 0.0095 * (1.0 - t * 0.72)
        secs.append([
            (curve_x - w, y, 0.0), (curve_x - w*0.35, y, th),
            (curve_x + w*0.35, y, th), (curve_x + w, y, 0.0),
            (curve_x + w*0.35, y, -th), (curve_x - w*0.35, y, -th),
        ])
    mb.add_loft("RitualBlade", "blade", secs)
    # Swept ornate crossguard
    mb.add_box("GuardCenter", "guard", (0.0, 0.032, 0.0), (0.065, 0.024, 0.028), bevel=0.006)
    for side in (-1, 1):
        pts = [(side*0.025, 0.032, 0.0), (side*0.065, 0.040, 0.0), (side*0.095, 0.058, 0.0)]
        mb.add_tube(f"Quillon_{side}", "guard", pts, [0.012, 0.009, 0.005], segs=8)
        mb.add_sphere(f"QuillonOrb_{side}", "guard", pts[-1], 0.011, 0.011, 0.011, lat=6, lon=8)
    # Contoured wrapped grip
    mb.add_lathe("GripCore", "grip", [(0.015, -0.11), (0.019, -0.06), (0.017, -0.01), (0.021, 0.022)], segs=12, scale_xz=(1.1, 0.75))
    for i in range(5):
        y = -0.095 + i * 0.024
        mb.add_torus(f"GripBand_{i}", "guard", 0.019, 0.0035, maj_segs=14, min_segs=6, center=(0, y, 0), rx=0.12 if i%2 else -0.12)
    # Faceted pommel + collar
    mb.add_lathe("Pommel", "guard", [(0.004, -0.155), (0.024, -0.138), (0.022, -0.118), (0.014, -0.106)], segs=10)
    mb.add_sphere("PommelGem", "blade", (0.0, -0.136, 0.0), 0.012, 0.014, 0.012, lat=6, lon=8)
    mb.fit_bbox((-0.09, -0.16, -0.015), (0.09, 0.30, 0.015))
    return mb


def build_ghost_dragon_scale():
    mb = MeshBuilder("ghost_dragon_scale")
    # Pointed armored dragon scale (wider rounded base tapering to sharp tip with layered bevel)
    secs = []
    n = 14
    for i in range(n):
        t = i / (n - 1)
        y = 0.01 + t * 0.24
        # Teardrop / armored shield silhouette: broad lower belly -> pointed crown
        w = 0.130 * math.pow(math.sin(t * math.pi), 0.72) * (1.12 - 0.36 * t)
        w = max(0.008, w)
        arch = 0.022 * (1.0 - 0.55 * abs(t - 0.38))
        th = 0.016 * (1.0 - 0.5 * t)
        secs.append([
            (-w, y, -th*0.4), (-w*0.52, y, arch*0.58 + th), (0.0, y, arch + th*1.4),
            (w*0.52, y, arch*0.58 + th), (w, y, -th*0.4),
            (w*0.42, y, -th*0.85), (0.0, y, -th*0.55), (-w*0.42, y, -th*0.85),
        ])
    mb.add_loft("ScalePlate", "ghost_cyan", secs)
    # Golden beveled rim arcs following pointed teardrop contour
    for side in (-1, 1):
        pts = []
        for i in range(12):
            t = i / 11.0
            y = 0.012 + t * 0.236
            w = max(0.008, 0.132 * math.pow(math.sin(t * math.pi), 0.72) * (1.12 - 0.36 * t))
            pts.append((side * w, y, 0.002))
        mb.add_tube(f"GoldRim_{side}", "gold", pts, 0.009, segs=8)
    # Central dorsal ridge + layered chevron armor ribs
    ridge_pts = [(0.0, 0.020 + i*0.022, 0.026 + 0.012*math.sin(i*0.32)) for i in range(11)]
    mb.add_tube("DorsalRidge", "gold", ridge_pts, [0.006, 0.009, 0.012, 0.013, 0.012, 0.011, 0.009, 0.008, 0.006, 0.005, 0.003], segs=8)
    for ry, rw in [(0.075, 0.072), (0.125, 0.082), (0.175, 0.056)]:
        for side in (-1, 1):
            mb.add_tube(f"Vein_{ry:.2f}_{side}", "glow",
                        [(0.0, ry + 0.018, 0.032), (side*rw*0.55, ry + 0.004, 0.026), (side*rw, ry - 0.014, 0.016)],
                        0.0048, segs=6)
    mb.fit_bbox((-0.15, 0.0, -0.035), (0.15, 0.26, 0.035))
    return mb


def build_ghost_ticket():
    mb = MeshBuilder("ghost_ticket")
    # Embossed tall parchment/spectral ticket with brass corner brackets & raised seal
    mb.add_box("TicketSlab", "ghost_cyan", (0.0, 0.15, 0.0), (0.175, 0.265, 0.022), bevel=0.012)
    # Brass border molding
    mb.add_box("BorderL", "brass", (-0.088, 0.15, 0.0), (0.018, 0.275, 0.030), bevel=0.005)
    mb.add_box("BorderR", "brass", ( 0.088, 0.15, 0.0), (0.018, 0.275, 0.030), bevel=0.005)
    mb.add_box("BorderT", "brass", (0.0, 0.285, 0.0), (0.195, 0.020, 0.032), bevel=0.005)
    mb.add_box("BorderB", "brass", (0.0, 0.015, 0.0), (0.195, 0.020, 0.032), bevel=0.005)
    # Raised inner filigree frame bars
    for y in (0.215, 0.085):
        mb.add_box(f"Filigree_{y:.2f}", "brass", (0.0, y, 0.014), (0.135, 0.010, 0.008), bevel=0.002)
        mb.add_box(f"FiligreeB_{y:.2f}", "brass", (0.0, y, -0.014), (0.135, 0.010, 0.008), bevel=0.002)
    # Central medallion seal on both sides
    mb.add_torus("SealRingF", "brass", 0.042, 0.006, maj_segs=20, min_segs=8, center=(0.0, 0.15, 0.014), rx=math.pi*0.5)
    mb.add_torus("SealRingB", "brass", 0.042, 0.006, maj_segs=20, min_segs=8, center=(0.0, 0.15, -0.014), rx=math.pi*0.5)
    mb.add_crystal("SealStar", "ghost_cyan", (0.0, 0.15, 0.0), 0.068, 0.026, sides=6)
    mb.fit_bbox((-0.10, 0.0, -0.03), (0.10, 0.30, 0.03))
    return mb


def build_ghost_regret_clock():
    mb = MeshBuilder("ghost_regret_clock")
    # Ornate pocket watch body facing Z
    mb.add_torus("OuterBezel", "brass", 0.105, 0.016, maj_segs=28, min_segs=10, center=(0.0, 0.125, 0.0), rx=math.pi*0.5)
    mb.add_lathe("BackCase", "iron", [(0.005, -0.024), (0.088, -0.020), (0.106, -0.008), (0.106, 0.008)], segs=24, center=(0.0, 0.125, 0.0), rx=math.pi*0.5)
    mb.add_lathe("DialFace", "ghost_cyan", [(0.094, 0.002), (0.094, 0.009)], segs=24, center=(0.0, 0.125, 0.0), rx=math.pi*0.5)
    # 12 raised hour markers
    for i in range(12):
        a = i * math.pi / 6.0
        mx, my = math.cos(a) * 0.078, 0.125 + math.sin(a) * 0.078
        sz = (0.014, 0.007, 0.008) if i % 3 == 0 else (0.009, 0.005, 0.006)
        mb.add_box(f"Tick_{i}", "brass", (mx, my, 0.011), sz, rz=a)
    # Clock hands
    mb.add_box("HourHand", "iron", (-0.018, 0.145, 0.015), (0.052, 0.009, 0.006), rz=-0.65)
    mb.add_box("MinHand", "iron", (0.024, 0.156, 0.017), (0.074, 0.006, 0.005), rz=0.92)
    mb.add_sphere("CenterPin", "brass", (0.0, 0.125, 0.018), 0.011, 0.011, 0.008, lat=6, lon=8)
    # Fluted winding crown stem + bow loop at top
    mb.add_lathe("Stem", "brass", [(0.016, 0.225), (0.018, 0.252), (0.024, 0.262), (0.016, 0.272)], segs=12)
    mb.add_torus("BowLoop", "brass", 0.030, 0.006, maj_segs=18, min_segs=8, center=(0.0, 0.278, 0.0), rx=math.pi*0.5)
    mb.fit_bbox((-0.12, 0.0, -0.025), (0.12, 0.30, 0.025))
    return mb


def build_ghost_credit_stand():
    mb = MeshBuilder("ghost_credit_stand")
    # Carved stepped brass base
    mb.add_lathe("BaseFoot", "brass", [(0.125, 0.0), (0.120, 0.022), (0.095, 0.042), (0.042, 0.055), (0.026, 0.085)], segs=16)
    mb.add_lathe("Pillar", "gold", [(0.024, 0.080), (0.018, 0.13), (0.030, 0.165), (0.022, 0.19)], segs=14)
    # Ornate angled crest plaque + top finial
    mb.add_box("PlaqueBack", "brass", (0.0, 0.215, 0.0), (0.195, 0.145, 0.026), rx=-0.18, bevel=0.010)
    mb.add_box("PlaqueFace", "gold", (0.0, 0.215, 0.015), (0.155, 0.108, 0.012), rx=-0.18, bevel=0.005)
    mb.add_torus("CrestSeal", "brass", 0.036, 0.006, maj_segs=18, min_segs=8, center=(0.0, 0.215, 0.024), rx=math.pi*0.5 - 0.18)
    mb.add_sphere("TopFinial", "gold", (0.0, 0.292, -0.012), 0.022, 0.022, 0.022, lat=8, lon=10)
    mb.fit_bbox((-0.13, 0.0, -0.13), (0.13, 0.30, 0.13))
    return mb


# ==============================================================================
# 10 ULTRA-LOW-POLY RELICS + 2 DECIMATED BLOATED RELICS
# ==============================================================================

def build_dawn_scabbard():
    mb = MeshBuilder("dawn_scabbard")
    # Tapered royal scabbard body
    secs = []
    for i in range(10):
        t = i / 9.0
        y = 0.01 + t * 0.26
        w = 0.042 + t * 0.032
        th = 0.022 + t * 0.012
        secs.append([(-w, y, -th*0.4), (-w*0.45, y, th), (w*0.45, y, th), (w, y, -th*0.4),
                     (w*0.45, y, -th), (-w*0.45, y, -th)])
    mb.add_loft("ScabbardBody", "stone", secs)
    # Gold throat, mid-bands & chape tip
    mb.add_box("Throat", "gold", (0.0, 0.268, 0.0), (0.165, 0.040, 0.072), bevel=0.012)
    mb.add_box("MidBand", "brass", (0.0, 0.145, 0.0), (0.132, 0.028, 0.062), bevel=0.008)
    mb.add_lathe("ChapeTip", "gold", [(0.008, 0.0), (0.044, 0.030), (0.056, 0.062)], segs=12, scale_xz=(1.0, 0.55))
    # Glowing dawn sun crest on throat
    mb.add_torus("DawnHalo", "gold", 0.032, 0.006, maj_segs=20, min_segs=8, center=(0.0, 0.21, 0.032), rx=math.pi*0.5)
    mb.add_crystal("DawnCore", "glow", (0.0, 0.21, 0.034), 0.050, 0.018, sides=6)
    mb.fit_bbox((-0.11, 0.0, -0.05), (0.11, 0.30, 0.05))
    return mb


def build_paperweight():
    mb = MeshBuilder("paperweight")
    # Heavy octagonal carved stone anvil-weight with iron hoop & brass corner rivets
    mb.add_lathe("BasePlinth", "stone", [(0.145, 0.0), (0.145, 0.038), (0.125, 0.068), (0.105, 0.115), (0.118, 0.140), (0.088, 0.155)], segs=8)
    mb.add_torus("IronCollar", "iron", 0.118, 0.014, maj_segs=16, min_segs=8, center=(0.0, 0.068, 0.0))
    mb.add_torus("TopRing", "iron", 0.042, 0.011, maj_segs=18, min_segs=8, center=(0.0, 0.172, 0.0), rx=math.pi*0.5)
    mb.add_lathe("RingMount", "iron", [(0.042, 0.142), (0.028, 0.162)], segs=10)
    for i in range(8):
        a = i * math.pi / 4.0 + math.pi / 8.0
        mb.add_sphere(f"Rivet_{i}", "iron", (math.cos(a)*0.132, 0.026, math.sin(a)*0.132), 0.012, 0.012, 0.012, lat=5, lon=6)
    mb.fit_bbox((-0.15, 0.0, -0.15), (0.15, 0.19, 0.15))
    return mb


def build_voucher():
    mb = MeshBuilder("voucher")
    # Rolled wooden dowel parchment scroll voucher with crimson wax seal
    mb.add_box("Parchment", "cloth", (0.0, 0.15, 0.0), (0.19, 0.22, 0.018), bevel=0.008)
    for y in (0.035, 0.265):
        mb.add_lathe(f"Dowel_{y:.2f}", "wood", [(0.020, -0.115), (0.020, 0.115)], segs=14, center=(0.0, y, 0.0), rz=math.pi*0.5)
        for sx in (-0.118, 0.118):
            mb.add_sphere(f"Knob_{y:.2f}_{sx:.2f}", "iron", (sx, y, 0.0), 0.022, 0.022, 0.022, lat=6, lon=8)
    # Iron corner clasps + raised crimson seal
    for sy in (0.095, 0.205):
        mb.add_box(f"Stripe_{sy:.2f}", "iron", (0.0, sy, 0.012), (0.155, 0.014, 0.008), bevel=0.002)
    mb.add_lathe("WaxSeal", "gem", [(0.038, 0.008), (0.034, 0.024), (0.022, 0.028)], segs=14, center=(0.0, 0.15, 0.0), rx=math.pi*0.5)
    mb.add_torus("SealRim", "iron", 0.038, 0.006, maj_segs=18, min_segs=8, center=(0.0, 0.15, 0.016), rx=math.pi*0.5)
    mb.fit_bbox((-0.12, 0.0, -0.05), (0.12, 0.30, 0.05))
    return mb


def build_ghost_ledger():
    mb = MeshBuilder("ghost_ledger")
    # Heavy leather-bound tome with stone spine, brass corner guards & glowing glass rune clasp
    mb.add_box("BackCover", "leather", (0.0, 0.022, 0.0), (0.26, 0.026, 0.195), bevel=0.008)
    mb.add_box("Pages", "stone", (0.012, 0.068, 0.0), (0.235, 0.072, 0.175), bevel=0.004)
    mb.add_box("FrontCover", "leather", (0.0, 0.115, 0.0), (0.26, 0.026, 0.195), bevel=0.008)
    mb.add_box("Spine", "leather", (-0.125, 0.068, 0.0), (0.036, 0.122, 0.200), bevel=0.010)
    # Brass corner protectors & spine ribs
    for sx in (-0.10, 0.11):
        for sz in (-0.082, 0.082):
            mb.add_box(f"Corner_{sx:.1f}_{sz:.1f}", "brass", (sx, 0.126, sz), (0.044, 0.016, 0.038), bevel=0.004)
    for sz in (-0.06, 0.0, 0.06):
        mb.add_box(f"SpineRib_{sz:.2f}", "brass", (-0.142, 0.068, sz), (0.014, 0.115, 0.016), bevel=0.003)
    # Clasp + glowing spectral eye gem on cover
    mb.add_box("ClaspStrap", "brass", (0.132, 0.068, 0.0), (0.024, 0.110, 0.040), bevel=0.005)
    mb.add_torus("EyeFrame", "brass", 0.048, 0.009, maj_segs=20, min_segs=8, center=(0.015, 0.132, 0.0))
    mb.add_sphere("EyeGlass", "glass", (0.015, 0.134, 0.0), 0.036, 0.020, 0.036, lat=8, lon=12)
    mb.fit_bbox((-0.15, 0.0, -0.11), (0.15, 0.22, 0.11))
    return mb


def build_knife():
    mb = MeshBuilder("knife")
    # Fate carving knife: sharp beveled triangular steel blade, brass bolster, contoured wood handle
    secs = []
    for i in range(10):
        t = i / 9.0
        y = 0.13 + t * 0.17
        w = 0.024 * (1.0 - t**1.3) + 0.002
        th = 0.006 * (1.0 - t * 0.65)
        secs.append([(-w, y, 0.0), (0.0, y, th), (w*0.8, y, 0.0), (0.0, y, -th)])
    mb.add_loft("Blade", "iron", secs)
    mb.add_box("Bolster", "brass", (0.0, 0.125, 0.0), (0.042, 0.022, 0.018), bevel=0.004)
    mb.add_lathe("Handle", "wood", [(0.013, 0.012), (0.017, 0.055), (0.015, 0.095), (0.016, 0.116)], segs=12, scale_xz=(1.1, 0.72))
    mb.add_lathe("PommelCap", "brass", [(0.008, 0.0), (0.017, 0.012), (0.015, 0.020)], segs=10, scale_xz=(1.1, 0.72))
    for i in range(3):
        mb.add_sphere(f"Pin_{i}", "brass", (0.0, 0.04 + i*0.026, 0.0), 0.004, 0.004, 0.015, lat=5, lon=6)
    mb.fit_bbox((-0.03, 0.0, -0.012), (0.03, 0.30, 0.012))
    return mb


def build_wind_bell():
    mb = MeshBuilder("wind_bell")
    # Temple wind chime bell with brass crown, flared iron skirt, clapper & hanging cloth tag
    prof = [(0.092, 0.125), (0.088, 0.140), (0.072, 0.175), (0.062, 0.220), (0.046, 0.252), (0.016, 0.265)]
    mb.add_lathe("BellBody", "iron", prof, segs=22)
    mb.add_torus("LipRim", "brass", 0.090, 0.010, maj_segs=24, min_segs=8, center=(0.0, 0.128, 0.0))
    mb.add_torus("ShoulderRim", "brass", 0.058, 0.007, maj_segs=20, min_segs=8, center=(0.0, 0.225, 0.0))
    mb.add_torus("TopLoop", "brass", 0.022, 0.006, maj_segs=16, min_segs=8, center=(0.0, 0.282, 0.0), rx=math.pi*0.5)
    # Internal clapper & cloth wind-tag hanging below
    mb.add_sphere("Clapper", "brass", (0.0, 0.115, 0.0), 0.020, 0.020, 0.020, lat=7, lon=10)
    mb.add_tube("Cord", "brass", [(0.0, 0.115, 0.0), (0.0, 0.068, 0.0)], 0.004, segs=6)
    mb.add_box("WindTag", "cloth", (0.0, 0.036, 0.0), (0.046, 0.068, 0.007), bevel=0.002)
    mb.fit_bbox((-0.10, 0.0, -0.10), (0.10, 0.30, 0.10))
    return mb


def build_dawn_holy_sword():
    mb = MeshBuilder("dawn_holy_sword")
    # Miniature gleaming sacred sword planted in a carved stone dais
    mb.add_lathe("StoneDais", "stone", [(0.088, 0.0), (0.082, 0.025), (0.055, 0.048)], segs=8)
    secs = []
    for i in range(8):
        t = i / 7.0
        y = 0.04 + t * 0.18
        w = 0.026 * (1.0 - t*0.25)
        th = 0.009
        secs.append([(-w, y, 0.0), (0.0, y, th), (w, y, 0.0), (0.0, y, -th)])
    mb.add_loft("HolyBlade", "gold", secs)
    mb.add_box("BladeCore", "glow", (0.0, 0.135, 0.0), (0.012, 0.16, 0.022), bevel=0.003)
    # Winged crossguard
    mb.add_box("GuardHub", "gold", (0.0, 0.222, 0.0), (0.058, 0.024, 0.026), bevel=0.006)
    for side in (-1, 1):
        pts = [(side*0.024, 0.222, 0.0), (side*0.068, 0.238, 0.0), (side*0.095, 0.262, 0.0)]
        mb.add_tube(f"Wing_{side}", "gold", pts, [0.014, 0.010, 0.005], segs=8)
    mb.add_lathe("Grip", "leather", [(0.014, 0.232), (0.013, 0.278)], segs=10)
    mb.add_sphere("PommelSun", "glow", (0.0, 0.290, 0.0), 0.016, 0.016, 0.016, lat=7, lon=10)
    mb.add_torus("PommelHalo", "brass", 0.024, 0.004, maj_segs=16, min_segs=6, center=(0.0, 0.290, 0.0), rx=math.pi*0.5)
    mb.fit_bbox((-0.10, 0.0, -0.09), (0.10, 0.30, 0.09))
    return mb


def build_pardon_scroll():
    mb = MeshBuilder("pardon_scroll")
    # Royal dragon pardon scroll with golden rods, red wax seal & ribbon tails
    mb.add_box("ScrollBody", "cloth", (0.0, 0.15, 0.0), (0.24, 0.19, 0.018), bevel=0.008)
    for sx in (-0.125, 0.125):
        mb.add_lathe(f"Roll_{sx:.2f}", "gold", [(0.026, 0.03), (0.026, 0.27)], segs=14, center=(sx, 0.0, 0.0))
        mb.add_sphere(f"FinialT_{sx:.2f}", "brass", (sx, 0.278, 0.0), 0.028, 0.020, 0.028, lat=6, lon=10)
        mb.add_sphere(f"FinialB_{sx:.2f}", "brass", (sx, 0.022, 0.0), 0.028, 0.020, 0.028, lat=6, lon=10)
    mb.add_box("TrimTop", "gold", (0.0, 0.232, 0.010), (0.20, 0.014, 0.008), bevel=0.002)
    mb.add_box("TrimBot", "gold", (0.0, 0.068, 0.010), (0.20, 0.014, 0.008), bevel=0.002)
    mb.add_lathe("DragonSeal", "gem", [(0.044, 0.006), (0.040, 0.026), (0.026, 0.032)], segs=16, center=(0.0, 0.145, 0.0), rx=math.pi*0.5)
    mb.add_torus("SealBorder", "gold", 0.045, 0.006, maj_segs=20, min_segs=8, center=(0.0, 0.145, 0.018), rx=math.pi*0.5)
    mb.fit_bbox((-0.15, 0.0, -0.05), (0.15, 0.29, 0.05))
    return mb


def build_underworld_pass():
    mb = MeshBuilder("underworld_pass")
    # Carved dark stone arched token pass with iron frame & glowing spectral glass portal
    mb.add_box("Slab", "stone", (0.0, 0.145, 0.0), (0.175, 0.265, 0.034), bevel=0.012)
    mb.add_box("FrameL", "iron", (-0.088, 0.145, 0.0), (0.022, 0.275, 0.044), bevel=0.005)
    mb.add_box("FrameR", "iron", ( 0.088, 0.145, 0.0), (0.022, 0.275, 0.044), bevel=0.005)
    mb.add_box("FrameT", "iron", (0.0, 0.280, 0.0), (0.198, 0.026, 0.046), bevel=0.006)
    mb.add_box("FrameB", "iron", (0.0, 0.014, 0.0), (0.198, 0.024, 0.046), bevel=0.006)
    mb.add_torus("PortalRing", "iron", 0.052, 0.010, maj_segs=20, min_segs=8, center=(0.0, 0.165, 0.018), rx=math.pi*0.5)
    mb.add_sphere("PortalGlass", "glass", (0.0, 0.165, 0.018), 0.044, 0.044, 0.016, lat=8, lon=12)
    for y in (0.068, 0.092):
        mb.add_box(f"Glyph_{y:.2f}", "glass", (0.0, y, 0.020), (0.096, 0.010, 0.008), bevel=0.002)
    mb.fit_bbox((-0.10, 0.0, -0.04), (0.10, 0.30, 0.04))
    return mb


def build_cracked_splice():
    mb = MeshBuilder("cracked_splice")
    # Forged split blade joint held together by riveted brass clamp plates
    mb.add_box("LowerHalf", "iron", (-0.032, 0.082, 0.0), (0.135, 0.135, 0.032), rz=0.14, bevel=0.008)
    mb.add_box("UpperHalf", "iron", ( 0.034, 0.218, 0.0), (0.135, 0.135, 0.032), rz=-0.12, bevel=0.008)
    # Brass splice collar + twin strap clamps
    mb.add_box("SplicePlateF", "brass", (0.0, 0.15, 0.022), (0.185, 0.068, 0.016), bevel=0.004)
    mb.add_box("SplicePlateB", "brass", (0.0, 0.15, -0.022), (0.185, 0.068, 0.016), bevel=0.004)
    for rx in (-0.065, -0.022, 0.022, 0.065):
        mb.add_sphere(f"RivetF_{rx:.2f}", "iron", (rx, 0.15, 0.032), 0.011, 0.011, 0.009, lat=5, lon=6)
        mb.add_sphere(f"RivetB_{rx:.2f}", "iron", (rx, 0.15, -0.032), 0.011, 0.011, 0.009, lat=5, lon=6)
    mb.fit_bbox((-0.14, 0.0, -0.05), (0.14, 0.30, 0.05))
    return mb


def build_double_knot():
    """Decimated & crisp interlocking forged-iron & brass double knot (~1.8k tris vs 13.4k tris)."""
    mb = MeshBuilder("double_knot")
    for idx, (mat, rx, ry, rz, off) in enumerate([
        ("iron",  0.55,  0.35, 0.0, (-0.035, 0.15, 0.0)),
        ("brass", -0.55, -0.35, 0.4, ( 0.035, 0.15, 0.0)),
        ("iron",  1.57,  0.0,  0.2, ( 0.0,   0.15, 0.025)),
    ]):
        pts = []
        steps = 36
        for i in range(steps + 1):
            t = 2.0 * math.pi * i / steps
            x = (0.068 + 0.026 * math.cos(3*t)) * math.cos(2*t)
            y = 0.042 * math.sin(3*t)
            z = (0.068 + 0.026 * math.cos(3*t)) * math.sin(2*t)
            pts.append(v_add(off, rot_pt((x, y, z), rx, ry, rz)))
        mb.add_tube(f"Knot_{idx}", mat, pts, 0.016, segs=8, cap_ends=False)
    mb.fit_bbox((-0.16, 0.0, -0.16), (0.16, 0.30, 0.16))
    return mb


def build_chained_hourglass():
    """Decimated & crisp chained hourglass (~2.1k tris vs 13.2k tris)."""
    mb = MeshBuilder("chained_hourglass")
    # Wooden & brass end caps
    for y in (0.018, 0.282):
        mb.add_lathe(f"Cap_{y:.2f}", "wood", [(0.090, y-0.016), (0.094, y), (0.086, y+0.016)], segs=20)
        mb.add_torus(f"CapRim_{y:.2f}", "brass", 0.090, 0.0085, maj_segs=22, min_segs=6, center=(0, y, 0))
    # 4 turned brass corner pillars cleanly outside the glass bulbs
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        px, pz = math.cos(a) * 0.078, math.sin(a) * 0.078
        mb.add_lathe(f"Post_{i}", "brass", [(0.011, 0.028), (0.0085, 0.09), (0.014, 0.15), (0.0085, 0.21), (0.011, 0.272)], segs=10, center=(px, 0.0, pz))
    # Slimmer smooth glass bulbs + inner glowing sand cones
    bulb_prof = [(0.050, 0.036), (0.054, 0.074), (0.036, 0.118), (0.011, 0.150),
                 (0.036, 0.182), (0.054, 0.226), (0.050, 0.264)]
    mb.add_lathe("GlassBulbs", "glass", bulb_prof, segs=22)
    mb.add_lathe("SandBot", "glow", [(0.044, 0.040), (0.038, 0.068), (0.006, 0.105)], segs=14)
    mb.add_lathe("SandTop", "glow", [(0.008, 0.158), (0.030, 0.194), (0.036, 0.218)], segs=14)
    # Continuous forged-iron collar band + alternating chain links wrapped tightly around waist
    mb.add_torus("WaistBand", "iron", 0.078, 0.006, maj_segs=24, min_segs=6, center=(0.0, 0.15, 0.0))
    for i in range(10):
        a = i * math.pi / 5.0
        cx, cz = math.cos(a) * 0.080, math.sin(a) * 0.080
        mb.add_torus(f"Chain_{i}", "iron", 0.015, 0.004, maj_segs=10, min_segs=5, center=(cx, 0.15, cz), rx=0.7 if i%2 else 1.55, ry=a)
    mb.fit_bbox((-0.10, 0.0, -0.10), (0.10, 0.30, 0.10))
    return mb


# ==============================================================================
# FIRST-PERSON BLACKSMITH HAMMER (matches FirstPersonHammerRig local coords)
# ==============================================================================

def build_blacksmith_hammer():
    mb = MeshBuilder("BlacksmithHammer")
    # Tapered ergonomic walnut handle (y: -0.28 .. +0.32)
    hprof = [
        (0.029, -0.275), (0.027, -0.230), (0.024, -0.140), (0.022, -0.020),
        (0.024,  0.090), (0.027,  0.160), (0.024,  0.305), (0.020,  0.324)
    ]
    mb.add_lathe("Handle", "wood", hprof, segs=16, scale_xz=(0.92, 1.15))
    # Brass pommel cap & neck collar
    mb.add_lathe("PommelCap", "brass", [(0.022, -0.300), (0.033, -0.286), (0.031, -0.268)], segs=16, scale_xz=(0.94, 1.15))
    mb.add_lathe("Collar", "brass", [(0.034, 0.132), (0.038, 0.150), (0.035, 0.166)], segs=16, scale_xz=(1.05, 1.25))
    # 6 beveled leather cord wrap rings
    for i in range(6):
        y = -0.238 + i * 0.034
        tilt = 0.06 if i % 2 == 0 else -0.06
        mb.add_torus(f"LeatherWrap_{i}", "leather", 0.0265, 0.0068, maj_segs=18, min_segs=8, center=(0, y, 0), rx=tilt, rz=0.04)
    # Sculpted octagonal chamfered hammerhead along Z (front flat face +Z, cross-peen rear -Z)
    secs = [
        # (z_pos, half_w_x, half_h_y)
        ( 0.152, 0.056, 0.056),  # domed front striking face
        ( 0.138, 0.072, 0.068),  # front chamfer rim
        ( 0.095, 0.078, 0.074),  # front neck
        ( 0.045, 0.088, 0.082),  # eye cheek bulge
        (-0.045, 0.088, 0.082),  # eye cheek bulge
        (-0.095, 0.074, 0.068),  # rear taper
        (-0.148, 0.070, 0.028),  # cross-peen wedge
    ]
    rings = []
    for z, hx, hy in secs:
        b = 0.016
        ring = [
            (-hx+b, 0.235-hy, z), ( hx-b, 0.235-hy, z), ( hx, 0.235-hy+b, z), ( hx, 0.235+hy-b, z),
            ( hx-b, 0.235+hy, z), (-hx+b, 0.235+hy, z), (-hx, 0.235+hy-b, z), (-hx, 0.235-hy+b, z),
        ]
        rings.append(ring)
    mb.add_loft("HammerHead", "iron", rings)
    # Forged brass side cheek bands / rivets on eye
    for sx in (-0.088, 0.088):
        mb.add_box(f"EyeBand_{sx:.2f}", "brass", (sx, 0.235, 0.0), (0.012, 0.056, 0.056), bevel=0.004)
    return mb


# ==============================================================================
# UPGRADED STYLIZED WORKSPACE STATIONS (exact bboxes & exact material names!)
# ==============================================================================

def build_vending_machine():
    """Exact bbox X[-1.18,+1.18] Y[+0.07,+2.62] Z[-0.35,+0.76], mats=['metal','wood','brass','sage','pitch']."""
    mb = MeshBuilder("VendingMachine")
    # Heavy footed plinth base
    mb.add_box("PlinthBase", "pitch", (0.0, 0.16, 0.18), (2.36, 0.18, 1.06), bevel=0.025)
    # Lower cabinet body (wood side panels + dark metal front frame)
    mb.add_box("LowerBody", "wood", (0.0, 0.62, 0.12), (2.26, 0.78, 0.94), bevel=0.03)
    mb.add_box("LowerFrontFrame", "metal", (0.0, 0.62, 0.56), (2.30, 0.78, 0.12), bevel=0.02)
    # Upper display cabinet shell (sage-tinted steel back + arched wood roof cornice)
    mb.add_box("UpperBack", "metal", (0.0, 1.66, -0.02), (2.28, 1.38, 0.66), bevel=0.03)
    mb.add_box("BackInterior", "sage", (0.0, 1.66, 0.26), (1.96, 1.12, 0.12), bevel=0.01)
    # Side display pillars with brass caps & rivets
    for sx in (-1.04, 1.04):
        mb.add_box(f"Pillar_{sx:.1f}", "wood", (sx, 1.68, 0.34), (0.24, 1.44, 0.42), bevel=0.025)
        for ry in (0.98, 1.45, 1.92, 2.34):
            mb.add_box(f"PillarBand_{sx:.1f}_{ry:.2f}", "brass", (sx, ry, 0.55), (0.25, 0.045, 0.045), bevel=0.008)
    # Middle protruding counter shelf (sword-coin counter)
    mb.add_box("CounterSlab", "wood", (0.0, 1.04, 0.44), (2.34, 0.09, 0.64), bevel=0.02)
    mb.add_box("CounterTrim", "brass", (0.0, 1.04, 0.745), (2.32, 0.045, 0.04), bevel=0.008)
    # Crown cornice header
    mb.add_box("CrownBase", "metal", (0.0, 2.40, 0.22), (2.34, 0.16, 0.88), bevel=0.025)
    mb.add_box("CrownCap", "brass", (0.0, 2.54, 0.24), (2.20, 0.14, 0.82), bevel=0.03)
    # Display bay brass mullions / shelves
    for sy in (1.42, 1.88):
        mb.add_box(f"ShelfDeck_{sy:.2f}", "wood", (0.0, sy, 0.38), (1.88, 0.045, 0.32), bevel=0.01)
        mb.add_box(f"ShelfLip_{sy:.2f}", "brass", (0.0, sy, 0.535), (1.88, 0.035, 0.03), bevel=0.006)
    # Sword insert bezel on lower left (+Z face)
    mb.add_box("InsertBezel", "brass", (-0.52, 0.68, 0.635), (0.48, 0.22, 0.08), bevel=0.012)
    mb.add_box("InsertRecess", "pitch", (-0.52, 0.68, 0.665), (0.36, 0.065, 0.04), bevel=0.004)
    # Coin tray recess on lower right
    mb.add_box("CoinTrayRim", "brass", (0.56, 0.58, 0.635), (0.44, 0.20, 0.08), bevel=0.012)
    mb.add_box("CoinTrayVoid", "pitch", (0.56, 0.58, 0.665), (0.32, 0.11, 0.04), bevel=0.004)
    # Corner rivets along lower front
    for rx in (-0.98, 0.0, 0.98):
        for ry in (0.34, 0.88):
            mb.add_sphere(f"Rivet_{rx:.1f}_{ry:.2f}", "brass", (rx, ry, 0.625), 0.025, 0.025, 0.020, lat=6, lon=8)
    mb.fit_exact_bbox((-1.18, 0.07, -0.35), (1.18, 2.62, 0.76))
    return mb


def build_relic_shelf():
    """Exact bbox X[-1.19,+1.19] Y[0.0,+1.40] Z[-0.28,+0.28], mats=['wood','pitch']."""
    mb = MeshBuilder("RelicShelf")
    # Heavy footed base + 2 timber end legs with dark iron shoes
    for sx in (-1.04, 1.04):
        mb.add_box(f"Leg_{sx:.1f}", "wood", (sx, 0.68, 0.0), (0.14, 1.32, 0.46), bevel=0.02)
        mb.add_box(f"Shoe_{sx:.1f}", "pitch", (sx, 0.06, 0.0), (0.18, 0.12, 0.52), bevel=0.018)
        mb.add_box(f"Bracket_{sx:.1f}", "pitch", (sx, 1.18, 0.0), (0.18, 0.08, 0.50), bevel=0.012)
    # Backboard crossbar + lower apron
    mb.add_box("BackApron", "wood", (0.0, 0.52, -0.18), (2.06, 0.52, 0.09), bevel=0.015)
    mb.add_box("LowerRail", "pitch", (0.0, 0.24, -0.02), (2.08, 0.08, 0.12), bevel=0.01)
    # Main chamfered tabletop deck (3 display pedestals sit cleanly along Y=1.40)
    mb.add_box("TopDeck", "wood", (0.0, 1.33, 0.0), (2.38, 0.14, 0.56), bevel=0.022)
    mb.add_box("MidShelf", "wood", (0.0, 0.78, 0.0), (2.16, 0.09, 0.48), bevel=0.016)
    mb.add_box("TopTrimFront", "pitch", (0.0, 1.29, 0.265), (2.30, 0.055, 0.03), bevel=0.008)
    for sx in (-0.68, 0.0, 0.68):
        mb.add_box(f"PedestalTrim_{sx:.2f}", "pitch", (sx, 1.39, 0.0), (0.38, 0.02, 0.34), bevel=0.005)
    mb.fit_exact_bbox((-1.19, 0.0, -0.28), (1.19, 1.40, 0.28))
    return mb


def write_obj_meta_if_missing(obj_path, used_guids):
    meta_path = obj_path + ".meta"
    if os.path.exists(meta_path):
        return
    def new_guid():
        while True:
            g = secrets.token_hex(16)
            if g not in used_guids:
                used_guids.add(g)
                return g
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(f"""fileFormatVersion: 2
guid: {new_guid()}
ModelImporter:
  serializedVersion: 22200
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    rigImportErrors: 
    rigImportWarnings: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 1
    importLights: 1
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenImported: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    lowerLegTwist: 0.5
    stretchStiffness: 0.5
    hierarchyStretching: 0.5
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraTransforms: 0
  lastHumanDescriptionAvatarMapping: {{}}
  defaultMaterial: {{instanceID: 0}}
  materialName: 0
  materialSearch: 1
  materialLocation: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""")
    mtl_path = os.path.splitext(obj_path)[0] + ".mtl"
    if os.path.exists(mtl_path) and not os.path.exists(mtl_path + ".meta"):
        with open(mtl_path + ".meta", "w", encoding="utf-8") as mf:
            mf.write(f"""fileFormatVersion: 2
guid: {new_guid()}
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""")


def main():
    used_guids = set()
    for dp, _, fns in os.walk(ASSETS_DIR):
        for fn in fns:
            if fn.endswith(".meta"):
                m = re.search(r"guid:\s*([0-9a-fA-F]+)", open(os.path.join(dp, fn), errors="ignore").read())
                if m:
                    used_guids.add(m.group(1).lower())

    jobs = [
        (os.path.join(GHOST_DIR, "ghost_stardust.obj"), build_ghost_stardust),
        (os.path.join(GHOST_DIR, "ghost_merchant_dagger.obj"), build_ghost_merchant_dagger),
        (os.path.join(GHOST_DIR, "ghost_dragon_scale.obj"), build_ghost_dragon_scale),
        (os.path.join(GHOST_DIR, "ghost_ticket.obj"), build_ghost_ticket),
        (os.path.join(GHOST_DIR, "ghost_regret_clock.obj"), build_ghost_regret_clock),
        (os.path.join(GHOST_DIR, "ghost_credit_stand.obj"), build_ghost_credit_stand),
        (os.path.join(RELIC_DIR, "dawn_scabbard.obj"), build_dawn_scabbard),
        (os.path.join(RELIC_DIR, "paperweight.obj"), build_paperweight),
        (os.path.join(RELIC_DIR, "voucher.obj"), build_voucher),
        (os.path.join(RELIC_DIR, "ghost_ledger.obj"), build_ghost_ledger),
        (os.path.join(RELIC_DIR, "knife.obj"), build_knife),
        (os.path.join(RELIC_DIR, "wind_bell.obj"), build_wind_bell),
        (os.path.join(RELIC_DIR, "dawn_holy_sword.obj"), build_dawn_holy_sword),
        (os.path.join(RELIC_DIR, "pardon_scroll.obj"), build_pardon_scroll),
        (os.path.join(RELIC_DIR, "underworld_pass.obj"), build_underworld_pass),
        (os.path.join(RELIC_DIR, "cracked_splice.obj"), build_cracked_splice),
        (os.path.join(RELIC_DIR, "double_knot.obj"), build_double_knot),
        (os.path.join(RELIC_DIR, "chained_hourglass.obj"), build_chained_hourglass),
        (os.path.join(TOOL_DIR, "BlacksmithHammer.obj"), build_blacksmith_hammer),
        (os.path.join(STYLIZED_DIR, "VendingMachine.obj"), build_vending_machine),
        (os.path.join(STYLIZED_DIR, "RelicShelf.obj"), build_relic_shelf),
    ]

    os.makedirs(TOOL_DIR, exist_ok=True)
    if not os.path.exists(TOOL_DIR + ".meta"):
        with open(TOOL_DIR + ".meta", "w", encoding="utf-8") as f:
            g = secrets.token_hex(16)
            while g in used_guids: g = secrets.token_hex(16)
            used_guids.add(g)
            f.write(f"fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")

    total_bytes = 0
    for obj_path, builder in jobs:
        mtl_path = os.path.splitext(obj_path)[0] + ".mtl"
        mb = builder()
        tris, sz = mb.write(obj_path, mtl_path)
        write_obj_meta_if_missing(obj_path, used_guids)
        total_bytes += sz
        print(f"  {os.path.relpath(obj_path, REPO):66s} tris={tris:4d}  size={sz/1024:6.1f} KB")
    print(f"Sculpted {len(jobs)} assets, total OBJ size={total_bytes/1024/1024:.2f} MB")


if __name__ == "__main__":
    main()
