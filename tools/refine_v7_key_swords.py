#!/usr/bin/env python3
"""v7 hand-painted key swords + luminous glowing rainbow gradient (own procedural art)."""
from __future__ import annotations
import math, os, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = "/workspace/tiejiang-zaojianpu"
OUT_DIRS = [
    f"{ROOT}/tools/unity-preview-render/Textures/Swords",
    f"{ROOT}/unity-project/Assets/_Project/Textures/Swords",
    f"{ROOT}/unity-project/Assets/_Project/Resources/Swords",
]

W, H = 512, 1024


def save_all(img: Image.Image, name: str):
    for d in OUT_DIRS:
        os.makedirs(d, exist_ok=True)
        img.save(os.path.join(d, f"{name}.png"), "PNG")
    print(f"saved {name}.png ({img.size})")


def add_soft_outline(img: Image.Image, color=(20, 14, 12, 220), radius=3) -> Image.Image:
    alpha = img.split()[3]
    dilated = alpha.filter(ImageFilter.MaxFilter(radius * 2 + 1))
    soft = dilated.filter(ImageFilter.GaussianBlur(1.2))
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    fill = Image.new("RGBA", img.size, color[:3] + (255,))
    # scale soft alpha by color[3]/255
    a_arr = (np.array(soft, dtype=np.float32) * (color[3] / 255.0)).clip(0, 255).astype(np.uint8)
    out.paste(fill, (0, 0), Image.fromarray(a_arr, "L"))
    out.alpha_composite(img)
    return out


