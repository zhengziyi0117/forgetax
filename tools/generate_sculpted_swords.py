#!/usr/bin/env python3
"""Procedural high-detail 3D sword sculptor for ForgeTax (all 78 SwordForms).

Pure Python (zero Blender dependency). Emits multi-material .obj files with
proper vertex positions (v), UVs (vt), and hard/smooth normals (vn) directly into:
    unity-project/Assets/_Project/Resources/Models/Swords/<id>.obj
along with valid Unity 2022.3 ModelImporter .obj.meta files (unique deterministic GUIDs).

Canonical coordinate frame (exact match with Assets/_Project/Models/Sword.obj):
    +X : blade direction (pommel ~ -0.60, crossguard ~ -0.20, tip ~ +0.92..+1.15)
     Y : blade thickness (centered at 0)
     Z : blade / crossguard width (centered at 0)
"""
from __future__ import annotations

import hashlib
import math
import random
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SWORD_FORMS_CS = ROOT / "unity-project" / "Assets" / "_Project" / "Scripts" / "Core" / "SwordForms.cs"
UNITY_ASSETS = ROOT / "unity-project" / "Assets"
OUT_DIR = UNITY_ASSETS / "_Project" / "Resources" / "Models" / "Swords"

VALID_MATS = {
    "steel", "silver", "iron", "dark_iron", "rust", "brass", "gold",
    "grip", "wrap_red", "wood", "dark_wood", "stone", "bone", "ivory",
    "coral", "teal", "fish", "green",
    "glow_gold", "glow_cyan", "glow_crimson", "glow_arcane",
    "glow_emerald", "glow_ember", "glow_soul",
}


# ---------------------------------------------------------------------------
# Vector helpers
# ---------------------------------------------------------------------------
def v_add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def v_sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def v_mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def v_dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )
def v_len(a): return math.sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2])
def v_norm(a):
    l = v_len(a)
    return (a[0] / l, a[1] / l, a[2] / l) if l > 1e-8 else (0.0, 1.0, 0.0)


def rot_x(p, ang):
    c, s = math.cos(ang), math.sin(ang)
    return (p[0], p[1] * c - p[2] * s, p[1] * s + p[2] * c)


def rot_y(p, ang):
    c, s = math.cos(ang), math.sin(ang)
    return (p[0] * c + p[2] * s, p[1], -p[0] * s + p[2] * c)


def rot_z(p, ang):
    c, s = math.cos(ang), math.sin(ang)
    return (p[0] * c - p[1] * s, p[0] * s + p[1] * c, p[2])


def frame_along(tangent):
    t = v_norm(tangent)
    up = (0.0, 1.0, 0.0) if abs(t[1]) < 0.90 else (0.0, 0.0, 1.0)
    side = v_norm(v_cross(up, t))
    n = v_norm(v_cross(t, side))
    return side, n


