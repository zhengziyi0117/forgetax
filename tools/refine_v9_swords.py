#!/usr/bin/env python3
"""v9 1:1 sword sprite precision fix pass for ForgeTax replica.

Redraws/enhances the exact swords flagged in v8 review against /workspace/sword_refs_sheet_big.png:
- HIGH 2a: Sawblade family (all 6 tiers: single saw -> open U-shaped dual chainsaw with exposed gears -> massive dual-loop multi-gear chainsaw)
- HIGH 2b: Runeblade tiers 3-5 (overcharged_blade, archmages_arcane_engine, reality_cracking_blade: split double-lobed diamond-leaf blade + 3D tilted arcane rings + floating rune tablets)
- HIGH 2c: Holy tiers 4-6 (blade_of_the_worthy_king, sword_of_the_promised_dawn, excalibur: cool silver-white multi-faceted broad steel + crisp golden-orange edge rim + tiered wings & sunburst halo)
- MED 3: 6 individual swords (frozen_tuna, kraken_tentacle, leviathans_fang, angry_hunk_of_metal, sovereign_of_blades, tree_that_holds_the_world vs yggdrasil)
- MED 4d: Coral translucency subsurface boost on coral_altar_blade & coral_altar_blade_rainbow
- Syncs all 79 PNGs identically across all 3 Unity/preview directories and verifies 0 MD5 mismatches.
"""
from __future__ import annotations
import hashlib
import math
import os
import shutil
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from refine_v8_swords import (
    W,
    H,
    OUT_DIRS,
    save_all,
    add_soft_outline,
    shade_3d_rgba,
    draw_3d_tube_stroke,
    draw_3d_leaf_canopy,
    draw_glow,
    draw_standard_hilt,
    paint_coral_altar_blade,
    paint_coral_altar_rainbow,
)

# ============================================================================
# SHARED V9 GEOMETRY HELPERS
# ============================================================================

def rot_pt(x: float, y: float, cx: float, cy: float, ang_rad: float) -> tuple[float, float]:
    dx, dy = x - cx, y - cy
    ca, sa = math.cos(ang_rad), math.sin(ang_rad)
    return (cx + dx * ca - dy * sa, cy + dx * sa + dy * ca)


def draw_gear(
    img: Image.Image,
    cx: float,
    cy: float,
    outer_r: float,
    inner_r: float,
    hole_r: float,
    teeth: int = 12,
    spokes: int = 5,
    rim_col=(172, 178, 188, 255),
    rim_hi=(222, 228, 238, 255),
    rim_dark=(62, 66, 76, 255),
    hub_col=(196, 152, 74, 255),
    angle_deg: float = 0.0,
):
    """Draw a crisp 3D-shaded spoked mechanical gear."""
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    base_ang = math.radians(angle_deg)
    tooth_h = max(6.0, outer_r * 0.22)
    root_r = outer_r - tooth_h

    pts = []
    for i in range(teeth):
        a0 = base_ang + (2 * math.pi * i) / teeth
        step = (2 * math.pi) / teeth
        a1 = a0 + step * 0.16
        a2 = a0 + step * 0.34
        a3 = a0 + step * 0.62
        a4 = a0 + step * 0.80
        pts.append((cx + root_r * math.cos(a0), cy + root_r * math.sin(a0)))
        pts.append((cx + outer_r * math.cos(a1), cy + outer_r * math.sin(a1)))
        pts.append((cx + outer_r * math.cos(a2), cy + outer_r * math.sin(a2)))
        pts.append((cx + root_r * math.cos(a3), cy + root_r * math.sin(a3)))
        pts.append((cx + root_r * math.cos(a4), cy + root_r * math.sin(a4)))
    d.polygon(pts, fill=rim_col, outline=rim_dark)

    d.ellipse([cx - inner_r, cy - inner_r, cx + inner_r, cy + inner_r], fill=(28, 26, 30, 235))
    ring_inner = inner_r * 0.88
    d.ellipse([cx - inner_r, cy - inner_r, cx + inner_r, cy + inner_r], outline=rim_hi, width=3)
    for s in range(spokes):
        sa = base_ang + (2 * math.pi * s) / spokes
        x1 = cx + ring_inner * math.cos(sa)
        y1 = cy + ring_inner * math.sin(sa)
        d.line([(cx, cy), (x1, y1)], fill=rim_col, width=max(5, int(outer_r * 0.13)))
        d.line([(cx, cy), (x1, y1)], fill=rim_hi, width=max(2, int(outer_r * 0.04)))

    hub_r = max(hole_r * 1.45, outer_r * 0.24)
    d.ellipse([cx - hub_r, cy - hub_r, cx + hub_r, cy + hub_r], fill=hub_col, outline=rim_dark, width=2)
    d.ellipse([cx - hole_r, cy - hole_r, cx + hole_r, cy + hole_r], fill=(34, 32, 38, 255), outline=(230, 210, 150, 255), width=2)

    shaded = shade_3d_rgba(layer, relief=14.0, metallic=0.80, shininess=38.0, spec_strength=0.45, rim_strength=0.22, ao_strength=0.28)
    img.alpha_composite(shaded)


def draw_chainsaw_bar(
    img: Image.Image,
    cx: float,
    y_top: float,
    y_bot: float,
    bar_w: float,
    teeth_left: bool = True,
    teeth_right: bool = True,
    tooth_len: float = 28.0,
    tooth_pitch: float = 34.0,
    shroud_side: str | None = None,
    shroud_col=(156, 36, 40, 255),
    top_teeth: bool = True,
):
    """Draw a vertical industrial chainsaw bar with metallic bevel teeth and optional crimson outer shroud."""
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    hw = bar_w * 0.5

    y = y_top + 18
    while y < y_bot - 14:
        if teeth_left:
            t_pts = [
                (cx - hw + 2, y - tooth_pitch * 0.30),
                (cx - hw - tooth_len, y - tooth_pitch * 0.14),
                (cx - hw - tooth_len * 0.32, y + tooth_pitch * 0.24),
                (cx - hw + 2, y + tooth_pitch * 0.28),
            ]
            d.polygon(t_pts, fill=(196, 206, 220, 255), outline=(42, 46, 56, 255))
            d.line([t_pts[0], t_pts[1]], fill=(244, 248, 255, 255), width=2)
        if teeth_right:
            t_pts = [
                (cx + hw - 2, y - tooth_pitch * 0.30),
                (cx + hw + tooth_len, y - tooth_pitch * 0.14),
                (cx + hw + tooth_len * 0.32, y + tooth_pitch * 0.24),
                (cx + hw - 2, y + tooth_pitch * 0.28),
            ]
            d.polygon(t_pts, fill=(182, 192, 208, 255), outline=(42, 46, 56, 255))
            d.line([t_pts[0], t_pts[1]], fill=(238, 244, 252, 255), width=2)
        y += tooth_pitch

    if top_teeth:
        tip_pts = [
            (cx - hw * 0.7, y_top + 8),
            (cx - 2, y_top - tooth_len * 1.05),
            (cx + hw * 0.8, y_top + 8),
        ]
        d.polygon(tip_pts, fill=(214, 222, 234, 255), outline=(38, 42, 50, 255))
        d.polygon([tip_pts[0], tip_pts[1], (cx, y_top + 8)], fill=(242, 246, 255, 255))

    d.rounded_rectangle(
        [cx - hw, y_top, cx + hw, y_bot],
        radius=int(hw * 0.45),
        fill=(48, 52, 62, 255),
        outline=(24, 26, 32, 255),
        width=3,
    )
    slot_w = max(4.0, bar_w * 0.22)
    d.rectangle([cx - slot_w * 0.5, y_top + 22, cx + slot_w * 0.5, y_bot - 18], fill=(24, 26, 34, 255))
    ry = y_top + 38
    while ry < y_bot - 26:
        d.ellipse([cx - 5, ry - 5, cx + 5, ry + 5], fill=(150, 158, 170, 255), outline=(28, 30, 36, 255))
        ry += 56

    if shroud_side == "left":
        s_pts = [
            (cx - hw - 16, y_top + 16),
            (cx - hw + 6, y_top - 10),
            (cx - hw + 6, y_bot - 10),
            (cx - hw - 24, y_bot - 30),
        ]
        d.polygon(s_pts, fill=shroud_col, outline=(52, 16, 18, 255))
        d.line([(cx - hw - 10, y_top + 22), (cx - hw - 16, y_bot - 34)], fill=(224, 96, 98, 220), width=3)
    elif shroud_side == "right":
        s_pts = [
            (cx + hw - 6, y_top - 10),
            (cx + hw + 16, y_top + 16),
            (cx + hw + 24, y_bot - 30),
            (cx + hw - 6, y_bot - 10),
        ]
        d.polygon(s_pts, fill=shroud_col, outline=(52, 16, 18, 255))
        d.line([(cx + hw + 10, y_top + 22), (cx + hw + 16, y_bot - 34)], fill=(224, 96, 98, 220), width=3)

    sp_r = hw * 0.72
    d.ellipse([cx - sp_r, y_top + 4, cx + sp_r, y_top + 4 + sp_r * 2], fill=(168, 174, 186, 255), outline=(34, 38, 46, 255), width=2)
    d.ellipse([cx - sp_r * 0.4, y_top + 4 + sp_r * 0.6, cx + sp_r * 0.4, y_top + 4 + sp_r * 1.4], fill=(208, 162, 78, 255))

    shaded = shade_3d_rgba(layer, relief=15.0, metallic=0.78, shininess=36.0, spec_strength=0.45, rim_strength=0.22, ao_strength=0.28)
    img.alpha_composite(shaded)


