"""blender --background --factory-startup --python-exit-code 1 --python tools/sculpt_workshop.py [-- preview]"""
from math import cos, sin, tau
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]

# Design in millimetres, Y up. Group by finish so every finish needs only one renderer.
parts = {}


def loft(material, rings, closed=False):
    verts, faces = parts.setdefault(material, ([], []))
    start = len(verts)
    n = len(rings[0])
    for ring in rings:
        assert len(ring) == n
        verts.extend((x, -z, y) for x, y, z in ring)
    end = len(verts)
    if not closed:
        faces.append(tuple(range(start, start+n)))
        faces.append(tuple(range(end-1, end-n-1, -1)))
    for i in range(start, end if closed else end-n, n):
        k = start if i+n == end else i+n
        for j in range(n):
            next_j = (j+1) % n
            faces.append((i+j, i+next_j, k+next_j, k+j))


def hammer():
    def head(metal, profile):
        rings = []
        for z, w, h, r in profile:
            corners = [(-w+r, -h), (w-r, -h), (w, -h+r), (w, h-r),
                       (w-r, h), (-w+r, h), (-w, h-r), (-w, -h+r)]
            rings.append([(x, 235+y, z) for x, y in corners])
        loft(metal, rings)

    def oval(metal, profile, sides=16):
        loft(metal, [[(r*cos(i*tau/sides), y, 1.18*r*sin(i*tau/sides))
                      for i in range(sides)] for y, r in profile])

    # Forged cheek, cross-peen, recessed necks, brass ferrules and a crowned striking die.
    head("iron", [(-137, 67, 27, 7), (-107, 63, 49, 12), (-82, 67, 59, 14),
                  (-66, 79, 74, 19), (-56, 86, 80, 20), (-51, 88, 82, 20),
                  (51, 88, 82, 20), (56, 86, 80, 20), (66, 79, 74, 19),
                  (81, 67, 62, 15), (96, 66, 61, 14), (109, 70, 67, 15)])
    head("steel", [(-148, 65, 16, 6), (-146, 69, 20, 7), (-139, 70, 27, 8),
                   (-129, 68, 34, 9), (-126, 65, 35, 9)])
    head("steel", [(101, 68, 63, 14), (106, 74, 70, 15), (110, 77, 73, 16),
                   (130, 77, 73, 16), (135, 75, 71, 16), (149, 63, 61, 15),
                   (152, 55, 54, 14)])
    for sign in [-1, 1]:
        head("brass", [(sign*z, w, w-6, 15) for z, w in
                       [(76, 70), (78, 74), (84, 72), (86, 67)]])
        head("brass", [(sign*z, w, w-6, 20) for z, w in [(54, 86), (55, 88), (58, 86), (59, 83)]])
    head("iron", [(-137, 69, 28, 8), (-134, 71, 32, 9), (-130, 70, 35, 9), (-128, 67, 34, 9)])
    head("iron", [(111, 77, 73, 16), (113, 78, 74, 16), (117, 78, 74, 16), (119, 77, 73, 16)])

    # Layered diamond with a two-tone flame inlay, readable on either side during a swing.
    diamond = [(0, 55), (47, 0), (0, -55), (-47, 0)]
    flame = [(-1, 34), (4, 19), (17, 4), (20, -7), (16, -18), (7, -25), (0, -27),
             (-12, -23), (-19, -15), (-21, -4), (-15, 9), (-14, 0), (-8, -5),
             (-9, 7), (-3, 20)]
    for side in [-1, 1]:
        def inlay(material, shape, layers):
            loft(material, [[(side*x, 235+s*y, side*s*z) for z, y in shape] for x, s in layers])

        inlay("steel", diamond, [(87, 1.02), (89, 1.06), (90, 1)])
        inlay("brass", diamond, [(89, .97), (91, .95), (92, .89)])
        inlay("iron", diamond, [(91, .83), (92.5, .80)])
        inlay("brass", flame, [(92, 1), (93.4, .96)])
        inlay("iron", [(2, 8), (4, -3), (10, -12), (6, -20), (0, -22),
                       (-7, -18), (-9, -12), (-3, -15), (-4, -7)], [(93, 1), (94, .86)])
        for z in [-40, 40]:
            for y in [-47, 47]:
                stud = [(z+6*cos(i*tau/8), y+6*sin(i*tau/8)) for i in range(8)]
                inlay("brass", stud, [(87, 1), (90, 1)])
                inlay("steel", [(z+(u-z)*.72, y+(v-y)*.72) for u, v in stud], [(89, 1), (92, 1)])

    # Tapered walnut haft, shoulder, through-tenon and wedge.
    oval("wood", [(-279, 27), (-221, 25), (-136, 23), (-20, 21), (74, 24),
                  (143, 28), (300, 24), (321, 22), (323, 19)])
    oval("iron", [(81, 23), (91, 28), (121, 31), (139, 38), (155, 39)])
    oval("brass", [(86, 26), (90, 30), (97, 30), (99, 28)])
    oval("brass", [(125, 32), (129, 36), (134, 37), (138, 36)])
    oval("steel", [(143, 37), (148, 42), (154, 42)])
    oval("brass", [(315, 32), (318, 33), (320, 30)])
    loft("steel", [[(x, y, z) for x, z in [(-3, -20), (3, -20), (3, 20), (-3, 20)]]
                   for y in (322, 324)])

    # Continuous leather strip with rolled edges, terminating inside the two grip cuffs.
    oval("leather", [(-271, 28), (-179, 27), (-107, 25), (-48, 24)])
    wrap = []
    for step in range(241):
        a = tau*step/20
        y = -264 + 212*step/240
        r = 25.5 - y*.018
        wrap.append([((r+d)*cos(a), y+h, 1.18*(r+d)*sin(a))
                     for h, d in [(-8, -4), (-8, 0), (-6, 2), (5, 2), (8, 0), (8, -4)]])
    loft("leather", wrap)
    oval("iron", [(-300, 20), (-297, 26), (-287, 33), (-267, 33), (-260, 29)])
    oval("brass", [(-294, 27), (-290, 33), (-286, 34), (-284, 32)])
    oval("brass", [(-274, 32), (-272, 34), (-256, 34), (-254, 32)])
    oval("iron", [(-61, 27), (-57, 31), (-44, 31), (-37, 24), (-35, 21)])
    oval("brass", [(-62, 26), (-60, 32), (-44, 32), (-41, 28)])


