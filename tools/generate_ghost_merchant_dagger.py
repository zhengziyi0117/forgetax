#!/usr/bin/env python3
"""Procedural dark, single-edged ghost-merchant short knife (ref_05_ghost_merchant.jpg).
Keeps the existing asset paths and Unity .meta files/GUIDs.
"""
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "unity-project/Assets/_Project/Resources/Models/Relics/Ghost"

MATERIALS = {
    "merchant_knife_blade": (0.110, 0.190, 0.155),
    "merchant_knife_edge":  (0.180, 0.255, 0.260),
    "merchant_knife_guard": (0.100, 0.150, 0.130),
    "merchant_knife_grip":  (0.065, 0.060, 0.052),
    "merchant_knife_wrap":  (0.105, 0.140, 0.115),
}

parts = {}

def sub(a, b): return tuple(a[i] - b[i] for i in range(3))
def cross(a, b):
    return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def dot(a, b): return sum(a[i]*b[i] for i in range(3))
def avg(ps): return tuple(sum(p[i] for p in ps)/len(ps) for i in range(3))

def tri(part, mat, a, b, c, inside):
    n = cross(sub(b, a), sub(c, a))
    length = math.sqrt(dot(n, n))
    if length < 1e-12:
        return
    if dot(n, sub(avg([a, b, c]), inside)) < 0:
        b, c = c, b
        n = tuple(-v for v in n)
    parts.setdefault(part, []).append((mat, (a, b, c), tuple(v/length for v in n)))

def loft(part, sections, mat, edge_mat=None, edge_indices=()):
    """Connect closed cross-sections; orient each face away from its local segment center."""
    for s0, s1 in zip(sections, sections[1:]):
        inside = avg(s0 + s1)
        count = len(s0)
        for j in range(count):
            k = (j + 1) % count
            m = edge_mat if edge_mat and j in edge_indices else mat
            tri(part, m, s0[j], s0[k], s1[k], inside)
            tri(part, m, s0[j], s1[k], s1[j], inside)
    for idx, neighbor in ((0, 1), (-1, -2)):
        ring = sections[idx]
        center = avg(ring)
        inside = avg(sections[neighbor])
        # Degenerate tip rings need no cap.
        for j in range(len(ring)):
            tri(part, mat, center, ring[j], ring[(j+1) % len(ring)], inside)

def box(part, mat, y0, y1, w0, w1, d0, d1, cx=0.0):
    def ring(y, w, d):
        x, z = w/2, d/2
        c = min(x, z) * 0.35
        return [
            (cx-x+c, y, -z), (cx+x-c, y, -z),
            (cx+x, y, -z+c), (cx+x, y, z-c),
            (cx+x-c, y, z), (cx-x+c, y, z),
            (cx-x, y, z-c), (cx-x, y, -z+c),
        ]
    loft(part, [ring(y0, w0, d0), ring(y1, w1, d1)], mat)

