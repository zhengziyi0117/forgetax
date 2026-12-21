# Workshop Art Style Preset — Wiring Notes

Steam `ForgeTax` 1:1 stylized art overhaul for Unity 2022.3 URP + WeChat Mini Game (WebGL2).

## Before → After

| Area | Before (v18/v19) | After (this PR) |
|------|------------------|-----------------|
| Wall | Noisy bright red-brick photo (`brick_albedo.jpg`) | Large beveled dark charcoal stone (`Textures/Stylized/stone_block_*`) |
| Floor | Cool bright slate | Dark square tiles (`dark_floor_tile_*`) |
| Wood / metal | Warm bright wood + shiny metal photos | Dark timber + matte cast iron (`dark_timber_*`, `cast_iron_*`) |
| Arch stone | Same brick albedo | Pale grey voussoir stone (`pale_arch_stone_*`) |
| Ambient | Bright `Color(0.44, 0.37, 0.31)` | Moody charcoal via `WorkshopArtStylePreset.ApplyMoodyAmbient()` |
| Lights | Strong directional fill washes the room | Dim fill + warm station spot/point pools (`RetuneNamedLights`) |
| Furnace coals | Flat `Furnace_MouthEmbers` cube | Multi-chunk coal bed + stylized `Furnace.obj` coals submesh |
| Hammer grip | Brown leather/wood | Red-cord wrap (`Mat_HammerRedCord` + `grip_rings`) |
| Ghost | Opaque dark capsule placeholder | Hooded cloak + pack/lantern/flasks (`Models/Stylized/GhostMerchant.obj`) |
| Hero meshes | `Models/*.obj` | Prefer `Models/Stylized/*.obj` (legacy fallback) |

## Exact `WorkshopSceneBuilder.cs` call sites

1. **Ambient** (start of `BuildWorkshopScene`):
   - `WorkshopArtStylePreset.ApplyMoodyAmbient();`
2. **Texture prefixes** on every `BindPbrMaps(...)`:
   - `WorkshopArtStylePreset.ResolveTexturePrefix("brick"|"slate"|"wood"|"metal"|"pale_arch_stone")`
3. **Palette** (after `Mat_VendingSageInterior` is created):
   - `WorkshopArtStylePreset.ApplyDefaultPaletteToBuilderMaterials(...);`
4. **Furnace placeholder** (after `Furnace_MouthEmbers`):
   - `WorkshopArtStylePreset.UpgradeFurnaceCoalPlaceholder(furnacePh.transform, matFurnaceGlow);`
5. **Arched door** (optional stylized mesh attach under `NorthWall_ArchedDoor`)
6. **Model resolve** inside `TryAttachObjModel`:
   - `WorkshopArtStylePreset.ResolveModelAssetPath(objFileName)`
7. **Per-part extras** after `AssignPerPartMaterials`:
   - `WorkshopArtStylePreset.ApplyExtraPartMaterials(...)`
8. **Lights** before scene save:
   - `WorkshopArtStylePreset.RetuneNamedLights();`

## Regenerate assets

```bash
python3 tools/gen_stylized_workshop_assets.py
# force texture rebuild:
python3 tools/gen_stylized_workshop_assets.py --force-textures
```

Textures are ≤1024×1024 JPEG for the WeChat 26 MB package budget.

## Unity menu

- `ForgeTax/1. 一键生成工坊主场景` — full rebuild (uses preset)
- `ForgeTax/Art/Apply Moody Workshop Art Style Preset (Open Scene)` — retune ambient/lights/maps on an already-open scene

## Conflict-avoidance

- Does **not** rename GameObjects, collider tags, or `ForgeGameController` references.
- Lighting/material/model-path logic lives in `WorkshopArtStylePreset.cs` so gameplay-loop and VFX PRs can merge against a thin builder surface.
- Does not touch Particle VFX tuning beyond existing `AnvilSparks` object.
