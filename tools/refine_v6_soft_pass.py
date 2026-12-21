#!/usr/bin/env python3
"""v6 soft-paint pass over all sword sprites: grain, bevel, soft rim (skip keys already refined)."""
from __future__ import annotations
import os, random
from PIL import Image, ImageFilter, ImageEnhance

ROOT = "/workspace/tiejiang-zaojianpu"
DIRS = [
    f"{ROOT}/unity-project/Assets/_Project/Textures/Swords",
    f"{ROOT}/unity-project/Assets/_Project/Resources/Swords",
    f"{ROOT}/tools/unity-preview-render/Textures/Swords",
]
SKIP = {"coffin_lid_greatsword", "coral_altar_blade", "decent_iron_sword"}
W = H = None

def clamp(v, a=0, b=255):
    return max(a, min(b, int(v)))

def process(img: Image.Image, seed: int) -> Image.Image:
    img = img.convert("RGBA")
    soft = img.filter(ImageFilter.GaussianBlur(radius=0.55))
    soft = ImageEnhance.Sharpness(soft).enhance(1.25)
    r, g, b, a = soft.split()
    a0 = img.split()[-1]
    img = Image.merge("RGBA", (r, g, b, a0))
    px = img.load()
    w, h = img.size
    rng = random.Random(seed)
    xs = [x for y in range(h) for x in range(w) if px[x, y][3] > 40]
    if not xs:
        return img
    xmin, xmax = min(xs), max(xs)
    span = max(1, xmax - xmin)
    for y in range(h):
        for x in range(w):
            rr, gg, bb, aa = px[x, y]
            if aa < 40:
                continue
            n = rng.randint(-10, 10)
            rr, gg, bb = clamp(rr + n), clamp(gg + int(n * 0.8)), clamp(bb + int(n * 0.6))
            t = (x - xmin) / span
            if t < 0.32:
                k = 0.18 * (1 - t / 0.32)
                rr = clamp(rr + (255 - rr) * k)
                gg = clamp(gg + (255 - gg) * k)
                bb = clamp(bb + (255 - bb) * k)
            elif t > 0.7:
                k = 0.2 * ((t - 0.7) / 0.3)
                rr = clamp(rr * (1 - k))
                gg = clamp(gg * (1 - k))
                bb = clamp(bb * (1 - k))
            px[x, y] = (rr, gg, bb, aa)
    # soft rim
    alpha = img.split()[-1]
    dil = alpha.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(0.8))
    rim = Image.new("RGBA", img.size, (0, 0, 0, 0))
    rp, dp, ap = rim.load(), dil.load(), alpha.load()
    for y in range(h):
        for x in range(w):
            if dp[x, y] > 30 and ap[x, y] < 18:
                t = dp[x, y] / 255.0
                rp[x, y] = (24, 20, 16, clamp(160 * t))
    return Image.alpha_composite(rim, img)

def main():
    src_dir = DIRS[0]
    names = sorted(f[:-4] for f in os.listdir(src_dir) if f.endswith(".png"))
    for i, name in enumerate(names):
        if name in SKIP:
            continue
        path = os.path.join(src_dir, name + ".png")
        img = Image.open(path)
        out = process(img, seed=1000 + i)
        for d in DIRS:
            out.save(os.path.join(d, name + ".png"), "PNG")
        print("soft", name)
    print("soft pass done", len(names) - len(SKIP), "swords")

if __name__ == "__main__":
    main()
