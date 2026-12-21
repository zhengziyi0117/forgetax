#!/usr/bin/env python3
"""Generate Assets/_Project/Models/DragonClaw.obj: a continuous lofted, faceted dark-medieval
reptilian dragon forepaw (forearm + wrist + arched palm + 4 continuous tapered fingers + 4 curved talons).

Local frame matches DragonClawRig: +Z points back into the dragon cage, -Z toward the player/altar, +Y up.
Groups: 'hide' (scales) and 'talons'. Flat-shaded (per-face normals) for a faceted medieval look.
"""
import math, os

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity-project", "Assets", "_Project", "Models", "DragonClaw.obj")

V, F = [], []  # F: (group, [vertex indices])

def add_v(p):
    V.append(p); return len(V)

def norm(a):
    l = math.sqrt(sum(c * c for c in a)) or 1.0
    return tuple(c / l for c in a)

def sub(a, b): return tuple(x - y for x, y in zip(a, b))
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def dot(a, b): return sum(x*y for x, y in zip(a, b))

def frame(tangent):
    t = norm(tangent)
    up = (0, 1, 0) if abs(t[1]) < 0.95 else (0, 0, 1)
    side = norm(cross(up, t))
    n = norm(cross(t, side))
    return side, n

def loft(group, centers, radii, sides=8, phase=math.pi / 8, caps=(True, True), ridge=0.0):
    """Loft elliptical/faceted rings. radii: list of (rx, ry). ridge>0 raises the dorsal (+n) vertices."""
    rings = []
    npts = len(centers)
    for i, c in enumerate(centers):
        if i == 0: tg = sub(centers[1], centers[0])
        elif i == npts - 1: tg = sub(centers[-1], centers[-2])
        else: tg = sub(centers[i + 1], centers[i - 1])
        side, n = frame(tg)
        rx, ry = radii[i]
        ring = []
        for k in range(sides):
            a = phase + 2 * math.pi * k / sides
            cx, sy = math.cos(a), math.sin(a)
            lift = ridge * max(0.0, sy) ** 3
            p = tuple(c[d] + side[d] * cx * rx + n[d] * (sy * ry + lift) for d in range(3))
            ring.append(p)
        rings.append(ring)
    for i in range(npts - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            quad = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            # orient outward: compare face normal with vector from ring centre
            fn = cross(sub(quad[1], quad[0]), sub(quad[2], quad[0]))
            out = sub(quad[0], centers[i])
            idx = [add_v(p) for p in (quad if dot(fn, out) >= 0 else quad[::-1])]
            F.append((group, [idx[0], idx[1], idx[2]]))
            F.append((group, [idx[0], idx[2], idx[3]]))
    for do, ring, c, flip in ((caps[0], rings[0], centers[0], True), (caps[1], rings[-1], centers[-1], False)):
        if not do: continue
        ci = add_v(c)
        for k in range(sides):
            a, b = ring[k], ring[(k + 1) % sides]
            tri = [ci, add_v(a), add_v(b)]
            F.append((group, tri[::-1] if flip else tri))

def lerp(a, b, t): return tuple(x + (y - x) * t for x, y in zip(a, b))

def smooth(t): return t * t * (3 - 2 * t)

# ---------------- Forearm + wrist (extends back through the bars into the cage) ----------------
fa_pts = [(0.0, 0.22, 1.70), (0.0, 0.19, 1.30), (0.0, 0.145, 0.92), (0.0, 0.10, 0.58), (0.0, 0.065, 0.30), (0.0, 0.045, 0.12)]
fa_rad = [(0.215, 0.19), (0.205, 0.18), (0.19, 0.165), (0.17, 0.145), (0.15, 0.125), (0.14, 0.11)]
loft("hide", fa_pts, fa_rad, sides=10, ridge=0.035)

# ---------------- Palm: broad, slightly arched, widening toward the knuckles ----------------
palm_pts = [(0.0, 0.045, 0.14), (0.0, 0.035, -0.02), (0.0, 0.02, -0.16), (0.0, 0.0, -0.28)]
palm_rad = [(0.145, 0.105), (0.20, 0.10), (0.245, 0.09), (0.25, 0.075)]
loft("hide", palm_pts, palm_rad, sides=10, ridge=0.02)

# Dorsal scale plates on the back of the palm (low, angular, faceted wedges - not spheres)
for k, x in enumerate((-0.15, -0.05, 0.05, 0.15)):
    base_y = 0.085
    z0 = -0.20
    V0 = len(V)
    pts = [
        (x - 0.04, base_y - 0.01, z0 + 0.07), (x + 0.04, base_y - 0.01, z0 + 0.07),
        (x + 0.035, base_y - 0.01, z0 - 0.05), (x - 0.035, base_y - 0.01, z0 - 0.05),
        (x, base_y + 0.035, z0 + 0.0),
    ]
    ids = [add_v(p) for p in pts]
    for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)):
        F.append(("hide", [ids[a], ids[4], ids[b]]))

