#!/usr/bin/env python3
"""
Generates 4 distinct sculpted, articulated multi-material 3D Blacksmith characters
for ForgeTax Co-op Multiplayer (Android / Desktop):

  0. smith_ember_master   - 赤焰老铁匠 (stout bearded master, goggles, cross-peen ember hammer)
  1. smith_quench_warden  - 淬火女匠   (sleek lamellar cuirass, ponytail braid, monocle, crescent hammer)
  2. smith_jade_artificer - 翠玉机巧匠 (hooded respirator, twin magnifying goggles, gear pack, piston hammer)
  3. smith_arcane_runesmith - 秘纹龙匠 (horned obsidian helm, dragon-scale pauldrons, twin rune maul)

Each character outputs 7 joint-pivoted OBJ/MTL parts under:
  unity-project/Assets/_Project/Resources/Models/Characters/<smith_id>/
    torso.obj  (pivot at waist y=0, extends up to neck ~y=0.62)
    head.obj   (pivot at neck y=0, extends up to crown/helm ~y=0.40)
    arm_l.obj  (pivot at shoulder y=0, extends down to wrist ~(-0.02, -0.44, 0.08))
    arm_r.obj  (pivot at shoulder y=0, extends down to wrist ~(0.02, -0.44, 0.08))
    hammer.obj (pivot at grip y=0, handle runs forward along +Z to head ~z=0.58)
    leg_l.obj  (pivot at hip y=0, extends down to boot sole y=-0.82)
    leg_r.obj  (pivot at hip y=0, extends down to boot sole y=-0.82)
"""
import math
import os
import re
import secrets
import sys

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, SCRIPT_DIR)
import generate_sculpted_relics as gsr

CHAR_ROOT = os.path.join(gsr.REPO, "unity-project/Assets/_Project/Resources/Models/Characters")
ASSETS_DIR = gsr.ASSETS_DIR

CHAR_MTL_COLORS = {
    "skin":         (0.86, 0.66, 0.52),
    "beard_red":    (0.56, 0.24, 0.12),
    "hair_dark":    (0.16, 0.13, 0.12),
    "iron":         (0.46, 0.48, 0.53),
    "dark_iron":    (0.24, 0.26, 0.30),
    "obsidian":     (0.14, 0.12, 0.18),
    "silver":       (0.84, 0.88, 0.94),
    "brass":        (0.86, 0.66, 0.28),
    "gold":         (0.98, 0.80, 0.30),
    "leather":      (0.42, 0.26, 0.14),
    "dark_leather": (0.24, 0.14, 0.09),
    "wood":         (0.50, 0.33, 0.18),
    "cloth_teal":   (0.18, 0.44, 0.48),
    "cloth_jade":   (0.18, 0.46, 0.30),
    "cloth_violet": (0.36, 0.16, 0.46),
    "glow_ember":   (1.00, 0.52, 0.14),
    "glow_cyan":    (0.28, 0.88, 1.00),
    "glow_emerald": (0.26, 0.94, 0.52),
    "glow_arcane":  (0.76, 0.34, 1.00),
}
gsr.MTL_COLORS.update(CHAR_MTL_COLORS)


def part_name(base, mat):
    # Embed material token clearly so BlacksmithModelLibrary.MatchMatKey matches cleanly
    return f"{base}__mat_{mat}"


def add_box(mb, base, mat, center, size, rx=0.0, ry=0.0, rz=0.0, bevel=0.02):
    mb.add_box(part_name(base, mat), mat, center, size, rx=rx, ry=ry, rz=rz, bevel=bevel)


def add_lathe(mb, base, mat, profile, segs=12, center=(0, 0, 0), rx=0.0, ry=0.0, rz=0.0, scale_xz=(1.0, 1.0)):
    mb.add_lathe(part_name(base, mat), mat, profile, segs=segs, center=center, rx=rx, ry=ry, rz=rz, scale_xz=scale_xz)


