#!/usr/bin/env python3
"""Refine integrator-owned sword sprites to better match forgetax_ref silhouettes/palettes.
Own art only; refs used for silhouette + color guidance.
Forms: basic 3, lane 6, coffin_lid, coral_altar.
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

def new():
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))

def clamp(v, a=0, b=255):
    return max(a, min(b, int(v)))

def rgb(c):
    return tuple(c[:3])

def rgba(c, a=255):
    return (*rgb(c), a)

def mix(a, b, t):
    return tuple(clamp(a[i]*(1-t)+b[i]*t) for i in range(3))

def dark(c, t=0.25):
    return mix(rgb(c), (0,0,0), t)

def light(c, t=0.25):
    return mix(rgb(c), (255,255,255), t)

def outline_img(img, color=(16,12,10,255), rad=2):
    alpha = img.split()[-1]
    dil = alpha.filter(ImageFilter.MaxFilter(rad*2+1))
    base = Image.new("RGBA", img.size, (0,0,0,0))
    bp, ap, sp = base.load(), dil.load(), alpha.load()
    for y in range(H):
        for x in range(W):
            if ap[x,y] > 40 and sp[x,y] < 20:
                bp[x,y] = color
    return Image.alpha_composite(base, img)

def edge_hi(img, amount=40):
    px = img.load()
    for y in range(H):
        for x in range(1, W):
            if px[x,y][3] > 40 and px[x-1,y][3] < 20:
                r,g,b,a = px[x,y]
                px[x,y] = (clamp(r+amount), clamp(g+amount), clamp(b+amount), a)
                if x+1 < W and px[x+1,y][3] > 40:
                    r,g,b,a = px[x+1,y]
                    px[x+1,y] = (clamp(r+amount//2), clamp(g+amount//2), clamp(b+amount//2), a)

def save(img, sid):
    out = outline_img(img.filter(ImageFilter.SMOOTH))
    edge_hi(out, 35)
    for d in OUTS:
        out.save(f"{d}/{sid}.png")
    print("saved", sid)

def fill_poly(d, pts, fill, outline=None, w=3):
    d.polygon(pts, fill=rgba(fill))
    if outline:
        d.line(pts+[pts[0]], fill=rgba(outline), width=w)

def ell(d, box, fill, outline=None, w=2):
    d.ellipse(box, fill=rgba(fill), outline=rgba(outline) if outline else None, width=w if outline else 0)

def rect(d, box, fill, outline=None, w=2):
    d.rectangle(box, fill=rgba(fill), outline=rgba(outline) if outline else None, width=w if outline else 0)

def paint_grip(d, cx, y0, y1, width=26, wood=(45,40,38), bands=None, pommel=None):
    bands = bands or []
    pommel = pommel or dark(wood, 0.1)
    x0, x1 = cx - width//2, cx + width//2
    rect(d, [x0, y0, x1, y1], wood, (20,16,14), 2)
    for by, bh, col in bands:
        rect(d, [x0-2, y0+by, x1+2, y0+by+bh], col)
    ell(d, [cx-width//2-2, y1-6, cx+width//2+2, y1+14], pommel, (20,16,14), 2)

# ---------- BASIC ----------

def worn_sword():
    img, d = new(), None
    d = ImageDraw.Draw(img)
    cx = W//2
    # thin dark worn blade
    tip, guard = 55, 560
    pts = [(cx, tip), (cx+14, tip+40), (cx+16, guard), (cx-16, guard), (cx-14, tip+40)]
    fill_poly(d, pts, (70,68,65), (30,28,26), 3)
    # faint rust
    for y in range(120, 500, 55):
        ell(d, [cx-6, y, cx+8, y+10], (95,70,50))
    rect(d, [cx-22, guard, cx+22, guard+12], (55,55,58), (25,25,28), 2)
    paint_grip(d, cx, guard+12, 715, 22, (50,45,40), [(40,8,(60,50,40)), (90,8,(60,50,40))])
    save(img, "worn_sword")

def refined_sword():
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    tip, guard = 40, 555
    pts = [(cx, tip), (cx+18, tip+50), (cx+20, guard), (cx-20, guard), (cx-18, tip+50)]
    fill_poly(d, pts, (155,162,175), (40,45,55), 3)
    # fuller
    d.line([(cx, tip+45), (cx, guard-12)], fill=rgba((90,100,120), 220), width=5)
    d.line([(cx-3, tip+55), (cx-3, guard-20)], fill=rgba((210,220,235), 160), width=2)
    rect(d, [cx-36, guard-2, cx+36, guard+12], (110,115,125), (35,35,40), 2)
    ell(d, [cx-8, guard-4, cx+8, guard+14], (140,145,155))
    paint_grip(d, cx, guard+14, 718, 24, (55,55,60), [(35,9,(40,40,45)), (85,9,(40,40,45))], (70,70,75))
    save(img, "refined_sword")

def decent_iron_sword():
    """Match ref 39: blue-gray steel, L highlight, colorful Y/R/C guard, dark grip."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    tip, guard = 36, 548
    half = 22
    pts = [(cx, tip), (cx+half, tip+55), (cx+half+2, guard), (cx-half-2, guard), (cx-half, tip+55)]
    fill_poly(d, pts, (145,160,178), (35,45,65), 4)
    # left bright edge / right darker via extra strip
    d.line([(cx-half+2, tip+40), (cx-half+2, guard-8)], fill=rgba((210,225,240), 200), width=4)
    d.line([(cx, tip+35), (cx, guard-10)], fill=rgba((95,110,135), 180), width=4)
    # colorful guard blocks
    rect(d, [cx-48, guard-2, cx+48, guard+14], (50,52,60), (25,25,30), 2)
    rect(d, [cx-48, guard, cx-18, guard+12], (210,55,50))
    rect(d, [cx-14, guard, cx+14, guard+12], (230,195,55))
    rect(d, [cx+18, guard, cx+48, guard+12], (55,185,205))
    paint_grip(d, cx, guard+14, 722, 24, (28,28,30),
               [(30,8,(20,20,22)), (70,8,(20,20,22)), (110,8,(20,20,22))],
               (40,40,48))
    # tiny pommel accents
    d.point([(cx-4, 730), (cx+4, 732)], fill=rgba((200,60,50)))
    save(img, "decent_iron_sword")