def turned(material, profile, n=32, closed=False):
    loft(material, [[(r*cos(i*tau/n), y, r*sin(i*tau/n)) for i in range(n)]
                    for y, r in profile], closed)


def chain():
    # Alternating oval links interlock at the ends. The last eye is welded to a tapered J hook.
    turned("iron", [(24, 62), (18, 76), (-8, 76), (-16, 33), (-47, 18)], 12)
    for i in range(10):
        yaw = .35+i*tau/4
        rings = []
        for j in range(16):
            a = tau*j/16
            ring = []
            for k in range(8):
                b = tau*k/8
                x, z = (42+11*cos(b))*cos(a), 11*sin(b)
                ring.append((x*cos(yaw)-z*sin(yaw), -90-135*i+(79+11*cos(b))*sin(a),
                             x*sin(yaw)+z*cos(yaw)))
            rings.append(ring)
        loft("iron", rings, closed=True)
    turned("brass", [(-1381, 16), (-1391, 26), (-1428, 25), (-1434, 16)], 12)
    turned("iron", [(-1388, 23), (-1390, 27), (-1395, 27), (-1398, 24)], 12)
    path = [(0, -1410, 19, 0), (0, -1480, 17, 0)]
    for step in range(1, 13):
        a = step*tau/26
        path.append((59-59*cos(a), -1480-59*sin(a), 18-step*.65, a))
    path.extend([(121, -1457, 8, 3.19), (113, -1437, 2, 3.6)])
    loft("iron", [[(x+r*cos(a)*cos(tau*j/10), y+r*sin(a)*cos(tau*j/10), r*sin(tau*j/10))
                   for j in range(10)] for x, y, r, a in path])