def add_sphere(mb, base, mat, center, rx_s, ry_s, rz_s, lat=8, lon=12):
    mb.add_sphere(part_name(base, mat), mat, center, rx_s, ry_s, rz_s, lat=lat, lon=lon)


def add_torus(mb, base, mat, major_r, minor_r, center=(0, 0, 0), rx=0.0, ry=0.0, rz=0.0, arc=2.0 * math.pi):
    mb.add_torus(part_name(base, mat), mat, major_r, minor_r, maj_segs=16, min_segs=8, center=center, rx=rx, ry=ry, rz=rz, arc=arc)


def add_tube(mb, base, mat, points, radii, segs=8):
    mb.add_tube(part_name(base, mat), mat, points, radii, segs=segs)


def add_crystal(mb, base, mat, center, height, radius, sides=6, rx=0.0, ry=0.0, rz=0.0):
    mb.add_crystal(part_name(base, mat), mat, center, height, radius, sides=sides, rx=rx, ry=ry, rz=rz)


def build_shared_leg(name, side, boot_mat, trim_mat, plate_mat, knee_glow=None, bulky=1.0):
    mb = gsr.MeshBuilder(name)
    # Thigh (hip y=0 down to knee y=-0.40)
    add_lathe(mb, "thigh", boot_mat,
              [(0.095*bulky, -0.40), (0.115*bulky, -0.20), (0.125*bulky, 0.0)],
              segs=10, center=(0, 0, 0), scale_xz=(1.0, 1.05))
    # Knee guard
    add_box(mb, "knee", plate_mat, (0, -0.40, 0.095*bulky), (0.14*bulky, 0.13, 0.08), rx=0.12, bevel=0.02)
    if knee_glow:
        add_crystal(mb, "kneegem", knee_glow, (0, -0.40, 0.14*bulky), 0.05, 0.025, sides=4, rx=math.pi*0.5)
    # Calf / boot shaft
    add_lathe(mb, "shin", boot_mat,
              [(0.105*bulky, -0.74), (0.095*bulky, -0.56), (0.108*bulky, -0.40)],
              segs=10, center=(0, 0, 0))
    # Shin greave plate & cuff
    add_box(mb, "greave", plate_mat, (0, -0.56, 0.085*bulky), (0.13*bulky, 0.24, 0.05), bevel=0.015)
    add_torus(mb, "cuff", trim_mat, 0.105*bulky, 0.022, center=(0, -0.44, 0))
    # Boot foot + iron toe cap resting at y=-0.82
    add_box(mb, "boot", boot_mat, (0, -0.76, 0.07), (0.18*bulky, 0.12, 0.30), bevel=0.025)
    add_box(mb, "toecap", trim_mat, (0, -0.77, 0.19), (0.17*bulky, 0.09, 0.09), bevel=0.02)
    return mb


def build_shared_arm(name, sleeve_mat, bracer_mat, trim_mat, glove_mat, glow_mat=None, bulky=1.0):
    mb = gsr.MeshBuilder(name)
    # Shoulder joint cap
    add_sphere(mb, "deltoid", sleeve_mat, (0, -0.04, 0), 0.115*bulky, 0.11*bulky, 0.115*bulky)
    # Upper arm slightly forward
    add_tube(mb, "upperarm", sleeve_mat, [(0, -0.04, 0), (0, -0.24, 0.03)], [0.095*bulky, 0.088*bulky], segs=9)
    # Forearm angled slightly forward
    add_tube(mb, "forearm", bracer_mat, [(0, -0.24, 0.03), (0, -0.44, 0.11)], [0.092*bulky, 0.078*bulky], segs=9)
    # Cuff ring
    add_torus(mb, "armband", trim_mat, 0.09*bulky, 0.018, center=(0, -0.25, 0.035), rx=0.25)
    if glow_mat:
        add_torus(mb, "armglow", glow_mat, 0.086*bulky, 0.012, center=(0, -0.35, 0.075), rx=0.35)
    # Gauntlet fist
    add_box(mb, "hand", glove_mat, (0, -0.46, 0.13), (0.115*bulky, 0.11*bulky, 0.13*bulky), bevel=0.025)
    return mb


