#!/usr/bin/env python3
"""Paint original ForgeTax-style sword sprites (our own art; refs only for silhouette/palette).

Outputs vertical tip-up PNGs with alpha into:
  unity-project/Assets/_Project/Textures/Swords/<id>.png
  tools/unity-preview-render/Textures/Swords/<id>.png
"""
from __future__ import annotations
import math, os, random
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance

ROOT = "/workspace/tiejiang-zaojianpu"
OUTS = [
    f"{ROOT}/unity-project/Assets/_Project/Textures/Swords",
    f"{ROOT}/tools/unity-preview-render/Textures/Swords",
    f"{ROOT}/unity-project/Assets/_Project/Resources/Swords",
]
for d in OUTS:
    os.makedirs(d, exist_ok=True)

W, H = 384, 768  # high-res vertical sprites

def new_canvas():
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))

def clamp(v, a=0, b=255):
    return max(a, min(b, int(v)))

def mix(c1, c2, t):
    return tuple(clamp(c1[i] * (1 - t) + c2[i] * t) for i in range(3))

def darken(c, a=0.25):
    m = mix(c, (0, 0, 0), a)
    return m[:3]

def lighten(c, a=0.25):
    m = mix(c, (255, 255, 255), a)
    return m[:3]

def outline_poly(draw, pts, fill, outline=(20, 16, 14, 255), width=3):
    draw.polygon(pts, fill=fill)
    if outline and width:
        draw.line(pts + [pts[0]], fill=outline, width=width)

def ellipse(draw, box, fill, outline=None, width=2):
    draw.ellipse(box, fill=fill, outline=outline, width=width if outline else 0)

def rect(draw, box, fill, outline=None, width=2):
    draw.rectangle(box, fill=fill, outline=outline, width=width if outline else 0)

def shade_vertical(img, x0, y0, x1, y1, c_left, c_right):
    """Fill a vertical band with L->R gradient (simple bevel)."""
    px = img.load()
    for y in range(max(0, y0), min(H, y1 + 1)):
        for x in range(max(0, x0), min(W, x1 + 1)):
            if px[x, y][3] < 10:
                continue
            t = (x - x0) / max(1, (x1 - x0))
            # keep alpha, replace rgb with mix of existing and gradient
            base = px[x, y]
            g = mix(c_left[:3], c_right[:3], t)
            # soft blend toward gradient
            out = mix(base[:3], g[:3], 0.55)
            px[x, y] = out[:3] + (base[3],)

def add_edge_highlight(img, color=(255, 255, 255, 90), shift=2):
    """Left-edge highlight for painted look."""
    px = img.load()
    for y in range(H):
        for x in range(W - 1):
            a = px[x, y][3]
            if a > 40 and (x == 0 or px[x - 1, y][3] < 20):
                for k in range(shift):
                    xx = min(W - 1, x + k)
                    if px[xx, y][3] > 40:
                        r, g, b, aa = px[xx, y]
                        t = 0.35 * (1 - k / shift)
                        px[xx, y] = (
                            clamp(r + (color[0] - r) * t),
                            clamp(g + (color[1] - g) * t),
                            clamp(b + (color[2] - b) * t),
                            aa,
                        )

def add_dark_outline(img, color=(18, 14, 12, 255), radius=2):
    """Expand alpha edge into dark outline."""
    alpha = img.split()[-1]
    dilated = alpha.filter(ImageFilter.MaxFilter(radius * 2 + 1))
    outline = Image.new("RGBA", img.size, (0, 0, 0, 0))
    opx = outline.load()
    ap = dilated.load()
    sp = alpha.load()
    for y in range(H):
        for x in range(W):
            if ap[x, y] > 40 and sp[x, y] < 20:
                opx[x, y] = color
    return Image.alpha_composite(outline, img)

def save(img, sid):
    # slight sharpen for painted readability
    out = img.filter(ImageFilter.SMOOTH_MORE)
    out = add_dark_outline(out)
    add_edge_highlight(out)
    for d in OUTS:
        out.save(os.path.join(d, f"{sid}.png"))

# ---------- primitives ----------