# ---------------- 4 continuous tapered fingers ----------------
fingers = [
    # x_base, yaw_deg, length, base radius, tip radius, curl
    (-0.175, -24.0, 0.40, 0.058, 0.030, 1.00),
    (-0.060, -8.0, 0.50, 0.064, 0.032, 0.95),
    (0.060, 8.0, 0.49, 0.064, 0.032, 0.95),
    (0.175, 24.0, 0.39, 0.058, 0.030, 1.00),
]
RINGS = 10
tips = []
for fi, (xb, yaw, L, r0, r1, curl) in enumerate(fingers):
    yaw_r = math.radians(yaw)
    centers, radii = [], []
    start = (xb, -0.005, -0.25)
    for i in range(RINGS):
        t = i / (RINGS - 1)
        # forward (-Z) travel with gentle downward arc; arc steepens toward the tip (predatory grasp)
        fwd = L * t
        drop = curl * (0.05 * t + 0.20 * t * t * t) * L / 0.5
        spread = math.sin(yaw_r) * fwd * 0.55
        c = (start[0] + spread, start[1] - drop, start[2] - math.cos(yaw_r) * fwd)
        centers.append(c)
        # subtle knuckle swellings along the continuous loft (low amplitude, no balls)
        swell = 1.0 + 0.07 * math.cos(t * math.pi * 4.0) * (1.0 - t)
        r = (r0 + (r1 - r0) * smooth(t)) * swell
        radii.append((r, r * 0.86))
    loft("hide", centers, radii, sides=8, caps=(True, False), ridge=0.006)
    # tangent at tip
    tg = norm(sub(centers[-1], centers[-2]))
    tips.append((centers[-1], tg, radii[-1][0], yaw_r, fi))

# ---------------- 4 curved faceted talons emerging seamlessly from fingertips ----------------
for tip, tg, rtip, yaw_r, fi in tips:
    N = 8
    tlen = 0.26 if fi in (1, 2) else 0.22
    # start slightly inside the fingertip so the talon emerges seamlessly
    base = tuple(tip[d] - tg[d] * 0.015 for d in range(3))
    centers, radii = [], []
    side, n = frame(tg)
    bend_total = math.radians(58)
    rad = tlen / bend_total
    for i in range(N):
        t = i / (N - 1)
        ang = bend_total * t
        # arc in the plane spanned by tg and -Y-ish n
        along = rad * math.sin(ang)
        down = rad * (1 - math.cos(ang))
        c = tuple(base[d] + tg[d] * along - n[d] * down for d in range(3))
        centers.append(c)
        r = rtip * 0.95 * (1 - t) ** 0.9 + 0.002
        radii.append((r * 0.72, r))  # laterally compressed -> blade-like faceted talon
    loft("talons", centers, radii, sides=6, phase=0.0, caps=(True, True))

with open(OUT, "w") as f:
    f.write("# DragonClaw.obj - generated by tools/generate_dragon_claw.py (continuous lofted faceted dragon forepaw)\n")
    f.write("o DragonClaw\n")
    for p in V:
        f.write("v %.5f %.5f %.5f\n" % p)
    cur = None
    for g, idx in F:
        if g != cur:
            f.write("g %s\nusemtl %s\n" % (g, g)); cur = g
        f.write("f %d %d %d\n" % tuple(idx))
print("wrote", os.path.normpath(OUT), "verts", len(V), "tris", len(F))
