#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ForgeTax.Editor
{
    /// <summary>
    /// Modular Steam ForgeTax art-style preset (stylized stone/wood/metal + moody spotlights).
    /// Invoked from <see cref="WorkshopSceneBuilder"/> so lighting/material/model path changes
    /// stay out of the giant scene builder merge surface.
    ///
    /// Wiring (exact call sites — see PR body):
    ///  1. After NewScene: WorkshopArtStylePreset.ApplyMoodyAmbient();
    ///  2. BindPbrMaps(..., WorkshopArtStylePreset.ResolveTexturePrefix("brick"), ...);
    ///  3. After creating station lights: WorkshopArtStylePreset.RetuneNamedLights();
    ///  4. TryAttachObjModel: path = WorkshopArtStylePreset.ResolveModelAssetPath(fileName);
    ///  5. After AssignPerPartMaterials: WorkshopArtStylePreset.ApplyExtraPartMaterials(inst, ...);
    ///  6. Optional: WorkshopArtStylePreset.UpgradeFurnaceCoalPlaceholder(furnacePh, matFurnaceGlow);
    /// </summary>
    public static class WorkshopArtStylePreset
    {
        public const string StylizedTexturesDir = "Assets/_Project/Textures/Stylized";
        public const string StylizedModelsDir = "Assets/_Project/Models/Stylized";
        public const string LegacyTexturesDir = "Assets/_Project/Textures";
        public const string LegacyModelsDir = "Assets/_Project/Models";

        // Dark charcoal / brown ambient matching Steam refs (ref_01..ref_06)
        // v20 dark-lighting fix: 0.11 charcoal ambient x very dark stylized maps crushed the room to RGB~5-20.
        // Warm low ambient that keeps corners moody but readable (Steam refs median luminance ~14-30).
        public static readonly Color AmbientCharcoal = new Color(0.24f, 0.19f, 0.155f);
        public static readonly Color FogCharcoal = new Color(0.04f, 0.03f, 0.028f);

        // Material base colors (darker / less washed than v18 brick photo look)
        public static readonly Color WallStone = new Color(0.62f, 0.52f, 0.44f);
        public static readonly Color FloorTile = new Color(0.50f, 0.50f, 0.54f);
        public static readonly Color CeilingStone = new Color(0.36f, 0.32f, 0.30f);
        public static readonly Color CastIron = new Color(0.66f, 0.68f, 0.72f);
        public static readonly Color HammerIron = new Color(0.58f, 0.60f, 0.64f);
        public static readonly Color RedCord = new Color(0.62f, 0.12f, 0.10f);
        public static readonly Color PaleArchStone = new Color(0.62f, 0.58f, 0.52f);
        public static readonly Color MatteIron = new Color(0.46f, 0.47f, 0.50f);
        public static readonly Color DarkTimber = new Color(0.56f, 0.40f, 0.28f);
        public static readonly Color Brass = new Color(0.86f, 0.68f, 0.28f);
        public static readonly Color BladeSteel = new Color(0.72f, 0.75f, 0.80f);
        public static readonly Color VendingBody = new Color(0.50f, 0.53f, 0.58f);
        public static readonly Color SageInterior = new Color(0.18f, 0.26f, 0.20f);
        public static readonly Color GhostCloak = new Color(0.55f, 0.68f, 0.78f);
        public static readonly Color FurnaceEmber = new Color(0.95f, 0.28f, 0.05f);
        public static readonly Color DragonEye = new Color(0.95f, 0.05f, 0.04f);

        [MenuItem("ForgeTax/Art/Apply Moody Workshop Art Style Preset (Open Scene)", false, 40)]
        public static void ApplyToOpenSceneMenu()
        {
            ApplyMoodyAmbient();
            RetuneNamedLights();
            RebindOpenSceneMaterialsToStylizedMaps();
            Debug.Log("[ForgeTax] Applied WorkshopArtStylePreset to open scene (ambient + lights + stylized maps). Re-run Build Workshop Scene for full hero mesh swap.");
        }

        /// <summary>1) Moody dark-brown/charcoal ambient — corners fall into deep shadow.</summary>
        public static void ApplyMoodyAmbient()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientCharcoal;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.fog = false;
            RenderSettings.fogColor = FogCharcoal;
            RenderSettings.fogDensity = 0.001f;
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>
        /// Map legacy BindPbrMaps prefixes (brick/slate/wood/metal) onto stylized sets
        /// under Textures/Stylized/. Falls back to legacy folder if stylized albedo missing.
        /// </summary>
        public static string ResolveTexturePrefix(string legacyPrefix)
        {
            string stylized;
            switch ((legacyPrefix ?? string.Empty).ToLowerInvariant())
            {
                case "brick":
                    stylized = "stone_block";
                    break;
                case "slate":
                    stylized = "dark_floor_tile";
                    break;
                case "wood":
                    stylized = "dark_timber";
                    break;
                case "metal":
                    stylized = "cast_iron";
                    break;
                case "carved":
                case "pale_arch":
                case "pale_arch_stone":
                    stylized = "pale_arch_stone";
                    break;
                default:
                    stylized = legacyPrefix;
                    break;
            }

            string stylizedAlbedo = StylizedTexturesDir + "/" + stylized + "_albedo.jpg";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(stylizedAlbedo) != null)
                return stylized;

            // Legacy fallback (brick_albedo.jpg etc. live in Textures/)
            return legacyPrefix;
        }

        public static string ResolveTextureAssetPath(string prefix, string suffix)
        {
            string stylized = StylizedTexturesDir + "/" + prefix + "_" + suffix;
            if (File.Exists(ToAbsolute(stylized)) || AssetDatabase.LoadAssetAtPath<Object>(stylized) != null)
                return stylized;
            return LegacyTexturesDir + "/" + prefix + "_" + suffix;
        }

        /// <summary>
        /// v20 review: keep the crisp original hero meshes (Models/*.obj: 768-tri Anvil, 3.35m stone-arch
        /// Furnace, 1304-tri VendingMachine, DragonBars, translucent-look GhostMerchant, Hammer, TributeBell).
        /// Models/Stylized/*.obj is used ONLY when no legacy mesh exists (e.g. ArchedDoor.obj).
        /// PR #2 stylized PBR textures + dramatic lighting still apply on top of the legacy geometry.
        /// </summary>
        public static string ResolveModelAssetPath(string objFileName)
        {
            string legacy = LegacyModelsDir + "/" + objFileName;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(legacy) != null || File.Exists(ToAbsolute(legacy)))
                return legacy;
            string stylized = StylizedModelsDir + "/" + objFileName;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(stylized) != null || File.Exists(ToAbsolute(stylized)))
                return stylized;
            return legacy;
        }

        private static void SetGain(Material mat, float gain)
        {
            if (mat != null && mat.HasProperty("_AlbedoGain")) mat.SetFloat("_AlbedoGain", gain);
            if (mat != null) EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// Apply Steam-matched base colors + bind stylized albedo/normal/roughness onto an existing material.
        /// </summary>
        public static void StyleMaterial(
            Material mat,
            Color baseColor,
            string texturePrefix,
            float metallic,
            float smoothness,
            Vector2 tiling,
            float bumpScale = 1.15f,
            float roughnessMapStrength = 0.55f,
            Color? emission = null)
        {
            if (mat == null) return;
            string prefix = ResolveTexturePrefix(texturePrefix);

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            if (mat.HasProperty("_AmbientFloor")) mat.SetFloat("_AmbientFloor", 0.045f);
            if (mat.HasProperty("_SpecContrast")) mat.SetFloat("_SpecContrast", metallic >= 0.25f ? 1.0f : (smoothness >= 0.09f ? 0.85f : 0.80f));

            Texture2D albedo = LoadTexture(ResolveTextureAssetPath(prefix, "albedo.jpg"), false);
            Texture2D normal = LoadTexture(ResolveTextureAssetPath(prefix, "normal.jpg"), true);
            Texture2D rough = LoadTexture(ResolveTextureAssetPath(prefix, "roughness.jpg"), false);

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                // _MainTex is not sampled by ForgeTax/WorkshopLit: keep it empty so old textures are not bundled.
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
                // _EmissionMap is not sampled either: keep it empty so legacy textures are not bundled.
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", null);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
            }
            if (rough != null && mat.HasProperty("_RoughnessMap"))
            {
                mat.SetTexture("_RoughnessMap", rough);
                if (mat.HasProperty("_RoughnessMapStrength"))
                    mat.SetFloat("_RoughnessMapStrength", roughnessMapStrength);
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            else if (mat.HasProperty("_EmissionColor"))
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// Retune known workshop lights for focused warm pools (keeps GameObject names intact).
        /// </summary>
        public static void RetuneNamedLights()
        {
            Retune("Workshop_MainFillLight", intensity: 0.78f, color: new Color(1.0f, 0.84f, 0.70f), range: 30f);
            Retune("Anvil_RimSpotLight", intensity: 10.5f, color: new Color(1f, 0.82f, 0.58f), range: 11.5f, spotAngle: 76f);
            Retune("Anvil_HeroSpotLight", intensity: 8.6f, color: new Color(1f, 0.84f, 0.62f), range: 8.5f, spotAngle: 68f);
            Retune("NorthWall_ForgeGlow", intensity: 5.2f, color: new Color(1.0f, 0.74f, 0.46f), range: 9.5f);
            Retune("RelicShelf_WarmKeyLight", intensity: 5.2f, color: new Color(1.0f, 0.84f, 0.62f), range: 7.5f);
            Retune("Sword_GlowLight", intensity: 1.1f, color: new Color(1f, 0.55f, 0.22f), range: 3.5f);
            Retune("Furnace_WarmLight", intensity: 7.8f, color: new Color(1f, 0.42f, 0.12f), range: 7.5f);
            Retune("DragonEye_RedLight", intensity: 3.2f, color: new Color(1f, 0.08f, 0.04f), range: 4.8f);
            Retune("Dragon_CounterFillLight", intensity: 4.6f, color: new Color(1.0f, 0.80f, 0.60f), range: 6.5f);
            Retune("Vending_WarmShowcaseLight", intensity: 6.0f, color: new Color(1.0f, 0.90f, 0.68f), range: 6.5f);
            Retune("Ghost_EerieLight", intensity: 2.0f, color: new Color(0.40f, 0.72f, 1f), range: 4.5f);

            // Soften any leftover directional fill so spot/point pools dominate.
            var fill = GameObject.Find("Workshop_MainFillLight");
            if (fill != null)
            {
                var light = fill.GetComponent<Light>();
                if (light != null)
                {
                    light.type = LightType.Directional;
                    light.shadows = LightShadows.None;
                    light.intensity = 0.78f;
                }
            }
        }

        /// <summary>
        /// Replace the flat Furnace_MouthEmbers half-oval/cube with multi-chunk coal spheres
        /// (placeholder only — stylized Furnace.obj also ships a coals submesh).
        /// </summary>
        public static void UpgradeFurnaceCoalPlaceholder(Transform furnacePlaceholder, Material emberMat)
        {
            if (furnacePlaceholder == null || emberMat == null) return;

            Transform old = furnacePlaceholder.Find("Furnace_MouthEmbers");
            if (old != null)
            {
                // Keep object name for any gameplay probes; hide the flat blob visual.
                var mr = old.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
                var mf = old.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = null;
            }

            // The placeholder is disabled by AssetSwapAnchor once the sculpted Furnace model is bound,
            // so parent the coal bed to the active Furnace root (same local space) — otherwise coals never render.
            Transform bedParent = furnacePlaceholder.parent != null ? furnacePlaceholder.parent : furnacePlaceholder;
            Transform existing = furnacePlaceholder.Find("Furnace_CoalBed");
            if (existing == null) existing = bedParent.Find("Furnace_CoalBed");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            GameObject bed = new GameObject("Furnace_CoalBed");
            bed.transform.SetParent(bedParent, false);
            // Legacy 3.35m stone-arch Furnace.obj: mouth opens toward local +Z (world -X), coals sit at y~0.98-1.31.
            // v20: tuck the chunk bed into the hearth basin behind the grate (grate at local z~0.40-0.44,
            // basin floor y~1.0, side walls |x|>~0.6) so nothing protrudes past the arch mouth.
            bed.transform.localPosition = new Vector3(0f, 1.02f, -0.40f);
            bed.transform.localScale = new Vector3(0.86f, 0.70f, 0.72f);

            // Deterministic chunk pile (dark + glowing mix via same emissive mat; scale variation reads as heat)
            Vector3[] offsets =
            {
                new Vector3(0.00f, 0.00f, 0.00f), new Vector3(0.12f, 0.02f, 0.08f), new Vector3(-0.10f, 0.01f, 0.10f),
                new Vector3(0.08f, 0.04f, -0.10f), new Vector3(-0.14f, 0.03f, -0.06f), new Vector3(0.18f, 0.00f, -0.02f),
                new Vector3(-0.04f, 0.06f, 0.02f), new Vector3(0.04f, 0.05f, 0.14f), new Vector3(-0.18f, 0.02f, 0.04f),
                new Vector3(0.14f, 0.03f, 0.14f), new Vector3(0.00f, 0.08f, -0.08f), new Vector3(-0.08f, 0.07f, -0.12f)
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                chunk.name = "CoalChunk_" + i;
                chunk.transform.SetParent(bed.transform, false);
                chunk.transform.localPosition = offsets[i];
                float s = 0.12f + (i % 3) * 0.025f;
                chunk.transform.localScale = new Vector3(s, s * 0.85f, s);
                Object.DestroyImmediate(chunk.GetComponent<Collider>());
                var r = chunk.GetComponent<MeshRenderer>();
                if (r != null)
                {
                    r.sharedMaterial = emberMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        /// <summary>
        /// Extra per-part material routing for stylized meshes (red cord, sage bay, pitch void, glass flasks).
        /// Call after WorkshopSceneBuilder.AssignPerPartMaterials.
        /// </summary>
        public static void ApplyExtraPartMaterials(
            GameObject modelRoot,
            string stationName,
            Material matRedCord,
            Material matSage,
            Material matPitchBlack,
            Material matGlass,
            Material matPaleArch,
            Material matDarkTimber)
        {
            if (modelRoot == null) return;
            foreach (var mr in modelRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                string part = mr.gameObject.name.ToLowerInvariant();
                Material chosen = null;
                if (part.Contains("grip_ring") || part.Contains("red_cord") || part.Contains("cord"))
                    chosen = matRedCord != null ? matRedCord : mr.sharedMaterial;
                else if (part.Contains("bay_interior") || part.Contains("sage"))
                    chosen = matSage;
                else if (part.Contains("hood_void") || part.Contains("counter_plate") || part.Contains("pitch") || part.Contains("coaster"))
                    chosen = matPitchBlack;
                else if (part.Contains("flask") || part.Contains("glass"))
                    chosen = matGlass != null ? matGlass : mr.sharedMaterial;
                else if (part.Contains("door_arch") || part.Contains("arch_stone") || part.Contains("carved"))
                    chosen = matPaleArch;
                else if (part.Contains("door_plank") || part.Contains("shelf_wood") || (part.Contains("pack") && !part.Contains("sword") && stationName == "GhostMerchant"))
                    chosen = matDarkTimber;
                // lantern / pack_sword keep materials assigned by AssignPerPartMaterials (brass / metal)

                if (chosen != null)
                    mr.sharedMaterial = chosen;
            }
        }

        /// <summary>
        /// Create / refresh the red-cord hammer grip material used by stylized Hammer.obj grip_rings.
        /// </summary>
        public static Material EnsureRedCordMaterial(string materialsDir)
        {
            string path = materialsDir + "/Mat_HammerRedCord.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("ForgeTax/WorkshopLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            bool isNew = mat == null;
            if (isNew) mat = new Material(shader);
            else if (shader != null) mat.shader = shader;

            StyleMaterial(mat, RedCord, "wood", 0.0f, 0.12f, new Vector2(2.5f, 2.5f), 1.0f, 0.35f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", RedCord);

            if (isNew) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void ApplyDefaultPaletteToBuilderMaterials(
            Material matDarkForgeStone,
            Material matFloorStone,
            Material matCeilingStone,
            Material matAnvilIron,
            Material matHammerIron,
            Material matHammerLeather,
            Material matCarvedStone,
            Material matMatteIronBar,
            Material matAltarWood,
            Material matBellBase,
            Material matBrass,
            Material matBlade,
            Material matVendingBody,
            Material matVendingGlass,
            Material matGhost,
            Material matFurnaceGlow,
            Material matDragonRed,
            Material matSageBay)
        {
            // v22 matte medieval PBR tuning: rough stone/wood zero-glare, forged iron low-gloss, aged brass balanced gain
            StyleMaterial(matDarkForgeStone, WallStone, "brick", 0.0f, 0.06f, new Vector2(2.8f, 1.6f), 1.15f, 0.35f);
            SetGain(matDarkForgeStone, 1.55f);
            if (matDarkForgeStone != null && matDarkForgeStone.HasProperty("_WallBakedLight"))
                matDarkForgeStone.SetFloat("_WallBakedLight", 1.0f);
            StyleMaterial(matFloorStone, FloorTile, "slate", 0.0f, 0.06f, new Vector2(4.0f, 4.0f), 1.1f, 0.7f);
            SetGain(matFloorStone, 1.45f);
            StyleMaterial(matCeilingStone, CeilingStone, "brick", 0.0f, 0.05f, new Vector2(2.5f, 2.5f), 1.0f, 0.6f);
            SetGain(matCeilingStone, 1.35f);
            StyleMaterial(matAnvilIron, CastIron, "metal", 0.30f, 0.18f, new Vector2(1.8f, 1.8f), 1.2f, 0.45f);
            SetGain(matAnvilIron, 2.45f);
            StyleMaterial(matHammerIron, HammerIron, "metal", 0.30f, 0.18f, new Vector2(1.8f, 1.8f), 1.2f, 0.45f);
            SetGain(matHammerIron, 2.45f);
            StyleMaterial(matHammerLeather, RedCord, "wood", 0.0f, 0.12f, new Vector2(2.0f, 2.0f), 1.0f, 0.3f);
            StyleMaterial(matCarvedStone, PaleArchStone, "pale_arch_stone", 0.0f, 0.08f, new Vector2(1.4f, 1.4f), 1.25f, 0.55f);
            SetGain(matCarvedStone, 1.15f);
            StyleMaterial(matMatteIronBar, MatteIron, "metal", 0.32f, 0.16f, new Vector2(1.6f, 1.6f), 1.1f, 0.5f);
            SetGain(matMatteIronBar, 2.0f);
            StyleMaterial(matAltarWood, DarkTimber, "wood", 0.0f, 0.10f, new Vector2(1.6f, 1.6f), 1.15f, 0.55f);
            SetGain(matAltarWood, 1.60f);
            StyleMaterial(matBellBase, MatteIron, "metal", 0.30f, 0.18f, new Vector2(1.4f, 1.4f), 1.0f, 0.45f);
            SetGain(matBellBase, 1.95f);
            // v22: aged medieval brass — drop gain from 14 -> 4.4 so brass reads warm and metallic without clipping
            StyleMaterial(matBrass, Brass, "metal", 0.60f, 0.32f, new Vector2(1.8f, 1.8f), 1.1f, 0.35f);
            SetGain(matBrass, 4.4f);
            StyleMaterial(matBlade, BladeSteel, "metal", 0.70f, 0.38f, new Vector2(1.5f, 1.5f), 1.0f, 0.25f);
            SetGain(matBlade, 1.65f);
            StyleMaterial(matVendingBody, VendingBody, "metal", 0.28f, 0.18f, new Vector2(1.8f, 1.8f), 1.1f, 0.5f);
            SetGain(matVendingBody, 2.0f);
            if (matVendingGlass != null)
            {
                if (matVendingGlass.HasProperty("_BaseColor")) matVendingGlass.SetColor("_BaseColor", new Color(0.75f, 0.68f, 0.42f));
                if (matVendingGlass.HasProperty("_EmissionColor"))
                {
                    matVendingGlass.EnableKeyword("_EMISSION");
                    matVendingGlass.SetColor("_EmissionColor", new Color(0.55f, 0.45f, 0.22f) * 0.35f);
                }
            }
            if (matGhost != null)
            {
                Shader ghostShader = Shader.Find("ForgeTax/GhostTranslucent");
                if (ghostShader != null && matGhost.shader != ghostShader) matGhost.shader = ghostShader;
                matGhost.renderQueue = 3000;
                if (matGhost.HasProperty("_BaseColor")) matGhost.SetColor("_BaseColor", new Color(0.42f, 0.68f, 0.84f, 0.20f));
                if (matGhost.HasProperty("_RimColor")) matGhost.SetColor("_RimColor", new Color(0.55f, 0.85f, 1.0f, 1f));
                EditorUtility.SetDirty(matGhost);
            }
            if (matFurnaceGlow != null)
            {
                // v20: deep ember orange-red charcoal with charred gaps (CoalGlow), not flat blown-out yellow.
                Shader coalShader = Shader.Find("ForgeTax/CoalGlow");
                if (coalShader != null && matFurnaceGlow.shader != coalShader) matFurnaceGlow.shader = coalShader;
                if (matFurnaceGlow.HasProperty("_BaseColor")) matFurnaceGlow.SetColor("_BaseColor", new Color(0.10f, 0.025f, 0.008f, 1f));
                if (matFurnaceGlow.HasProperty("_EmissionColor")) matFurnaceGlow.SetColor("_EmissionColor", new Color(1f, 0.15f, 0.02f, 1f));
                if (matFurnaceGlow.HasProperty("_EmissionStrength")) matFurnaceGlow.SetFloat("_EmissionStrength", 1.5f);
                if (matFurnaceGlow.HasProperty("_CoreBoost")) matFurnaceGlow.SetFloat("_CoreBoost", 0.6f);
                EditorUtility.SetDirty(matFurnaceGlow);
            }
            if (matDragonRed != null)
            {
                if (matDragonRed.HasProperty("_BaseColor")) matDragonRed.SetColor("_BaseColor", DragonEye);
                if (matDragonRed.HasProperty("_EmissionColor"))
                {
                    matDragonRed.EnableKeyword("_EMISSION");
                    matDragonRed.SetColor("_EmissionColor", new Color(1f, 0.06f, 0.03f) * 3.5f);
                }
            }
            if (matSageBay != null)
            {
                StyleMaterial(matSageBay, SageInterior, "slate", 0.02f, 0.18f, new Vector2(1.5f, 1.5f), 0.8f, 0.4f,
                    new Color(0.10f, 0.16f, 0.12f) * 0.45f);
            }
        }

        private static void RebindOpenSceneMaterialsToStylizedMaps()
        {
            string[] names =
            {
                "Mat_DarkForgeStone", "Mat_FloorForgeStone", "Mat_CeilingForgeStone",
                "Mat_AnvilCastIron", "Mat_HammerCastIron", "Mat_HammerLeather",
                "Mat_CarvedGrayStone", "Mat_MatteForgedIron", "Mat_AltarDarkWood",
                "Mat_VendingIndustrial", "Mat_VendingSageInterior"
            };
            foreach (string n in names)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/" + n + ".mat");
                if (mat == null) continue;
                // Best-effort remap by name
                if (n.Contains("Floor")) StyleMaterial(mat, FloorTile, "slate", 0.0f, 0.06f, new Vector2(4f, 4f));
                else if (n.Contains("Carved")) StyleMaterial(mat, PaleArchStone, "pale_arch_stone", 0.0f, 0.08f, new Vector2(1.4f, 1.4f));
                else if (n.Contains("Altar") || n.Contains("Leather")) StyleMaterial(mat, n.Contains("Leather") ? RedCord : DarkTimber, "wood", 0.0f, 0.10f, new Vector2(1.6f, 1.6f));
                else if (n.Contains("Anvil") || n.Contains("HammerCast") || n.Contains("Matte") || n.Contains("VendingIndustrial"))
                    StyleMaterial(mat, CastIron, "metal", 0.30f, 0.18f, new Vector2(1.8f, 1.8f));
                else if (n.Contains("Sage")) StyleMaterial(mat, SageInterior, "slate", 0.0f, 0.08f, new Vector2(1.5f, 1.5f));
                else StyleMaterial(mat, WallStone, "brick", 0.0f, 0.06f, new Vector2(2.8f, 1.6f));
            }
            AssetDatabase.SaveAssets();
        }

        private static void Retune(string name, float intensity, Color color, float range, float spotAngle = -1f)
        {
            var go = GameObject.Find(name);
            if (go == null) return;
            var light = go.GetComponent<Light>();
            if (light == null) return;
            light.intensity = intensity;
            light.color = color;
            if (light.type != LightType.Directional)
                light.range = range;
            if (spotAngle > 0f && light.type == LightType.Spot)
            {
                light.spotAngle = spotAngle;
                light.innerSpotAngle = spotAngle * 0.55f;
            }
        }

        private static Texture2D LoadTexture(string assetPath, bool isNormalMap)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (isNormalMap && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                if (importer.maxTextureSize > 1024)
                {
                    importer.maxTextureSize = 1024;
                    dirty = true;
                }
                if (dirty) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static string ToAbsolute(string assetPath)
        {
            if (assetPath.StartsWith("Assets/"))
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
            return assetPath;
        }
    }
}
#endif