# =========================================================================
# 0. smith_ember_master — 赤焰老铁匠 (broad bearded master)
# =========================================================================
def build_ember_master():
    parts = {}

    # Torso
    t = gsr.MeshBuilder("ember_torso")
    add_lathe(t, "chest", "iron",
              [(0.23, 0.0), (0.28, 0.24), (0.31, 0.46), (0.24, 0.60)],
              segs=12, scale_xz=(1.18, 0.78))
    # Thick leather apron front & skirt
    add_box(t, "apron_chest", "dark_leather", (0, 0.26, 0.21), (0.34, 0.48, 0.06), bevel=0.018)
    add_box(t, "apron_skirt", "leather", (0, -0.14, 0.19), (0.44, 0.34, 0.06), rx=0.06, bevel=0.018)
    add_box(t, "strap_l", "leather", (-0.16, 0.50, 0.16), (0.07, 0.20, 0.07), rz=0.18, bevel=0.01)
    add_box(t, "strap_r", "leather", (0.16, 0.50, 0.16), (0.07, 0.20, 0.07), rz=-0.18, bevel=0.01)
    # Waist belt & glowing molten buckle
    add_torus(t, "belt", "dark_leather", 0.28, 0.045, center=(0, 0.03, 0), rx=0.0)
    add_box(t, "buckle", "brass", (0, 0.03, 0.25), (0.15, 0.11, 0.06), bevel=0.015)
    add_box(t, "buckle_core", "glow_ember", (0, 0.03, 0.28), (0.08, 0.06, 0.03), bevel=0.008)
    # Heavy asymmetrical ember pauldrons
    add_sphere(t, "pauldron_l", "dark_iron", (-0.36, 0.52, 0.0), 0.17, 0.14, 0.17)
    add_torus(t, "pauldron_trim_l", "glow_ember", 0.15, 0.020, center=(-0.36, 0.48, 0.0), rz=0.35)
    add_sphere(t, "pauldron_r", "brass", (0.35, 0.52, 0.0), 0.15, 0.13, 0.15)
    # Iron tongs tucked on right hip + coal pouch on back
    add_box(t, "back_pouch", "leather", (0, 0.30, -0.24), (0.28, 0.26, 0.14), bevel=0.03)
    add_box(t, "tongs", "iron", (0.30, 0.02, -0.05), (0.05, 0.32, 0.08), rz=0.18, bevel=0.01)
    parts["torso"] = t

    # Head — broad master with braided red beard & brass furnace goggles
    h = gsr.MeshBuilder("ember_head")
    add_lathe(h, "neck", "skin", [(0.11, 0.0), (0.10, 0.09)], segs=10)
    add_sphere(h, "cranium", "skin", (0, 0.23, 0), 0.175, 0.195, 0.185)
    add_box(h, "nose", "skin", (0, 0.22, 0.185), (0.065, 0.075, 0.065), bevel=0.015)
    add_box(h, "brow_l", "beard_red", (-0.07, 0.28, 0.17), (0.09, 0.035, 0.045), rz=-0.12, bevel=0.008)
    add_box(h, "brow_r", "beard_red", (0.07, 0.28, 0.17), (0.09, 0.035, 0.045), rz=0.12, bevel=0.008)
    # Thick layered braided beard
    add_box(h, "mustache", "beard_red", (0, 0.155, 0.175), (0.21, 0.06, 0.07), bevel=0.015)
    add_lathe(h, "beard_main", "beard_red",
              [(0.055, -0.14), (0.135, 0.02), (0.165, 0.15)],
              segs=10, center=(0, 0.0, 0.09), scale_xz=(1.05, 0.72))
    add_torus(h, "beard_ring", "gold", 0.072, 0.018, center=(0, -0.05, 0.10))
    # Hair band + brass goggles on forehead
    add_torus(h, "band", "dark_leather", 0.182, 0.032, center=(0, 0.34, 0))
    add_torus(h, "goggle_l", "brass", 0.055, 0.016, center=(-0.07, 0.35, 0.175), rx=math.pi*0.5)
    add_torus(h, "goggle_r", "brass", 0.055, 0.016, center=(0.07, 0.35, 0.175), rx=math.pi*0.5)
    add_sphere(h, "lens_l", "glow_ember", (-0.07, 0.35, 0.18), 0.042, 0.042, 0.018)
    add_sphere(h, "lens_r", "glow_ember", (0.07, 0.35, 0.18), 0.042, 0.042, 0.018)
    add_sphere(h, "hair_cap", "beard_red", (0, 0.37, -0.02), 0.172, 0.10, 0.182)
    parts["head"] = h

    parts["arm_l"] = build_shared_arm("ember_arm_l", "skin", "dark_iron", "brass", "dark_leather", "glow_ember", bulky=1.18)
    parts["arm_r"] = build_shared_arm("ember_arm_r", "skin", "dark_iron", "brass", "dark_leather", "glow_ember", bulky=1.18)
    parts["leg_l"] = build_shared_leg("ember_leg_l", -1, "dark_leather", "brass", "iron", bulky=1.16)
    parts["leg_r"] = build_shared_leg("ember_leg_r", 1, "dark_leather", "brass", "iron", bulky=1.16)

    # Hammer — Heavy Octagonal Cross-Peen Master Hammer
    hm = gsr.MeshBuilder("ember_hammer")
    add_tube(hm, "handle", "wood", [(0, 0, -0.10), (0, 0, 0.62)], [0.028, 0.032], segs=8)
    add_torus(hm, "grip_ring", "brass", 0.036, 0.010, center=(0, 0, 0.02), rx=math.pi*0.5)
    add_box(hm, "head", "dark_iron", (0, 0, 0.56), (0.34, 0.16, 0.16), bevel=0.028)
    add_box(hm, "face_l", "iron", (-0.19, 0, 0.56), (0.05, 0.175, 0.175), bevel=0.015)
    add_box(hm, "face_r", "iron", (0.19, 0, 0.56), (0.05, 0.175, 0.175), bevel=0.015)
    add_torus(hm, "rune_band", "glow_ember", 0.095, 0.016, center=(0, 0, 0.56), ry=math.pi*0.5)
    parts["hammer"] = hm
    return parts