# ---------- LANE ----------

def thick_iron_sword():
    """Ref 2: wider slab, gothic arch tip, gold collar studs, magenta grip."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    tip, guard = 42, 540
    # gothic arch tip
    pts = [(cx, tip), (cx+32, tip+55), (cx+36, tip+120), (cx+38, guard),
           (cx-38, guard), (cx-36, tip+120), (cx-32, tip+55)]
    fill_poly(d, pts, (120,130,145), (35,40,55), 4)
    d.line([(cx-30, tip+70), (cx-30, guard-10)], fill=rgba((190,210,225), 180), width=3)
    # gold band with studs ~2/3 down
    by = 400
    rect(d, [cx-40, by, cx+40, by+18], (200,165,55), (80,60,20), 2)
    for sx in (-28, 0, 28):
        ell(d, [cx+sx-6, by+2, cx+sx+6, by+14], (230,200,80))
    # second gold ring near guard
    rect(d, [cx-30, guard-18, cx+30, guard-6], (190,155,50))
    paint_grip(d, cx, guard+4, 720, 28, (120,40,100),
               [(25,10,(80,25,70)), (70,10,(80,25,70))], (180,150,50))
    save(img, "thick_iron_sword")

def portable_iron_door():
    """Iron door on a handle — arched top panel, rivets, handle knob."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    # arched door body
    body = (105,100,98)
    rect(d, [cx-68, 110, cx+68, 540], body, (35,30,28), 4)
    d.pieslice([cx-68, 45, cx+68, 175], 180, 0, fill=rgba(body))
    d.arc([cx-68, 45, cx+68, 175], 180, 0, fill=rgba((35,30,28)), width=4)
    # panels
    for box in [(cx-52,130,cx-6,300),(cx+6,130,cx+52,300),(cx-52,320,cx-6,500),(cx+6,320,cx+52,500)]:
        rect(d, list(box), dark(body, 0.12), (50,45,40), 2)
    # rivets
    for y in range(140, 520, 40):
        for x in (cx-60, cx, cx+60):
            ell(d, [x-4, y-4, x+4, y+4], (70,65,60))
    # knob
    ell(d, [cx+18, 250, cx+42, 274], (190,155,55), (80,60,20), 2)
    paint_grip(d, cx, 545, 720, 30, (70,50,35), [(40,10,(140,50,40))])
    save(img, "portable_iron_door")