def lantern():
    # Closed cap, fluted smoke hood, brass rolled edges and a bowed eight-rib cage.
    turned("dark_iron", [(0, 81), (-24, 81), (-37, 54), (-48, 18), (-702, 12), (-726, 74)])
    turned("brass", [(-48, 18), (-55, 26), (-88, 23), (-92, 18)])
    turned("brass", [(-629, 12), (-661, 38), (-684, 38), (-691, 19)])
    turned("dark_iron", [(-700, 60), (-739, 91), (-760, 92), (-796, 63), (-830, 96),
                         (-862, 183), (-881, 201), (-896, 187), (-891, 162)], 16)
    turned("brass", [(-740, 88), (-744, 96), (-754, 96), (-758, 89)], 16)
    turned("brass", [(-870, 188), (-880, 207), (-888, 206), (-890, 198)], 16)
    for i in range(8):
        a = i*tau/8
        loft("dark_iron", [[(d*cos(a)+r*cos(b), y, d*sin(a)+r*sin(b))
                           for b in (j*tau/6 for j in range(6))]
                           for y, d, r in [(-886, 154, 14), (-950, 143, 10), (-1028, 117, 8), (-1080, 81, 13)]])
    turned("glow_ember", [(-873, 57), (-926, 91), (-988, 94), (-1066, 55)], 12)
    turned("dark_iron", [(-1058, 105), (-1071, 113), (-1103, 52), (-1110, 24)], 16)
    turned("brass", [(-1064, 111), (-1070, 118), (-1079, 108)], 16)
    turned("brass", [(-1099, 28), (-1118, 33), (-1153, 6)], 12)


def barrel():
    # Hollow staves surround recessed water; no hidden caps across the water surface.
    for i in range(18):
        a = tau*i/18
        loft("wood" if i % 4 else "dark_wood", [
            [(rad*cos(a+b), y, rad*sin(a+b)) for rad, b in
             [(r-31, -.17), (r-6, -.174), (r, -.148), (r, .148), (r-6, .174), (r-31, .17)]]
            for y, r in [(0, 261), (49, 275), (235, 313), (371, 324), (505, 319), (702, 290),
                         (730+6*cos(i*4), 281), (735+6*cos(i*4), 278)]])
    for y, r, tilt in [(64, 285, 6), (211, 316, 5), (519, 324, -4), (674, 302, -5)]:
        turned("dark_iron", [(y-22, r-tilt-4), (y-18, r-tilt), (y+18, r+tilt),
                             (y+22, r+tilt-4), (y+22, r-22), (y-22, r-22)], 36, closed=True)
        for j in range(9):
            a = j*tau/9
            loft("iron", [[(d*cos(a)-size*sin(b)*sin(a), y+size*cos(b), d*sin(a)+size*sin(b)*cos(a))
                           for b in (k*tau/8 for k in range(8))] for d, size in [(r-8, 12), (r+6, 8)]])
    turned("water", [(651, 266), (662, 269)], 36)


