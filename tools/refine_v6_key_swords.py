#!/usr/bin/env python3
"""v6 key swords — hand-painted look (soft shading, grain, metal highlights).
Own procedural art; refs only for silhouette / palette. Tip-up RGBA 384x768.
Also softens bilinear-friendly edges (no hard 1px pixel outline).
"""
from __future__ import annotations
import math, os, random
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance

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
    # slight blur then unsharp for painted softness (not nearest-pixel)
    soft = img.filter(ImageFilter.GaussianBlur(radius=0.6))
    # restore crispness a bit on opaque pixels
    soft = ImageEnhance.Sharpness(soft).enhance(1.35)
    # keep original alpha mostly
    r, g, b, a = soft.split()
    a0 = img.split()[-1]
    soft = Image.merge("RGBA", (r, g, b, a0))
    for d in OUTS:
        path = os.path.join(d, name + ".png")
        soft.save(path, "PNG")
        print("wrote", path)

def new():
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))

def clamp(v, a=0, b=255):
    return max(a, min(b, int(v)))

def mix(a, b, t):
    return tuple(clamp(a[i] * (1 - t) + b[i] * t) for i in range(len(a)))

def soft_outline(img, color=(28, 22, 16, 200), rad=3):
    """Soft dark rim instead of hard pixel outline."""
    alpha = img.split()[-1]
    dil = alpha.filter(ImageFilter.MaxFilter(rad * 2 + 1)).filter(ImageFilter.GaussianBlur(rad * 0.6))
    rim = Image.new("RGBA", img.size, (0, 0, 0, 0))
    rp, dp, ap = rim.load(), dil.load(), alpha.load()
    cr, cg, cb, ca = color
    for y in range(H):
        for x in range(W):
            if dp[x, y] > 30 and ap[x, y] < 20:
                t = dp[x, y] / 255.0
                rp[x, y] = (cr, cg, cb, clamp(ca * t * 0.9))
    return Image.alpha_composite(rim, img)

def noise_grain(img, mask_alpha_min=40, amount=18, seed=1, warm=True):
    rng = random.Random(seed)
    px = img.load()
    for y in range(H):
        for x in range(W):
            r, g, b, a = px[x, y]
            if a < mask_alpha_min:
                continue
            n = rng.randint(-amount, amount)
            if warm:
                px[x, y] = (clamp(r + n), clamp(g + int(n * 0.7)), clamp(b + int(n * 0.4)), a)
            else:
                px[x, y] = (clamp(r + n), clamp(g + n), clamp(b + n), a)

def vertical_bevel(img, light=(255, 255, 255), dark=(0, 0, 0), strength=0.28):
    """Left highlight / right shadow across opaque pixels."""
    px = img.load()
    # find bbox of opaque
    xs = [x for y in range(H) for x in range(W) if px[x, y][3] > 40]
    if not xs:
        return
    xmin, xmax = min(xs), max(xs)
    span = max(1, xmax - xmin)
    for y in range(H):
        for x in range(W):
            r, g, b, a = px[x, y]
            if a < 40:
                continue
            t = (x - xmin) / span
            if t < 0.35:
                k = strength * (1 - t / 0.35)
                px[x, y] = (
                    clamp(r + (light[0] - r) * k),
                    clamp(g + (light[1] - g) * k),
                    clamp(b + (light[2] - b) * k),
                    a,
                )
            elif t > 0.65:
                k = strength * ((t - 0.65) / 0.35)
                px[x, y] = (
                    clamp(r + (dark[0] - r) * k),
                    clamp(g + (dark[1] - g) * k),
                    clamp(b + (dark[2] - b) * k),
                    a,
                )