def angry_hunk_of_metal():
    """Chunky irregular metal with angry red seams / eye ring."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    pts = [(cx-10, 50), (cx+35, 70), (cx+55, 180), (cx+48, 350), (cx+40, 520),
           (cx-35, 530), (cx-55, 360), (cx-50, 200), (cx-30, 90)]
    fill_poly(d, pts, (95,88,85), (30,25,22), 4)
    # gold-ish right rim light
    d.line([(cx+40, 90), (cx+48, 480)], fill=rgba((200,170,70), 160), width=4)
    # red cracks
    for y0, y1 in [(120,200),(220,310),(340,450)]:
        d.line([(cx-25, y0), (cx+20, y1)], fill=rgba((180,40,30), 220), width=4)
    # dark ring "eye"
    ell(d, [cx-18, 430, cx+18, 466], (25,22,20), (180,150,50), 3)
    paint_grip(d, cx, 540, 720, 30, (40,30,25), [(35,12,(150,40,30))])
    save(img, "angry_hunk_of_metal")

def biting_blade():
    """Ornate cream/gold stepped barbs, winged gold guard (ref 5)."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    tip, guard = 40, 520
    # cream blade with stepped gold barbs both sides
    pts = [(cx, tip)]
    for i in range(6):
        y = 70 + i * 70
        pts.append((cx+22, y))
        pts.append((cx+38, y+20))  # barb out
        pts.append((cx+22, y+40))
    pts += [(cx+20, guard), (cx-20, guard)]
    for i in range(5, -1, -1):
        y = 70 + i * 70
        pts.append((cx-22, y+40))
        pts.append((cx-38, y+20))
        pts.append((cx-22, y))
    fill_poly(d, pts, (230,220,200), (60,50,35), 3)
    # gold edge overlay on barbs
    for i in range(6):
        y = 70 + i * 70
        d.polygon([(cx+22,y),(cx+38,y+20),(cx+22,y+40)], fill=rgba((200,165,55)))
        d.polygon([(cx-22,y),(cx-38,y+20),(cx-22,y+40)], fill=rgba((200,165,55)))
    d.line([(cx, tip+20), (cx, guard-10)], fill=rgba((80,70,55), 200), width=4)
    # winged guard
    d.polygon([(cx-20, guard), (cx-70, guard-35), (cx-55, guard+8), (cx-20, guard+10)], fill=rgba((205,170,60)))
    d.polygon([(cx+20, guard), (cx+70, guard-35), (cx+55, guard+8), (cx+20, guard+10)], fill=rgba((205,170,60)))
    rect(d, [cx-22, guard, cx+22, guard+14], (230,210,170))
    # teal/red accents at wing roots
    ell(d, [cx-40, guard-8, cx-28, guard+6], (40,180,180))
    ell(d, [cx+28, guard-8, cx+40, guard+6], (200,50,50))
    paint_grip(d, cx, guard+14, 715, 24, (35,30,28), [], (190,155,50))
    # slotted pommel
    rect(d, [cx-14, 700, cx+14, 730], (190,155,50), (60,45,20), 2)
    d.rectangle([cx-3, 705, cx+3, 725], fill=rgba((30,25,20)))
    save(img, "biting_blade")