# ---------------------------------------------------------------------------
# Lightweight Mesh Builder (hard or smooth normals + UVs + deduplication)
# ---------------------------------------------------------------------------
class MeshBuilder:
    def __init__(self, name: str):
        self.name = name
        self.v = []
        self.vt = []
        self.vn = []
        self._v_map = {}
        self._vt_map = {}
        self._vn_map = {}
        self.faces_by_mat: dict[str, list[tuple]] = {}

    def _add_v(self, p):
        k = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        idx = self._v_map.get(k)
        if idx is None:
            idx = len(self.v) + 1
            self.v.append(k)
            self._v_map[k] = idx
        return idx

    def _add_vt(self, uv):
        k = (round(uv[0], 4), round(uv[1], 4))
        idx = self._vt_map.get(k)
        if idx is None:
            idx = len(self.vt) + 1
            self.vt.append(k)
            self._vt_map[k] = idx
        return idx

    def _add_vn(self, n):
        nn = v_norm(n)
        k = (round(nn[0], 4), round(nn[1], 4), round(nn[2], 4))
        idx = self._vn_map.get(k)
        if idx is None:
            idx = len(self.vn) + 1
            self.vn.append(k)
            self._vn_map[k] = idx
        return idx

    def tri(self, mat: str, p0, p1, p2, uv0=None, uv1=None, uv2=None, n0=None, n1=None, n2=None):
        assert mat in VALID_MATS, f"Unknown material: {mat}"
        fn = v_cross(v_sub(p1, p0), v_sub(p2, p0))
        if v_len(fn) < 1e-9:
            return
        fn = v_norm(fn)
        if uv0 is None:
            uv0 = (p0[0] * 1.2, p0[2] * 2.4 + p0[1] * 2.4)
            uv1 = (p1[0] * 1.2, p1[2] * 2.4 + p1[1] * 2.4)
            uv2 = (p2[0] * 1.2, p2[2] * 2.4 + p2[1] * 2.4)
        i0, i1, i2 = self._add_v(p0), self._add_v(p1), self._add_v(p2)
        if i0 == i1 or i1 == i2 or i0 == i2:
            return
        t0, t1, t2 = self._add_vt(uv0), self._add_vt(uv1), self._add_vt(uv2)
        ni0 = self._add_vn(n0 if n0 is not None else fn)
        ni1 = self._add_vn(n1 if n1 is not None else fn)
        ni2 = self._add_vn(n2 if n2 is not None else fn)
        self.faces_by_mat.setdefault(mat, []).append(((i0, t0, ni0), (i1, t1, ni1), (i2, t2, ni2)))

    def quad(self, mat: str, p0, p1, p2, p3, uv0=None, uv1=None, uv2=None, uv3=None,
             n0=None, n1=None, n2=None, n3=None, flip=False):
        if flip:
            p0, p1, p2, p3 = p0, p3, p2, p1
            uv0, uv1, uv2, uv3 = uv0, uv3, uv2, uv1
            n0, n1, n2, n3 = n0, n3, n2, n1
        self.tri(mat, p0, p1, p2, uv0, uv1, uv2, n0, n1, n2)
        self.tri(mat, p0, p2, p3, uv0, uv2, uv3, n0, n2, n3)

    def quad_outward(self, mat: str, p0, p1, p2, p3, center, uv0=None, uv1=None, uv2=None, uv3=None,
                     smooth=False):
        fn = v_cross(v_sub(p1, p0), v_sub(p2, p0))
        mid = v_mul(v_add(v_add(p0, p1), v_add(p2, p3)), 0.25)
        out = v_sub(mid, center)
        flip = v_dot(fn, out) < 0.0
        if smooth:
            n0 = v_norm(v_sub(p0, center))
            n1 = v_norm(v_sub(p1, center))
            n2 = v_norm(v_sub(p2, center))
            n3 = v_norm(v_sub(p3, center))
            self.quad(mat, p0, p1, p2, p3, uv0, uv1, uv2, uv3, n0, n1, n2, n3, flip=flip)
        else:
            self.quad(mat, p0, p1, p2, p3, uv0, uv1, uv2, uv3, flip=flip)

    def loft_profiles(self, mat: str, rings: list[list[tuple]], centers: list[tuple],
                      cap_start=True, cap_end=True, smooth=False, uv_u_scale=1.0, uv_v_scale=1.0):
        """Loft a sequence of closed polygon rings around centers (same vertex count per ring)."""
        nr = len(rings)
        ns = len(rings[0])
        for i in range(nr - 1):
            r0, r1 = rings[i], rings[i + 1]
            c_mid = v_mul(v_add(centers[i], centers[i + 1]), 0.5)
            u0 = (i / max(1, nr - 1)) * uv_u_scale
            u1 = ((i + 1) / max(1, nr - 1)) * uv_u_scale
            for k in range(ns):
                k2 = (k + 1) % ns
                v0 = (k / ns) * uv_v_scale
                v1 = ((k + 1) / ns) * uv_v_scale
                self.quad_outward(
                    mat, r0[k], r0[k2], r1[k2], r1[k], c_mid,
                    uv0=(u0, v0), uv1=(u0, v1), uv2=(u1, v1), uv3=(u1, v0),
                    smooth=smooth,
                )
        if cap_start:
            c0 = centers[0]
            tg = v_norm(v_sub(centers[0], centers[1])) if nr > 1 else (-1.0, 0.0, 0.0)
            for k in range(ns):
                a, b = rings[0][k], rings[0][(k + 1) % ns]
                fn = v_cross(v_sub(a, c0), v_sub(b, c0))
                if v_dot(fn, tg) >= 0:
                    self.tri(mat, c0, a, b)
                else:
                    self.tri(mat, c0, b, a)
        if cap_end:
            ce = centers[-1]
            tg = v_norm(v_sub(centers[-1], centers[-2])) if nr > 1 else (1.0, 0.0, 0.0)
            for k in range(ns):
                a, b = rings[-1][k], rings[-1][(k + 1) % ns]
                fn = v_cross(v_sub(a, ce), v_sub(b, ce))
                if v_dot(fn, tg) >= 0:
                    self.tri(mat, ce, a, b)
                else:
                    self.tri(mat, ce, b, a)

    def tube(self, mat: str, centers, radii, sides=10, phase=0.0, cap_start=True, cap_end=True, smooth=True):
        """Loft elliptical tube along 3D polyline. radii: list of (r_side, r_n) or float."""
        rings = []
        npts = len(centers)
        for i, c in enumerate(centers):
            if i == 0:
                tg = v_sub(centers[1], centers[0])
            elif i == npts - 1:
                tg = v_sub(centers[-1], centers[-2])
            else:
                tg = v_sub(centers[i + 1], centers[i - 1])
            side, n = frame_along(tg)
            r = radii[i]
            rs, rn = (r, r) if isinstance(r, (int, float)) else r
            ring = []
            for k in range(sides):
                ang = phase + 2.0 * math.pi * k / sides
                ca, sa = math.cos(ang), math.sin(ang)
                ring.append(v_add(c, v_add(v_mul(side, ca * rs), v_mul(n, sa * rn))))
            rings.append(ring)
        self.loft_profiles(mat, rings, centers, cap_start=cap_start, cap_end=cap_end, smooth=smooth)

    def lathe_x(self, mat: str, profile: list[tuple[float, float]], sides=12,
                y_scale=1.0, z_scale=1.0, center_yz=(0.0, 0.0), cap_start=True, cap_end=True,
                smooth=True, phase=0.0):
        """Revolve (x, radius) profile around X axis."""
        cy, cz = center_yz
        rings, centers = [], []
        for x, r in profile:
            ring = []
            for k in range(sides):
                ang = phase + 2.0 * math.pi * k / sides
                ring.append((x, cy + math.sin(ang) * r * y_scale, cz + math.cos(ang) * r * z_scale))
            rings.append(ring)
            centers.append((x, cy, cz))
        self.loft_profiles(mat, rings, centers, cap_start=cap_start, cap_end=cap_end, smooth=smooth)

    def box(self, mat: str, center, size, rx=0.0, ry=0.0, rz=0.0, bevel=0.0):
        """Add an oriented box (optionally chamfered along X via 3-slice loft)."""
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        def xform(p):
            q = rot_x(p, rx)
            q = rot_y(q, ry)
            q = rot_z(q, rz)
            return v_add(center, q)

        if bevel > 1e-4:
            b = min(bevel, hx * 0.4, hy * 0.4, hz * 0.4)
            # 4-slice chamfered hull along X
            xs = [(-hx, b), (-hx + b, 0.0), (hx - b, 0.0), (hx, b)]
            rings, centers = [], []
            for x, inset in xs:
                y1, z1 = max(1e-4, hy - inset), max(1e-4, hz - inset)
                pts = [
                    (x, -y1, -z1 + b * 0.5), (x, -y1 + b * 0.5, -z1),
                    (x, y1 - b * 0.5, -z1), (x, y1, -z1 + b * 0.5),
                    (x, y1, z1 - b * 0.5), (x, y1 - b * 0.5, z1),
                    (x, -y1 + b * 0.5, z1), (x, -y1, z1 - b * 0.5),
                ]
                rings.append([xform(p) for p in pts])
                centers.append(xform((x, 0.0, 0.0)))
            self.loft_profiles(mat, rings, centers, cap_start=True, cap_end=True, smooth=False)
        else:
            c = [
                (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
                (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz),
            ]
            c = [xform(p) for p in c]
            ctr = xform((0.0, 0.0, 0.0))
            for a, b, cc, d in (
                (0, 1, 2, 3), (4, 5, 6, 7),
                (0, 1, 5, 4), (2, 3, 7, 6),
                (0, 3, 7, 4), (1, 2, 6, 5),
            ):
                self.quad_outward(mat, c[a], c[b], c[cc], c[d], ctr, smooth=False)

    def gem(self, mat: str, center, rx, ry, rz, sides=8):
        """Faceted bipyramid/octahedral jewel."""
        cx, cy, cz = center
        top = (cx, cy + ry, cz)
        bot = (cx, cy - ry, cz)
        mid = []
        for k in range(sides):
            ang = 2.0 * math.pi * k / sides
            mid.append((cx + math.cos(ang) * rx, cy, cz + math.sin(ang) * rz))
        for k in range(sides):
            a, b = mid[k], mid[(k + 1) % sides]
            fn = v_cross(v_sub(a, top), v_sub(b, top))
            if v_dot(fn, (0, 1, 0)) >= 0:
                self.tri(mat, top, a, b)
            else:
                self.tri(mat, top, b, a)
            fn2 = v_cross(v_sub(a, bot), v_sub(b, bot))
            if v_dot(fn2, (0, -1, 0)) >= 0:
                self.tri(mat, bot, a, b)
            else:
                self.tri(mat, bot, b, a)

    def sphere(self, mat: str, center, rx, ry, rz, segs=10, rings=6):
        cx, cy, cz = center
        ring_pts = []
        ctrs = []
        for r in range(rings + 1):
            phi = math.pi * r / rings
            sp = math.sin(phi)
            cp = math.cos(phi)
            rad = max(0.0008, sp)
            pts = []
            for k in range(segs):
                th = 2.0 * math.pi * k / segs
                pts.append((cx + math.cos(th) * rad * rx, cy + cp * ry, cz + math.sin(th) * rad * rz))
            ring_pts.append(pts)
            ctrs.append((cx, cy + cp * ry, cz))
        for r in range(rings):
            for k in range(segs):
                k2 = (k + 1) % segs
                self.quad_outward(
                    mat, ring_pts[r][k], ring_pts[r][k2],
                    ring_pts[r + 1][k2], ring_pts[r + 1][k],
                    center, smooth=True,
                )

    def torus_yz(self, mat: str, center, major_r, minor_r, maj_segs=20, min_segs=8, stretch_z=1.0, stretch_y=1.0):
        """Ring lying in the YZ plane (axis along X) — great for arcane halos, collars, bells."""
        cx, cy, cz = center
        rings, ctrs = [], []
        for i in range(maj_segs + 1):
            ang = 2.0 * math.pi * i / maj_segs
            ca, sa = math.cos(ang), math.sin(ang)
            cc = (cx, cy + sa * major_r * stretch_y, cz + ca * major_r * stretch_z)
            rad_dir = (0.0, sa, ca)
            x_dir = (1.0, 0.0, 0.0)
            ring = []
            for k in range(min_segs):
                a2 = 2.0 * math.pi * k / min_segs
                p = v_add(cc, v_add(v_mul(rad_dir, math.cos(a2) * minor_r), v_mul(x_dir, math.sin(a2) * minor_r)))
                ring.append(p)
            rings.append(ring)
            ctrs.append(cc)
        self.loft_profiles(mat, rings, ctrs, cap_start=False, cap_end=False, smooth=True)

    def torus_xy(self, mat: str, center, major_r, minor_r, maj_segs=18, min_segs=8, teeth=0, tooth_h=0.0):
        """Gear/ring lying flat in the XZ plane (axis along Y, broadside visible on anvil!)."""
        cx, cy, cz = center
        rings, ctrs = [], []
        for i in range(maj_segs + 1):
            ang = 2.0 * math.pi * i / maj_segs
            ca, sa = math.cos(ang), math.sin(ang)
            cc = (cx + ca * major_r, cy, cz + sa * major_r)
            rad_dir = (ca, 0.0, sa)
            y_dir = (0.0, 1.0, 0.0)
            ring = []
            for k in range(min_segs):
                a2 = 2.0 * math.pi * k / min_segs
                p = v_add(cc, v_add(v_mul(rad_dir, math.cos(a2) * minor_r), v_mul(y_dir, math.sin(a2) * minor_r)))
                ring.append(p)
            rings.append(ring)
            ctrs.append(cc)
        self.loft_profiles(mat, rings, ctrs, cap_start=False, cap_end=False, smooth=True)
        if teeth > 0 and tooth_h > 0:
            tw = (2.0 * math.pi * major_r / teeth) * 0.42
            for i in range(teeth):
                ang = 2.0 * math.pi * i / teeth
                tx = cx + math.cos(ang) * (major_r + minor_r + tooth_h * 0.4)
                tz = cz + math.sin(ang) * (major_r + minor_r + tooth_h * 0.4)
                self.box(mat, (tx, cy, tz), (tooth_h, minor_r * 1.4, tw), ry=-ang)

    def add_gear_y(self, mat_rim, mat_hub, center, outer_r, thickness, teeth=10):
        cx, cy, cz = center
        # Solid disc + toothed outer rim + hub pin (compact segments for mobile WebGL2)
        self.torus_xy(mat_rim, center, outer_r * 0.78, thickness * 0.48, maj_segs=max(12, teeth * 2), min_segs=5,
                      teeth=teeth, tooth_h=outer_r * 0.26)
        # Spokes (2 bars crossing center)
        for a in (0.0, math.pi * 0.5):
            self.box(mat_rim, center, (outer_r * 1.44, thickness * 0.62, outer_r * 0.18), ry=a)
        # Central hub
        self.lathe_x(mat_hub, [(cx - outer_r * 0.22, outer_r * 0.24), (cx + outer_r * 0.22, outer_r * 0.24)],
                     sides=6, smooth=False)
        self.sphere(mat_hub, center, outer_r * 0.24, thickness * 0.78, outer_r * 0.24, segs=6, rings=3)

    def write_obj(self, path: Path):
        lines = [f"# Sculpted ForgeTax sword: {self.name} (generated by tools/generate_sculpted_swords.py)"]
        lines.append(f"o {self.name}")
        for x, y, z in self.v:
            lines.append(f"v {x:.4f} {y:.4f} {z:.4f}")
        for u, v in self.vt:
            lines.append(f"vt {u:.3f} {v:.3f}")
        for nx, ny, nz in self.vn:
            lines.append(f"vn {nx:.3f} {ny:.3f} {nz:.3f}")
        for mat in sorted(self.faces_by_mat.keys()):
            faces = self.faces_by_mat[mat]
            if not faces:
                continue
            lines.append(f"g {mat}")
            lines.append(f"usemtl {mat}")
            for (a, b, c) in faces:
                lines.append(f"f {a[0]}/{a[1]}/{a[2]} {b[0]}/{b[1]}/{b[2]} {c[0]}/{c[1]}/{c[2]}")
        path.write_text("\n".join(lines) + "\n", encoding="utf-8")

    def tri_count(self):
        return sum(len(fs) for fs in self.faces_by_mat.values())


# ---------------------------------------------------------------------------
# Reusable Sword Part Sculptors
# ---------------------------------------------------------------------------
def add_sculpted_blade(mb: MeshBuilder, mat_blade: str, mat_fuller: str | None = None,
                       x0=-0.18, x1=0.92, base_w=0.072, mid_w=0.062, tip_x=0.92,
                       thickness=0.022, fuller_len=0.62, fuller_depth=0.45,
                       curve_fn=None, width_fn=None, segs=14, diamond_only=False,
                       chip_seed=None, notch_count=0):
    """8-point (fuller) or 4-point (diamond) sculpted blade loft from x0 to x1."""
    rng = random.Random(chip_seed) if chip_seed is not None else None
    rings, ctrs = [], []
    length = x1 - x0

    for i in range(segs + 1):
        t = i / segs
        x = x0 + t * length
        # Smooth blade width taper + sharp tip convergence
        if width_fn is not None:
            w = width_fn(t)
        else:
            if t < 0.72:
                w = base_w + (mid_w - base_w) * (t / 0.72)
            else:
                u = (t - 0.72) / 0.28
                w = mid_w * math.pow(max(0.0, 1.0 - u), 0.72)
        w = max(0.0022, w)
        if notch_count > 0 and rng is not None and 0.12 < t < 0.80 and i % 3 == 0:
            w *= rng.uniform(0.76, 0.90)

        yc = 0.0
        zc = curve_fn(t) if curve_fn is not None else 0.0
        th = thickness * (1.0 - 0.58 * t) if t < 0.75 else thickness * 0.42 * max(0.08, (1.0 - t) / 0.25)
        th = max(0.0020, th)

        if diamond_only or t > fuller_len:
            # Crisp 6-point hexagonal beveled cross-section (flat spine ridges + sharp edges)
            wz = w * 0.42
            ring = [
                (x, yc, zc + w),           # +Z razor edge
                (x, yc + th, zc + wz),
                (x, yc + th * 1.15, zc),   # central ridge
                (x, yc + th, zc - wz),
                (x, yc, zc - w),           # -Z razor edge
                (x, yc - th, zc - wz),
                (x, yc - th * 1.15, zc),
                (x, yc - th, zc + wz),
            ]
        else:
            # 8-point recessed fuller cross-section (classic medieval blood groove!)
            ft = t / max(0.01, fuller_len)
            depth = fuller_depth * math.sin(min(1.0, ft) * math.pi * 0.92 + 0.08)
            wf = w * 0.34
            yf = th * (1.0 - depth)
            ring = [
                (x, yc, zc + w),
                (x, yc + th, zc + wf),
                (x, yc + yf, zc),
                (x, yc + th, zc - wf),
                (x, yc, zc - w),
                (x, yc - th, zc - wf),
                (x, yc - yf, zc),
                (x, yc - th, zc + wf),
            ]
        rings.append(ring)
        ctrs.append((x, yc, zc))

    # Render fuller strip in contrasting material if requested
    ns = len(rings[0])
    for i in range(segs):
        t = i / segs
        r0, r1 = rings[i], rings[i + 1]
        cmid = v_mul(v_add(ctrs[i], ctrs[i + 1]), 0.5)
        in_fuller = (mat_fuller is not None) and (not diamond_only) and (0.04 <= t <= fuller_len - 0.06)
        u0 = t * 2.5
        u1 = ((i + 1) / segs) * 2.5
        for k in range(ns):
            k2 = (k + 1) % ns
            use_m = mat_fuller if (in_fuller and k in (1, 2, 5, 6)) else mat_blade
            mb.quad_outward(use_m, r0[k], r0[k2], r1[k2], r1[k], cmid,
                            uv0=(u0, k / ns), uv1=(u0, (k + 1) / ns),
                            uv2=(u1, (k + 1) / ns), uv3=(u1, k / ns), smooth=False)
    # Cap tip sharply
    tip_pt = (x1 + 0.018, ctrs[-1][1], ctrs[-1][2])
    for k in range(ns):
        a, b = rings[-1][k], rings[-1][(k + 1) % ns]
        fn = v_cross(v_sub(a, tip_pt), v_sub(b, tip_pt))
        if v_dot(fn, (1, 0, 0)) >= 0:
            mb.tri(mat_blade, tip_pt, a, b)
        else:
            mb.tri(mat_blade, tip_pt, b, a)
    # Cap base
    cb = ctrs[0]
    for k in range(ns):
        a, b = rings[0][k], rings[0][(k + 1) % ns]
        fn = v_cross(v_sub(a, cb), v_sub(b, cb))
        if v_dot(fn, (-1, 0, 0)) >= 0:
            mb.tri(mat_blade, cb, a, b)
        else:
            mb.tri(mat_blade, cb, b, a)


def add_lathed_grip(mb: MeshBuilder, mat_grip: str, mat_ring: str, x0=-0.50, x1=-0.22,
                    r_base=0.029, ribs=5, y_squeeze=0.80, z_squeeze=1.08):
    """12-sided ergonomic oval ribbed leather grip with brass ferrules/bolsters."""
    prof = []
    segs = max(10, ribs * 2 + 2)
    for i in range(segs + 1):
        t = i / segs
        x = x0 + t * (x1 - x0)
        swell = 1.0 + 0.14 * math.sin(t * math.pi)
        rib = 1.0 + 0.07 * math.sin(t * math.pi * 2.0 * ribs)
        prof.append((x, r_base * swell * rib))
    mb.lathe_x(mat_grip, prof, sides=12, y_scale=y_squeeze, z_scale=z_squeeze, smooth=True)
    # Brass ferrule rings at base & neck
    for rx in (x0 + 0.015, x1 - 0.016, (x0 + x1) * 0.5):
        r_ring = r_base * (1.18 if rx != (x0 + x1) * 0.5 else 1.24)
        mb.lathe_x(mat_ring, [(rx - 0.012, r_ring), (rx, r_ring * 1.08), (rx + 0.012, r_ring)],
                   sides=12, y_scale=y_squeeze, z_scale=z_squeeze, smooth=True)


def add_pommel(mb: MeshBuilder, mat_pom: str, style="wheel", x=-0.56, r=0.048, mat_gem=None):
    if style == "wheel":
        prof = [
            (x - r * 0.85, r * 0.35), (x - r * 0.45, r * 0.90),
            (x, r * 1.04), (x + r * 0.45, r * 0.90), (x + r * 0.85, r * 0.35),
        ]
        mb.lathe_x(mat_pom, prof, sides=12, y_scale=0.68, z_scale=1.0, smooth=True)
        if mat_gem:
            mb.gem(mat_gem, (x, r * 0.72, 0.0), r * 0.38, r * 0.22, r * 0.38, sides=8)
            mb.gem(mat_gem, (x, -r * 0.72, 0.0), r * 0.38, r * 0.22, r * 0.38, sides=8)
    elif style == "faceted":
        mb.gem(mat_pom, (x, 0.0, 0.0), r * 1.15, r * 0.72, r * 0.92, sides=8)
        if mat_gem:
            mb.gem(mat_gem, (x - r * 0.9, 0.0, 0.0), r * 0.35, r * 0.32, r * 0.32, sides=6)
    elif style == "ring":
        mb.torus_yz(mat_pom, (x, 0.0, 0.0), r * 0.92, r * 0.24, maj_segs=16, min_segs=6)
    elif style == "crown":
        mb.lathe_x(mat_pom, [(x - r * 0.7, r * 0.52), (x, r * 1.02), (x + r * 0.7, r * 0.48)], sides=8, smooth=False)
        for ang in (0.0, math.pi * 0.5, math.pi, math.pi * 1.5):
            mb.gem(mat_gem or mat_pom, (x - r * 0.65, math.sin(ang) * r * 0.48, math.cos(ang) * r * 0.48),
                   r * 0.28, r * 0.16, r * 0.16, sides=6)
    elif style == "orb":
        mb.sphere(mat_pom, (x, 0.0, 0.0), r, r * 0.92, r, segs=10, rings=6)
        if mat_gem:
            mb.torus_yz(mat_gem, (x, 0.0, 0.0), r * 1.05, r * 0.16, maj_segs=14, min_segs=6)


def add_crossguard(mb: MeshBuilder, mat_guard: str, style="straight", x=-0.20, span=0.20,
                   thick=0.044, mat_accent=None):
    if style == "straight":
        mb.box(mat_guard, (x, 0.0, 0.0), (0.048, thick, span * 2.0), bevel=0.012)
        for s in (-1.0, 1.0):
            mb.gem(mat_accent or mat_guard, (x, 0.0, s * span), 0.032, thick * 0.65, 0.032, sides=6)
    elif style == "swept":
        # Graceful S-curved knightly quillons sweeping forward toward blade
        for s in (-1.0, 1.0):
            pts, rads = [], []
            for i in range(9):
                t = i / 8.0
                z = s * (0.02 + t * span)
                xf = x + 0.068 * (t ** 1.7)
                yf = 0.0
                pts.append((xf, yf, z))
                r = 0.026 * (1.0 - 0.35 * t) + (0.012 if t > 0.85 else 0.0)
                rads.append((r, r * 0.82))
            mb.tube(mat_guard, pts, rads, sides=8, smooth=True)
            mb.gem(mat_accent or mat_guard, pts[-1], 0.028, 0.026, 0.030, sides=6)
        # Central rain-guard escutcheon
        mb.gem(mat_guard, (x + 0.02, 0.0, 0.0), 0.068, thick * 0.85, 0.072, sides=6)
        if mat_accent:
            mb.gem(mat_accent, (x + 0.025, thick * 0.72, 0.0), 0.030, 0.018, 0.030, sides=6)
            mb.gem(mat_accent, (x + 0.025, -thick * 0.72, 0.0), 0.030, 0.018, 0.030, sides=6)
    elif style == "winged":
        # Multi-layered seraphim wings sweeping forward & outward
        for s in (-1.0, 1.0):
            for layer, (lscale, xoff, yoff) in enumerate([(1.0, 0.0, 0.0), (0.76, 0.038, 0.014), (0.54, 0.068, 0.022)]):
                pts, rads = [], []
                for i in range(8):
                    t = i / 7.0
                    z = s * (0.03 + t * span * lscale)
                    xf = x + xoff + 0.14 * (t ** 1.4) * lscale
                    pts.append((xf, yoff * (1.0 - t * 0.5), z))
                    r = (0.026 - 0.012 * t) * (1.0 - layer * 0.16)
                    rads.append((r, r * 0.65))
                mb.tube(mat_guard, pts, rads, sides=8, smooth=True)
        mb.gem(mat_guard, (x + 0.02, 0.0, 0.0), 0.075, thick * 0.95, 0.088, sides=8)
        if mat_accent:
            mb.gem(mat_accent, (x + 0.02, thick * 0.78, 0.0), 0.044, 0.026, 0.044, sides=8)
            mb.gem(mat_accent, (x + 0.02, -thick * 0.78, 0.0), 0.044, 0.026, 0.044, sides=8)
    elif style == "bastion":
        # Heavy fortified iron cross-beam with corner turrets & rivets
        mb.box(mat_guard, (x, 0.0, 0.0), (0.095, thick * 1.45, span * 2.0), bevel=0.014)
        for s in (-1.0, 1.0):
            mb.box(mat_accent or mat_guard, (x + 0.02, 0.0, s * span * 0.88),
                   (0.13, thick * 1.65, 0.065), bevel=0.012)
            for ry in (-thick * 0.75, thick * 0.75):
                mb.sphere(mat_accent or mat_guard, (x + 0.03, ry, s * span * 0.45), 0.014, 0.012, 0.014, segs=6, rings=3)
    elif style == "horned":
        for s in (-1.0, 1.0):
            pts, rads = [], []
            for i in range(9):
                t = i / 8.0
                z = s * (0.02 + t * span)
                xf = x + 0.16 * (t ** 1.55)
                yf = 0.025 * math.sin(t * math.pi)
                pts.append((xf, yf, z))
                r = 0.036 * ((1.0 - t) ** 0.72) + 0.004
                rads.append((r, r * 0.75))
            mb.tube(mat_accent or mat_guard, pts, rads, sides=8, smooth=True)
        mb.box(mat_guard, (x, 0.0, 0.0), (0.075, thick * 1.25, 0.14), bevel=0.014)
    elif style == "halo":
        # Ornate concentric arcane ring collar around blade base
        mb.box(mat_guard, (x, 0.0, 0.0), (0.052, thick, span * 1.65), bevel=0.012)
        mb.torus_xy(mat_accent or mat_guard, (x + 0.05, 0.0, 0.0), span * 0.72, 0.014, maj_segs=20, min_segs=6)
        mb.torus_yz(mat_guard, (x + 0.02, 0.0, 0.0), span * 0.48, 0.013, maj_segs=18, min_segs=6)


# ---------------------------------------------------------------------------
# Family Sculptors (all 78 distinct forms!)
# ---------------------------------------------------------------------------
def build_basic(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    if form_id == "worn_sword":
        add_pommel(mb, "iron", "wheel", x=-0.54, r=0.044)
        add_lathed_grip(mb, "grip", "dark_iron", x0=-0.49, x1=-0.22, r_base=0.028, ribs=4)
        add_crossguard(mb, "dark_iron", "straight", x=-0.20, span=0.17, thick=0.038, mat_accent="iron")
        add_sculpted_blade(mb, "iron", "dark_iron", x0=-0.18, x1=0.84, base_w=0.068, mid_w=0.054,
                           thickness=0.020, fuller_len=0.52, chip_seed=17, notch_count=3)
    elif form_id == "refined_sword":
        add_pommel(mb, "brass", "wheel", x=-0.55, r=0.048, mat_gem="iron")
        add_lathed_grip(mb, "wrap_red", "brass", x0=-0.50, x1=-0.22, r_base=0.029, ribs=5)
        add_crossguard(mb, "brass", "swept", x=-0.20, span=0.20, thick=0.042, mat_accent="steel")
        add_sculpted_blade(mb, "steel", "dark_iron", x0=-0.18, x1=0.91, base_w=0.072, mid_w=0.060,
                           thickness=0.022, fuller_len=0.62)
    else:  # decent_iron_sword
        add_pommel(mb, "brass", "faceted", x=-0.57, r=0.052, mat_gem="steel")
        add_lathed_grip(mb, "wrap_red", "brass", x0=-0.51, x1=-0.22, r_base=0.031, ribs=6)
        add_crossguard(mb, "brass", "swept", x=-0.20, span=0.23, thick=0.046, mat_accent="gold")
        add_sculpted_blade(mb, "silver", "iron", x0=-0.18, x1=0.96, base_w=0.080, mid_w=0.068,
                           thickness=0.025, fuller_len=0.68)
        # Decorative collar runes along ricasso
        mb.box("brass", (-0.08, 0.0, 0.0), (0.045, 0.036, 0.14), bevel=0.008)
    return mb


def build_lane(form_id: str, fam: str, grade_min: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    hi = grade_min >= 12
    if fam == "LaneCitadelHoly":
        add_pommel(mb, "iron", "wheel", x=-0.58, r=0.058)
        add_lathed_grip(mb, "grip", "brass", x0=-0.52, x1=-0.22, r_base=0.035, ribs=5)
        add_crossguard(mb, "dark_iron", "bastion", x=-0.20, span=0.22 if not hi else 0.27, thick=0.055, mat_accent="brass")
        bw = 0.115 if not hi else 0.165
        add_sculpted_blade(mb, "iron" if not hi else "dark_iron", "steel", x0=-0.18, x1=0.96 if not hi else 1.02,
                           base_w=bw, mid_w=bw * 0.94, thickness=0.034 if not hi else 0.044, fuller_len=0.60)
        if hi:
            # Riveted iron door straps & ring knocker!
            for rx in (0.05, 0.36, 0.68):
                mb.box("brass", (rx, 0.0, 0.0), (0.055, 0.078, bw * 1.98), bevel=0.008)
            mb.torus_xy("brass", (0.42, 0.048, 0.0), 0.055, 0.011, maj_segs=14, min_segs=6)
    elif fam == "LaneSawDragon":
        add_pommel(mb, "dark_iron", "faceted", x=-0.57, r=0.054, mat_gem="glow_ember" if hi else None)
        add_lathed_grip(mb, "wrap_red", "brass", x0=-0.51, x1=-0.22, r_base=0.032, ribs=6)
        add_crossguard(mb, "dark_iron", "horned" if hi else "straight", x=-0.20, span=0.22, thick=0.048,
                       mat_accent="bone" if hi else "rust")
        bw = 0.095 if not hi else 0.105
        add_sculpted_blade(mb, "dark_iron", "rust" if not hi else "iron", x0=-0.18, x1=0.94,
                           base_w=bw, mid_w=bw * 0.88, thickness=0.028, fuller_len=0.58)
        # Brutal sculpted serration teeth along both edges
        teeth = 6 if not hi else 9
        for i in range(teeth):
            tx = -0.02 + i * (0.82 / teeth)
            for s in (-1.0, 1.0):
                mb.box("steel" if hi else "iron", (tx, 0.0, s * (bw * 0.98)),
                       (0.068, 0.022, 0.062), ry=s * 0.45, bevel=0.006)
    else:  # LaneRuneSplit
        add_pommel(mb, "silver", "faceted", x=-0.56, r=0.050, mat_gem="glow_cyan")
        add_lathed_grip(mb, "grip", "silver", x0=-0.50, x1=-0.22, r_base=0.029, ribs=6)
        add_crossguard(mb, "silver", "halo" if hi else "swept", x=-0.20, span=0.22, thick=0.042, mat_accent="glow_cyan")
        add_sculpted_blade(mb, "silver", "glow_cyan" if hi else "steel", x0=-0.18, x1=0.95,
                           base_w=0.078, mid_w=0.062, thickness=0.024, fuller_len=0.68)
        if hi:
            # Floating crystal chevrons along the blade
            for i in range(3):
                mb.gem("glow_cyan", (0.12 + i * 0.24, 0.032, 0.0), 0.048, 0.016, 0.026, sides=6)
                mb.gem("glow_cyan", (0.12 + i * 0.24, -0.032, 0.0), 0.048, 0.016, 0.026, sides=6)
    return mb


def build_citadel(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    s = 1.0 + tier * 0.08
    add_pommel(mb, "dark_iron", "wheel", x=-0.62, r=0.060 + tier * 0.004, mat_gem="brass" if tier >= 3 else None)
    add_lathed_grip(mb, "grip", "brass", x0=-0.56, x1=-0.22, r_base=0.036 + tier * 0.002, ribs=6)
    add_crossguard(mb, "dark_iron", "bastion", x=-0.20, span=0.26 * min(1.35, s), thick=0.062, mat_accent="brass")

    bw = 0.145 + tier * 0.018
    x1 = 0.96 + tier * 0.045
    th = 0.040 + tier * 0.004
    # Massive layered fortress slab blade
    add_sculpted_blade(mb, "dark_iron" if tier < 4 else "iron", "steel", x0=-0.18, x1=x1,
                       base_w=bw, mid_w=bw * 0.92, thickness=th, fuller_len=0.68,
                       width_fn=lambda t: bw * (1.0 - 0.12 * t) if t < 0.80 else bw * 0.88 * max(0.08, (1.0 - t) / 0.20))

    # Armored reinforcement bands & rivets scaling with tier
    bands = 2 + min(4, tier)
    for i in range(bands):
        bx = -0.02 + i * ((x1 - 0.22) / max(1, bands))
        mb.box("iron" if i % 2 == 0 else "brass", (bx, 0.0, 0.0), (0.055, th * 1.95, bw * 1.88), bevel=0.010)
        for sz in (-0.7, 0.0, 0.7):
            mb.sphere("brass", (bx, th * 1.02, sz * bw), 0.014, 0.012, 0.014, segs=6, rings=3)
            mb.sphere("brass", (bx, -th * 1.02, sz * bw), 0.014, 0.012, 0.014, segs=6, rings=3)

    if tier >= 2:
        # Crisp fortified gate battlements along blade flanks
        for i in range(min(4, tier)):
            tx = 0.08 + i * 0.22
            for side in (-1.0, 1.0):
                mb.box("stone", (tx, 0.0, side * (bw + 0.026)), (0.078, th * 1.25, 0.052), bevel=0.006)
    if tier >= 4:
        # Miniature fortress towers flanking the hilt & recessed glowing forge core!
        for side in (-1.0, 1.0):
            mb.box("stone", (-0.12, 0.0, side * (bw + 0.058)), (0.17, th * 1.65, 0.082), bevel=0.010)
            mb.gem("gold", (0.0, 0.0, side * (bw + 0.058)), 0.048, 0.042, 0.042, sides=4)
        mb.box("dark_iron", (0.42, th * 0.92, 0.0), (0.42, 0.014, 0.088), bevel=0.004)
        mb.box("glow_ember", (0.42, th * 0.98, 0.0), (0.34, 0.012, 0.046), bevel=0.003)
        mb.box("dark_iron", (0.42, -th * 0.92, 0.0), (0.42, 0.014, 0.088), bevel=0.004)
        mb.box("glow_ember", (0.42, -th * 0.98, 0.0), (0.34, 0.012, 0.046), bevel=0.003)
    return mb


def build_holy(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    add_pommel(mb, "gold", "crown" if tier >= 3 else "wheel", x=-0.57, r=0.050 + tier * 0.003,
               mat_gem="glow_cyan" if tier >= 4 else "glow_gold")
    add_lathed_grip(mb, "wrap_red" if tier < 4 else "ivory", "gold", x0=-0.52, x1=-0.22, r_base=0.029, ribs=6)
    g_style = "winged" if tier >= 2 else "swept"
    add_crossguard(mb, "gold", g_style, x=-0.20, span=0.24 + tier * 0.028, thick=0.048,
                   mat_accent="glow_gold" if tier < 4 else "glow_cyan")
    add_sculpted_blade(mb, "silver", "gold" if tier < 3 else "glow_gold",
                       x0=-0.18, x1=0.96 + tier * 0.032, base_w=0.084 + tier * 0.005,
                       mid_w=0.064 + tier * 0.004, thickness=0.025 + tier * 0.002, fuller_len=0.72)
    # Central raised spine jewel & glowing core at higher tiers
    if tier >= 1:
        for i in range(min(4, tier)):
            mb.gem("glow_gold" if tier < 4 else "glow_cyan", (0.04 + i * 0.16, 0.030, 0.0),
                   0.038, 0.015, 0.022, sides=6)
            mb.gem("glow_gold" if tier < 4 else "glow_cyan", (0.04 + i * 0.16, -0.030, 0.0),
                   0.038, 0.015, 0.022, sides=6)
    if tier >= 3:
        # Radiant golden halo arch behind crossguard
        mb.torus_yz("gold", (-0.18, 0.0, 0.0), 0.18 + tier * 0.02, 0.013, maj_segs=24, min_segs=6)
    if tier >= 5:  # Excalibur apex!
        for s in (-1.0, 1.0):
            mb.box("glow_gold", (0.28, 0.0, s * 0.16), (0.34, 0.012, 0.016), ry=-s * 0.25)
    return mb


def build_sawblade(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    add_pommel(mb, "dark_iron", "ring", x=-0.56, r=0.052)
    add_lathed_grip(mb, "grip", "brass", x0=-0.50, x1=-0.22, r_base=0.033, ribs=6)
    add_crossguard(mb, "dark_iron", "bastion", x=-0.20, span=0.23, thick=0.052, mat_accent="brass")

    bw = 0.095 + tier * 0.010
    x1 = 0.94 + tier * 0.03
    add_sculpted_blade(mb, "dark_iron", "steel", x0=-0.18, x1=x1, base_w=bw, mid_w=bw * 0.96,
                       thickness=0.028, fuller_len=0.72,
                       width_fn=lambda t: bw * (1.0 - 0.10 * t) if t < 0.86 else bw * 0.9 * max(0.25, (1.0 - t) / 0.14))
    # Sharp steel saw teeth arrayed densely on both sides
    nteeth = 7 + tier * 2
    for i in range(nteeth):
        tx = -0.06 + i * ((x1 - 0.02) / nteeth)
        tw_z = 0.056 + tier * 0.006
        for s in (-1.0, 1.0):
            mb.box("silver" if i % 2 == 0 else "steel", (tx, 0.0, s * (bw * 0.92 + tw_z * 0.35)),
                   (0.054, 0.022, tw_z), ry=s * 0.42)
    # Interlocking spinning gears proud on the blade faces (tier >= 1)
    n_gears = min(4, max(1, tier)) if tier >= 1 else 0
    for g in range(n_gears):
        gx = 0.08 + g * 0.24
        gr = 0.095 + (0.018 if g % 2 == 0 else 0.0) + tier * 0.006
        mb.add_gear_y("brass" if g % 2 == 0 else "steel", "glow_ember" if tier >= 4 else "dark_iron",
                      (gx, 0.0, 0.0), gr, 0.064, teeth=8 + (g % 2) * 2)
    return mb


def build_dragonfang(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    add_pommel(mb, "bone", "faceted", x=-0.57, r=0.052 + tier * 0.003, mat_gem="glow_crimson")
    add_lathed_grip(mb, "wrap_red", "dark_iron", x0=-0.51, x1=-0.22, r_base=0.032, ribs=6)
    add_crossguard(mb, "dark_iron", "horned", x=-0.20, span=0.25 + tier * 0.022, thick=0.052, mat_accent="ivory")

    # Sweeping curved dragonfang / guillotine silhouette
    curve = (lambda t: 0.085 * math.sin(t * math.pi * 0.85)) if tier < 4 else (lambda t: 0.12 * (t ** 1.35))
    bw = 0.092 + tier * 0.012
    x1 = 0.96 + tier * 0.04
    add_sculpted_blade(mb, "dark_iron", "glow_crimson" if tier >= 2 else "rust",
                       x0=-0.18, x1=x1, base_w=bw, mid_w=bw * 0.90, thickness=0.030 + tier * 0.002,
                       fuller_len=0.66, curve_fn=curve)
    # Sculpted curved ivory fangs sprouting along the inner/outer spine
    fangs = 3 + tier
    for i in range(fangs):
        t = 0.10 + (i / max(1, fangs)) * 0.72
        fx = -0.18 + t * (x1 + 0.18)
        fz_base = curve(t) - bw * 0.75
        pts = [(fx, 0.0, fz_base), (fx + 0.03, 0.0, fz_base - 0.045), (fx + 0.085, 0.0, fz_base - 0.08 - tier * 0.008)]
        rads = [(0.022, 0.016), (0.015, 0.011), (0.003, 0.003)]
        mb.tube("ivory", pts, rads, sides=6, smooth=True)
    if tier >= 3:
        # Dorsal dragon-scale ridge plates
        for i in range(4):
            t = 0.18 + i * 0.17
            px = -0.18 + t * (x1 + 0.18)
            pz = curve(t) + bw * 0.85
            mb.gem("glow_crimson", (px, 0.0, pz), 0.062, 0.024, 0.042, sides=6)
    return mb


def build_runeblade(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    glow_m = "glow_arcane" if tier >= 3 else "glow_cyan"
    add_pommel(mb, "silver", "orb", x=-0.56, r=0.050, mat_gem=glow_m)
    add_lathed_grip(mb, "grip", "silver", x0=-0.50, x1=-0.22, r_base=0.029, ribs=6)
    add_crossguard(mb, "silver", "halo", x=-0.20, span=0.25 + tier * 0.02, thick=0.046, mat_accent=glow_m)

    add_sculpted_blade(mb, "dark_iron" if tier >= 3 else "silver", glow_m,
                       x0=-0.18, x1=0.96 + tier * 0.035, base_w=0.080 + tier * 0.006,
                       mid_w=0.064 + tier * 0.005, thickness=0.024, fuller_len=0.76)

    # Raised glowing rune chevrons + floating astrolabe rings
    n_runes = 3 + tier
    for i in range(n_runes):
        rx = 0.04 + i * (0.76 / n_runes)
        mb.gem(glow_m, (rx, 0.028, 0.0), 0.036, 0.012, 0.024, sides=6)
        mb.gem(glow_m, (rx, -0.028, 0.0), 0.036, 0.012, 0.024, sides=6)
    if tier >= 2:
        mb.torus_xy("gold", (0.16, 0.0, 0.0), 0.14 + tier * 0.012, 0.010, maj_segs=20, min_segs=6)
    if tier >= 4:
        mb.torus_yz(glow_m, (0.48, 0.0, 0.0), 0.14 + tier * 0.01, 0.011, maj_segs=22, min_segs=6)
    return mb


def build_splitblade(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    add_pommel(mb, "silver", "crown", x=-0.56, r=0.050, mat_gem="glow_cyan")
    add_lathed_grip(mb, "grip", "gold", x0=-0.50, x1=-0.22, r_base=0.029, ribs=6)
    add_crossguard(mb, "gold", "swept", x=-0.20, span=0.22, thick=0.044, mat_accent="glow_cyan")

    # Twin/split central blade shards separated by luminous energy core
    for s in (-1.0, 1.0):
        gap = 0.022 + tier * 0.005
        add_sculpted_blade(mb, "silver", "steel", x0=-0.16, x1=0.90 + tier * 0.03,
                           base_w=0.040, mid_w=0.028, thickness=0.020,
                           fuller_len=0.50, diamond_only=True,
                           curve_fn=lambda t, ss=s, gg=gap: ss * (gg + 0.018 * math.sin(t * math.pi)))
    # Glowing core blade hovering between the split halves
    mb.gem("glow_cyan", (0.28, 0.0, 0.0), 0.42, 0.014, 0.026, sides=6)

    # Orbiting floating mini-blades multiplying with tier!
    n_sat = 2 + tier * 2
    for i in range(n_sat):
        ang = (2.0 * math.pi * i) / n_sat
        sx = 0.08 + (i % 3) * 0.24
        sz = math.cos(ang) * (0.14 + tier * 0.014)
        sy = math.sin(ang) * 0.045
        mb.gem("silver" if i % 2 == 0 else "glow_cyan", (sx, sy, sz), 0.14, 0.014, 0.028, sides=4)
    return mb


def build_worldtree(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    # Organic gnarled trunk blade evolving into lush blooming Yggdrasil!
    pts, rads = [], []
    segs = 14
    x1 = 0.86 + tier * 0.03
    for i in range(segs + 1):
        t = i / segs
        x = -0.56 + t * (x1 + 0.56)
        wiggle = (0.045 if tier >= 3 else 0.032) * math.sin(t * math.pi * 2.4)
        pts.append((x, 0.018 * math.cos(t * math.pi * 3.0), wiggle))
        base_r = 0.034 + tier * 0.005
        r = base_r * (1.28 if 0.22 < t < 0.34 else 1.0) * (1.0 - 0.52 * max(0.0, (t - 0.35) / 0.65))
        rads.append((r, r * 0.88))
    mb.tube("dark_wood" if tier < 5 else "wood", pts, rads, sides=10, smooth=True)

    # Gnarled root pommel
    for a in (-0.8, 0.0, 0.8):
        rpts = [(-0.52, 0.0, 0.0), (-0.60, math.sin(a) * 0.05, math.cos(a) * 0.06), (-0.66, math.sin(a) * 0.07, math.cos(a) * 0.10)]
        mb.tube("dark_wood", rpts, [(0.024, 0.020), (0.016, 0.014), (0.006, 0.006)], sides=7, smooth=True)

    # Sprouting branches, layered leaf foliage clusters & glowing life buds scaling with tier
    n_branches = 1 + tier
    for i in range(n_branches):
        t = 0.24 + (i / max(1, n_branches)) * 0.56
        idx = min(segs, int(t * segs))
        bp = pts[idx]
        side = -1.0 if i % 2 == 0 else 1.0
        blen = 0.16 + tier * 0.018
        mid_b = (bp[0] + blen * 0.48, bp[1] + 0.018 * side, bp[2] + side * blen * 0.52)
        end_b = (bp[0] + blen * 0.96, bp[1] + 0.026 * side, bp[2] + side * blen * 0.88)
        mb.tube("wood", [bp, mid_b, end_b], [(0.024, 0.020), (0.014, 0.012), (0.005, 0.005)], sides=6, smooth=True)
        # Secondary fork twig
        fork_end = (mid_b[0] + blen * 0.36, mid_b[1] - 0.02 * side, mid_b[2] + side * blen * 0.32)
        mb.tube("wood", [mid_b, fork_end], [(0.012, 0.010), (0.004, 0.004)], sides=5, smooth=True)
        # Overlapping flattened foliage sprays (never lollipop balls!)
        if tier >= 2:
            mb.sphere("green", end_b, 0.088 + tier * 0.008, 0.038, 0.068 + tier * 0.006, segs=7, rings=4)
            mb.sphere("green", fork_end, 0.066 + tier * 0.005, 0.030, 0.052 + tier * 0.005, segs=6, rings=3)
        if tier >= 4:
            mb.gem("glow_emerald" if i % 2 == 0 else "glow_gold",
                   v_add(end_b, (0.02, 0.028, 0.0)), 0.026, 0.020, 0.026, sides=6)
    if tier >= 6:  # World Tree Yggdrasil lush layered crown canopy + golden rune ring!
        tip = pts[-1]
        for dx, dz, sx, sy, sz in [
            (-0.08, 0.0, 0.17, 0.065, 0.21),
            (0.06, 0.09, 0.14, 0.055, 0.15),
            (0.06, -0.09, 0.14, 0.055, 0.15),
            (0.14, 0.0, 0.13, 0.050, 0.14),
        ]:
            mb.sphere("green", (tip[0] + dx, tip[1], tip[2] + dz), sx, sy, sz, segs=8, rings=4)
        mb.gem("glow_emerald", v_add(tip, (-0.02, 0.052, 0.0)), 0.072, 0.052, 0.072, sides=8)
        mb.torus_yz("gold", (-0.18, 0.0, 0.0), 0.18, 0.015, maj_segs=20, min_segs=6)
        mb.gem("glow_gold", (-0.18, 0.048, 0.0), 0.042, 0.030, 0.042, sides=6)
    return mb


def build_fishblade(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    add_pommel(mb, "bone", "orb", x=-0.55, r=0.046, mat_gem="teal" if tier >= 3 else None)
    add_lathed_grip(mb, "grip", "brass", x0=-0.49, x1=-0.22, r_base=0.029, ribs=5)

    if form_id == "coral_altar_blade":
        # Showcase sculpted Coral Altar Blade: gilded shell guard + carved reef branches + pearl core!
        add_crossguard(mb, "gold", "winged", x=-0.20, span=0.25, thick=0.050, mat_accent="teal")
        add_sculpted_blade(mb, "ivory", "teal", x0=-0.18, x1=0.98, base_w=0.095, mid_w=0.072,
                           thickness=0.028, fuller_len=0.68, curve_fn=lambda t: 0.04 * math.sin(t * math.pi))
        for i in range(6):
            side = -1.0 if i % 2 == 0 else 1.0
            bx = -0.02 + i * 0.14
            stem_mid = (bx + 0.04, 0.015, side * 0.12)
            tip_a = (bx + 0.11, 0.025, side * 0.19)
            tip_b = (bx - 0.01, 0.018, side * 0.175)
            mb.tube("coral", [(bx, 0.0, side * 0.055), stem_mid, tip_a],
                    [(0.024, 0.018), (0.015, 0.012), (0.004, 0.004)], sides=6, smooth=True)
            mb.tube("coral", [stem_mid, tip_b],
                    [(0.013, 0.010), (0.004, 0.004)], sides=5, smooth=True)
        mb.sphere("glow_cyan", (-0.18, 0.045, 0.0), 0.042, 0.040, 0.042, segs=10, rings=6)
    elif form_id in ("frozen_tuna", "fish_skewer", "grilled_fish_skewer"):
        add_crossguard(mb, "bone", "straight", x=-0.20, span=0.14, thick=0.036)
        # Sculpted plump tuna/fish body lofted along X
        mat_body = "fish" if form_id != "grilled_fish_skewer" else "rust"
        add_sculpted_blade(mb, mat_body, "ivory", x0=-0.18, x1=0.88,
                           base_w=0.045, mid_w=0.12, thickness=0.055, fuller_len=0.35,
                           width_fn=lambda t: 0.035 + 0.105 * math.sin(min(1.0, t * 1.15) * math.pi) ** 0.8)
        # Dorsal & tail fins
        mb.box("teal" if form_id == "frozen_tuna" else "bone", (0.28, 0.0, 0.135), (0.24, 0.018, 0.085), ry=-0.28, bevel=0.005)
        for s in (-1.0, 1.0):
            mb.box("teal" if form_id == "frozen_tuna" else "bone", (0.88, 0.0, s * 0.085), (0.14, 0.016, 0.11), ry=s * 0.55, bevel=0.005)
    elif form_id == "pufferfish_mace":
        add_crossguard(mb, "gold", "straight", x=-0.20, span=0.16, thick=0.040)
        mb.lathe_x("wood", [(-0.20, 0.028), (0.48, 0.026)], sides=10, smooth=True)
        mb.sphere("fish", (0.64, 0.0, 0.0), 0.19, 0.17, 0.19, segs=12, rings=8)
        for a in range(12):
            ang = 2.0 * math.pi * a / 12
            mb.gem("ivory", (0.64 + math.cos(ang) * 0.21, 0.0, math.sin(ang) * 0.21), 0.045, 0.022, 0.022, sides=6)
    elif form_id == "kraken_tentacle":
        add_crossguard(mb, "teal", "horned", x=-0.20, span=0.22, thick=0.048, mat_accent="coral")
        pts, rads = [], []
        for i in range(16):
            t = i / 15.0
            x = -0.18 + t * 1.18
            z = 0.14 * math.sin(t * math.pi * 2.2)
            y = 0.04 * math.cos(t * math.pi * 1.8)
            pts.append((x, y, z))
            r = 0.085 * ((1.0 - t) ** 0.72) + 0.010
            rads.append((r, r * 0.85))
        mb.tube("teal", pts, rads, sides=10, smooth=True)
        for i in range(2, 13, 2):
            p = pts[i]
            mb.sphere("coral", (p[0], p[1] + rads[i][1] * 0.82, p[2]), 0.022, 0.016, 0.022, segs=7, rings=4)
    else:
        add_crossguard(mb, "coral" if tier >= 6 else "teal", "swept", x=-0.20, span=0.20 + tier * 0.01, thick=0.044, mat_accent="ivory")
        mat_b = "ivory" if tier >= 8 else ("fish" if tier % 2 == 0 else "teal")
        add_sculpted_blade(mb, mat_b, "glow_cyan" if tier >= 8 else "coral",
                           x0=-0.18, x1=0.88 + tier * 0.02, base_w=0.075 + tier * 0.006,
                           mid_w=0.068 + tier * 0.004, thickness=0.024 + tier * 0.002,
                           fuller_len=0.60, curve_fn=lambda t: 0.065 * math.sin(t * math.pi * 0.9))
        if tier >= 7:
            for i in range(4):
                mb.gem("ivory", (0.12 + i * 0.20, 0.0, -0.095), 0.036, 0.018, 0.048, sides=6)
    return mb


def build_funerary(form_id: str, tier: int) -> MeshBuilder:
    mb = MeshBuilder(form_id)
    if form_id == "rusty_coffin_nail":
        # Big square forged nail head + tapered spike
        mb.box("rust", (-0.50, 0.0, 0.0), (0.075, 0.095, 0.14), bevel=0.012)
        add_sculpted_blade(mb, "rust", "dark_iron", x0=-0.46, x1=0.86, base_w=0.052, mid_w=0.034,
                           thickness=0.030, fuller_len=0.0, diamond_only=True)
    elif form_id == "gravekeepers_scythe":
        # Long dark wooden shaft + sweeping curved crescent scythe blade + lantern charm!
        add_pommel(mb, "iron", "ring", x=-0.62, r=0.046)
        mb.tube("dark_wood", [(-0.58, 0.0, 0.0), (0.10, 0.0, 0.0), (0.82, 0.0, 0.0)],
                [(0.026, 0.026), (0.028, 0.028), (0.030, 0.030)], sides=10, smooth=True)
        mb.box("brass", (0.76, 0.0, 0.0), (0.14, 0.068, 0.088), bevel=0.012)
        # Curved crescent blade sweeping sharply sideways (-Z)
        rings, ctrs = [], []
        for i in range(13):
            t = i / 12.0
            cx = 0.78 - 0.18 * math.sin(t * math.pi * 0.65)
            cz = -0.02 - 0.56 * t
            w = 0.082 * ((1.0 - t) ** 0.58)
            th = 0.016 * (1.0 - 0.6 * t)
            ring = [
                (cx + w, 0.0, cz), (cx, th, cz),
                (cx - w, 0.0, cz), (cx, -th, cz),
            ]
            rings.append(ring)
            ctrs.append((cx, 0.0, cz))
        mb.loft_profiles("silver", rings, ctrs, cap_start=True, cap_end=True, smooth=False)
        # Hanging lantern attached to shaft by a curved brass bracket & iron cage
        mb.tube("brass", [(0.68, 0.0, 0.025), (0.66, 0.0, 0.095), (0.64, 0.0, 0.135)],
                [(0.011, 0.011), (0.010, 0.010), (0.009, 0.009)], sides=6, smooth=True)
        mb.box("dark_iron", (0.64, 0.0, 0.125), (0.072, 0.068, 0.018))
        mb.box("dark_iron", (0.64, 0.0, 0.215), (0.072, 0.068, 0.018))
        mb.gem("glow_soul", (0.64, 0.0, 0.170), 0.036, 0.032, 0.042, sides=6)
    elif form_id == "key_to_the_underworld":
        # Ornate oversized gothic skeleton key with glowing soul core!
        mb.torus_xy("gold", (-0.42, 0.0, 0.0), 0.18, 0.032, maj_segs=24, min_segs=8)
        mb.torus_xy("dark_iron", (-0.42, 0.0, 0.0), 0.12, 0.016, maj_segs=18, min_segs=6)
        mb.gem("glow_soul", (-0.42, 0.0, 0.0), 0.075, 0.048, 0.075, sides=8)
        add_crossguard(mb, "gold", "swept", x=-0.18, span=0.22, thick=0.048, mat_accent="glow_soul")
        mb.lathe_x("dark_iron", [(-0.20, 0.042), (0.86, 0.034), (0.98, 0.008)], sides=10, smooth=True)
        # Ornate key bit teeth
        mb.box("gold", (0.68, 0.0, -0.15), (0.28, 0.036, 0.24), bevel=0.008)
        mb.box("dark_iron", (0.62, 0.0, -0.26), (0.06, 0.042, 0.09), bevel=0.006)
        mb.box("dark_iron", (0.76, 0.0, -0.26), (0.07, 0.042, 0.11), bevel=0.006)
        mb.gem("glow_soul", (0.68, 0.025, -0.15), 0.042, 0.022, 0.042, sides=6)
        mb.gem("glow_soul", (0.68, -0.025, -0.15), 0.042, 0.022, 0.042, sides=6)
    elif form_id in ("broken_tombstone_greatsword", "coffin_lid_greatsword", "uprooted_grave", "graveyard_of_the_dead"):
        add_pommel(mb, "dark_iron", "wheel", x=-0.58, r=0.052)
        add_lathed_grip(mb, "grip", "iron", x0=-0.52, x1=-0.22, r_base=0.034, ribs=5)
        add_crossguard(mb, "dark_iron", "bastion", x=-0.20, span=0.24, thick=0.054, mat_accent="brass")
        bw = 0.145 if tier >= 4 else 0.125
        mat_b = "stone" if "grave" in form_id or "tomb" in form_id else "dark_wood"
        add_sculpted_blade(mb, mat_b, "dark_iron", x0=-0.18, x1=0.96, base_w=bw, mid_w=bw * 0.88,
                           thickness=0.042, fuller_len=0.58)
        # Carved stone cross emblem
        mb.box("gold" if tier >= 8 else "brass", (0.28, 0.046, 0.0), (0.36, 0.018, 0.048), bevel=0.004)
        mb.box("gold" if tier >= 8 else "brass", (0.34, 0.046, 0.0), (0.048, 0.018, 0.20), bevel=0.004)
        if tier >= 6:
            mb.gem("glow_soul", (0.34, 0.058, 0.0), 0.038, 0.020, 0.038, sides=6)
    else:
        add_pommel(mb, "brass", "orb", x=-0.56, r=0.050, mat_gem="glow_soul")
        add_lathed_grip(mb, "grip", "brass", x0=-0.50, x1=-0.22, r_base=0.031, ribs=6)
        add_crossguard(mb, "dark_iron", "swept", x=-0.20, span=0.20, thick=0.046, mat_accent="glow_soul")
        add_sculpted_blade(mb, "dark_iron" if tier < 5 else "iron", "glow_soul",
                           x0=-0.18, x1=0.92, base_w=0.082, mid_w=0.068, thickness=0.026, fuller_len=0.64)
        if form_id == "bell_that_wakes_the_dead":
            mb.lathe_x("brass", [(0.42, 0.02), (0.48, 0.08), (0.64, 0.14)], sides=12, smooth=True)
            mb.sphere("glow_soul", (0.64, 0.0, 0.0), 0.05, 0.05, 0.05, segs=8, rings=4)
        elif form_id == "torch_of_wandering_souls":
            mb.gem("glow_soul", (0.86, 0.0, 0.0), 0.16, 0.09, 0.11, sides=8)
    return mb


def build_sword(form_id: str, family: str, grade_min: int) -> MeshBuilder:
    tier_map = {15: 1, 18: 2, 21: 3, 24: 4, 27: 5, 30: 6}
    tier = tier_map.get(grade_min, max(0, grade_min // 3))
    if family == "Basic":
        return build_basic(form_id, tier)
    if family.startswith("Lane"):
        return build_lane(form_id, family, grade_min)
    if family == "Citadel":
        return build_citadel(form_id, tier)
    if family == "Holy":
        return build_holy(form_id, tier)
    if family == "Sawblade":
        return build_sawblade(form_id, tier)
    if family == "Dragonfang":
        return build_dragonfang(form_id, tier)
    if family == "Runeblade":
        return build_runeblade(form_id, tier)
    if family == "Splitblade":
        return build_splitblade(form_id, tier)
    if family == "WorldTree":
        return build_worldtree(form_id, tier)
    if family == "Fishblade":
        return build_fishblade(form_id, tier)
    if family == "Funerary":
        return build_funerary(form_id, tier)
    return build_basic(form_id, tier)


def model_meta(guid: str) -> str:
    return f"""fileFormatVersion: 2
guid: {guid}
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
    importPhysicalCameras: 1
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
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 1
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 2
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def parse_sword_forms() -> list[tuple[str, int, str]]:
    text = SWORD_FORMS_CS.read_text(encoding="utf-8")
    pat = re.compile(
        r'new SwordFormDef\("([^"]+)",\s*"[^"]*",\s*"[^"]*",\s*(\d+),\s*\d+,\s*SwordFamily\.(\w+),'
    )
    forms = [(m.group(1), int(m.group(2)), m.group(3)) for m in pat.finditer(text)]
    assert len(forms) == 78, f"Expected 78 SwordForms, found {len(forms)}"
    return forms


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    # Remove any old files in OUT_DIR
    existing_guids = set()
    for meta in UNITY_ASSETS.rglob("*.meta"):
        if OUT_DIR in meta.parents:
            continue
        gm = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", meta.read_text(encoding="utf-8", errors="ignore"), re.M)
        if gm:
            existing_guids.add(gm.group(1))

    forms = parse_sword_forms()
    tot_bytes = 0
    tri_counts = []
    for fid, g_min, fam in forms:
        mb = build_sword(fid, fam, g_min)
        obj_path = OUT_DIR / f"{fid}.obj"
        mb.write_obj(obj_path)
        tot_bytes += obj_path.stat().st_size
        tri_counts.append(mb.tri_count())

        meta_path = Path(str(obj_path) + ".meta")
        if not meta_path.exists():
            guid = hashlib.md5(f"ForgeTax/Resources/Models/Swords/{fid}.obj".encode("utf-8")).hexdigest()
            assert guid not in existing_guids, f"GUID collision for {fid}: {guid}"
            existing_guids.add(guid)
            meta_path.write_text(model_meta(guid), encoding="utf-8")

    tri_counts.sort()
    print(f"Generated {len(forms)} sculpted 3D swords in {OUT_DIR}")
    print(f"Total OBJ size: {tot_bytes / (1024 * 1024):.2f} MB (avg {tot_bytes / len(forms) / 1024:.1f} KB/sword)")
    print(f"Triangles min/med/max: {tri_counts[0]} / {tri_counts[len(tri_counts)//2]} / {tri_counts[-1]}")


if __name__ == "__main__":
    main()
