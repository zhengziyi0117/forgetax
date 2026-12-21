#!/usr/bin/env python3
"""v8 3D-rendered sword sprite overhaul for ForgeTax replica.

Upgrades all 78 swords + coral_altar_blade_rainbow to 3D-rendered volume:
- Full 3D-sculpted redraws for:
  * coral_altar_blade & coral_altar_blade_rainbow (wide faceted altar blade + chunky sculptural hugging coral)
  * Holy family (all 6 tiers with distinct silhouette & gilded radiance progression)
  * WorldTree family (all 11 tiers, full lush 3D multi-layered leaf canopies on 107-110)
  * Funerary family (all 10 non-coffin tiers: scythe, floating tombstones, 3-grave iron-fence island, underworld magic-circle key)
  * Key silhouette fixes: young_dragons_jaw, gram_fafnir, overcharged_blade, archmages_arcane_engine, reality_cracking_blade
- Preserves v7 hand-painted decent_iron_sword and coffin_lid_greatsword
- Global 3D heightfield + normal-map lighting, specular, rim light & contact AO pass for all remaining swords
- Syncs all 79 PNGs identically to all 3 Unity/preview directories.
"""
from __future__ import annotations
import math, os, shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = "/workspace/tiejiang-zaojianpu"
OUT_DIRS = [
    f"{ROOT}/unity-project/Assets/_Project/Textures/Swords",
    f"{ROOT}/unity-project/Assets/_Project/Resources/Swords",
    f"{ROOT}/tools/unity-preview-render/Textures/Swords",
]
BACKUP_DIR = "/tmp/v7_swords_backup"
W, H = 512, 1024


def ensure_backup():
    if not os.path.isdir(BACKUP_DIR):
        os.makedirs(BACKUP_DIR, exist_ok=True)
        src = OUT_DIRS[2]
        for fn in os.listdir(src):
            if fn.endswith(".png"):
                shutil.copy2(os.path.join(src, fn), os.path.join(BACKUP_DIR, fn))
        print(f"Backed up v7 swords to {BACKUP_DIR}")


def save_all(img: Image.Image, name: str):
    if img.size != (W, H):
        img = img.resize((W, H), Image.Resampling.LANCZOS)
    for d in OUT_DIRS:
        os.makedirs(d, exist_ok=True)
        img.save(os.path.join(d, f"{name}.png"), "PNG")


def add_soft_outline(img: Image.Image, color=(16, 12, 12, 225), radius=3) -> Image.Image:
    alpha = img.split()[3]
    dilated = alpha.filter(ImageFilter.MaxFilter(radius * 2 + 1))
    soft = dilated.filter(ImageFilter.GaussianBlur(1.1))
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    fill = Image.new("RGBA", img.size, color[:3] + (255,))
    a_arr = (np.array(soft, dtype=np.float32) * (color[3] / 255.0)).clip(0, 255).astype(np.uint8)
    out.paste(fill, (0, 0), Image.fromarray(a_arr, "L"))
    out.alpha_composite(img)
    return out


# ============================================================================
# 3D HEIGHTFIELD & NORMAL-MAP SHADING ENGINE (PURE NUMPY + PIL)
# ============================================================================

def compute_smooth_heightfield(alpha_u8: np.ndarray, rgb_f: np.ndarray, relief_lum: float = 0.28) -> np.ndarray:
    """Multi-scale smooth interior distance heightfield + luminance relief."""
    a_img = Image.fromarray(alpha_u8, "L")
    # Multi-scale Gaussian-blurred alpha inside silhouette approximates smooth 3D dome/bevel
    radii = (2.0, 5.0, 11.0, 22.0, 38.0)
    weights = (0.14, 0.22, 0.26, 0.22, 0.16)
    h = np.zeros(alpha_u8.shape, dtype=np.float32)
    for r, w in zip(radii, weights):
        b = np.array(a_img.filter(ImageFilter.GaussianBlur(r)), dtype=np.float32) / 255.0
        h += w * b
    mask = (alpha_u8 > 16).astype(np.float32)
    # Power curve for crisper bevel near edges
    h = np.power(np.clip(h, 0.0, 1.0), 0.72) * mask
    if relief_lum > 0.0:
        lum = (0.299 * rgb_f[..., 0] + 0.587 * rgb_f[..., 1] + 0.114 * rgb_f[..., 2]) / 255.0
        lum_img = Image.fromarray((lum * 255.0).clip(0, 255).astype(np.uint8), "L")
        lum_smooth = np.array(lum_img.filter(ImageFilter.GaussianBlur(2.0)), dtype=np.float32) / 255.0
        lum_broad = np.array(lum_img.filter(ImageFilter.GaussianBlur(12.0)), dtype=np.float32) / 255.0
        detail = (lum_smooth - lum_broad) * mask
        h = h + relief_lum * detail
    return h


def shade_3d_rgba(
    img: Image.Image,
    height: np.ndarray | None = None,
    relief: float = 16.0,
    metallic: float = 0.55,
    shininess: float = 28.0,
    spec_strength: float = 0.42,
    rim_strength: float = 0.24,
    ao_strength: float = 0.30,
    emissive_mask: np.ndarray | None = None,
    relief_lum: float = 0.25,
) -> Image.Image:
    """Apply directional 3D key/fill lighting, Blinn-Phong specular, rim & AO."""
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    rgb = arr[..., :3]
    a_u8 = arr[..., 3].astype(np.uint8)
    mask = (a_u8 > 12)
    if not np.any(mask):
        return img

    if height is None:
        height = compute_smooth_heightfield(a_u8, rgb, relief_lum=relief_lum)

    # Sobel gradients
    hp = np.pad(height, 1, mode="edge")
    gx = (
        (hp[:-2, 2:] + 2.0 * hp[1:-1, 2:] + hp[2:, 2:])
        - (hp[:-2, :-2] + 2.0 * hp[1:-1, :-2] + hp[2:, :-2])
    ) * 0.25
    gy = (
        (hp[2:, :-2] + 2.0 * hp[2:, 1:-1] + hp[2:, 2:])
        - (hp[:-2, :-2] + 2.0 * hp[:-2, 1:-1] + hp[:-2, 2:])
    ) * 0.25

    nx = -gx * relief
    ny = -gy * relief
    nz = np.ones_like(height)
    nlen = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx /= nlen
    ny /= nlen
    nz /= nlen

    # Key light: warm top-left
    l1 = np.array([-0.58, -0.60, 0.55], dtype=np.float32)
    l1 /= np.linalg.norm(l1)
    # Fill/rim light: cool bottom-right
    l2 = np.array([0.65, 0.42, 0.44], dtype=np.float32)
    l2 /= np.linalg.norm(l2)

    ndotl1 = np.clip(nx * l1[0] + ny * l1[1] + nz * l1[2], 0.0, 1.0)
    ndotl2 = np.clip(nx * l2[0] + ny * l2[1] + nz * l2[2], 0.0, 1.0)

    # Half-vector for Blinn-Phong specular (V = (0,0,1))
    h1 = l1 + np.array([0.0, 0.0, 1.0], dtype=np.float32)
    h1 /= np.linalg.norm(h1)
    ndoth1 = np.clip(nx * h1[0] + ny * h1[1] + nz * h1[2], 0.0, 1.0)
    spec = np.power(ndoth1, shininess) * spec_strength

    # Fresnel rim near silhouette edges
    rim = np.power(np.clip(1.0 - nz, 0.0, 1.0), 2.2) * (0.45 + 0.55 * ndotl1) * rim_strength

    # Ambient occlusion from low height near crevices/edges
    ao = 1.0 - ao_strength * np.clip(1.0 - height * 2.1, 0.0, 1.0)

    # Combine lighting
    ambient = 0.42
    key_r = ambient + 0.72 * ndotl1 * 1.05 + 0.24 * ndotl2 * 0.80
    key_g = ambient + 0.72 * ndotl1 * 1.01 + 0.24 * ndotl2 * 0.88
    key_b = ambient + 0.72 * ndotl1 * 0.96 + 0.24 * ndotl2 * 1.06

    lit_r = rgb[..., 0] * key_r * ao
    lit_g = rgb[..., 1] * key_g * ao
    lit_b = rgb[..., 2] * key_b * ao

    # Metallic specular tinted by albedo, dielectric white
    spec_tint_r = (1.0 - metallic) * 255.0 + metallic * np.clip(rgb[..., 0] * 1.35 + 40.0, 0, 255)
    spec_tint_g = (1.0 - metallic) * 255.0 + metallic * np.clip(rgb[..., 1] * 1.35 + 40.0, 0, 255)
    spec_tint_b = (1.0 - metallic) * 255.0 + metallic * np.clip(rgb[..., 2] * 1.35 + 40.0, 0, 255)

    lit_r += spec * spec_tint_r + rim * (225.0 * 0.6 + rgb[..., 0] * 0.4)
    lit_g += spec * spec_tint_g + rim * (232.0 * 0.6 + rgb[..., 1] * 0.4)
    lit_b += spec * spec_tint_b + rim * (248.0 * 0.6 + rgb[..., 2] * 0.4)

    # Detect naturally emissive glowing pixels if no mask passed (bright saturated cyan/gold/magenta)
    if emissive_mask is None:
        cmax = np.max(rgb, axis=-1)
        cmin = np.min(rgb, axis=-1)
        sat = (cmax - cmin) / np.maximum(cmax, 1.0)
        emissive_mask = np.clip((cmax - 175.0) / 80.0, 0.0, 1.0) * np.clip((sat - 0.48) / 0.35, 0.0, 1.0)

    em = emissive_mask[..., None]
    lit = np.stack([lit_r, lit_g, lit_b], axis=-1)
    out_rgb = lit * (1.0 - em * 0.85) + np.clip(rgb * 1.12, 0, 255) * (em * 0.85)

    out = arr.copy()
    out[..., :3] = np.where(mask[..., None], np.clip(out_rgb, 0, 255), 0.0)
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def draw_3d_tube_stroke(
    canvas_arr: np.ndarray,
    pts: list[tuple[float, float, float]],
    base_rgb: tuple[float, float, float],
    hi_rgb: tuple[float, float, float],
    sh_rgb: tuple[float, float, float],
    ao_dark: float = 0.0,
):
    """Render a smooth volumetric 3D cylindrical tube along (x, y, radius) points."""
    H_, W_ = canvas_arr.shape[:2]
    for i in range(len(pts) - 1):
        x0, y0, r0 = pts[i]
        x1, y1, r1 = pts[i + 1]
        seg_len = math.hypot(x1 - x0, y1 - y0)
        steps = max(2, int(seg_len / 1.5))
        dx, dy = (x1 - x0) / max(seg_len, 1e-4), (y1 - y0) / max(seg_len, 1e-4)
        # Normal to segment (nx, ny) pointing left of travel
        px_n, py_n = -dy, dx
        for s in range(steps + 1):
            t = s / steps
            cx = x0 + (x1 - x0) * t
            cy = y0 + (y1 - y0) * t
            r = r0 + (r1 - r0) * t
            if r < 0.6:
                continue
            pad = int(math.ceil(r + 2))
            ix0, ix1 = max(0, int(cx) - pad), min(W_, int(cx) + pad + 1)
            iy0, iy1 = max(0, int(cy) - pad), min(H_, int(cy) + pad + 1)
            if ix0 >= ix1 or iy0 >= iy1:
                continue
            yy, xx = np.mgrid[iy0:iy1, ix0:ix1].astype(np.float32)
            ox = xx - cx
            oy = yy - cy
            d2 = ox * ox + oy * oy
            r2 = r * r
            inside = d2 <= (r + 1.0) ** 2
            if not np.any(inside):
                continue
            dist = np.sqrt(np.maximum(d2, 0.0))
            alpha = np.clip(r + 0.7 - dist, 0.0, 1.0)
            # Spherical/cylindrical 3D normal on tube cap
            nx = np.clip(ox / max(r, 1e-3), -1.0, 1.0)
            ny = np.clip(oy / max(r, 1e-3), -1.0, 1.0)
            nz = np.sqrt(np.clip(1.0 - np.minimum(1.0, (ox * ox + oy * oy) / max(r2, 1e-3)), 0.0, 1.0))
            # Key light from top-left (-0.58, -0.60, 0.55)
            ndotl = np.clip(-0.58 * nx - 0.60 * ny + 0.55 * nz, 0.0, 1.0)
            spec = np.power(np.clip(-0.33 * nx - 0.34 * ny + 0.88 * nz, 0.0, 1.0), 18.0) * 0.45
            # Interpolate shadow -> base -> highlight
            col_r = sh_rgb[0] + (base_rgb[0] - sh_rgb[0]) * np.clip(ndotl * 1.35, 0, 1) + (hi_rgb[0] - base_rgb[0]) * np.clip((ndotl - 0.55) / 0.45, 0, 1) + spec * 180.0
            col_g = sh_rgb[1] + (base_rgb[1] - sh_rgb[1]) * np.clip(ndotl * 1.35, 0, 1) + (hi_rgb[1] - base_rgb[1]) * np.clip((ndotl - 0.55) / 0.45, 0, 1) + spec * 165.0
            col_b = sh_rgb[2] + (base_rgb[2] - sh_rgb[2]) * np.clip(ndotl * 1.35, 0, 1) + (hi_rgb[2] - base_rgb[2]) * np.clip((ndotl - 0.55) / 0.45, 0, 1) + spec * 155.0

            dst = canvas_arr[iy0:iy1, ix0:ix1]
            # Alpha-over composite
            sa = alpha * inside
            da = dst[..., 3] / 255.0
            out_a = sa + da * (1.0 - sa)
            safe_a = np.maximum(out_a, 1e-5)
            dst[..., 0] = (col_r * sa + dst[..., 0] * da * (1.0 - sa)) / safe_a
            dst[..., 1] = (col_g * sa + dst[..., 1] * da * (1.0 - sa)) / safe_a
            dst[..., 2] = (col_b * sa + dst[..., 2] * da * (1.0 - sa)) / safe_a
            dst[..., 3] = out_a * 255.0