def anvil():
    def block(y, left, right, depth, bevel):
        a, b, d, r = left, right, depth, bevel
        return [(x, y, z) for x, z in [(a+r, -d), (b-r, -d), (b, -d+r), (b, d-r),
                                       (b-r, d), (a+r, d), (a, d-r), (a, -d+r)]]

    # Split oak stump. The narrow gaps and uneven bark catch light even with flat materials.
    turned("dark_wood", [(0, 491), (580, 466)])
    for i in range(20):
        a = tau*i/20
        r = 508 + 6*cos(i*5)
        loft("wood" if i % 3 else "dark_wood", [
            [(rad*cos(a+angle), y, rad*sin(a+angle))
             for rad, angle in [(435, -.127), (radius-9, -.154), (radius, -.139),
                                (radius, .139), (radius-9, .154), (435, .127)]]
            for y, radius in [(0, r+23), (65, r+8), (330, r-12), (552, r-18), (574, r-32)]])
    for y, radius in [(103, 528), (464, 511)]:
        turned("dark_iron", [(y-44, radius-26), (y-37, radius), (y+37, radius), (y+44, radius-26)])
        for edge in [-30, 30]:
            turned("brass", [(y+edge-6, radius-3), (y+edge-3, radius+2),
                             (y+edge+3, radius+2), (y+edge+6, radius-3)])
        for i in range(16):
            a = tau*i/16
            loft("iron", [[(dist*cos(a)-r*sin(angle)*sin(a), y+r*cos(angle),
                            dist*sin(a)+r*sin(angle)*cos(a)) for angle in [j*tau/8 for j in range(8)]]
                          for dist, r in [(radius-5, 19), (radius+5, 19), (radius+13, 12)]])

    # Flared feet, curved forged waist, stepped heel and rolled steel cutting table.
    loft("dark_iron", [block(*p) for p in [
        (578, -415, 399, 280, 57), (592, -432, 416, 295, 57), (633, -432, 416, 295, 57),
        (650, -419, 403, 285, 56), (675, -368, 330, 238, 58), (717, -276, 265, 198, 60),
        (768, -225, 216, 176, 55), (815, -218, 221, 176, 56), (852, -242, 251, 189, 60),
        (889, -305, 321, 203, 62), (922, -421, 434, 217, 66), (952, -681, 493, 234, 48),
        (976, -707, 517, 236, 35), (1071, -707, 517, 236, 35)]])
    loft("brass", [block(y, -435, 419, 297, 57) for y in (611, 620)])
    loft("iron", [block(*p) for p in [(1050, -705, 515, 235, 35), (1063, -720, 530, 243, 35),
                                       (1077, -720, 530, 243, 35)]])
    # The hardy socket is open through the faceplate, with a recessed dark iron floor.
    socket = [block(y, -599-d, -599+d, d, 5) for y, d in [(1075, 45), (1145, 45), (1152, 51)]]
    plate = [block(*p) for p in [(1075, -718, 526, 240, 32), (1088, -735, 536, 252, 31),
                                 (1140, -735, 536, 252, 31), (1152, -723, 524, 240, 26)]]
    loft("steel", plate + socket[::-1], closed=True)
    # Elliptical horn rises to a slightly flattened point.
    for metal, profile in [
            ("iron", [(475, 1026, 222, 104), (546, 1028, 219, 102), (635, 1036, 171, 94),
                      (740, 1044, 112, 74), (874, 1057, 53, 45), (957, 1072, 21, 20), (978, 1076, 9, 9)]),
            ("brass", [(554, 1029, 215, 101), (561, 1029, 219, 105), (574, 1030, 211, 104), (581, 1031, 200, 98)])]:
        loft(metal, [[(x, y+h*cos(tau*j/16), d*sin(tau*j/16)) for j in range(16)]
                     for x, y, d, h in profile])

    # Hot-stamped wings and a matching flame maker's mark on each cheek.
    for side in [-1, 1]:
        def relief(material, outline, layers):
            loft(material, [[(x*s, 925+y*s, side*z) for x, y in outline] for z, s in layers])

        shield = [(0, 130), (137, 29), (0, -131), (-137, 29)]
        relief("iron", shield, [(170, .94), (239, 1.05), (251, .98)])
        relief("brass", shield, [(248, .95), (256, .93), (260, .88)])
        relief("dark_iron", shield, [(259, .79), (264, .74)])
        relief("brass", [(0, 75), (12, 44), (39, 14), (43, -7), (37, -27), (21, -43),
                         (0, -53), (-24, -42), (-39, -25), (-44, 2), (-32, 32), (-27, 12),
                         (-16, 4), (-20, 31)], [(263, 1), (270, .94)])
        relief("dark_iron", [(2, 19), (19, -12), (12, -31), (0, -38), (-13, -29),
                             (-18, -14), (-8, -20)], [(269, 1), (272, .93)])
        for k in [-1, 1]:
            for strip in [[(88, 90), (438, 90), (374, 68), (122, 68)],
                          [(145, 54), (312, 54), (261, 37), (157, 37)]]:
                relief("brass", [(x*k, y) for x, y in strip], [(225, 1), (241, 1)])
            for x in (206, 361):
                relief("brass", [(x*k+22*cos(a*tau/8), -310+22*sin(a*tau/8)) for a in range(8)],
                       [(290, 1), (302, 1), (310, .98)])