def shard_of_magic():
    """Slim cyan-tech blade, cyan gems, asymmetric mechanical guard (ref 6)."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    tip, guard = 38, 530
    pts = [(cx, tip), (cx+14, tip+40), (cx+16, 200), (cx+22, 280), (cx+18, guard),
           (cx-18, guard), (cx-16, 280), (cx-12, 200), (cx-14, tip+40)]
    fill_poly(d, pts, (150,165,180), (40,60,90), 3)
    # cyan center line + gems
    d.line([(cx, tip+10), (cx, guard-5)], fill=rgba((80,240,255), 230), width=4)
    for y in (120, 250, 380):
        ell(d, [cx-8, y, cx+8, y+16], (100,255,255), (40,120,160), 1)
    # mid cyan bar
    rect(d, [cx-20, 300, cx+20, 310], (80,240,255))
    # asymmetric guard: left hook, right arm+ring
    d.polygon([(cx-16, guard), (cx-50, guard+5), (cx-40, guard+18), (cx-16, guard+12)], fill=rgba((70,90,120)))
    d.polygon([(cx+16, guard-5), (cx+70, guard-15), (cx+75, guard+5), (cx+16, guard+12)], fill=rgba((70,90,120)))
    ell(d, [cx+60, guard-22, cx+88, guard+6], (40,50,70), (80,240,255), 3)
    ell(d, [cx-12, guard-8, cx+12, guard+16], (60,230,250))
    paint_grip(d, cx, guard+14, 710, 22, (25,30,50), [(50,10,(40,200,230))], (30,40,60))
    ell(d, [cx-10, 705, cx+10, 725], (40,220,240))
    save(img, "shard_of_magic")

def awakening_blade():
    """Dark navy blade, cyan outline/eye, wing guard, gold pommel (ref 7)."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    tip, guard = 36, 525
    pts = [(cx, tip), (cx+28, tip+50), (cx+32, 180), (cx+30, guard),
           (cx-30, guard), (cx-32, 180), (cx-28, tip+50)]
    fill_poly(d, pts, (25,30,55), (40,220,240), 4)
    # cyan edge glow strips
    d.line([(cx-28, tip+40), (cx-28, guard-5)], fill=rgba((80,240,255), 200), width=3)
    d.line([(cx+28, tip+40), (cx+28, guard-5)], fill=rgba((80,240,255), 200), width=3)
    # cyan eye
    ell(d, [cx-16, 200, cx+16, 240], (60,240,255), (20,80,100), 2)
    ell(d, [cx-6, 210, cx+6, 230], (200,255,255))
    # floating wisps
    for (x,y) in [(cx-40,150),(cx+42,180),(cx-38,320),(cx+45,360)]:
        ell(d, [x-3,y-6,x+3,y+6], (80,240,255,180))
    # wing guard
    d.polygon([(cx-20,guard),(cx-75,guard-25),(cx-70,guard+10),(cx-20,guard+12)], fill=rgba((30,40,70)))
    d.polygon([(cx+20,guard),(cx+75,guard-25),(cx+70,guard+10),(cx+20,guard+12)], fill=rgba((30,40,70)))
    ell(d, [cx-75, guard-30, cx-60, guard-15], (80,240,255))
    ell(d, [cx+60, guard-30, cx+75, guard-15], (80,240,255))
    ell(d, [cx-14, guard-6, cx+14, guard+18], (50,230,250))
    paint_grip(d, cx, guard+14, 710, 24, (15,15,20), [], (180,150,55))
    save(img, "awakening_blade")

# ---------- SIGNATURE ----------

