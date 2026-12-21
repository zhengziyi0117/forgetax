#!/usr/bin/env python3
"""
Reproducible ForgeTax stylized workshop asset generator.

Generates:
  - PBR texture sets under unity-project/Assets/_Project/Textures/Stylized/
  - Hero .obj meshes under unity-project/Assets/_Project/Models/Stylized/

Run from repo root:
  python3 tools/gen_stylized_workshop_assets.py
"""

from __future__ import annotations

import hashlib
import math
import os
import random
from dataclasses import dataclass, field
from typing import List, Optional, Sequence, Tuple

try:
    from PIL import Image
except ImportError:  # pragma: no cover
    Image = None

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX_OUT = os.path.join(ROOT, "unity-project/Assets/_Project/Textures/Stylized")
MDL_OUT = os.path.join(ROOT, "unity-project/Assets/_Project/Models/Stylized")
SIZE = 1024

Vec3 = Tuple[float, float, float]
Vec2 = Tuple[float, float]


def guid_for(name: str) -> str:
    return hashlib.md5(("ForgeTaxStylized:" + name).encode()).hexdigest()


def write_folder_meta(folder: str, name: str) -> None:
    meta_path = folder.rstrip("/") + ".meta"
    # Unity expects SiblingFolder.meta next to the folder directory
    parent = os.path.dirname(folder)
    base = os.path.basename(folder)
    meta_path = os.path.join(parent, base + ".meta")
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(
            f"""fileFormatVersion: 2
guid: {guid_for(name)}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
        )


def write_texture_meta(path: str, guid: str, is_normal: bool = False, is_linear: bool = False) -> None:
    srgb = 0 if (is_normal or is_linear) else 1
    tex_type = 1 if is_normal else 0
    with open(path + ".meta", "w", encoding="utf-8") as f:
        f.write(
            f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: {srgb}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: {tex_type}
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 3
    buildTarget: WebGL
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
        )


def write_model_meta(path: str, guid: str) -> None:
    with open(path + ".meta", "w", encoding="utf-8") as f:
        f.write(
            f"""fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 22200
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    rigImportErrors: 
    rigImportWarnings: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 1
    importLights: 1
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 0
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
        )


# -------------------- Texture generation (optional re-run) --------------------