def draw_brass_rod(img: Image.Image, x0: float, y0: float, x1: float, y1: float, radius: float = 7.0):
    """Draw a 3D golden-brass hydraulic drive rod with steel end collars."""
    arr = np.zeros((H, W, 4), dtype=np.float32)
    draw_3d_tube_stroke(
        arr,
        [(x0, y0, radius), (x1, y1, radius)],
        base_rgb=(212, 164, 68),
        hi_rgb=(252, 228, 146),
        sh_rgb=(98, 68, 24),
    )
    rod = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(rod)
    for px, py in [(x0, y0), (x1, y1)]:
        cr = radius * 1.45
        d.ellipse([px - cr, py - cr, px + cr, py + cr], fill=(176, 184, 196, 255), outline=(34, 38, 46, 255), width=2)
        d.ellipse([px - cr * 0.4, py - cr * 0.4, px + cr * 0.4, py + cr * 0.4], fill=(60, 64, 72, 255))
    img.alpha_composite(rod)


def draw_industrial_hilt(img: Image.Image, cx: int = 256, y_guard_bot: int = 770):
    """Industrial dark-steel handle with ribbed grip and heavy flanged pommel (for Sawblade family)."""
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.polygon([
        (cx - 58, y_guard_bot - 16),
        (cx + 58, y_guard_bot - 16),
        (cx + 34, y_guard_bot + 26),
        (cx - 34, y_guard_bot + 26),
    ], fill=(46, 50, 58, 255), outline=(22, 24, 28, 255))
    gw = 19
    d.rectangle([cx - gw, y_guard_bot + 24, cx + gw, y_guard_bot + 148], fill=(68, 60, 58, 255), outline=(24, 22, 24, 255), width=2)
    for ry in range(y_guard_bot + 34, y_guard_bot + 142, 16):
        d.rectangle([cx - gw - 2, ry, cx + gw + 2, ry + 5], fill=(44, 42, 46, 255))
    d.polygon([
        (cx - 30, y_guard_bot + 146),
        (cx + 30, y_guard_bot + 146),
        (cx + 36, y_guard_bot + 172),
        (cx - 36, y_guard_bot + 172),
    ], fill=(96, 102, 114, 255), outline=(24, 26, 32, 255))
    shaded = shade_3d_rgba(layer, relief=14.0, metallic=0.72, shininess=30.0, spec_strength=0.40, rim_strength=0.20, ao_strength=0.28)
    img.alpha_composite(shaded)


# ============================================================================
# 1. HIGH 2a — SAWBLADE FAMILY (ALL 6 TIERS)
# ============================================================================

def paint_sawblade_tier(tier: int) -> Image.Image:
    """Paint Sawblade tiers 1..6 matching /workspace/sword_refs_sheet_big.png."""
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cx = 256

    if tier == 1:
        draw_industrial_hilt(img, cx, 770)
        draw_chainsaw_bar(img, cx, 116, 680, bar_w=52, teeth_left=True, teeth_right=True, tooth_len=32, tooth_pitch=36)
        base = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(base)
        d.polygon([(cx - 46, 668), (cx + 46, 668), (cx + 54, 756), (cx - 54, 756)], fill=(142, 36, 40, 255), outline=(36, 16, 18, 255))
        d.rectangle([cx - 56, 742, cx + 56, 766], fill=(64, 68, 78, 255), outline=(24, 26, 32, 255), width=2)
        img.alpha_composite(shade_3d_rgba(base, relief=14.0, metallic=0.65))
        draw_gear(img, cx, 694, outer_r=42, inner_r=28, hole_r=9, teeth=10, spokes=5, angle_deg=12)

    elif tier == 2:
        draw_industrial_hilt(img, cx, 776)
        draw_chainsaw_bar(img, cx + 8, 108, 650, bar_w=58, teeth_left=True, teeth_right=True, tooth_len=34, tooth_pitch=36, shroud_side="right")
        base = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(base)
        d.polygon([
            (cx - 78, 646), (cx + 68, 634),
            (cx + 72, 750), (cx + 46, 776),
            (cx - 48, 776), (cx - 72, 744),
        ], fill=(154, 38, 42, 255), outline=(42, 16, 18, 255))
        d.rectangle([cx - 64, 738, cx + 60, 764], fill=(68, 74, 84, 255), outline=(24, 26, 32, 255), width=2)
        for bx in (cx - 52, cx - 18, cx + 18, cx + 48):
            d.ellipse([bx - 5, 746, bx + 5, 756], fill=(190, 196, 208, 255))
        img.alpha_composite(shade_3d_rgba(base, relief=15.0, metallic=0.68))
        draw_gear(img, cx - 44, 676, outer_r=52, inner_r=36, hole_r=11, teeth=12, spokes=6, angle_deg=8)
        draw_gear(img, cx + 32, 652, outer_r=34, inner_r=22, hole_r=8, teeth=10, spokes=5, hub_col=(214, 170, 78, 255), angle_deg=24)
        draw_brass_rod(img, cx - 44, 676, cx - 10, 540, radius=7.0)

    elif tier == 3:
        draw_industrial_hilt(img, cx, 780)
        draw_chainsaw_bar(img, cx - 64, 114, 646, bar_w=46, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=34)
        draw_chainsaw_bar(img, cx + 64, 164, 646, bar_w=46, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=34)
        base = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(base)
        d.polygon([
            (cx - 98, 636), (cx + 98, 642),
            (cx + 86, 754), (cx + 52, 782),
            (cx - 52, 782), (cx - 88, 750),
        ], fill=(158, 38, 42, 255), outline=(40, 14, 16, 255))
        d.polygon([(cx - 82, 742), (cx + 82, 742), (cx + 54, 782), (cx - 54, 782)], fill=(48, 52, 62, 255), outline=(22, 24, 30, 255))
        img.alpha_composite(shade_3d_rgba(base, relief=16.0, metallic=0.68))
        draw_gear(img, cx - 54, 634, outer_r=64, inner_r=45, hole_r=13, teeth=14, spokes=6, angle_deg=5)
        draw_gear(img, cx + 52, 642, outer_r=48, inner_r=33, hole_r=10, teeth=12, spokes=5, angle_deg=20)
        draw_brass_rod(img, cx - 54, 634, cx - 72, 476, radius=8.0)

    elif tier == 4:
        draw_industrial_hilt(img, cx, 784)
        draw_chainsaw_bar(img, cx - 78, 102, 650, bar_w=46, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=33, shroud_side="left")
        draw_chainsaw_bar(img, cx + 78, 184, 650, bar_w=46, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=33, shroud_side="right")
        base = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(base)
        d.polygon([
            (cx - 108, 630), (cx + 108, 636),
            (cx + 96, 756), (cx + 56, 786),
            (cx - 56, 786), (cx - 98, 752),
        ], fill=(50, 54, 64, 255), outline=(22, 24, 30, 255))
        d.polygon([
            (cx - 96, 650), (cx - 6, 650),
            (cx - 20, 742), (cx - 88, 738),
        ], fill=(164, 38, 42, 255), outline=(44, 14, 16, 255))
        img.alpha_composite(shade_3d_rgba(base, relief=16.0, metallic=0.72))
        draw_gear(img, cx - 64, 622, outer_r=44, inner_r=30, hole_r=9, teeth=10, spokes=5, angle_deg=14)
        draw_gear(img, cx + 28, 686, outer_r=64, inner_r=45, hole_r=13, teeth=14, spokes=6, angle_deg=6)
        draw_gear(img, cx + 82, 628, outer_r=38, inner_r=25, hole_r=8, teeth=10, spokes=5, hub_col=(218, 174, 82, 255), angle_deg=26)
        draw_brass_rod(img, cx + 44, 676, cx + 74, 492, radius=7.5)
        draw_brass_rod(img, cx - 64, 622, cx - 96, 488, radius=7.0)

    elif tier == 5:
        draw_industrial_hilt(img, cx, 792)
        bridge = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        bd = ImageDraw.Draw(bridge)
        bd.rounded_rectangle([cx - 110, 96, cx + 110, 146], radius=20, fill=(48, 52, 62, 255), outline=(22, 24, 30, 255), width=3)
        bd.rectangle([cx - 72, 110, cx + 72, 128], fill=(166, 40, 44, 255), outline=(48, 16, 18, 255), width=2)
        img.alpha_composite(shade_3d_rgba(bridge, relief=15.0, metallic=0.75))

        draw_chainsaw_bar(img, cx - 84, 122, 650, bar_w=46, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=33, top_teeth=False)
        draw_chainsaw_bar(img, cx + 84, 122, 650, bar_w=46, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=33, top_teeth=False)

        base = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(base)
        d.rectangle([cx - 96, 566, cx + 96, 600], fill=(154, 38, 42, 255), outline=(36, 14, 16, 255), width=2)
        d.polygon([
            (cx - 116, 616), (cx + 116, 616),
            (cx + 98, 756), (cx + 56, 794),
            (cx - 56, 794), (cx - 98, 756),
        ], fill=(46, 50, 60, 255), outline=(20, 22, 28, 255))
        d.polygon([(cx - 88, 718), (cx + 88, 718), (cx + 68, 766), (cx - 68, 766)], fill=(152, 36, 40, 255))
        img.alpha_composite(shade_3d_rgba(base, relief=16.0, metallic=0.74))

        draw_gear(img, cx, 686, outer_r=76, inner_r=54, hole_r=15, teeth=16, spokes=6, angle_deg=0)
        draw_gear(img, cx - 84, 608, outer_r=48, inner_r=33, hole_r=10, teeth=12, spokes=5, angle_deg=15)
        draw_gear(img, cx + 84, 608, outer_r=48, inner_r=33, hole_r=10, teeth=12, spokes=5, angle_deg=30)
        draw_brass_rod(img, cx - 84, 580, cx - 102, 388, radius=9.0)
        draw_brass_rod(img, cx + 84, 580, cx + 102, 388, radius=9.0)

    else:
        draw_industrial_hilt(img, cx, 796)
        draw_glow(
            img,
            lambda gd: gd.ellipse([cx - 115, 620, cx + 115, 760], fill=(255, 118, 28, 190)),
            blur=24.0,
        )

        draw_chainsaw_bar(img, cx - 134, 412, 626, bar_w=30, teeth_left=True, teeth_right=False, tooth_len=24, tooth_pitch=30, shroud_side=None)
        draw_chainsaw_bar(img, cx + 134, 428, 626, bar_w=30, teeth_left=False, teeth_right=True, tooth_len=24, tooth_pitch=30, shroud_side=None)

        draw_chainsaw_bar(img, cx - 76, 94, 650, bar_w=48, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=32, shroud_side="left")
        draw_chainsaw_bar(img, cx + 76, 128, 650, bar_w=48, teeth_left=True, teeth_right=True, tooth_len=28, tooth_pitch=32, shroud_side="right")

        base = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(base)
        d.polygon([
            (cx - 144, 616), (cx + 144, 616),
            (cx + 116, 754), (cx + 60, 798),
            (cx - 60, 798), (cx - 116, 754),
        ], fill=(42, 46, 56, 255), outline=(18, 20, 26, 255))
        d.polygon([(cx - 122, 668), (cx + 122, 668), (cx + 92, 744), (cx - 92, 744)], fill=(158, 36, 40, 255), outline=(38, 14, 16, 255))
        img.alpha_composite(shade_3d_rgba(base, relief=16.0, metallic=0.76))

        core = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        cd = ImageDraw.Draw(core)
        cd.ellipse([cx - 88, 652, cx + 88, 746], fill=(255, 134, 34, 235))
        cd.ellipse([cx - 56, 672, cx + 56, 728], fill=(255, 224, 118, 245))
        img.alpha_composite(core.filter(ImageFilter.GaussianBlur(6.0)))

        draw_gear(img, cx - 104, 636, outer_r=64, inner_r=45, hole_r=13, teeth=14, spokes=6, angle_deg=6)
        draw_gear(img, cx + 100, 646, outer_r=56, inner_r=38, hole_r=11, teeth=12, spokes=6, hub_col=(236, 178, 76, 255), angle_deg=18)
        draw_gear(img, cx - 12, 694, outer_r=58, inner_r=40, hole_r=12, teeth=14, spokes=6, rim_col=(204, 168, 92, 255), rim_hi=(248, 224, 148, 255), angle_deg=10)
        draw_gear(img, cx + 44, 718, outer_r=36, inner_r=24, hole_r=8, teeth=10, spokes=5, angle_deg=24)
        draw_gear(img, cx - 54, 734, outer_r=34, inner_r=22, hole_r=8, teeth=10, spokes=5, angle_deg=32)

        draw_brass_rod(img, cx - 104, 636, cx - 84, 468, radius=7.5)
        draw_brass_rod(img, cx + 100, 646, cx + 82, 488, radius=7.5)
        draw_brass_rod(img, cx - 12, 694, cx + 100, 646, radius=6.5)

    return add_soft_outline(img, color=(14, 12, 14, 225), radius=3)