# =========================================================================
# 1. smith_quench_warden — 淬火女匠 (sleek silver-teal lamellar & ponytail)
# =========================================================================
def build_quench_warden():
    parts = {}

    t = gsr.MeshBuilder("quench_torso")
    add_lathe(t, "cuirass", "cloth_teal",
              [(0.18, 0.0), (0.21, 0.24), (0.25, 0.46), (0.19, 0.60)],
              segs=12, scale_xz=(1.08, 0.74))
    # Layered silver lamellar plates on chest
    add_box(t, "lam_top", "silver", (0, 0.42, 0.16), (0.32, 0.16, 0.07), rx=-0.10, bevel=0.018)
    add_box(t, "lam_mid", "silver", (0, 0.25, 0.15), (0.28, 0.14, 0.06), bevel=0.015)
    add_box(t, "skirt_f", "dark_leather", (0, -0.14, 0.16), (0.30, 0.34, 0.045), rx=0.08, bevel=0.012)
    # Split flowing forge-cloak behind
    add_box(t, "cloak_l", "cloth_teal", (-0.11, 0.02, -0.19), (0.20, 0.78, 0.04), rx=-0.14, rz=-0.06, bevel=0.012)
    add_box(t, "cloak_r", "cloth_teal", (0.11, 0.02, -0.19), (0.20, 0.78, 0.04), rx=-0.14, rz=0.06, bevel=0.012)
    add_torus(t, "collar", "silver", 0.18, 0.032, center=(0, 0.57, 0))
    # Glowing cyan quench vials on belt
    add_crystal(t, "vial_l", "glow_cyan", (-0.23, -0.02, 0.12), 0.16, 0.038, sides=8)
    add_crystal(t, "vial_r", "glow_cyan", (0.23, -0.02, 0.12), 0.16, 0.038, sides=8)
    add_torus(t, "belt", "silver", 0.21, 0.030, center=(0, 0.04, 0))
    add_sphere(t, "pauldron_l", "silver", (-0.29, 0.50, 0), 0.13, 0.10, 0.14)
    add_sphere(t, "pauldron_r", "silver", (0.29, 0.50, 0), 0.13, 0.10, 0.14)
    parts["torso"] = t

    h = gsr.MeshBuilder("quench_head")
    add_lathe(h, "neck", "skin", [(0.085, 0.0), (0.08, 0.10)], segs=10)
    add_sphere(h, "cranium", "skin", (0, 0.23, 0), 0.145, 0.175, 0.160)
    add_sphere(h, "hair", "hair_dark", (0, 0.30, -0.02), 0.158, 0.135, 0.172)
    # High tied ponytail braid sweeping back
    add_torus(h, "hairpin", "brass", 0.065, 0.016, center=(0, 0.34, -0.15), rx=0.45)
    add_tube(h, "ponytail", "hair_dark",
             [(0, 0.34, -0.15), (0, 0.22, -0.26), (0, 0.04, -0.28), (0, -0.10, -0.24)],
             [0.062, 0.056, 0.042, 0.018], segs=8)
    # Glowing cyan quenching monocle over right eye
    add_torus(h, "monocle_rim", "brass", 0.048, 0.012, center=(0.062, 0.24, 0.155), rx=math.pi*0.5)
    add_sphere(h, "monocle_lens", "glow_cyan", (0.062, 0.24, 0.158), 0.036, 0.036, 0.014)
    parts["head"] = h

    parts["arm_l"] = build_shared_arm("quench_arm_l", "cloth_teal", "silver", "brass", "dark_leather", "glow_cyan", bulky=0.90)
    parts["arm_r"] = build_shared_arm("quench_arm_r", "cloth_teal", "silver", "brass", "dark_leather", "glow_cyan", bulky=0.90)
    parts["leg_l"] = build_shared_leg("quench_leg_l", -1, "dark_leather", "silver", "silver", "glow_cyan", bulky=0.92)
    parts["leg_r"] = build_shared_leg("quench_leg_r", 1, "dark_leather", "silver", "silver", "glow_cyan", bulky=0.92)

    # Hammer — Silver-Inlaid Crescent War-Peen Hammer
    hm = gsr.MeshBuilder("quench_hammer")
    add_tube(hm, "handle", "dark_iron", [(0, 0, -0.14), (0, 0, 0.68)], [0.022, 0.026], segs=8)
    add_torus(hm, "pommel", "silver", 0.036, 0.010, center=(0, 0, -0.14), rx=math.pi*0.5)
    add_box(hm, "head", "silver", (0, 0, 0.60), (0.30, 0.11, 0.13), bevel=0.025)
    add_crystal(hm, "peen", "silver", (-0.22, 0, 0.60), 0.14, 0.065, sides=4, rz=math.pi*0.5)
    add_sphere(hm, "core", "glow_cyan", (0, 0, 0.60), 0.075, 0.075, 0.075)
    parts["hammer"] = hm
    return parts


