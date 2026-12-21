#!/usr/bin/env python3
"""Redraw coffin_lid_greatsword and coral_altar_blade to match forgetax_ref_swords 3004/207.
Output: 384x768 transparent PNG, tip up, nearest-neighbor pixel style.
"""
from PIL import Image, ImageDraw
import os

W, H = 384, 768
OUT_DIRS = [
    "/workspace/tiejiang-zaojianpu/unity-project/Assets/_Project/Textures/Swords",
    "/workspace/tiejiang-zaojianpu/unity-project/Assets/_Project/Resources/Swords",
    "/workspace/tiejiang-zaojianpu/tools/unity-preview-render/Textures/Swords",
]

def save(img, name):
    for d in OUT_DIRS:
        os.makedirs(d, exist_ok=True)
        path = os.path.join(d, name + ".png")
        img.save(path, "PNG")
        print("wrote", path, img.size)

def px(draw, pts, fill):
    draw.polygon(pts, fill=fill)

def paint_coffin():
    """Match 3004: wide coffin hex, brown wood + gold rim, gold cross near tip,
    dark band lower third, short dark grip with gold/red, tip up."""
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = W // 2

    # Proportions from ref: blade dominates, grip short ~12% height
    tip_y = 36
    blade_top = tip_y + 18
    shoulder_y = tip_y + 70
    band_y = int(H * 0.58)
    blade_bot = int(H * 0.78)
    grip_top = blade_bot
    grip_bot = int(H * 0.96)
    half_w_mid = 78   # wide coffin
    half_w_tip = 28
    half_w_bot = 62

    wood = (158, 112, 68, 255)
    wood_dk = (110, 72, 42, 255)
    wood_lt = (186, 142, 92, 255)
    wood_mid = (138, 96, 56, 255)
    gold = (212, 168, 58, 255)
    gold_dk = (160, 118, 36, 255)
    gold_lt = (236, 200, 90, 255)
    outline = (18, 12, 8, 255)
    grip_c = (42, 30, 22, 255)
    red = (160, 48, 40, 255)
    strap = (72, 78, 88, 255)
    strap_lt = (130, 138, 150, 255)

    # Outer coffin silhouette (slight hex / coffin lid)
    # tip point -> shoulders -> parallel sides -> taper to grip
    outline_pts = [
        (cx, tip_y),
        (cx + half_w_tip, blade_top),
        (cx + half_w_mid, shoulder_y),
        (cx + half_w_mid + 4, band_y),
        (cx + half_w_bot, blade_bot),
        (cx - half_w_bot, blade_bot),
        (cx - half_w_mid - 4, band_y),
        (cx - half_w_mid, shoulder_y),
        (cx - half_w_tip, blade_top),
    ]
    # thick black outline
    d.polygon(outline_pts, fill=outline)
    # inset for gold rim
    def inset(pts, s=6):
        out = []
        for x, y in pts:
            dx = 0 if x == cx else (-s if x > cx else s)
            dy = s if y == tip_y else (s if y >= blade_bot - 2 else 0)
            if y == tip_y:
                out.append((cx, tip_y + s))
            else:
                out.append((x + dx, y + dy if y < shoulder_y else y))
        # rebuild cleaner inset polygon
        return [
            (cx, tip_y + 8),
            (cx + half_w_tip - 6, blade_top + 4),
            (cx + half_w_mid - 6, shoulder_y + 2),
            (cx + half_w_mid - 2, band_y),
            (cx + half_w_bot - 6, blade_bot - 4),
            (cx - half_w_bot + 6, blade_bot - 4),
            (cx - half_w_mid + 2, band_y),
            (cx - half_w_mid + 6, shoulder_y + 2),
            (cx - half_w_tip + 6, blade_top + 4),
        ]
    gold_pts = inset(outline_pts)
    d.polygon(gold_pts, fill=gold)

    # wood face inset from gold
    wood_pts = [
        (cx, tip_y + 16),
        (cx + half_w_tip - 14, blade_top + 10),
        (cx + half_w_mid - 14, shoulder_y + 6),
        (cx + half_w_mid - 10, band_y),
        (cx + half_w_bot - 14, blade_bot - 12),
        (cx - half_w_bot + 14, blade_bot - 12),
        (cx - half_w_mid + 10, band_y),
        (cx - half_w_mid + 14, shoulder_y + 6),
        (cx - half_w_tip + 14, blade_top + 10),
    ]
    d.polygon(wood_pts, fill=wood)

    # vertical plank seams
    for ox, col in [(-36, wood_dk), (-18, wood_mid), (0, wood_dk), (18, wood_mid), (36, wood_dk)]:
        d.line([(cx + ox, tip_y + 40), (cx + ox, blade_bot - 18)], fill=col, width=3)
    # left highlight plank
    d.line([(cx - 48, tip_y + 50), (cx - 48, blade_bot - 20)], fill=wood_lt, width=4)

    # tip diamond / darker panel
    tip_panel = [
        (cx, tip_y + 22),
        (cx + 22, tip_y + 48),
        (cx + 18, tip_y + 88),
        (cx - 18, tip_y + 88),
        (cx - 22, tip_y + 48),
    ]
    d.polygon(tip_panel, fill=wood_dk)
    # gold cross near tip
    cross_y = tip_y + 55
    d.rectangle([cx - 4, cross_y - 16, cx + 4, cross_y + 16], fill=gold_lt)
    d.rectangle([cx - 14, cross_y - 4, cx + 14, cross_y + 4], fill=gold_lt)
    d.rectangle([cx - 2, cross_y - 14, cx + 2, cross_y + 14], fill=gold)
    d.rectangle([cx - 12, cross_y - 2, cx + 12, cross_y + 2], fill=gold)

    # two vertical metal straps (like ft-2 / ref)
    for sx in (-28, 28):
        d.rectangle([cx + sx - 5, shoulder_y + 20, cx + sx + 5, blade_bot - 20], fill=strap)
        d.rectangle([cx + sx - 3, shoulder_y + 22, cx + sx + 2, blade_bot - 22], fill=strap_lt)
        # rivets
        for ry in range(shoulder_y + 40, blade_bot - 30, 55):
            d.ellipse([cx + sx - 4, ry - 4, cx + sx + 4, ry + 4], fill=gold_dk)

    # dark horizontal band lower third
    d.rectangle([cx - half_w_mid + 8, band_y - 8, cx + half_w_mid - 8, band_y + 14], fill=wood_dk)
    d.rectangle([cx - half_w_mid + 12, band_y - 4, cx + half_w_mid - 12, band_y + 10], fill=(90, 58, 34, 255))

    # metal guard
    gw = 54
    d.rectangle([cx - gw, grip_top - 6, cx + gw, grip_top + 10], fill=outline)
    d.rectangle([cx - gw + 3, grip_top - 3, cx + gw - 3, grip_top + 7], fill=strap)
    d.rectangle([cx - gw + 6, grip_top - 1, cx + gw - 6, grip_top + 4], fill=gold_dk)
    # red inlays on guard
    d.rectangle([cx - gw + 10, grip_top, cx - gw + 18, grip_top + 5], fill=red)
    d.rectangle([cx + gw - 18, grip_top, cx + gw - 10, grip_top + 5], fill=red)

    # short grip
    d.rectangle([cx - 14, grip_top + 8, cx + 14, grip_bot - 8], fill=grip_c)
    for gy in range(grip_top + 14, grip_bot - 16, 10):
        d.rectangle([cx - 12, gy, cx + 12, gy + 3], fill=(28, 20, 14, 255))
    # red wraps
    d.rectangle([cx - 13, grip_top + 12, cx + 13, grip_top + 18], fill=red)
    d.rectangle([cx - 13, grip_top + 22, cx + 13, grip_top + 28], fill=red)
    # pommel
    d.ellipse([cx - 16, grip_bot - 18, cx + 16, grip_bot], fill=outline)
    d.ellipse([cx - 12, grip_bot - 14, cx + 12, grip_bot - 2], fill=gold_dk)
    d.ellipse([cx - 6, grip_bot - 10, cx + 6, grip_bot - 4], fill=gold)

    save(img, "coffin_lid_greatsword")
    return img

