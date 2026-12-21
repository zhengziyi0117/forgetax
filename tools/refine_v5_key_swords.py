#!/usr/bin/env python3
"""v5 key sword redraws — own procedural pixel art, 384x768 tip-up RGBA.
Targets ref aspect ratios from forgetax_ref_swords (silhouette/color only):
  coffin 3004 ~0.49 w/h, coral 207 ~0.60, decent iron 39 ~0.29
"""
from __future__ import annotations
import math, os, random
from PIL import Image, ImageDraw, ImageFilter

ROOT = "/workspace/tiejiang-zaojianpu"
OUTS = [
    f"{ROOT}/unity-project/Assets/_Project/Textures/Swords",
    f"{ROOT}/unity-project/Assets/_Project/Resources/Swords",
    f"{ROOT}/tools/unity-preview-render/Textures/Swords",
]
for d in OUTS:
    os.makedirs(d, exist_ok=True)

W, H = 384, 768

def save(img: Image.Image, name: str):
    # hard nearest-neighbor feel: no accidental AA
    for d in OUTS:
        path = os.path.join(d, name + ".png")
        img.save(path, "PNG")
        print("wrote", path)

def new():
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))

def clamp(v, a=0, b=255):
    return max(a, min(b, int(v)))

def mix(a, b, t):
    return tuple(clamp(a[i] * (1 - t) + b[i] * t) for i in range(3))

def outline_composite(img, color=(12, 10, 8, 255), rad=3):
    alpha = img.split()[-1]
    dil = alpha.filter(ImageFilter.MaxFilter(rad * 2 + 1))
    base = Image.new("RGBA", img.size, (0, 0, 0, 0))
    bp, ap, sp = base.load(), dil.load(), alpha.load()
    for y in range(H):
        for x in range(W):
            if ap[x, y] > 40 and sp[x, y] < 16:
                bp[x, y] = color
    return Image.alpha_composite(base, img)