# =========================================================================
# 2. smith_jade_artificer — 翠玉机巧匠 (hooded goggles, respirator, gear pack)
# =========================================================================
def build_jade_artificer():
    parts = {}

    t = gsr.MeshBuilder("jade_torso")
    add_lathe(t, "coat", "cloth_jade",
              [(0.22, 0.0), (0.24, 0.22), (0.27, 0.46), (0.22, 0.58)],
              segs=12, scale_xz=(1.12, 0.78))
    add_box(t, "coat_tail", "cloth_jade", (0, -0.14, 0.0), (0.44, 0.30, 0.30), bevel=0.03)
    # Cross leather bandolier + brass buckle
    add_box(t, "bandolier", "leather", (0, 0.28, 0.18), (0.09, 0.58, 0.06), rz=0.58, bevel=0.012)
    add_torus(t, "belt", "leather", 0.25, 0.038, center=(0, 0.04, 0))
    # Glowing jade belt lantern
    add_crystal(t, "lantern", "glow_emerald", (-0.25, -0.04, 0.16), 0.15, 0.055, sides=6)
    # Clockwork brass gear shoulder wheel on left
    add_torus(t, "gear_l", "brass", 0.16, 0.028, center=(-0.33, 0.50, 0), ry=math.pi*0.5)
    add_sphere(t, "pauldron_r", "brass", (0.31, 0.50, 0), 0.13, 0.12, 0.14)
    # Compact bellows / clockwork gear pack on back
    add_box(t, "pack", "dark_iron", (0, 0.30, -0.26), (0.32, 0.38, 0.18), bevel=0.03)
    add_torus(t, "pack_gear", "brass", 0.12, 0.024, center=(0, 0.32, -0.37), rx=math.pi*0.5)
    add_sphere(t, "pack_core", "glow_emerald", (0, 0.32, -0.36), 0.06, 0.06, 0.04)
    parts["torso"] = t

    h = gsr.MeshBuilder("jade_head")
    add_lathe(h, "neck", "dark_leather", [(0.10, 0.0), (0.09, 0.10)], segs=10)
    # Pointed forge hood enclosing head
    add_lathe(h, "hood", "cloth_jade",
              [(0.17, 0.08), (0.19, 0.24), (0.16, 0.38), (0.04, 0.46)],
              segs=12, center=(0, 0, -0.02), scale_xz=(1.02, 1.15))
    # Lower leather respirator mask
    add_box(h, "mask", "dark_leather", (0, 0.16, 0.14), (0.20, 0.12, 0.10), bevel=0.025)
    add_torus(h, "filter", "brass", 0.042, 0.014, center=(0, 0.14, 0.195), rx=math.pi*0.5)
    # Twin brass magnifying goggles (glowing emerald lenses)
    add_torus(h, "goggle_l", "brass", 0.056, 0.016, center=(-0.068, 0.265, 0.155), rx=math.pi*0.5)
    add_torus(h, "goggle_r", "brass", 0.056, 0.016, center=(0.068, 0.265, 0.155), rx=math.pi*0.5)
    add_sphere(h, "lens_l", "glow_emerald", (-0.068, 0.265, 0.165), 0.044, 0.044, 0.022)
    add_sphere(h, "lens_r", "glow_emerald", (0.068, 0.265, 0.165), 0.044, 0.044, 0.022)
    parts["head"] = h

    parts["arm_l"] = build_shared_arm("jade_arm_l", "cloth_jade", "brass", "dark_iron", "dark_leather", "glow_emerald", bulky=1.02)
    parts["arm_r"] = build_shared_arm("jade_arm_r", "cloth_jade", "brass", "dark_iron", "dark_leather", "glow_emerald", bulky=1.02)
    parts["leg_l"] = build_shared_leg("jade_leg_l", -1, "leather", "brass", "dark_iron", bulky=1.02)
    parts["leg_r"] = build_shared_leg("jade_leg_r", 1, "leather", "brass", "dark_iron", bulky=1.02)

    # Hammer — Brass-Caged Clockwork Piston Hammer
    hm = gsr.MeshBuilder("jade_hammer")
    add_tube(hm, "handle", "wood", [(0, 0, -0.10), (0, 0, 0.62)], [0.026, 0.030], segs=8)
    add_box(hm, "frame_top", "brass", (0, 0.085, 0.56), (0.30, 0.04, 0.15), bevel=0.01)
    add_box(hm, "frame_bot", "brass", (0, -0.085, 0.56), (0.30, 0.04, 0.15), bevel=0.01)
    add_box(hm, "piston_l", "iron", (-0.17, 0, 0.56), (0.07, 0.15, 0.15), bevel=0.018)
    add_box(hm, "piston_r", "iron", (0.17, 0, 0.56), (0.07, 0.15, 0.15), bevel=0.018)
    add_sphere(hm, "core", "glow_emerald", (0, 0, 0.56), 0.095, 0.075, 0.075)
    parts["hammer"] = hm
    return parts