def coffin_lid_greatsword():
    """Ref 3004: coffin silhouette, VERTICAL wood planks, dark frame, gold cross, red/black grip."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    head, foot = 50, 555
    # outer dark frame (coffin)
    frame = (28, 22, 20)
    wood = (150, 110, 75)
    wood2 = (125, 90, 58)
    # coffin polygon with peaked shoulders
    pts = [
        (cx, head),
        (cx+30, head+22),
        (cx+58, head+70),   # shoulder
        (cx+62, 220),
        (cx+55, 400),
        (cx+42, foot),
        (cx-42, foot),
        (cx-55, 400),
        (cx-62, 220),
        (cx-58, head+70),
        (cx-30, head+22),
    ]
    fill_poly(d, pts, frame, (12,10,8), 4)
    # inner wood area inset
    inset = [
        (cx, head+18),
        (cx+22, head+32),
        (cx+46, head+78),
        (cx+50, 220),
        (cx+44, 395),
        (cx+32, foot-12),
        (cx-32, foot-12),
        (cx-44, 395),
        (cx-50, 220),
        (cx-46, head+78),
        (cx-22, head+32),
    ]
    fill_poly(d, inset, wood, None, 0)
    # VERTICAL planks
    for i, dx in enumerate([-28, -10, 8, 26]):
        col = wood if i % 2 == 0 else wood2
        # approximate plank as tall thin poly clipped visually by overdraw of frame already done
        d.rectangle([cx+dx-8, head+40, cx+dx+8, foot-16], fill=rgba(col))
        d.line([(cx+dx+8, head+40), (cx+dx+8, foot-16)], fill=rgba(dark(wood, 0.35)), width=2)
    # gold cross near top
    rect(d, [cx-4, head+40, cx+4, head+78], (220,185,55))
    rect(d, [cx-16, head+52, cx+16, head+60], (220,185,55))
    # left edge highlight on frame
    d.line([(cx-56, head+80), (cx-50, foot-20)], fill=rgba((90,70,50), 180), width=3)
    # short neck + red/black banded grip
    rect(d, [cx-12, foot, cx+12, foot+18], frame)
    paint_grip(d, cx, foot+16, 725, 26, (25,20,18),
               [(20,12,(160,40,40)), (45,12,(20,18,16)), (70,12,(160,40,40)), (95,12,(20,18,16))],
               (30,25,22))
    save(img, "coffin_lid_greatsword")

def coral_altar_blade():
    """Ref 207: cream core, branching red coral both sides, teal base, dark grip."""
    img = new(); d = ImageDraw.Draw(img)
    cx = W//2
    tip, base_y = 40, 530
    ivory = (245, 240, 220)
    # cream core tapering
    core = [(cx, tip), (cx+16, tip+40), (cx+14, 400), (cx+10, base_y),
            (cx-10, base_y), (cx-14, 400), (cx-16, tip+40)]
    fill_poly(d, core, ivory, (100,80,70), 2)
    rng = random.Random(207)
    coral_cols = [(200,45,50), (230,70,80), (180,35,45), (240,100,115), (160,40,55)]
    # branching coral — denser upper half, antler-like
    for side in (-1, 1):
        for i in range(16):
            y = 55 + i * 28
            if y > 480: break
            density = 1.0 if y < 280 else 0.55
            if rng.random() > density: continue
            base_x = cx + side * (12 + (2 if y < 200 else 0))
            length = int((22 + rng.randint(0, 34)) * (1.15 if y < 220 else 0.85))
            ang = side * (0.15 + rng.random() * 0.7)
            ex = int(base_x + side * length * math.cos(ang * 0.5))
            ey = int(y + length * math.sin(0.35 + rng.random()*0.4) * (1 if rng.random()>0.3 else -0.3))
            col = coral_cols[rng.randint(0, len(coral_cols)-1)]
            d.line([(base_x, y), (ex, ey)], fill=rgba(col), width=5 + (2 if y < 180 else 0))
            r = 6 + rng.randint(0, 9)
            ell(d, [ex-r, ey-r, ex+r, ey+r], col)
            # sub branch
            if rng.random() > 0.35 and y < 350:
                sx = (base_x + ex) // 2
                sy = (y + ey) // 2
                ex2 = sx + side * rng.randint(10, 22)
                ey2 = sy + rng.randint(-14, 14)
                c2 = coral_cols[rng.randint(0, len(coral_cols)-1)]
                d.line([(sx, sy), (ex2, ey2)], fill=rgba(c2), width=3)
                ell(d, [ex2-5, ey2-5, ex2+5, ey2+5], c2)
            if rng.random() > 0.75:
                ell(d, [ex-2, ey-9, ex+2, ey-4], (240,210,90))
    # left upper cluster heavier
    for _ in range(4):
        x = cx - 30 - rng.randint(0, 25)
        y = 80 + rng.randint(0, 100)
        col = coral_cols[rng.randint(0, len(coral_cols)-1)]
        ell(d, [x-10, y-10, x+14, y+12], col)
    # teal altar base (rounded mass)
    ell(d, [cx-36, base_y-25, cx+36, base_y+35], (35,130,140), (20,70,80), 2)
    ell(d, [cx-22, base_y-10, cx+22, base_y+22], (50,160,155))
    # moss / gold flecks on base
    ell(d, [cx-30, base_y, cx-18, base_y+12], (60,140,50))
    ell(d, [cx+16, base_y+2, cx+28, base_y+12], (220,180,60))
    paint_grip(d, cx, base_y+28, 725, 24, (30,25,22), [(40,8,(25,90,85))], (25,20,18))
    save(img, "coral_altar_blade")

def main():
    worn_sword(); refined_sword(); decent_iron_sword()
    thick_iron_sword(); portable_iron_door(); angry_hunk_of_metal()
    biting_blade(); shard_of_magic(); awakening_blade()
    coffin_lid_greatsword(); coral_altar_blade()
    print("refined", 11)

if __name__ == "__main__":
    main()