# ============================================================================
# 2. HIGH 2b — RUNEBLADE TIERS 3-5 (SPLIT DOUBLE-LOBED DIAMOND-LEAF + 3D RINGS)
# ============================================================================

def draw_tilted_orbit_ring(
    back_img: Image.Image,
    front_img: Image.Image,
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    tilt_deg: float,
    width: int = 8,
    gold_col=(224, 180, 78, 255),
    hi_col=(255, 236, 164, 255),
    dark_col=(96, 68, 24, 255),
    beads: int = 6,
):
    """Draw a 3D tilted golden arcane orbit ring split into back half (behind blade) and front half (in front)."""
    tilt = math.radians(tilt_deg)
    n = 72
    pts = []
    for i in range(n + 1):
        t = (2 * math.pi * i) / n
        lx = rx * math.cos(t)
        ly = ry * math.sin(t)
        px = cx + lx * math.cos(tilt) - ly * math.sin(tilt)
        py = cy + lx * math.sin(tilt) + ly * math.cos(tilt)
        pts.append((px, py, math.sin(t)))

    db = ImageDraw.Draw(back_img)
    df = ImageDraw.Draw(front_img)
    for i in range(n):
        p0, p1 = pts[i], pts[i + 1]
        is_front = (p0[2] + p1[2]) >= 0.0
        target = df if is_front else db
        c_main = gold_col if is_front else (152, 118, 48, 235)
        c_hi = hi_col if is_front else (196, 162, 86, 220)
        target.line([(p0[0], p0[1]), (p1[0], p1[1])], fill=dark_col, width=width + 4)
        target.line([(p0[0], p0[1]), (p1[0], p1[1])], fill=c_main, width=width)
        target.line([(p0[0], p0[1]), (p1[0], p1[1])], fill=c_hi, width=max(2, width // 3))

    for b in range(beads):
        t = (2 * math.pi * b) / beads + 0.35
        lx = rx * math.cos(t)
        ly = ry * math.sin(t)
        px = cx + lx * math.cos(tilt) - ly * math.sin(tilt)
        py = cy + lx * math.sin(tilt) + ly * math.cos(tilt)
        target = df if math.sin(t) >= 0.0 else db
        r = 6 if math.sin(t) >= 0.0 else 4
        target.ellipse([px - r - 2, py - r - 2, px + r + 2, py + r + 2], fill=(42, 68, 92, 240))
        target.ellipse([px - r, py - r, px + r, py + r], fill=(116, 246, 255, 255))


def draw_rune_tablet(img: Image.Image, cx: float, cy: float, w: float = 34, h: float = 44, tilt_deg: float = 0.0, glyph: int = 0):
    """Draw a floating dark obsidian arcane rune tablet with glowing cyan glyph."""
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    ang = math.radians(tilt_deg)
    hw, hh = w * 0.5, h * 0.5
    corners = [
        rot_pt(cx - hw, cy - hh + 4, cx, cy, ang),
        rot_pt(cx - hw + 4, cy - hh, cx, cy, ang),
        rot_pt(cx + hw - 4, cy - hh, cx, cy, ang),
        rot_pt(cx + hw, cy - hh + 4, cx, cy, ang),
        rot_pt(cx + hw, cy + hh - 4, cx, cy, ang),
        rot_pt(cx + hw - 4, cy + hh, cx, cy, ang),
        rot_pt(cx - hw + 4, cy + hh, cx, cy, ang),
        rot_pt(cx - hw, cy + hh - 4, cx, cy, ang),
    ]
    d.polygon(corners, fill=(24, 34, 48, 248), outline=(112, 168, 210, 255))

    g_pts_list = [
        [(0, -12), (0, 12), (-7, -4), (7, 4)],
        [(-6, -10), (6, -10), (-6, 10), (6, 10)],
        [(0, -12), (8, 0), (0, 12), (-8, 0), (0, -12)],
        [(-6, -12), (6, -2), (-6, 4), (6, 12)],
    ]
    g = g_pts_list[glyph % len(g_pts_list)]
    tpts = [rot_pt(cx + gx, cy + gy, cx, cy, ang) for gx, gy in g]
    d.line(tpts, fill=(98, 244, 255, 255), width=3)
    img.alpha_composite(layer)


def paint_runeblade_tier(tier: int) -> Image.Image:
    """Paint Runeblade tiers 3..5 matching /workspace/sword_refs_sheet_big.png."""
    cx = 256
    back_rings = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    front_rings = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    blade_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(blade_layer)

    outer_w = {3: 94, 4: 112, 5: 122}[tier]
    inner_gap = {3: 24, 4: 32, 5: 36}[tier]
    tip_y = {3: 84, 4: 74, 5: 66}[tier]
    shoulder_y = 228
    waist_y = 636
    base_y = 746

    for side in (-1, 1):
        outer_poly = [
            (cx + side * 4, tip_y),
            (cx + side * outer_w, shoulder_y),
            (cx + side * (outer_w * 0.92), waist_y),
            (cx + side * 20, base_y),
            (cx + side * 12, base_y - 16),
            (cx + side * inner_gap, waist_y - 24),
            (cx + side * (inner_gap * 1.05), shoulder_y + 38),
            (cx + side * 3, tip_y + 42),
        ]
        base_col = (146, 198, 244, 255) if side < 0 else (120, 172, 224, 255)
        d.polygon(outer_poly, fill=base_col, outline=(36, 54, 82, 255))

        mid_x = (outer_w + inner_gap) * 0.52
        bevel_poly = [
            (cx + side * 4, tip_y + 18),
            (cx + side * mid_x, shoulder_y + 18),
            (cx + side * (mid_x * 0.95), waist_y - 10),
            (cx + side * 18, base_y - 14),
            (cx + side * inner_gap, waist_y - 24),
            (cx + side * (inner_gap * 1.05), shoulder_y + 38),
        ]
        hi_col = (212, 238, 255, 255) if side < 0 else (182, 220, 252, 255)
        d.polygon(bevel_poly, fill=hi_col)

        rim_poly = [
            (cx + side * 4, tip_y),
            (cx + side * outer_w, shoulder_y),
            (cx + side * (outer_w - 14), shoulder_y + 10),
            (cx + side * 4, tip_y + 22),
        ]
        d.polygon(rim_poly, fill=(58, 74, 102, 255))

        d.line([
            (cx + side * mid_x, shoulder_y + 28),
            (cx + side * (mid_x * 0.96), waist_y - 24),
        ], fill=(92, 242, 255, 235), width=4)

        if tier == 3:
            for fy in (410, 546):
                fin = [
                    (cx + side * (outer_w - 12), fy - 42),
                    (cx + side * (outer_w + 26), fy - 14),
                    (cx + side * (outer_w + 22), fy + 44),
                    (cx + side * (outer_w - 14), fy + 26),
                ]
                d.polygon(fin, fill=(46, 52, 74, 255), outline=(22, 26, 40, 255))
        elif tier == 4:
            for fy, fw in ((430, 32), (558, 40)):
                fin = [
                    (cx + side * (outer_w - 14), fy - 40),
                    (cx + side * (outer_w + fw), fy - 12),
                    (cx + side * (outer_w + fw - 8), fy + 48),
                    (cx + side * (outer_w - 16), fy + 28),
                ]
                d.polygon(fin, fill=(208, 152, 66, 255), outline=(74, 48, 18, 255))
                d.line([fin[0], fin[1]], fill=(252, 224, 134, 255), width=3)
        else:
            for fy, fw in ((340, 28), (466, 38), (588, 44)):
                fin = [
                    (cx + side * (outer_w - 14), fy - 38),
                    (cx + side * (outer_w + fw), fy - 10),
                    (cx + side * (outer_w + fw - 8), fy + 46),
                    (cx + side * (outer_w - 16), fy + 26),
                ]
                d.polygon(fin, fill=(214, 158, 68, 255), outline=(74, 48, 18, 255))
                d.line([fin[0], fin[1]], fill=(255, 232, 146, 255), width=3)

    guard_w = {3: 112, 4: 132, 5: 146}[tier]
    for side in (-1, 1):
        d.polygon([
            (cx + side * 12, 742),
            (cx + side * (guard_w * 0.88), 694),
            (cx + side * (guard_w * 0.74), 734),
            (cx + side * 14, 764),
        ], fill=(218, 166, 72, 255), outline=(78, 52, 20, 255))
        d.polygon([
            (cx + side * 10, 756),
            (cx + side * guard_w, 744),
            (cx + side * (guard_w * 0.90), 782),
            (cx + side * 10, 786),
        ], fill=(196, 142, 58, 255), outline=(72, 46, 18, 255))
        d.line([(cx + side * 12, 756), (cx + side * guard_w, 744)], fill=(254, 232, 150, 255), width=3)

    d.rectangle([cx - 14, 786, cx + 14, 916], fill=(92, 66, 48, 255), outline=(34, 24, 18, 255), width=2)
    for ry in range(796, 910, 14):
        d.line([(cx - 14, ry), (cx + 14, ry + 5)], fill=(54, 38, 26, 255), width=3)
    d.polygon([(cx, 912), (cx + 22, 934), (cx, 962), (cx - 22, 934)], fill=(212, 166, 74, 255), outline=(64, 44, 18, 255))
    d.polygon([(cx, 920), (cx + 12, 934), (cx, 950), (cx - 12, 934)], fill=(124, 248, 255, 255))

    shaded_blade = shade_3d_rgba(blade_layer, relief=16.0, metallic=0.72, shininess=40.0, spec_strength=0.48, rim_strength=0.25, ao_strength=0.26)

    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    if tier == 3:
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 420, 142, 46, tilt_deg=24, width=9, beads=6)
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 616, 128, 42, tilt_deg=-22, width=9, beads=6)
    elif tier == 4:
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 290, 152, 46, tilt_deg=-18, width=9, beads=6)
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 468, 162, 50, tilt_deg=22, width=9, beads=7)
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 640, 144, 44, tilt_deg=-20, width=9, beads=6)
    else:
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 256, 154, 44, tilt_deg=18, width=9, beads=7)
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 396, 168, 48, tilt_deg=-20, width=9, beads=7)
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 536, 166, 48, tilt_deg=20, width=9, beads=7)
        draw_tilted_orbit_ring(back_rings, front_rings, cx, 668, 148, 44, tilt_deg=-18, width=9, beads=6)

    img.alpha_composite(back_rings)

    draw_glow(
        img,
        lambda gd: (
            gd.ellipse([cx - 48, 250, cx + 48, 520], fill=(74, 234, 255, 165)),
            gd.ellipse([cx - 44, 520, cx + 44, 690], fill=((186, 86, 255, 175) if tier >= 4 else (74, 234, 255, 155))),
        ),
        blur=22.0,
    )

    img.alpha_composite(shaded_blade)

    crys = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(crys)
    cd.polygon([(cx, 254), (cx + 18, 372), (cx, 486), (cx - 18, 372)], fill=(122, 248, 255, 255), outline=(230, 255, 255, 255))
    cd.polygon([(cx, 266), (cx + 9, 372), (cx, 470), (cx - 9, 372)], fill=(236, 255, 255, 255))
    if tier == 3:
        cd.polygon([(cx, 540), (cx + 22, 586), (cx, 632), (cx - 22, 586)], fill=(116, 244, 255, 255), outline=(230, 255, 255, 255))
        cd.polygon([(cx, 738), (cx + 18, 764), (cx, 790), (cx - 18, 764)], fill=(124, 248, 255, 255))
    else:
        cd.polygon([(cx, 542), (cx + 26, 594), (cx, 646), (cx - 26, 594)], fill=(198, 92, 255, 255), outline=(246, 206, 255, 255))
        cd.polygon([(cx, 560), (cx + 13, 594), (cx, 628), (cx - 13, 594)], fill=(252, 224, 255, 255))
        cd.polygon([(cx, 738), (cx + 18, 764), (cx, 790), (cx - 18, 764)], fill=(208, 102, 255, 255))
    img.alpha_composite(crys)

    img.alpha_composite(front_rings)

    if tier == 4:
        draw_rune_tablet(img, cx - 186, 408, 34, 46, tilt_deg=-12, glyph=0)
        draw_rune_tablet(img, cx + 186, 424, 34, 46, tilt_deg=12, glyph=1)
        draw_rune_tablet(img, cx, 198, 30, 38, tilt_deg=0, glyph=2)
    elif tier == 5:
        draw_rune_tablet(img, cx - 188, 286, 32, 42, tilt_deg=-14, glyph=0)
        draw_rune_tablet(img, cx + 188, 304, 32, 42, tilt_deg=14, glyph=1)
        draw_rune_tablet(img, cx - 196, 496, 36, 48, tilt_deg=10, glyph=2)
        draw_rune_tablet(img, cx + 196, 484, 36, 48, tilt_deg=-10, glyph=3)
        draw_rune_tablet(img, cx, 192, 30, 38, tilt_deg=0, glyph=2)

    return add_soft_outline(img, color=(14, 16, 26, 225), radius=3)