def draw_3d_leaf_canopy(
    img: Image.Image,
    blobs: list[tuple[float, float, float, float, float]],  # (cx, cy, rx, ry, shade_bias)
    rng: np.random.Generator,
    gold_fruit: bool = False,
):
    """Draw rich multi-layered 3D emerald/jade leaf canopy with dappled sunlight & depth."""
    arr = np.array(img, dtype=np.float32)
    yy_all, xx_all = np.mgrid[0:H, 0:W].astype(np.float32)

    # Sort blobs back-to-front by y (slight top-to-bottom + bias)
    for (cx, cy, rx, ry, bias) in blobs:
        ix0, ix1 = max(0, int(cx - rx - 8)), min(W, int(cx + rx + 9))
        iy0, iy1 = max(0, int(cy - ry - 8)), min(H, int(cy + ry + 9))
        if ix0 >= ix1 or iy0 >= iy1:
            continue
        yy = yy_all[iy0:iy1, ix0:ix1]
        xx = xx_all[iy0:iy1, ix0:ix1]
        nx = (xx - cx) / max(rx, 1.0)
        ny = (yy - cy) / max(ry, 1.0)
        # Organic scalloped leaf-cluster silhouette via angular lobes
        ang = np.arctan2(ny, nx)
        phase = float(rng.uniform(0, 6.28))
        scallop = 1.0 + 0.14 * np.sin(5.0 * ang + phase) + 0.08 * np.cos(9.0 * ang - phase * 1.3)
        r2 = (nx * nx + ny * ny) / (scallop * scallop)
        inside = r2 <= 1.05
        if not np.any(inside):
            continue
        alpha = np.clip((1.02 - np.sqrt(np.maximum(r2, 0.0))) * 12.0, 0.0, 1.0)
        nz = np.sqrt(np.clip(1.0 - np.minimum(1.0, r2), 0.0, 1.0))
        # Leafy micro-dapple noise
        dapple = 0.5 + 0.5 * np.sin(xx * 0.24 + yy * 0.18 + phase) * np.cos(xx * 0.19 - yy * 0.27)
        ndotl = np.clip(-0.55 * nx - 0.65 * ny + 0.52 * nz + bias + 0.14 * (dapple - 0.5), 0.0, 1.0)

        # Deep forest underside -> rich emerald mid -> warm sunlit yellow-green highlight
        cr = 22.0 + 52.0 * ndotl + 88.0 * np.power(ndotl, 2.4)
        cg = 64.0 + 112.0 * ndotl + 62.0 * np.power(ndotl, 2.0)
        cb = 32.0 + 38.0 * ndotl + 16.0 * np.power(ndotl, 2.6)

        dst = arr[iy0:iy1, ix0:ix1]
        sa = alpha * inside
        da = dst[..., 3] / 255.0
        out_a = sa + da * (1.0 - sa)
        safe_a = np.maximum(out_a, 1e-5)
        dst[..., 0] = (cr * sa + dst[..., 0] * da * (1.0 - sa)) / safe_a
        dst[..., 1] = (cg * sa + dst[..., 1] * da * (1.0 - sa)) / safe_a
        dst[..., 2] = (cb * sa + dst[..., 2] * da * (1.0 - sa)) / safe_a
        dst[..., 3] = out_a * 255.0

    out_img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    if gold_fruit:
        glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        gd = ImageDraw.Draw(glow)
        d = ImageDraw.Draw(out_img)
        for (cx, cy, rx, ry, bias) in blobs:
            if rng.random() < 0.72:
                n_f = int(rng.integers(1, 3))
                for _ in range(n_f):
                    fx = cx + rng.uniform(-rx * 0.65, rx * 0.65)
                    fy = cy + rng.uniform(-ry * 0.55, ry * 0.55)
                    fr = float(rng.uniform(4.5, 7.5))
                    gd.ellipse([fx - fr * 2.2, fy - fr * 2.2, fx + fr * 2.2, fy + fr * 2.2], fill=(255, 196, 48, 120))
                    d.ellipse([fx - fr, fy - fr, fx + fr, fy + fr], fill=(238, 148, 28, 255))
                    d.ellipse([fx - fr * 0.55, fy - fr * 0.65, fx + fr * 0.2, fy + fr * 0.1], fill=(255, 240, 145, 255))
        glow = glow.filter(ImageFilter.GaussianBlur(6.0))
        out_img.alpha_composite(glow)
    return out_img