# =========================================================================
# 3. smith_arcane_runesmith — 秘纹龙匠 (horned obsidian helm & twin rune maul)
# =========================================================================
def build_arcane_runesmith():
    parts = {}

    t = gsr.MeshBuilder("arcane_torso")
    add_lathe(t, "plate", "obsidian",
              [(0.23, 0.0), (0.28, 0.25), (0.33, 0.48), (0.24, 0.62)],
              segs=12, scale_xz=(1.20, 0.82))
    # Fluted violet chest crest & waist tabard
    add_crystal(t, "chest_rune", "glow_arcane", (0, 0.36, 0.24), 0.20, 0.065, sides=4, rx=0.05)
    add_box(t, "tabard", "cloth_violet", (0, -0.16, 0.20), (0.30, 0.38, 0.05), rx=0.06, bevel=0.015)
    add_torus(t, "belt", "gold", 0.27, 0.036, center=(0, 0.03, 0))
    # Tall spiked dragon collar
    add_crystal(t, "collar_l", "obsidian", (-0.20, 0.62, -0.06), 0.22, 0.065, sides=4, rz=0.38)
    add_crystal(t, "collar_r", "obsidian", (0.20, 0.62, -0.06), 0.22, 0.065, sides=4, rz=-0.38)
    # Jagged dragon-scale pauldrons
    add_sphere(t, "pauldron_l", "obsidian", (-0.38, 0.52, 0), 0.18, 0.14, 0.18)
    add_crystal(t, "spike_l", "gold", (-0.48, 0.58, 0), 0.18, 0.05, sides=4, rz=0.85)
    add_sphere(t, "pauldron_r", "obsidian", (0.38, 0.52, 0), 0.18, 0.14, 0.18)
    add_crystal(t, "spike_r", "gold", (0.48, 0.58, 0), 0.18, 0.05, sides=4, rz=-0.85)
    add_box(t, "back_mantle", "cloth_violet", (0, 0.18, -0.26), (0.40, 0.56, 0.05), rx=-0.16, bevel=0.015)
    parts["torso"] = t

    h = gsr.MeshBuilder("arcane_head")
    add_lathe(h, "neck", "dark_iron", [(0.11, 0.0), (0.10, 0.10)], segs=10)
    # Full obsidian dragon-forge helm
    add_lathe(h, "helm", "obsidian",
              [(0.16, 0.08), (0.19, 0.24), (0.17, 0.36), (0.08, 0.42)],
              segs=10, scale_xz=(1.0, 1.08))
    add_box(h, "crest", "gold", (0, 0.40, 0.0), (0.055, 0.10, 0.34), bevel=0.015)
    # Glowing violet T-visor slit
    add_box(h, "visor_h", "glow_arcane", (0, 0.25, 0.182), (0.21, 0.042, 0.03), bevel=0.008)
    add_box(h, "visor_v", "glow_arcane", (0, 0.20, 0.182), (0.042, 0.11, 0.03), bevel=0.008)
    # Swept curved twin horns
    add_tube(h, "horn_l", "gold",
             [(-0.14, 0.31, 0.02), (-0.28, 0.40, -0.04), (-0.34, 0.54, -0.14)],
             [0.052, 0.036, 0.012], segs=8)
    add_tube(h, "horn_r", "gold",
             [(0.14, 0.31, 0.02), (0.28, 0.40, -0.04), (0.34, 0.54, -0.14)],
             [0.052, 0.036, 0.012], segs=8)
    parts["head"] = h

    parts["arm_l"] = build_shared_arm("arcane_arm_l", "obsidian", "obsidian", "gold", "dark_iron", "glow_arcane", bulky=1.16)
    parts["arm_r"] = build_shared_arm("arcane_arm_r", "obsidian", "obsidian", "gold", "dark_iron", "glow_arcane", bulky=1.16)
    parts["leg_l"] = build_shared_leg("arcane_leg_l", -1, "obsidian", "gold", "obsidian", "glow_arcane", bulky=1.15)
    parts["leg_r"] = build_shared_leg("arcane_leg_r", 1, "obsidian", "gold", "obsidian", "glow_arcane", bulky=1.15)

    # Hammer — Twin-Headed Obsidian Rune Maul
    hm = gsr.MeshBuilder("arcane_hammer")
    add_tube(hm, "handle", "dark_iron", [(0, 0, -0.14), (0, 0, 0.66)], [0.028, 0.032], segs=8)
    add_box(hm, "core_block", "obsidian", (0, 0, 0.58), (0.38, 0.17, 0.17), bevel=0.025)
    add_crystal(hm, "spike_l", "glow_arcane", (-0.24, 0, 0.58), 0.12, 0.085, sides=6, rz=math.pi*0.5)
    add_crystal(hm, "spike_r", "glow_arcane", (0.24, 0, 0.58), 0.12, 0.085, sides=6, rz=-math.pi*0.5)
    add_torus(hm, "gold_band", "gold", 0.105, 0.016, center=(0, 0, 0.58), ry=math.pi*0.5)
    parts["hammer"] = hm
    return parts