# ============================================================================
# 3. HIGH 2c — HOLY TIERS 4-6 (COOL SILVER-WHITE MULTI-FACETED + GOLDEN-ORANGE RIM)
# ============================================================================

def paint_holy_high(tier: int) -> Image.Image:
    """Paint Holy tiers 4..6 matching /workspace/sword_refs_sheet_big.png."""
    cx = 256
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    halo_img = None
    if tier == 6:
        halo = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        hd = ImageDraw.Draw(halo)
        hcy = 744
        hd.ellipse([cx - 110, hcy - 110, cx + 110, hcy + 110], fill=(255, 214, 104, 105))
        for i in range(16):
            a = (2 * math.pi * i) / 16
            r_out = 168 if i % 2 == 0 else 118
            r_w = 0.075 if i % 2 == 0 else 0.045
            p1 = (cx + 28 * math.cos(a - r_w), hcy + 28 * math.sin(a - r_w))
            p2 = (cx + r_out * math.cos(a), hcy + r_out * math.sin(a))
            p3 = (cx + 28 * math.cos(a + r_w), hcy + 28 * math.sin(a + r_w))
            hd.polygon([p1, p2, p3], fill=(255, 232, 142, 165))
        halo_img = halo.filter(ImageFilter.GaussianBlur(6.0))

    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    tip_y = {4: 82, 5: 72, 6: 64}[tier]
    top_sh_y = {4: 204, 5: 196, 6: 186}[tier]
    top_hw = {4: 66, 5: 76, 6: 84}[tier]
    mid_y = {4: 610, 5: 622, 6: 634}[tier]
    mid_hw = {4: 94, 5: 108, 6: 118}[tier]
    base_y = 738
    base_hw = {4: 58, 5: 68, 6: 76}[tier]

    rim_w = {4: 11, 5: 13, 6: 15}[tier]
    outer_pts = [
        (cx, tip_y),
        (cx + top_hw, top_sh_y),
        (cx + mid_hw, mid_y),
        (cx + base_hw, base_y),
        (cx - base_hw, base_y),
        (cx - mid_hw, mid_y),
        (cx - top_hw, top_sh_y),
    ]
    d.polygon(outer_pts, fill=(222, 134, 56, 255), outline=(66, 44, 24, 255))
    d.polygon([
        (cx, tip_y),
        (cx - top_hw, top_sh_y),
        (cx - mid_hw, mid_y),
        (cx - base_hw, base_y),
        (cx - base_hw + rim_w, base_y),
        (cx - mid_hw + rim_w, mid_y),
        (cx - top_hw + rim_w, top_sh_y + 6),
        (cx, tip_y + 22),
    ], fill=(248, 174, 82, 255))

    d.polygon([(cx, tip_y), (cx - top_hw, top_sh_y), (cx - top_hw + 22, top_sh_y + 18), (cx, tip_y + 44)], fill=(76, 92, 114, 255))
    d.polygon([(cx, tip_y), (cx + top_hw, top_sh_y), (cx + top_hw - 22, top_sh_y + 18), (cx, tip_y + 44)], fill=(54, 68, 88, 255))

    d.polygon([
        (cx, tip_y + 38),
        (cx - top_hw + rim_w, top_sh_y + 12),
        (cx - mid_hw + rim_w, mid_y),
        (cx - base_hw + rim_w, base_y),
        (cx, base_y),
    ], fill=(232, 242, 252, 255))
    d.polygon([
        (cx, tip_y + 38),
        (cx + top_hw - rim_w, top_sh_y + 12),
        (cx + mid_hw - rim_w, mid_y),
        (cx + base_hw - rim_w, base_y),
        (cx, base_y),
    ], fill=(192, 214, 236, 255))

    in_top_hw = top_hw * 0.56
    in_mid_hw = mid_hw * 0.52
    in_base_hw = base_hw * 0.56
    d.polygon([
        (cx, tip_y + 72),
        (cx - in_top_hw, top_sh_y + 34),
        (cx - in_mid_hw, mid_y - 12),
        (cx - in_base_hw, base_y),
        (cx, base_y),
    ], fill=(246, 251, 255, 255))
    d.polygon([
        (cx, tip_y + 72),
        (cx + in_top_hw, top_sh_y + 34),
        (cx + in_mid_hw, mid_y - 12),
        (cx + in_base_hw, base_y),
        (cx, base_y),
    ], fill=(214, 230, 246, 255))
    for side in (-1, 1):
        d.line([
            (cx + side * in_top_hw, top_sh_y + 34),
            (cx + side * in_mid_hw, mid_y - 12),
            (cx + side * in_base_hw, base_y),
        ], fill=(128, 152, 180, 210), width=2)

    fw = {4: 8, 5: 10, 6: 12}[tier]
    d.polygon([
        (cx, tip_y + 114),
        (cx + fw, top_sh_y + 58),
        (cx + fw, base_y),
        (cx - fw, base_y),
        (cx - fw, top_sh_y + 58),
    ], fill=(228, 174, 78, 255), outline=(146, 102, 38, 255))
    d.line([(cx - 2, tip_y + 124), (cx - 2, base_y - 4)], fill=(255, 244, 198, 255), width=3)

    if tier == 4:
        gw = 136
        d.polygon([(cx - gw, 738), (cx + gw, 738), (cx + gw + 10, 776), (cx - gw - 10, 776)], fill=(218, 232, 246, 255), outline=(58, 70, 88, 255))
        d.rectangle([cx - gw, 736, cx + gw, 748], fill=(226, 168, 66, 255))
        d.rectangle([cx - gw - 8, 768, cx + gw + 8, 778], fill=(198, 138, 52, 255))
        d.polygon([(cx - 64, 738), (cx - 42, 704), (cx + 42, 704), (cx + 64, 738)], fill=(72, 86, 108, 255), outline=(34, 42, 56, 255))
    elif tier == 5:
        gw = 152
        for side in (-1, 1):
            d.polygon([
                (cx + side * 36, 738),
                (cx + side * (gw + 18), 664),
                (cx + side * (gw + 4), 716),
                (cx + side * (gw - 22), 742),
            ], fill=(236, 174, 68, 255), outline=(88, 56, 20, 255))
            d.line([(cx + side * 44, 730), (cx + side * (gw + 14), 668)], fill=(255, 238, 168, 255), width=3)
        d.polygon([(cx - gw, 738), (cx + gw, 738), (cx + gw + 12, 780), (cx - gw - 12, 780)], fill=(222, 236, 248, 255), outline=(56, 68, 86, 255))
        d.rectangle([cx - gw, 736, cx + gw, 748], fill=(232, 172, 68, 255))
        d.rectangle([cx - gw - 10, 770, cx + gw + 10, 782], fill=(198, 136, 48, 255))
    else:
        gw = 166
        for side in (-1, 1):
            d.polygon([
                (cx + side * 34, 734),
                (cx + side * (gw + 44), 620),
                (cx + side * (gw + 22), 682),
                (cx + side * (gw - 16), 736),
            ], fill=(242, 182, 72, 255), outline=(92, 58, 20, 255))
            d.polygon([
                (cx + side * 56, 742),
                (cx + side * (gw + 54), 678),
                (cx + side * (gw + 24), 728),
                (cx + side * (gw - 10), 752),
            ], fill=(224, 158, 56, 255), outline=(88, 54, 18, 255))
            d.line([(cx + side * 42, 724), (cx + side * (gw + 40), 624)], fill=(255, 244, 184, 255), width=3)
        d.polygon([(cx - gw, 736), (cx + gw, 736), (cx + gw + 14, 784), (cx - gw - 14, 784)], fill=(228, 240, 252, 255), outline=(54, 66, 84, 255))
        d.rectangle([cx - gw, 734, cx + gw, 748], fill=(238, 178, 70, 255))
        d.rectangle([cx - gw - 12, 772, cx + gw + 12, 786], fill=(202, 140, 48, 255))

    dr = {4: 26, 5: 30, 6: 34}[tier]
    d.polygon([(cx, 756 - dr), (cx + dr * 0.78, 756), (cx, 756 + dr), (cx - dr * 0.78, 756)], fill=(236, 176, 68, 255), outline=(82, 54, 20, 255))
    d.polygon([(cx, 756 - dr * 0.72), (cx + dr * 0.52, 756), (cx, 756 + dr * 0.72), (cx - dr * 0.52, 756)], fill=(255, 252, 238, 255))

    d.rectangle([cx - 17, 782, cx + 17, 906], fill=(228, 206, 162, 255), outline=(72, 56, 36, 255), width=2)
    for ry in range(794, 900, 14):
        d.line([(cx - 17, ry), (cx + 17, ry + 5)], fill=(166, 134, 82, 255), width=3)
    d.polygon([(cx - 24, 904), (cx + 24, 904), (cx + 28, 930), (cx, 964), (cx - 28, 930)], fill=(232, 174, 68, 255), outline=(76, 50, 18, 255))
    gem_col = (214, 54, 66, 255) if tier == 4 else ((255, 224, 124, 255) if tier == 5 else (255, 248, 214, 255))
    d.polygon([(cx, 914), (cx + 11, 930), (cx, 948), (cx - 11, 930)], fill=gem_col)

    shaded = shade_3d_rgba(layer, relief=16.0, metallic=0.78, shininess=44.0, spec_strength=0.48, rim_strength=0.26, ao_strength=0.24)
    img.alpha_composite(shaded)

    outlined = add_soft_outline(img, color=(18, 16, 20, 225), radius=3)
    if halo_img is not None:
        final = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        final.alpha_composite(halo_img)
        final.alpha_composite(outlined)
        outlined = final
    draw_glow(outlined, lambda gd: gd.ellipse([cx - 28, 728, cx + 28, 784], fill=(255, 240, 182, 135)), blur=14.0)
    return outlined