def paint_coral():
    """Match 207: pale cream blade, chunky red/orange coral branches both edges,
    teal ornate guard with gold, short dark grip. Tip up."""
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = W // 2

    cream = (236, 228, 210, 255)
    cream_dk = (200, 190, 168, 255)
    cream_lt = (248, 244, 230, 255)
    coral = (196, 64, 58, 255)
    coral_dk = (140, 36, 40, 255)
    coral_lt = (232, 110, 78, 255)
    coral_or = (220, 92, 48, 255)
    teal = (28, 110, 118, 255)
    teal_dk = (16, 72, 80, 255)
    teal_lt = (48, 150, 150, 255)
    gold = (220, 180, 60, 255)
    gold_lt = (240, 210, 100, 255)
    outline = (12, 10, 18, 255)
    grip_c = (36, 28, 24, 255)

    tip_y = 28
    blade_bot = int(H * 0.78)
    half = 22  # central blade half-width (ref is relatively narrow core)

    # coral clusters along both sides — draw BEFORE blade core so blade sits on top of stems base
    # denser mid-upper, thinner near tip and base
    import random
    rng = random.Random(207)

    def branch(side, y0, length, thick, ang_spread=0.55):
        # side: -1 left, +1 right
        base_x = cx + side * (half - 2)
        # main stem
        tip_x = base_x + side * length
        tip_yy = y0 - int(length * 0.35) + rng.randint(-6, 6)
        mid_x = (base_x + tip_x) // 2 + rng.randint(-4, 4)
        mid_y = (y0 + tip_yy) // 2
        # thick polygon stem
        t = max(4, thick)
        pts = [
            (base_x, y0 - t // 2),
            (base_x, y0 + t // 2),
            (mid_x + side * 2, mid_y + t // 3),
            (tip_x, tip_yy + 2),
            (tip_x - side * 3, tip_yy - 2),
            (mid_x - side * 2, mid_y - t // 3),
        ]
        d.polygon(pts, fill=coral_dk)
        d.polygon([
            (base_x + side, y0 - t // 3),
            (mid_x, mid_y - 1),
            (tip_x - side, tip_yy),
            (mid_x + side, mid_y + 2),
            (base_x + side, y0 + t // 4),
        ], fill=coral)
        # bulb tip
        r = 6 + thick // 2
        d.ellipse([tip_x - r, tip_yy - r, tip_x + r, tip_yy + r], fill=coral_lt)
        d.ellipse([tip_x - r + 2, tip_yy - r + 2, tip_x + r - 3, tip_yy + r - 3], fill=coral_or)
        # secondary nubs
        if length > 28:
            nx = mid_x + side * (8 + rng.randint(0, 6))
            ny = mid_y - 8
            nr = 5 + rng.randint(0, 3)
            d.ellipse([nx - nr, ny - nr, nx + nr, ny + nr], fill=coral)
            d.ellipse([nx - nr + 1, ny - nr + 1, nx + nr - 2, ny + nr - 2], fill=coral_lt)

    # place branches
    ys = list(range(tip_y + 50, blade_bot - 30, 22))
    for i, y in enumerate(ys):
        dens = 1.0
        if y < tip_y + 100:
            dens = 0.55
        if y > blade_bot - 100:
            dens = 0.5
        # longer in mid
        midness = 1.0 - abs((y - (tip_y + blade_bot) / 2) / ((blade_bot - tip_y) / 2))
        length = int(28 + 38 * midness * dens) + rng.randint(-4, 6)
        thick = 6 + int(6 * midness)
        if rng.random() < 0.15 + 0.55 * dens:
            branch(-1, y + rng.randint(-4, 4), length, thick)
        if rng.random() < 0.15 + 0.55 * dens:
            branch(+1, y + rng.randint(-4, 4), length + rng.randint(-5, 5), thick)

    # extra dense mid clusters
    for y in range(tip_y + 120, tip_y + 380, 18):
        branch(-1, y, 40 + rng.randint(0, 20), 8 + rng.randint(0, 4))
        branch(+1, y + 6, 36 + rng.randint(0, 22), 7 + rng.randint(0, 5))
        if rng.random() < 0.5:
            branch(-1, y + 8, 24, 6)
        if rng.random() < 0.5:
            branch(+1, y - 4, 22, 5)

    # central cream blade (on top)
    blade_pts = [
        (cx, tip_y),
        (cx + half + 2, tip_y + 28),
        (cx + half + 6, tip_y + 80),
        (cx + half + 4, blade_bot - 40),
        (cx + half - 2, blade_bot),
        (cx - half + 2, blade_bot),
        (cx - half - 4, blade_bot - 40),
        (cx - half - 6, tip_y + 80),
        (cx - half - 2, tip_y + 28),
    ]
    d.polygon(blade_pts, fill=outline)
    inner = [
        (cx, tip_y + 6),
        (cx + half - 2, tip_y + 30),
        (cx + half + 2, tip_y + 82),
        (cx + half, blade_bot - 42),
        (cx + half - 6, blade_bot - 4),
        (cx - half + 6, blade_bot - 4),
        (cx - half, blade_bot - 42),
        (cx - half - 2, tip_y + 82),
        (cx - half + 2, tip_y + 30),
    ]
    d.polygon(inner, fill=cream)
    # center fuller highlight
    d.line([(cx - 4, tip_y + 40), (cx - 4, blade_bot - 20)], fill=cream_lt, width=5)
    d.line([(cx + 3, tip_y + 50), (cx + 3, blade_bot - 30)], fill=cream_dk, width=3)

    # ornate teal guard
    gy = blade_bot
    # winged / ornate shape
    guard = [
        (cx - 58, gy + 4),
        (cx - 48, gy - 8),
        (cx - 20, gy - 4),
        (cx - 8, gy - 12),
        (cx + 8, gy - 12),
        (cx + 20, gy - 4),
        (cx + 48, gy - 8),
        (cx + 58, gy + 4),
        (cx + 50, gy + 16),
        (cx + 18, gy + 12),
        (cx - 18, gy + 12),
        (cx - 50, gy + 16),
    ]
    d.polygon(guard, fill=outline)
    guard2 = [
        (cx - 52, gy + 5),
        (cx - 44, gy - 4),
        (cx - 18, gy),
        (cx - 6, gy - 8),
        (cx + 6, gy - 8),
        (cx + 18, gy),
        (cx + 44, gy - 4),
        (cx + 52, gy + 5),
        (cx + 46, gy + 12),
        (cx + 16, gy + 8),
        (cx - 16, gy + 8),
        (cx - 46, gy + 12),
    ]
    d.polygon(guard2, fill=teal)
    # gold accents on guard
    d.ellipse([cx - 36, gy - 2, cx - 24, gy + 10], fill=gold)
    d.ellipse([cx + 24, gy - 2, cx + 36, gy + 10], fill=gold)
    d.ellipse([cx - 10, gy - 6, cx + 10, gy + 6], fill=teal_lt)
    d.ellipse([cx - 6, gy - 3, cx + 6, gy + 3], fill=gold_lt)

    # grip
    d.rectangle([cx - 12, gy + 12, cx + 12, int(H * 0.95)], fill=grip_c)
    d.rectangle([cx - 10, gy + 14, cx + 10, gy + 20], fill=teal_dk)
    d.rectangle([cx - 10, gy + 28, cx + 10, gy + 32], fill=(60, 48, 40, 255))
    # pommel
    py = int(H * 0.95)
    d.ellipse([cx - 14, py - 8, cx + 14, py + 8], fill=outline)
    d.ellipse([cx - 10, py - 5, cx + 10, py + 5], fill=teal_dk)

    save(img, "coral_altar_blade")
    return img

if __name__ == "__main__":
    paint_coffin()
    paint_coral()
    print("done")
