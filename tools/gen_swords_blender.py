#!/usr/bin/env python3
"""Rebuild all 78 ForgeTax sword OBJs in Blender (multi-material, form-specific)."""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix, Euler

OUT = "/workspace/tiejiang-zaojianpu/unity-project/Assets/_Project/Models/Swords"
os.makedirs(OUT, exist_ok=True)

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
for b in list(bpy.data.meshes): bpy.data.meshes.remove(b)
for b in list(bpy.data.materials): bpy.data.materials.remove(b)

MATS = {}
def mat(name, color, metal=0.0, rough=0.5, emit=0.0):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    if "Metallic" in bsdf.inputs: bsdf.inputs["Metallic"].default_value = metal
    if "Roughness" in bsdf.inputs: bsdf.inputs["Roughness"].default_value = rough
    if emit > 0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emit
        elif "Emission" in bsdf.inputs:
            bsdf.inputs["Emission"].default_value = (*[c*emit for c in color], 1.0)
    MATS[name] = m
    return m

mat("iron", (0.42, 0.45, 0.50), 0.78, 0.40)
mat("steel", (0.70, 0.74, 0.80), 0.82, 0.28)
mat("dark_iron", (0.16, 0.17, 0.20), 0.72, 0.48)
mat("rust", (0.55, 0.28, 0.14), 0.55, 0.58)
mat("blade", (0.78, 0.82, 0.88), 0.88, 0.22)
mat("silver", (0.88, 0.90, 0.96), 0.92, 0.16)
mat("wood", (0.45, 0.30, 0.15), 0.0, 0.85)
mat("oak", (0.58, 0.42, 0.24), 0.0, 0.78)
mat("dark_wood", (0.22, 0.14, 0.08), 0.0, 0.9)
mat("grip", (0.28, 0.17, 0.10), 0.0, 0.75)
mat("wrap_red", (0.55, 0.12, 0.10), 0.0, 0.7)
mat("brass", (0.78, 0.58, 0.18), 0.88, 0.3)
mat("gold", (0.95, 0.76, 0.22), 0.95, 0.2)
mat("stone", (0.50, 0.50, 0.52), 0.05, 0.9)
mat("coral", (0.88, 0.20, 0.28), 0.05, 0.55)
mat("ivory", (0.93, 0.89, 0.80), 0.05, 0.42)
mat("teal", (0.12, 0.48, 0.55), 0.45, 0.32)
mat("cyan", (0.25, 0.90, 0.98), 0.2, 0.28, emit=0.5)
mat("green", (0.22, 0.52, 0.20), 0.0, 0.7)
mat("kelp", (0.16, 0.40, 0.16), 0.0, 0.78)
mat("pink", (0.85, 0.42, 0.55), 0.05, 0.5)
mat("fish", (0.42, 0.55, 0.68), 0.4, 0.38)
mat("orange", (0.88, 0.48, 0.12), 0.05, 0.5)
mat("ember", (1.0, 0.32, 0.04), 0.1, 0.35, emit=3.0)
mat("crystal", (0.30, 0.78, 0.98), 0.12, 0.12, emit=0.7)
mat("navy", (0.10, 0.14, 0.32), 0.45, 0.4)
mat("banner_blue", (0.18, 0.32, 0.72), 0.05, 0.6)
mat("roof_red", (0.72, 0.16, 0.10), 0.0, 0.7)
mat("bone", (0.90, 0.86, 0.74), 0.05, 0.55)
mat("yellow", (0.95, 0.78, 0.15), 0.2, 0.4)