# ============================================================================
# 4. MED 3 — 6 SPECIFIC INDIVIDUAL SWORD SPRITES
# ============================================================================

def paint_frozen_tuna() -> Image.Image:
    """Crisp translucent icy-blue crystalline frozen tuna sword (ref row 4 col 5)."""
    cx = 256
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    d.rectangle([cx - 14, 790, cx + 14, 954], fill=(112, 74, 46, 255), outline=(42, 26, 16, 255), width=2)
    d.polygon([
        (cx, 748), (cx - 64, 838), (cx - 14, 804),
        (cx, 792), (cx + 14, 804), (cx + 64, 838),
    ], fill=(86, 152, 206, 255), outline=(34, 66, 102, 255))

    d.polygon([(cx - 56, 430), (cx - 134, 526), (cx - 66, 540)], fill=(74, 144, 204, 255), outline=(30, 58, 92, 255))
    d.polygon([(cx + 58, 396), (cx + 114, 474), (cx + 70, 512)], fill=(52, 108, 168, 255), outline=(26, 48, 78, 255))
    d.polygon([(cx - 48, 634), (cx - 88, 686), (cx - 34, 694)], fill=(96, 168, 220, 255), outline=(34, 66, 100, 255))
    d.polygon([(cx + 46, 626), (cx + 82, 678), (cx + 32, 688)], fill=(66, 128, 186, 255), outline=(28, 52, 82, 255))

    body_pts = [
        (cx, 114),
        (cx + 48, 198),
        (cx + 82, 344),
        (cx + 84, 504),
        (cx + 60, 646),
        (cx + 22, 762),
        (cx - 22, 762),
        (cx - 62, 646),
        (cx - 86, 504),
        (cx - 84, 344),
        (cx - 50, 198),
    ]
    d.polygon(body_pts, fill=(138, 198, 236, 255), outline=(36, 68, 104, 255))

    d.polygon([
        (cx, 114), (cx + 48, 198), (cx + 82, 344), (cx + 84, 504),
        (cx + 60, 646), (cx + 22, 762), (cx + 6, 762),
        (cx + 20, 520), (cx + 16, 290),
    ], fill=(64, 126, 188, 255))
    d.polygon([
        (cx, 114), (cx - 50, 198), (cx - 84, 344), (cx - 86, 504),
        (cx - 62, 646), (cx - 22, 762), (cx - 4, 762),
        (cx - 18, 520), (cx - 14, 290),
    ], fill=(196, 234, 252, 255))

    d.arc([cx - 68, 210, cx + 68, 342], start=20, end=160, fill=(46, 92, 140, 255), width=5)
    d.line([(cx - 4, 134), (cx - 14, 420), (cx - 4, 744)], fill=(238, 250, 255, 220), width=4)

    ex, ey = cx - 26, 214
    d.ellipse([ex - 16, ey - 16, ex + 16, ey + 16], fill=(224, 206, 128, 255), outline=(34, 54, 80, 255), width=3)
    d.ellipse([ex - 9, ey - 9, ex + 9, ey + 9], fill=(16, 24, 38, 255))
    d.ellipse([ex - 5, ey - 6, ex, ey - 1], fill=(255, 255, 255, 255))

    ice_facets = [
        [(cx - 72, 326), (cx - 102, 366), (cx - 66, 396), (cx - 52, 354)],
        [(cx + 68, 280), (cx + 102, 318), (cx + 76, 354), (cx + 56, 318)],
        [(cx - 74, 560), (cx - 106, 598), (cx - 68, 622), (cx - 50, 586)],
        [(cx - 16, 366), (cx + 22, 412), (cx - 8, 466), (cx - 34, 416)],
        [(cx + 12, 520), (cx + 46, 568), (cx + 16, 616), (cx - 8, 568)],
    ]
    for poly in ice_facets:
        d.polygon(poly, fill=(184, 238, 255, 225), outline=(238, 252, 255, 255))

    shaded = shade_3d_rgba(layer, relief=18.0, metallic=0.58, shininess=52.0, spec_strength=0.55, rim_strength=0.32, ao_strength=0.24)
    img.alpha_composite(shaded)
    draw_glow(img, lambda gd: gd.ellipse([cx - 86, 180, cx + 86, 720], fill=(138, 228, 255, 58)), blur=20.0)
    return add_soft_outline(img, color=(16, 26, 42, 225), radius=3)