def _value_noise(w, h, scale, seed):
    rng = random.Random(seed)
    gw, gh = max(2, w // scale), max(2, h // scale)
    grid = [[rng.random() for _ in range(gw + 2)] for _ in range(gh + 2)]
    out = Image.new("L", (w, h))
    px = out.load()
    for y in range(h):
        gy = y / scale
        y0 = int(gy)
        fy = gy - y0
        fy = fy * fy * (3 - 2 * fy)
        for x in range(w):
            gx = x / scale
            x0 = int(gx)
            fx = gx - x0
            fx = fx * fx * (3 - 2 * fx)
            v00 = grid[y0 % (gh + 1)][x0 % (gw + 1)]
            v10 = grid[y0 % (gh + 1)][(x0 + 1) % (gw + 1)]
            v01 = grid[(y0 + 1) % (gh + 1)][x0 % (gw + 1)]
            v11 = grid[(y0 + 1) % (gh + 1)][(x0 + 1) % (gw + 1)]
            v0 = v00 * (1 - fx) + v10 * fx
            v1 = v01 * (1 - fx) + v11 * fx
            px[x, y] = int((v0 * (1 - fy) + v1 * fy) * 255)
    return out


def _fbm(w, h, octaves, base, seed):
    amp = 1.0
    total = 0.0
    layers = []
    for i in range(octaves):
        layers.append((_value_noise(w, h, max(2, base >> i), seed + i * 97), amp))
        total += amp
        amp *= 0.5
    acc = Image.new("L", (w, h), 0)
    apx = acc.load()
    for y in range(h):
        for x in range(w):
            v = 0.0
            for layer, a in layers:
                v += layer.getpixel((x, y)) * a
            apx[x, y] = int(v / total)
    return acc


def _height_to_normal(height_img, strength=4.0):
    w, h = height_img.size
    hp = height_img.load()
    out = Image.new("RGB", (w, h))
    op = out.load()
    for y in range(h):
        for x in range(w):
            l = hp[(x - 1) % w, y] / 255.0
            r = hp[(x + 1) % w, y] / 255.0
            d = hp[x, (y - 1) % h] / 255.0
            u = hp[x, (y + 1) % h] / 255.0
            dx = (l - r) * strength
            dy = (d - u) * strength
            dz = 1.0
            inv = 1.0 / math.sqrt(dx * dx + dy * dy + dz * dz)
            nx, ny, nz = dx * inv, dy * inv, dz * inv
            op[x, y] = (
                int((nx * 0.5 + 0.5) * 255),
                int((ny * 0.5 + 0.5) * 255),
                int((nz * 0.5 + 0.5) * 255),
            )
    return out


def _clamp01(x: float) -> float:
    return max(0.0, min(1.0, x))


def _save_tex_set(prefix, albedo, height, roughness_base=0.72, normal_strength=3.2):
    albedo_path = os.path.join(TEX_OUT, f"{prefix}_albedo.jpg")
    normal_path = os.path.join(TEX_OUT, f"{prefix}_normal.jpg")
    rough_path = os.path.join(TEX_OUT, f"{prefix}_roughness.jpg")
    albedo.save(albedo_path, quality=88, optimize=True)
    normal = _height_to_normal(height, normal_strength)
    normal.save(normal_path, quality=90, optimize=True)
    w, h = height.size
    rp = Image.new("L", (w, h))
    rpp = rp.load()
    hp = height.load()
    for y in range(h):
        for x in range(w):
            t = 1.0 - hp[x, y] / 255.0
            rpp[x, y] = int(_clamp01(roughness_base + t * 0.18) * 255)
    rp.save(rough_path, quality=85, optimize=True)
    write_texture_meta(albedo_path, guid_for(prefix + "_albedo"), False, False)
    write_texture_meta(normal_path, guid_for(prefix + "_normal"), True, True)
    write_texture_meta(rough_path, guid_for(prefix + "_roughness"), False, True)


def generate_textures_if_needed(force: bool = False) -> None:
    if Image is None:
        print("Pillow missing; skip texture regen")
        return
    os.makedirs(TEX_OUT, exist_ok=True)
    write_folder_meta(TEX_OUT, "Textures/Stylized")
    marker = os.path.join(TEX_OUT, "stone_block_albedo.jpg")
    if os.path.exists(marker) and not force:
        print("textures already present; skip (pass --force-textures to regenerate)")
        return
    # stone_block
    w = h = SIZE
    cols, rows = 4, 3
    bw, bh = w // cols, h // rows
    groove, bevel = 18, 28
    albedo = Image.new("RGB", (w, h))
    height = Image.new("L", (w, h), 0)
    ap, hp = albedo.load(), height.load()
    rng = random.Random(42)
    noise = _fbm(w, h, 4, 64, 7)
    npx = noise.load()
    for by in range(rows):
        for bx in range(cols):
            tone = rng.uniform(-0.04, 0.05)
            base = (0.22 + tone, 0.16 + tone * 0.8, 0.13 + tone * 0.6)
            x0, y0 = bx * bw, by * bh
            for y in range(y0, y0 + bh):
                for x in range(x0, x0 + bw):
                    lx, ly = x - x0, y - y0
                    de = min(lx, ly, bw - 1 - lx, bh - 1 - ly)
                    if de < groove:
                        t = de / groove
                        shade = 0.06 + 0.04 * t
                        ap[x, y] = (int(shade * 255), int(shade * 0.85 * 255), int(shade * 0.75 * 255))
                        hp[x, y] = int(20 + 40 * t)
                    else:
                        b = min(1.0, (de - groove) / bevel)
                        n = npx[x, y] / 255.0
                        c = (
                            _clamp01(base[0] + (b - 0.5) * 0.06 + (n - 0.5) * 0.03),
                            _clamp01(base[1] + (b - 0.5) * 0.05 + (n - 0.5) * 0.025),
                            _clamp01(base[2] + (b - 0.5) * 0.04 + (n - 0.5) * 0.02),
                        )
                        ap[x, y] = (int(c[0] * 255), int(c[1] * 255), int(c[2] * 255))
                        hp[x, y] = int(140 + b * 90 + (n - 0.5) * 18)
    _save_tex_set("stone_block", albedo, height, 0.78, 4.5)
    print("generated stylized textures")


# -------------------- Mesh builder --------------------


@dataclass
class MeshPart:
    name: str
    material: str
    positions: List[Vec3] = field(default_factory=list)
    normals: List[Vec3] = field(default_factory=list)
    uvs: List[Vec2] = field(default_factory=list)
    faces: List[Tuple[int, int, int]] = field(default_factory=list)  # local vertex indices


class ObjBuilder:
    def __init__(self, title: str):
        self.title = title
        self.parts: List[MeshPart] = []

    def part(self, name: str, material: str) -> MeshPart:
        p = MeshPart(name=name, material=material)
        self.parts.append(p)
        return p

    def add_box(self, part: MeshPart, center: Vec3, size: Vec3, uv_scale: float = 1.0) -> None:
        cx, cy, cz = center
        sx, sy, sz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        # 6 faces, unique verts for hard edges / UVs
        faces_def = [
            # +Z
            ([(cx - sx, cy - sy, cz + sz), (cx + sx, cy - sy, cz + sz), (cx + sx, cy + sy, cz + sz), (cx - sx, cy + sy, cz + sz)], (0, 0, 1)),
            # -Z
            ([(cx + sx, cy - sy, cz - sz), (cx - sx, cy - sy, cz - sz), (cx - sx, cy + sy, cz - sz), (cx + sx, cy + sy, cz - sz)], (0, 0, -1)),
            # +X
            ([(cx + sx, cy - sy, cz + sz), (cx + sx, cy - sy, cz - sz), (cx + sx, cy + sy, cz - sz), (cx + sx, cy + sy, cz + sz)], (1, 0, 0)),
            # -X
            ([(cx - sx, cy - sy, cz - sz), (cx - sx, cy - sy, cz + sz), (cx - sx, cy + sy, cz + sz), (cx - sx, cy + sy, cz - sz)], (-1, 0, 0)),
            # +Y
            ([(cx - sx, cy + sy, cz + sz), (cx + sx, cy + sy, cz + sz), (cx + sx, cy + sy, cz - sz), (cx - sx, cy + sy, cz - sz)], (0, 1, 0)),
            # -Y
            ([(cx - sx, cy - sy, cz - sz), (cx + sx, cy - sy, cz - sz), (cx + sx, cy - sy, cz + sz), (cx - sx, cy - sy, cz + sz)], (0, -1, 0)),
        ]
        for verts, nrm in faces_def:
            base = len(part.positions)
            uvs = [(0, 0), (uv_scale, 0), (uv_scale, uv_scale), (0, uv_scale)]
            for i, v in enumerate(verts):
                part.positions.append(v)
                part.normals.append(nrm)
                part.uvs.append(uvs[i])
            part.faces.append((base, base + 1, base + 2))
            part.faces.append((base, base + 2, base + 3))

    def add_cylinder(
        self,
        part: MeshPart,
        center: Vec3,
        radius: float,
        height: float,
        segments: int = 12,
        axis: str = "y",
        uv_v_scale: float = 1.0,
    ) -> None:
        cx, cy, cz = center
        rings = []
        for i in range(segments):
            a = (i / segments) * math.tau
            c, s = math.cos(a), math.sin(a)
            if axis == "y":
                p0 = (cx + c * radius, cy - height * 0.5, cz + s * radius)
                p1 = (cx + c * radius, cy + height * 0.5, cz + s * radius)
                n = (c, 0.0, s)
            elif axis == "x":
                p0 = (cx - height * 0.5, cy + c * radius, cz + s * radius)
                p1 = (cx + height * 0.5, cy + c * radius, cz + s * radius)
                n = (0.0, c, s)
            else:
                p0 = (cx + c * radius, cy + s * radius, cz - height * 0.5)
                p1 = (cx + c * radius, cy + s * radius, cz + height * 0.5)
                n = (c, s, 0.0)
            rings.append((p0, p1, n, i / segments))
        for i in range(segments):
            j = (i + 1) % segments
            p0a, p1a, na, u0 = rings[i]
            p0b, p1b, nb, u1 = rings[j]
            if j == 0:
                u1 = 1.0
            base = len(part.positions)
            verts = [p0a, p0b, p1b, p1a]
            norms = [na, nb, nb, na]
            uvs = [(u0, 0.0), (u1, 0.0), (u1, uv_v_scale), (u0, uv_v_scale)]
            for k in range(4):
                part.positions.append(verts[k])
                part.normals.append(norms[k])
                part.uvs.append(uvs[k])
            part.faces.append((base, base + 1, base + 2))
            part.faces.append((base, base + 2, base + 3))

    def add_sphere(self, part: MeshPart, center: Vec3, radius: float, seg: int = 10, stack: int = 8) -> None:
        cx, cy, cz = center
        for i in range(stack):
            v0 = i / stack
            v1 = (i + 1) / stack
            phi0 = (v0 - 0.5) * math.pi
            phi1 = (v1 - 0.5) * math.pi
            for j in range(seg):
                u0 = j / seg
                u1 = (j + 1) / seg
                th0 = u0 * math.tau
                th1 = u1 * math.tau

                def sph(phi, th):
                    x = math.cos(phi) * math.cos(th)
                    y = math.sin(phi)
                    z = math.cos(phi) * math.sin(th)
                    return (cx + x * radius, cy + y * radius, cz + z * radius), (x, y, z)

                p00, n00 = sph(phi0, th0)
                p10, n10 = sph(phi0, th1)
                p11, n11 = sph(phi1, th1)
                p01, n01 = sph(phi1, th0)
                base = len(part.positions)
                for p, n, uv in (
                    (p00, n00, (u0, v0)),
                    (p10, n10, (u1, v0)),
                    (p11, n11, (u1, v1)),
                    (p01, n01, (u0, v1)),
                ):
                    part.positions.append(p)
                    part.normals.append(n)
                    part.uvs.append(uv)
                part.faces.append((base, base + 1, base + 2))
                part.faces.append((base, base + 2, base + 3))

    def add_tapered_horn(self, part: MeshPart, start: Vec3, end: Vec3, r0: float, r1: float, segments: int = 10) -> None:
        # Approximate anvil horn as frustum along X
        for i in range(segments):
            t0 = i / segments
            t1 = (i + 1) / segments
            x0 = start[0] + (end[0] - start[0]) * t0
            x1 = start[0] + (end[0] - start[0]) * t1
            y0 = start[1] + (end[1] - start[1]) * t0
            y1 = start[1] + (end[1] - start[1]) * t1
            z0 = start[2] + (end[2] - start[2]) * t0
            z1 = start[2] + (end[2] - start[2]) * t1
            rr0 = r0 + (r1 - r0) * t0
            rr1 = r0 + (r1 - r0) * t1
            ring = 10
            for j in range(ring):
                a0 = (j / ring) * math.tau
                a1 = ((j + 1) / ring) * math.tau
                c0, s0 = math.cos(a0), math.sin(a0)
                c1, s1 = math.cos(a1), math.sin(a1)
                p00 = (x0, y0 + c0 * rr0, z0 + s0 * rr0)
                p01 = (x0, y0 + c1 * rr0, z0 + s1 * rr0)
                p10 = (x1, y1 + c0 * rr1, z1 + s0 * rr1)
                p11 = (x1, y1 + c1 * rr1, z1 + s1 * rr1)
                n0 = (0.0, c0, s0)
                n1 = (0.0, c1, s1)
                base = len(part.positions)
                for p, n, uv in (
                    (p00, n0, (t0, j / ring)),
                    (p01, n1, (t0, (j + 1) / ring)),
                    (p11, n1, (t1, (j + 1) / ring)),
                    (p10, n0, (t1, j / ring)),
                ):
                    part.positions.append(p)
                    part.normals.append(n)
                    part.uvs.append(uv)
                part.faces.append((base, base + 1, base + 2))
                part.faces.append((base, base + 2, base + 3))

    def write(self, path: str) -> None:
        mats = sorted({p.material for p in self.parts})
        lines = [f"# ForgeTax Stylized Sculpted Asset: {self.title}", f"# materials: {', '.join(mats)}"]
        # global indexing
        v_off = 1
        vt_off = 1
        vn_off = 1
        for p in self.parts:
            lines.append(f"g {p.name}")
            lines.append(f"usemtl {p.material}")
            for v in p.positions:
                lines.append(f"v {v[0]:.5f} {v[1]:.5f} {v[2]:.5f}")
            for vt in p.uvs:
                lines.append(f"vt {vt[0]:.5f} {vt[1]:.5f}")
            for vn in p.normals:
                lines.append(f"vn {vn[0]:.5f} {vn[1]:.5f} {vn[2]:.5f}")
            for a, b, c in p.faces:
                # local 0-based -> global
                ia, ib, ic = a + v_off, b + v_off, c + v_off
                ta, tb, tc = a + vt_off, b + vt_off, c + vt_off
                na, nb, nc = a + vn_off, b + vn_off, c + vn_off
                lines.append(f"f {ia}/{ta}/{na} {ib}/{tb}/{nb} {ic}/{tc}/{nc}")
            n = len(p.positions)
            v_off += n
            vt_off += n
            vn_off += n
        with open(path, "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
        write_model_meta(path, guid_for("Models/Stylized/" + os.path.basename(path)))
        print(f"wrote {path} ({sum(len(p.faces) for p in self.parts)} tris)")


def build_anvil() -> None:
    o = ObjBuilder("Anvil")
    body = o.part("anvil_body", "metal")
    # foot
    o.add_box(body, (0.0, 0.08, 0.0), (0.78, 0.16, 0.46), 1.2)
    # waist / pillar
    o.add_box(body, (0.0, 0.42, 0.0), (0.42, 0.52, 0.30), 1.0)
    # top face (slightly beveled feel via stacked boxes)
    o.add_box(body, (-0.06, 0.78, 0.0), (0.92, 0.22, 0.40), 1.4)
    o.add_box(body, (-0.10, 0.92, 0.0), (0.86, 0.08, 0.36), 1.2)
    # heel block
    o.add_box(body, (-0.42, 0.86, 0.0), (0.28, 0.20, 0.42), 1.0)
    # horn pointing +X
    o.add_tapered_horn(body, (0.40, 0.86, 0.0), (0.92, 0.84, 0.0), 0.13, 0.045, 8)
    o.write(os.path.join(MDL_OUT, "Anvil.obj"))


def build_hammer() -> None:
    o = ObjBuilder("Hammer")
    head = o.part("head", "metal")
    o.add_box(head, (0.0, 0.10, 0.0), (0.34, 0.18, 0.18), 1.0)
    o.add_box(head, (-0.14, 0.10, 0.0), (0.08, 0.22, 0.20), 0.8)  # peen face
    o.add_box(head, (0.14, 0.10, 0.0), (0.08, 0.16, 0.16), 0.8)
    handle = o.part("handle", "wood")
    o.add_cylinder(handle, (0.22, -0.08, 0.0), 0.028, 0.42, 10, axis="x")
    grip = o.part("grip_rings", "brass")  # remapped to red-cord material in preset
    for i in range(7):
        x = 0.10 + i * 0.035
        o.add_cylinder(grip, (x, -0.08, 0.0), 0.034, 0.028, 10, axis="x")
    o.write(os.path.join(MDL_OUT, "Hammer.obj"))


def build_furnace() -> None:
    o = ObjBuilder("Furnace")
    hearth = o.part("hearth_base", "brick")
    o.add_box(hearth, (0.0, 0.55, 0.0), (1.55, 1.10, 1.35), 2.0)
    o.add_box(hearth, (0.0, 1.35, -0.35), (1.55, 0.55, 0.70), 1.5)
    arch = o.part("arch_stones", "carved_stone")
    # pale voussoir blocks around mouth (+Z face)
    for i, ang in enumerate([-50, -30, -10, 10, 30, 50]):
        rad = math.radians(ang)
        x = math.sin(rad) * 0.55
        y = 1.05 + math.cos(rad) * 0.42
        o.add_box(arch, (x, y, 0.62), (0.28, 0.22, 0.22), 0.8)
    o.add_box(arch, (-0.72, 0.85, 0.62), (0.22, 0.90, 0.22), 0.8)
    o.add_box(arch, (0.72, 0.85, 0.62), (0.22, 0.90, 0.22), 0.8)
    coals = o.part("coals", "ember")
    rng = random.Random(12)
    for i in range(18):
        x = rng.uniform(-0.42, 0.42)
        z = rng.uniform(0.05, 0.45)
        y = 0.72 + rng.uniform(0.0, 0.12)
        s = rng.uniform(0.10, 0.18)
        o.add_sphere(coals, (x, y, z), s * 0.55, seg=8, stack=6)
        # dark chunks mixed with glow (same material; shader emission handles heat)
    grate = o.part("grate", "metal")
    for i in range(5):
        x = -0.40 + i * 0.20
        o.add_cylinder(grate, (x, 0.78, 0.58), 0.025, 0.55, 8, axis="y")
    o.add_box(grate, (0.0, 0.55, 0.58), (0.95, 0.05, 0.08), 1.0)
    o.write(os.path.join(MDL_OUT, "Furnace.obj"))


def build_ghost() -> None:
    o = ObjBuilder("GhostMerchant")
    cloak = o.part("cloak", "ghost")
    # body capsule-ish stack
    o.add_sphere(cloak, (0.0, 1.35, 0.0), 0.28, 12, 8)  # shoulders
    o.add_cylinder(cloak, (0.0, 0.85, 0.0), 0.32, 0.95, 12, axis="y")
    # hood shell
    o.add_sphere(cloak, (0.0, 1.55, 0.05), 0.30, 12, 8)
    # folded sleeves
    o.add_cylinder(cloak, (-0.38, 1.05, 0.10), 0.10, 0.45, 8, axis="y")
    o.add_cylinder(cloak, (0.38, 1.05, 0.10), 0.10, 0.45, 8, axis="y")
    # ragged bottom flaps
    for i, x in enumerate([-0.22, 0.0, 0.22]):
        o.add_box(cloak, (x, 0.28, 0.05), (0.16, 0.35, 0.12), 0.6)
    hood_void = o.part("hood_void", "pitch")
    o.add_sphere(hood_void, (0.0, 1.50, 0.18), 0.14, 10, 7)
    pack = o.part("pack", "wood")
    o.add_box(pack, (0.0, 1.15, -0.28), (0.42, 0.55, 0.22), 1.0)
    o.add_cylinder(pack, (0.0, 1.48, -0.28), 0.16, 0.18, 10, axis="x")  # bedroll
    lantern = o.part("lantern", "brass")
    o.add_box(lantern, (0.28, 0.95, -0.15), (0.10, 0.14, 0.10), 0.5)
    o.add_cylinder(lantern, (0.28, 1.08, -0.15), 0.02, 0.10, 6, axis="y")
    flasks = o.part("flasks", "glass")
    o.add_cylinder(flasks, (-0.26, 0.95, -0.18), 0.05, 0.16, 8, axis="y")
    o.add_cylinder(flasks, (-0.16, 0.90, -0.22), 0.04, 0.12, 8, axis="y")
    sword = o.part("pack_sword", "metal")
    o.add_box(sword, (0.22, 1.20, -0.35), (0.04, 0.55, 0.04), 0.4)
    o.write(os.path.join(MDL_OUT, "GhostMerchant.obj"))


def build_vending() -> None:
    o = ObjBuilder("VendingMachine")
    chassis = o.part("chassis", "metal")
    o.add_box(chassis, (0.0, 1.35, 0.0), (2.35, 2.55, 0.70), 2.0)
    wood = o.part("slot_trim", "wood")
    o.add_box(wood, (0.0, 0.55, 0.28), (2.20, 0.85, 0.18), 1.5)
    # sword insertion slot
    o.add_box(wood, (-0.55, 0.72, 0.38), (0.55, 0.12, 0.08), 0.8)
    frames = o.part("bay_frames", "brass")
    for i, x in enumerate([-0.72, 0.0, 0.72]):
        o.add_box(frames, (x, 1.70, 0.34), (0.62, 0.78, 0.06), 1.0)
        # inner lip
        o.add_box(frames, (x, 1.70, 0.30), (0.52, 0.68, 0.04), 0.8)
    interior = o.part("bay_interior", "sage")
    for i, x in enumerate([-0.72, 0.0, 0.72]):
        o.add_box(interior, (x, 1.70, 0.18), (0.50, 0.66, 0.02), 0.6)
    counter = o.part("counter_plate", "pitch")
    o.add_box(counter, (0.35, 0.72, 0.38), (0.42, 0.22, 0.04), 0.5)
    blade = o.part("protruding_sword", "metal")
    o.add_box(blade, (-0.55, 0.72, 0.55), (0.08, 0.04, 0.42), 0.5)
    o.write(os.path.join(MDL_OUT, "VendingMachine.obj"))


def build_dragon_bars() -> None:
    o = ObjBuilder("DragonBars")
    surround = o.part("stone_surround", "carved_stone")
    o.add_box(surround, (0.0, 2.55, 0.0), (2.90, 0.38, 0.48), 1.5)  # lintel
    o.add_box(surround, (-1.35, 1.70, 0.0), (0.38, 2.10, 0.48), 1.2)
    o.add_box(surround, (1.35, 1.70, 0.0), (0.38, 2.10, 0.48), 1.2)
    o.add_box(surround, (0.0, 0.85, 0.0), (2.90, 0.22, 0.48), 1.2)
    bars = o.part("iron_bars", "metal")
    for i in range(7):
        x = -1.08 + i * 0.36
        o.add_cylinder(bars, (x, 1.72, 0.05), 0.045, 1.55, 10, axis="y")
    # crossbars
    o.add_cylinder(bars, (0.0, 2.15, 0.05), 0.035, 2.20, 10, axis="x")
    o.add_cylinder(bars, (0.0, 1.35, 0.05), 0.035, 2.20, 10, axis="x")
    # bolted posts
    for x in (-1.20, 1.20):
        o.add_box(bars, (x, 1.70, 0.12), (0.16, 1.90, 0.16), 0.8)
        for k in range(5):
            o.add_sphere(bars, (x, 1.05 + k * 0.28, 0.22), 0.04, 6, 4)
    counter = o.part("tribute_counter", "wood")
    o.add_box(counter, (0.0, 0.40, -0.55), (2.40, 0.75, 0.80), 1.5)
    o.write(os.path.join(MDL_OUT, "DragonBars.obj"))


def build_arched_door() -> None:
    o = ObjBuilder("ArchedDoor")
    door = o.part("door_planks", "wood")
    o.add_box(door, (0.0, 0.95, 0.0), (1.10, 1.85, 0.10), 1.5)
    # vertical plank seams via thin boxes
    for x in (-0.28, 0.0, 0.28):
        o.add_box(door, (x, 0.95, 0.055), (0.02, 1.80, 0.02), 0.3)
    arch = o.part("door_arch", "carved_stone")
    for i, ang in enumerate([-70, -45, -20, 0, 20, 45, 70]):
        rad = math.radians(ang)
        x = math.sin(rad) * 0.68
        y = 1.85 + math.cos(rad) * 0.35
        o.add_box(arch, (x, y, -0.02), (0.24, 0.22, 0.18), 0.7)
    for side in (-0.68, 0.68):
        for k in range(6):
            o.add_box(arch, (side, 0.35 + k * 0.28, -0.02), (0.22, 0.24, 0.18), 0.7)
    handle = o.part("door_handle", "metal")
    o.add_box(handle, (0.36, 1.00, 0.08), (0.10, 0.10, 0.04), 0.4)
    o.add_cylinder(handle, (0.36, 0.92, 0.10), 0.07, 0.03, 10, axis="z")
    o.write(os.path.join(MDL_OUT, "ArchedDoor.obj"))


def build_tribute_bell() -> None:
    o = ObjBuilder("TributeBell")
    base = o.part("base", "metal")
    o.add_cylinder(base, (0.0, 0.03, 0.0), 0.16, 0.06, 12, axis="y")
    dome = o.part("dome", "brass")
    o.add_sphere(dome, (0.0, 0.16, 0.0), 0.14, 12, 8)
    o.add_cylinder(dome, (0.0, 0.28, 0.0), 0.04, 0.08, 8, axis="y")
    plunger = o.part("plunger", "metal")
    o.add_cylinder(plunger, (0.0, 0.36, 0.0), 0.025, 0.08, 8, axis="y")
    o.write(os.path.join(MDL_OUT, "TributeBell.obj"))


def build_relic_shelf() -> None:
    o = ObjBuilder("RelicShelf")
    wood = o.part("shelf_wood", "wood")
    o.add_box(wood, (0.0, 1.30, 0.0), (2.38, 0.08, 0.56), 2.0)
    o.add_box(wood, (0.0, 0.68, 0.0), (2.38, 0.08, 0.56), 2.0)
    o.add_box(wood, (-1.08, 0.70, 0.0), (0.12, 1.40, 0.46), 1.0)
    o.add_box(wood, (1.08, 0.70, 0.0), (0.12, 1.40, 0.46), 1.0)
    pads = o.part("coasters", "pitch")
    for tier_y in (1.34, 0.72):
        for i in range(4):
            x = -0.78 + i * 0.52
            o.add_box(pads, (x, tier_y, 0.0), (0.28, 0.025, 0.28), 0.5)
    o.write(os.path.join(MDL_OUT, "RelicShelf.obj"))


def generate_meshes() -> None:
    os.makedirs(MDL_OUT, exist_ok=True)
    write_folder_meta(MDL_OUT, "Models/Stylized")
    build_anvil()
    build_hammer()
    build_furnace()
    build_ghost()
    build_vending()
    build_dragon_bars()
    build_arched_door()
    build_tribute_bell()
    build_relic_shelf()


def main() -> None:
    import sys

    force = "--force-textures" in sys.argv
    generate_textures_if_needed(force=force)
    generate_meshes()
    print("done")


if __name__ == "__main__":
    main()