# ─── 棺盖巨剑 ───────────────────────────────────────────────
def paint_coffin():
    """Broad hexagonal coffin lid. Tip-up. Vertical plank seams (= lengthwise on anvil).
    Target content width ~320/768 ≈ 0.42–0.49 like ref 3004 / ft-2."""
    img = new()
    d = ImageDraw.Draw(img)
    cx = W // 2

    tip_y = 28
    shoulder_y = 95
    band_y = int(H * 0.62)
    blade_bot = int(H * 0.80)
    grip_bot = int(H * 0.97)

    # Wide coffin — use nearly full canvas width
    half_tip = 36
    half_mid = 158   # ~316 px wide
    half_bot = 132

    wood = (168, 122, 74)
    wood_lt = (198, 156, 100)
    wood_dk = (118, 78, 44)
    wood_mid = (148, 104, 62)
    gold = (220, 176, 56)
    gold_lt = (242, 208, 96)
    gold_dk = (168, 124, 36)
    strap = (78, 84, 96)
    strap_lt = (140, 148, 162)
    outline = (16, 10, 6)
    grip_c = (40, 28, 20)
    red = (168, 48, 40)

    # Outer silhouette (slight coffin hex)
    outer = [
        (cx, tip_y),
        (cx + half_tip, tip_y + 22),
        (cx + half_mid, shoulder_y),
        (cx + half_mid + 2, band_y),
        (cx + half_bot, blade_bot),
        (cx - half_bot, blade_bot),
        (cx - half_mid - 2, band_y),
        (cx - half_mid, shoulder_y),
        (cx - half_tip, tip_y + 22),
    ]
    d.polygon(outer, fill=outline + (255,))

    # Gold rim inset
    gold_pts = [
        (cx, tip_y + 10),
        (cx + half_tip - 8, tip_y + 26),
        (cx + half_mid - 8, shoulder_y + 4),
        (cx + half_mid - 6, band_y),
        (cx + half_bot - 10, blade_bot - 8),
        (cx - half_bot + 10, blade_bot - 8),
        (cx - half_mid + 6, band_y),
        (cx - half_mid + 8, shoulder_y + 4),
        (cx - half_tip + 8, tip_y + 26),
    ]
    d.polygon(gold_pts, fill=gold + (255,))

    # Wood face
    wood_pts = [
        (cx, tip_y + 20),
        (cx + half_tip - 18, tip_y + 34),
        (cx + half_mid - 18, shoulder_y + 10),
        (cx + half_mid - 16, band_y),
        (cx + half_bot - 20, blade_bot - 18),
        (cx - half_bot + 20, blade_bot - 18),
        (cx - half_mid + 16, band_y),
        (cx - half_mid + 18, shoulder_y + 10),
        (cx - half_tip + 18, tip_y + 34),
    ]
    d.polygon(wood_pts, fill=wood + (255,))

    # ~6 vertical planks (lengthwise boards)
    plank_xs = [-120, -80, -40, 0, 40, 80, 120]
    for i, ox in enumerate(plank_xs):
        col = wood_lt if i % 2 == 0 else wood_mid
        d.line([(cx + ox, tip_y + 48), (cx + ox, blade_bot - 24)], fill=col + (230,), width=4)
        # dark seam beside
        d.line([(cx + ox + 8, tip_y + 50), (cx + ox + 8, blade_bot - 26)], fill=wood_dk + (180,), width=2)

    # tip dark panel + gold cross
    tip_panel = [
        (cx, tip_y + 24),
        (cx + 28, tip_y + 52),
        (cx + 22, tip_y + 100),
        (cx - 22, tip_y + 100),
        (cx - 28, tip_y + 52),
    ]
    d.polygon(tip_panel, fill=wood_dk + (255,))
    cy = tip_y + 62
    d.rectangle([cx - 5, cy - 22, cx + 5, cy + 22], fill=gold_lt + (255,))
    d.rectangle([cx - 18, cy - 5, cx + 18, cy + 5], fill=gold_lt + (255,))
    d.rectangle([cx - 3, cy - 18, cx + 3, cy + 18], fill=gold + (255,))
    d.rectangle([cx - 14, cy - 3, cx + 14, cy + 3], fill=gold + (255,))

    # Two metal straps ACROSS the lid (horizontal in tip-up = across width when tip-right → vertical bands on anvil… 
    # ft-2 shows straps crossing the planks = perpendicular to plank length = across width when tip-right
    # tip-up: straps = horizontal bars)
    for sy in (shoulder_y + 70, int((shoulder_y + blade_bot) * 0.55), blade_bot - 70):
        hw = half_mid - 14 if sy < band_y else half_bot - 10
        d.rectangle([cx - hw, sy - 9, cx + hw, sy + 9], fill=outline + (255,))
        d.rectangle([cx - hw + 2, sy - 7, cx + hw - 2, sy + 7], fill=strap + (255,))
        d.rectangle([cx - hw + 4, sy - 4, cx + hw - 4, sy + 3], fill=strap_lt + (220,))
        for rx in (-hw + 18, -hw // 2, 0, hw // 2, hw - 18):
            d.ellipse([cx + rx - 5, sy - 5, cx + rx + 5, sy + 5], fill=gold_dk + (255,))
            d.ellipse([cx + rx - 3, sy - 3, cx + rx + 3, sy + 3], fill=gold + (255,))

    # dark lower band
    d.rectangle([cx - half_mid + 12, band_y - 10, cx + half_mid - 12, band_y + 16], fill=wood_dk + (255,))
    d.rectangle([cx - half_mid + 18, band_y - 4, cx + half_mid - 18, band_y + 10], fill=(88, 56, 32, 255))

    # guard
    gw = 70
    d.rectangle([cx - gw, blade_bot - 4, cx + gw, blade_bot + 14], fill=outline + (255,))
    d.rectangle([cx - gw + 3, blade_bot - 1, cx + gw - 3, blade_bot + 11], fill=strap + (255,))
    d.rectangle([cx - gw + 8, blade_bot + 2, cx - gw + 22, blade_bot + 8], fill=red + (255,))
    d.rectangle([cx + gw - 22, blade_bot + 2, cx + gw - 8, blade_bot + 8], fill=red + (255,))
    d.rectangle([cx - 20, blade_bot + 1, cx + 20, blade_bot + 9], fill=gold_dk + (255,))

    # short grip
    d.rectangle([cx - 16, blade_bot + 12, cx + 16, grip_bot - 10], fill=grip_c + (255,))
    for gy in range(blade_bot + 18, grip_bot - 20, 11):
        d.rectangle([cx - 14, gy, cx + 14, gy + 4], fill=(26, 18, 12, 255))
    d.rectangle([cx - 15, blade_bot + 16, cx + 15, blade_bot + 24], fill=red + (255,))
    d.rectangle([cx - 15, blade_bot + 30, cx + 15, blade_bot + 38], fill=red + (255,))
    # pommel
    d.ellipse([cx - 18, grip_bot - 22, cx + 18, grip_bot - 2], fill=outline + (255,))
    d.ellipse([cx - 13, grip_bot - 18, cx + 13, grip_bot - 5], fill=gold_dk + (255,))
    d.ellipse([cx - 6, grip_bot - 14, cx + 6, grip_bot - 8], fill=gold + (255,))

    img = outline_composite(img, outline + (255,), 2)
    save(img, "coffin_lid_greatsword")
    return img


# ─── 珊瑚祭坛剑 ─────────────────────────────────────────────
def paint_coral():
    """Ivory blade wrapped in chunky branching red coral, teal/gold guard. Tip-up."""
    img = new()
    d = ImageDraw.Draw(img)
    cx = W // 2
    rng = random.Random(207)

    cream = (240, 230, 210)
    cream_dk = (200, 188, 164)
    cream_lt = (252, 246, 232)
    coral = (200, 58, 52)
    coral_dk = (140, 32, 36)
    coral_lt = (236, 108, 72)
    coral_or = (228, 96, 44)
    teal = (32, 120, 128)
    teal_dk = (16, 78, 86)
    teal_lt = (56, 168, 164)
    gold = (228, 186, 62)
    outline = (10, 8, 14)
    grip_c = (34, 26, 22)

    tip_y = 22
    blade_bot = int(H * 0.76)
    half = 26  # ivory core (coral provides mass)

    def blob(x, y, r, fill):
        d.ellipse([x - r, y - r, x + r, y + r], fill=fill + (255,))

    def branch(side, y0, length, thick):
        base_x = cx + side * (half - 1)
        tip_x = base_x + side * length
        tip_yy = y0 - int(length * 0.4) + rng.randint(-8, 8)
        mid_x = (base_x + tip_x) // 2 + rng.randint(-5, 5)
        mid_y = (y0 + tip_yy) // 2
        t = max(5, thick)
        stem = [
            (base_x, y0 - t // 2),
            (base_x, y0 + t // 2),
            (mid_x + side * 3, mid_y + t // 3),
            (tip_x, tip_yy + 3),
            (tip_x - side * 4, tip_yy - 3),
            (mid_x - side * 2, mid_y - t // 3),
        ]
        d.polygon(stem, fill=coral_dk + (255,))
        d.polygon([
            (base_x + side, y0 - t // 4),
            (mid_x, mid_y - 2),
            (tip_x - side, tip_yy),
            (mid_x + side * 2, mid_y + 3),
            (base_x + side, y0 + t // 5),
        ], fill=coral + (255,))
        r = 7 + thick // 2
        blob(tip_x, tip_yy, r, coral_lt)
        blob(tip_x - side * 2, tip_yy + 2, max(4, r - 3), coral_or)
        # side nub
        if length > 32:
            nx = mid_x + side * (10 + rng.randint(0, 8))
            ny = mid_y - 10 + rng.randint(-4, 4)
            nr = 6 + rng.randint(0, 4)
            blob(nx, ny, nr, coral)
            blob(nx + side * 2, ny - 2, max(3, nr - 2), coral_lt)
            # tertiary
            if rng.random() > 0.35:
                blob(nx + side * (nr + 4), ny + rng.randint(-6, 6), 4 + rng.randint(0, 3), coral_or)

    # Dense coral both sides BEFORE blade so core sits on top
    ys = list(range(tip_y + 40, blade_bot - 20, 16))
    for i, y in enumerate(ys):
        midness = 1.0 - abs((y - (tip_y + blade_bot) / 2) / ((blade_bot - tip_y) / 2))
        length = int(52 + midness * 70 + rng.randint(-6, 12))
        thick = int(6 + midness * 8)
        if y < tip_y + 80:
            length = int(length * 0.55)
        if y > blade_bot - 80:
            length = int(length * 0.6)
        branch(-1, y, length, thick)
        branch(+1, y + rng.randint(-4, 4), length + rng.randint(-8, 8), thick)
        # occasional face nubs on blade
        if i % 3 == 0:
            blob(cx + rng.randint(-10, 10), y + 4, 4 + rng.randint(0, 3), coral_or)

    # ivory blade core
    blade = [
        (cx, tip_y),
        (cx + half - 4, tip_y + 28),
        (cx + half, tip_y + 70),
        (cx + half, blade_bot - 8),
        (cx - half, blade_bot - 8),
        (cx - half, tip_y + 70),
        (cx - half + 4, tip_y + 28),
    ]
    d.polygon(blade, fill=outline + (255,))
    inner = [
        (cx, tip_y + 8),
        (cx + half - 10, tip_y + 32),
        (cx + half - 6, tip_y + 74),
        (cx + half - 6, blade_bot - 14),
        (cx - half + 6, blade_bot - 14),
        (cx - half + 6, tip_y + 74),
        (cx - half + 10, tip_y + 32),
    ]
    d.polygon(inner, fill=cream + (255,))
    # fuller
    d.line([(cx, tip_y + 40), (cx, blade_bot - 20)], fill=cream_dk + (200,), width=4)
    d.line([(cx - 4, tip_y + 50), (cx - 4, blade_bot - 24)], fill=cream_lt + (160,), width=2)
    # coral dots on face
    for y in range(tip_y + 60, blade_bot - 40, 28):
        blob(cx + rng.randint(-12, 12), y, 3 + rng.randint(0, 2), coral_lt)

    # Teal ornate guard (ref has teal/blue base near guard)
    gy = blade_bot
    # teal flared base wrapping up onto blade
    teal_base = [
        (cx - half - 8, gy - 36),
        (cx - half + 2, gy - 70),
        (cx + half - 2, gy - 70),
        (cx + half + 8, gy - 36),
        (cx + 78, gy + 6),
        (cx + 70, gy + 22),
        (cx - 70, gy + 22),
        (cx - 78, gy + 6),
    ]
    d.polygon(teal_base, fill=outline + (255,))
    d.polygon([
        (cx - half - 2, gy - 30),
        (cx - half + 6, gy - 62),
        (cx + half - 6, gy - 62),
        (cx + half + 2, gy - 30),
        (cx + 70, gy + 4),
        (cx + 62, gy + 16),
        (cx - 62, gy + 16),
        (cx - 70, gy + 4),
    ], fill=teal + (255,))
    # teal highlights / gold studs
    d.polygon([
        (cx - 40, gy - 50), (cx - 20, gy - 58), (cx - 8, gy - 40),
        (cx - 24, gy - 28), (cx - 48, gy - 32),
    ], fill=teal_lt + (220,))
    d.polygon([
        (cx + 40, gy - 50), (cx + 20, gy - 58), (cx + 8, gy - 40),
        (cx + 24, gy - 28), (cx + 48, gy - 32),
    ], fill=teal_dk + (200,))
    for sx in (-58, -28, 28, 58):
        blob(cx + sx, gy + 6, 6, gold)
        blob(cx + sx, gy + 6, 3, (248, 220, 120))

    # short dark grip
    d.rectangle([cx - 14, gy + 18, cx + 14, int(H * 0.95)], fill=grip_c + (255,))
    for yy in range(gy + 24, int(H * 0.93), 10):
        d.rectangle([cx - 12, yy, cx + 12, yy + 3], fill=(22, 16, 12, 255))
    # pommel teal
    blob(cx, int(H * 0.955), 12, teal_dk)
    blob(cx, int(H * 0.955), 7, teal_lt)

    img = outline_composite(img, outline + (255,), 2)
    save(img, "coral_altar_blade")
    return img


# ─── +6 还算好用的铁剑 ──────────────────────────────────────
def paint_decent():
    """Wider steel blade with fuller, RGB guard accents — match ref 39 proportions."""
    img = new()
    d = ImageDraw.Draw(img)
    cx = W // 2

    tip_y = 30
    guard_y = 560
    half = 92  # match ref 39 ~0.29 w/h

    steel = (176, 184, 198)
    steel_lt = (220, 228, 240)
    steel_dk = (110, 118, 132)
    outline = (28, 32, 42)

    blade = [
        (cx, tip_y),
        (cx + half - 6, tip_y + 36),
        (cx + half, tip_y + 80),
        (cx + half, guard_y),
        (cx - half, guard_y),
        (cx - half, tip_y + 80),
        (cx - half + 6, tip_y + 36),
    ]
    d.polygon(blade, fill=outline + (255,))
    inner = [
        (cx, tip_y + 10),
        (cx + half - 12, tip_y + 40),
        (cx + half - 6, tip_y + 84),
        (cx + half - 6, guard_y - 4),
        (cx - half + 6, guard_y - 4),
        (cx - half + 6, tip_y + 84),
        (cx - half + 12, tip_y + 40),
    ]
    d.polygon(inner, fill=steel + (255,))
    # fuller groove
    d.rectangle([cx - 8, tip_y + 50, cx + 8, guard_y - 16], fill=steel_dk + (220,))
    d.rectangle([cx - 4, tip_y + 54, cx + 3, guard_y - 20], fill=steel_lt + (200,))
    # edge highlight left
    d.line([(cx - half + 10, tip_y + 50), (cx - half + 10, guard_y - 10)], fill=steel_lt + (180,), width=3)
    # edge dark right
    d.line([(cx + half - 10, tip_y + 50), (cx + half - 10, guard_y - 10)], fill=steel_dk + (200,), width=3)

    # crossguard with RGB blocks like ref
    gw, gt = 64, 18
    d.rectangle([cx - gw, guard_y - 4, cx + gw, guard_y + gt], fill=outline + (255,))
    d.rectangle([cx - gw + 3, guard_y - 1, cx - 18, guard_y + gt - 3], fill=(200, 56, 48, 255))
    d.rectangle([cx - 14, guard_y - 1, cx + 14, guard_y + gt - 3], fill=(220, 188, 56, 255))
    d.rectangle([cx + 18, guard_y - 1, cx + gw - 3, guard_y + gt - 3], fill=(56, 176, 196, 255))

    # grip
    d.rectangle([cx - 14, guard_y + gt, cx + 14, int(H * 0.94)], fill=(48, 42, 38, 255))
    for yy in range(guard_y + gt + 8, int(H * 0.92), 12):
        d.rectangle([cx - 12, yy, cx + 12, yy + 4], fill=(32, 32, 36, 255))
    # pommel
    d.ellipse([cx - 16, int(H * 0.93), cx + 16, int(H * 0.97)], fill=outline + (255,))
    d.ellipse([cx - 11, int(H * 0.935), cx + 11, int(H * 0.962)], fill=steel_dk + (255,))

    img = outline_composite(img, outline + (255,), 2)
    save(img, "decent_iron_sword")
    return img


# ─── Weak forms (silhouette/color pass) ─────────────────────
def paint_gram():
    """gram_fafnir — dark blade, drooping wing-claw guard."""
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    tip_y, guard_y = 36, 540
    half = 36
    blade = [(cx, tip_y), (cx+half, tip_y+50), (cx+half-2, guard_y), (cx-half+2, guard_y), (cx-half, tip_y+50)]
    d.polygon(blade, fill=(18,14,20,255))
    d.polygon([(cx, tip_y+12),(cx+half-10, tip_y+55),(cx+half-8, guard_y-6),(cx-half+8, guard_y-6),(cx-half+10, tip_y+55)], fill=(70,58,78,255))
    d.line([(cx, tip_y+40),(cx, guard_y-20)], fill=(120,90,140,200), width=4)
    # drooping wing-claw guards
    for side in (-1, 1):
        wing = [
            (cx + side * (half - 4), guard_y - 8),
            (cx + side * (half + 55), guard_y + 10),
            (cx + side * (half + 70), guard_y + 55),
            (cx + side * (half + 40), guard_y + 70),
            (cx + side * (half + 10), guard_y + 40),
            (cx + side * 8, guard_y + 18),
        ]
        d.polygon(wing, fill=(28, 22, 32, 255))
        d.polygon([
            (cx + side * (half + 4), guard_y),
            (cx + side * (half + 48), guard_y + 16),
            (cx + side * (half + 58), guard_y + 48),
            (cx + side * (half + 30), guard_y + 58),
            (cx + side * 12, guard_y + 22),
        ], fill=(90, 70, 55, 255))
        # claw tips
        for k, (ox, oy) in enumerate([(62, 58), (48, 72), (30, 78)]):
            d.polygon([
                (cx + side * (half + ox - 8), guard_y + oy - 10),
                (cx + side * (half + ox + 6), guard_y + oy + 4),
                (cx + side * (half + ox - 14), guard_y + oy + 8),
            ], fill=(40, 34, 42, 255))
    d.rectangle([cx-12, guard_y+16, cx+12, int(H*0.94)], fill=(36,28,30,255))
    d.ellipse([cx-14, int(H*0.935), cx+14, int(H*0.97)], fill=(120,90,40,255))
    save(outline_composite(img), "gram_fafnir")


def paint_young_jaw():
    """young_dragons_jaw — thick curved jawbone arc, teeth."""
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    # thick crescent / jaw arc (wider, more curved)
    bone = (220, 210, 190); bone_dk = (170, 155, 130); gum = (160, 70, 70)
    # main jaw body as thick curved polygon
    pts_outer = []
    pts_inner = []
    for i in range(18):
        t = i / 17
        ang = -0.55 + t * 1.15  # radians-ish curve
        y = 60 + int(t * 520)
        ox = int(math.sin(ang) * 150)
        ix = int(math.sin(ang) * 70)
        pts_outer.append((cx + ox, y))
        pts_inner.append((cx + ix, y + 8))
    poly = pts_outer + list(reversed(pts_inner))
    d.polygon(poly, fill=(20,16,12,255))
    d.polygon([(x, y) for (x,y) in [
        (p[0] + (1 if p[0]>cx else -1)*-4, p[1]) for p in poly
    ]], fill=bone+(255,))
    # redraw clean
    d.polygon(poly, fill=bone+(255,))
    # inner cavity
    inner = [(cx + int(math.sin(-0.55 + (i/14)*1.15)*80), 80+int(i/14*480)) for i in range(15)]
    inner2 = [(cx + int(math.sin(-0.55 + (i/14)*1.15)*40), 90+int(i/14*460)) for i in range(14, -1, -1)]
    d.polygon(inner+inner2, fill=bone_dk+(255,))
    d.polygon(inner+inner2, fill=gum+(200,))
    # teeth along inner edge
    for i in range(10):
        t = 0.1 + i * 0.08
        ang = -0.55 + t * 1.15
        y = 80 + int(t * 480)
        x = cx + int(math.sin(ang) * 70)
        d.polygon([(x, y), (x+8, y+18), (x-6, y+16)], fill=(245,240,230,255))
    # grip stub at bottom
    d.rectangle([cx-16, 600, cx+16, 730], fill=(50,40,35,255))
    d.ellipse([cx-18, 720, cx+18, 755], fill=(90,70,40,255))
    save(outline_composite(img), "young_dragons_jaw")


def paint_gears():
    """unstoppable_gears_of_ruin — stacked gear discs along blade."""
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    iron = (90, 95, 105); iron_lt = (150, 155, 165); rust = (140, 70, 40)
    # central axle
    d.rectangle([cx-10, 40, cx+10, 620], fill=(30,30,35,255))
    d.rectangle([cx-6, 44, cx+6, 616], fill=iron+(255,))
    rng = random.Random(99)
    def gear(cy, r, teeth, col):
        # hub
        d.ellipse([cx-r, cy-r, cx+r, cy+r], fill=(20,20,24,255))
        d.ellipse([cx-r+4, cy-r+4, cx+r-4, cy+r-4], fill=col+(255,))
        for i in range(teeth):
            ang = i * (2*math.pi/teeth)
            x0 = cx + int(math.cos(ang)*(r-2))
            y0 = cy + int(math.sin(ang)*(r-2))
            x1 = cx + int(math.cos(ang)*(r+14))
            y1 = cy + int(math.sin(ang)*(r+14))
            # tooth block
            ox = int(math.cos(ang+0.15)*10)
            oy = int(math.sin(ang+0.15)*10)
            d.polygon([(x0-oy//2,y0+ox//2),(x0+oy//2,y0-ox//2),(x1+oy//2,y1-ox//2),(x1-oy//2,y1+ox//2)], fill=col+(255,))
        d.ellipse([cx-r//3, cy-r//3, cx+r//3, cy+r//3], fill=iron_lt+(255,))
        d.ellipse([cx-r//6, cy-r//6, cx+r//6, cy+r//6], fill=(40,40,45,255))
    sizes = [(90, 70, 10), (170, 85, 12), (270, 95, 14), (380, 80, 11), (480, 70, 10), (560, 55, 9)]
    for cy, r, teeth in sizes:
        gear(cy, r, teeth, iron if cy % 200 < 100 else mix(iron, rust, 0.35))
    d.rectangle([cx-14, 620, cx+14, 740], fill=(45,40,38,255))
    d.ellipse([cx-16, 730, cx+16, 760], fill=rust+(255,))
    save(outline_composite(img), "unstoppable_gears_of_ruin")


def paint_rune_stage(name, stage):
    """Runeblades 29/30/31-ish: split crystal blades + bronze machinery."""
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    cyan = (80, 220, 230); cyan_dk = (30, 120, 140); bronze = (180, 120, 55); bronze_dk = (120, 75, 30)
    # twin crystal blades
    gap = 18 + stage * 4
    for side in (-1, 1):
        bx = cx + side * gap
        half = 22 + stage * 3
        tip = 30
        bot = 520 - stage * 10
        pts = [(bx, tip), (bx+side*half, tip+40), (bx+side*(half-4), bot), (bx-side*6, bot), (bx-side*8, tip+50)]
        d.polygon(pts, fill=(12,30,40,255))
        d.polygon([(bx, tip+10),(bx+side*(half-8), tip+45),(bx+side*(half-10), bot-8),(bx-side*2, bot-8),(bx-side*4, tip+55)], fill=cyan+(255,))
        d.line([(bx+side*4, tip+50),(bx+side*4, bot-20)], fill=cyan_dk+(200,), width=3)
    # bronze core / machinery
    d.rectangle([cx-20, 200, cx+20, 560], fill=(40,25,10,255))
    d.rectangle([cx-16, 205, cx+16, 555], fill=bronze+(255,))
    for y in range(220, 540, 36):
        d.rectangle([cx-28, y, cx+28, y+14], fill=bronze_dk+(255,))
        d.rectangle([cx-24, y+3, cx+24, y+10], fill=bronze+(255,))
        d.ellipse([cx-6, y+2, cx+6, y+12], fill=cyan+(255,))
    # more bronze complexity for higher stages
    if stage >= 1:
        for y in (260, 360, 460):
            d.rectangle([cx-50, y, cx-20, y+20], fill=bronze_dk+(255,))
            d.rectangle([cx+20, y, cx+50, y+20], fill=bronze_dk+(255,))
            d.ellipse([cx-48, y+2, cx-28, y+18], fill=(200,150,70,255))
            d.ellipse([cx+28, y+2, cx+48, y+18], fill=(200,150,70,255))
    if stage >= 2:
        # floating shards
        for i in range(5):
            sx = cx + (-70 + i * 35)
            sy = 80 + (i % 3) * 40
            d.polygon([(sx,sy),(sx+10,sy+25),(sx-8,sy+22)], fill=cyan+(220,))
    d.rectangle([cx-14, 560, cx+14, 730], fill=(50,35,20,255))
    d.ellipse([cx-16, 720, cx+16, 755], fill=bronze+(255,))
    save(outline_composite(img), name)


def paint_tree(name, stage):
    """World-tree forms — trunk + clustered leaf blobs (not fern fronds)."""
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    rng = random.Random(hash(name) & 0xFFFF)
    bark = (90, 60, 35); bark_lt = (130, 95, 55); leaf = (40, 140, 70); leaf_lt = (80, 190, 90); leaf_dk = (20, 90, 45)
    glow = (60, 200, 180)
    # trunk widening with stage
    tw = 18 + stage * 10
    d.rectangle([cx-tw, 280 - stage*20, cx+tw, 640], fill=(30,20,12,255))
    d.rectangle([cx-tw+3, 284 - stage*20, cx+tw-3, 636], fill=bark+(255,))
    for y in range(300, 620, 28):
        d.line([(cx-tw+6, y), (cx+tw-6, y+10)], fill=bark_lt+(160,), width=2)
    # cyan veins
    d.line([(cx-4, 300),(cx-4, 620)], fill=glow+(180,), width=3)
    # canopy: clustered round leaf blobs
    canopy_y = 200 - stage * 25
    canopy_r = 70 + stage * 28
    for i in range(18 + stage * 8):
        ang = rng.random() * 2 * math.pi
        rad = rng.random() * canopy_r
        x = cx + int(math.cos(ang) * rad * 0.85)
        y = canopy_y + int(math.sin(ang) * rad * 0.55)
        r = 14 + rng.randint(0, 16) + stage * 2
        col = leaf if i % 3 else (leaf_lt if i % 2 else leaf_dk)
        d.ellipse([x-r, y-r, x+r, y+r], fill=col+(255,))
    # bright buds
    for i in range(4 + stage):
        x = cx + rng.randint(-canopy_r+10, canopy_r-10)
        y = canopy_y + rng.randint(-30, 40)
        d.ellipse([x-8, y-8, x+8, y+8], fill=glow+(255,))
    # roots / grip
    d.rectangle([cx-16, 640, cx+16, 740], fill=bark+(255,))
    bark_dk = (55, 35, 18)
    for side in (-1, 1):
        d.polygon([(cx, 640),(cx+side*40, 720),(cx+side*10, 700)], fill=bark_dk+(255,))
    save(outline_composite(img), name)


def paint_scythe():
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    # long curved blade
    pts = []
    for i in range(20):
        t = i / 19
        y = 40 + int(t * 420)
        x = cx + 20 + int(math.sin(t * 1.8) * 90)
        pts.append((x, y))
    pts += [(cx+30, 470), (cx+10, 480), (cx-5, 200), (cx+5, 80)]
    d.polygon(pts, fill=(20,20,28,255))
    d.polygon([(p[0]-4 if p[0]>cx else p[0]+2, p[1]) for p in pts], fill=(180,190,205,255))
    # redraw
    blade = [(cx+25, 50)]
    for i in range(16):
        t = i/15
        blade.append((cx + 30 + int(math.sin(t*1.6)*100), 60+int(t*400)))
    blade += [(cx+40, 480), (cx+18, 470)]
    for i in range(15, -1, -1):
        t = i/15
        blade.append((cx + 10 + int(math.sin(t*1.6)*70), 70+int(t*390)))
    d.polygon(blade, fill=(200, 205, 215, 255))
    d.line([(cx+40, 100),(cx+90, 300)], fill=(240,240,245,180), width=3)
    # haft
    d.rectangle([cx-8, 450, cx+8, 740], fill=(60,40,30,255))
    d.rectangle([cx-6, 455, cx+6, 735], fill=(110,80,50,255))
    # skull ornament
    d.ellipse([cx-22, 430, cx+22, 470], fill=(230,220,200,255))
    d.ellipse([cx-12, 442, cx-2, 454], fill=(20,20,20,255))
    d.ellipse([cx+2, 442, cx+12, 454], fill=(20,20,20,255))
    save(outline_composite(img), "gravekeepers_scythe")


def paint_uprooted():
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    stone = (120, 115, 105); moss = (50, 100, 55)
    # tilted gravestone slab
    slab = [(cx-70, 80),(cx+75, 100),(cx+85, 480),(cx-60, 500)]
    d.polygon(slab, fill=(25,22,20,255))
    d.polygon([(cx-60, 95),(cx+65, 112),(cx+72, 465),(cx-50, 482)], fill=stone+(255,))
    d.rectangle([cx-25, 180, cx+35, 200], fill=(40,40,40,255))  # epitaph bar
    # roots dangling
    for ox, oy in [(-40, 490), (-10, 500), (30, 495), (60, 485)]:
        d.polygon([(cx+ox, oy),(cx+ox-8, oy+80),(cx+ox+6, oy+90),(cx+ox+10, oy+20)], fill=(70,50,30,255))
    d.ellipse([cx-30, 140, cx+40, 170], fill=moss+(200,))
    d.rectangle([cx-14, 510, cx+14, 740], fill=(55,40,28,255))
    save(outline_composite(img), "uprooted_grave")


def paint_graveyard():
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    stone = (130, 125, 115)
    # cluster of 3 tombstones as "blade"
    for i, (ox, top, w) in enumerate([(-55, 70, 40), (0, 40, 48), (55, 90, 36)]):
        d.rectangle([cx+ox-w//2, top+20, cx+ox+w//2, 480], fill=(30,28,26,255))
        d.rectangle([cx+ox-w//2+3, top+24, cx+ox+w//2-3, 474], fill=stone+(255,))
        d.ellipse([cx+ox-w//2, top, cx+ox+w//2, top+40], fill=stone+(255,))
        d.rectangle([cx+ox-6, top+50, cx+ox+6, top+70], fill=(50,50,50,255))
    # ground mound
    d.ellipse([cx-90, 460, cx+90, 530], fill=(60,50,35,255))
    d.rectangle([cx-14, 520, cx+14, 740], fill=(45,35,28,255))
    save(outline_composite(img), "graveyard_of_the_dead")


def paint_key():
    img = new(); d = ImageDraw.Draw(img); cx = W // 2
    bone = (210, 200, 175); metal = (160, 150, 90)
    # ornate key: ring + shaft + bits
    d.ellipse([cx-55, 40, cx+55, 150], fill=(20,18,14,255))
    d.ellipse([cx-48, 48, cx+48, 142], fill=bone+(255,))
    d.ellipse([cx-28, 68, cx+28, 122], fill=(15,12,10,255))
    d.rectangle([cx-12, 140, cx+12, 560], fill=(20,18,14,255))
    d.rectangle([cx-8, 145, cx+8, 555], fill=metal+(255,))
    # wards / bits
    for y, w in [(400, 50), (450, 70), (500, 40), (535, 60)]:
        d.rectangle([cx, y, cx+w, y+22], fill=metal+(255,))
        d.rectangle([cx+w-12, y+4, cx+w, y+18], fill=(40,35,20,255))
    d.rectangle([cx-14, 560, cx+14, 740], fill=(50,40,30,255))
    d.ellipse([cx-18, 720, cx+18, 755], fill=(100,80,40,255))
    save(outline_composite(img), "key_to_the_underworld")


def main():
    paint_coffin()
    paint_coral()
    paint_decent()
    paint_gram()
    paint_young_jaw()
    paint_gears()
    paint_rune_stage("overcharged_blade", 0)
    paint_rune_stage("archmages_arcane_engine", 1)
    paint_rune_stage("reality_cracking_blade", 2)
    paint_tree("thousand_year_old_tree", 1)
    paint_tree("tree_of_the_wellspring", 2)
    paint_tree("tree_that_holds_the_world", 3)
    paint_tree("yggdrasil", 4)
    paint_scythe()
    paint_uprooted()
    paint_graveyard()
    paint_key()
    # report bboxes
    import numpy as np
    for name in ["coffin_lid_greatsword","coral_altar_blade","decent_iron_sword",
                 "gram_fafnir","young_dragons_jaw","unstoppable_gears_of_ruin"]:
        im = Image.open(f"{OUTS[-1]}/{name}.png")
        a = np.array(im); m = a[:,:,3] > 8
        ys, xs = np.where(m)
        print(f"bbox {name}: w={xs.max()-xs.min()+1} h={ys.max()-ys.min()+1} ratio={((xs.max()-xs.min()+1)/(ys.max()-ys.min()+1)):.3f}")

if __name__ == "__main__":
    main()