def paint_grip(draw, cx, y_top, y_bot, width=28, wood=(90, 58, 36), wrap=(160, 50, 45), bands=2):
    x0, x1 = cx - width // 2, cx + width // 2
    rect(draw, [x0, y_top, x1, y_bot], wood + (255,), (30, 20, 14, 255), 2)
    # wrap bands
    gh = y_bot - y_top
    for i in range(bands):
        by = y_top + int(gh * (0.25 + i * 0.35))
        rect(draw, [x0 - 2, by, x1 + 2, by + 10], wrap + (255,))
    # pommel
    ellipse(draw, [cx - width // 2 - 2, y_bot - 4, cx + width // 2 + 2, y_bot + 16],
            darken(wood, 0.15) + (255,), (30, 20, 14, 255), 2)

def paint_crossguard(draw, cx, y, half_w=48, thick=14, metal=(120, 125, 135)):
    rect(draw, [cx - half_w, y - thick // 2, cx + half_w, y + thick // 2],
         metal + (255,), (25, 25, 28, 255), 2)
    # center boss
    ellipse(draw, [cx - 10, y - 10, cx + 10, y + 10], lighten(metal, 0.2) + (255,))

def sword_blade_poly(cx, tip_y, guard_y, half_w_mid, tip_sharp=True):
    """Symmetric tapered blade polygon tip->guard."""
    pts = []
    # tip
    if tip_sharp:
        pts.append((cx, tip_y))
    else:
        pts.append((cx - 6, tip_y + 8))
        pts.append((cx + 6, tip_y + 8))
    # right edge down
    pts.append((cx + half_w_mid, tip_y + (guard_y - tip_y) * 0.35))
    pts.append((cx + half_w_mid + 2, guard_y))
    # left edge up
    pts.append((cx - half_w_mid - 2, guard_y))
    pts.append((cx - half_w_mid, tip_y + (guard_y - tip_y) * 0.35))
    return pts

# ---------- form painters ----------

def paint_basic_steel(sid, tone=(150, 158, 170), tip_y=40, half=22, title_color=None):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    guard_y = 560
    blade = sword_blade_poly(cx, tip_y, guard_y, half)
    outline_poly(d, blade, tone + (255,), (30, 32, 40, 255), 3)
    # fuller
    d.line([(cx, tip_y + 30), (cx, guard_y - 10)], fill=darken(tone, 0.25) + (200,), width=4)
    d.line([(cx - 1, tip_y + 30), (cx - 1, guard_y - 10)], fill=lighten(tone, 0.35) + (160,), width=2)
    paint_crossguard(d, cx, guard_y + 6, half_w=half + 26, metal=darken(tone, 0.15))
    paint_grip(d, cx, guard_y + 14, 720, width=26)
    shade_vertical(img, cx - half - 4, tip_y, cx + half + 4, guard_y, lighten(tone, 0.2), darken(tone, 0.25))
    save(img, sid)

def paint_worn(sid):
    paint_basic_steel(sid, tone=(95, 90, 85), tip_y=50, half=18)

def paint_refined(sid):
    paint_basic_steel(sid, tone=(165, 172, 185), tip_y=36, half=20)

def paint_decent(sid):
    """还算好用的铁剑 — clean steel silhouette matching ref 39."""
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    tip_y, guard_y = 36, 555
    half = 24
    blade = sword_blade_poly(cx, tip_y, guard_y, half)
    outline_poly(d, blade, (168, 176, 190, 255), (35, 40, 55, 255), 4)
    # center ridge
    d.line([(cx, tip_y + 24), (cx, guard_y - 8)], fill=(110, 120, 140, 220), width=5)
    d.line([(cx - 3, tip_y + 40), (cx - 3, guard_y - 12)], fill=(210, 220, 235, 180), width=2)
    # edge dark
    paint_crossguard(d, cx, guard_y + 4, half_w=52, thick=16, metal=(100, 105, 120))
    # colorful accents on guard like ref (red/yellow/cyan pixels)
    d.rectangle([cx - 52, guard_y - 2, cx - 30, guard_y + 10], fill=(200, 60, 50, 255))
    d.rectangle([cx - 12, guard_y - 2, cx + 12, guard_y + 10], fill=(220, 190, 60, 255))
    d.rectangle([cx + 30, guard_y - 2, cx + 52, guard_y + 10], fill=(60, 180, 200, 255))
    paint_grip(d, cx, guard_y + 14, 722, width=28, wood=(55, 48, 42), wrap=(40, 40, 45), bands=3)
    shade_vertical(img, cx - half - 2, tip_y, cx + half + 2, guard_y,
                   (200, 210, 225), (120, 128, 145))
    save(img, sid)

def paint_thick_iron(sid):
    paint_basic_steel(sid, tone=(130, 135, 145), tip_y=45, half=36)

def paint_angry_hunk(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # irregular chunky block
    pts = [(cx - 50, 80), (cx + 40, 60), (cx + 58, 200), (cx + 45, 520),
           (cx - 40, 530), (cx - 60, 300), (cx - 48, 150)]
    outline_poly(d, pts, (90, 70, 65, 255), (25, 20, 18, 255), 4)
    # angry red cracks
    for y in range(120, 500, 70):
        d.line([(cx - 30, y), (cx + 25, y + 20)], fill=(180, 40, 30, 220), width=3)
    paint_grip(d, cx, 540, 720, width=32, wood=(70, 45, 30), wrap=(160, 40, 30))
    save(img, sid)

def paint_shard_magic(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    pts = [(cx, 40), (cx + 35, 180), (cx + 20, 540), (cx - 20, 540), (cx - 38, 200)]
    outline_poly(d, pts, (140, 190, 230, 255), (40, 60, 100, 255), 3)
    # glow shards
    for i in range(6):
        y = 100 + i * 70
        ellipse(d, [cx - 8, y, cx + 8, y + 18], (180, 240, 255, 200))
    paint_crossguard(d, cx, 548, half_w=40, metal=(80, 120, 180))
    paint_grip(d, cx, 560, 720, wood=(50, 40, 70), wrap=(100, 80, 180))
    save(img, sid)

def paint_portable_door(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # door slab
    rect(d, [cx - 70, 50, cx + 70, 540], (110, 100, 95, 255), (30, 25, 22, 255), 4)
    # panels
    rect(d, [cx - 55, 70, cx - 5, 280], (90, 82, 78, 255))
    rect(d, [cx + 5, 70, cx + 55, 280], (90, 82, 78, 255))
    rect(d, [cx - 55, 300, cx - 5, 500], (90, 82, 78, 255))
    rect(d, [cx + 5, 300, cx + 55, 500], (90, 82, 78, 255))
    # handle knob
    ellipse(d, [cx + 20, 250, cx + 45, 275], (180, 150, 60, 255))
    paint_grip(d, cx, 545, 720, width=30)
    save(img, sid)

def paint_biting(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # saw-toothed right edge
    pts = [(cx - 22, 40)]
    for i in range(14):
        y = 50 + i * 35
        pts.append((cx + 30, y))
        pts.append((cx + 55, y + 12))
        pts.append((cx + 30, y + 24))
    pts += [(cx + 22, 540), (cx - 22, 540)]
    outline_poly(d, pts, (140, 145, 155, 255), (30, 30, 35, 255), 3)
    paint_crossguard(d, cx, 548, half_w=45, metal=(90, 90, 100))
    paint_grip(d, cx, 560, 720)
    save(img, sid)

def paint_awakening(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    blade = sword_blade_poly(cx, 40, 540, 26)
    outline_poly(d, blade, (120, 160, 210, 255), (40, 50, 80, 255), 3)
    # runes
    for i in range(5):
        y = 100 + i * 80
        d.rectangle([cx - 8, y, cx + 8, y + 20], fill=(220, 240, 255, 230))
    paint_crossguard(d, cx, 548, metal=(70, 100, 160))
    paint_grip(d, cx, 560, 720, wood=(40, 50, 80), wrap=(80, 140, 220))
    save(img, sid)

def paint_coffin_lid(sid):
    """棺盖巨剑 — classic coffin lid: arched top, plank lines, 3 straps, cross, wooden grip."""
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # Coffin outline (tip = head of coffin at top)
    # shoulders flare, taper to foot, then grip
    head_y = 48
    shoulder_y = 120
    foot_y = 560
    # polygon: arched top approximated
    pts = [
        (cx, head_y),                    # top center
        (cx + 28, head_y + 18),
        (cx + 62, shoulder_y),           # right shoulder
        (cx + 70, 220),
        (cx + 62, 380),
        (cx + 48, foot_y),               # foot right
        (cx + 18, foot_y + 8),
        (cx - 18, foot_y + 8),
        (cx - 48, foot_y),
        (cx - 62, 380),
        (cx - 70, 220),
        (cx - 62, shoulder_y),
        (cx - 28, head_y + 18),
    ]
    wood = (168, 128, 88)
    outline_poly(d, pts, wood + (255,), (40, 28, 18, 255), 4)
    # horizontal plank lines
    for y in range(130, foot_y - 10, 38):
        # width at this y via linear approx
        t = (y - shoulder_y) / max(1, foot_y - shoulder_y)
        hw = int(62 - t * 14)
        d.line([(cx - hw + 6, y), (cx + hw - 6, y)], fill=(120, 85, 55, 220), width=3)
        # grain nicks
        for k in range(3):
            xx = cx - hw + 20 + k * (hw // 2)
            d.line([(xx, y - 8), (xx + 12, y + 8)], fill=(140, 100, 65, 100), width=1)
    # three dark straps with rivets
    for yi, y in enumerate([180, 320, 460]):
        t = (y - shoulder_y) / max(1, foot_y - shoulder_y)
        hw = int(64 - t * 14)
        rect(d, [cx - hw, y - 10, cx + hw, y + 10], (32, 30, 28, 255), (15, 12, 10, 255), 2)
        for rx in (-hw + 14, 0, hw - 14):
            ellipse(d, [cx + rx - 5, y - 5, cx + rx + 5, y + 5], (200, 170, 70, 255))
    # gold cross near head
    d.rectangle([cx - 4, head_y + 28, cx + 4, head_y + 70], fill=(220, 185, 60, 255))
    d.rectangle([cx - 16, head_y + 42, cx + 16, head_y + 50], fill=(220, 185, 60, 255))
    # wooden grip with red wrap
    paint_grip(d, cx, foot_y + 10, 725, width=30, wood=(110, 75, 45), wrap=(150, 45, 40), bands=2)
    # bevel shading
    shade_vertical(img, cx - 72, head_y, cx + 72, foot_y, lighten(wood, 0.18), darken(wood, 0.28))
    save(img, sid)

def paint_coral_altar(sid):
    """珊瑚祭坛剑 — ivory blade spine with red/pink coral branches both sides."""
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    tip_y, guard_y = 40, 555
    ivory = (245, 240, 220)
    # central ivory blade
    blade = sword_blade_poly(cx, tip_y, guard_y, 18)
    outline_poly(d, blade, ivory + (255,), (90, 70, 60, 255), 3)
    # coral branches along both edges
    rng = random.Random(207)
    coral_colors = [(210, 50, 55), (230, 70, 80), (190, 40, 50), (240, 100, 110), (180, 55, 70)]
    for side in (-1, 1):
        for i in range(18):
            y = 70 + i * 26
            base_x = cx + side * 16
            length = 18 + rng.randint(0, 28)
            # main branch
            color = coral_colors[rng.randint(0, len(coral_colors) - 1)]
            end_x = base_x + side * length
            end_y = y + rng.randint(-8, 12)
            d.line([(base_x, y), (end_x, end_y)], fill=color + (255,), width=6)
            # bulb tip
            r = 5 + rng.randint(0, 6)
            ellipse(d, [end_x - r, end_y - r, end_x + r, end_y + r], color + (255,))
            # sub-branch
            if rng.random() > 0.4:
                sx = base_x + side * (length * 0.5)
                sy = y + 4
                ex = sx + side * (8 + rng.randint(0, 12))
                ey = sy + rng.randint(-10, 10)
                c2 = coral_colors[rng.randint(0, len(coral_colors) - 1)]
                d.line([(sx, sy), (ex, ey)], fill=c2 + (255,), width=4)
                ellipse(d, [ex - 4, ey - 4, ex + 4, ey + 4], c2 + (255,))
            # gold flecks
            if rng.random() > 0.7:
                ellipse(d, [end_x - 2, end_y - 8, end_x + 2, end_y - 4], (230, 200, 80, 255))
    # teal collar / guard
    paint_crossguard(d, cx, guard_y + 4, half_w=36, thick=14, metal=(30, 110, 120))
    d.rectangle([cx - 20, guard_y - 2, cx + 20, guard_y + 10], fill=(40, 160, 150, 255))
    paint_grip(d, cx, guard_y + 14, 722, width=26, wood=(40, 30, 25), wrap=(20, 80, 70), bands=2)
    shade_vertical(img, cx - 20, tip_y, cx + 20, guard_y, (255, 252, 240), (220, 210, 190))
    save(img, sid)

def paint_broken_tombstone(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # arched tombstone
    rect(d, [cx - 55, 100, cx + 55, 540], (100, 100, 105, 255), (40, 40, 45, 255), 3)
    # arch top
    d.pieslice([cx - 55, 50, cx + 55, 150], 180, 0, fill=(100, 100, 105, 255))
    d.arc([cx - 55, 50, cx + 55, 150], 180, 0, fill=(40, 40, 45, 255), width=3)
    # plaque
    rect(d, [cx - 35, 160, cx + 35, 260], (70, 70, 75, 255))
    d.line([(cx - 20, 190), (cx + 20, 190)], fill=(180, 180, 100, 200), width=2)
    # crack
    d.line([(cx + 10, 80), (cx + 40, 300), (cx + 20, 500)], fill=(40, 40, 40, 255), width=3)
    paint_grip(d, cx, 545, 720, wood=(60, 50, 45))
    save(img, sid)

def paint_citadel_gate(sid, towers=1):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    stone = (120, 115, 110)
    rect(d, [cx - 70, 80, cx + 70, 530], stone + (255,), (40, 35, 30, 255), 3)
    # battlements
    for i in range(5):
        x = cx - 60 + i * 30
        rect(d, [x, 50, x + 18, 90], stone + (255,))
    # gate arch
    d.pieslice([cx - 30, 350, cx + 30, 470], 180, 0, fill=(40, 35, 30, 255))
    rect(d, [cx - 30, 410, cx + 30, 520], (40, 35, 30, 255))
    if towers >= 2:
        rect(d, [cx - 90, 120, cx - 70, 400], darken(stone, 0.1) + (255,))
        rect(d, [cx + 70, 120, cx + 90, 400], darken(stone, 0.1) + (255,))
    paint_grip(d, cx, 535, 720)
    save(img, sid)

def paint_holy(sid, glow=False, wings=False):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    tip_y, guard_y = 36, 545
    blade = sword_blade_poly(cx, tip_y, guard_y, 22)
    col = (200, 230, 245) if glow else (190, 210, 230)
    outline_poly(d, blade, col + (255,), (60, 90, 120, 255), 3)
    d.line([(cx, tip_y + 20), (cx, guard_y - 10)], fill=(255, 255, 255, 180), width=4)
    # gold edge
    # wing guard
    hw = 70 if wings else 48
    paint_crossguard(d, cx, guard_y + 4, half_w=hw, thick=14, metal=(210, 180, 70))
    if wings:
        # wing shapes
        d.polygon([(cx - hw, guard_y), (cx - hw - 30, guard_y - 40), (cx - 20, guard_y - 4)],
                  fill=(230, 210, 100, 255))
        d.polygon([(cx + hw, guard_y), (cx + hw + 30, guard_y - 40), (cx + 20, guard_y - 4)],
                  fill=(230, 210, 100, 255))
    paint_grip(d, cx, guard_y + 14, 720, wood=(80, 60, 30), wrap=(180, 150, 50))
    shade_vertical(img, cx - 24, tip_y, cx + 24, guard_y, (240, 250, 255), (150, 180, 210))
    save(img, sid)

def paint_saw(sid, teeth=12, gears=False):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    pts = [(cx - 20, 40)]
    for i in range(teeth):
        y = 50 + i * (480 // teeth)
        pts.append((cx + 28, y))
        pts.append((cx + 55, y + 10))
        pts.append((cx + 28, y + 20))
    pts += [(cx + 20, 540), (cx - 20, 540)]
    outline_poly(d, pts, (100, 105, 115, 255), (25, 25, 30, 255), 3)
    if gears:
        for y in (200, 350):
            ellipse(d, [cx - 35, y - 35, cx + 35, y + 35], (70, 70, 75, 255), (40, 40, 45, 255), 2)
            ellipse(d, [cx - 12, y - 12, cx + 12, y + 12], (140, 60, 50, 255))
    paint_crossguard(d, cx, 548, metal=(80, 80, 90))
    paint_grip(d, cx, 560, 720, wood=(50, 45, 40), wrap=(160, 50, 40))
    save(img, sid)

def paint_dragonfang(sid, stage=0):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # curved fang
    pts = [(cx + 10, 40), (cx + 40, 200), (cx + 20, 520), (cx - 15, 530),
           (cx - 30, 300), (cx - 10, 120)]
    bone = (220, 210, 190) if stage < 2 else (180, 160, 140)
    outline_poly(d, pts, bone + (255,), (80, 60, 50, 255), 3)
    # teeth along left
    for i in range(6 + stage):
        y = 100 + i * 60
        d.polygon([(cx - 25, y), (cx - 55, y + 15), (cx - 20, y + 25)], fill=(240, 230, 210, 255))
    if stage >= 2:
        # blood
        d.line([(cx, 80), (cx - 5, 400)], fill=(160, 30, 30, 180), width=4)
    paint_grip(d, cx, 540, 720, wood=(60, 40, 30), wrap=(140, 40, 30))
    save(img, sid)

def paint_rune(sid, stage=0):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    tip_y, guard_y = 40, 540
    blade = sword_blade_poly(cx, tip_y, guard_y, 24)
    outline_poly(d, blade, (90, 70, 140, 255), (40, 30, 70, 255), 3)
    # glowing runes
    glow = (180, 140, 255) if stage < 2 else (255, 200, 120)
    for i in range(4 + stage):
        y = 90 + i * 90
        d.rectangle([cx - 10, y, cx + 10, y + 28], fill=glow + (230,))
        d.ellipse([cx - 6, y + 6, cx + 6, y + 18], fill=(255, 255, 255, 200))
    if stage >= 2:
        # cracks of light
        for i in range(5):
            d.line([(cx - 20, 80 + i * 80), (cx + 25, 100 + i * 80)], fill=(255, 240, 180, 160), width=2)
    paint_crossguard(d, cx, 548, metal=(120, 90, 180))
    paint_grip(d, cx, 560, 720, wood=(40, 30, 60), wrap=(120, 80, 200))
    save(img, sid)

def paint_split(sid, stage=0):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # two parallel blades or shattered
    for dx, col in [(-18, (160, 165, 175)), (18, (140, 145, 155))]:
        pts = [(cx + dx, 40), (cx + dx + 14, 100), (cx + dx + 12, 520),
               (cx + dx - 12, 520), (cx + dx - 14, 100)]
        outline_poly(d, pts, col + (255,), (30, 30, 35, 255), 2)
    if stage >= 1:
        # floating shards
        for i in range(4 + stage):
            x = cx + (40 if i % 2 == 0 else -45)
            y = 120 + i * 80
            d.polygon([(x, y), (x + 12, y + 8), (x + 4, y + 22)], fill=(200, 205, 215, 220))
    paint_crossguard(d, cx, 535, half_w=55, metal=(100, 100, 110))
    paint_grip(d, cx, 548, 720)
    save(img, sid)

def paint_branch(sid, stage=0):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    wood = (120, 85, 50) if stage < 3 else (90, 60, 35)
    # wavy branch
    pts = [(cx - 8, 40), (cx + 15, 100), (cx - 10, 200), (cx + 18, 320),
           (cx - 5, 450), (cx + 12, 540), (cx - 15, 545), (cx - 20, 400),
           (cx + 5, 280), (cx - 18, 160), (cx + 5, 80)]
    outline_poly(d, pts, wood + (255,), (40, 25, 15, 255), 3)
    if stage >= 2:
        # buds
        for y in (150, 280, 400):
            ellipse(d, [cx + 10, y, cx + 28, y + 20], (80, 140, 60, 255))
    if stage >= 4:
        # leaves / canopy blob near tip
        ellipse(d, [cx - 50, 40, cx + 55, 160], (50, 120, 40, 230))
    if stage >= 6:
        # fruits
        rng = random.Random(110 + stage)
        for i in range(10):
            x = cx + rng.randint(-40, 40)
            y = 60 + rng.randint(0, 80)
            ellipse(d, [x - 6, y - 6, x + 6, y + 6], (220, 140, 40, 255))
    paint_grip(d, cx, 550, 720, wood=(80, 55, 30), wrap=(60, 100, 40), bands=1)
    save(img, sid)

def paint_yggdrasil(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # trunk
    rect(d, [cx - 22, 280, cx + 22, 560], (100, 70, 40, 255), (40, 25, 15, 255), 2)
    # canopy
    for box in [(cx - 90, 40, cx + 90, 220), (cx - 70, 20, cx + 70, 140), (cx - 50, 80, cx + 100, 200)]:
        ellipse(d, list(box), (55, 130, 45, 240))
    # fruits
    rng = random.Random(110)
    for i in range(16):
        x = cx + rng.randint(-70, 70)
        y = 40 + rng.randint(0, 150)
        ellipse(d, [x - 7, y - 7, x + 7, y + 7], (230, 160, 40, 255))
    # roots
    for side in (-1, 1):
        d.line([(cx, 560), (cx + side * 50, 700)], fill=(90, 60, 35, 255), width=8)
    paint_grip(d, cx, 565, 720, wood=(70, 50, 30))
    save(img, sid)

def paint_fish(sid, kind="kelp"):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    rng = random.Random(hash(kind) & 0xFFFF)
    if kind == "kelp":
        blade = sword_blade_poly(cx, 50, 540, 16)
        outline_poly(d, blade, (160, 170, 175, 255), (40, 50, 50, 255), 2)
        for i in range(8):
            y = 80 + i * 55
            d.line([(cx - 10, y), (cx - 35, y + 20)], fill=(40, 120, 50, 255), width=5)
            d.line([(cx + 10, y), (cx + 35, y + 15)], fill=(50, 140, 60, 255), width=4)
    elif kind == "cuttle":
        pts = [(cx, 40), (cx + 40, 200), (cx + 25, 540), (cx - 25, 540), (cx - 35, 220)]
        outline_poly(d, pts, (230, 220, 200, 255), (80, 70, 50, 255), 3)
    elif kind == "crab":
        paint_saw(sid, teeth=10)  # reuse then return early? no - rebuild
        return paint_saw.__wrapped__(sid) if False else None
    elif kind == "tuna":
        # fish body horizontal-ish as vertical sprite
        ellipse(d, [cx - 45, 60, cx + 45, 520], (70, 120, 160, 255), (30, 50, 70, 255), 3)
        ellipse(d, [cx - 15, 80, cx + 5, 110], (240, 240, 240, 255))  # eye
        d.polygon([(cx - 30, 500), (cx, 560), (cx + 30, 500)], fill=(50, 90, 130, 255))
    elif kind == "skewer":
        d.line([(cx, 40), (cx, 560)], fill=(180, 180, 190, 255), width=8)
        for i, col in enumerate([(80, 140, 180), (70, 120, 160), (90, 150, 190)]):
            y = 120 + i * 120
            ellipse(d, [cx - 35, y, cx + 35, y + 70], col + (255,))
            ellipse(d, [cx - 10, y + 20, cx + 5, y + 35], (240, 240, 240, 255))
    elif kind == "grilled":
        d.line([(cx, 40), (cx, 560)], fill=(100, 90, 80, 255), width=8)
        for i in range(3):
            y = 120 + i * 120
            ellipse(d, [cx - 35, y, cx + 35, y + 70], (180, 100, 40, 255))
            d.line([(cx - 30, y + 20), (cx + 30, y + 25)], fill=(60, 30, 15, 200), width=2)
    elif kind == "puffer":
        ellipse(d, [cx - 70, 120, cx + 70, 420], (230, 170, 70, 255), (80, 60, 30, 255), 3)
        # spikes
        for i in range(16):
            ang = i * math.pi / 8
            x0 = cx + int(math.cos(ang) * 60)
            y0 = 270 + int(math.sin(ang) * 130)
            x1 = cx + int(math.cos(ang) * 95)
            y1 = 270 + int(math.sin(ang) * 180)
            d.line([(x0, y0), (x1, y1)], fill=(200, 140, 50, 255), width=4)
        ellipse(d, [cx - 20, 220, cx - 5, 240], (30, 30, 30, 255))
        ellipse(d, [cx + 5, 220, cx + 20, 240], (30, 30, 30, 255))
        # stick
        rect(d, [cx - 8, 420, cx + 8, 700], (90, 60, 40, 255))
        save(img, sid); return
    elif kind == "whale":
        # serrated ivory jaw
        pts = [(cx + 5, 40)]
        for i in range(12):
            y = 60 + i * 38
            pts.append((cx - 40, y))
            pts.append((cx - 15, y + 15))
        pts += [(cx + 20, 540), (cx + 35, 200)]
        outline_poly(d, pts, (235, 225, 205, 255), (80, 70, 55, 255), 3)
    elif kind == "kraken":
        # tentacle curl
        pts = []
        for i in range(20):
            t = i / 19
            y = 40 + t * 520
            x = cx + int(math.sin(t * 4) * 50)
            pts.append((x + 22, y))
        for i in range(19, -1, -1):
            t = i / 19
            y = 40 + t * 520
            x = cx + int(math.sin(t * 4) * 50)
            pts.append((x - 22, y))
        outline_poly(d, pts, (180, 70, 120, 255), (80, 30, 50, 255), 3)
        # suckers
        for i in range(10):
            t = i / 9
            y = 60 + t * 480
            x = cx + int(math.sin(t * 4) * 50) - 10
            ellipse(d, [x - 8, y - 8, x + 8, y + 8], (120, 40, 80, 255))
    elif kind == "leviathan":
        pts = [(cx, 30), (cx + 50, 180), (cx + 30, 540), (cx - 20, 545), (cx - 45, 200)]
        outline_poly(d, pts, (40, 60, 90, 255), (15, 25, 40, 255), 4)
        d.line([(cx - 10, 80), (cx + 20, 500)], fill=(80, 180, 220, 200), width=5)
    else:
        blade = sword_blade_poly(cx, 40, 540, 20)
        outline_poly(d, blade, (180, 200, 210, 255), (40, 50, 60, 255), 3)
    paint_crossguard(d, cx, 548, half_w=36, metal=(30, 100, 110))
    paint_grip(d, cx, 560, 720, wood=(40, 35, 30), wrap=(20, 90, 100))
    save(img, sid)

def paint_crab_shell(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # saw with crab shell colors
    pts = [(cx - 18, 40)]
    for i in range(11):
        y = 55 + i * 42
        pts.append((cx + 30, y))
        pts.append((cx + 58, y + 12))
        pts.append((cx + 30, y + 24))
    pts += [(cx + 18, 540), (cx - 22, 540)]
    outline_poly(d, pts, (180, 90, 70, 255), (80, 40, 30, 255), 3)
    # shell bumps
    for y in (150, 280, 400):
        ellipse(d, [cx - 10, y, cx + 25, y + 40], (200, 110, 80, 255))
    paint_grip(d, cx, 550, 720, wood=(60, 40, 30), wrap=(160, 60, 40))
    save(img, sid)

def paint_funerary_nail(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # long rusty nail
    pts = [(cx, 40), (cx + 12, 80), (cx + 10, 600), (cx - 10, 600), (cx - 12, 80)]
    outline_poly(d, pts, (120, 80, 55, 255), (40, 25, 15, 255), 3)
    # rust spots
    rng = random.Random(3000)
    for i in range(20):
        x = cx + rng.randint(-8, 8)
        y = 100 + rng.randint(0, 480)
        ellipse(d, [x - 4, y - 3, x + 4, y + 3], (140, 60, 30, 200))
    # flat head
    ellipse(d, [cx - 28, 600, cx + 28, 640], (100, 70, 50, 255))
    save(img, sid)

def paint_shroud_knife(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    blade = sword_blade_poly(cx, 50, 500, 16)
    outline_poly(d, blade, (180, 180, 185, 255), (50, 50, 55, 255), 2)
    # shroud wraps
    for y in range(120, 480, 50):
        d.arc([cx - 30, y, cx + 30, y + 40], 200, 340, fill=(220, 215, 200, 255), width=6)
    paint_grip(d, cx, 510, 720, wood=(50, 45, 40), wrap=(200, 195, 180))
    save(img, sid)

def paint_shovel(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # blade scoop
    pts = [(cx - 55, 80), (cx + 55, 80), (cx + 50, 280), (cx, 320), (cx - 50, 280)]
    outline_poly(d, pts, (130, 135, 140, 255), (40, 40, 45, 255), 3)
    rect(d, [cx - 10, 300, cx + 10, 620], (100, 70, 45, 255))
    # D-handle
    d.arc([cx - 30, 620, cx + 30, 700], 0, 180, fill=(90, 60, 40, 255), width=10)
    save(img, sid)

def paint_bell(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # bell body
    pts = [(cx - 20, 80), (cx + 20, 80), (cx + 70, 320), (cx - 70, 320)]
    outline_poly(d, pts, (190, 130, 50, 255), (60, 40, 20, 255), 3)
    ellipse(d, [cx - 75, 300, cx + 75, 360], (150, 100, 40, 255))
    # cyan rim
    d.arc([cx - 75, 300, cx + 75, 360], 0, 180, fill=(60, 200, 210, 255), width=4)
    rect(d, [cx - 8, 360, cx + 8, 700], (30, 30, 30, 255))
    ellipse(d, [cx - 12, 690, cx + 12, 720], (200, 160, 50, 255))
    save(img, sid)

def paint_torch(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # flame
    ellipse(d, [cx - 40, 40, cx + 40, 160], (255, 180, 40, 230))
    ellipse(d, [cx - 25, 50, cx + 25, 130], (255, 240, 120, 230))
    ellipse(d, [cx - 12, 60, cx + 12, 110], (255, 255, 220, 230))
    # cage
    rect(d, [cx - 35, 140, cx + 35, 220], (80, 70, 60, 200), (40, 30, 25, 255), 2)
    rect(d, [cx - 10, 210, cx + 10, 700], (70, 50, 35, 255))
    save(img, sid)

def paint_scythe(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # curved blade
    pts = [(cx + 20, 60), (cx + 90, 200), (cx + 70, 400), (cx + 10, 480),
           (cx - 5, 460), (cx + 50, 380), (cx + 65, 220), (cx + 10, 100)]
    outline_poly(d, pts, (160, 165, 175, 255), (30, 30, 35, 255), 3)
    rect(d, [cx - 10, 470, cx + 10, 720], (60, 45, 30, 255))
    save(img, sid)

def paint_uprooted_grave(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # mound + stone
    ellipse(d, [cx - 80, 400, cx + 80, 560], (90, 70, 45, 255))
    rect(d, [cx - 40, 100, cx + 40, 420], (110, 110, 115, 255), (40, 40, 45, 255), 3)
    d.pieslice([cx - 40, 60, cx + 40, 140], 180, 0, fill=(110, 110, 115, 255))
    # roots dangling
    for side in (-1, 1):
        for i in range(3):
            d.line([(cx + side * 20, 540), (cx + side * (40 + i * 15), 700)],
                   fill=(80, 55, 30, 255), width=5)
    save(img, sid)

def paint_graveyard(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    for i, dx in enumerate([-50, 0, 50]):
        x = cx + dx
        rect(d, [x - 22, 120 + i * 20, x + 22, 400 + i * 15], (100, 100, 105, 255))
        d.pieslice([x - 22, 90 + i * 20, x + 22, 150 + i * 20], 180, 0, fill=(100, 100, 105, 255))
    ellipse(d, [cx - 90, 420, cx + 90, 560], (70, 55, 40, 255))
    paint_grip(d, cx, 550, 720)
    save(img, sid)

def paint_key_underworld(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    # ornate key
    ellipse(d, [cx - 45, 40, cx + 45, 130], (40, 30, 50, 255), (180, 150, 60, 255), 4)
    ellipse(d, [cx - 25, 60, cx + 25, 110], (20, 15, 30, 255))
    rect(d, [cx - 10, 120, cx + 10, 580], (180, 150, 60, 255))
    # bits
    for y in (500, 540, 570):
        rect(d, [cx, y, cx + 40, y + 18], (180, 150, 60, 255))
    # purple glow
    for y in range(150, 450, 40):
        ellipse(d, [cx - 6, y, cx + 6, y + 12], (160, 80, 220, 200))
    save(img, sid)

def paint_excalibur(sid):
    paint_holy(sid, glow=True, wings=True)

def paint_plate_door(sid):
    paint_portable_door(sid)

def paint_somethings_off(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    rect(d, [cx - 55, 50, cx + 55, 540], (140, 140, 145, 255), (40, 40, 45, 255), 3)
    # rivets
    for y in range(80, 520, 45):
        for x in (cx - 40, cx, cx + 40):
            ellipse(d, [x - 5, y - 5, x + 5, y + 5], (80, 80, 85, 255))
    # odd eye
    ellipse(d, [cx - 15, 250, cx + 15, 290], (200, 40, 40, 255))
    ellipse(d, [cx - 6, 260, cx + 6, 280], (20, 20, 20, 255))
    paint_grip(d, cx, 545, 720)
    save(img, sid)

def paint_double_plated(sid):
    img = new_canvas(); d = ImageDraw.Draw(img)
    cx = W // 2
    rect(d, [cx - 60, 50, cx + 60, 540], (130, 130, 135, 255), (35, 35, 40, 255), 3)
    rect(d, [cx - 45, 70, cx + 45, 520], (150, 150, 155, 255), (50, 50, 55, 255), 2)
    for y in range(100, 500, 50):
        d.line([(cx - 45, y), (cx + 45, y)], fill=(90, 90, 95, 200), width=2)
    paint_grip(d, cx, 545, 720)
    save(img, sid)

# ---------- registry ----------

FORMS = {
    "worn_sword": paint_worn,
    "refined_sword": paint_refined,
    "decent_iron_sword": paint_decent,
    "thick_iron_sword": paint_thick_iron,
    "angry_hunk_of_metal": paint_angry_hunk,
    "shard_of_magic": paint_shard_magic,
    "portable_iron_door": paint_portable_door,
    "biting_blade": paint_biting,
    "awakening_blade": paint_awakening,
    "somethings_off_greatsword": paint_somethings_off,
    "double_plated_greatsword": paint_double_plated,
    "gate_torn_from_hinges": lambda s: paint_citadel_gate(s, 1),
    "fortress_with_a_handle": lambda s: paint_citadel_gate(s, 2),
    "mountain_crushing_citadel": lambda s: paint_citadel_gate(s, 2),
    "continent_cleaving_citadel": lambda s: paint_citadel_gate(s, 2),
    "lightbound_silver_sword": lambda s: paint_holy(s, False, False),
    "blessed_blade": lambda s: paint_holy(s, True, False),
    "dawnblade": lambda s: paint_holy(s, True, False),
    "blade_of_the_worthy_king": lambda s: paint_holy(s, True, True),
    "sword_of_the_promised_dawn": lambda s: paint_holy(s, True, True),
    "excalibur": paint_excalibur,
    "is_this_a_saw": lambda s: paint_saw(s, 10, False),
    "plate_chewing_sawblade": lambda s: paint_saw(s, 12, False),
    "interlocking_steel_sawblade": lambda s: paint_saw(s, 12, True),
    "steel_grinding_shredder": lambda s: paint_saw(s, 14, True),
    "mountain_cutting_saw": lambda s: paint_saw(s, 14, True),
    "unstoppable_gears_of_ruin": lambda s: paint_saw(s, 16, True),
    "dragon_kings_fang": lambda s: paint_dragonfang(s, 0),
    "young_dragons_jaw": lambda s: paint_dragonfang(s, 1),
    "young_dragons_maw": lambda s: paint_dragonfang(s, 2),
    "wyvern_catching_hook": lambda s: paint_dragonfang(s, 2),
    "dragon_kings_guillotine": lambda s: paint_dragonfang(s, 3),
    "gram_fafnir": lambda s: paint_dragonfang(s, 3),
    "runescribed_blade": lambda s: paint_rune(s, 0),
    "awakening_runeblade": lambda s: paint_rune(s, 1),
    "overcharged_blade": lambda s: paint_rune(s, 2),
    "archmages_arcane_engine": lambda s: paint_rune(s, 2),
    "reality_cracking_blade": lambda s: paint_rune(s, 3),
    "akasha_blade_of_genesis": lambda s: paint_rune(s, 3),
    "broken_but_still_together": lambda s: paint_split(s, 0),
    "blade_that_hates_alone": lambda s: paint_split(s, 1),
    "blade_that_commands": lambda s: paint_split(s, 2),
    "shameless_blade": lambda s: paint_split(s, 2),
    "lord_of_a_thousand_swords": lambda s: paint_split(s, 3),
    "sovereign_of_blades": lambda s: paint_split(s, 3),
    "fallen_branch": lambda s: paint_branch(s, 0),
    "surprisingly_sturdy_branch": lambda s: paint_branch(s, 1),
    "club_that_refuses_to_break": lambda s: paint_branch(s, 2),
    "late_blooming_club": lambda s: paint_branch(s, 3),
    "seed_begins_to_stir": lambda s: paint_branch(s, 3),
    "this_used_to_be_a_branch": lambda s: paint_branch(s, 4),
    "forest_in_a_bud": lambda s: paint_branch(s, 5),
    "thousand_year_old_tree": lambda s: paint_branch(s, 6),
    "tree_of_the_wellspring": lambda s: paint_branch(s, 6),
    "tree_that_holds_the_world": lambda s: paint_branch(s, 7),
    "yggdrasil": paint_yggdrasil,
    "kelp_wrapped_blade_shard": lambda s: paint_fish(s, "kelp"),
    "cuttlebone_knife": lambda s: paint_fish(s, "cuttle"),
    "crab_shell_sawblade": paint_crab_shell,
    "frozen_tuna": lambda s: paint_fish(s, "tuna"),
    "fish_skewer": lambda s: paint_fish(s, "skewer"),
    "grilled_fish_skewer": lambda s: paint_fish(s, "grilled"),
    "pufferfish_mace": lambda s: paint_fish(s, "puffer"),
    "coral_altar_blade": paint_coral_altar,
    "whale_jawblade": lambda s: paint_fish(s, "whale"),
    "kraken_tentacle": lambda s: paint_fish(s, "kraken"),
    "leviathans_fang": lambda s: paint_fish(s, "leviathan"),
    "rusty_coffin_nail": paint_funerary_nail,
    "shroud_wrapped_grave_knife": paint_shroud_knife,
    "gravediggers_shovel": paint_shovel,
    "broken_tombstone_greatsword": paint_broken_tombstone,
    "coffin_lid_greatsword": paint_coffin_lid,
    "bell_that_wakes_the_dead": paint_bell,
    "torch_of_wandering_souls": paint_torch,
    "gravekeepers_scythe": paint_scythe,
    "uprooted_grave": paint_uprooted_grave,
    "graveyard_of_the_dead": paint_graveyard,
    "key_to_the_underworld": paint_key_underworld,
}

def main():
    # fix crab early-return bug path — paint_fish crab returns None; handled by paint_crab_shell
    missing = []
    for sid, fn in FORMS.items():
        try:
            fn(sid)
            print("OK", sid)
        except Exception as e:
            missing.append((sid, str(e)))
            print("FAIL", sid, e)
    print("done", len(FORMS), "fail", len(missing))
    for m in missing:
        print(" ", m)

if __name__ == "__main__":
    main()