def ensure_folder_meta(folder_path, used_guids):
    meta = folder_path + ".meta"
    if os.path.exists(meta):
        return
    g = secrets.token_hex(16)
    while g in used_guids:
        g = secrets.token_hex(16)
    used_guids.add(g)
    with open(meta, "w", encoding="utf-8") as f:
        f.write(f"""fileFormatVersion: 2
guid: {g}
folderAsset: yes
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

    os.makedirs(CHAR_ROOT, exist_ok=True)
    ensure_folder_meta(CHAR_ROOT, used_guids)

    archetypes = [
        ("smith_ember_master", build_ember_master),
        ("smith_quench_warden", build_quench_warden),
        ("smith_jade_artificer", build_jade_artificer),
        ("smith_arcane_runesmith", build_arcane_runesmith),
    ]

    total_bytes = 0
    total_objs = 0
    for cid, builder in archetypes:
        cdir = os.path.join(CHAR_ROOT, cid)
        os.makedirs(cdir, exist_ok=True)
        ensure_folder_meta(cdir, used_guids)
        parts = builder()
        char_tris = 0
        for part, mb in parts.items():
            obj_path = os.path.join(cdir, f"{part}.obj")
            mtl_path = os.path.join(cdir, f"{part}.mtl")
            tris, sz = mb.write(obj_path, mtl_path)
            gsr.write_obj_meta_if_missing(obj_path, used_guids)
            char_tris += tris
            total_bytes += sz
            total_objs += 1
        print(f"  {cid:26s} parts={len(parts)}  tris={char_tris:4d}")
    print(f"Generated {total_objs} OBJ parts across {len(archetypes)} distinct blacksmiths ({total_bytes/1024:.1f} KB total)")


if __name__ == "__main__":
    main()