class Builder:
    def __init__(self, name):
        self.name = name
        self.mesh = bpy.data.meshes.new(name)
        self.obj = bpy.data.objects.new(name, self.mesh)
        bpy.context.collection.objects.link(self.obj)
        self.bm = bmesh.new()
        self.mat_index = {}
        for m in MATS.values():
            self.obj.data.materials.append(m)
            self.mat_index[m.name] = len(self.obj.data.materials) - 1

    def mi(self, m):
        return self.mat_index[m.name]

    def box(self, cx, cy, cz, sx, sy, sz, material, rot=None):
        # Legacy recipe API uses cy/sy = thickness, cz/sz = width.
        # Blender is Z-up: map thickness->Z, width->Y so export up_axis=Y yields Y=thick, Z=width.
        cy, cz = cz, cy
        sy, sz = sz, sy
        dx, dy, dz = sx * 0.5, sy * 0.5, sz * 0.5
        coords = [
            Vector((cx-dx, cy-dy, cz-dz)), Vector((cx+dx, cy-dy, cz-dz)),
            Vector((cx+dx, cy+dy, cz-dz)), Vector((cx-dx, cy+dy, cz-dz)),
            Vector((cx-dx, cy-dy, cz+dz)), Vector((cx+dx, cy-dy, cz+dz)),
            Vector((cx+dx, cy+dy, cz+dz)), Vector((cx-dx, cy+dy, cz+dz)),
        ]
        if rot:
            R = Euler(rot).to_matrix()
            c = Vector((cx, cy, cz))
            coords = [R @ (v - c) + c for v in coords]
        vs = [self.bm.verts.new(c) for c in coords]
        self.bm.verts.ensure_lookup_table()
        faces_idx = [(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(0,3,7,4)]
        mid = self.mi(material)
        for ids in faces_idx:
            try:
                f = self.bm.faces.new([vs[i] for i in ids])
                f.material_index = mid
            except ValueError:
                pass

    def cyl(self, cx, cy, cz, r, depth, material, axis='X', seg=10):
        # Build cylinder along axis centered at cx,cy,cz
        mid = self.mi(material)
        rings = []
        for end in (-0.5, 0.5):
            ring = []
            for i in range(seg):
                a = 2 * math.pi * i / seg
                x, y, z = r * math.cos(a), r * math.sin(a), end * depth
                if axis == 'X':
                    p = Vector((cz_map := cz, cy, cx))  # placeholder
                    p = Vector((cx + end * depth, cy + r * math.cos(a), cz + r * math.sin(a)))
                elif axis == 'Y':
                    p = Vector((cx + r * math.cos(a), cy + end * depth, cz + r * math.sin(a)))
                else:
                    p = Vector((cx + r * math.cos(a), cy + r * math.sin(a), cz + end * depth))
                ring.append(self.bm.verts.new(p))
            rings.append(ring)
        self.bm.verts.ensure_lookup_table()
        # side faces
        for i in range(seg):
            j = (i + 1) % seg
            try:
                f = self.bm.faces.new([rings[0][i], rings[0][j], rings[1][j], rings[1][i]])
                f.material_index = mid
            except ValueError:
                pass
        # caps
        for ring in rings:
            c = Vector((0,0,0))
            for v in ring: c += v.co
            c /= seg
            cv = self.bm.verts.new(c)
            for i in range(seg):
                j = (i + 1) % seg
                try:
                    f = self.bm.faces.new([cv, ring[i], ring[j]])
                    f.material_index = mid
                except ValueError:
                    pass

    def sphere(self, cx, cy, cz, r, material, seg=8, rings=6):
        mid = self.mi(material)
        # Legacy cy=thick axis, cz=width axis -> Blender Y=width, Z=thick
        cy, cz = cz, cy
        grid = []
        for i in range(rings + 1):
            v = math.pi * i / rings
            row = []
            for j in range(seg):
                u = 2 * math.pi * j / seg
                x = cx + r * math.sin(v) * math.cos(u)
                y = cy + r * math.sin(v) * math.sin(u)
                z = cz + r * math.cos(v)
                row.append(self.bm.verts.new((x, y, z)))
            grid.append(row)
        self.bm.verts.ensure_lookup_table()
        for i in range(rings):
            for j in range(seg):
                j2 = (j + 1) % seg
                try:
                    f = self.bm.faces.new([grid[i][j], grid[i][j2], grid[i+1][j2], grid[i+1][j]])
                    f.material_index = mid
                except ValueError:
                    pass

    def commit(self):
        self.bm.to_mesh(self.mesh)
        self.bm.free()
        self.mesh.update()
        bm2 = bmesh.new()
        bm2.from_mesh(self.mesh)
        bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
        # Soften boxy edges so batch forms read less like voxels
        try:
            edges = [e for e in bm2.edges if not e.is_boundary]
            if edges:
                bmesh.ops.bevel(bm2, geom=edges[: min(len(edges), 4000)], offset=0.006, segments=2, affect='EDGES')
        except Exception:
            pass
        bm2.to_mesh(self.mesh)
        bm2.free()
        for p in self.mesh.polygons:
            p.use_smooth = True
        if hasattr(self.mesh, "use_auto_smooth"):
            self.mesh.use_auto_smooth = True
            self.mesh.auto_smooth_angle = math.radians(40)
        return self.obj

def hilt(b, x_guard=-0.38, guard_w=0.24, guard_t=0.045, grip_len=0.24, grip_r=0.032,
         pommel_s=0.05, gmat=None, grip=None, pmat=None):
    gmat = gmat or MATS["dark_iron"]
    grip = grip or MATS["grip"]
    pmat = pmat or MATS["dark_iron"]
    b.box(x_guard, 0, 0, guard_t, 0.055, guard_w, gmat)
    grip_cx = x_guard - grip_len * 0.5 - 0.015
    b.box(grip_cx, 0, 0, grip_len, grip_r * 2, grip_r * 2, grip)
    for i in range(4):
        bx = x_guard - 0.04 - i * (grip_len / 4.5)
        b.box(bx, 0, 0, 0.018, grip_r * 2.2, grip_r * 2.2, MATS["wrap_red"])
    pom_x = grip_cx - grip_len * 0.5 - pommel_s * 0.55
    b.box(pom_x, 0, 0, pommel_s * 1.3, pommel_s * 1.5, pommel_s * 1.5, pmat)

def taper(b, x0, x1, w0, w1, thick, material, segs=10, y=0.0):
    for i in range(segs):
        t0, t1 = i / segs, (i + 1) / segs
        xa = x0 + (x1 - x0) * t0
        xb = x0 + (x1 - x0) * t1
        wa = w0 + (w1 - w0) * t0
        wb = w0 + (w1 - w0) * t1
        b.box((xa + xb) * 0.5, y, 0, (xb - xa) * 1.01, thick, (wa + wb) * 0.5, material)
    tip = (x1 - x0) * 0.07
    b.box(x1 + tip * 0.3, y, 0, tip, thick * 0.65, w1 * 0.4, material)

# ===================== FORM BUILDERS =====================

def build_basic(fid, stage):
    b = Builder(fid)
    length = 0.72 + stage * 0.08
    width = 0.09 + stage * 0.015
    thick = 0.032 + stage * 0.004
    # fuller ridge
    taper(b, -0.18, length - 0.05, width, width * 0.35, thick, MATS["blade"], segs=12)
    b.box(length * 0.25, thick * 0.55, 0, length * 0.55, thick * 0.25, width * 0.35, MATS["steel"])
    hilt(b, x_guard=-0.32 - stage * 0.02, guard_w=0.18 + stage * 0.03)
    return b.commit()

def build_coffin_lid():
    """Coffin-Lid Greatsword: wide coffin silhouette, horizontal oak planks, 3 metal straps + rivets, gold cross, wrapped grip."""
    b = Builder("coffin_lid_greatsword")
    # Coffin outline along X (grip left, tip right). Width in Z tapers coffin-style.
    # Planks: 5 horizontal boards (stacked in Z)
    plank_z = [-0.20, -0.10, 0.0, 0.10, 0.20]
    plank_w = 0.095
    x0, x1 = -0.15, 0.95
    # shoulder flare then taper to tip
    # Build as several width sections
    sections = [
        # (x_start, x_end, half_width)
        (-0.15, 0.05, 0.16),   # near grip narrow
        (0.05, 0.25, 0.22),    # shoulders
        (0.25, 0.70, 0.24),    # body
        (0.70, 0.88, 0.18),    # taper
        (0.88, 1.00, 0.10),    # tip
    ]
    for xs, xe, hw in sections:
        # 5 planks filling width
        n = 5
        for i in range(n):
            z0 = -hw + (2 * hw) * i / n
            z1 = -hw + (2 * hw) * (i + 1) / n
            zc = (z0 + z1) * 0.5
            zw = (z1 - z0) * 0.92
            b.box((xs + xe) * 0.5, 0.0, zc, xe - xs, 0.055, zw, MATS["oak"])
            # dark seam strip
            if i < n - 1:
                b.box((xs + xe) * 0.5, 0.028, z1, xe - xs, 0.008, 0.012, MATS["dark_wood"])
    # Dark frame rim
    for xs, xe, hw in sections:
        b.box((xs + xe) * 0.5, 0.0, hw + 0.012, xe - xs, 0.06, 0.02, MATS["dark_iron"])
        b.box((xs + xe) * 0.5, 0.0, -(hw + 0.012), xe - xs, 0.06, 0.02, MATS["dark_iron"])
    # Tip cap
    b.box(1.02, 0.0, 0.0, 0.08, 0.065, 0.12, MATS["dark_iron"])
    # Gold cross near tip
    b.box(0.92, 0.04, 0.0, 0.04, 0.02, 0.10, MATS["gold"])
    b.box(0.92, 0.04, 0.0, 0.10, 0.02, 0.04, MATS["gold"])
    # 3 vertical straps (along Z, thin in X)
    for sx in (0.12, 0.42, 0.72):
        b.box(sx, 0.035, 0.0, 0.045, 0.02, 0.50, MATS["dark_iron"])
        # rivets
        for z in (-0.18, -0.06, 0.06, 0.18):
            b.sphere(sx, 0.05, z, 0.018, MATS["brass"], seg=6, rings=4)
    # Grip
    b.box(-0.32, 0.0, 0.0, 0.28, 0.055, 0.07, MATS["wood"])
    for i in range(5):
        b.box(-0.22 - i * 0.04, 0.0, 0.0, 0.02, 0.06, 0.075, MATS["wrap_red"] if i % 2 == 0 else MATS["dark_wood"])
    b.box(-0.50, 0.0, 0.0, 0.08, 0.07, 0.08, MATS["dark_iron"])
    # Collar
    b.box(-0.16, 0.0, 0.0, 0.04, 0.065, 0.12, MATS["dark_iron"])
    return b.commit()

def build_coral_altar():
    """Coral Altar Blade: ivory leaf blade, red coral branches, teal guard, brown grip."""
    b = Builder("coral_altar_blade")
    # Leaf-shaped ivory blade
    taper(b, -0.12, 0.95, 0.14, 0.04, 0.04, MATS["ivory"], segs=14)
    # Mid widen
    b.box(0.35, 0.0, 0.0, 0.35, 0.045, 0.18, MATS["ivory"])
    # Coral branches (left heavier upper, right mid)
    branches = [
        (0.55, 0.02, 0.10, 0.18, 0.04, 0.05),
        (0.62, 0.04, 0.14, 0.12, 0.035, 0.04),
        (0.70, 0.06, 0.12, 0.08, 0.03, 0.03),
        (0.48, 0.03, -0.08, 0.10, 0.03, 0.04),
        (0.75, 0.02, -0.10, 0.14, 0.035, 0.04),
        (0.82, 0.05, -0.14, 0.08, 0.03, 0.03),
        (0.88, 0.04, 0.06, 0.06, 0.025, 0.025),
        (0.40, 0.02, 0.12, 0.08, 0.03, 0.035),
    ]
    for cx, cy, cz, sx, sy, sz in branches:
        b.box(cx, cy, cz, sx, sy, sz, MATS["coral"])
        # small twigs
        b.box(cx + sx * 0.3, cy + 0.03, cz + sz * 0.4, sx * 0.4, sy * 0.7, sz * 0.5, MATS["coral"])
    # Teal ornate guard
    b.box(-0.28, 0.0, 0.0, 0.06, 0.07, 0.28, MATS["teal"])
    b.box(-0.28, 0.0, 0.14, 0.05, 0.05, 0.08, MATS["teal"])
    b.box(-0.28, 0.0, -0.14, 0.05, 0.05, 0.08, MATS["teal"])
    b.box(-0.28, 0.04, 0.0, 0.04, 0.02, 0.06, MATS["gold"])
    # Grip + pommel
    b.box(-0.45, 0.0, 0.0, 0.26, 0.055, 0.055, MATS["grip"])
    b.box(-0.60, 0.0, 0.0, 0.07, 0.07, 0.07, MATS["dark_wood"])
    return b.commit()

def build_decent_iron():
    b = Builder("decent_iron_sword")
    taper(b, -0.20, 0.82, 0.11, 0.04, 0.036, MATS["blade"], segs=12)
    # fuller
    b.box(0.25, 0.02, 0.0, 0.55, 0.01, 0.035, MATS["steel"])
    # edge bevel hint
    b.box(0.30, 0.0, 0.055, 0.50, 0.02, 0.012, MATS["steel"])
    b.box(0.30, 0.0, -0.055, 0.50, 0.02, 0.012, MATS["steel"])
    hilt(b, x_guard=-0.35, guard_w=0.22, grip_len=0.22)
    return b.commit()

print("builders defined: basic, coffin, coral, decent")

def build_worn():
    b = Builder("worn_sword")
    taper(b, -0.15, 0.55, 0.09, 0.035, 0.03, MATS["iron"], segs=8)
    # chips
    b.box(0.35, 0.0, 0.04, 0.08, 0.025, 0.03, MATS["dark_iron"])
    hilt(b, x_guard=-0.28, guard_w=0.14, grip_len=0.18, grip_r=0.028)
    return b.commit()

def build_refined():
    b = Builder("refined_sword")
    taper(b, -0.18, 0.68, 0.10, 0.038, 0.032, MATS["steel"], segs=10)
    b.box(0.20, 0.018, 0.0, 0.40, 0.008, 0.03, MATS["blade"])
    hilt(b, x_guard=-0.30, guard_w=0.18, grip_len=0.20)
    return b.commit()

def build_thick_iron():
    b = Builder("thick_iron_sword")
    taper(b, -0.15, 0.85, 0.20, 0.12, 0.055, MATS["iron"], segs=8)
    b.box(0.30, 0.03, 0.0, 0.50, 0.015, 0.14, MATS["dark_iron"])
    hilt(b, x_guard=-0.32, guard_w=0.30, grip_len=0.22)
    return b.commit()

def build_portable_door():
    b = Builder("portable_iron_door")
    # Door panel
    b.box(0.35, 0.0, 0.0, 0.95, 0.06, 0.42, MATS["iron"])
    # Frame
    b.box(0.35, 0.0, 0.22, 0.95, 0.07, 0.04, MATS["dark_iron"])
    b.box(0.35, 0.0, -0.22, 0.95, 0.07, 0.04, MATS["dark_iron"])
    b.box(-0.10, 0.0, 0.0, 0.05, 0.07, 0.44, MATS["dark_iron"])
    b.box(0.80, 0.0, 0.0, 0.05, 0.07, 0.44, MATS["dark_iron"])
    # Orange stripe
    b.box(0.35, 0.035, 0.08, 0.90, 0.01, 0.03, MATS["orange"])
    # Panels
    b.box(0.15, 0.032, -0.05, 0.30, 0.01, 0.22, MATS["steel"])
    b.box(0.55, 0.032, -0.05, 0.30, 0.01, 0.22, MATS["steel"])
    hilt(b, x_guard=-0.28, guard_w=0.28)
    return b.commit()

def build_angry_hunk():
    b = Builder("angry_hunk_of_metal")
    b.box(0.25, 0.0, 0.0, 0.70, 0.12, 0.28, MATS["iron"])
    b.box(0.40, 0.06, 0.0, 0.35, 0.04, 0.18, MATS["rust"])
    # jagged bits
    for x,z in [(0.5,0.16),(0.6,-0.16),(0.3,0.14)]:
        b.box(x, 0.02, z, 0.08, 0.08, 0.06, MATS["dark_iron"])
    hilt(b, x_guard=-0.25, guard_w=0.22)
    return b.commit()

def build_biting():
    b = Builder("biting_blade")
    taper(b, -0.12, 0.88, 0.14, 0.08, 0.04, MATS["steel"], segs=10)
    # teeth
    for i in range(8):
        x = 0.05 + i * 0.1
        b.box(x, 0.0, 0.09, 0.06, 0.03, 0.05, MATS["dark_iron"])
    hilt(b, x_guard=-0.28, guard_w=0.24)
    return b.commit()

def build_shard_magic():
    b = Builder("shard_of_magic")
    taper(b, -0.12, 0.75, 0.10, 0.05, 0.035, MATS["crystal"], segs=8)
    b.box(0.25, 0.04, 0.0, 0.20, 0.06, 0.04, MATS["cyan"])
    b.box(0.45, 0.05, 0.02, 0.12, 0.05, 0.03, MATS["crystal"])
    hilt(b, x_guard=-0.28, guard_w=0.20, gmat=MATS["brass"])
    return b.commit()

def build_awakening():
    b = Builder("awakening_blade")
    taper(b, -0.15, 0.85, 0.11, 0.045, 0.038, MATS["blade"], segs=10)
    b.box(0.30, 0.03, 0.0, 0.25, 0.04, 0.05, MATS["cyan"])
    b.box(0.55, 0.04, 0.0, 0.15, 0.05, 0.04, MATS["crystal"])
    hilt(b, x_guard=-0.30, guard_w=0.22, gmat=MATS["brass"])
    return b.commit()

def build_citadel(fid, stage):
    b = Builder(fid)
    # Progress from weird plate -> double plate -> gate -> fortress -> mountain -> continent
    if stage <= 5:  # 15-17 something's off
        b.box(0.40, 0.0, 0.0, 0.95, 0.08, 0.38, MATS["dark_iron"])
        for i in range(5):
            b.box(0.15 + i*0.15, 0.05, 0.0, 0.04, 0.06, 0.30, MATS["yellow"])
        for z in (-0.15, 0.15):
            for x in (0.2, 0.5, 0.8):
                b.sphere(x, 0.05, z, 0.02, MATS["brass"], seg=5, rings=3)
    elif stage <= 6:  # double plated
        b.box(0.35, 0.0, -0.10, 0.90, 0.07, 0.18, MATS["iron"])
        b.box(0.35, 0.0, 0.10, 0.90, 0.07, 0.18, MATS["iron"])
        for x in (0.1, 0.4, 0.7):
            b.box(x, 0.04, 0.0, 0.06, 0.02, 0.40, MATS["gold"])
    elif stage <= 7:  # gate
        b.box(0.35, 0.0, 0.0, 0.70, 0.08, 0.35, MATS["wood"])
        # arch
        b.box(0.35, 0.15, 0.0, 0.75, 0.12, 0.42, MATS["stone"])
        b.box(0.0, 0.05, 0.0, 0.08, 0.35, 0.42, MATS["stone"])
        b.box(0.70, 0.05, 0.0, 0.08, 0.35, 0.42, MATS["stone"])
        b.box(0.55, 0.05, 0.20, 0.12, 0.25, 0.02, MATS["banner_blue"])
        b.box(0.55, 0.08, 0.21, 0.04, 0.08, 0.01, MATS["silver"])  # cross
        b.box(0.55, 0.08, 0.21, 0.02, 0.04, 0.01, MATS["silver"])
    else:
        # fortress / mountain / continent — castle silhouette
        scale = 1.0 + (stage - 8) * 0.18
        w = 0.45 * scale
        b.box(0.40, 0.0, 0.0, 0.70 * scale, 0.35 * scale, w, MATS["stone"])
        # towers
        for z in (-w*0.35, w*0.35):
            b.box(0.55, 0.25*scale, z, 0.18*scale, 0.40*scale, 0.18*scale, MATS["stone"])
            b.box(0.55, 0.48*scale, z, 0.20*scale, 0.08*scale, 0.20*scale, MATS["roof_red"])
        b.box(0.25, 0.30*scale, 0.0, 0.22*scale, 0.45*scale, 0.22*scale, MATS["stone"])
        b.box(0.25, 0.55*scale, 0.0, 0.24*scale, 0.1*scale, 0.24*scale, MATS["roof_red"])
        # windows
        for x,z in [(0.35,0),(0.55,-w*0.35),(0.55,w*0.35)]:
            b.box(x, 0.15*scale, z, 0.06, 0.08*scale, 0.04, MATS["yellow"])
        # banners
        b.box(0.70, 0.20*scale, w*0.4, 0.02, 0.25*scale, 0.12*scale, MATS["banner_blue"])
        if stage >= 10:
            b.box(0.15, -0.05, 0.0, 0.35*scale, 0.12, w*1.1, MATS["stone"])  # rock base
            for z in (-w*0.5, 0, w*0.5):
                b.box(0.75, 0.15*scale, z, 0.02, 0.2*scale, 0.1*scale, MATS["banner_blue"])
    hilt(b, x_guard=-0.25, guard_w=0.32* (1+ (stage-5)*0.05), grip_len=0.2)
    return b.commit()

def build_holy(fid, stage):
    b = Builder(fid)
    length = 0.85 + (stage - 5) * 0.05
    taper(b, -0.15, length, 0.12, 0.035, 0.032, MATS["silver"], segs=14)
    # gold diamond inlay
    b.box(0.25, 0.02, 0.0, 0.12, 0.015, 0.06, MATS["gold"])
    b.box(0.25, 0.02, 0.0, 0.06, 0.015, 0.12, MATS["gold"])
    # gold edge
    b.box(length*0.4, 0.0, 0.06, length*0.6, 0.02, 0.015, MATS["gold"])
    b.box(length*0.4, 0.0, -0.06, length*0.6, 0.02, 0.015, MATS["gold"])
    # wing guard with gems
    gw = 0.32 + (stage-5)*0.02
    b.box(-0.32, 0.0, 0.0, 0.05, 0.05, gw, MATS["gold"])
    b.box(-0.32, 0.0, gw*0.35, 0.08, 0.04, 0.1, MATS["gold"])
    b.box(-0.32, 0.0, -gw*0.35, 0.08, 0.04, 0.1, MATS["gold"])
    b.sphere(-0.32, 0.04, gw*0.3, 0.025, MATS["cyan"], seg=6, rings=4)
    b.sphere(-0.32, 0.04, -gw*0.3, 0.025, MATS["cyan"], seg=6, rings=4)
    b.box(-0.48, 0.0, 0.0, 0.24, 0.05, 0.05, MATS["grip"])
    b.box(-0.62, 0.0, 0.0, 0.06, 0.06, 0.06, MATS["gold"])
    return b.commit()

def build_saw(fid, stage):
    b = Builder(fid)
    taper(b, -0.12, 0.95, 0.16, 0.12, 0.04, MATS["steel"], segs=12)
    # saw teeth
    teeth = 10 + stage
    for i in range(teeth):
        x = -0.05 + i * (0.95 / teeth)
        b.box(x, 0.0, 0.10, 0.05, 0.03, 0.06, MATS["dark_iron"])
    if stage >= 7:
        # gear
        b.cyl(0.65, 0.05, 0.0, 0.10, 0.04, MATS["brass"], axis='Y', seg=10)
        for i in range(8):
            a = i * math.pi / 4
            b.box(0.65 + 0.12*math.cos(a), 0.05, 0.12*math.sin(a), 0.04, 0.03, 0.04, MATS["brass"])
    if stage >= 9:
        b.cyl(0.40, 0.05, 0.0, 0.08, 0.04, MATS["brass"], axis='Y', seg=8)
    hilt(b, x_guard=-0.28, guard_w=0.28)
    return b.commit()

def build_dragonfang(fid, stage):
    b = Builder(fid)
    # curved fang
    segs = 12
    for i in range(segs):
        t = i / segs
        x = -0.1 + t * 1.05
        y = math.sin(t * math.pi) * (0.08 + stage * 0.01)
        w = 0.14 * (1 - t * 0.7)
        b.box(x, y, 0, 0.1, 0.05, w, MATS["navy"] if stage >= 8 else MATS["bone"])
    # inner edge cream
    for i in range(segs):
        t = i / segs
        x = -0.1 + t * 1.0
        y = math.sin(t * math.pi) * (0.08 + stage * 0.01) - 0.02
        b.box(x, y, 0, 0.08, 0.02, 0.04, MATS["ivory"])
    # hook / teeth
    if stage >= 6:
        for i in range(4):
            x = 0.4 + i * 0.12
            b.box(x, 0.06, 0.08, 0.05, 0.04, 0.06, MATS["ivory"])
    if stage >= 8:
        b.box(0.85, 0.05, 0.12, 0.15, 0.04, 0.08, MATS["dark_iron"])  # guillotine / hook
    hilt(b, x_guard=-0.28, guard_w=0.24, gmat=MATS["dark_iron"])
    return b.commit()

def build_rune(fid, stage):
    b = Builder(fid)
    taper(b, -0.15, 0.92, 0.12, 0.05, 0.038, MATS["blade"], segs=10)
    # rune blocks / arcane engine
    cols = [MATS["cyan"], MATS["crystal"], MATS["gold"], MATS["pink"]]
    for i, x in enumerate((0.1, 0.35, 0.55, 0.75)[:min(4, 2+stage-5)]):
        b.box(x, 0.06, 0.0, 0.12, 0.08, 0.05, cols[i % 4])
    if stage >= 8:
        # engine core
        b.cyl(0.45, 0.08, 0.0, 0.08, 0.1, MATS["brass"], axis='Y', seg=8)
        b.sphere(0.45, 0.14, 0.0, 0.05, MATS["cyan"], seg=6, rings=4)
    if stage >= 10:
        b.box(0.20, 0.05, 0.08, 0.5, 0.03, 0.02, MATS["gold"])
        b.box(0.20, 0.05, -0.08, 0.5, 0.03, 0.02, MATS["gold"])
    hilt(b, x_guard=-0.30, guard_w=0.24, gmat=MATS["brass"])
    return b.commit()

def build_split(fid, stage):
    b = Builder(fid)
    # multiple parallel blades
    n = 2 + min(3, stage - 5)
    spread = 0.06
    for i in range(n):
        z = (i - (n-1)/2) * spread
        taper(b, -0.1, 0.85 - i*0.03, 0.06, 0.025, 0.028, MATS["blade"], segs=8, y=0.01*i)
        # offset in Z manually with boxes
        for j in range(8):
            t0,t1 = j/8,(j+1)/8
            x0 = -0.1 + (0.85-i*0.03)*t0
            x1 = -0.1 + (0.85-i*0.03)*t1
            w = 0.06 + (0.025-0.06)*t0
            b.box((x0+x1)/2, 0.01*i, z, x1-x0, 0.028, w, MATS["steel"] if i else MATS["blade"])
    hilt(b, x_guard=-0.28, guard_w=0.30 + n*0.02)
    return b.commit()

def build_worldtree(fid, stage):
    b = Builder(fid)
    # branch -> club -> budding -> tree
    w = 0.07 + stage * 0.012
    taper(b, -0.12, 0.65 + stage*0.03, w, w*0.5, w*0.8, MATS["wood"], segs=8)
    # bark detail
    for i in range(min(stage+2, 8)):
        x = 0.05 + i * 0.08
        b.box(x, w*0.5, 0.0, 0.04, 0.02, w*0.6, MATS["dark_wood"])
    # twigs / leaves / canopy
    twigs = min(stage + 1, 10)
    for i in range(twigs):
        x = 0.15 + i * 0.07
        side = 1 if i % 2 == 0 else -1
        b.box(x, 0.06 + i*0.01, side * (0.04 + i*0.008), 0.08, 0.025, 0.06, MATS["wood"])
        if stage >= 4:
            b.sphere(x + 0.04, 0.10 + i*0.01, side * 0.08, 0.03 + stage*0.002, MATS["green"], seg=5, rings=3)
    if stage >= 7:
        # canopy
        b.sphere(0.55, 0.25, 0.0, 0.22, MATS["green"], seg=8, rings=6)
        b.sphere(0.40, 0.20, 0.12, 0.14, MATS["green"], seg=6, rings=4)
        b.sphere(0.40, 0.20, -0.12, 0.14, MATS["green"], seg=6, rings=4)
    if stage >= 9:
        b.sphere(0.60, 0.35, 0.0, 0.30, MATS["green"], seg=8, rings=6)
        b.box(0.30, 0.0, 0.0, 0.15, 0.5, 0.15, MATS["wood"])  # trunk thicken
    hilt(b, x_guard=-0.28, guard_w=0.18, gmat=MATS["dark_wood"], grip=MATS["grip"])
    return b.commit()

def build_fish(fid, stage, app):
    if app == 207:
        return build_coral_altar()
    b = Builder(fid)
    if app == 200:  # kelp shard
        taper(b, -0.1, 0.55, 0.10, 0.04, 0.04, MATS["crystal"], segs=6)
        for i in range(4):
            b.box(0.05 + i*0.08, 0.0, 0.06, 0.06, 0.03, 0.04, MATS["kelp"])
            b.box(0.05 + i*0.08, 0.0, -0.06, 0.06, 0.03, 0.04, MATS["kelp"])
        hilt(b, x_guard=-0.25, guard_w=0.14, gmat=MATS["wood"])
    elif app == 201:  # cuttlebone
        taper(b, -0.1, 0.70, 0.12, 0.04, 0.05, MATS["ivory"], segs=10)
        for i in range(7):
            b.box(0.05 + i*0.08, 0.0, 0.07, 0.05, 0.03, 0.04, MATS["bone"])
        hilt(b, x_guard=-0.25, guard_w=0.14)
    elif app == 202:  # crab shell
        taper(b, -0.1, 0.72, 0.16, 0.10, 0.05, MATS["coral"], segs=8)
        for i in range(8):
            b.box(0.0 + i*0.08, 0.0, 0.10, 0.05, 0.03, 0.05, MATS["ivory"])
        b.box(0.2, 0.03, 0.0, 0.1, 0.02, 0.08, MATS["yellow"])
        hilt(b, x_guard=-0.25, guard_w=0.16)
    elif app == 203:  # frozen tuna
        b.cyl(0.35, 0.0, 0.0, 0.12, 0.85, MATS["fish"], axis='X', seg=12)
        b.box(0.75, 0.0, 0.0, 0.15, 0.08, 0.25, MATS["fish"])  # tail
        b.box(0.40, 0.10, 0.0, 0.15, 0.12, 0.02, MATS["navy"])  # fin
        b.sphere(0.05, 0.04, 0.08, 0.025, MATS["dark_iron"], seg=5, rings=3)  # eye
        hilt(b, x_guard=-0.28, guard_w=0.14, gmat=MATS["wood"])
    elif app in (204, 205):  # fish skewer / grilled
        fm = MATS["orange"] if app == 205 else MATS["fish"]
        for i, z in enumerate((-0.12, 0.0, 0.12)):
            b.cyl(0.25 + i*0.05, 0.0, z, 0.06, 0.35, fm, axis='X', seg=8)
            b.box(0.45 + i*0.05, 0.0, z, 0.08, 0.04, 0.1, fm)
            b.sphere(0.12 + i*0.05, 0.02, z + 0.04, 0.015, MATS["dark_iron"], seg=4, rings=3)
        b.cyl(0.30, 0.0, 0.0, 0.015, 1.0, MATS["wood"], axis='X', seg=6)
        hilt(b, x_guard=-0.30, guard_w=0.12, gmat=MATS["wood"])
    elif app == 206:  # puffer
        b.sphere(0.35, 0.0, 0.0, 0.22, MATS["orange"], seg=10, rings=8)
        for i in range(12):
            a = i * math.pi / 6
            b.box(0.35 + 0.22*math.cos(a), 0.22*math.sin(a)*0.5, 0.22*math.sin(a), 0.04, 0.04, 0.04, MATS["yellow"])
        b.sphere(0.45, 0.08, 0.08, 0.03, MATS["dark_iron"], seg=4, rings=3)
        b.sphere(0.45, 0.08, -0.08, 0.03, MATS["dark_iron"], seg=4, rings=3)
        hilt(b, x_guard=-0.15, guard_w=0.12, gmat=MATS["wood"])
    elif app == 208:  # whale jaw
        for i in range(14):
            t = i / 14
            x = -0.05 + t * 1.0
            z = 0.15 * math.sin(t * math.pi)
            b.box(x, 0.0, z, 0.08, 0.06, 0.12, MATS["ivory"])
            if i % 2 == 0:
                b.box(x, -0.04, z + 0.08, 0.04, 0.05, 0.03, MATS["bone"])
        b.sphere(-0.05, 0.02, 0.0, 0.04, MATS["cyan"], seg=5, rings=3)
        hilt(b, x_guard=-0.28, guard_w=0.18)
    elif app == 209:  # kraken tentacle
        for i in range(16):
            t = i / 16
            x = -0.05 + t * 1.0
            y = 0.15 * math.sin(t * math.pi * 1.2)
            z = 0.08 * math.sin(t * math.pi)
            r = 0.08 * (1 - t * 0.5)
            b.cyl(x, y, z, r, 0.08, MATS["pink"], axis='X', seg=8)
            if i % 2 == 0:
                b.sphere(x, y - r, z, 0.025, MATS["ivory"], seg=4, rings=3)
        hilt(b, x_guard=-0.28, guard_w=0.16, gmat=MATS["teal"])
    else:  # 210 leviathan fang
        for i in range(14):
            t = i / 14
            x = -0.05 + t * 1.1
            y = 0.12 * math.sin(t * math.pi)
            w = 0.18 * (1 - t * 0.6)
            b.box(x, y, 0, 0.1, 0.06, w, MATS["navy"])
            b.box(x, y - 0.02, 0, 0.08, 0.02, w * 0.4, MATS["ivory"])
        for i in range(5):
            b.box(0.3 + i*0.12, 0.1, 0.1, 0.05, 0.04, 0.05, MATS["bone"])
        hilt(b, x_guard=-0.28, guard_w=0.2)
    return b.commit()

def build_funerary(fid, stage, app):
    if app == 3004:
        return build_coffin_lid()
    b = Builder(fid)
    if app == 3000:  # rusty nail
        taper(b, -0.1, 0.95, 0.05, 0.02, 0.04, MATS["rust"], segs=8)
        b.box(-0.05, 0.0, 0.0, 0.12, 0.08, 0.12, MATS["dark_iron"])
        b.box(-0.05, 0.05, 0.0, 0.14, 0.03, 0.14, MATS["rust"])
        # no normal hilt - nail head is the "pommel" at tip side; grip at head
        b.box(-0.25, 0.0, 0.0, 0.2, 0.04, 0.04, MATS["dark_iron"])
    elif app == 3001:  # shroud knife
        taper(b, -0.1, 0.55, 0.14, 0.05, 0.035, MATS["silver"], segs=8)
        hilt(b, x_guard=-0.25, guard_w=0.16, gmat=MATS["brass"], grip=MATS["ivory"])
    elif app == 3002:  # shovel
        b.box(0.45, 0.0, 0.0, 0.35, 0.04, 0.35, MATS["iron"])
        b.box(0.55, 0.0, 0.0, 0.25, 0.03, 0.08, MATS["blade"])  # center blade
        # spade tip
        b.box(0.70, 0.0, 0.0, 0.15, 0.035, 0.25, MATS["steel"])
        b.cyl(0.05, 0.0, 0.0, 0.03, 0.55, MATS["wood"], axis='X', seg=8)
        hilt(b, x_guard=-0.30, guard_w=0.12, gmat=MATS["wood"])
    elif app == 3003:  # tombstone
        b.box(0.35, 0.0, 0.0, 0.55, 0.08, 0.35, MATS["stone"])
        b.box(0.55, 0.12, 0.0, 0.2, 0.15, 0.32, MATS["stone"])  # rounded top approx
        b.box(0.50, 0.08, 0.0, 0.04, 0.02, 0.12, MATS["gold"])  # cross
        b.box(0.50, 0.08, 0.0, 0.12, 0.02, 0.04, MATS["gold"])
        for yoff, zspan in [(0.0, 0.2), (-0.05, 0.15), (0.05, 0.15)]:
            b.box(0.30, yoff, 0.0, 0.25, 0.015, zspan, MATS["dark_iron"])
        hilt(b, x_guard=-0.15, guard_w=0.14, gmat=MATS["wood"])
    elif app == 3005:  # bell
        b.cyl(0.40, 0.05, 0.0, 0.18, 0.25, MATS["brass"], axis='Y', seg=12)
        b.cyl(0.40, -0.05, 0.0, 0.12, 0.1, MATS["brass"], axis='Y', seg=10)
        b.sphere(0.40, -0.15, 0.0, 0.04, MATS["cyan"], seg=6, rings=4)
        b.cyl(0.05, 0.0, 0.0, 0.025, 0.6, MATS["dark_iron"], axis='X', seg=6)
        hilt(b, x_guard=-0.30, guard_w=0.12)
    elif app == 3006:  # torch
        b.cyl(0.05, 0.0, 0.0, 0.03, 0.7, MATS["wood"], axis='X', seg=8)
        b.box(0.50, 0.0, 0.0, 0.2, 0.15, 0.15, MATS["dark_iron"])
        b.sphere(0.55, 0.08, 0.0, 0.08, MATS["ember"], seg=6, rings=4)
        b.sphere(0.60, 0.12, 0.04, 0.04, MATS["orange"], seg=5, rings=3)
        hilt(b, x_guard=-0.35, guard_w=0.12, gmat=MATS["wood"])
    elif app == 3007:  # scythe
        for i in range(12):
            t = i / 12
            x = 0.1 + t * 0.8
            z = 0.25 * math.sin(t * math.pi * 0.85)
            b.box(x, 0.0, z, 0.08, 0.03, 0.08, MATS["cyan"])
        b.cyl(-0.05, 0.0, 0.0, 0.03, 0.9, MATS["dark_wood"], axis='X', seg=8)
        b.box(0.15, -0.05, 0.05, 0.08, 0.1, 0.08, MATS["dark_iron"])  # lantern
        b.sphere(0.15, -0.08, 0.05, 0.04, MATS["ember"], seg=5, rings=3)
        hilt(b, x_guard=-0.45, guard_w=0.12, gmat=MATS["dark_wood"])
    elif app == 3008:  # uprooted grave
        b.box(0.40, 0.05, 0.0, 0.45, 0.5, 0.28, MATS["stone"])
        b.box(0.40, 0.28, 0.0, 0.08, 0.02, 0.15, MATS["gold"])
        b.box(0.40, 0.28, 0.0, 0.15, 0.02, 0.08, MATS["gold"])
        b.box(0.40, 0.20, 0.0, 0.06, 0.06, 0.06, MATS["cyan"])
        b.box(0.20, -0.15, 0.0, 0.35, 0.12, 0.35, MATS["dark_iron"])
        hilt(b, x_guard=-0.15, guard_w=0.14, gmat=MATS["wood"])
    elif app == 3009:  # graveyard
        for zi, h in [(-0.18, 0.35), (0.0, 0.50), (0.18, 0.40)]:
            b.box(0.40, h*0.3, zi, 0.30, h, 0.12, MATS["stone"])
            b.box(0.40, h*0.55, zi, 0.04, 0.02, 0.06, MATS["cyan"])
            b.box(0.40, h*0.55, zi, 0.06, 0.02, 0.04, MATS["cyan"])
        b.box(0.25, -0.1, 0.0, 0.4, 0.1, 0.45, MATS["dark_iron"])
        hilt(b, x_guard=-0.15, guard_w=0.14, gmat=MATS["wood"])
    else:  # 3010 key to underworld
        b.cyl(0.45, 0.0, 0.0, 0.22, 0.08, MATS["dark_iron"], axis='Y', seg=14)
        b.cyl(0.45, 0.0, 0.0, 0.14, 0.1, MATS["gold"], axis='Y', seg=12)
        b.sphere(0.45, 0.0, 0.0, 0.08, MATS["cyan"], seg=8, rings=6)
        for i in range(6):
            a = i * math.pi / 3
            b.sphere(0.45 + 0.18*math.cos(a), 0.0, 0.18*math.sin(a), 0.03, MATS["cyan"], seg=5, rings=3)
        # key bit
        b.box(0.75, 0.0, 0.0, 0.25, 0.05, 0.08, MATS["dark_iron"])
        b.box(0.85, 0.0, 0.06, 0.08, 0.05, 0.08, MATS["dark_iron"])
        b.box(0.80, 0.0, -0.06, 0.06, 0.05, 0.06, MATS["dark_iron"])
        hilt(b, x_guard=-0.05, guard_w=0.12, gmat=MATS["wood"])
    return b.commit()

# Form table
FORMS = [
("worn_sword","Basic",0,1),("refined_sword","Basic",1,38),("decent_iron_sword","Basic",2,39),
("thick_iron_sword","LaneCitadelHoly",3,2),("angry_hunk_of_metal","LaneSawDragon",3,4),("shard_of_magic","LaneRuneSplit",3,6),
("portable_iron_door","LaneCitadelHoly",4,3),("biting_blade","LaneSawDragon",4,5),("awakening_blade","LaneRuneSplit",4,7),
("somethings_off_greatsword","Citadel",5,8),("double_plated_greatsword","Citadel",6,40),("gate_torn_from_hinges","Citadel",7,9),
("fortress_with_a_handle","Citadel",8,10),("mountain_crushing_citadel","Citadel",9,11),("continent_cleaving_citadel","Citadel",10,12),
("lightbound_silver_sword","Holy",5,13),("blessed_blade","Holy",6,41),("dawnblade","Holy",7,14),
("blade_of_the_worthy_king","Holy",8,15),("sword_of_the_promised_dawn","Holy",9,16),("excalibur","Holy",10,17),
("is_this_a_saw","Sawblade",5,18),("plate_chewing_sawblade","Sawblade",6,42),("interlocking_steel_sawblade","Sawblade",7,19),
("steel_grinding_shredder","Sawblade",8,20),("mountain_cutting_saw","Sawblade",9,21),("unstoppable_gears_of_ruin","Sawblade",10,22),
("dragon_kings_fang","Dragonfang",5,23),("young_dragons_jaw","Dragonfang",6,43),("young_dragons_maw","Dragonfang",7,24),
("wyvern_catching_hook","Dragonfang",8,25),("dragon_kings_guillotine","Dragonfang",9,26),("gram_fafnir","Dragonfang",10,27),
("runescribed_blade","Runeblade",5,28),("awakening_runeblade","Runeblade",6,44),("overcharged_blade","Runeblade",7,29),
("archmages_arcane_engine","Runeblade",8,30),("reality_cracking_blade","Runeblade",9,31),("akasha_blade_of_genesis","Runeblade",10,32),
("broken_but_still_together","Splitblade",5,33),("blade_that_hates_alone","Splitblade",6,45),("blade_that_commands","Splitblade",7,34),
("shameless_blade","Splitblade",8,35),("lord_of_a_thousand_swords","Splitblade",9,36),("sovereign_of_blades","Splitblade",10,37),
]
# WorldTree 100-110
wt = ["fallen_branch","surprisingly_sturdy_branch","club_that_refuses_to_break","late_blooming_club","seed_begins_to_stir",
"this_used_to_be_a_branch","forest_in_a_bud","thousand_year_old_tree","tree_of_the_wellspring","tree_that_holds_the_world","yggdrasil"]
for i,fid in enumerate(wt):
    FORMS.append((fid,"WorldTree",i,100+i))
fish = ["kelp_wrapped_blade_shard","cuttlebone_knife","crab_shell_sawblade","frozen_tuna","fish_skewer","grilled_fish_skewer",
"pufferfish_mace","coral_altar_blade","whale_jawblade","kraken_tentacle","leviathans_fang"]
for i,fid in enumerate(fish):
    FORMS.append((fid,"Fishblade",i,200+i))
fun = ["rusty_coffin_nail","shroud_wrapped_grave_knife","gravediggers_shovel","broken_tombstone_greatsword","coffin_lid_greatsword",
"bell_that_wakes_the_dead","torch_of_wandering_souls","gravekeepers_scythe","uprooted_grave","graveyard_of_the_dead","key_to_the_underworld"]
for i,fid in enumerate(fun):
    FORMS.append((fid,"Funerary",i,3000+i))

def build_one(fid, fam, stage, app):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)
    # refresh MATS to live materials
    for k in list(MATS.keys()):
        if k in bpy.data.materials:
            MATS[k] = bpy.data.materials[k]

    if fid == "coffin_lid_greatsword": obj = build_coffin_lid()
    elif fid == "coral_altar_blade": obj = build_coral_altar()
    elif fid == "decent_iron_sword": obj = build_decent_iron()
    elif fid == "worn_sword": obj = build_worn()
    elif fid == "refined_sword": obj = build_refined()
    elif fid == "thick_iron_sword": obj = build_thick_iron()
    elif fid == "portable_iron_door": obj = build_portable_door()
    elif fid == "angry_hunk_of_metal": obj = build_angry_hunk()
    elif fid == "biting_blade": obj = build_biting()
    elif fid == "shard_of_magic": obj = build_shard_magic()
    elif fid == "awakening_blade": obj = build_awakening()
    elif fam == "Citadel": obj = build_citadel(fid, stage)
    elif fam == "Holy": obj = build_holy(fid, stage)
    elif fam == "Sawblade": obj = build_saw(fid, stage)
    elif fam == "Dragonfang": obj = build_dragonfang(fid, stage)
    elif fam == "Runeblade": obj = build_rune(fid, stage)
    elif fam == "Splitblade": obj = build_split(fid, stage)
    elif fam == "WorldTree": obj = build_worldtree(fid, stage)
    elif fam == "Fishblade": obj = build_fish(fid, stage, app)
    elif fam == "Funerary": obj = build_funerary(fid, stage, app)
    elif fam == "Basic": obj = build_basic(fid, stage)
    elif fam.startswith("Lane"):
        if "Citadel" in fam:
            obj = build_thick_iron() if stage==3 else build_portable_door()
        elif "Saw" in fam:
            obj = build_angry_hunk() if stage==3 else build_biting()
        else:
            obj = build_shard_magic() if stage==3 else build_awakening()
        # rename mesh/object to requested form id
        oldmesh = obj.data
        obj.name = fid
        obj.data.name = fid
    else:
        obj = build_basic(fid, stage)

    # Center sword so blade midpoint ~ 0.2 on X (anvil center), Y=0 bottom of blade on anvil face
    # Compute bounds
    bpy.context.view_layer.update()
    min_c = Vector((1e9,1e9,1e9)); max_c = Vector((-1e9,-1e9,-1e9))
    for v in obj.data.vertices:
        co = obj.matrix_world @ v.co
        min_c = Vector((min(min_c.x,co.x), min(min_c.y,co.y), min(min_c.z,co.z)))
        max_c = Vector((max(max_c.x,co.x), max(max_c.y,co.y), max(max_c.z,co.z)))
    cx = (min_c.x + max_c.x) * 0.5
    # Shift so center X is 0.15 (anvil sweet spot), bottom Y is 0
    obj.location.x -= (cx - 0.15)
    obj.location.z -= min_c.z
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    path = os.path.join(OUT, fid + ".obj")
    if hasattr(bpy.ops.wm, 'obj_export'):
        bpy.ops.wm.obj_export(filepath=path, export_selected_objects=True, export_materials=True,
                             export_triangulated_mesh=True, forward_axis='NEGATIVE_Z', up_axis='Y')
    else:
        bpy.ops.export_scene.obj(filepath=path, use_selection=True, use_materials=True, use_triangles=True,
                                 axis_forward='-Z', axis_up='Y')
    nverts = len(obj.data.vertices)
    print(f"OK {fid} verts={nverts} -> {path}")
    return nverts

