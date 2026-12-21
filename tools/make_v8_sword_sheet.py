#!/usr/bin/env python3
"""Build v8 78-sword contact sheet organized by family (plus zoomed family strips for verification)."""
from __future__ import annotations
import os, re
from PIL import Image, ImageDraw

ROOT = "/workspace/tiejiang-zaojianpu"
SRC = f"{ROOT}/tools/unity-preview-render/Textures/Swords"
ORDER_PATH = f"{ROOT}/unity-project/Assets/_Project/Scripts/Core/SwordForms.cs"
OUTS = [
    "/workspace/unity-preview-v8-allswords.png",
    f"{ROOT}/preview-screenshots/unity-preview-v8-allswords.png",
]


def load_forms():
    text = open(ORDER_PATH).read()
    rows = re.findall(r'new SwordFormDef\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*\d+,\s*\d+,\s*SwordFamily\.(\w+)', text)
    return rows


def main():
    forms = load_forms()
    assert len(forms) == 78, f"Expected 78 forms, got {len(forms)}"

    # Organize cleanly into 6 columns x 13 rows (matching SwordForms.cs family order, tip-up like ref sheet!)
    cols, rows = 6, 13
    cell_w, cell_h = 220, 260
    pad = 8
    W = cols * cell_w + (cols + 1) * pad
    H = rows * cell_h + (rows + 1) * pad
    sheet = Image.new("RGBA", (W, H), (28, 25, 24, 255))
    draw = ImageDraw.Draw(sheet)

    for i, (fid, en, zh, fam) in enumerate(forms):
        r, c = divmod(i, cols)
        x = pad + c * (cell_w + pad)
        y = pad + r * (cell_h + pad)
        draw.rectangle([x, y, x + cell_w - 1, y + cell_h - 1], fill=(42, 38, 36, 255))
        path = os.path.join(SRC, f"{fid}.png")
        if os.path.exists(path):
            im = Image.open(path).convert("RGBA")
            im.thumbnail((cell_w - 16, cell_h - 32), Image.Resampling.LANCZOS)
            px = x + (cell_w - im.width) // 2
            py = y + (cell_h - 22 - im.height) // 2
            sheet.alpha_composite(im, (px, py))
        # Short readable label at bottom of cell
        label = fid.replace("_", "-")[:24]
        draw.text((x + 6, y + cell_h - 18), label, fill=(210, 204, 196, 255))

    for out in OUTS:
        os.makedirs(os.path.dirname(out) or ".", exist_ok=True)
        sheet.save(out, "PNG")
        print("wrote", out, sheet.size)

    # Also save zoomed verification strips in /tmp for Holy, WorldTree, and Funerary
    groups = {
        "holy": [f[0] for f in forms if f[3] == "Holy"],
        "worldtree": [f[0] for f in forms if f[3] == "WorldTree"],
        "funerary": [f[0] for f in forms if f[3] == "Funerary"],
    }
    for gname, fids in groups.items():
        gw = len(fids) * 200 + 16
        gh = 360
        strip = Image.new("RGBA", (gw, gh), (34, 30, 28, 255))
        sd = ImageDraw.Draw(strip)
        for idx, fid in enumerate(fids):
            im = Image.open(os.path.join(SRC, f"{fid}.png")).convert("RGBA")
            im.thumbnail((184, 320), Image.Resampling.LANCZOS)
            px = 8 + idx * 200 + (184 - im.width) // 2
            py = 10 + (320 - im.height) // 2
            strip.alpha_composite(im, (px, py))
            sd.text((8 + idx * 200, 336), fid[:22], fill=(220, 214, 206, 255))
        strip.save(f"/tmp/v8_verify_{gname}.png", "PNG")
        print(f"wrote /tmp/v8_verify_{gname}.png", strip.size)


if __name__ == "__main__":
    main()