def finish(name, vertices, faces, tile):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.normal_update()
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    assert all(f.calc_area() > .01 for f in bm.faces)
    uv = bm.loops.layers.uv.new()
    for f in bm.faces:
        # Box project the game's tiling maps, wood grain along the haft.
        axis = max(range(3), key=lambda i: abs(f.normal[i]))
        u, v = [(2, 1), (2, 0), (0, 1)][axis]
        for loop in f.loops:
            p = loop.vert.co / tile
            loop[uv].uv = (p[u], p[v])
        f.smooth = True
    for edge in bm.edges:
        edge.smooth = edge.calc_face_angle() < .47
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Artisan_" + name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def preview(out, objects, look_at, camera_pos, lens, size):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 12
    scene.render.resolution_x, scene.render.resolution_y = (900, 1200) if size == 1 or out.stem in ("ArtisanChain", "ArtisanLantern") else (1200, 900)
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.color = (.021, .024, .032)
    colors = {"water": ((.04, .12, .15), .18, .10), "glow_ember": ((1, .55, .12), .0, .65),
              "iron": ((.09, .105, .13), .8, .42), "steel": ((.48, .52, .58), .82, .28),
              "brass": ((.86, .46, .12), .82, .28), "wood": ((.25, .10, .035), .02, .58),
              "dark_wood": ((.12, .045, .012), .02, .67), "dark_iron": ((.05, .061, .08), .72, .47),
              "leather": ((.27, .055, .023), .02, .55)}
    for obj in objects:
        obj.scale = (.001,) * 3
        name = obj.data.name
        color, metallic, roughness = colors[name]
        mat = bpy.data.materials.new(name)
        p = mat.node_tree.nodes.get("Principled BSDF")
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        texture = "wood" if name in {"leather", "wood", "dark_wood"} else "metal"
        tex.image = bpy.data.images.load(str(out.parents[1] / f"Resources/RelicTex/{texture}_albedo.jpg"))
        mix = mat.node_tree.nodes.new("ShaderNodeMixRGB")
        mix.blend_type = "MULTIPLY"
        mix.inputs[0].default_value = .7
        mix.inputs[1].default_value = (*color, 1)
        mat.node_tree.links.new(tex.outputs[0], mix.inputs[2])
        mat.node_tree.links.new(mix.outputs[0], p.inputs["Base Color"])
        p.inputs["Metallic"].default_value = metallic
        p.inputs["Roughness"].default_value = roughness
        if name == "glow_ember":
            p.inputs["Emission Color"].default_value = (1, .45, .1, 1)
            p.inputs["Emission Strength"].default_value = 6
            bpy.ops.object.light_add(type="POINT", location=(0, 0, -.97))
            bpy.context.object.data.energy = 5
        obj.data.materials.append(mat)
    bpy.ops.object.camera_add(location=camera_pos)
    camera = scene.camera = bpy.context.object
    camera.rotation_euler = (Vector(look_at) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.lens = lens
    for location, color, power in [((-.7, .4, 1.1), (1, .84, .64), 42),
                                   ((.4, -.5, .6), (.50, .72, 1), 70),
                                   ((-.5, -.55, .12), (1, .54, .23), 12)]:
        bpy.ops.object.light_add(type="AREA", location=Vector(look_at)+Vector(location)*size)
        light = bpy.context.object
        light.rotation_euler = (Vector(look_at)-light.location).to_track_quat("-Z", "Y").to_euler()
        light.data.color, light.data.energy, light.data.size = color, power*size*size, .65*size
    scene.render.filepath = str(ROOT / "preview-screenshots" / (out.stem + ".png"))
    bpy.ops.render.render(write_still=True)


def export(model, tile, *studio):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts.clear()
    model()
    out = ROOT / "unity-project/Assets/_Project/Models" / ("Artisan" + model.__name__.title() + ".obj")
    objects = [finish(key, *data, tile) for key, data in parts.items()]
    triangles = sum(len(o.data.polygons) for o in objects)
    assert triangles < 10000
    heights = [v.co.z for o in objects for v in o.data.vertices]
    if model in (hammer, anvil):
        assert (min(heights), max(heights)) == ((-300, 324) if model is hammer else (0, 1152))
    bpy.ops.wm.obj_export(filepath=str(out), global_scale=.001, export_materials=False)
    lines = out.read_text().splitlines()
    assert {l[2:] for l in lines if l.startswith("o ")} == {o.name for o in objects}
    out.write_text("".join(line + "\n" + ("g " + line[2:] + "\n" if line.startswith("o ") else "") for line in lines))
    print("Exported", out, triangles, "triangles")

    if "preview" in sys.argv:
        preview(out, objects, *studio)


export(hammer, 180, (0, 0, .04), (-1.32, .81, .57), 77, 1)
export(anvil, 420, (.08, 0, .63), (-1.70, 4.05, 2.56), 69, 2.6)
export(chain, 160, (.02, 0, -.77), (.96, 3.65, -.53), 72, 1.8)
export(lantern, 240, (0, 0, -.65), (.82, 2.6, -.83), 71, 1.5)
export(barrel, 380, (0, 0, .38), (-1.4, 1.85, 1.52), 72, 1.6)