def build():
    # Pommel at y=-0.25, tip at y=+0.25. Total length 0.50 m.
    # Spine is on +X; the single sharpened edge is on -X.
    sections = []
    ts = sorted(set([i/24 for i in range(25)] + [0.43, 0.455, 0.465, 0.485, 0.50, 0.78, 0.81]))
    for t in ts:
        y = -0.085 + 0.335*t
        curve = -0.030 * t*t
        spine = 0.043 + curve
        edge = -0.050 + curve - 0.008*math.sin(math.pi*t)

        # Small worn notch on the cutting edge, as in the reference.
        if 0.43 <= t <= 0.50:
            edge += 0.009 * (1.0 - abs(t-0.465)/0.035)

        if t > 0.78:
            u = (t-0.78)/0.22
            # Clip the spine only near the tip.
            spine = spine + (-0.024-spine) * (u ** 1.15)
        if t > 0.62:
            u = (t-0.62)/0.38
            target = -0.024
            edge = edge + (target-edge) * (u ** 1.65)

        if t >= 1.0:
            sections.append([(-0.024, 0.25, 0.0)] * 8)
            continue

        # Avoid crossing profiles near the tip.
        if edge > spine - 0.001:
            edge = spine - 0.001

        width = spine-edge
        thick = 0.0125 * (1.0 - 0.65*t*t)
        bevel = edge + min(0.018, width*0.30)
        # Counter-clockwise order when viewed along an axis doesn't matter:
        # every triangle is oriented outward below.
        sections.append([
            (edge, y, 0.0),
            (bevel, y, thick*0.72),
            (spine-width*0.12, y, thick),
            (spine, y, thick*0.55),
            (spine, y, -thick*0.55),
            (spine-width*0.12, y, -thick),
            (bevel, y, -thick*0.72),
            (edge, y, 0.0),
        ])
    # Remove the duplicate edge vertex consistently.
    sections = [s[:7] for s in sections]
    loft("ghost_dagger_blade", sections, "merchant_knife_blade",
         "merchant_knife_edge", edge_indices=(0, 6))

    # Distinct, short rectangular crossguard with chamfered ends.
    loft("ghost_dagger_guard", [
        [(-0.077,-0.099,-0.017),(0.077,-0.099,-0.017),(0.077,-0.099,0.017),(-0.077,-0.099,0.017)],
        [(-0.080,-0.096,-0.022),(0.080,-0.096,-0.022),(0.080,-0.096,0.022),(-0.080,-0.096,0.022)],
        [(-0.080,-0.083,-0.022),(0.080,-0.083,-0.022),(0.080,-0.083,0.022),(-0.080,-0.083,0.022)],
        [(-0.077,-0.080,-0.017),(0.077,-0.080,-0.017),(0.077,-0.080,0.017),(-0.077,-0.080,0.017)],
    ], "merchant_knife_guard")

    # Dark grip core with seven raised, diagonal binding bands.
    def grip_ring(y, rx, rz=None, slant=0.0):
        if rz is None:
            rz = rx * 0.78
        ring = []
        for j in range(12):
            a = 2 * math.pi * j / 12
            ring.append((math.cos(a) * rx, y + slant * math.cos(a), math.sin(a) * rz))
        return ring

    loft("ghost_dagger_grip", [
        grip_ring(-0.211, 0.0185),
        grip_ring(-0.153, 0.0195),
        grip_ring(-0.096, 0.0195),
    ], "merchant_knife_grip")

    for i in range(7):
        y = -0.201 + i * 0.0155
        slant = 0.0035
        loft("ghost_dagger_grip", [
            grip_ring(y - 0.0040, 0.0190, slant=slant),
            grip_ring(y - 0.0030, 0.0225, slant=slant),
            grip_ring(y + 0.0030, 0.0225, slant=slant),
            grip_ring(y + 0.0040, 0.0190, slant=slant),
        ], "merchant_knife_wrap")

    # Distinct square-faced pommel block, wider than the wrapped grip.
    x, z = 0.0235, 0.0210
    def square(y):
        return [(-x, y, -z), (x, y, -z), (x, y, z), (-x, y, z)]
    loft("ghost_dagger_pommel", [square(-0.250), square(-0.203)], "merchant_knife_guard")

def write():
    lines = [
        "# ForgeTax procedural asset: ghost_merchant_dagger",
        "mtllib ghost_merchant_dagger.mtl",
    ]
    index = 1
    for name, faces in parts.items():
        lines.append(f"o {name}")
        current = None
        for mat, vertices, normal in faces:
            if mat != current:
                lines.append(f"usemtl {mat}")
                current = mat
            for v in vertices:
                lines.append("v %.6f %.6f %.6f" % v)
                lines.append("vt %.6f %.6f" % (v[0]*2+0.5, v[1]*2+0.5))
                lines.append("vn %.6f %.6f %.6f" % normal)
            lines.append("f " + " ".join(f"{i}/{i}/{i}" for i in range(index, index+3)))
            index += 3
    (OUT/"ghost_merchant_dagger.obj").write_text("\n".join(lines)+"\n", encoding="utf-8")

    mtl = ["# ForgeTax dark metal materials: ghost merchant dagger", ""]
    for name, color in MATERIALS.items():
        spec = 0.08 if "grip" in name else 0.32
        mtl += [
            f"newmtl {name}",
            "Kd %.3f %.3f %.3f" % color,
            "Ka 0.03 0.03 0.03",
            f"Ks {spec:.2f} {spec:.2f} {spec:.2f}",
            "Ns 24.0",
            "illum 2",
            "",
        ]
    (OUT/"ghost_merchant_dagger.mtl").write_text("\n".join(mtl), encoding="utf-8")
    print("Generated", index-1, "vertices;", (index-1)//3, "triangles")

if __name__ == "__main__":
    build()
    write()