def paint_kraken_tentacle() -> Image.Image:
    """Organic coiled deep-violet/crimson kraken tentacle blade with 3D suction cups tapering to a tight spiral tip."""
    cx = 256
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    pts: list[tuple[float, float, float]] = []
    n_main = 46
    for i in range(n_main):
        t = i / (n_main - 1)
        y = 760 - t * 610
        x = cx + 48 * math.cos(t * math.pi * 0.92) - 54 * math.sin(t * math.pi * 0.85)
        r = 62 * (1.0 - t) ** 0.72 + 12.0
        pts.append((x, y, r))

    sx0, sy0, sr0 = pts[-1]
    curl_cx, curl_cy = sx0 + 42, sy0 + 36
    for j in range(1, 26):
        u = j / 25.0
        ang = -math.pi * 0.72 + u * math.pi * 1.78
        cr = 48.0 * (1.0 - u * 0.62)
        px = curl_cx + cr * math.cos(ang)
        py = curl_cy + cr * math.sin(ang)
        r = sr0 * (1.0 - u * 0.82) + 2.2
        pts.append((px, py, r))

    tube_arr = np.zeros((H, W, 4), dtype=np.float32)
    draw_3d_tube_stroke(
        tube_arr,
        pts,
        base_rgb=(184, 48, 88),
        hi_rgb=(248, 118, 152),
        sh_rgb=(84, 22, 54),
    )
    tentacle_img = Image.fromarray(tube_arr.clip(0, 255).astype(np.uint8), "RGBA")

    cups = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cups)
    for idx in range(3, len(pts) - 8, 3):
        x0, y0, r0 = pts[idx - 1]
        x1, y1, r1 = pts[idx]
        dx, dy = x1 - x0, y1 - y0
        ln = math.hypot(dx, dy) + 1e-5
        nx, ny = dy / ln, -dx / ln
        cup_x = x1 + nx * (r1 * 0.66)
        cup_y = y1 + ny * (r1 * 0.66)
        cup_r = max(4.0, r1 * 0.34)
        cd.ellipse([cup_x - cup_r, cup_y - cup_r, cup_x + cup_r, cup_y + cup_r], fill=(238, 152, 186, 255), outline=(92, 24, 56, 255), width=2)
        cd.ellipse([cup_x - cup_r * 0.52, cup_y - cup_r * 0.52, cup_x + cup_r * 0.52, cup_y + cup_r * 0.52], fill=(142, 46, 88, 255))
        cd.ellipse([cup_x - cup_r * 0.35, cup_y - cup_r * 0.35, cup_x, cup_y], fill=(255, 212, 228, 220))
    cups_shaded = shade_3d_rgba(cups, relief=12.0, metallic=0.18, shininess=32.0, spec_strength=0.35, rim_strength=0.18, ao_strength=0.20)
    tentacle_img.alpha_composite(cups_shaded)

    hilt = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hilt)
    gx, gy = cx + 44, 772
    hd.polygon([
        (gx - 74, gy - 22), (gx + 74, gy - 22),
        (gx + 56, gy + 34), (gx - 56, gy + 34),
    ], fill=(64, 118, 134, 255), outline=(24, 42, 52, 255))
    hd.polygon([(gx, gy - 14), (gx + 16, gy + 6), (gx, gy + 26), (gx - 16, gy + 6)], fill=(116, 244, 255, 255))
    hd.rectangle([gx - 15, gy + 34, gx + 15, gy + 128], fill=(96, 62, 42, 255), outline=(34, 22, 16, 255), width=2)
    hd.ellipse([gx - 26, gy + 122, gx + 26, gy + 174], outline=(228, 178, 76, 255), width=10)
    hilt_shaded = shade_3d_rgba(hilt, relief=14.0, metallic=0.68, shininess=34.0)

    img.alpha_composite(tentacle_img)
    img.alpha_composite(hilt_shaded)
    return add_soft_outline(img, color=(20, 10, 18, 225), radius=3)


def paint_leviathans_fang() -> Image.Image:
    """Fierce curved ivory-bone abyssal sea-monster fang with dark spine & 5 curved bone serrations."""
    cx = 256
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    d.rectangle([cx - 14, 790, cx + 14, 910], fill=(42, 48, 56, 255), outline=(18, 22, 28, 255), width=2)
    d.polygon([(cx - 12, 796), (cx - 88, 766), (cx - 128, 718), (cx - 72, 790), (cx - 12, 816)], fill=(238, 232, 212, 255), outline=(54, 48, 40, 255))
    d.polygon([(cx + 12, 796), (cx + 88, 768), (cx + 122, 722), (cx + 70, 792), (cx + 12, 816)], fill=(224, 216, 194, 255), outline=(54, 48, 40, 255))
    d.polygon([(cx - 12, 906), (cx + 14, 906), (cx + 22, 956), (cx - 18, 944)], fill=(234, 228, 206, 255), outline=(48, 44, 36, 255))

    serrations = [
        (134, 610, 72, 540),
        (114, 496, 62, 412),
        (124, 386, 86, 294),
        (164, 286, 138, 202),
        (222, 202, 212, 132),
    ]
    for bx, by, tx, ty in serrations:
        d.polygon([(bx - 6, by + 18), (tx, ty), (bx + 24, by - 14)], fill=(244, 238, 218, 255), outline=(52, 48, 42, 255))

    spine_pts = [
        (cx + 132, 72), (cx + 38, 174), (cx - 56, 288), (cx - 114, 426),
        (cx - 124, 578), (cx - 78, 720), (cx - 8, 804), (cx + 34, 790),
        (cx - 24, 686), (cx - 62, 546), (cx - 54, 396), (cx + 18, 244),
    ]
    d.polygon(spine_pts, fill=(36, 56, 64, 255), outline=(18, 28, 34, 255))

    ivory_pts = [
        (cx + 132, 72), (cx + 106, 218), (cx + 96, 392), (cx + 100, 568),
        (cx + 88, 718), (cx + 22, 794), (cx - 46, 726), (cx - 86, 578),
        (cx - 80, 422), (cx - 24, 276), (cx + 52, 162),
    ]
    d.polygon(ivory_pts, fill=(236, 230, 210, 255), outline=(58, 52, 44, 255))

    d.polygon([
        (cx + 132, 72), (cx + 52, 162), (cx - 24, 276), (cx - 80, 422),
        (cx - 86, 578), (cx - 46, 726), (cx + 10, 782), (cx + 26, 586),
        (cx + 28, 376), (cx + 68, 212),
    ], fill=(248, 244, 228, 255))
    d.polygon([
        (cx + 132, 72), (cx + 106, 218), (cx + 96, 392), (cx + 100, 568),
        (cx + 88, 718), (cx + 22, 794), (cx + 10, 782), (cx + 26, 586),
        (cx + 28, 376), (cx + 68, 212),
    ], fill=(208, 200, 178, 255))

    for sy in (340, 440, 540, 640):
        d.line([(cx - 56, sy), (cx + 76, sy - 22)], fill=(182, 174, 152, 110), width=3)
    d.polygon([(cx - 18, 742), (cx + 58, 730), (cx + 46, 804), (cx - 18, 804)], fill=(28, 38, 46, 255), outline=(14, 18, 22, 255))

    shaded = shade_3d_rgba(layer, relief=18.0, metallic=0.28, shininess=34.0, spec_strength=0.40, rim_strength=0.24, ao_strength=0.28)
    img.alpha_composite(shaded)
    return add_soft_outline(img, color=(16, 20, 22, 225), radius=3)


def paint_angry_hunk_of_metal() -> Image.Image:
    """Brutal jagged forged dark cast-iron/gunmetal hunk with 6 saw-teeth & glowing hot forge cracks."""
    cx = 256
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)

    slab_pts = [
        (cx + 8, 92), (cx + 68, 214), (cx + 74, 718), (cx - 56, 718), (cx - 54, 216),
    ]
    d.polygon(slab_pts, fill=(68, 74, 84, 255), outline=(24, 26, 32, 255))

    d.polygon([(cx + 8, 92), (cx + 68, 214), (cx + 74, 718), (cx + 38, 718), (cx + 36, 226)], fill=(198, 208, 222, 255))
    d.line([(cx + 8, 92), (cx + 68, 214), (cx + 74, 718)], fill=(246, 250, 255, 255), width=4)

    for idx, ty in enumerate(range(228, 650, 74)):
        t_pts = [
            (cx - 54, ty - 24),
            (cx - 108 - (idx % 2) * 8, ty - 4),
            (cx - 54, ty + 24),
        ]
        d.polygon(t_pts, fill=(176, 186, 200, 255), outline=(28, 30, 38, 255))
        d.line([t_pts[0], t_pts[1]], fill=(236, 242, 250, 255), width=2)

    d.rectangle([cx - 20, 174, cx + 16, 718], fill=(96, 102, 114, 255), outline=(28, 30, 36, 255), width=2)
    for ry in range(214, 690, 68):
        d.ellipse([cx - 9, ry - 9, cx + 5, ry + 5], fill=(158, 166, 178, 255), outline=(28, 30, 36, 255), width=2)

    d.rectangle([cx - 88, 716, cx + 88, 756], fill=(82, 86, 96, 255), outline=(24, 26, 32, 255), width=3)
    d.rectangle([cx - 82, 722, cx + 82, 732], fill=(156, 102, 64, 255))
    d.rectangle([cx - 20, 756, cx + 20, 898], fill=(104, 66, 48, 255), outline=(32, 20, 16, 255), width=2)
    for ry in range(768, 892, 16):
        d.line([(cx - 20, ry), (cx + 20, ry + 6)], fill=(58, 34, 24, 255), width=4)
    d.polygon([(cx - 32, 896), (cx + 32, 896), (cx + 36, 922), (cx, 964), (cx - 36, 922)], fill=(156, 166, 180, 255), outline=(28, 30, 36, 255))

    shaded = shade_3d_rgba(layer, relief=16.0, metallic=0.76, shininess=34.0, spec_strength=0.45, rim_strength=0.22, ao_strength=0.30)
    img.alpha_composite(shaded)

    cracks = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cracks)
    for cpts in [
        [(cx - 48, 316), (cx - 18, 338), (cx + 8, 328), (cx + 32, 352)],
        [(cx - 46, 514), (cx - 12, 496), (cx + 16, 518), (cx + 34, 502)],
        [(cx - 36, 628), (cx + 6, 644), (cx + 28, 634)],
    ]:
        cd.line(cpts, fill=(255, 112, 28, 245), width=5)
        cd.line(cpts, fill=(255, 224, 128, 255), width=2)
    img.alpha_composite(cracks.filter(ImageFilter.GaussianBlur(5.0)))
    img.alpha_composite(cracks)
    return add_soft_outline(img, color=(14, 14, 18, 225), radius=3)