def draw_glow(img: Image.Image, draw_fn, blur: float = 12.0):
    g = Image.new("RGBA", img.size, (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(g))
    g = g.filter(ImageFilter.GaussianBlur(blur))
    img.alpha_composite(g)


def draw_standard_hilt(
    img: Image.Image,
    cx: float,
    guard_y: float,
    grip_w: float = 34.0,
    grip_h: float = 155.0,
    grip_col=(92, 62, 42),
    wrap_col=(62, 40, 26),
    pommel_col=(186, 152, 92),
    pommel_r: float = 24.0,
    ring_pommel: bool = False,
):
    """Draw a 3D cylindrical leather/wrapped grip + sculpted pommel."""
    arr = np.array(img, dtype=np.float32)
    y0, y1 = int(guard_y), int(min(H - 12, guard_y + grip_h))
    x0, x1 = int(cx - grip_w * 0.55), int(cx + grip_w * 0.55)
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    hw = grip_w * 0.5 * (1.0 - 0.08 * np.sin((yy - y0) / max(1.0, y1 - y0) * math.pi))
    in_g = np.abs(xx - cx) <= hw
    u = np.clip((xx - cx) / np.maximum(hw, 1.0), -1.0, 1.0)
    nz = np.sqrt(np.clip(1.0 - u * u, 0.0, 1.0))
    ndotl = np.clip(-0.62 * u + 0.78 * nz, 0.15, 1.05)
    rib = 0.5 + 0.5 * np.sin((yy - y0) * 0.42)
    shade = ndotl * (0.86 + 0.14 * rib)
    # Mix grip and wrap colors
    for c in range(3):
        base = grip_col[c] * (0.7 + 0.3 * rib) + wrap_col[c] * (0.3 - 0.3 * rib)
        arr[y0:y1, x0:x1, c] = np.where(in_g, np.clip(base * shade, 0, 255), arr[y0:y1, x0:x1, c])
    arr[y0:y1, x0:x1, 3] = np.where(in_g, 255.0, arr[y0:y1, x0:x1, 3])
    res = Image.fromarray(arr.astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(res)
    # Metal ferrule rings at top & bottom of grip
    for fy in (y0 + 6, y1 - 6):
        d.rounded_rectangle([cx - grip_w * 0.62, fy - 7, cx + grip_w * 0.62, fy + 7], radius=3, fill=pommel_col + (255,))
        d.line([(cx - grip_w * 0.56, fy - 5), (cx + grip_w * 0.25, fy - 5)], fill=(250, 232, 185, 220), width=2)
    # Pommel
    py = y1 + pommel_r * 0.65
    if ring_pommel:
        d.ellipse([cx - pommel_r, py - pommel_r, cx + pommel_r, py + pommel_r], outline=pommel_col + (255,), width=9)
        d.arc([cx - pommel_r + 2, py - pommel_r + 2, cx + pommel_r - 2, py + pommel_r - 2], 190, 320, fill=(255, 240, 195, 230), width=3)
    else:
        pts = [(cx, py - pommel_r), (cx + pommel_r * 1.05, py), (cx, py + pommel_r * 1.08), (cx - pommel_r * 1.05, py)]
        d.polygon(pts, fill=pommel_col + (255,))
        d.polygon([(cx, py - pommel_r), (cx, py + pommel_r * 1.08), (cx - pommel_r * 1.05, py)], fill=(min(255, pommel_col[0] + 45), min(255, pommel_col[1] + 42), min(255, pommel_col[2] + 35), 255))
        d.polygon([(cx, py - pommel_r), (cx + pommel_r * 1.05, py), (cx, py + pommel_r * 1.08)], fill=(max(0, pommel_col[0] - 48), max(0, pommel_col[1] - 44), max(0, pommel_col[2] - 38), 255))
    return res


# ============================================================================
# 1. CORAL ALTAR BLADE & RAINBOW (MATCH ft-5.jpg & sheet_E 207)
# ============================================================================

def paint_coral_altar_blade() -> tuple[Image.Image, np.ndarray]:
    """Wide thick 3D-faceted pearl-ivory altar blade + chunky sculptural hugging 3D coral."""
    arr = np.zeros((H, W, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = W * 0.5

    tip_y = 66.0
    mid_y = 430.0
    guard_y = 780.0

    # Broad leaf-shaped altar blade (matches sheet_E 207 & ft-5!)
    v = np.clip((yy - tip_y) / (guard_y - tip_y), 0.0, 1.0)
    # Wide sculpted ogive: reaches ~104px half-width around v=0.58, tapers gently to 74px at guard
    hw = np.where(
        v < 0.58,
        104.0 * np.power(np.clip(v / 0.58, 0.0, 1.0), 0.64),
        104.0 - 30.0 * np.power(np.clip((v - 0.58) / 0.42, 0.0, 1.0), 1.35),
    )
    in_blade = (yy >= tip_y) & (yy <= guard_y) & (np.abs(xx - cx) <= hw)
    u = np.where(hw > 1e-3, (xx - cx) / np.maximum(hw, 1e-3), 0.0)
    abs_u = np.abs(u)

    # Subtle stone/alabaster grain
    rng = np.random.default_rng(207)
    noise = rng.normal(0.0, 1.0, (H, W)).astype(np.float32)
    grain_im = Image.fromarray((noise * 24 + 128).clip(0, 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(2.2))
    grain = (np.array(grain_im, dtype=np.float32) - 128.0) / 128.0

    # Strong 3D triple-faceted alabaster/pearl-stone cross section
    # Left facet bright warm ivory, center flat/ridge slightly cooler pearl, right facet deeper warm-taupe shadow
    bevel = np.clip((abs_u - 0.68) / 0.32, 0.0, 1.0)
    left_s = 0.96 - 0.12 * abs_u + 0.08 * bevel - 0.08 * v
    right_s = 0.66 - 0.14 * abs_u + 0.10 * bevel - 0.07 * v
    ridge_blend = np.clip((xx - cx + 3.0) / 6.0, 0.0, 1.0)
    shade = left_s * (1.0 - ridge_blend) + right_s * ridge_blend
    ridge_hi = np.exp(-((xx - cx + 1.5) / 4.5) ** 2) * 0.18
    edge_hi = np.exp(-((abs_u - 0.93) / 0.06) ** 2) * 0.14
    lum = np.clip(shade + ridge_hi + edge_hi + grain * 0.045, 0.25, 1.12)

    # Warm pearl-ivory altar stone palette
    arr[in_blade, 0] = (lum[in_blade] * 248.0).clip(0, 255)
    arr[in_blade, 1] = (lum[in_blade] * 238.0).clip(0, 255)
    arr[in_blade, 2] = (lum[in_blade] * 218.0).clip(0, 255)
    arr[in_blade, 3] = 255.0

    # Subtle gold/pearl altar studs along the blade face (matching sheet_E 207)
    studs = [
        (cx - 28, 255, 7.0), (cx + 22, 315, 7.5), (cx - 34, 390, 8.0),
        (cx + 28, 465, 8.5), (cx - 24, 545, 8.0), (cx + 30, 625, 7.5),
    ]
    for sx, sy, sr in studs:
        d2 = (xx - sx) ** 2 + (yy - sy) ** 2
        in_s = (d2 <= sr * sr) & in_blade
        snx = (xx - sx) / sr
        sny = (yy - sy) / sr
        snz = np.sqrt(np.clip(1.0 - snx * snx - sny * sny, 0.0, 1.0))
        sl = np.clip(-0.55 * snx - 0.55 * sny + 0.62 * snz, 0.2, 1.1)
        arr[in_s, 0] = (sl[in_s] * 235.0).clip(0, 255)
        arr[in_s, 1] = (sl[in_s] * 204.0).clip(0, 255)
        arr[in_s, 2] = (sl[in_s] * 132.0).clip(0, 255)

    # Chunky, sculptural 3D coral clusters hugging tightly along BOTH sides of the blade!
    # First build coral layer + contact AO shadow cast onto the blade
    coral_arr = np.zeros((H, W, 4), dtype=np.float32)

    coral_base = (232.0, 72.0, 58.0)
    coral_hi = (255.0, 174.0, 134.0)
    coral_sh = (126.0, 22.0, 28.0)

    # Helper: blade half-width at scalar y
    def bhw(yv: float) -> float:
        tv = max(0.0, min(1.0, (yv - tip_y) / (guard_y - tip_y)))
        if tv < 0.58:
            return 104.0 * ((tv / 0.58) ** 0.64)
        return 104.0 - 30.0 * (((tv - 0.58) / 0.42) ** 1.35)

    # Sculpted thick hugging coral branches (hugging close to blade edges, curving UPWARD!)
    # Each branch is a list of (x, y, radius) with thick rounded lobes
    branches = []
    for side in (-1.0, 1.0):
        # Main lower trunk rising from guard and hugging blade edge up to mid-blade
        branches.append([
            (cx + side * 66, 770, 18.0),
            (cx + side * 96, 710, 16.5),
            (cx + side * 116, 635, 15.0),
            (cx + side * 124, 545, 13.5),
            (cx + side * 118, 450, 11.5),
            (cx + side * 102, 365, 9.5),
            (cx + side * 80, 290, 7.2),
        ])
        # Thick hugging inner-wrap branch curling slightly across the blade edge
        branches.append([
            (cx + side * 96, 705, 13.5),
            (cx + side * 68, 650, 12.0),
            (cx + side * 48, 590, 10.0),
            (cx + side * 56, 530, 8.2),
        ])
        # Mid-lower sculptural outer coral lobe (tight, chunky, curving up)
        branches.append([
            (cx + side * 116, 630, 13.5),
            (cx + side * 144, 585, 11.5),
            (cx + side * 156, 525, 9.5),
            (cx + side * 148, 472, 7.5),
        ])
        branches.append([
            (cx + side * 144, 585, 10.0),
            (cx + side * 168, 558, 8.2),
            (cx + side * 176, 522, 6.5),
        ])
        # Mid-blade crossing coral tendril wrapping gently onto blade face
        branches.append([
            (cx + side * 122, 535, 12.0),
            (cx + side * 92, 482, 10.5),
            (cx + side * 62, 435, 8.8),
            (cx + side * 46, 388, 6.8),
        ])
        # Upper-mid sculptural coral fork hugging upper blade
        branches.append([
            (cx + side * 118, 445, 11.5),
            (cx + side * 146, 395, 9.8),
            (cx + side * 154, 336, 8.2),
            (cx + side * 142, 286, 6.5),
        ])
        branches.append([
            (cx + side * 146, 395, 8.5),
            (cx + side * 168, 362, 7.0),
            (cx + side * 170, 326, 5.5),
        ])
        # Upper tight hugging coral crown near tip
        branches.append([
            (cx + side * 100, 360, 9.5),
            (cx + side * 118, 305, 8.2),
            (cx + side * 114, 248, 6.8),
            (cx + side * 94, 204, 5.4),
        ])
        branches.append([
            (cx + side * 78, 290, 7.8),
            (cx + side * 52, 248, 6.5),
            (cx + side * 38, 212, 5.0),
        ])
        # Small extra chunky lobe buds right near the guard
        branches.append([
            (cx + side * 86, 745, 13.0),
            (cx + side * 126, 712, 11.0),
            (cx + side * 144, 668, 8.8),
        ])

    for br in branches:
        draw_3d_tube_stroke(coral_arr, br, coral_base, coral_hi, coral_sh)

    # Compute deep contact AO shadow cast by the coral onto the pearl blade
    coral_alpha_im = Image.fromarray(coral_arr[..., 3].clip(0, 255).astype(np.uint8), "L")
    ao_blur = np.array(coral_alpha_im.filter(ImageFilter.GaussianBlur(10.0)), dtype=np.float32) / 255.0
    # Shift shadow slightly down-right (away from top-left key light)
    ao_shift = np.roll(np.roll(ao_blur, 5, axis=0), 5, axis=1)
    ao_factor = 1.0 - 0.42 * ao_shift
    arr[in_blade, 0] *= ao_factor[in_blade]
    arr[in_blade, 1] *= ao_factor[in_blade]
    arr[in_blade, 2] *= ao_factor[in_blade]

    # Composite chunky 3D coral over the shaded blade
    blade_img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    coral_img = Image.fromarray(coral_arr.clip(0, 255).astype(np.uint8), "RGBA")
    blade_img.alpha_composite(coral_img)

    # Faceted dark-teal altar stone crossguard + glowing cyan gem + leather hilt
    guard_img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(guard_img)
    gy = 785
    # Left & right faceted teal altar-stone wings (matching sheet_E 207)
    # Main body
    gd.polygon([
        (cx - 122, gy - 26), (cx - 48, gy - 44), (cx + 48, gy - 44), (cx + 122, gy - 26),
        (cx + 104, gy + 32), (cx + 38, gy + 44), (cx - 38, gy + 44), (cx - 104, gy + 32)
    ], fill=(56, 98, 108, 255))
    # Bright top-left facets
    gd.polygon([(cx - 122, gy - 26), (cx - 48, gy - 44), (cx, gy - 12), (cx - 104, gy + 32)], fill=(96, 152, 162, 255))
    gd.polygon([(cx - 48, gy - 44), (cx + 48, gy - 44), (cx, gy - 12)], fill=(122, 178, 186, 255))
    # Darker right & underside facets
    gd.polygon([(cx + 48, gy - 44), (cx + 122, gy - 26), (cx + 104, gy + 32), (cx, gy - 12)], fill=(42, 76, 86, 255))
    gd.polygon([(cx - 104, gy + 32), (cx, gy - 12), (cx + 104, gy + 32), (cx + 38, gy + 44), (cx - 38, gy + 44)], fill=(32, 56, 66, 255))
    # Crisp facet edges
    gd.line([(cx - 122, gy - 26), (cx - 48, gy - 44), (cx + 48, gy - 44)], fill=(182, 224, 232, 210), width=3)

    # Glowing cyan altar gem at guard center
    draw_glow(guard_img, lambda d_: d_.ellipse([cx - 34, gy - 34, cx + 34, gy + 34], fill=(70, 245, 255, 165)), blur=12)
    gd = ImageDraw.Draw(guard_img)
    gem = [(cx, gy - 24), (cx + 22, gy), (cx, gy + 24), (cx - 22, gy)]
    gd.polygon(gem, fill=(80, 242, 252, 255))
    gd.polygon([(cx, gy - 24), (cx, gy + 24), (cx - 22, gy)], fill=(175, 254, 255, 255))
    gd.polygon([(cx, gy - 24), (cx + 22, gy), (cx, gy + 24)], fill=(36, 175, 196, 255))

    # Hilt underneath guard
    hilt_img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hilt_img = draw_standard_hilt(
        hilt_img, cx, gy + 38, grip_w=34, grip_h=126,
        grip_col=(104, 68, 44), wrap_col=(68, 42, 26),
        pommel_col=(214, 174, 96), pommel_r=24, ring_pommel=True,
    )

    final = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    final.alpha_composite(hilt_img)
    final.alpha_composite(blade_img)
    final.alpha_composite(guard_img)
    final = add_soft_outline(final, (16, 12, 14, 220), radius=3)

    # Save luminance map for rainbow generation
    f_arr = np.array(final, dtype=np.float32)
    # Blend perceptual luminance with max-channel value so rich red coral lobes stay luminous in rainbow mode
    perc_lum = (0.299 * f_arr[..., 0] + 0.587 * f_arr[..., 1] + 0.114 * f_arr[..., 2]) / 255.0
    max_lum = np.max(f_arr[..., :3], axis=-1) / 255.0
    f_lum = 0.55 * perc_lum + 0.45 * max_lum
    return final, f_lum


def paint_coral_altar_rainbow(base_img: Image.Image, base_lum: np.ndarray) -> Image.Image:
    """Smooth continuous luminous neon-rainbow gradient preserving every 3D facet & coral lobe."""
    arr = np.array(base_img, dtype=np.float32)
    alpha = arr[..., 3]
    mask = alpha > 14
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = W * 0.5

    # Full-spectrum vibrant diagonal rainbow phase (shows warm red/orange/yellow/green/cyan/magenta across blade & coral)
    hue = (0.95 * (yy / H) + 0.75 * (xx / W) + 0.10 * np.sin(yy * 0.009) + 0.08) % 1.0
    # HSV (s=0.92, v=1.0) -> RGB
    h6 = hue * 6.0
    i = np.floor(h6).astype(np.int32) % 6
    f = h6 - np.floor(h6)
    s = 0.88
    p = 1.0 - s
    q = 1.0 - s * f
    t = 1.0 - s * (1.0 - f)
    rr = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [1.0, q, p, p, t, 1.0])
    gg = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [t, 1.0, 1.0, q, p, p])
    bb = np.select([i == 0, i == 1, i == 2, i == 3, i == 4, i == 5], [p, p, t, 1.0, 1.0, q])

    # Modulate rainbow by the 3D faceted luminance + crisp white specular ridge
    l = np.clip(base_lum * 1.15 + 0.28, 0.36, 1.20)
    spec = np.clip((base_lum - 0.78) / 0.22, 0.0, 1.0)
    # Extra luminous center-ridge shimmer on the blade
    ridge = np.exp(-((xx - cx) / 14.0) ** 2) * ((yy > 66) & (yy < 770)) * 0.35
    w_hi = np.clip(spec * 0.65 + ridge, 0.0, 0.85)

    out_r = (rr * l * (1.0 - w_hi) + w_hi) * 255.0
    out_g = (gg * l * (1.0 - w_hi) + w_hi) * 255.0
    out_b = (bb * l * (1.0 - w_hi) + w_hi) * 255.0

    rb_arr = np.zeros_like(arr)
    rb_arr[..., 0] = np.where(mask, np.clip(out_r, 0, 255), 0.0)
    rb_arr[..., 1] = np.where(mask, np.clip(out_g, 0, 255), 0.0)
    rb_arr[..., 2] = np.where(mask, np.clip(out_b, 0, 255), 0.0)
    rb_arr[..., 3] = alpha
    rb_img = Image.fromarray(rb_arr.astype(np.uint8), "RGBA")

    # Subtle silhouette-following luminous bloom (no box/rectangular artifacts)
    bloom_src = rb_img.copy()
    bloom_a = np.array(bloom_src.split()[3], dtype=np.float32) * 0.55
    bloom_src.putalpha(Image.fromarray(bloom_a.astype(np.uint8), "L"))
    bloom = bloom_src.filter(ImageFilter.GaussianBlur(14.0))

    final = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    final.alpha_composite(bloom)
    final.alpha_composite(rb_img)
    return final


# ============================================================================
# 2. HOLY FAMILY (ALL 6 TIERS — DISTINCT SILHOUETTE & GILDED PROGRESSION)
# ============================================================================

def paint_holy_tier(tier: int) -> Image.Image:
    """Paint Holy sword tiers 1..6 with unmistakable silhouette, width, gold armor & radiance progression."""
    # tier 1: lightbound_silver_sword (13)
    # tier 2: blessed_blade (41)
    # tier 3: dawnblade (14)
    # tier 4: blade_of_the_worthy_king (15)
    # tier 5: sword_of_the_promised_dawn (16)
    # tier 6: excalibur (17)
    arr = np.zeros((H, W, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = W * 0.5

    # Progressive geometry per tier
    tip_y = 95.0 - tier * 7.0
    sh_y = 265.0 - tier * 8.0
    guard_y = 755.0
    base_hw = [48.0, 56.0, 68.0, 80.0, 92.0, 106.0][tier - 1]
    sh_hw = [44.0, 52.0, 64.0, 76.0, 88.0, 102.0][tier - 1]

    t_tip = np.clip((yy - tip_y) / max(1.0, sh_y - tip_y), 0.0, 1.0)
    t_body = np.clip((yy - sh_y) / max(1.0, guard_y - sh_y), 0.0, 1.0)
    hw = np.where(yy < sh_y, sh_hw * np.power(t_tip, 0.78), sh_hw + (base_hw - sh_hw) * t_body)

    in_blade = (yy >= tip_y) & (yy <= guard_y) & (np.abs(xx - cx) <= hw)
    u = np.where(hw > 1e-3, (xx - cx) / np.maximum(hw, 1e-3), 0.0)
    abs_u = np.abs(u)
    v = np.clip((yy - tip_y) / (guard_y - tip_y), 0.0, 1.0)

    # Outer metallic armor bevels (silver-blue on tier 1-2, warm copper/rose-gold on tier 3-5, radiant gold on tier 6!)
    outer_cut = [0.76, 0.74, 0.72, 0.68, 0.66, 0.62][tier - 1]
    is_outer = in_blade & (abs_u >= outer_cut)
    is_inner = in_blade & (abs_u < outer_cut)

    # Strong 3D faceted lighting (left bright, right cool shadow)
    ridge_blend = np.clip((xx - cx + 2.0) / 4.0, 0.0, 1.0)
    left_l = 1.02 - 0.10 * abs_u - 0.06 * v
    right_l = 0.74 - 0.12 * abs_u - 0.06 * v
    facet_l = left_l * (1.0 - ridge_blend) + right_l * ridge_blend

    # Inner luminous sky-silver blade
    inner_rgb = [
        (212, 232, 250),
        (220, 238, 255),
        (228, 242, 255),
        (235, 246, 255),
        (242, 249, 255),
        (250, 252, 255),
    ][tier - 1]
    outer_rgb = [
        (110, 134, 164),   # T1: cool steel bevel
        (146, 164, 192),   # T2: bright silver bevel
        (214, 136, 86),    # T3: dawn copper-gold edge
        (226, 146, 78),    # T4: royal bronze-gold edge
        (238, 168, 76),    # T5: bright rose-gold edge
        (250, 196, 74),    # T6: supreme radiant gold frame
    ][tier - 1]

    for c in range(3):
        arr[is_inner, c] = (facet_l[is_inner] * inner_rgb[c]).clip(0, 255)
        # Outer bevel has higher contrast 3D chamfer
        o_l = np.where(u < 0, 1.08 - 0.12 * (abs_u - outer_cut), 0.62 - 0.12 * (abs_u - outer_cut))
        arr[is_outer, c] = (o_l[is_outer] * outer_rgb[c]).clip(0, 255)
    arr[in_blade, 3] = 255.0

    # Golden central fuller beam (grows richer with tier)
    fuller_hw = 5.0 + tier * 2.2
    in_fuller = in_blade & (np.abs(xx - cx) <= fuller_hw) & (yy > sh_y - 25) & (yy < guard_y - 30)
    fu = (xx - cx) / max(fuller_hw, 1.0)
    fl = np.clip(0.95 - 0.25 * fu, 0.5, 1.15)
    arr[in_fuller, 0] = (fl[in_fuller] * 246).clip(0, 255)
    arr[in_fuller, 1] = (fl[in_fuller] * (192 + tier * 8)).clip(0, 255)
    arr[in_fuller, 2] = (fl[in_fuller] * (92 + tier * 12)).clip(0, 255)

    # Tier 4-6: secondary inner silver-gold trim lines separating inner & outer facets
    if tier >= 3:
        trim_mask = in_blade & (np.abs(abs_u - outer_cut) < 0.055)
        arr[trim_mask, 0] = 248.0
        arr[trim_mask, 1] = 212.0
        arr[trim_mask, 2] = 118.0

    # Dark navy sacred ricasso triangle at blade base (matches sheet_A!)
    ric_h = 56.0 + tier * 6.0
    ric_hw = base_hw * 0.72
    in_ric = in_blade & (yy >= guard_y - ric_h) & (np.abs(xx - cx) <= ric_hw * ((yy - (guard_y - ric_h)) / ric_h))
    arr[in_ric, 0] = np.where(xx[in_ric] < cx, 48.0, 30.0)
    arr[in_ric, 1] = np.where(xx[in_ric] < cx, 58.0, 38.0)
    arr[in_ric, 2] = np.where(xx[in_ric] < cx, 84.0, 58.0)

    img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")

    # Sacred radiance glow behind higher tiers (T4-T6)
    if tier >= 4:
        glow_col = [(255, 215, 110, 75), (255, 224, 120, 105), (255, 236, 130, 145)][tier - 4]
        bg_glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        gd = ImageDraw.Draw(bg_glow)
        gd.ellipse([cx - base_hw * 1.1, tip_y + 40, cx + base_hw * 1.1, guard_y + 30], fill=glow_col)
        bg_glow = bg_glow.filter(ImageFilter.GaussianBlur(28.0))
        bg_glow.alpha_composite(img)
        img = bg_glow

    # Hilt (ivory/white leather grip with gold rings)
    hilt = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hilt = draw_standard_hilt(
        hilt, cx, guard_y + 22, grip_w=32 + tier * 1.5, grip_h=145,
        grip_col=(228, 220, 204), wrap_col=(182, 168, 148),
        pommel_col=(236, 186, 86) if tier >= 3 else (190, 204, 224),
        pommel_r=18 + tier * 2.5,
    )

    # Progressive Winged Sacred Crossguard!
    guard = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(guard)
    gw = [108, 128, 152, 174, 198, 226][tier - 1]
    gh = 24 + tier * 3
    wing_up = [12, 22, 34, 46, 62, 82][tier - 1]

    # Tier 5-6: Upper seraphic golden back-wings sweeping up along the blade base!
    if tier >= 5:
        for side in (-1, 1):
            wpts = [
                (cx + side * 24, guard_y - 4),
                (cx + side * (gw * 0.78), guard_y - wing_up * 0.85),
                (cx + side * (gw * 1.02), guard_y - wing_up * 1.35),
                (cx + side * (gw * 0.84), guard_y - wing_up * 0.25),
                (cx + side * 28, guard_y + 18),
            ]
            d.polygon(wpts, fill=(242, 190, 74, 255) if side < 0 else (196, 142, 48, 255))
            d.line(wpts[:3], fill=(255, 244, 188, 230), width=3)

    # Tier 6 Excalibur: Golden sacred sunburst/halo ring behind guard hub!
    if tier == 6:
        draw_glow(guard, lambda g_: g_.ellipse([cx - 92, guard_y - 92, cx + 92, guard_y + 92], fill=(255, 224, 110, 150)), blur=14)
        d = ImageDraw.Draw(guard)
        d.ellipse([cx - 68, guard_y - 68, cx + 68, guard_y + 68], outline=(252, 212, 92, 235), width=7)
        for a_deg in range(0, 360, 45):
            ar = math.radians(a_deg)
            d.line([(cx + math.cos(ar) * 66, guard_y + math.sin(ar) * 66), (cx + math.cos(ar) * 86, guard_y + math.sin(ar) * 86)], fill=(255, 236, 142, 240), width=4)

    # Primary sculpted winged silver-gold crossguard
    for side in (-1, 1):
        pts = [
            (cx, guard_y - gh * 0.85),
            (cx + side * (gw * 0.62), guard_y - gh * 0.55),
            (cx + side * gw, guard_y - wing_up * 0.45),
            (cx + side * (gw * 0.88), guard_y + gh * 0.65),
            (cx + side * (gw * 0.40), guard_y + gh * 0.85),
            (cx, guard_y + gh * 0.95),
        ]
        # Left bright, right cool shadow
        top_c = (218, 236, 252, 255) if side < 0 else (152, 178, 206, 255)
        d.polygon(pts, fill=top_c)
        # Gold trim bar on T2+
        if tier >= 2:
            gold_c = (248, 200, 88, 255) if side < 0 else (196, 144, 52, 255)
            d.line([pts[0], pts[1], pts[2]], fill=gold_c, width=4 + tier)
            d.line([pts[2], pts[3], pts[4]], fill=(142, 100, 36, 255), width=3)

    # Central sacred diamond emblem at guard hub
    dr = 18 + tier * 3.5
    draw_glow(guard, lambda g_: g_.ellipse([cx - dr * 1.8, guard_y - dr * 1.8, cx + dr * 1.8, guard_y + dr * 1.8], fill=(255, 238, 165, 140)), blur=10)
    d = ImageDraw.Draw(guard)
    dia = [(cx, guard_y - dr * 1.25), (cx + dr, guard_y), (cx, guard_y + dr * 1.25), (cx - dr, guard_y)]
    d.polygon(dia, fill=(246, 200, 82, 255))
    inner_d = [(cx, guard_y - dr * 0.82), (cx + dr * 0.64, guard_y), (cx, guard_y + dr * 0.82), (cx - dr * 0.64, guard_y)]
    d.polygon(inner_d, fill=(255, 252, 232, 255))

    final = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    final.alpha_composite(hilt)
    final.alpha_composite(img)
    final.alpha_composite(guard)
    final = add_soft_outline(final, (16, 18, 24, 220), radius=3)
    return final


# ============================================================================
# 3. WORLD TREE FAMILY (ALL 11 TIERS — MATCH sheet_D_worldtree.png)
# ============================================================================

def paint_worldtree(tier: int) -> Image.Image:
    """Paint all 11 WorldTree tiers (100..110) with rich 3D bark, glowing cyan seeds & lush 3D canopies."""
    cx = W * 0.5
    rng = np.random.default_rng(1000 + tier)
    bark_b = (128, 92, 58)
    bark_h = (176, 134, 88)
    bark_s = (64, 42, 24)

    arr = np.zeros((H, W, 4), dtype=np.float32)

    if tier in (100, 101):
        # Organic slightly curving 3D branch + twigs + knots
        trunk = [
            (cx - 8, 930, 18 if tier == 100 else 22),
            (cx - 4, 720, 17 if tier == 100 else 21),
            (cx - 8, 500, 15 if tier == 100 else 19),
            (cx - 2, 280, 13 if tier == 100 else 17),
            (cx + 12, 80, 10 if tier == 100 else 13),
        ]
        draw_3d_tube_stroke(arr, trunk, bark_b, bark_h, bark_s)
        # Side twigs
        draw_3d_tube_stroke(arr, [(cx - 6, 360, 10), (cx - 58, 285, 6), (cx - 82, 255, 4)], bark_b, bark_h, bark_s)
        draw_3d_tube_stroke(arr, [(cx - 5, 520, 9), (cx + 46, 465, 5.5), (cx + 68, 438, 3.5)], bark_b, bark_h, bark_s)
        if tier == 101:
            # Extra sturdy burls / knots
            for kx, ky, kr in [(cx - 18, 390, 17), (cx + 14, 340, 15), (cx + 16, 610, 14)]:
                draw_3d_tube_stroke(arr, [(kx, ky - kr * 0.4, kr), (kx, ky + kr * 0.4, kr * 0.9)], (152, 112, 72), (206, 162, 108), bark_s)
        else:
            draw_3d_tube_stroke(arr, [(cx - 20, 660, 12), (cx - 20, 675, 11)], (146, 106, 68), (192, 148, 98), bark_s)
        img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
        return add_soft_outline(img, (22, 14, 10, 220), radius=3)

    if tier in (102, 103):
        # Thick gnarled club (102) + flaring root-guard claws & sprout (103)
        trunk = [
            (cx, 910, 28),
            (cx - 2, 700, 38),
            (cx - 4, 460, 44),
            (cx - 2, 260, 50),
            (cx + 2, 120, 32),
        ]
        draw_3d_tube_stroke(arr, trunk, bark_b, bark_h, bark_s)
        # Burls at top
        for kx, ky, kr in [(cx - 44, 240, 22), (cx + 38, 225, 20), (cx - 12, 175, 24)]:
            draw_3d_tube_stroke(arr, [(kx, ky - 5, kr), (kx, ky + 8, kr * 0.9)], (148, 108, 68), (198, 152, 100), bark_s)
        if tier == 103:
            # 3 dramatic curving root-guard tendrils flaring downward
            for side in (-1, 1):
                draw_3d_tube_stroke(arr, [
                    (cx + side * 22, 620, 20),
                    (cx + side * 68, 665, 22),
                    (cx + side * 86, 745, 16),
                    (cx + side * 74, 815, 7),
                ], (142, 102, 62), (196, 152, 98), bark_s)
            draw_3d_tube_stroke(arr, [(cx, 635, 22), (cx, 745, 18), (cx, 835, 8)], (146, 106, 66), (202, 158, 104), bark_s)
            img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
            # Glowing cyan fissure + sprouting green leaves at top
            draw_glow(img, lambda d_: d_.line([(cx - 4, 150), (cx - 8, 250)], fill=(65, 245, 235, 180), width=8), blur=8)
            d = ImageDraw.Draw(img)
            d.line([(cx - 4, 150), (cx - 8, 245)], fill=(140, 255, 248, 255), width=4)
            img = draw_3d_leaf_canopy(img, [(cx + 42, 140, 22, 15, 0.15), (cx + 62, 118, 16, 12, 0.25)], rng)
            return add_soft_outline(img, (22, 14, 10, 220), radius=3)
        img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
        return add_soft_outline(img, (22, 14, 10, 220), radius=3)

    if tier in (104, 105, 106):
        # Glowing cyan-veined spherical wooden seed pod + root-claw guard + growing sprouts!
        pod_r = [122, 134, 148][tier - 104]
        pod_cy = 395.0
        # Bound wooden handle + root guard
        draw_3d_tube_stroke(arr, [(cx, 540, 28), (cx, 910, 26)], bark_b, bark_h, bark_s)
        # Twin cradle arms hugging the seed pod
        for side in (-1, 1):
            draw_3d_tube_stroke(arr, [
                (cx + side * 24, 650, 14),
                (cx + side * (pod_r * 0.85), 590, 11),
                (cx + side * (pod_r * 1.02), 510, 9),
            ], bark_b, bark_h, bark_s)
        # Flaring root-guard claws
        n_claws = 3 + (tier - 104) * 2
        for k in range(n_claws):
            frac = (k / max(1, n_claws - 1)) * 2.0 - 1.0
            draw_3d_tube_stroke(arr, [
                (cx + frac * 26, 610, 18),
                (cx + frac * (76 + (tier - 104) * 14), 680, 16),
                (cx + frac * (84 + (tier - 104) * 18), 775, 7),
            ], (142, 104, 64), (194, 150, 98), bark_s)

        # 3D Spherical wooden seed pod with glowing cyan energy ribs!
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        nx = (xx - cx) / pod_r
        ny = (yy - pod_cy) / (pod_r * 1.12)
        r2 = nx * nx + ny * ny
        in_pod = r2 <= 1.0
        nz = np.sqrt(np.clip(1.0 - r2, 0.0, 1.0))
        ndotl = np.clip(-0.55 * nx - 0.55 * ny + 0.62 * nz, 0.15, 1.08)

        # 3 vertical glowing cyan fissures curved along sphere longitude
        lon = np.arcsin(np.clip(nx / np.maximum(np.sqrt(np.clip(1.0 - ny * ny, 0.01, 1.0)), 0.05), -1.0, 1.0))
        vein = (
            np.exp(-((lon) / 0.11) ** 2)
            + np.exp(-((lon - 0.72) / 0.11) ** 2)
            + np.exp(-((lon + 0.72) / 0.11) ** 2)
        ) * np.clip((0.92 - np.abs(ny)) * 4.0, 0.0, 1.0)
        vein = np.clip(vein, 0.0, 1.0)

        # Wooden lobes + cyan emissive veins
        wr = np.clip((bark_s[0] + (bark_h[0] - bark_s[0]) * ndotl) * (1.0 - vein) + 92.0 * vein, 0, 255)
        wg = np.clip((bark_s[1] + (bark_h[1] - bark_s[1]) * ndotl) * (1.0 - vein) + 252.0 * vein, 0, 255)
        wb = np.clip((bark_s[2] + (bark_h[2] - bark_s[2]) * ndotl) * (1.0 - vein) + 245.0 * vein, 0, 255)
        arr[in_pod, 0] = wr[in_pod]
        arr[in_pod, 1] = wg[in_pod]
        arr[in_pod, 2] = wb[in_pod]
        arr[in_pod, 3] = 255.0

        img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
        # Cyan glow over veins
        draw_glow(img, lambda d_: d_.ellipse([cx - pod_r * 0.75, pod_cy - pod_r * 0.8, cx + pod_r * 0.75, pod_cy + pod_r * 0.8], fill=(60, 245, 238, 70)), blur=20)
        # Sprouting leafy clusters at top & sides (grows richer from 104 -> 106)
        sprouts = [(cx, pod_cy - pod_r * 1.12, 24, 18, 0.2)]
        if tier >= 105:
            sprouts += [(cx - 32, pod_cy - pod_r * 1.06, 22, 16, 0.2), (cx + 34, pod_cy - pod_r * 1.04, 22, 16, 0.15), (cx - pod_r * 0.98, pod_cy - 35, 18, 14, 0.15)]
        if tier == 106:
            sprouts += [
                (cx - 58, pod_cy - pod_r * 0.92, 26, 18, 0.18), (cx + 58, pod_cy - pod_r * 0.90, 26, 18, 0.15),
                (cx + pod_r * 0.98, pod_cy - 18, 22, 16, 0.10), (cx - pod_r * 0.95, pod_cy + 30, 22, 16, 0.05),
            ]
        img = draw_3d_leaf_canopy(img, sprouts, rng)
        return add_soft_outline(img, (20, 14, 10, 220), radius=3)

    if tier in (107, 108):
        # 107 thousand_year_old_tree / 108 tree_of_the_wellspring:
        # Massive fluted ancient trunk + root-claw guard + rich spreading branches with dense 3D leaf clusters!
        draw_3d_tube_stroke(arr, [(cx, 720, 22), (cx, 935, 20)], bark_b, bark_h, bark_s)
        # Dense root-claw guard
        for k in range(7):
            frac = (k / 6.0) * 2.0 - 1.0
            draw_3d_tube_stroke(arr, [
                (cx + frac * 42, 680, 16),
                (cx + frac * 76, 745, 14),
                (cx + frac * 84, 825, 6),
            ], bark_b, bark_h, bark_s)

        # Massive fluted ancient trunk (multiple vertical 3D bark ribs)
        for rib_i, rx_off in enumerate((-56, -28, 0, 28, 56)):
            r_rad = 32 if abs(rx_off) < 35 else 25
            draw_3d_tube_stroke(arr, [
                (cx + rx_off * 0.72, 700, r_rad * 0.85),
                (cx + rx_off * 0.95, 520, r_rad),
                (cx + rx_off * 1.12, 310, r_rad * 1.05),
                (cx + rx_off * 1.18, 220, r_rad * 0.75),
            ], bark_b, bark_h, bark_s)

        # Spreading wooden boughs
        boughs = [
            [(cx - 50, 420, 16), (cx - 135, 360, 12), (cx - 195, 315, 7)],
            [(cx - 48, 320, 15), (cx - 130, 240, 11), (cx - 185, 190, 7)],
            [(cx + 50, 420, 16), (cx + 135, 360, 12), (cx + 195, 315, 7)],
            [(cx + 48, 320, 15), (cx + 130, 240, 11), (cx + 185, 190, 7)],
            [(cx - 15, 250, 14), (cx - 65, 155, 9)],
            [(cx + 15, 250, 14), (cx + 65, 155, 9)],
        ]
        for b in boughs:
            draw_3d_tube_stroke(arr, b, bark_b, bark_h, bark_s)

        img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")

        # Tier 108 wellspring: glowing cyan sap streams peeking down the trunk!
        if tier == 108:
            draw_glow(img, lambda d_: d_.line([(cx - 14, 240), (cx - 6, 480), (cx - 10, 670)], fill=(65, 245, 240, 175), width=14), blur=12)
            d = ImageDraw.Draw(img)
            d.line([(cx - 14, 240), (cx - 6, 480), (cx - 10, 670)], fill=(155, 255, 250, 255), width=6)

        # Dense layered 3D emerald leaf canopy around the boughs (wider & fuller on 108)
        blobs = []
        extra = 1.15 if tier == 108 else 1.0
        centers = [
            (cx - 165, 315, 58, 38, -0.05), (cx - 115, 275, 55, 38, 0.05),
            (cx - 155, 215, 62, 42, 0.14), (cx - 88, 175, 56, 40, 0.20),
            (cx, 158, 64, 42, 0.22),
            (cx + 88, 175, 56, 40, 0.15), (cx + 155, 215, 62, 42, 0.10),
            (cx + 115, 275, 55, 38, 0.02), (cx + 165, 315, 58, 38, -0.08),
        ]
        if tier == 108:
            centers += [
                (cx - 195, 265, 52, 36, 0.08), (cx + 195, 265, 52, 36, 0.04),
                (cx - 48, 225, 52, 36, 0.12), (cx + 48, 225, 52, 36, 0.08),
                (cx - 125, 145, 48, 34, 0.24), (cx + 125, 145, 48, 34, 0.18),
            ]
        for (bx, by, rx, ry, bias) in centers:
            blobs.append((bx, by, rx * extra, ry * extra, bias))
        img = draw_3d_leaf_canopy(img, blobs, rng)
        return add_soft_outline(img, (18, 16, 12, 220), radius=3)

    # 109 tree_that_holds_the_world & 110 yggdrasil:
    # Full majestic World Tree with twisting luminous trunk, root-claw guard & HUGE lush 3D multi-layered canopy!
    draw_3d_tube_stroke(arr, [(cx, 780, 18), (cx, 945, 16)], bark_b, bark_h, bark_s)
    # Ornate spreading root-claws at base
    for k in range(9):
        frac = (k / 8.0) * 2.0 - 1.0
        draw_3d_tube_stroke(arr, [
            (cx + frac * 22, 740, 14),
            (cx + frac * 88, 795, 12),
            (cx + frac * 116, 860, 5),
        ], bark_b, bark_h, bark_s)

    # Twisting ancient trunk rising from root guard into wide spreading canopy boughs
    draw_3d_tube_stroke(arr, [
        (cx - 12, 760, 32), (cx - 18, 610, 28), (cx - 10, 470, 25), (cx - 42, 360, 20), (cx - 145, 290, 12),
    ], bark_b, bark_h, bark_s)
    draw_3d_tube_stroke(arr, [
        (cx + 12, 760, 30), (cx + 16, 610, 26), (cx + 12, 470, 24), (cx + 46, 360, 19), (cx + 150, 290, 12),
    ], bark_b, bark_h, bark_s)
    draw_3d_tube_stroke(arr, [
        (cx, 540, 22), (cx - 6, 400, 18), (cx - 85, 235, 12),
    ], bark_b, bark_h, bark_s)
    draw_3d_tube_stroke(arr, [
        (cx, 540, 22), (cx + 8, 400, 18), (cx + 90, 235, 12),
    ], bark_b, bark_h, bark_s)

    img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")

    # Luminous golden-cyan World Tree energy vein running up the heart of the trunk!
    vein_pts = [(cx - 2, 760), (cx - 8, 620), (cx + 2, 480), (cx - 4, 360)]
    draw_glow(img, lambda d_: d_.line(vein_pts, fill=(130, 255, 185, 190), width=20), blur=14)
    d = ImageDraw.Draw(img)
    d.line(vein_pts, fill=(248, 255, 158, 255), width=8)
    d.line(vein_pts, fill=(125, 255, 232, 240), width=4)

    # Massive, full, lush multi-tiered 3D emerald leaf canopy!
    is_ygg = (tier == 110)
    blobs = []
    # Back shadow tier
    for bx, by, rx, ry in [
        (cx - 175, 365, 74, 48), (cx - 95, 390, 72, 46), (cx + 95, 390, 72, 46), (cx + 175, 365, 74, 48),
        (cx - 185, 275, 80, 52), (cx + 185, 275, 80, 52), (cx, 330, 88, 52),
    ]:
        blobs.append((bx, by, rx, ry, -0.14))
    # Mid lush emerald tier
    for bx, by, rx, ry in [
        (cx - 195, 315, 72, 46), (cx - 125, 325, 78, 50), (cx - 48, 305, 76, 48),
        (cx + 48, 305, 76, 48), (cx + 125, 325, 78, 50), (cx + 195, 315, 72, 46),
        (cx - 165, 225, 78, 50), (cx - 82, 235, 82, 52), (cx + 82, 235, 82, 52), (cx + 165, 225, 78, 50),
    ]:
        blobs.append((bx, by, rx, ry, 0.04))
    # Bright sunlit crown tier
    for bx, by, rx, ry in [
        (cx - 135, 165, 72, 46), (cx - 58, 148, 78, 50), (cx + 22, 142, 82, 52),
        (cx + 108, 162, 74, 48), (cx - 24, 195, 76, 48), (cx + 58, 195, 72, 46),
        (cx, 112, 76, 46),
    ]:
        blobs.append((bx, by, rx, ry, 0.22))
    if is_ygg:
        # Even grander, fuller upper crown for Yggdrasil!
        for bx, by, rx, ry in [
            (cx - 95, 112, 64, 42), (cx + 95, 112, 64, 42),
            (cx - 210, 248, 60, 42), (cx + 210, 248, 60, 42),
            (cx, 84, 68, 42),
        ]:
            blobs.append((bx, by, rx, ry, 0.25))

    img = draw_3d_leaf_canopy(img, blobs, rng, gold_fruit=is_ygg)
    return add_soft_outline(img, (16, 18, 12, 220), radius=3)


# ============================================================================
# 4. FUNERARY FAMILY (MATCH sheet_F_funerary.png — SCYTHE, TOMBSTONES, KEY!)
# ============================================================================

def draw_soul_lantern(img: Image.Image, lx: float, ly: float, scale: float = 1.0):
    """Draw a small hanging gothic iron lantern with glowing icy-blue soul flame."""
    r = 14.0 * scale
    draw_glow(img, lambda d_: d_.ellipse([lx - r * 2.2, ly - r * 2.2, lx + r * 2.2, ly + r * 2.2], fill=(60, 210, 255, 165)), blur=10 * scale)
    d = ImageDraw.Draw(img)
    d.rectangle([lx - r * 0.7, ly - r, lx + r * 0.7, ly + r], fill=(42, 48, 58, 255))
    d.rectangle([lx - r * 0.45, ly - r * 0.65, lx + r * 0.45, ly + r * 0.65], fill=(95, 232, 255, 255))
    d.ellipse([lx - r * 0.25, ly - r * 0.35, lx + r * 0.25, ly + r * 0.35], fill=(220, 252, 255, 255))
    d.rectangle([lx - r * 0.9, ly - r * 1.15, lx + r * 0.9, ly - r * 0.85], fill=(28, 32, 40, 255))
    d.rectangle([lx - r * 0.85, ly + r * 0.85, lx + r * 0.85, ly + r * 1.15], fill=(28, 32, 40, 255))


def draw_carved_tombstone(
    img: Image.Image,
    cx: float,
    top_y: float,
    bot_y: float,
    half_w: float,
    cross_glow_cyan: bool = False,
    broken: bool = False,
):
    """Draw a thick 3D beveled carved stone arched tombstone with cross & epitaph."""
    d = ImageDraw.Draw(img)
    arch_h = half_w * 0.85
    # Outer beveled stone rim (light left, darker right)
    rim_box = [cx - half_w, top_y, cx + half_w, bot_y]
    # Arch top + rectangle body
    d.pieslice([cx - half_w, top_y, cx + half_w, top_y + arch_h * 2], 180, 360, fill=(176, 174, 166, 255))
    d.rectangle([cx - half_w, top_y + arch_h, cx + half_w, bot_y], fill=(166, 164, 156, 255))
    # Right-side 3D bevel shadow
    d.pieslice([cx - half_w, top_y, cx + half_w, top_y + arch_h * 2], 270, 360, fill=(122, 120, 114, 255))
    d.rectangle([cx, top_y + arch_h, cx + half_w, bot_y], fill=(116, 114, 108, 255))
    # Recessed dark slate epitaph face
    pad = half_w * 0.22
    ihw = half_w - pad
    d.pieslice([cx - ihw, top_y + pad, cx + ihw, top_y + pad + ihw * 1.7], 180, 360, fill=(48, 52, 60, 255))
    d.rectangle([cx - ihw, top_y + pad + ihw * 0.85, cx + ihw, bot_y - pad * 0.8], fill=(42, 46, 54, 255))
    # Base plinth
    d.rectangle([cx - half_w * 1.08, bot_y - 18, cx + half_w * 1.08, bot_y + 4], fill=(142, 140, 134, 255))
    d.rectangle([cx, bot_y - 18, cx + half_w * 1.08, bot_y + 4], fill=(96, 94, 88, 255))

    # Cross emblem
    cross_y = top_y + arch_h * 1.05
    cr = half_w * 0.36
    if cross_glow_cyan:
        draw_glow(img, lambda g_: g_.ellipse([cx - cr * 1.6, cross_y - cr * 1.6, cx + cr * 1.6, cross_y + cr * 1.6], fill=(70, 225, 255, 160)), blur=10)
        d = ImageDraw.Draw(img)
        ccol = (115, 244, 255, 255)
    else:
        ccol = (176, 134, 78, 255)
    cw = max(4, int(half_w * 0.11))
    d.rectangle([cx - cw, cross_y - cr, cx + cw, cross_y + cr * 1.15], fill=ccol)
    d.rectangle([cx - cr * 0.85, cross_y - cr * 0.32 - cw, cx + cr * 0.85, cross_y - cr * 0.32 + cw], fill=ccol)

    # Carved epitaph lines
    ey0 = cross_y + cr * 1.65
    for k, frac in enumerate((0.55, 0.72, 0.45)):
        ey = ey0 + k * max(10, half_w * 0.22)
        if ey < bot_y - pad - 12:
            d.line([(cx - ihw * frac, ey), (cx + ihw * frac, ey)], fill=(128, 132, 140, 210), width=max(2, int(half_w * 0.05)))

    if broken:
        # Stone crack & edge chip
        d.line([(cx - half_w, top_y + arch_h * 1.6), (cx - ihw * 0.4, top_y + arch_h * 1.75), (cx - ihw * 0.6, top_y + arch_h * 1.95)], fill=(28, 28, 32, 230), width=4)
        d.line([(cx + half_w, bot_y - 68), (cx + ihw * 0.55, bot_y - 54)], fill=(28, 28, 32, 230), width=4)


def paint_funerary(fid: str) -> Image.Image:
    cx = W * 0.5
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    if fid == "rusty_coffin_nail":
        # Heavy 3D forged square-section iron coffin nail (matches sheet_F 3000)
        # Flat beveled nail head at top
        d.polygon([(cx - 72, 72), (cx + 72, 72), (cx + 66, 114), (cx - 66, 114)], fill=(64, 68, 78, 255))
        d.polygon([(cx - 72, 72), (cx, 72), (cx, 114), (cx - 66, 114)], fill=(96, 102, 114, 255))
        d.line([(cx - 72, 72), (cx + 72, 72)], fill=(145, 152, 166, 220), width=4)
        # Tapered dark square iron shaft
        d.polygon([(cx - 38, 114), (cx + 38, 114), (cx + 5, 935), (cx - 5, 935)], fill=(44, 48, 56, 255))
        d.polygon([(cx - 38, 114), (cx - 2, 114), (cx - 1, 935), (cx - 5, 935)], fill=(76, 82, 94, 255))
        # Rust gouge near neck
        d.polygon([(cx - 18, 150), (cx + 6, 158), (cx - 4, 275), (cx - 14, 240)], fill=(116, 74, 52, 230))
        img = shade_3d_rgba(img, relief=12.0, metallic=0.75, shininess=32.0)
        return add_soft_outline(img, (12, 12, 16, 225), radius=3)

    if fid == "shroud_wrapped_grave_knife":
        # Chunky faceted 3D silver dagger blade + cream shroud-wrapped grip (sheet_F 3001)
        # Faceted blade
        d.polygon([(cx, 95), (cx + 74, 275), (cx + 58, 520), (cx - 58, 520), (cx - 74, 275)], fill=(146, 156, 170, 255))
        # Bright top-left facets
        d.polygon([(cx, 95), (cx + 2, 310), (cx - 74, 275)], fill=(238, 244, 252, 255))
        d.polygon([(cx - 74, 275), (cx + 2, 310), (cx - 58, 520)], fill=(176, 186, 198, 255))
        # Darker right facets
        d.polygon([(cx, 95), (cx + 74, 275), (cx + 2, 310)], fill=(96, 106, 120, 255))
        d.polygon([(cx + 2, 310), (cx + 74, 275), (cx + 58, 520), (cx - 58, 520)], fill=(76, 84, 96, 255))
        # Dark iron collar
        d.rounded_rectangle([cx - 86, 515, cx + 86, 558], radius=8, fill=(52, 56, 66, 255))
        d.rectangle([cx - 84, 515, cx, 556], fill=(82, 88, 102, 255))
        # Thick cream cloth-bandaged (shroud) grip
        img = draw_standard_hilt(
            img, cx, 558, grip_w=86, grip_h=245,
            grip_col=(224, 212, 184), wrap_col=(186, 172, 144),
            pommel_col=(68, 74, 86), pommel_r=44,
        )
        return add_soft_outline(img, (14, 14, 18, 225), radius=3)

    if fid == "gravediggers_shovel":
        # Heavy 3D octagonal dark-steel shovel head + sturdy wood shaft (sheet_F 3002)
        img = draw_standard_hilt(
            img, cx, 435, grip_w=38, grip_h=440,
            grip_col=(102, 68, 44), wrap_col=(72, 46, 28),
            pommel_col=(82, 88, 98), pommel_r=26,
        )
        d = ImageDraw.Draw(img)
        # Octagonal beveled shovel blade
        pts = [(cx - 86, 95), (cx + 86, 95), (cx + 128, 195), (cx + 114, 340), (cx + 38, 445), (cx - 38, 445), (cx - 114, 340), (cx - 128, 195)]
        d.polygon(pts, fill=(94, 106, 122, 255))
        # Inner scoop depression
        in_pts = [(cx - 64, 126), (cx + 64, 126), (cx + 96, 205), (cx + 86, 325), (cx + 26, 412), (cx - 26, 412), (cx - 86, 325), (cx - 96, 205)]
        d.polygon(in_pts, fill=(64, 74, 88, 255))
        # Bright metallic center spine ridge
        d.polygon([(cx - 14, 190), (cx + 14, 190), (cx + 22, 440), (cx - 22, 440)], fill=(192, 214, 236, 255))
        d.polygon([(cx, 190), (cx + 14, 190), (cx + 22, 440), (cx, 440)], fill=(122, 138, 158, 255))
        img = shade_3d_rgba(img, relief=14.0, metallic=0.68, shininess=30.0)
        return add_soft_outline(img, (14, 14, 18, 225), radius=3)

    if fid == "broken_tombstone_greatsword":
        # Thick 3D carved stone tombstone slab on a handle (sheet_F 3003)
        img = draw_standard_hilt(img, cx, 710, grip_w=38, grip_h=190, grip_col=(96, 64, 42), wrap_col=(66, 42, 26), pommel_col=(92, 96, 104), pommel_r=26)
        draw_carved_tombstone(img, cx, 105, 715, 136, cross_glow_cyan=False, broken=True)
        img = shade_3d_rgba(img, relief=12.0, metallic=0.18, shininess=16.0, spec_strength=0.18)
        return add_soft_outline(img, (16, 14, 14, 225), radius=3)

    if fid == "bell_that_wakes_the_dead":
        # Heavy 3D cast bronze/gold funerary bell + hanging blue soul lantern (sheet_F 3005)
        img = draw_standard_hilt(img, cx, 550, grip_w=34, grip_h=345, grip_col=(92, 62, 42), wrap_col=(64, 42, 26), pommel_col=(188, 144, 72), pommel_r=24)
        # Hanging blue soul lantern tucked under right bell rim
        draw_soul_lantern(img, cx + 66, 608, scale=1.25)
        # 3D metallic bell body rendered via numpy for rich vertical bronze reflections!
        arr = np.array(img, dtype=np.float32)
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        top_y, bot_y = 148.0, 562.0
        v = np.clip((yy - top_y) / (bot_y - top_y), 0.0, 1.0)
        # Flared bell profile
        hw = 58.0 + 92.0 * np.power(v, 1.45) + 26.0 * np.exp(-((v - 0.94) / 0.07) ** 2)
        in_bell = (yy >= top_y) & (yy <= bot_y) & (np.abs(xx - cx) <= hw)
        u = np.where(hw > 1.0, (xx - cx) / np.maximum(hw, 1.0), 0.0)
        nz = np.sqrt(np.clip(1.0 - u * u, 0.0, 1.0))
        # Strong cylindrical bronze specular reflection band at u ~ -0.18
        spec = np.exp(-((u + 0.16) / 0.22) ** 2) * 0.72 + np.exp(-((u - 0.55) / 0.18) ** 2) * 0.22
        shade = np.clip(0.34 + 0.52 * np.clip(-0.55 * u + 0.82 * nz, 0, 1) + spec, 0.18, 1.32)
        # Horizontal decorative bronze ribs
        rib = 1.0 - 0.24 * (np.exp(-((v - 0.16) / 0.025) ** 2) + np.exp(-((v - 0.84) / 0.028) ** 2))
        shade *= rib
        arr[in_bell, 0] = (shade[in_bell] * 218.0).clip(0, 255)
        arr[in_bell, 1] = (shade[in_bell] * 148.0).clip(0, 255)
        arr[in_bell, 2] = (shade[in_bell] * 62.0).clip(0, 255)
        arr[in_bell, 3] = 255.0
        img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
        # Top bell finial pin
        d = ImageDraw.Draw(img)
        d.rectangle([cx - 14, 92, cx + 14, 152], fill=(112, 86, 52, 255))
        d.rectangle([cx - 14, 92, cx, 152], fill=(172, 134, 78, 255))
        return add_soft_outline(img, (16, 12, 10, 225), radius=3)

    if fid == "torch_of_wandering_souls":
        # Tall dark iron brazier-torch with cage basket & eerie soul embers (sheet_F 3006)
        img = draw_standard_hilt(img, cx, 360, grip_w=34, grip_h=540, grip_col=(56, 60, 72), wrap_col=(38, 42, 52), pommel_col=(186, 132, 68), pommel_r=24)
        # Eerie blue-violet soul glow inside the iron cage
        draw_glow(img, lambda g_: g_.ellipse([cx - 82, 125, cx + 82, 290], fill=(75, 168, 255, 135)), blur=24)
        d = ImageDraw.Draw(img)
        # Flared bronze bowl base
        d.polygon([(cx - 64, 285), (cx + 64, 285), (cx + 34, 365), (cx - 34, 365)], fill=(122, 82, 46, 255))
        d.polygon([(cx - 64, 285), (cx, 285), (cx, 365), (cx - 34, 365)], fill=(172, 118, 66, 255))
        # Dark iron cage bars fanning upward
        for frac in (-1.0, -0.62, -0.22, 0.22, 0.62, 1.0):
            bx0 = cx + frac * 54
            bx1 = cx + frac * 98
            col = (84, 92, 108, 255) if frac < 0 else (46, 52, 64, 255)
            d.line([(bx0, 288), (bx1, 122)], fill=col, width=10)
            # Spiky top finial
            d.polygon([(bx1 - 5, 126), (bx1 + 5, 126), (bx1 + frac * 4, 96)], fill=col)
        # Horizontal iron cage rings
        for ry, rw in [(152, 92), (225, 76), (285, 64)]:
            d.rectangle([cx - rw, ry - 7, cx + rw, ry + 7], fill=(54, 60, 72, 255))
            d.rectangle([cx - rw, ry - 7, cx, ry + 2], fill=(96, 106, 124, 255))
        return add_soft_outline(img, (12, 12, 18, 225), radius=3)

    if fid == "gravekeepers_scythe":
        # GRIM REAPER SCYTHE (sheet_F 3007): tall dark shaft + hanging blue lantern + sweeping curved steel blade with icy-cyan spine!
        sx = cx - 78.0
        # Tall dark-forged iron scythe pole
        img = draw_standard_hilt(img, sx, 168, grip_w=28, grip_h=755, grip_col=(52, 58, 68), wrap_col=(36, 40, 48), pommel_col=(186, 134, 68), pommel_r=22)
        # Hanging blue soul lantern on the left near top of shaft
        d = ImageDraw.Draw(img)
        d.line([(sx - 12, 225), (sx - 56, 225), (sx - 56, 275)], fill=(120, 128, 142, 255), width=5)
        draw_soul_lantern(img, sx - 56, 305, scale=1.35)

        # Sweeping curved scythe blade (arcing from top-left neck out to right and curving sharply downward!)
        outer_arc = [
            (sx - 24, 152), (sx + 48, 106), (sx + 148, 118), (sx + 236, 178), (sx + 292, 290), (sx + 312, 430),
        ]
        inner_arc = [
            (sx + 312, 430), (sx + 245, 315), (sx + 178, 240), (sx + 92, 206), (sx - 18, 212),
        ]
        blade_poly = outer_arc + inner_arc
        # Dark forged steel body
        d = ImageDraw.Draw(img)
        d.polygon(blade_poly, fill=(68, 76, 92, 255))
        # Bright gleaming silver cutting edge along inner arc
        cut_poly = [
            (sx + 312, 430), (sx + 266, 326), (sx + 195, 232), (sx + 102, 192), (sx + 12, 196),
            (sx - 18, 212), (sx + 92, 206), (sx + 178, 240), (sx + 245, 315),
        ]
        d.polygon(cut_poly, fill=(214, 232, 248, 255))
        # Luminous icy-cyan energy edge running along the upper/outer spine!
        cyan_spine = [(sx + 26, 134), (sx + 132, 140), (sx + 218, 194), (sx + 278, 300), (sx + 306, 405)]
        draw_glow(img, lambda g_: g_.line(cyan_spine, fill=(65, 224, 255, 195), width=26), blur=14)
        d = ImageDraw.Draw(img)
        d.line(cyan_spine, fill=(102, 238, 255, 255), width=14)
        d.line(cyan_spine, fill=(218, 252, 255, 255), width=5)
        # Neck bracket collar
        d.rounded_rectangle([sx - 30, 148, sx + 30, 222], radius=8, fill=(58, 64, 78, 255))
        d.rectangle([sx - 28, 150, sx, 220], fill=(96, 106, 122, 255))
        return add_soft_outline(img, (12, 14, 20, 225), radius=3)

    if fid in ("uprooted_grave", "graveyard_of_the_dead"):
        # FLOATING CARVED STONE TOMBSTONE(S) ON UPROOTED DARK EARTH/ROCK ISLAND (sheet_F 3008 & 3009!)
        is_yard = (fid == "graveyard_of_the_dead")
        img = draw_standard_hilt(img, cx, 705, grip_w=32, grip_h=205, grip_col=(72, 54, 42), wrap_col=(48, 36, 28), pommel_col=(184, 134, 68), pommel_r=22)

        d = ImageDraw.Draw(img)
        # Floating jagged inverted-pyramid dark earth/rock island
        isl_w = 185 if is_yard else 148
        isl_top = 515 if is_yard else 495
        isl_bot = 720
        d.polygon([
            (cx - isl_w, isl_top), (cx + isl_w, isl_top),
            (cx + isl_w * 0.72, isl_top + 95), (cx, isl_bot),
            (cx - isl_w * 0.72, isl_top + 95),
        ], fill=(38, 36, 44, 255))
        # Left lit rock facet
        d.polygon([
            (cx - isl_w, isl_top), (cx, isl_top), (cx, isl_bot), (cx - isl_w * 0.72, isl_top + 95),
        ], fill=(64, 62, 74, 255))
        # Grassy/mossy top lip
        d.rectangle([cx - isl_w, isl_top - 10, cx + isl_w, isl_top + 12], fill=(56, 62, 58, 255))

        # Wrought-iron graveyard fence spikes with amber soul flames (for graveyard_of_the_dead)
        if is_yard:
            for fx_off in (-145, -108, -72, -36, 0, 36, 72, 108, 145):
                fx = cx + fx_off
                ft = 148 + abs(fx_off) * 0.55
                d.line([(fx, isl_top), (fx, ft)], fill=(48, 52, 62, 255), width=6)
                d.polygon([(fx - 6, ft + 10), (fx + 6, ft + 10), (fx, ft - 14)], fill=(72, 78, 92, 255))
                # Tiny warm amber soul flame on alternating fence tips
                if abs(fx_off) > 20:
                    d.ellipse([fx - 5, ft - 26, fx + 5, ft - 12], fill=(248, 152, 46, 235))
            d.line([(cx - 155, 290), (cx + 155, 290)], fill=(54, 58, 70, 255), width=5)

            # THREE carved stone tombstones!
            draw_carved_tombstone(img, cx - 106, 315, isl_top + 2, 54, cross_glow_cyan=False)
            draw_carved_tombstone(img, cx + 106, 315, isl_top + 2, 54, cross_glow_cyan=False)
            draw_carved_tombstone(img, cx, 212, isl_top + 6, 78, cross_glow_cyan=True)
        else:
            # Thin iron side rails + ONE prominent carved stone tombstone with glowing cyan cross!
            d.line([(cx - 128, isl_top), (cx - 128, 395), (cx - 88, 395)], fill=(58, 62, 74, 255), width=5)
            d.line([(cx + 128, isl_top), (cx + 128, 395), (cx + 88, 395)], fill=(44, 48, 58, 255), width=5)
            draw_carved_tombstone(img, cx, 148, isl_top + 6, 108, cross_glow_cyan=True)
            # Small golden antler/twig ornament at tombstone base
            d = ImageDraw.Draw(img)
            d.line([(cx - 48, isl_top - 4), (cx - 72, isl_top - 42)], fill=(198, 156, 86, 240), width=5)
            d.line([(cx + 48, isl_top - 4), (cx + 72, isl_top - 42)], fill=(178, 136, 72, 240), width=5)

        # Hanging blue soul lanterns suspended from island corners!
        draw_soul_lantern(img, cx - isl_w * 0.88, isl_top + 65, scale=1.15)
        draw_soul_lantern(img, cx + isl_w * 0.88, isl_top + 65, scale=1.15)
        if is_yard:
            draw_soul_lantern(img, cx, isl_bot - 40, scale=1.0)
        return add_soft_outline(img, (12, 12, 18, 225), radius=3)

    # 3010 key_to_the_underworld: Ornate octagonal gothic magic-circle ring + floating 3D coffin + lanterns + key bit!
    img = draw_standard_hilt(img, cx, 710, grip_w=34, grip_h=195, grip_col=(76, 54, 42), wrap_col=(52, 36, 28), pommel_col=(196, 146, 78), pommel_r=24)
    d = ImageDraw.Draw(img)
    # Heavy notched underworld key shaft & bit below the arcane ring
    d.rectangle([cx - 24, 535, cx + 24, 715], fill=(64, 72, 88, 255))
    d.rectangle([cx - 24, 535, cx, 715], fill=(96, 108, 128, 255))
    # Notched key teeth extending right
    d.polygon([(cx + 22, 615), (cx + 122, 615), (cx + 122, 678), (cx + 84, 678), (cx + 84, 650), (cx + 58, 650), (cx + 58, 682), (cx + 22, 682)], fill=(72, 78, 92, 255))
    d.line([(cx + 22, 615), (cx + 122, 615)], fill=(138, 152, 174, 220), width=4)
    # Cyan arcane energy conduit inside key shaft
    draw_glow(img, lambda g_: g_.line([(cx - 4, 535), (cx - 4, 695)], fill=(70, 225, 255, 175), width=14), blur=10)
    d = ImageDraw.Draw(img)
    d.line([(cx - 4, 535), (cx - 4, 695)], fill=(142, 248, 255, 255), width=6)

    # Ornate octagonal gothic arcane ring / magic circle frame!
    rcy = 352.0
    r_out = 186.0
    r_in = 136.0
    # Outer cyan arcane magic circle glow
    draw_glow(img, lambda g_: g_.ellipse([cx - r_in - 16, rcy - r_in - 16, cx + r_in + 16, rcy + r_in + 16], outline=(70, 228, 255, 190), width=20), blur=14)
    d = ImageDraw.Draw(img)
    # Sculpted octagonal stone/iron outer ring
    oct_out = [(cx + r_out * math.cos(math.radians(a + 22.5)), rcy + r_out * math.sin(math.radians(a + 22.5))) for a in range(0, 360, 45)]
    oct_in = [(cx + r_in * math.cos(math.radians(a + 22.5)), rcy + r_in * math.sin(math.radians(a + 22.5))) for a in range(0, 360, 45)]
    # Draw ring by filling outer then punching inner transparently via mask
    ring = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring)
    rd.polygon(oct_out, fill=(76, 84, 98, 255))
    # Bright left half + warm gold specular facet on right
    rd.polygon([oct_out[2], oct_out[3], oct_out[4], oct_out[5], (cx, rcy)], fill=(116, 126, 144, 255))
    rd.polygon([oct_out[6], oct_out[7], oct_out[0], (cx, rcy)], fill=(214, 178, 118, 255))
    # Punch inner hole
    mask = Image.new("L", (W, H), 255)
    ImageDraw.Draw(mask).polygon(oct_in, fill=0)
    ring_a = np.minimum(np.array(ring.split()[3]), np.array(mask))
    ring.putalpha(Image.fromarray(ring_a, "L"))
    img.alpha_composite(ring)

    # Inner glowing cyan & gold magic circle rings
    d = ImageDraw.Draw(img)
    d.ellipse([cx - r_in + 8, rcy - r_in + 8, cx + r_in - 8, rcy + r_in - 8], outline=(95, 238, 255, 235), width=6)
    d.ellipse([cx - r_in + 26, rcy - r_in + 26, cx + r_in - 26, rcy + r_in - 26], outline=(228, 186, 102, 210), width=4)
    # Floating dark 3D coffin relic suspended in the center of the magic circle!
    cof = [(cx - 32, rcy - 68), (cx + 32, rcy - 68), (cx + 58, rcy - 18), (cx + 36, rcy + 72), (cx - 36, rcy + 72), (cx - 58, rcy - 18)]
    d.polygon(cof, fill=(68, 52, 42, 255))
    d.polygon([(cx - 32, rcy - 68), (cx, rcy - 68), (cx, rcy + 72), (cx - 36, rcy + 72), (cx - 58, rcy - 18)], fill=(104, 80, 62, 255))
    d.line([(cx - 48, rcy - 18), (cx + 48, rcy - 18)], fill=(192, 152, 92, 240), width=6)
    d.line([(cx - 40, rcy + 28), (cx + 40, rcy + 28)], fill=(192, 152, 92, 240), width=6)

    # Two hanging blue soul lanterns dangling from chains on left & right!
    d.line([(cx - r_out + 8, rcy + 40), (cx - r_out - 28, rcy + 140)], fill=(96, 104, 118, 255), width=4)
    d.line([(cx + r_out - 8, rcy + 40), (cx + r_out + 28, rcy + 140)], fill=(96, 104, 118, 255), width=4)
    draw_soul_lantern(img, cx - r_out - 28, rcy + 162, scale=1.25)
    draw_soul_lantern(img, cx + r_out + 28, rcy + 162, scale=1.25)
    return add_soft_outline(img, (12, 14, 20, 225), radius=3)


# ============================================================================
# 5. BONUS SILHOUETTE FIXES (Dragonfang 43 & 27, Runeblade 29-31)
# ============================================================================

def paint_young_dragons_jaw() -> Image.Image:
    """Curved bone dragon jawblade with dark iron bands & serrated fangs (sheet_B 43)."""
    cx = W * 0.5
    arr = np.zeros((H, W, 4), dtype=np.float32)
    # Curved thick bone jaw sweeping upward and slightly right
    jaw = [
        (cx - 26, 730, 56), (cx + 18, 595, 58), (cx + 52, 445, 50),
        (cx + 68, 295, 38), (cx + 64, 165, 22), (cx + 48, 72, 6),
    ]
    draw_3d_tube_stroke(arr, jaw, (214, 186, 142), (248, 232, 198), (132, 104, 72))
    # Jagged white-ivory fangs pointing left along inner curve!
    fangs = [
        [(cx - 22, 650, 14), (cx - 88, 608, 3)],
        [(cx - 8, 565, 16), (cx - 92, 518, 3)],
        [(cx + 12, 475, 15), (cx - 76, 428, 3)],
        [(cx + 28, 385, 14), (cx - 54, 342, 3)],
        [(cx + 38, 295, 12), (cx - 32, 260, 3)],
        [(cx + 44, 215, 10), (cx - 12, 188, 2.5)],
    ]
    for f in fangs:
        draw_3d_tube_stroke(arr, f, (238, 226, 196), (255, 250, 236), (168, 146, 114))
    img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    # Dark iron strap bands around the jawbone
    d = ImageDraw.Draw(img)
    d.line([(cx - 48, 675), (cx + 44, 735)], fill=(42, 44, 52, 255), width=22)
    d.line([(cx + 6, 468), (cx + 104, 488)], fill=(42, 44, 52, 255), width=18)
    hilt = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hilt = draw_standard_hilt(hilt, cx - 22, 745, grip_w=38, grip_h=175, grip_col=(88, 56, 38), wrap_col=(58, 36, 24), pommel_col=(104, 108, 118), pommel_r=26)
    hilt.alpha_composite(img)
    return add_soft_outline(hilt, (18, 14, 12, 225), radius=3)


def paint_gram_fafnir() -> Image.Image:
    """Gram: Fafnir's Curse — spiked obsidian-crimson greatsword with skeletal dragon-wing guard (sheet_B 27)."""
    cx = W * 0.5
    arr = np.zeros((H, W, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    tip_y, guard_y = 75.0, 740.0
    v = np.clip((yy - tip_y) / (guard_y - tip_y), 0.0, 1.0)
    hw = np.where(v < 0.35, 86.0 * np.power(v / 0.35, 0.72), 86.0 - 12.0 * ((v - 0.35) / 0.65))
    in_b = (yy >= tip_y) & (yy <= guard_y) & (np.abs(xx - cx) <= hw)
    u = np.where(hw > 1, (xx - cx) / np.maximum(hw, 1), 0.0)
    # Dark obsidian faceted blade with glowing crimson-magenta core!
    core = np.exp(-((u) / 0.28) ** 2) * np.clip((v - 0.08) * 5.0, 0, 1) * np.clip((0.95 - v) * 6.0, 0, 1)
    obs_l = np.where(u < 0, 0.85, 0.45)
    arr[in_b, 0] = np.clip(obs_l[in_b] * 56 + core[in_b] * 218, 0, 255)
    arr[in_b, 1] = np.clip(obs_l[in_b] * 48 + core[in_b] * 28, 0, 255)
    arr[in_b, 2] = np.clip(obs_l[in_b] * 68 + core[in_b] * 112, 0, 255)
    arr[in_b, 3] = 255.0

    # Bone dragon-scale spikes lining both edges of the obsidian blade!
    for sy in range(180, 680, 78):
        for side in (-1, 1):
            shw = 84.0 if sy > 300 else 68.0
            draw_3d_tube_stroke(arr, [(cx + side * (shw - 14), sy + 20, 18), (cx + side * (shw + 34), sy - 16, 4)], (218, 178, 126), (250, 224, 182), (124, 88, 56))
    # Sweeping skeletal dragon-wing bone crossguard!
    for side in (-1, 1):
        draw_3d_tube_stroke(arr, [
            (cx, 745, 28), (cx + side * 88, 690, 22), (cx + side * 175, 725, 16), (cx + side * 216, 815, 6),
        ], (216, 182, 134), (248, 226, 186), (128, 96, 64))
        for wx, wy in [(120, 780), (162, 810)]:
            draw_3d_tube_stroke(arr, [(cx + side * (wx - 15), 710, 10), (cx + side * wx, wy, 3)], (188, 152, 108), (234, 206, 162), (104, 76, 52))
    img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    draw_glow(img, lambda g_: g_.ellipse([cx - 32, 180, cx + 32, 680], fill=(235, 35, 110, 95)), blur=18)
    hilt = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hilt = draw_standard_hilt(hilt, cx, 755, grip_w=36, grip_h=175, grip_col=(156, 124, 86), wrap_col=(96, 72, 48), pommel_col=(204, 168, 118), pommel_r=24)
    hilt.alpha_composite(img)
    return add_soft_outline(hilt, (16, 10, 16, 225), radius=3)


def paint_runeblade_high(tier: int) -> Image.Image:
    """Paint Runeblade tiers 29, 30, 31 (broad split-crystal cyan blade + orbiting golden arcane rings, sheet_C)."""
    cx = W * 0.5
    idx = tier - 29  # 0, 1, 2
    arr = np.zeros((H, W, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    tip_y, guard_y = 74.0, 745.0
    v = np.clip((yy - tip_y) / (guard_y - tip_y), 0.0, 1.0)
    max_hw = [92.0, 106.0, 118.0][idx]
    hw = np.where(v < 0.45, max_hw * np.power(v / 0.45, 0.72), max_hw * (1.0 - 0.36 * ((v - 0.45) / 0.55)))
    # Split-crystal hollow gap in center with floating glowing cyan crystal core!
    in_outer = (yy >= tip_y) & (yy <= guard_y) & (np.abs(xx - cx) <= hw)
    in_gap = (yy >= 195) & (yy <= 665) & (np.abs(xx - cx) <= hw * 0.44)
    in_core = (yy >= 225) & (yy <= 625) & (np.abs(xx - cx) <= 22.0 * np.sin(np.clip((yy - 225) / 400.0, 0, 1) * math.pi))
    in_shell = in_outer & (~in_gap)

    u = np.where(hw > 1, (xx - cx) / np.maximum(hw, 1), 0.0)
    sh_l = np.where(u < 0, 1.02, 0.68)
    # Faceted icy blue-silver crystal shell
    arr[in_shell, 0] = (sh_l[in_shell] * 146).clip(0, 255)
    arr[in_shell, 1] = (sh_l[in_shell] * 212).clip(0, 255)
    arr[in_shell, 2] = (sh_l[in_shell] * 252).clip(0, 255)
    arr[in_shell, 3] = 255.0
    # Dark arcane void in gap
    arr[in_gap, 0] = 24.0
    arr[in_gap, 1] = 32.0
    arr[in_gap, 2] = 52.0
    arr[in_gap, 3] = 220.0
    # Luminous cyan-white crystal core
    arr[in_core, 0] = 175.0
    arr[in_core, 1] = 250.0
    arr[in_core, 2] = 255.0
    arr[in_core, 3] = 255.0

    img = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")
    draw_glow(img, lambda g_: g_.ellipse([cx - 60, 210, cx + 60, 640], fill=(75, 225, 255, 130)), blur=22)

    # Orbiting golden arcane rings (1, 2, or 3 tilted ellipses!)
    d = ImageDraw.Draw(img)
    ring_ys = [[465], [360, 520], [295, 445, 585]][idx]
    for ry in ring_ys:
        rw = max_hw + 32 + idx * 10
        rh = 44 + idx * 6
        d.arc([cx - rw, ry - rh, cx + rw, ry + rh], 0, 360, fill=(224, 172, 74, 245), width=10)
        d.arc([cx - rw + 4, ry - rh + 4, cx + rw - 4, ry + rh - 4], 180, 360, fill=(255, 232, 152, 230), width=4)
        # Cyan rune dots on ring
        for ang in (20, 160, 200, 340):
            rx = cx + rw * math.cos(math.radians(ang))
            ry_p = ry + rh * math.sin(math.radians(ang))
            d.ellipse([rx - 7, ry_p - 7, rx + 7, ry_p + 7], fill=(110, 245, 255, 255))

    # Golden stepped arcane crossguard + purple/cyan jewel
    gy = 755
    d.polygon([(cx - 115, gy - 18), (cx + 115, gy - 18), (cx + 96, gy + 28), (cx - 96, gy + 28)], fill=(198, 142, 66, 255))
    d.polygon([(cx - 115, gy - 18), (cx, gy - 18), (cx, gy + 28), (cx - 96, gy + 28)], fill=(238, 186, 98, 255))
    gem_c = (182, 92, 255, 255) if idx >= 1 else (96, 242, 255, 255)
    d.polygon([(cx, gy - 26), (cx + 22, gy + 4), (cx, gy + 34), (cx - 22, gy + 4)], fill=gem_c)

    hilt = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hilt = draw_standard_hilt(hilt, cx, gy + 24, grip_w=34, grip_h=145, grip_col=(92, 62, 42), wrap_col=(62, 40, 26), pommel_col=(224, 174, 82), pommel_r=22)
    hilt.alpha_composite(img)
    return add_soft_outline(hilt, (14, 16, 26, 225), radius=3)


# ============================================================================
# MAIN PIPELINE
# ============================================================================

def main():
    ensure_backup()

    # 1. Coral Altar Blade & Rainbow
    coral, coral_lum = paint_coral_altar_blade()
    save_all(coral, "coral_altar_blade")
    coral_rb = paint_coral_altar_rainbow(coral, coral_lum)
    save_all(coral_rb, "coral_altar_blade_rainbow")
    custom_done = {"coral_altar_blade", "coral_altar_blade_rainbow"}

    # 2. Holy family (all 6 tiers)
    holy_ids = [
        ("lightbound_silver_sword", 1),
        ("blessed_blade", 2),
        ("dawnblade", 3),
        ("blade_of_the_worthy_king", 4),
        ("sword_of_the_promised_dawn", 5),
        ("excalibur", 6),
    ]
    for fid, t in holy_ids:
        save_all(paint_holy_tier(t), fid)
        custom_done.add(fid)

    # 3. WorldTree family (all 11 tiers)
    wt_ids = [
        ("fallen_branch", 100),
        ("surprisingly_sturdy_branch", 101),
        ("club_that_refuses_to_break", 102),
        ("late_blooming_club", 103),
        ("seed_begins_to_stir", 104),
        ("this_used_to_be_a_branch", 105),
        ("forest_in_a_bud", 106),
        ("thousand_year_old_tree", 107),
        ("tree_of_the_wellspring", 108),
        ("tree_that_holds_the_world", 109),
        ("yggdrasil", 110),
    ]
    for fid, t in wt_ids:
        save_all(paint_worldtree(t), fid)
        custom_done.add(fid)

    # 4. Funerary family (10 sculpted + keep v7 coffin_lid_greatsword)
    funerary_ids = [
        "rusty_coffin_nail", "shroud_wrapped_grave_knife", "gravediggers_shovel",
        "broken_tombstone_greatsword", "bell_that_wakes_the_dead", "torch_of_wandering_souls",
        "gravekeepers_scythe", "uprooted_grave", "graveyard_of_the_dead", "key_to_the_underworld",
    ]
    for fid in funerary_ids:
        save_all(paint_funerary(fid), fid)
        custom_done.add(fid)

    # 5. Bonus silhouette fixes
    save_all(paint_young_dragons_jaw(), "young_dragons_jaw")
    save_all(paint_gram_fafnir(), "gram_fafnir")
    save_all(paint_runeblade_high(29), "overcharged_blade")
    save_all(paint_runeblade_high(30), "archmages_arcane_engine")
    save_all(paint_runeblade_high(31), "reality_cracking_blade")
    custom_done.update({"young_dragons_jaw", "gram_fafnir", "overcharged_blade", "archmages_arcane_engine", "reality_cracking_blade"})

    # Preserve v7 hand-painted decent_iron_sword & coffin_lid_greatsword verbatim (synced to all 3 dirs)
    preserve = {"decent_iron_sword", "coffin_lid_greatsword"}
    for fid in preserve:
        src = os.path.join(BACKUP_DIR, f"{fid}.png")
        if os.path.exists(src):
            save_all(Image.open(src).convert("RGBA"), fid)
            custom_done.add(fid)

    # 6. Global 3D Normal-Map & Bevel Volume Upgrade on ALL remaining swords!
    matte_keywords = ("fish", "tuna", "puffer", "kelp", "cuttle", "crab", "whale", "kraken", "fang", "jaw", "maw", "hook", "guillotine", "gate")
    upgraded = 0
    for fn in sorted(os.listdir(BACKUP_DIR)):
        if not fn.endswith(".png"):
            continue
        fid = fn[:-4]
        if fid in custom_done:
            continue
        im = Image.open(os.path.join(BACKUP_DIR, fn)).convert("RGBA")
        if im.size != (W, H):
            im = im.resize((W, H), Image.Resampling.LANCZOS)
        is_matte = any(k in fid for k in matte_keywords)
        shaded = shade_3d_rgba(
            im,
            relief=18.0 if not is_matte else 15.0,
            metallic=0.22 if is_matte else 0.68,
            shininess=18.0 if is_matte else 34.0,
            spec_strength=0.24 if is_matte else 0.48,
            rim_strength=0.22 if is_matte else 0.28,
            ao_strength=0.32,
            relief_lum=0.30,
        )
        save_all(shaded, fid)
        upgraded += 1

    print(f"Done! Sculpted/preserved: {len(custom_done)}, 3D-shaded remaining: {upgraded}, total: {len(custom_done) + upgraded}")


if __name__ == "__main__":
    main()
