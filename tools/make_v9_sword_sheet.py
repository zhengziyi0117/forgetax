#!/usr/bin/env python3
"""Build v9 78-sword contact sheet + zoomed verification strips for all v9 target families."""
from __future__ import annotations
import os
import re
from PIL import Image, ImageDraw

ROOT = "/workspace/tiejiang-zaojianpu"
SRC = f"{ROOT}/tools/unity-preview-render/Textures/Swords"
ORDER_PATH = f"{ROOT}/unity-project/Assets/_Project/Scripts/Core/SwordForms.cs"
OUTS = [
    "/workspace/unity-preview-v9-allswords.png",
    f"{ROOT}/preview-screenshots/unity-preview-v9-allswords.png",
]


def load_forms():
    text = open(ORDER_PATH).read()
    rows = re.findall(r'new SwordFormDef\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*\d+,\s*\d+,\s*SwordFamily\.(\w+)', text)
    return rows


def main():
    forms = load_forms()
    assert len(forms) == 78, f"Expected 78 forms, got {len(forms)}"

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
        label = fid.replace("_", "-")[:24]
        draw.text((x + 6, y + cell_h - 18), label, fill=(210, 204, 196, 255))

    for out in OUTS:
        os.makedirs(os.path.dirname(out) or ".", exist_ok=True)
        sheet.save(out, "PNG")
        print("wrote", out, sheet.size)

    groups = {
        "sawblade": [
            "is_this_a_saw", "plate_chewing_sawblade", "interlocking_steel_sawblade",
            "steel_grinding_shredder", "mountain_cutting_saw", "unstoppable_gears_of_ruin",
        ],
        "runeblade": [
            "runescribed_blade", "awakening_runeblade", "overcharged_blade",
            "archmages_arcane_engine", "reality_cracking_blade", "akasha_blade_of_genesis",
        ],
        "holy": [
            "lightbound_silver_sword", "blessed_blade", "dawnblade",
            "blade_of_the_worthy_king", "sword_of_the_promised_dawn", "excalibur",
        ],
        "med3": [
            "frozen_tuna", "kraken_tentacle", "leviathans_fang", "angry_hunk_of_metal",
            "sovereign_of_blades", "tree_that_holds_the_world", "yggdrasil",
        ],
        "coral": [
            "coral_altar_blade", "coral_altar_blade_rainbow",
        ],
    }
    for gname, fids in groups.items():
        gw = len(fids) * 210 + 16
        gh = 380
        strip = Image.new("RGBA", (gw, gh), (34, 30, 28, 255))
        sd = ImageDraw.Draw(strip)
        for idx, fid in enumerate(fids):
            im = Image.open(os.path.join(SRC, f"{fid}.png")).convert("RGBA")
            im.thumbnail((194, 340), Image.Resampling.LANCZOS)
            px = 8 + idx * 210 + (194 - im.width) // 2
            py = 10 + (340 - im.height) // 2
            strip.alpha_composite(im, (px, py))
            sd.text((8 + idx * 210, 356), fid[:24], fill=(224, 218, 210, 255))
        outp = f"/tmp/v9_verify_{gname}.png"
        strip.save(outp, "PNG")
        print(f"wrote {outp}", strip.size)


if __name__ == "__main__":
    main()