def draw_mini_dagger(img: Image.Image, cx: float, cy: float, ang_rad: float, length: float = 62.0, width: float = 15.0):
    """Draw a bold, chunky 3D-faceted miniature floating sword pointing outward along ang_rad."""
    d = ImageDraw.Draw(img)
    tip = rot_pt(cx + length * 0.65, cy, cx, cy, ang_rad)
    sh_l = rot_pt(cx + length * 0.25, cy - width * 0.48, cx, cy, ang_rad)
    sh_r = rot_pt(cx + length * 0.25, cy + width * 0.48, cx, cy, ang_rad)
    b_l = rot_pt(cx - length * 0.18, cy - width * 0.42, cx, cy, ang_rad)
    b_r = rot_pt(cx - length * 0.18, cy + width * 0.42, cx, cy, ang_rad)
    mid_b = rot_pt(cx - length * 0.18, cy, cx, cy, ang_rad)

    d.polygon([tip, sh_l, b_l, mid_b], fill=(240, 248, 255, 255), outline=(42, 54, 72, 255))
    d.polygon([tip, sh_r, b_r, mid_b], fill=(162, 184, 212, 255), outline=(42, 54, 72, 255))
    g_l = rot_pt(cx - length * 0.18, cy - width * 0.85, cx, cy, ang_rad)
    g_r = rot_pt(cx - length * 0.18, cy + width * 0.85, cx, cy, ang_rad)
    pom = rot_pt(cx - length * 0.36, cy, cx, cy, ang_rad)
    d.line([g_l, g_r], fill=(228, 174, 72, 255), width=5)
    d.line([mid_b, pom], fill=(168, 118, 48, 255), width=4)


def paint_sovereign_of_blades() -> Image.Image:
    """Regal segmented dark-silver/gold central broadsword surrounded by BOLD, CHUNKY 3D orbiting floating sword shards."""
    cx, cy_center = 256, 470
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # Energy vortex arcs composited AFTER outline so orbiting swords float cleanly in open air!

    center_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(center_layer)
    seg_w = 50
    d.polygon([
        (cx, 174), (cx + seg_w, 244), (cx + seg_w, 306), (cx - seg_w, 306), (cx - seg_w, 244),
    ], fill=(122, 146, 176, 255), outline=(30, 38, 52, 255))
    d.polygon([(cx, 174), (cx - seg_w, 244), (cx - seg_w, 306), (cx, 306)], fill=(176, 200, 228, 255))
    d.ellipse([cx - 6, 258, cx + 6, 270], fill=(240, 248, 255, 255))

    seg_ys = [(316, 404), (414, 502), (512, 600), (610, 698)]
    for y0, y1 in seg_ys:
        d.rectangle([cx - 4, y0 - 12, cx + 4, y0 + 2], fill=(232, 246, 255, 255))
        d.rectangle([cx - seg_w, y0, cx + seg_w, y1], fill=(116, 140, 170, 255), outline=(28, 36, 48, 255), width=3)
        d.rectangle([cx - seg_w + 3, y0 + 3, cx, y1 - 3], fill=(170, 194, 222, 255))
        ym = (y0 + y1) // 2
        d.ellipse([cx - 6, ym - 6, cx + 6, ym + 6], fill=(240, 248, 255, 255))

    d.rectangle([cx - 88, 720, cx + 88, 746], fill=(214, 158, 62, 255), outline=(72, 46, 18, 255), width=3)
    d.polygon([(cx, 694), (cx + 22, 732), (cx, 768), (cx - 22, 732)], fill=(255, 252, 240, 255), outline=(218, 162, 64, 255))
    d.rectangle([cx - 14, 746, cx + 14, 868], fill=(96, 62, 42, 255), outline=(34, 22, 16, 255), width=2)
    d.polygon([(cx, 862), (cx + 24, 886), (cx, 916), (cx - 24, 886)], fill=(218, 162, 64, 255), outline=(72, 46, 18, 255))

    shaded_center = shade_3d_rgba(center_layer, relief=16.0, metallic=0.76, shininess=38.0, spec_strength=0.45)
    img.alpha_composite(shaded_center)

    orbit_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    n_outer = 18
    for i in range(n_outer):
        ang = (2 * math.pi * i) / n_outer - math.pi * 0.5
        rx, ry = 196.0, 254.0
        px = cx + rx * math.cos(ang)
        py = cy_center + ry * math.sin(ang)
        draw_mini_dagger(orbit_layer, px, py, ang, length=68.0, width=16.0)

    n_inner = 10
    for i in range(n_inner):
        ang = (2 * math.pi * i) / n_inner - math.pi * 0.5 + 0.18
        if abs(math.cos(ang)) < 0.35:
            continue
        rx, ry = 128.0, 174.0
        px = cx + rx * math.cos(ang)
        py = cy_center + ry * math.sin(ang)
        draw_mini_dagger(orbit_layer, px, py, ang, length=56.0, width=14.0)

    shaded_orbits = shade_3d_rgba(orbit_layer, relief=12.0, metallic=0.80, shininess=42.0, spec_strength=0.48)
    img.alpha_composite(shaded_orbits)
    outlined = add_soft_outline(img, color=(14, 16, 24, 225), radius=3)

    # Crisp swirling white-silver qi energy arcs behind the swords (matching ref row 3 col 0!)
    arcs = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ad = ImageDraw.Draw(arcs)
    ad.arc([cx - 118, cy_center - 146, cx + 118, cy_center + 146], start=20, end=145, fill=(238, 248, 255, 215), width=6)
    ad.arc([cx - 112, cy_center - 138, cx + 112, cy_center + 138], start=200, end=325, fill=(238, 248, 255, 215), width=6)
    final = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    final.alpha_composite(arcs.filter(ImageFilter.GaussianBlur(5.0)))
    final.alpha_composite(arcs)
    final.alpha_composite(outlined)
    return final