# Main
total = 0
ok = 0
for fid, fam, stage, app in FORMS:
    try:
        # recreate materials after mesh wipe
        if not MATS or MATS["iron"].name not in bpy.data.materials:
            MATS.clear()
            mat("iron", (0.42, 0.45, 0.50), 0.78, 0.40)
            mat("steel", (0.70, 0.74, 0.80), 0.82, 0.28)
            mat("dark_iron", (0.16, 0.17, 0.20), 0.72, 0.48)
            mat("rust", (0.55, 0.28, 0.14), 0.55, 0.58)
            mat("blade", (0.78, 0.82, 0.88), 0.88, 0.22)
            mat("silver", (0.88, 0.90, 0.96), 0.92, 0.16)
            mat("wood", (0.45, 0.30, 0.15), 0.0, 0.85)
            mat("oak", (0.58, 0.42, 0.24), 0.0, 0.78)
            mat("dark_wood", (0.22, 0.14, 0.08), 0.0, 0.9)
            mat("grip", (0.28, 0.17, 0.10), 0.0, 0.75)
            mat("wrap_red", (0.55, 0.12, 0.10), 0.0, 0.7)
            mat("brass", (0.78, 0.58, 0.18), 0.88, 0.3)
            mat("gold", (0.95, 0.76, 0.22), 0.95, 0.2)
            mat("stone", (0.50, 0.50, 0.52), 0.05, 0.9)
            mat("coral", (0.88, 0.20, 0.28), 0.05, 0.55)
            mat("ivory", (0.93, 0.89, 0.80), 0.05, 0.42)
            mat("teal", (0.12, 0.48, 0.55), 0.45, 0.32)
            mat("cyan", (0.25, 0.90, 0.98), 0.2, 0.28, emit=0.5)
            mat("green", (0.22, 0.52, 0.20), 0.0, 0.7)
            mat("kelp", (0.16, 0.40, 0.16), 0.0, 0.78)
            mat("pink", (0.85, 0.42, 0.55), 0.05, 0.5)
            mat("fish", (0.42, 0.55, 0.68), 0.4, 0.38)
            mat("orange", (0.88, 0.48, 0.12), 0.05, 0.5)
            mat("ember", (1.0, 0.32, 0.04), 0.1, 0.35, emit=3.0)
            mat("crystal", (0.30, 0.78, 0.98), 0.12, 0.12, emit=0.7)
            mat("navy", (0.10, 0.14, 0.32), 0.45, 0.4)
            mat("banner_blue", (0.18, 0.32, 0.72), 0.05, 0.6)
            mat("roof_red", (0.72, 0.16, 0.10), 0.0, 0.7)
            mat("bone", (0.90, 0.86, 0.74), 0.05, 0.55)
            mat("yellow", (0.95, 0.78, 0.15), 0.2, 0.4)
        n = build_one(fid, fam, stage, app)
        total += n
        ok += 1
    except Exception as e:
        import traceback
        print(f"FAIL {fid}: {e}")
        traceback.print_exc()

print(f"DONE {ok}/{len(FORMS)} forms, total verts ~ {total}")

