#!/usr/bin/env python3
"""Build 78-sword contact sheet from painted tip-up PNGs (face-on)."""
from __future__ import annotations
import os, re
from PIL import Image, ImageDraw, ImageFont

ROOT = "/workspace/tiejiang-zaojianpu"
SRC = f"{ROOT}/tools/unity-preview-render/Textures/Swords"
ORDER_PATH = f"{ROOT}/unity-project/Assets/_Project/Scripts/Core/SwordForms.cs"
OUTS = [
    "/workspace/unity-preview-v6-allswords.png",
    f"{ROOT}/preview-screenshots/unity-preview-v6-allswords.png",
]

def forms():
    text = open(ORDER_PATH).read()
    ordered = re.findall("new SwordFormDef\(\"([^\"]+)\"", text)
    if len(ordered) == 78:
        return ordered
    return sorted(f[:-4] for f in os.listdir(SRC) if f.endswith(".png"))

def main():
    ids = forms()
    cols, rows = 6, 13
    cell = 256
    pad = 8
    W = cols * cell + (cols + 1) * pad
    H = rows * cell + (rows + 1) * pad
    sheet = Image.new("RGBA", (W, H), (26, 26, 30, 255))
    draw = ImageDraw.Draw(sheet)
    for i, fid in enumerate(ids):
        row, col = divmod(i, cols)
        # row-major
        row, col = i // cols, i % cols
        x = pad + col * (cell + pad)
        y = pad + row * (cell + pad)
        draw.rectangle([x, y, x + cell - 1, y + cell - 1], fill=(40, 40, 46, 255))
        path = os.path.join(SRC, fid + ".png")
        if not os.path.exists(path):
            continue
        im = Image.open(path).convert("RGBA")
        # rotate tip-up -> tip-right for sheet readability like anvil
        im = im.rotate(-90, expand=True)
        im.thumbnail((cell - 16, cell - 16), Image.Resampling.LANCZOS)
        px = x + (cell - im.width) // 2
        py = y + (cell - im.height) // 2
        sheet.alpha_composite(im, (px, py))
    for out in OUTS:
        os.makedirs(os.path.dirname(out) or ".", exist_ok=True)
        sheet.save(out, "PNG")
        print("wrote", out, sheet.size)

if __name__ == "__main__":
    main()