def paint_decent_iron_sword() -> Image.Image:
    """Hand-painted forged steel arming sword: chamfered metallic bevels, fuller, leather grip."""
    arr = np.zeros((H, W, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = W * 0.5

    tip_y = 68.0
    shoulder_y = 240.0
    guard_y = 755.0
    half_w_base = 82.0
    half_w_sh = 74.0

    # Blade half-width as a function of y
    t_tip = np.clip((yy - tip_y) / (shoulder_y - tip_y), 0.0, 1.0)
    t_body = np.clip((yy - shoulder_y) / (guard_y - shoulder_y), 0.0, 1.0)
    # Smooth gothic ogive tip curve
    tip_profile = np.power(t_tip, 0.62) * half_w_sh
    body_profile = half_w_sh + (half_w_base - half_w_sh) * t_body
    blade_hw = np.where(yy < shoulder_y, tip_profile, body_profile)

    in_blade = (yy >= tip_y) & (yy <= guard_y) & (np.abs(xx - cx) <= blade_hw)
    # Normalized across-blade coord u in [-1, 1]
    u = np.where(blade_hw > 1e-3, (xx - cx) / np.maximum(blade_hw, 1e-3), 0.0)
    # Normalized lengthwise v in [0, 1] (0=tip, 1=guard)
    v = np.clip((yy - tip_y) / (guard_y - tip_y), 0.0, 1.0)

    # Subtle forged grain noise
    rng = np.random.default_rng(107)
    fine_noise = rng.normal(0.0, 1.0, (H, W)).astype(np.float32)
    # Smooth lengthwise brushed steel streaks
    streak_img = Image.fromarray(((fine_noise * 35 + 128).clip(0, 255)).astype(np.uint8), "L")
    streak_img = streak_img.filter(ImageFilter.GaussianBlur(1.5))
    grain = (np.array(streak_img, dtype=np.float32) - 128.0) / 128.0

    # Diamond cross-section metallic shading (light from upper-left)
    # Left facet (u < 0): bright warm-silver forge steel
    # Right facet (u >= 0): deeper cool blue-steel
    abs_u = np.abs(u)
    bevel_edge = np.clip((abs_u - 0.72) / 0.28, 0.0, 1.0)  # honed outer bevel

    left_shade = 0.84 - 0.14 * abs_u + 0.14 * bevel_edge - 0.10 * v
    right_shade = 0.56 - 0.16 * abs_u + 0.18 * bevel_edge - 0.08 * v
    # Smooth transition across center ridge (tiny 3px blend)
    ridge_blend = np.clip((xx - cx + 2.5) / 5.0, 0.0, 1.0)
    shade = left_shade * (1.0 - ridge_blend) + right_shade * ridge_blend

    # Crisp center ridge specular highlight
    ridge_hi = np.exp(-((xx - cx + 1.0) / 3.5) ** 2) * (1.0 - 0.35 * v) * 0.24
    # Honed cutting edge glint
    edge_glint = np.exp(-((abs_u - 0.94) / 0.055) ** 2) * 0.22

    # Concave fuller (blood groove) from y=250 to y=725
    fuller_w = 13.0
    in_fuller_y = np.clip((yy - 235.0) / 28.0, 0.0, 1.0) * np.clip((730.0 - yy) / 22.0, 0.0, 1.0)
    fu = (xx - cx) / fuller_w
    fuller_mask = np.clip(1.0 - fu * fu, 0.0, 1.0) * in_fuller_y
    # Fuller has dark left wall (shadow) and bright right wall (catchlight)
    fuller_delta = (-0.22 * np.clip(-fu, 0.0, 1.0) + 0.14 * np.clip(fu, 0.0, 1.0) - 0.10) * fuller_mask

    # Subtle diagonal forge sheen band
    sheen = np.exp(-(((v - 0.32) + u * 0.18) / 0.14) ** 2) * 0.14

    lum = np.clip(shade + ridge_hi + edge_glint + fuller_delta + sheen + grain * 0.055, 0.12, 1.0)

    # Cool steel palette with warm highlight tint
    r = (lum * 212 + edge_glint * 40 + ridge_hi * 35).clip(0, 255)
    g = (lum * 220 + edge_glint * 42 + ridge_hi * 38).clip(0, 255)
    b = (lum * 234 + (1.0 - lum) * 18 + edge_glint * 45).clip(0, 255)

    # Darken very rim slightly for painted bevel crispness
    rim_dark = np.clip((abs_u - 0.96) / 0.04, 0.0, 1.0)
    r = r * (1.0 - 0.32 * rim_dark)
    g = g * (1.0 - 0.32 * rim_dark)
    b = b * (1.0 - 0.28 * rim_dark)

    arr[in_blade, 0] = r[in_blade]
    arr[in_blade, 1] = g[in_blade]
    arr[in_blade, 2] = b[in_blade]
    arr[in_blade, 3] = 255.0

    img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(img)

    # Subtle forged nick / scratch details on blade
    rng_py = random.Random(107)
    for _ in range(10):
        sy = rng_py.randint(200, 700)
        sx = int(cx + rng_py.randint(-55, 45))
        dx = rng_py.randint(8, 22)
        dy = rng_py.randint(-6, 6)
        d.line([(sx, sy), (sx + dx, sy + dy)], fill=(235, 240, 248, 35), width=1)
        d.line([(sx, sy + 1), (sx + dx, sy + dy + 1)], fill=(70, 78, 92, 22), width=1)

    # Crossguard: forged dark iron + beveled warm steel/bronze collar
    gy = int(guard_y)
    # Shadow under guard on blade
    d.rectangle([int(cx - half_w_base), gy - 10, int(cx + half_w_base), gy], fill=(35, 38, 44, 110))
    # Main crossguard bar with tapered quillions
    guard_poly = [
        (cx - 134, gy - 4), (cx - 120, gy - 18), (cx + 120, gy - 18), (cx + 134, gy - 4),
        (cx + 134, gy + 14), (cx + 116, gy + 24), (cx - 116, gy + 24), (cx - 134, gy + 14),
    ]
    d.polygon(guard_poly, fill=(68, 72, 80, 255))
    # Top bright bevel of guard
    d.polygon([
        (cx - 128, gy - 4), (cx - 118, gy - 15), (cx + 118, gy - 15), (cx + 128, gy - 4),
        (cx + 112, gy + 2), (cx - 112, gy + 2),
    ], fill=(148, 154, 166, 255))
    # Bottom shadow bevel of guard
    d.polygon([
        (cx - 112, gy + 12), (cx + 112, gy + 12), (cx + 116, gy + 22), (cx - 116, gy + 22),
    ], fill=(42, 45, 52, 255))
    # Center forged bronze/brass emblem block
    d.rounded_rectangle([cx - 32, gy - 16, cx + 32, gy + 22], radius=5, fill=(145, 112, 62, 255))
    d.rounded_rectangle([cx - 26, gy - 12, cx + 26, gy + 8], radius=3, fill=(196, 160, 96, 255))
    d.line([(cx - 24, gy - 10), (cx + 24, gy - 10)], fill=(238, 212, 148, 220), width=2)
    # Quillion end-caps
    for sign in (-1, 1):
        ex = cx + sign * 126
        d.ellipse([ex - 11, gy - 8, ex + 11, gy + 16], fill=(92, 96, 106, 255))
        d.ellipse([ex - 7, gy - 5, ex + 5, gy + 7], fill=(165, 172, 184, 220))

    # Leather-wrapped grip
    grip_top = gy + 24
    grip_bot = 934
    grip_hw = 21
    # Base leather gradient (left lit warm brown, right shaded dark brown)
    for x in range(int(cx - grip_hw), int(cx + grip_hw) + 1):
        u_g = (x - cx) / grip_hw
        sh = 1.0 - 0.42 * (u_g + 0.35) ** 2
        sh = max(0.35, min(1.05, sh))
        col = (int(96 * sh), int(62 * sh), int(40 * sh), 255)
        d.line([(x, grip_top), (x, grip_bot)], fill=col, width=1)
    # Diagonal leather wrap grooves
    for y_w in range(grip_top + 6, grip_bot - 6, 16):
        d.line([(cx - grip_hw, y_w), (cx + grip_hw, y_w + 8)], fill=(34, 20, 14, 210), width=3)
        d.line([(cx - grip_hw + 2, y_w - 2), (cx + grip_hw - 2, y_w + 6)], fill=(138, 96, 64, 130), width=2)

    # Faceted steel & brass pommel
    py = 958
    d.ellipse([cx - 34, py - 28, cx + 34, py + 32], fill=(58, 62, 70, 255))
    d.ellipse([cx - 28, py - 24, cx + 26, py + 24], fill=(122, 128, 140, 255))
    d.ellipse([cx - 20, py - 18, cx + 10, py + 10], fill=(192, 198, 210, 220))
    d.ellipse([cx - 12, py - 10, cx + 12, py + 14], fill=(176, 138, 72, 255))
    d.ellipse([cx - 7, py - 6, cx + 4, py + 5], fill=(236, 206, 132, 255))

    img = add_soft_outline(img, (18, 20, 26, 220), radius=3)
    save_all(img, "decent_iron_sword")
    return img


def paint_coffin_lid_greatsword() -> Image.Image:
    """Hand-painted dimensional wooden coffin-lid greatsword matching ft-2."""
    arr = np.zeros((H, W, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = W * 0.5

    # Hexagonal coffin silhouette (tip-up: top=tip/cross, bottom=hilt)
    # Matches ft-2: wider around upper-mid (shoulder), tapers slightly toward tip and more toward hilt
    top_y = 72.0
    tip_sh_y = 148.0
    wide_y = 330.0
    bot_y = 768.0

    # Half-width profile of outer coffin frame
    hw_top = 0.0
    hw_tip_sh = 138.0
    hw_wide = 174.0
    hw_bot = 112.0

    hw = np.zeros_like(yy)
    m1 = (yy >= top_y) & (yy < tip_sh_y)
    m2 = (yy >= tip_sh_y) & (yy < wide_y)
    m3 = (yy >= wide_y) & (yy <= bot_y)
    hw[m1] = hw_top + (hw_tip_sh - hw_top) * ((yy[m1] - top_y) / (tip_sh_y - top_y))
    hw[m2] = hw_tip_sh + (hw_wide - hw_tip_sh) * ((yy[m2] - tip_sh_y) / (wide_y - tip_sh_y))
    hw[m3] = hw_wide + (hw_bot - hw_wide) * ((yy[m3] - wide_y) / (bot_y - wide_y))

    in_coffin = (yy >= top_y) & (yy <= bot_y) & (np.abs(xx - cx) <= hw)
    # Inner wood plank region (inset by 18px to create 3D dark beveled outer rim!)
    rim_thick = 20.0
    in_inner = (yy >= top_y + 18) & (yy <= bot_y - 16) & (np.abs(xx - cx) <= np.maximum(0.0, hw - rim_thick))

    # Organic lengthwise wood grain (numpy)
    rng = np.random.default_rng(202)
    grain_noise = rng.normal(0.0, 1.0, (H, W)).astype(np.float32)
    grain_img = Image.fromarray(((grain_noise * 35 + 128).clip(0, 255)).astype(np.uint8), "L")
    grain_img = grain_img.filter(ImageFilter.GaussianBlur(1.2))
    g_arr = (np.array(grain_img, dtype=np.float32) - 128.0) / 128.0

    # Lengthwise wood fibers with slight organic wave
    wave = np.sin(yy * 0.018 + xx * 0.09 + np.sin(yy * 0.007) * 2.5) * 0.5 +            np.sin(xx * 0.24 + yy * 0.006) * 0.35 + g_arr * 0.55

    # 5 lengthwise planks with distinct warm wood tones + deep plank grooves
    plank_w = 62.0
    plank_idx = np.floor((xx - (cx - 2.5 * plank_w)) / plank_w)
    plank_pos = ((xx - (cx - 2.5 * plank_w)) % plank_w) / plank_w  # 0..1 across each plank
    # Plank tonal variation (warm cedar / oak / walnut)
    plank_tones = np.where(plank_idx == 0, 0.90,
                  np.where(plank_idx == 1, 1.04,
                  np.where(plank_idx == 2, 0.96,
                  np.where(plank_idx == 3, 1.06, 0.88))))
    # Plank bevel: slightly brighter left edge, dark groove at seam
    seam_dist = np.minimum(plank_pos, 1.0 - plank_pos)
    seam_dark = np.clip((0.075 - seam_dist) / 0.075, 0.0, 1.0)
    plank_bevel = 0.07 * (1.0 - 2.0 * plank_pos)

    # Overall 3D lighting across coffin (warm key light from top-left)
    u_norm = (xx - cx) / np.maximum(hw, 1.0)
    v_norm = (yy - top_y) / (bot_y - top_y)
    light_grad = 1.06 - 0.18 * u_norm - 0.12 * v_norm

    # Base warm wood RGB
    wood_lum = np.clip((plank_tones * light_grad + plank_bevel + wave * 0.065) * (1.0 - 0.58 * seam_dark), 0.15, 1.15)
    wr = (wood_lum * 194).clip(0, 255)
    wg = (wood_lum * 136).clip(0, 255)
    wb = (wood_lum * 84).clip(0, 255)

    # Outer 3D beveled dark mahogany/iron rim (gives real slab thickness like ft-2!)
    rim_left = (xx < cx)
    rim_shade = np.where(rim_left, 0.58, 0.36) * (1.0 - 0.15 * v_norm) + g_arr * 0.04
    rr = (rim_shade * 150).clip(0, 255)
    rg = (rim_shade * 96).clip(0, 255)
    rb = (rim_shade * 58).clip(0, 255)

    # Inner bevel highlight right along rim-to-plank transition
    dist_to_rim = np.maximum(0.0, hw - rim_thick - np.abs(xx - cx))
    inner_lip = np.exp(-((dist_to_rim - 2.0) / 3.5) ** 2) * in_inner
    wr = (wr + np.where(xx < cx, 22, -26) * inner_lip).clip(0, 255)
    wg = (wg + np.where(xx < cx, 16, -20) * inner_lip).clip(0, 255)
    wb = (wb + np.where(xx < cx, 10, -14) * inner_lip).clip(0, 255)

    arr[in_coffin, 0] = rr[in_coffin]
    arr[in_coffin, 1] = rg[in_coffin]
    arr[in_coffin, 2] = rb[in_coffin]
    arr[in_coffin, 3] = 255.0

    arr[in_inner, 0] = wr[in_inner]
    arr[in_inner, 1] = wg[in_inner]
    arr[in_inner, 2] = wb[in_inner]

    img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(img)

    # Helper: coffin half-width at scalar y
    def hw_at(y_val: float) -> float:
        if y_val < tip_sh_y:
            return hw_tip_sh * (y_val - top_y) / (tip_sh_y - top_y)
        if y_val < wide_y:
            return hw_tip_sh + (hw_wide - hw_tip_sh) * (y_val - tip_sh_y) / (wide_y - tip_sh_y)
        return hw_wide + (hw_bot - hw_wide) * (y_val - wide_y) / (bot_y - wide_y)

    # TWO heavy forged steel straps with beveled metallic sheen, rivets & drop shadows (matching ft-2!)
    for sy in (318, 636):
        shw = hw_at(sy) + 6
        strap_h = 28
        # Soft drop shadow below strap
        d.rectangle([cx - shw + 4, sy + strap_h // 2, cx + shw - 4, sy + strap_h // 2 + 12], fill=(24, 14, 8, 130))
        # Metallic vertical gradient across strap
        for dy in range(-strap_h // 2, strap_h // 2 + 1):
            t = (dy + strap_h // 2) / strap_h  # 0=top, 1=bottom
            # Specular ridge near upper third
            spec = math.exp(-((t - 0.28) / 0.18) ** 2)
            base = 0.52 + 0.42 * spec - 0.28 * t
            col = (int(min(255, base * 210)), int(min(255, base * 216)), int(min(255, base * 226)), 255)
            d.line([(cx - shw, sy + dy), (cx + shw, sy + dy)], fill=col, width=1)
        # Top bright edge & bottom dark edge
        d.line([(cx - shw, sy - strap_h // 2), (cx + shw, sy - strap_h // 2)], fill=(235, 240, 248, 220), width=2)
        d.line([(cx - shw, sy + strap_h // 2), (cx + shw, sy + strap_h // 2)], fill=(38, 42, 48, 255), width=2)
        # End bevel caps
        for sign in (-1, 1):
            ex = cx + sign * shw
            d.rectangle([ex - 5, sy - strap_h // 2, ex + 5, sy + strap_h // 2], fill=(72, 76, 86, 255))
        # Raised copper/gold rivets near ends (matching ft-2)
        for rx_frac in (-0.82, 0.82):
            rx = cx + rx_frac * shw
            d.ellipse([rx - 10, sy - 9, rx + 10, sy + 11], fill=(38, 30, 24, 230))
            d.ellipse([rx - 8, sy - 8, rx + 8, sy + 8], fill=(198, 134, 62, 255))
            d.ellipse([rx - 5, sy - 6, rx + 2, sy + 1], fill=(252, 220, 148, 255))

    # Glowing 3D golden metallic cross near the tip (matching ft-2!)
    cross_cy = 205
    # Warm golden bloom on the wood behind the cross
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([cx - 80, cross_cy - 80, cx + 80, cross_cy + 80], fill=(255, 195, 78, 115))
    glow = glow.filter(ImageFilter.GaussianBlur(24))
    img.alpha_composite(glow)
    d = ImageDraw.Draw(img)

    # Cross shadow
    d.rectangle([cx - 14 + 4, cross_cy - 54 + 5, cx + 14 + 4, cross_cy + 58 + 5], fill=(42, 22, 8, 150))
    d.rectangle([cx - 46 + 4, cross_cy - 22 + 5, cx + 46 + 4, cross_cy + 6 + 5], fill=(42, 22, 8, 150))
    # Cross dark bronze base bevel
    d.rectangle([cx - 15, cross_cy - 55, cx + 15, cross_cy + 58], fill=(158, 96, 32, 255))
    d.rectangle([cx - 47, cross_cy - 23, cx + 47, cross_cy + 7], fill=(158, 96, 32, 255))
    # Cross bright gold face
    d.rectangle([cx - 11, cross_cy - 51, cx + 11, cross_cy + 53], fill=(248, 206, 112, 255))
    d.rectangle([cx - 43, cross_cy - 19, cx + 43, cross_cy + 3], fill=(248, 206, 112, 255))
    # Hot specular highlight along upper-left edges of cross
    d.rectangle([cx - 8, cross_cy - 48, cx + 3, cross_cy + 46], fill=(255, 246, 205, 235))
    d.rectangle([cx - 40, cross_cy - 16, cx + 38, cross_cy - 6], fill=(255, 246, 205, 235))

    # Hilt & leather-wrapped grip (matching ft-2)
    hy = int(bot_y)
    # Iron collar
    d.rounded_rectangle([cx - 32, hy - 4, cx + 32, hy + 20], radius=4, fill=(68, 72, 80, 255))
    d.rectangle([cx - 28, hy, cx + 28, hy + 8], fill=(142, 148, 158, 255))
    # Wrapped brown leather grip
    grip_top, grip_bot, ghw = hy + 20, 940, 20
    for x in range(int(cx - ghw), int(cx + ghw) + 1):
        u_g = (x - cx) / ghw
        sh = max(0.35, min(1.05, 1.0 - 0.45 * (u_g + 0.3) ** 2))
        d.line([(x, grip_top), (x, grip_bot)], fill=(int(128 * sh), int(76 * sh), int(46 * sh), 255), width=1)
    for y_w in range(grip_top + 8, grip_bot - 4, 15):
        d.line([(cx - ghw, y_w), (cx + ghw, y_w + 5)], fill=(48, 26, 16, 210), width=3)
        d.line([(cx - ghw + 2, y_w - 2), (cx + ghw - 2, y_w + 3)], fill=(168, 108, 68, 130), width=2)
    # Heavy steel pommel
    d.rounded_rectangle([cx - 28, grip_bot, cx + 28, 976], radius=6, fill=(68, 74, 84, 255))
    d.rounded_rectangle([cx - 22, grip_bot + 4, cx + 18, 964], radius=4, fill=(146, 154, 168, 255))

    img = add_soft_outline(img, (18, 12, 10, 225), radius=3)
    save_all(img, "coffin_lid_greatsword")
    return img


def paint_coral_altar_blade_and_rainbow() -> tuple[Image.Image, Image.Image]:
    """Bold altar blade with organic forked branching coral tendrils + smooth glowing rainbow (ft-5)."""
    arr = np.zeros((H, W, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = W * 0.5

    # 1. Bold wide-shouldered faceted altar blade (matching ft-5's bold tapering silhouette!)
    tip_y = 66.0
    mid_y = 420.0
    guard_y = 752.0
    hw_guard = 76.0
    hw_mid = 66.0

    t_upper = np.clip((yy - tip_y) / (mid_y - tip_y), 0.0, 1.0)
    t_lower = np.clip((yy - mid_y) / (guard_y - mid_y), 0.0, 1.0)
    blade_hw = np.where(yy < mid_y, np.power(t_upper, 0.72) * hw_mid, hw_mid + (hw_guard - hw_mid) * t_lower)

    in_blade = (yy >= tip_y) & (yy <= guard_y) & (np.abs(xx - cx) <= blade_hw)
    u = np.where(blade_hw > 1e-3, (xx - cx) / np.maximum(blade_hw, 1e-3), 0.0)
    v = np.clip((yy - tip_y) / (guard_y - tip_y), 0.0, 1.0)
    abs_u = np.abs(u)

    # Pearlescent ivory-rose coral stone blade with crisp faceted bevels
    left_sh = 0.94 - 0.16 * abs_u - 0.08 * v
    right_sh = 0.72 - 0.18 * abs_u - 0.06 * v
    blend = np.clip((xx - cx + 2.0) / 4.0, 0.0, 1.0)
    sh = left_sh * (1.0 - blend) + right_sh * blend
    ridge = np.exp(-((xx - cx) / 4.0) ** 2) * 0.18
    edge_hi = np.exp(-((abs_u - 0.92) / 0.06) ** 2) * 0.16
    lum = np.clip(sh + ridge + edge_hi, 0.2, 1.05)

    # Warm ivory-pearl with subtle coral-rose tint along edges
    r = (lum * 246).clip(0, 255)
    g = (lum * 228 - abs_u * 26).clip(0, 255)
    b = (lum * 220 - abs_u * 30).clip(0, 255)

    arr[in_blade, 0] = r[in_blade]
    arr[in_blade, 1] = g[in_blade]
    arr[in_blade, 2] = b[in_blade]
    arr[in_blade, 3] = 255.0

    # Build branching coral tendrils on a separate layer so they grow organically from both blade edges
    coral_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(coral_layer)

    def draw_tapered_branch(x0, y0, angle, length, width, depth, rng):
        if depth <= 0 or length < 12 or width < 1.8:
            return
        steps = 8
        pts = [(x0, y0)]
        cur_x, cur_y = x0, y0
        cur_a = angle
        seg = length / steps
        for s in range(1, steps + 1):
            cur_a += rng.uniform(-0.18, 0.18)
            cur_x += math.cos(cur_a) * seg
            cur_y += math.sin(cur_a) * seg
            pts.append((cur_x, cur_y))

        for s in range(steps):
            t = s / steps
            w_seg = max(2, int(width * (1.0 - 0.62 * t)))
            # Color shifts from deep coral-crimson at root to luminous peach-pink at tips
            cr = int(218 + 34 * t)
            cg = int(78 + 95 * t)
            cb = int(96 + 78 * t)
            p0, p1 = pts[s], pts[s + 1]
            # Dark underside shadow for 3D roundness
            cd.line([p0, p1], fill=(135, 42, 62, 255), width=w_seg + 2)
            cd.line([p0, p1], fill=(cr, cg, cb, 255), width=w_seg)
            # Highlight streak
            cd.line([(p0[0] - 1, p0[1] - 1), (p1[0] - 1, p1[1] - 1)], fill=(255, 215, 200, 170), width=max(1, w_seg // 3))
            # Rounded joint cap
            rad = w_seg // 2
            cd.ellipse([p1[0] - rad, p1[1] - rad, p1[0] + rad, p1[1] + rad], fill=(cr, cg, cb, 255))

        # Fork into 2 organic sub-branches
        if depth > 1:
            # Mid-branch offshoot
            mid_pt = pts[steps // 2]
            side_dir = 1 if rng.random() > 0.5 else -1
            draw_tapered_branch(
                mid_pt[0], mid_pt[1],
                cur_a + side_dir * rng.uniform(0.38, 0.68),
                length * rng.uniform(0.55, 0.72),
                width * 0.62, depth - 1, rng
            )
            # Tip fork
            end_pt = pts[-1]
            draw_tapered_branch(
                end_pt[0], end_pt[1],
                cur_a - rng.uniform(0.22, 0.48),
                length * rng.uniform(0.58, 0.74),
                width * 0.58, depth - 1, rng
            )
            draw_tapered_branch(
                end_pt[0], end_pt[1],
                cur_a + rng.uniform(0.24, 0.52),
                length * rng.uniform(0.48, 0.66),
                width * 0.52, depth - 1, rng
            )

    rng_c = random.Random(505)
    # 6 dramatic organic coral branches on each side sweeping outward & slightly toward tip (-Y)
    branch_specs = [
        (215, 92, 11.0, -0.48),
        (310, 108, 13.0, -0.38),
        (415, 116, 14.0, -0.30),
        (520, 112, 13.0, -0.22),
        (620, 100, 12.0, -0.14),
        (700, 82, 10.0, -0.06),
    ]
    for by, blen, bw, tilt in branch_specs:
        # Compute blade edge x at by
        if by < mid_y:
            ehw = ((by - tip_y) / (mid_y - tip_y)) ** 0.72 * hw_mid
        else:
            ehw = hw_mid + (hw_guard - hw_mid) * ((by - mid_y) / (guard_y - mid_y))
        # Left branch (angle around pi - tilt -> pointing left and slightly up toward tip)
        draw_tapered_branch(cx - ehw + 8, by, math.pi + (-tilt) + rng_c.uniform(-0.08, 0.08), blen, bw, 3, rng_c)
        # Right branch (angle around 0 + tilt -> pointing right and slightly up toward tip)
        draw_tapered_branch(cx + ehw - 8, by, tilt + rng_c.uniform(-0.08, 0.08), blen, bw, 3, rng_c)

    # Composite blade OVER coral roots (and let coral roots softly wrap blade edges)
    base_img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    base_img.alpha_composite(coral_layer)
    blade_img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    base_img.alpha_composite(blade_img)

    # Angled wing-flange crossguard + altar hilt (matching ft-5's geometric flared wing guard!)
    d = ImageDraw.Draw(base_img)
    gy = int(guard_y)
    # Flared angular altar wings (like ft-5!)
    wing_outer = [
        (cx - 72, gy - 42), (cx - 154, gy - 22), (cx - 144, gy + 26), (cx - 56, gy + 38),
        (cx + 56, gy + 38), (cx + 144, gy + 26), (cx + 154, gy - 22), (cx + 72, gy - 42),
    ]