def paint_worldtree_distinct(is_yggdrasil: bool) -> Image.Image:
    """Distinct 3D renders for tree_that_holds_the_world vs yggdrasil (ref row 4 cols 0-1)."""
    cx = 256
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    if is_yggdrasil:
        draw_glow(
            img,
            lambda gd: (
                gd.ellipse([cx - 210, 120, cx + 210, 520], fill=(96, 244, 212, 85)),
                gd.ellipse([cx - 140, 740, cx + 140, 890], fill=(255, 214, 96, 115)),
            ),
            blur=26.0,
        )

    wood_arr = np.zeros((H, W, 4), dtype=np.float32)
    trunk_pts = [
        (cx, 780, 34 if not is_yggdrasil else 38),
        (cx - 4, 620, 28 if not is_yggdrasil else 32),
        (cx + 3, 460, 26 if not is_yggdrasil else 30),
        (cx, 340, 22),
    ]
    draw_3d_tube_stroke(wood_arr, trunk_pts, base_rgb=(112, 76, 46), hi_rgb=(162, 116, 74), sh_rgb=(46, 28, 16))

    boughs = (
        [
            [(cx, 390, 18), (cx - 110, 320, 12), (cx - 178, 280, 8)],
            [(cx, 390, 18), (cx + 110, 316, 12), (cx + 182, 274, 8)],
            [(cx, 360, 16), (cx - 54, 252, 10)],
            [(cx, 360, 16), (cx + 58, 248, 10)],
        ]
        if not is_yggdrasil
        else [
            [(cx, 410, 20), (cx - 118, 340, 13), (cx - 168, 290, 8)],
            [(cx, 410, 20), (cx + 118, 340, 13), (cx + 168, 290, 8)],
            [(cx, 350, 18), (cx - 84, 220, 11)],
            [(cx, 350, 18), (cx + 84, 220, 11)],
            [(cx, 320, 16), (cx, 178, 10)],
        ]
    )
    for b in boughs:
        draw_3d_tube_stroke(wood_arr, b, base_rgb=(104, 70, 42), hi_rgb=(152, 108, 68), sh_rgb=(42, 26, 14))

    for side in (-1, 1):
        draw_3d_tube_stroke(
            wood_arr,
            [(cx + side * 14, 742, 14), (cx + side * 66, 780, 10), (cx + side * 98, 842, 6)],
            base_rgb=(108, 72, 44), hi_rgb=(158, 114, 72), sh_rgb=(44, 26, 14),
        )
        draw_3d_tube_stroke(
            wood_arr,
            [(cx + side * 8, 756, 12), (cx + side * 44, 804, 9), (cx + side * 62, 862, 5)],
            base_rgb=(98, 64, 38), hi_rgb=(146, 104, 66), sh_rgb=(40, 24, 12),
        )
    draw_3d_tube_stroke(
        wood_arr,
        [(cx, 770, 17), (cx, 948, 14)],
        base_rgb=(118, 80, 48), hi_rgb=(168, 122, 78), sh_rgb=(48, 30, 16),
    )

    wood_img = Image.fromarray(wood_arr.clip(0, 255).astype(np.uint8), "RGBA")
    img.alpha_composite(wood_img)

    vein = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    vd = ImageDraw.Draw(vein)
    if not is_yggdrasil:
        vd.line([(cx - 4, 764), (cx - 10, 610), (cx + 2, 460), (cx - 6, 360)], fill=(104, 242, 198, 235), width=6)
        vd.line([(cx - 4, 764), (cx - 10, 610), (cx + 2, 460), (cx - 6, 360)], fill=(224, 255, 244, 255), width=2)
    else:
        vd.line([(cx - 8, 772), (cx - 16, 620), (cx + 6, 480), (cx - 8, 350)], fill=(102, 248, 206, 245), width=7)
        vd.line([(cx + 8, 772), (cx + 16, 620), (cx - 6, 480), (cx + 10, 350)], fill=(255, 218, 96, 245), width=6)
        vd.line([(cx + 8, 772), (cx + 16, 620), (cx - 6, 480), (cx + 10, 350)], fill=(255, 250, 214, 255), width=2)
    img.alpha_composite(vein.filter(ImageFilter.GaussianBlur(4.0)))
    img.alpha_composite(vein)

    if not is_yggdrasil:
        clusters = [
            (cx - 134, 344, 66, 38, -0.18),
            (cx + 136, 340, 66, 38, -0.18),
            (cx - 46, 304, 78, 46, -0.10),
            (cx + 48, 300, 78, 46, -0.10),
            (cx - 162, 276, 68, 42, -0.02),
            (cx + 164, 272, 68, 42, -0.02),
            (cx - 98, 248, 86, 52, 0.06),
            (cx + 102, 244, 86, 52, 0.06),
            (cx, 224, 96, 56, 0.12),
            (cx, 174, 82, 46, 0.18),
        ]
        img = draw_3d_leaf_canopy(img, clusters, np.random.default_rng(109), gold_fruit=False)
    else:
        back_ring = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        front_ring = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        draw_tilted_orbit_ring(
            back_ring, front_ring, cx, 324, 214, 58, tilt_deg=-14, width=6,
            gold_col=(244, 206, 98, 215), hi_col=(255, 248, 198, 235), dark_col=(82, 138, 118, 180), beads=8,
        )
        draw_tilted_orbit_ring(
            back_ring, front_ring, cx, 818, 112, 26, tilt_deg=4, width=5,
            gold_col=(255, 216, 102, 215), hi_col=(255, 250, 210, 235), dark_col=(118, 86, 28, 180), beads=6,
        )
        img.alpha_composite(back_ring)

        clusters = [
            (cx - 154, 384, 72, 46, -0.18),
            (cx + 154, 384, 72, 46, -0.18),
            (cx - 72, 366, 80, 50, -0.10),
            (cx + 72, 366, 80, 50, -0.10),
            (cx - 134, 276, 82, 54, 0.0),
            (cx + 134, 276, 82, 54, 0.0),
            (cx, 270, 98, 60, 0.08),
            (cx - 74, 182, 74, 50, 0.14),
            (cx + 74, 182, 74, 50, 0.14),
            (cx, 134, 84, 52, 0.22),
        ]
        img = draw_3d_leaf_canopy(img, clusters, np.random.default_rng(110), gold_fruit=True)

        fruits = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        fd = ImageDraw.Draw(fruits)
        fruit_pos = [
            (cx - 148, 372), (cx - 92, 344), (cx + 96, 348), (cx + 152, 376),
            (cx - 126, 266), (cx - 38, 252), (cx + 46, 258), (cx + 128, 270),
            (cx - 64, 178), (cx + 68, 176), (cx, 138), (cx - 14, 312), (cx + 22, 206),
        ]
        for fx, fy in fruit_pos:
            fd.ellipse([fx - 9, fy - 9, fx + 9, fy + 9], fill=(255, 198, 52, 255), outline=(146, 82, 18, 255), width=2)
            fd.ellipse([fx - 5, fy - 6, fx + 1, fy], fill=(255, 248, 204, 255))
        img.alpha_composite(fruits.filter(ImageFilter.GaussianBlur(5.0)))
        img.alpha_composite(fruits)
        img.alpha_composite(front_ring)

    return add_soft_outline(img, color=(16, 20, 14, 220), radius=3)


# ============================================================================
# 5. MED 4d — CORAL TRANSLUCENCY SUBSURFACE BOOST
# ============================================================================

def boost_coral_translucency(coral_img: Image.Image) -> Image.Image:
    """Enhance warm coral-pink / amber subsurface translucency along coral branch outer edges & tips."""
    arr = np.array(coral_img.convert("RGBA"), dtype=np.float32)
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]

    coral_mask = ((r > g + 34.0) & (r > b + 34.0) & (a > 30)).astype(np.float32)
    if np.sum(coral_mask) < 100:
        return coral_img

    cm_img = Image.fromarray((coral_mask * 255.0).clip(0, 255).astype(np.uint8), "L")
    inner = np.array(cm_img.filter(ImageFilter.GaussianBlur(4.5)), dtype=np.float32) / 255.0
    # Pixels near the boundary/tips of the coral branches have lower inner value -> strong SSS transmission
    sss_edge = np.clip((1.0 - inner) * 1.65, 0.0, 1.0) * coral_mask

    out = arr.copy()
    out[..., 0] = np.clip(r + sss_edge * 68.0 + coral_mask * 12.0, 0, 255)
    out[..., 1] = np.clip(g + sss_edge * 54.0 + coral_mask * 6.0, 0, 255)
    out[..., 2] = np.clip(b + sss_edge * 42.0, 0, 255)
    boosted = Image.fromarray(out.astype(np.uint8), "RGBA")

    glow_arr = np.zeros_like(arr)
    glow_arr[..., 0] = 255.0
    glow_arr[..., 1] = 128.0
    glow_arr[..., 2] = 112.0
    glow_arr[..., 3] = np.clip(sss_edge * 115.0, 0, 255)
    glow_img = Image.fromarray(glow_arr.astype(np.uint8), "RGBA").filter(ImageFilter.GaussianBlur(7.0))

    final = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    final.alpha_composite(glow_img)
    final.alpha_composite(boosted)
    return final


def verify_and_sync_all_dirs():
    """Sync all 79 PNGs identically across all 3 directories and verify 0 MD5 mismatches."""
    src = OUT_DIRS[2]
    files = sorted(fn for fn in os.listdir(src) if fn.endswith(".png"))
    for fn in files:
        sp = os.path.join(src, fn)
        for d in OUT_DIRS[:2]:
            os.makedirs(d, exist_ok=True)
            dp = os.path.join(d, fn)
            if not (os.path.exists(dp) and os.path.samefile(sp, dp)):
                shutil.copy2(sp, dp)

    mismatches = 0
    for fn in files:
        hashes = []
        for d in OUT_DIRS:
            p = os.path.join(d, fn)
            if not os.path.exists(p):
                hashes.append("MISSING")
            else:
                hashes.append(hashlib.md5(open(p, "rb").read()).hexdigest())
        if len(set(hashes)) != 1:
            print(f"MISMATCH: {fn} -> {hashes}")
            mismatches += 1
    print(f"Verified {len(files)} PNGs across {len(OUT_DIRS)} dirs: MD5 mismatches = {mismatches}")
    assert mismatches == 0, f"Found {mismatches} MD5 mismatches!"


def main():
    print("=== v9 Sword Sprite Precision Fix Pass ===")

    saw_names = [
        "is_this_a_saw",
        "plate_chewing_sawblade",
        "interlocking_steel_sawblade",
        "steel_grinding_shredder",
        "mountain_cutting_saw",
        "unstoppable_gears_of_ruin",
    ]
    for idx, name in enumerate(saw_names, start=1):
        save_all(paint_sawblade_tier(idx), name)
    print(f"  [OK] Sawblade (6 tiers): {', '.join(saw_names)}")

    rune_map = [
        (3, "overcharged_blade"),
        (4, "archmages_arcane_engine"),
        (5, "reality_cracking_blade"),
    ]
    for tier, name in rune_map:
        save_all(paint_runeblade_tier(tier), name)
    print("  [OK] Runeblade (tiers 3-5): overcharged_blade, archmages_arcane_engine, reality_cracking_blade")

    holy_map = [
        (4, "blade_of_the_worthy_king"),
        (5, "sword_of_the_promised_dawn"),
        (6, "excalibur"),
    ]
    for tier, name in holy_map:
        save_all(paint_holy_high(tier), name)
    print("  [OK] Holy (tiers 4-6): blade_of_the_worthy_king, sword_of_the_promised_dawn, excalibur")

    save_all(paint_frozen_tuna(), "frozen_tuna")
    save_all(paint_kraken_tentacle(), "kraken_tentacle")
    save_all(paint_leviathans_fang(), "leviathans_fang")
    save_all(paint_angry_hunk_of_metal(), "angry_hunk_of_metal")
    save_all(paint_sovereign_of_blades(), "sovereign_of_blades")
    save_all(paint_worldtree_distinct(is_yggdrasil=False), "tree_that_holds_the_world")
    save_all(paint_worldtree_distinct(is_yggdrasil=True), "yggdrasil")
    print("  [OK] MED 3 (7 sprites): frozen_tuna, kraken_tentacle, leviathans_fang, angry_hunk_of_metal, sovereign_of_blades, tree_that_holds_the_world, yggdrasil")

    coral_base, coral_lum = paint_coral_altar_blade()
    coral_boosted = boost_coral_translucency(coral_base)
    save_all(coral_boosted, "coral_altar_blade")
    cb_arr = np.array(coral_boosted, dtype=np.float32)
    boosted_lum = (0.299 * cb_arr[..., 0] + 0.587 * cb_arr[..., 1] + 0.114 * cb_arr[..., 2]) / 255.0
    coral_rb = paint_coral_altar_rainbow(coral_boosted, boosted_lum)
    save_all(coral_rb, "coral_altar_blade_rainbow")
    print("  [OK] MED 4d: coral_altar_blade & coral_altar_blade_rainbow translucency boosted")

    verify_and_sync_all_dirs()


if __name__ == "__main__":
    main()