def paint_coffin():
    """Solid coffin lid: dimensional planks, riveted straps, clear cross. Tip-up."""
    img = new()
    d = ImageDraw.Draw(img)
    cx = W // 2
    rng = random.Random(3004)

    tip_y = 36
    shoulder_y = 100
    band_y = int(H * 0.60)
    blade_bot = int(H * 0.78)
    grip_bot = int(H * 0.97)

    half_tip = 42
    half_mid = 152
    half_bot = 128

    wood = (162, 118, 72)
    wood_lt = (198, 158, 104)
    wood_dk = (108, 72, 40)
    wood_mid = (145, 102, 60)
    rim = (92, 62, 36)
    gold = (214, 172, 58)
    gold_lt = (238, 208, 110)
    gold_dk = (160, 118, 36)
    strap = (86, 90, 102)
    strap_lt = (148, 154, 168)
    strap_dk = (48, 52, 60)
    grip_c = (48, 34, 24)
    wrap = (120, 42, 36)

    outer = [
        (cx, tip_y),
        (cx + half_tip, tip_y + 26),
        (cx + half_mid, shoulder_y),
        (cx + half_mid + 4, band_y),
        (cx + half_bot, blade_bot),
        (cx - half_bot, blade_bot),
        (cx - half_mid - 4, band_y),
        (cx - half_mid, shoulder_y),
        (cx - half_tip, tip_y + 26),
    ]
    # thickness rim (darker bevel ring)
    d.polygon(outer, fill=rim + (255,))
    inset = [
        (cx, tip_y + 14),
        (cx + half_tip - 10, tip_y + 32),
        (cx + half_mid - 12, shoulder_y + 6),
        (cx + half_mid - 8, band_y),
        (cx + half_bot - 14, blade_bot - 12),
        (cx - half_bot + 14, blade_bot - 12),
        (cx - half_mid + 8, band_y),
        (cx - half_mid + 12, shoulder_y + 6),
        (cx - half_tip + 10, tip_y + 32),
    ]
    d.polygon(inset, fill=wood + (255,))

    # lengthwise planks with soft seams + grain
    plank_xs = [-110, -66, -22, 22, 66, 110]
    for i, ox in enumerate(plank_xs):
        col = wood_lt if i % 2 == 0 else wood_mid
        # fill plank strip approximately
        for y in range(tip_y + 40, blade_bot - 16):
            # width varies with coffin silhouette
            t = (y - tip_y) / max(1, blade_bot - tip_y)
            hw = half_tip + (half_mid - half_tip) * min(1, t * 2.2) if t < 0.35 else (
                half_mid if t < 0.7 else half_mid + (half_bot - half_mid) * ((t - 0.7) / 0.3)
            )
            x0 = cx + ox - 18
            x1 = cx + ox + 18
            if x0 > cx + hw - 8 or x1 < cx - hw + 8:
                continue
            d.line([(max(cx - hw + 10, x0), y), (min(cx + hw - 10, x1), y)], fill=col + (255,), width=1)
        # seam
        d.line([(cx + ox + 18, tip_y + 50), (cx + ox + 18, blade_bot - 22)], fill=wood_dk + (160,), width=2)

    # tip panel + pale cross (clear, large)
    tip_panel = [
        (cx, tip_y + 22),
        (cx + 34, tip_y + 55),
        (cx + 28, tip_y + 118),
        (cx - 28, tip_y + 118),
        (cx - 34, tip_y + 55),
    ]
    d.polygon(tip_panel, fill=wood_dk + (255,))
    # soft lighter inset
    tip_in = [
        (cx, tip_y + 32),
        (cx + 24, tip_y + 58),
        (cx + 20, tip_y + 108),
        (cx - 20, tip_y + 108),
        (cx - 24, tip_y + 58),
    ]
    d.polygon(tip_in, fill=mix(wood_dk, wood_lt, 0.25) + (255,))
    cy = tip_y + 70
    # cross with soft gold
    d.rectangle([cx - 7, cy - 28, cx + 7, cy + 30], fill=gold_lt + (255,))
    d.rectangle([cx - 22, cy - 7, cx + 22, cy + 7], fill=gold_lt + (255,))
    d.rectangle([cx - 4, cy - 24, cx + 4, cy + 26], fill=gold + (255,))
    d.rectangle([cx - 18, cy - 4, cx + 18, cy + 4], fill=gold + (255,))
    # highlight on cross
    d.rectangle([cx - 2, cy - 22, cx + 1, cy + 10], fill=(250, 230, 160, 200))

    # three riveted straps across
    for sy in (shoulder_y + 78, int((shoulder_y + blade_bot) * 0.52), blade_bot - 78):
        hw = half_mid - 16 if sy < band_y else half_bot - 12
        # shadow under strap
        d.rectangle([cx - hw, sy - 6, cx + hw, sy + 12], fill=(40, 28, 18, 90))
        d.rectangle([cx - hw, sy - 10, cx + hw, sy + 10], fill=strap_dk + (255,))
        d.rectangle([cx - hw + 2, sy - 8, cx + hw - 2, sy + 8], fill=strap + (255,))
        d.rectangle([cx - hw + 4, sy - 4, cx + hw - 4, sy + 2], fill=strap_lt + (200,))
        for rx in (-hw + 20, -hw // 2, 0, hw // 2, hw - 20):
            d.ellipse([cx + rx - 6, sy - 6, cx + rx + 6, sy + 6], fill=gold_dk + (255,))
            d.ellipse([cx + rx - 4, sy - 4, cx + rx + 4, sy + 4], fill=gold + (255,))
            d.ellipse([cx + rx - 2, sy - 3, cx + rx + 1, sy], fill=gold_lt + (220,))

    # dark waist band
    d.rectangle([cx - half_mid + 14, band_y - 8, cx + half_mid - 14, band_y + 18], fill=wood_dk + (255,))
    d.rectangle([cx - half_mid + 22, band_y - 2, cx + half_mid - 22, band_y + 10], fill=(82, 52, 30, 255))

    # guard / collar
    gw = 64
    d.rectangle([cx - gw, blade_bot - 2, cx + gw, blade_bot + 16], fill=strap_dk + (255,))
    d.rectangle([cx - gw + 3, blade_bot + 1, cx + gw - 3, blade_bot + 13], fill=strap + (255,))
    d.rectangle([cx - 18, blade_bot + 3, cx + 18, blade_bot + 11], fill=gold_dk + (255,))
    d.rectangle([cx - gw + 8, blade_bot + 4, cx - gw + 20, blade_bot + 10], fill=wrap + (255,))
    d.rectangle([cx + gw - 20, blade_bot + 4, cx + gw - 8, blade_bot + 10], fill=wrap + (255,))

    # grip with wrap
    d.rectangle([cx - 15, blade_bot + 14, cx + 15, grip_bot - 12], fill=grip_c + (255,))
    for i, gy in enumerate(range(blade_bot + 18, grip_bot - 24, 10)):
        col = wrap if i % 2 == 0 else (36, 24, 16)
        d.rectangle([cx - 13, gy, cx + 13, gy + 5], fill=col + (255,))
    # pommel
    d.ellipse([cx - 17, grip_bot - 24, cx + 17, grip_bot - 2], fill=strap_dk + (255,))
    d.ellipse([cx - 12, grip_bot - 20, cx + 12, grip_bot - 6], fill=gold_dk + (255,))
    d.ellipse([cx - 6, grip_bot - 16, cx + 6, grip_bot - 9], fill=gold_lt + (255,))

    noise_grain(img, amount=14, seed=3004, warm=True)
    vertical_bevel(img, strength=0.22)
    img = soft_outline(img, (22, 16, 10, 180), 3)
    save(img, "coffin_lid_greatsword")
    return img


def paint_coral():
    """Ivory blade with branching coral mass + teal/gold guard. Tip-up."""
    img = new()
    d = ImageDraw.Draw(img)
    cx = W // 2
    rng = random.Random(207)

    cream = (236, 226, 208)
    cream_dk = (196, 184, 162)
    cream_lt = (250, 244, 230)
    coral = (196, 54, 50)
    coral_dk = (132, 28, 34)
    coral_lt = (232, 112, 78)
    coral_or = (220, 92, 48)
    teal = (36, 124, 130)
    teal_dk = (18, 80, 88)
    teal_lt = (64, 172, 168)
    gold = (224, 182, 60)
    grip_c = (38, 28, 24)

    tip_y = 26
    blade_bot = int(H * 0.74)
    half = 44  # wider ivory core so rainbow reads on a sword body, not feathers

    def blob(x, y, r, fill, a=255):
        d.ellipse([x - r, y - r, x + r, y + r], fill=fill[:3] + (a,))

    def branch(side, y0, length, thick):
        base_x = cx + side * (half + 2)
        tip_x = base_x + side * length
        tip_yy = y0 - int(length * 0.38) + rng.randint(-6, 6)
        mid_x = (base_x + tip_x) // 2 + rng.randint(-4, 4)
        mid_y = (y0 + tip_yy) // 2
        t = max(6, thick)
        stem = [
            (base_x, y0 - t // 2),
            (base_x, y0 + t // 2),
            (mid_x + side * 4, mid_y + t // 3),
            (tip_x, tip_yy + 4),
            (tip_x - side * 5, tip_yy - 4),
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
        r = 8 + thick // 2
        blob(tip_x, tip_yy, r, coral_lt)
        blob(tip_x - side * 2, tip_yy + 2, max(4, r - 3), coral_or)
        # highlight speck
        blob(tip_x - side, tip_yy - 2, max(2, r // 3), (255, 180, 140))
        if length > 36:
            nx = mid_x + side * (12 + rng.randint(0, 8))
            ny = mid_y - 12 + rng.randint(-4, 4)
            nr = 7 + rng.randint(0, 4)
            blob(nx, ny, nr, coral)
            blob(nx + side * 2, ny - 2, max(3, nr - 2), coral_lt)
            if rng.random() > 0.3:
                blob(nx + side * (nr + 5), ny + rng.randint(-6, 6), 5 + rng.randint(0, 3), coral_or)

    # Fewer, thicker coral clusters (ft-5: branches readable, not feather stripes)
    ys = list(range(tip_y + 55, blade_bot - 28, 28))
    for i, y in enumerate(ys):
        midness = 1.0 - abs((y - (tip_y + blade_bot) / 2) / ((blade_bot - tip_y) / 2 + 1))
        length = int(42 + midness * 58 + rng.randint(-4, 8))
        thick = int(11 + midness * 12)
        if y < tip_y + 95:
            length = int(length * 0.5)
        if y > blade_bot - 90:
            length = int(length * 0.55)
        branch(-1, y, length, thick)
        branch(+1, y + rng.randint(-3, 3), length + rng.randint(-6, 6), thick)
        if i % 2 == 0:
            blob(cx + rng.randint(-10, 10), y + 4, 7 + rng.randint(0, 3), coral_or)

    # ivory core on top
    blade = [
        (cx, tip_y),
        (cx + half - 2, tip_y + 30),
        (cx + half + 2, tip_y + 72),
        (cx + half + 2, blade_bot - 6),
        (cx - half - 2, blade_bot - 6),
        (cx - half - 2, tip_y + 72),
        (cx - half + 2, tip_y + 30),
    ]
    d.polygon(blade, fill=cream_dk + (255,))
    inner = [
        (cx, tip_y + 10),
        (cx + half - 10, tip_y + 34),
        (cx + half - 4, tip_y + 76),
        (cx + half - 4, blade_bot - 14),
        (cx - half + 4, blade_bot - 14),
        (cx - half + 4, tip_y + 76),
        (cx - half + 10, tip_y + 34),
    ]
    d.polygon(inner, fill=cream + (255,))
    # soft fuller highlight
    d.line([(cx - 3, tip_y + 48), (cx - 3, blade_bot - 24)], fill=cream_lt + (180,), width=3)
    d.line([(cx + 4, tip_y + 55), (cx + 4, blade_bot - 28)], fill=cream_dk + (120,), width=2)
    for y in range(tip_y + 70, blade_bot - 40, 30):
        blob(cx + rng.randint(-10, 10), y, 3 + rng.randint(0, 2), coral_lt, 200)

    gy = blade_bot
    teal_base = [
        (cx - half - 6, gy - 40),
        (cx - half + 4, gy - 78),
        (cx + half - 4, gy - 78),
        (cx + half + 6, gy - 40),
        (cx + 82, gy + 8),
        (cx + 72, gy + 24),
        (cx - 72, gy + 24),
        (cx - 82, gy + 8),
    ]
    d.polygon(teal_base, fill=teal_dk + (255,))
    d.polygon([
        (cx - half, gy - 32),
        (cx - half + 8, gy - 68),
        (cx + half - 8, gy - 68),
        (cx + half, gy - 32),
        (cx + 72, gy + 4),
        (cx + 64, gy + 16),
        (cx - 64, gy + 16),
        (cx - 72, gy + 4),
    ], fill=teal + (255,))
    d.polygon([
        (cx - 42, gy - 52), (cx - 18, gy - 62), (cx - 6, gy - 42),
        (cx - 26, gy - 30), (cx - 50, gy - 34),
    ], fill=teal_lt + (200,))
    for sx in (-60, -28, 28, 60):
        blob(cx + sx, gy + 6, 6, gold)
        blob(cx + sx - 1, gy + 4, 3, (248, 220, 120))

    d.rectangle([cx - 14, gy + 18, cx + 14, int(H * 0.95)], fill=grip_c + (255,))
    for yy in range(gy + 24, int(H * 0.93), 9):
        d.rectangle([cx - 12, yy, cx + 12, yy + 3], fill=(24, 18, 14, 255))
    blob(cx, int(H * 0.955), 13, teal_dk)
    blob(cx, int(H * 0.955), 8, teal_lt)

    noise_grain(img, amount=12, seed=207, warm=True)
    vertical_bevel(img, strength=0.18)
    img = soft_outline(img, (18, 12, 16, 170), 3)
    save(img, "coral_altar_blade")
    return img


def paint_decent():
    """Classic iron arming-sword: broad blade, gradual tip, fuller, guard — not needle/rapier."""
    img = new()
    d = ImageDraw.Draw(img)
    cx = W // 2

    tip_y = 32
    guard_y = 548
    # Proper iron-sword half-widths (canvas 384): ~mid 86 -> content width ~172 / height ~520 ≈ 0.33
    half_mid = 86
    half_tip = 10
    half_shoulder = 70

    steel = (162, 170, 184)
    steel_lt = (222, 230, 242)
    steel_dk = (88, 96, 110)
    steel_mid = (132, 140, 154)
    outline = (32, 36, 46)
    brass = (196, 150, 58)
    brass_lt = (230, 190, 90)
    grip = (52, 38, 28)
    wrap_r, wrap_y, wrap_c = (160, 48, 40), (200, 160, 48), (48, 140, 160)

    # Broad blade with gradual spear point (not a thin rapier tip)
    blade = [
        (cx, tip_y),
        (cx + half_tip, tip_y + 22),
        (cx + half_shoulder, tip_y + 110),
        (cx + half_mid, tip_y + 175),
        (cx + half_mid + 1, guard_y - 6),
        (cx - half_mid - 1, guard_y - 6),
        (cx - half_mid, tip_y + 175),
        (cx - half_shoulder, tip_y + 110),
        (cx - half_tip, tip_y + 22),
    ]
    d.polygon(blade, fill=steel_dk + (255,))
    inner = [
        (cx, tip_y + 12),
        (cx + half_tip - 2, tip_y + 28),
        (cx + half_shoulder - 8, tip_y + 118),
        (cx + half_mid - 8, tip_y + 180),
        (cx + half_mid - 6, guard_y - 14),
        (cx - half_mid + 6, guard_y - 14),
        (cx - half_mid + 8, tip_y + 180),
        (cx - half_shoulder + 8, tip_y + 118),
        (cx - half_tip + 2, tip_y + 28),
    ]
    d.polygon(inner, fill=steel + (255,))
    # left face highlight facet
    facet = [
        (cx - 4, tip_y + 40),
        (cx - half_shoulder + 18, tip_y + 120),
        (cx - half_mid + 16, tip_y + 190),
        (cx - half_mid + 14, guard_y - 20),
        (cx - 10, guard_y - 20),
        (cx - 8, tip_y + 190),
        (cx - 6, tip_y + 120),
    ]
    d.polygon(facet, fill=steel_lt + (70,))
    # fuller groove
    d.line([(cx, tip_y + 55), (cx, guard_y - 28)], fill=steel_dk + (210,), width=7)
    d.line([(cx - 3, tip_y + 60), (cx - 3, guard_y - 32)], fill=steel_lt + (150,), width=2)
    d.line([(cx + 4, tip_y + 65), (cx + 4, guard_y - 36)], fill=steel_mid + (130,), width=2)

    # crossguard slightly wider than blade
    gw = 98
    d.rectangle([cx - gw, guard_y - 6, cx + gw, guard_y + 16], fill=outline + (255,))
    d.rectangle([cx - gw + 2, guard_y - 3, cx + gw - 2, guard_y + 13], fill=steel_mid + (255,))
    d.rectangle([cx - gw + 4, guard_y, cx + gw - 4, guard_y + 6], fill=steel_lt + (150,))
    d.rectangle([cx - gw + 8, guard_y - 1, cx - gw + 24, guard_y + 11], fill=wrap_r + (255,))
    d.rectangle([cx - gw + 26, guard_y - 1, cx - gw + 42, guard_y + 11], fill=wrap_y + (255,))
    d.rectangle([cx - gw + 44, guard_y - 1, cx - gw + 60, guard_y + 11], fill=wrap_c + (255,))
    d.rectangle([cx - 18, guard_y - 2, cx + 18, guard_y + 12], fill=brass + (255,))
    d.rectangle([cx - 11, guard_y + 1, cx + 11, guard_y + 7], fill=brass_lt + (200,))

    # grip + pommel
    d.rectangle([cx - 16, guard_y + 14, cx + 16, int(H * 0.925)], fill=grip + (255,))
    for i, yy in enumerate(range(guard_y + 20, int(H * 0.905), 12)):
        col = (28, 20, 14) if i % 2 == 0 else (64, 46, 32)
        d.rectangle([cx - 14, yy, cx + 14, yy + 6], fill=col + (255,))
    d.ellipse([cx - 18, int(H * 0.915), cx + 18, int(H * 0.975)], fill=outline + (255,))
    d.ellipse([cx - 12, int(H * 0.922), cx + 12, int(H * 0.965)], fill=brass + (255,))
    d.ellipse([cx - 5, int(H * 0.932), cx + 5, int(H * 0.952)], fill=brass_lt + (255,))

    noise_grain(img, amount=10, seed=39, warm=False)
    vertical_bevel(img, strength=0.34)
    px = img.load()
    for y in range(tip_y + 70, guard_y - 36):
        for dx in range(-3, 4):
            x = cx - 16 + dx
            r, g, b, a = px[x, y]
            if a > 40:
                k = 0.32 * (1 - abs(dx) / 4)
                px[x, y] = (clamp(r + (255 - r) * k), clamp(g + (255 - g) * k), clamp(b + (255 - b) * k), a)
    img = soft_outline(img, (24, 26, 34, 170), 2)
    save(img, "decent_iron_sword")
    return img


if __name__ == "__main__":
    paint_coffin()
    paint_coral()
    paint_decent()
    print("v6 key swords done")
