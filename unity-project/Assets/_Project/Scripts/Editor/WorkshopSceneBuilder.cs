using System.Collections.Generic;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.UI;
using ForgeTax.Workshop;

namespace ForgeTax.Editor
{
    public static class WorkshopSceneBuilder
    {
        private const string SceneDir = "Assets/_Project/Scenes";
        private const string ScenePath = "Assets/_Project/Scenes/WorkshopMain.unity";
        private const string SettingsDir = "Assets/_Project/Settings";
        private const string MaterialsDir = "Assets/_Project/Materials";
        private const string TexturesDir = "Assets/_Project/Textures";
        private const string ModelsDir = "Assets/_Project/Models";
        private const string ConfigDir = "Assets/_Project/Config";

        [MenuItem("ForgeTax/1. 一键生成工坊主场景 (Build Workshop Scene)", false, 1)]
        public static void BuildWorkshopScene()
        {
            EnsureFolder(SceneDir);
            EnsureFolder(MaterialsDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Moody Steam ForgeTax atmosphere (dark charcoal ambient + focused station spot pools).
            // Kept in WorkshopArtStylePreset to avoid merge conflicts with gameplay/VFX branches.
            WorkshopArtStylePreset.ApplyMoodyAmbient();

            Font uiFont = ForgeFontProvider.GetFont();

            // Shared URP Lit PBR materials — base create, then stylized palette/maps applied via preset
            Material matDarkForgeStone = CreateUrpMaterial("Mat_DarkForgeStone", new Color(0.68f, 0.58f, 0.50f), 0.04f, 0.20f);
            BindPbrMaps(matDarkForgeStone, WorkshopArtStylePreset.ResolveTexturePrefix("brick"), 0.04f, 0.22f, new Vector2(3.6f, 1.9f), 0.34f);

            Material matFloorStone = CreateUrpMaterial("Mat_FloorForgeStone", new Color(0.62f, 0.66f, 0.74f), 0.04f, 0.22f);
            BindPbrMaps(matFloorStone, WorkshopArtStylePreset.ResolveTexturePrefix("slate"), 0.04f, 0.22f, new Vector2(5.0f, 5.0f), 0.10f);

            Material matCeilingStone = CreateUrpMaterial("Mat_CeilingForgeStone", new Color(0.30f, 0.27f, 0.25f), 0.04f, 0.16f);
            BindPbrMaps(matCeilingStone, WorkshopArtStylePreset.ResolveTexturePrefix("brick"), 0.04f, 0.16f, new Vector2(3.5f, 3.5f));

            Material matAnvilIron = CreateUrpMaterial("Mat_AnvilCastIron", new Color(0.24f, 0.26f, 0.30f), 0.72f, 0.48f);
            BindPbrMaps(matAnvilIron, WorkshopArtStylePreset.ResolveTexturePrefix("metal"), 0.74f, 0.44f, new Vector2(2.0f, 2.0f));

            Material matHammerIron = CreateUrpMaterial("Mat_HammerCastIron", new Color(0.28f, 0.30f, 0.34f), 0.78f, 0.50f);
            BindPbrMaps(matHammerIron, WorkshopArtStylePreset.ResolveTexturePrefix("metal"), 0.80f, 0.48f, new Vector2(2.0f, 2.0f));

            Material matHammerLeather = CreateUrpMaterial("Mat_HammerLeather", new Color(0.72f, 0.52f, 0.34f), 0.04f, 0.30f);
            BindPbrMaps(matHammerLeather, WorkshopArtStylePreset.ResolveTexturePrefix("wood"), 0.04f, 0.30f, new Vector2(1.5f, 1.5f));

            Material matCarvedStone = CreateUrpMaterial("Mat_CarvedGrayStone", new Color(0.68f, 0.65f, 0.61f), 0.04f, 0.22f);
            BindPbrMaps(matCarvedStone, WorkshopArtStylePreset.ResolveTexturePrefix("pale_arch_stone"), 0.04f, 0.22f, new Vector2(1.6f, 1.6f));

            Material matMatteIronBar = CreateUrpMaterial("Mat_MatteForgedIron", new Color(0.36f, 0.38f, 0.42f), 0.68f, 0.34f);
            BindPbrMaps(matMatteIronBar, WorkshopArtStylePreset.ResolveTexturePrefix("metal"), 0.68f, 0.34f, new Vector2(2.0f, 2.0f));

            Material matAltarWood = CreateUrpMaterial("Mat_AltarDarkWood", new Color(0.82f, 0.62f, 0.44f), 0.04f, 0.28f);
            BindPbrMaps(matAltarWood, WorkshopArtStylePreset.ResolveTexturePrefix("wood"), 0.04f, 0.28f, new Vector2(1.8f, 1.8f), 0.26f);

            Material matBellBase = CreateUrpMaterial("Mat_BellDarkBase", new Color(0.30f, 0.32f, 0.36f), 0.52f, 0.36f);
            BindPbrMaps(matBellBase, WorkshopArtStylePreset.ResolveTexturePrefix("metal"), 0.52f, 0.36f, new Vector2(1.5f, 1.5f));

            Material matBrass = CreateUrpMaterial("Mat_Brass", new Color(0.94f, 0.76f, 0.32f), 0.86f, 0.72f);
            BindPbrMaps(matBrass, WorkshopArtStylePreset.ResolveTexturePrefix("metal"), 0.86f, 0.72f, new Vector2(2.0f, 2.0f));

            Material matBlade = CreateUrpMaterial("Mat_SwordBlade", new Color(0.80f, 0.83f, 0.88f), 0.90f, 0.78f);
            BindPbrMaps(matBlade, WorkshopArtStylePreset.ResolveTexturePrefix("metal"), 0.90f, 0.78f, new Vector2(2.0f, 2.0f));

            Material matPitchBlack = CreateUrpMaterial("Mat_PitchBlack", new Color(0.01f, 0.01f, 0.01f), 0.0f, 0.0f);
            Material matFurnaceGlow = CreateUrpMaterial("Mat_FurnaceEmbers", new Color(0.98f, 0.36f, 0.06f), 0.0f, 0.12f, new Color(1f, 0.38f, 0.08f) * 2.6f);
            Material matDragonRed = CreateUrpMaterial("Mat_DragonRed", new Color(0.88f, 0.06f, 0.05f), 0.0f, 0.40f, new Color(1f, 0.08f, 0.05f) * 2.5f);

            Material matVendingBody = CreateUrpMaterial("Mat_VendingIndustrial", new Color(0.22f, 0.24f, 0.27f), 0.55f, 0.30f);
            BindPbrMaps(matVendingBody, WorkshopArtStylePreset.ResolveTexturePrefix("metal"), 0.55f, 0.30f, new Vector2(2.0f, 2.0f));

            Material matVendingGlass = CreateUrpMaterial("Mat_VendingGlassBay", new Color(0.88f, 0.78f, 0.56f), 0.10f, 0.65f, new Color(0.95f, 0.82f, 0.52f) * 0.65f);
            Material matGhost = CreateUrpMaterial("Mat_GhostMerchant", new Color(0.52f, 0.78f, 0.90f), 0.0f, 0.28f, new Color(0.24f, 0.48f, 0.62f) * 0.52f);
            Material matHammerRedCord = WorkshopArtStylePreset.EnsureRedCordMaterial(MaterialsDir);
            Material matSageBay = CreateUrpMaterial("Mat_VendingSageInterior", new Color(0.30f, 0.38f, 0.33f), 0.02f, 0.22f, new Color(0.16f, 0.23f, 0.19f) * 0.55f);
            // Steam-matched dark palette + stylized PBR maps (before any primitives so all stations inherit them)
            WorkshopArtStylePreset.ApplyDefaultPaletteToBuilderMaterials(
                matDarkForgeStone, matFloorStone, matCeilingStone,
                matAnvilIron, matHammerIron, matHammerLeather, matCarvedStone, matMatteIronBar,
                matAltarWood, matBellBase, matBrass, matBlade, matVendingBody, matVendingGlass,
                matGhost, matFurnaceGlow, matDragonRed, matSageBay);

            // 1. Workshop Room Shell (1:1 Steam ForgeTax 8.4x8.4 masonry room, overlapped floor/walls so 0 corner light leaks)
            CreateAnchorRoot("WorkshopRoom", Vector3.zero, out GameObject roomPlaceholder);
            GameObject[] shellParts = new GameObject[]
            {
                CreatePrimitive("Floor", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, -0.1f, 0), new Vector3(11.0f, 0.2f, 11.0f), matFloorStone),
                CreatePrimitive("Ceiling", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 4.05f, 0), new Vector3(9.4f, 0.2f, 9.4f), matCeilingStone),
                CreatePrimitive("Wall_North_Anvil", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 2f, 4.2f), new Vector3(9.4f, 4.2f, 0.24f), matDarkForgeStone),
                CreatePrimitive("Wall_West_RelicShelf", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(-4.2f, 2f, 0), new Vector3(0.24f, 4.2f, 9.4f), matDarkForgeStone),
                CreatePrimitive("Wall_South_DragonVending", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 2f, -4.2f), new Vector3(9.4f, 4.2f, 0.24f), matDarkForgeStone),
                CreatePrimitive("Wall_East_FurnaceGhost", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(4.2f, 2f, 0), new Vector3(0.24f, 4.2f, 9.4f), matDarkForgeStone)
            };
            foreach (GameObject sp in shellParts)
            {
                var r = sp.GetComponent<Renderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Dark timber ceiling beams & NW hanging iron chain (matching Steam ForgeTax room overview)
            for (int b = -1; b <= 1; b++)
            {
                CreatePrimitive("CeilingBeam_" + (b + 1), PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0f, 3.84f, b * 2.15f), new Vector3(8.5f, 0.22f, 0.26f), matAltarWood);
            }
            for (int lk = 0; lk < 6; lk++)
            {
                CreatePrimitive("NW_ChainLink_" + lk, PrimitiveType.Cylinder, roomPlaceholder.transform, new Vector3(-3.45f, 3.65f - lk * 0.16f, 2.35f), new Vector3(0.045f, 0.09f, 0.045f), matMatteIronBar);
            }

            // 2. First-Person Camera Rig (20:9 mobile landscape spawn facing North +Z: Calendar + ProbBoard + Anvil + Arched Door edge)
            GameObject rigObj = new GameObject("WorkshopCameraRig");
            rigObj.transform.position = new Vector3(-0.62f, 1.66f, 0.22f);
            rigObj.transform.eulerAngles = new Vector3(5f, 0f, 0f);
            WorkshopCameraRig cameraRig = rigObj.AddComponent<WorkshopCameraRig>();

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(rigObj.transform, false);
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 54f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f);
            camObj.AddComponent<AudioListener>();

            // 3. Station 0 (North +Z): Dark Cast-Iron Anvil + Hand-Painted Sword Sprite + Grounded Single Hammer + Wall Prob Board + Calendar + Arched Wooden Door
            GameObject stationAnvil = new GameObject("Station0_AnvilAndProbBoard");
            GameObject anvilRootObj = CreateAnchorRoot("Anvil", new Vector3(-0.74f, 0f, 2.48f), out GameObject anvilPh, stationAnvil.transform);
            CreateInteractHitVolume(anvilRootObj.transform, "Anvil_InteractHit", new Vector3(0.08f, 0.65f, 0f), new Vector3(1.75f, 1.32f, 1.12f), InteractableKind.Anvil, 0, "铁砧", "");
            CreatePrimitive("Anvil_CastIronBase", PrimitiveType.Cube, anvilRootObj.transform, new Vector3(0.02f, 0.32f, 0f), new Vector3(0.54f, 0.52f, 0.34f), matAnvilIron);
            CreatePrimitive("Anvil_CastIronFoot", PrimitiveType.Cube, anvilRootObj.transform, new Vector3(0.02f, 0.06f, 0f), new Vector3(0.82f, 0.12f, 0.48f), matAnvilIron);

            CreatePrimitive("Anvil_Waist", PrimitiveType.Cube, anvilPh.transform, new Vector3(0f, 0.68f, 0f), new Vector3(0.76f, 0.42f, 0.44f), matAnvilIron);
            GameObject anvilTopObj = CreatePrimitive("Anvil_Top", PrimitiveType.Cube, anvilPh.transform, new Vector3(0f, 1.03f, 0f), new Vector3(1.22f, 0.30f, 0.50f), matAnvilIron);
            AddInteractable(anvilTopObj, InteractableKind.Anvil, 0, "铁砧", "");
            CreatePrimitive("Anvil_Horn", PrimitiveType.Cylinder, anvilPh.transform, new Vector3(0.74f, 1.05f, 0f), new Vector3(0.22f, 0.24f, 0.22f), matAnvilIron, new Vector3(0f, 0f, 90f));

            // Hand-painted 2D Sword Sprite resting squarely on top of the forged-iron anvil face
            GameObject swordRoot = CreateAnchorRoot("Sword", new Vector3(-0.78f, 1.25f, 2.46f), out GameObject swordPh, stationAnvil.transform);
            swordRoot.transform.localEulerAngles = new Vector3(52f, 0f, -90f);
            swordRoot.transform.localScale = Vector3.one * 0.56f;
            GameObject bladeObj = CreatePrimitive("SwordBlade", PrimitiveType.Cube, swordPh.transform, new Vector3(0.15f, 0.03f, 0f), new Vector3(1.05f, 0.05f, 0.22f), matBlade);
            AddInteractable(bladeObj, InteractableKind.Anvil, 0, "铁砧剑胚", "");
            swordPh.SetActive(false);
            // The Sword has no bound OBJ (hand-painted sprite instead). Register the sprite as the bound model so
            // AssetSwapAnchor.SyncVisual (ExecuteAlways) keeps the graybox SwordBlade hidden instead of re-showing it
            // as a vertical beige sliver cutting through the anvil.
            AssetSwapAnchor swordAnchor = swordRoot.GetComponent<AssetSwapAnchor>();

            GameObject swordSpriteObj = new GameObject("SwordSprite");
            swordSpriteObj.transform.SetParent(swordRoot.transform, false);
            swordSpriteObj.transform.localPosition = Vector3.zero;
            swordSpriteObj.transform.localRotation = Quaternion.identity;
            swordSpriteObj.transform.localScale = Vector3.one;
            SpriteRenderer swordSr = swordSpriteObj.AddComponent<SpriteRenderer>();
            swordSr.sprite = LoadStarterSwordSprite();
            swordSr.sortingOrder = 5;
            if (swordAnchor != null) swordAnchor.boundSceneModel = swordSpriteObj;
            MeshRenderer bladeMr = bladeObj.GetComponent<MeshRenderer>();
            if (bladeMr != null) bladeMr.enabled = false;
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null) swordSr.sharedMaterial = new Material(spriteShader);

            // Single textured blacksmith hammer resting cleanly on the right horn of the anvil
            GameObject hammerRoot = CreateAnchorRoot("Hammer", new Vector3(-0.04f, 1.16f, 2.51f), out GameObject hammerPh, stationAnvil.transform);
            CreatePrimitive("HammerHead", PrimitiveType.Cube, hammerPh.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.30f, 0.16f, 0.17f), matHammerIron);
            CreatePrimitive("HammerHandle", PrimitiveType.Cylinder, hammerPh.transform, new Vector3(0.24f, 0.06f, 0f), new Vector3(0.048f, 0.26f, 0.048f), matHammerLeather, new Vector3(0f, 0f, 90f));

            // 1:1 Steam Arched Wooden Door with pale carved stone arch voussoirs (center-right of North Wall, between Anvil & NE Furnace!)
            GameObject doorRoot = new GameObject("NorthWall_ArchedDoor");
            doorRoot.transform.SetParent(stationAnvil.transform, false);
            doorRoot.transform.position = new Vector3(1.78f, 0f, 4.02f);
            CreatePrimitive("Door_Recess", PrimitiveType.Cube, doorRoot.transform, new Vector3(0f, 0.96f, 0.04f), new Vector3(1.24f, 1.92f, 0.08f), matPitchBlack);
            CreatePrimitive("Door_WoodLower", PrimitiveType.Cube, doorRoot.transform, new Vector3(0f, 0.96f, 0.0f), new Vector3(1.18f, 1.92f, 0.12f), matAltarWood);
            CreatePrimitive("Door_WoodArchCap", PrimitiveType.Cylinder, doorRoot.transform, new Vector3(0f, 1.90f, 0.0f), new Vector3(1.18f, 0.06f, 1.18f), matAltarWood, new Vector3(90f, 0f, 0f));
            CreatePrimitive("Door_RingBase", PrimitiveType.Cube, doorRoot.transform, new Vector3(0.38f, 1.05f, -0.09f), new Vector3(0.11f, 0.11f, 0.05f), matHammerIron);
            CreatePrimitive("Door_RingPull", PrimitiveType.Cylinder, doorRoot.transform, new Vector3(0.38f, 0.95f, -0.11f), new Vector3(0.16f, 0.025f, 0.16f), matHammerIron, new Vector3(90f, 0f, 0f));
            for (int jb = 0; jb < 7; jb++)
            {
                float jy = 0.16f + jb * 0.27f;
                CreatePrimitive("DoorJambL_" + jb, PrimitiveType.Cube, doorRoot.transform, new Vector3(-0.70f, jy, -0.03f), new Vector3(0.24f, 0.24f, 0.18f), matCarvedStone);
                CreatePrimitive("DoorJambR_" + jb, PrimitiveType.Cube, doorRoot.transform, new Vector3(0.70f, jy, -0.03f), new Vector3(0.24f, 0.24f, 0.18f), matCarvedStone);
            }
            for (int av = 0; av <= 8; av++)
            {
                float angDeg = 180f - av * 22.5f;
                float rad = angDeg * Mathf.Deg2Rad;
                float ax = Mathf.Cos(rad) * 0.70f;
                float ay = 1.90f + Mathf.Sin(rad) * 0.68f;
                CreatePrimitive("DoorArch_" + av, PrimitiveType.Cube, doorRoot.transform, new Vector3(ax, ay, -0.03f), new Vector3(0.26f, 0.24f, 0.20f), matCarvedStone, new Vector3(0f, 0f, angDeg - 90f));
            }
            // Prefer sculpted stylized ArchedDoor.obj when present (hides primitive stand-in)
            {
                var doorInst = TryAttachObjModel(doorRoot.transform, "ArchedDoor.obj", matAltarWood, Vector3.zero, Vector3.zero, Vector3.one);
                if (doorInst != null)
                {
                    WorkshopArtStylePreset.ApplyExtraPartMaterials(
                        doorInst, "ArchedDoor", matHammerRedCord, null, matPitchBlack, null, matCarvedStone, matAltarWood);
                    foreach (Transform child in doorRoot.transform)
                    {
                        if (child.name.StartsWith("Door_") || child.name.StartsWith("DoorJamb") || child.name.StartsWith("DoorArch"))
                            child.gameObject.SetActive(false);
                    }
                }
            }

            // Spark particle system over anvil
            GameObject sparkObj = new GameObject("AnvilSparks");
            sparkObj.transform.SetParent(stationAnvil.transform, false);
            sparkObj.transform.position = new Vector3(-0.72f, 1.26f, 2.48f);
            ParticleSystem sparks = sparkObj.AddComponent<ParticleSystem>();
            var mainPs = sparks.main;
            mainPs.playOnAwake = false;
            mainPs.startLifetime = 0.45f;
            mainPs.startSpeed = 3.2f;
            mainPs.startSize = 0.045f;
            mainPs.gravityModifier = 1.4f;
            var emissionPs = sparks.emission;
            emissionPs.enabled = false;
            var shapePs = sparks.shape;
            shapePs.shapeType = ParticleSystemShapeType.Hemisphere;
            shapePs.radius = 0.15f;

            // Warm forge lighting: shadow-free directional fill + anvil spot + north glow + relic shelf key light
            Light mainFill = CreateLight("Workshop_MainFillLight", LightType.Directional, new Vector3(0f, 4.5f, 0f), new Vector3(28f, 6f, 0f), new Color(1.0f, 0.90f, 0.78f), 1.05f, 30f, stationAnvil.transform);
            mainFill.shadows = LightShadows.None;
            CreateLight("Anvil_RimSpotLight", LightType.Spot, new Vector3(-0.74f, 3.1f, 1.55f), new Vector3(60f, 2f, 0f), new Color(1f, 0.86f, 0.64f), 11.5f, 12f, stationAnvil.transform);
            CreateLight("NorthWall_ForgeGlow", LightType.Point, new Vector3(-0.4f, 2.25f, 2.85f), Vector3.zero, new Color(1.0f, 0.78f, 0.52f), 4.2f, 10.0f, stationAnvil.transform);
            CreateLight("RelicShelf_WarmKeyLight", LightType.Point, new Vector3(-2.45f, 2.30f, 1.35f), Vector3.zero, new Color(1.0f, 0.88f, 0.70f), 3.2f, 7.5f, stationAnvil.transform);
            Light swordLight = CreateLight("Sword_GlowLight", LightType.Point, new Vector3(-0.72f, 1.40f, 2.48f), Vector3.zero, new Color(1f, 0.62f, 0.28f), 1.55f, 4.5f, stationAnvil.transform);

            AnvilSwordVisual anvilVisual = stationAnvil.AddComponent<AnvilSwordVisual>();
            anvilVisual.bladeRenderer = bladeObj.GetComponent<Renderer>();
            anvilVisual.swordSprite = swordSr;
            anvilVisual.formMeshFilter = bladeObj.GetComponent<MeshFilter>();
            anvilVisual.swordRoot = swordRoot.transform;
            anvilVisual.hammerPivot = hammerRoot.transform;
            anvilVisual.sparkParticles = sparks;
            anvilVisual.swordGlowLight = swordLight;

            // Diegetic Wall Probability Board (ft-2 / ft-5 layout) + 7x5 30-Day Paper Calendar behind Anvil
            DiegeticWallProbBoard wallProbBoard = BuildWallProbBoard(stationAnvil.transform, uiFont);
            DiegeticCalendarBoard calendarBoard = BuildCalendarBoard(stationAnvil.transform, uiFont);

            // 4. Station 1 (East +X, North half — NE corner beside Arched Door): Stone Arch Furnace (mouth faces West -X)
            GameObject stationFurnace = new GameObject("Station1_Furnace");
            GameObject furnaceRoot = CreateAnchorRoot("Furnace", new Vector3(3.48f, 0f, 1.85f), out GameObject furnacePh, stationFurnace.transform);
            furnaceRoot.transform.eulerAngles = new Vector3(0f, 270f, 0f);
            GameObject furnaceBodyObj = CreatePrimitive("Furnace_Body", PrimitiveType.Cube, furnacePh.transform, new Vector3(0, 1.25f, 0), new Vector3(1.4f, 2.5f, 1.6f), matDarkForgeStone);
            AddInteractable(furnaceBodyObj, InteractableKind.Furnace, 0, "熔炉", "点击预热当前剑胚");
            CreateInteractHitVolume(furnaceRoot.transform, "Furnace_InteractHit", new Vector3(0f, 1.68f, 0.10f), new Vector3(1.96f, 3.35f, 1.52f), InteractableKind.Furnace, 0, "熔炉", "点击预热当前剑胚");
            CreatePrimitive("Furnace_MouthEmbers", PrimitiveType.Cube, furnacePh.transform, new Vector3(0.62f, 0.95f, 0), new Vector3(0.25f, 0.7f, 0.9f), matFurnaceGlow);
            // Replace flat bright ember blob with multi-chunk coal bed (keeps Furnace_MouthEmbers name for probes)
            WorkshopArtStylePreset.UpgradeFurnaceCoalPlaceholder(furnacePh.transform, matFurnaceGlow);
            CreateLight("Furnace_WarmLight", LightType.Point, new Vector3(2.25f, 1.25f, 1.85f), Vector3.zero, new Color(1f, 0.46f, 0.14f), 6.5f, 8.8f, stationFurnace.transform);

            // 5. Station 2 (South -Z, East/Left half when facing South): Dragon Cage / Tribute Window + Red Slit Eye + 3 Red Dragon Marks + Tribute Counter + Left Gold Bell
            GameObject stationDragon = new GameObject("Station2_DragonAltarAndBell");
            GameObject barsRoot = CreateAnchorRoot("DragonBars", new Vector3(1.55f, 0f, -3.72f), out GameObject barsPh, stationDragon.transform);
            barsRoot.transform.eulerAngles = new Vector3(0f, 180f, 0f);

            CreatePrimitive("DragonBackdrop_PitchBlack", PrimitiveType.Cube, barsRoot.transform, new Vector3(0f, 1.85f, 0.42f), new Vector3(2.65f, 2.15f, 0.12f), matPitchBlack);
            CreatePrimitive("StoneFrame_TopLintel", PrimitiveType.Cube, barsPh.transform, new Vector3(0f, 2.72f, -0.10f), new Vector3(2.86f, 0.36f, 0.46f), matCarvedStone);
            CreatePrimitive("StoneFrame_BottomSill", PrimitiveType.Cube, barsPh.transform, new Vector3(0f, 0.90f, -0.10f), new Vector3(2.86f, 0.22f, 0.48f), matCarvedStone);
            CreatePrimitive("StoneFrame_LeftJamb", PrimitiveType.Cube, barsPh.transform, new Vector3(-1.38f, 1.80f, -0.10f), new Vector3(0.36f, 2.15f, 0.46f), matCarvedStone);
            CreatePrimitive("StoneFrame_RightPillar", PrimitiveType.Cube, barsPh.transform, new Vector3(1.42f, 1.48f, -0.10f), new Vector3(0.42f, 2.85f, 0.48f), matCarvedStone);
            for (int i = -3; i <= 3; i++)
            {
                CreatePrimitive("IronBar_" + i, PrimitiveType.Cylinder, barsPh.transform, new Vector3(i * 0.36f, 1.82f, 0.04f), new Vector3(0.065f, 0.92f, 0.065f), matMatteIronBar);
            }

            GameObject eyeBall = CreatePrimitive("DragonEye_Glow", PrimitiveType.Sphere, barsRoot.transform, new Vector3(0f, 2.02f, 0.36f), new Vector3(0.76f, 0.38f, 0.18f), matDragonRed, new Vector3(0f, 0f, -7f));
            GameObject pupil = CreatePrimitive("DragonEye_SlitPupil", PrimitiveType.Cube, eyeBall.transform, new Vector3(0f, 0f, -0.55f), new Vector3(0.20f, 0.88f, 0.25f), matPitchBlack);
            Light dragonEyeLight = CreateLight("DragonEye_RedLight", LightType.Point, new Vector3(1.55f, 2.02f, -3.20f), Vector3.zero, new Color(1f, 0.08f, 0.05f), 2.4f, 5.5f, stationDragon.transform);

            Renderer[] clawRenderers = new Renderer[3];
            float[] clawHeights = new float[] { 2.38f, 1.98f, 1.58f };
            for (int c = 0; c < 3; c++)
            {
                GameObject claw = CreateClawMarkCluster("DragonClaw_" + c, barsRoot.transform, new Vector3(1.42f, clawHeights[c], -0.35f), matDragonRed);
                clawRenderers[c] = claw.GetComponent<Renderer>();
            }

            GameObject altarTableObj = CreatePrimitive("AltarTable", PrimitiveType.Cube, barsRoot.transform, new Vector3(0f, 0.45f, -1.05f), new Vector3(2.40f, 0.90f, 0.88f), matAltarWood);
            AddInteractable(altarTableObj, InteractableKind.DragonAltar, 0, "巨龙祭坛", "点击放上或取回纳贡剑");

            // Brass Desk Bell on the FAR-LEFT of the counter (world x = +2.38f, z = -2.68f — visible at SE corner beside Ghost Merchant!)
            GameObject bellRootObj = CreateAnchorRoot("TributeBell", new Vector3(2.38f, 0.90f, -2.68f), out GameObject bellPh, stationDragon.transform);
            BoxCollider bellCol = bellRootObj.AddComponent<BoxCollider>();
            bellCol.center = new Vector3(0f, 0.14f, 0f);
            bellCol.size = new Vector3(0.46f, 0.36f, 0.46f);
            AddInteractable(bellRootObj, InteractableKind.TributeBell, 0, "纳贡铜钟", "点击敲钟向巨龙交税");
            CreateProceduralLathePart("TributeBell_Base", bellPh.transform, new Vector2[]
            {
                new Vector2(0.00f, 0.00f),
                new Vector2(0.16f, 0.00f),
                new Vector2(0.168f, 0.018f),
                new Vector2(0.146f, 0.040f),
                new Vector2(0.135f, 0.044f),
                new Vector2(0.00f, 0.044f)
            }, 48, matBellBase);
            CreateProceduralLathePart("TributeBell_Dome", bellPh.transform, new Vector2[]
            {
                new Vector2(0.138f, 0.042f),
                new Vector2(0.148f, 0.056f),
                new Vector2(0.142f, 0.088f),
                new Vector2(0.122f, 0.124f),
                new Vector2(0.088f, 0.152f),
                new Vector2(0.044f, 0.168f),
                new Vector2(0.00f, 0.172f)
            }, 48, matBrass);
            CreateProceduralLathePart("TributeBell_Plunger", bellPh.transform, new Vector2[]
            {
                new Vector2(0.00f, 0.170f),
                new Vector2(0.016f, 0.170f),
                new Vector2(0.016f, 0.194f),
                new Vector2(0.036f, 0.198f),
                new Vector2(0.038f, 0.212f),
                new Vector2(0.022f, 0.220f),
                new Vector2(0.00f, 0.222f)
            }, 32, matHammerIron);

            DragonAltarStation dragonStation = BuildDragonAltarUi(stationDragon, eyeBall.GetComponent<Renderer>(), dragonEyeLight, pupil.transform, clawRenderers, uiFont);
            BuildDragonAltar3DSwordsAndClaw(barsRoot.transform, dragonStation, bellRootObj.transform, barsPh.transform, matBlade, matBrass, matHammerLeather, matMatteIronBar, matCarvedStone);

            // 6. Station 3 (South -Z, West/Right half beside Dragon Cage + East Wall Ghost Merchant)
            GameObject stationVending = new GameObject("Station3_VendingAndGhost");
            GameObject vendingRoot = CreateAnchorRoot("VendingMachine", new Vector3(-1.68f, 0f, -3.72f), out GameObject vendingPh, stationVending.transform);
            vendingRoot.transform.eulerAngles = new Vector3(0f, 0f, 0f);
            CreatePrimitive("Vending_Body", PrimitiveType.Cube, vendingPh.transform, new Vector3(0, 1.35f, 0), new Vector3(1.1f, 2.7f, 1.9f), matVendingBody);
            GameObject vendInsertObj = CreatePrimitive("VendingSlot_Insert", PrimitiveType.Cube, vendingPh.transform, new Vector3(-0.56f, 1.15f, -0.5f), new Vector3(0.14f, 0.45f, 0.18f), matBrass);
            AddInteractable(vendInsertObj, InteractableKind.VendingInsert, 0, "投剑换币口", "点击投入当前剑换取剑币");
            CreateInteractHitVolume(vendingRoot.transform, "VendingInsert_InteractHit", new Vector3(-0.62f, 1.15f, -0.50f), new Vector3(0.30f, 0.55f, 0.34f), InteractableKind.VendingInsert, 0, "投剑换币口", "点击投入当前剑换取剑币");

            // Sage-green BACK interior wall of the 3 open bays (VendingMachine.obj bays are open front AND back).
            // Parented to vendingRoot; sits behind the sculpted bay relics (relics z ~0.02..0.25) and in front of the South wall.
            CreatePrimitive("Vending_SageBayBackWall", PrimitiveType.Cube, vendingRoot.transform, new Vector3(0f, 1.55f, -0.07f), new Vector3(2.40f, 0.92f, 0.02f), matSageBay);
            // VendingMachine.obj side cheeks only reach z=0.07 while the brass bay frames stand at z=0.34..0.39,
            // leaving the bay sides open. Close them with dark chassis-coloured cheeks so the sage back wall never
            // shows as a detached slab beside the cabinet from oblique angles.
            Material matVendSide = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Mat_VendingIndustrial.mat");
            if (matVendSide == null) matVendSide = matSageBay;
            CreatePrimitive("Vending_BaySideCheek_L", PrimitiveType.Cube, vendingRoot.transform, new Vector3(-1.21f, 1.535f, -0.04f), new Vector3(0.02f, 1.13f, 0.86f), matVendSide);
            CreatePrimitive("Vending_BaySideCheek_R", PrimitiveType.Cube, vendingRoot.transform, new Vector3(1.21f, 1.535f, -0.04f), new Vector3(0.02f, 1.13f, 0.86f), matVendSide);
            // v19 P0-2: decorative bay panels must not block tap/aim raycasts to the shop slots / insert slot
            foreach (string deco in new[] { "Vending_SageBayBackWall", "Vending_BaySideCheek_L", "Vending_BaySideCheek_R" })
            {
                Transform dt = vendingRoot.transform.Find(deco);
                Collider dcol = dt != null ? dt.GetComponent<Collider>() : null;
                if (dcol != null) UnityEngine.Object.DestroyImmediate(dcol);
            }

            // VendingMachine.obj already IS the single 3-bay brass-framed cabinet with open bays, sage/dark back wall,
            // sculpted hourglass / infinity / chalice relics inside, sword slot, 00 counter. No overlay duplicate frame.

            // All 7 shop slots (0..6) aligned to VendingDisplay_Canvas at (-1.68, 1.65, -2.94), rotY=180
            for (int vSlot = 0; vSlot < VendingMachineStation.MaxShopSlots; vSlot++)
            {
                Vector2 c = ShopSlotCanvasCenter(vSlot);
                GameObject bayHit = new GameObject("ShopSlot_" + vSlot);
                bayHit.transform.SetParent(stationVending.transform, false);
                bayHit.transform.localPosition = new Vector3(-1.68f - c.x * 0.0026f, 1.65f + c.y * 0.0026f, -2.92f);
                BoxCollider bc = bayHit.AddComponent<BoxCollider>();
                bc.size = new Vector3(ShopSlotCanvasSize(vSlot).x * 0.0026f - 0.012f, ShopSlotCanvasSize(vSlot).y * 0.0026f, 0.10f);
                AddInteractable(bayHit, InteractableKind.VendingSlot, vSlot, $"遗物货架 {vSlot + 1}", $"点击购买货架 {vSlot + 1} 遗物");
            }
            CreateLight("Vending_WarmShowcaseLight", LightType.Point, new Vector3(-1.68f, 2.35f, -2.25f), Vector3.zero, new Color(1.0f, 0.92f, 0.72f), 4.2f, 6.8f, stationVending.transform);

            // Ghost Merchant on East Wall (+X, South half — between NE Furnace & SE Dragon Bell corner)
            GameObject ghostRoot = CreateAnchorRoot("GhostMerchant", new Vector3(3.42f, 0f, -1.15f), out GameObject ghostPh, stationVending.transform);
            ghostRoot.transform.eulerAngles = new Vector3(0f, 270f, 0f);
            CreatePrimitive("Ghost_HoodFaceVoid", PrimitiveType.Sphere, ghostRoot.transform, new Vector3(0f, 1.46f, 0.18f), new Vector3(0.22f, 0.28f, 0.12f), matPitchBlack);
            GameObject ghostCloakObj = CreatePrimitive("GhostCorner_Cloak", PrimitiveType.Capsule, ghostPh.transform, new Vector3(0, 1.0f, 0), new Vector3(0.75f, 1.0f, 0.75f), matPitchBlack);
            AddInteractable(ghostCloakObj, InteractableKind.GhostMerchant, 0, "幽灵商摊", "点击查看幽灵商摊");
            CreateInteractHitVolume(ghostRoot.transform, "GhostMerchant_InteractHit", new Vector3(0f, 1.0f, -0.01f), new Vector3(0.94f, 1.72f, 0.80f), InteractableKind.GhostMerchant, 0, "幽灵商摊", "点击查看幽灵商摊");
            CreatePrimitive("GhostWare_Star", PrimitiveType.Cube, ghostRoot.transform, new Vector3(0.62f, 1.25f, 0.22f), new Vector3(0.22f, 0.22f, 0.06f), matGhost, new Vector3(0f, 0f, 45f));
            CreatePrimitive("GhostWare_Scroll", PrimitiveType.Cube, ghostRoot.transform, new Vector3(0.88f, 1.82f, 0.22f), new Vector3(0.18f, 0.24f, 0.04f), matGhost, new Vector3(0f, 0f, 10f));
            CreatePrimitive("GhostWare_Dagger", PrimitiveType.Cube, ghostRoot.transform, new Vector3(-0.76f, 1.85f, 0.22f), new Vector3(0.09f, 0.42f, 0.04f), matGhost, new Vector3(0f, 0f, 42f));
            CreateLight("Ghost_EerieLight", LightType.Point, new Vector3(2.45f, 1.65f, -1.15f), Vector3.zero, new Color(0.45f, 0.75f, 1f), 2.4f, 5.2f, stationVending.transform);

            VendingMachineStation vendingStation = BuildVendingUi(stationVending, uiFont);

            // 6b. In-World 3D Starter Relic Offering Table (front-right of spawn, visible on Frame 1) & 3D Sword Rack (front-left)
            StarterRelicTableStation starterRelicTable = BuildStarterRelicTable(matAltarWood, matCarvedStone, matBrass, uiFont);
            SwordRackStation swordRackStation = BuildSwordRack(matAltarWood, matBlade, matBrass, matHammerLeather, matMatteIronBar, matPitchBlack);

            // 7. Minimal Screen-Space Overlay HUD + Right-Side Relic Trigger Popups + EventSystem (with WXTouchInputOverride)
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<StandaloneInputModule>();
#if UNITY_WEBGL || WEIXINMINIGAME || UNITY_EDITOR
            // Keep WXTouchInputOverride baked onto EventSystem; disabled in scene so Editor/Desktop unload
            // never triggers the 3rd-party SDK's OnDisable() -> WXSDKManagerHandler leak. Enabled at runtime on WeChat.
            WXTouchInputOverride wxTouch = eventSystemObj.AddComponent<WXTouchInputOverride>();
            wxTouch.enabled = false;
#endif

            MinimalHudController hud = BuildMinimalHud(uiFont, out RelicTriggerPopupController relicPopups);

            // 8. Central ForgeGameController + WeChatAdService
            GameObject managerObj = new GameObject("ForgeGameController");
            WeChatAdService adService = managerObj.AddComponent<WeChatAdService>();
            ForgeGameController controller = managerObj.AddComponent<ForgeGameController>();
            controller.cameraRig = cameraRig;
            controller.anvilSwordVisual = anvilVisual;
            controller.wallProbBoard = wallProbBoard;
            controller.calendarBoard = calendarBoard;
            controller.dragonAltarStation = dragonStation;
            controller.vendingMachineStation = vendingStation;
            controller.starterRelicTable = starterRelicTable;
            controller.swordRackStation = swordRackStation;
            controller.minimalHud = hud;
            controller.relicTriggerPopups = relicPopups;
            controller.adService = adService;
            controller.hoverAndBeacon = managerObj.AddComponent<WorkshopHoverAndBeacon>();

            // Save scene & add to EditorBuildSettings

            // Auto-bind sculpted OBJ 3D models with per-part PBR materials (NO Sword.obj over hand-painted sprite, NO duplicate AssetSwapAnchor spawn!)
            var stationBindings = new (string objName, string modelFile, Material mat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)[]
            {
                ("Anvil", "Anvil.obj", matAnvilIron, Vector3.zero, Vector3.zero, Vector3.one),
                ("Hammer", "Hammer.obj", matHammerIron, new Vector3(0.06f, 0.04f, 0.0f), new Vector3(8f, -15f, -78f), Vector3.one * 0.82f),
                ("Furnace", "Furnace.obj", matDarkForgeStone, Vector3.zero, Vector3.zero, Vector3.one),
                ("DragonBars", "DragonBars.obj", matMatteIronBar, Vector3.zero, Vector3.zero, Vector3.one),
                ("TributeBell", "TributeBell.obj", matBrass, Vector3.zero, Vector3.zero, Vector3.one),
                ("VendingMachine", "VendingMachine.obj", matVendingBody, Vector3.zero, Vector3.zero, Vector3.one),
                ("GhostMerchant", "GhostMerchant.obj", matGhost, Vector3.zero, Vector3.zero, Vector3.one)
            };
            foreach (var b in stationBindings)
            {
                var go = GameObject.Find(b.objName);
                if (go != null)
                {
                    var inst = TryAttachObjModel(go.transform, b.modelFile, b.mat, b.localPos, b.localEuler, b.localScale);
                    if (inst != null)
                    {
                        AssignPerPartMaterials(inst, b.objName, matDarkForgeStone, matCarvedStone, matAnvilIron, matHammerIron, matHammerLeather, matAltarWood, matBrass, matMatteIronBar, matVendingBody, matFurnaceGlow, matGhost);
                        WorkshopArtStylePreset.ApplyExtraPartMaterials(
                            inst, b.objName, matHammerRedCord, matSageBay, matPitchBlack, matVendingGlass, matCarvedStone, matAltarWood);
                        if (b.objName == "Anvil")
                        {
                            // v20 review: keep the original Anvil.obj wooden stump + iron stump bands (768-tri hero mesh).
                            foreach (Transform child in inst.GetComponentsInChildren<Transform>(true))
                            {
                                string n = child.name.ToLowerInvariant();
                                if (n.Contains("stump")) child.gameObject.SetActive(true);
                            }
                            // The v9 cast-iron cube base/foot would z-fight with the wooden stump, so hide them.
                            foreach (string prim in new[] { "Anvil_CastIronBase", "Anvil_CastIronFoot" })
                            {
                                Transform pt = go.transform.Find(prim);
                                if (pt != null) pt.gameObject.SetActive(false);
                            }
                        }
                        if (b.objName == "Furnace")
                        {
                            // v20: the legacy Furnace.obj coal dome (z -0.6..0.56) and grate (z~0.42) reach the front
                            // lip of the hearth, so from the east-wall ghost view they read as a glowing mass spilling
                            // out to the LEFT of the stone arch. Slide coals + grate back into the hearth basin so the
                            // charcoal sits fully inside the arch from every 20:9 view.
                            foreach (Transform child in inst.GetComponentsInChildren<Transform>(true))
                            {
                                string n = child.name.ToLowerInvariant();
                                if (n == "coals") child.localPosition += new Vector3(0f, 0f, -0.42f);
                                else if (n == "grate") child.localPosition += new Vector3(0f, 0f, -0.50f);
                            }
                        }
                        if (b.objName == "DragonBars")
                        {
                            if (dragonStation != null) dragonStation.ironBarsPivot = inst.transform;
                            // v20 review: Dragon Cage surround must be dark ashlar stone, not bright red/pale brick.
                            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                string n = mr.gameObject.name.ToLowerInvariant();
                                if (n.Contains("stone_surround") || n.Contains("surround") || n.Contains("brick"))
                                    mr.sharedMaterial = matDarkForgeStone;
                            }
                        }
                        if (b.objName == "DragonBars")
                        {
                            // Legacy DragonBars.obj authored its tribute counter toward local +Z; with the 180 deg root
                            // yaw that puts it behind the cage against the wall. Mirror local Z so the counter faces
                            // the player (original ForgeTax ref_06) without swapping left/right claw marks.
                            inst.transform.localScale = new Vector3(b.localScale.x, b.localScale.y, -b.localScale.z);
                        }
                        if (b.objName == "Hammer")
                        {
                            // Remap grip_rings → red cord (Steam ref_01 distinctive wrapped handle)
                            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                string n = mr.gameObject.name.ToLowerInvariant();
                                if (n.Contains("grip") || n.Contains("cord") || n.Contains("handle"))
                                    mr.sharedMaterial = n.Contains("handle") && !n.Contains("grip") ? matAltarWood : matHammerRedCord;
                                if (n.Contains("handle")) mr.sharedMaterial = matHammerRedCord;
                            }
                        }
                    }
                    var anchor = go.GetComponent<AssetSwapAnchor>();
                    if (inst != null && anchor != null)
                    {
                        anchor.boundSceneModel = inst;
                        anchor.customModelPrefab = null;
                        if (anchor.placeholderRoot != null) anchor.placeholderRoot.SetActive(false);
                    }
                }
            }

            // v20 review: slightly brighten the Anvil hero spotlight so the Anvil + sword read clearly in 20:9.
            {
                GameObject heroSpot = new GameObject("Anvil_HeroSpotLight");
                heroSpot.transform.SetParent(stationAnvil.transform, false);
                heroSpot.transform.position = new Vector3(-0.74f, 3.25f, 1.35f);
                Vector3 aim = new Vector3(-0.70f, 1.05f, 2.50f) - heroSpot.transform.position;
                heroSpot.transform.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);
                Light hl = heroSpot.AddComponent<Light>();
                hl.type = LightType.Spot;
                hl.color = new Color(1f, 0.84f, 0.62f);
                hl.intensity = 14f;
                hl.range = 7f;
                hl.spotAngle = 52f;
                hl.innerSpotAngle = 30f;
                hl.shadows = LightShadows.None;
            }

            // v20 dark-lighting fix: warm fill in front of the Dragon Cage so cage bars, tribute counter
            // and gold bell read clearly (the red eye light alone left the south wall crushed black).
            if (GameObject.Find("Dragon_CounterFillLight") == null)
            {
                CreateLight("Dragon_CounterFillLight", LightType.Point, new Vector3(1.35f, 2.45f, -1.95f), Vector3.zero, new Color(1.0f, 0.80f, 0.60f), 4.6f, 6.5f, stationDragon.transform);
            }

            // Final moody spotlight pass (dim directional fill, warm station pools) — modular preset
            WorkshopArtStylePreset.RetuneNamedLights();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ForgeTax] 工坊主场景已生成并加入 Build Settings：" + ScenePath + " — stylized art preset applied. 直接点击 Play 即可开玩！");
        }

        [MenuItem("ForgeTax/2. 配置 URP 暗黑工坊光照与微信构建预设", false, 2)]
        public static void ConfigureUrpAndWeChatPreset()
        {
            EnsureFolder(SettingsDir);
            string urpAssetPath = SettingsDir + "/ForgeTax_URP_Asset.asset";
            string rendererDataPath = SettingsDir + "/ForgeTax_URP_Renderer.asset";

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererDataPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererDataPath);
            }

            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                urpAsset.supportsHDR = true;
                urpAsset.msaaSampleCount = 2;
                urpAsset.renderScale = 1.0f;
                urpAsset.shadowDistance = 16f;
                AssetDatabase.CreateAsset(urpAsset, urpAssetPath);
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;

            // Recommended WeChat Mini Game WebGL PlayerSettings
            PlayerSettings.companyName = "ForgeTaxStudio";
            PlayerSettings.productName = "铁匠造剑铺";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.memorySize = 256;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ForgeTax] URP 渲染管线资产与微信小游戏 WebGL 构建预设配置完成！");
        }

        // -------------------- Builders & Helpers --------------------

        private static DiegeticWallProbBoard BuildWallProbBoard(Transform parent, Font font)
        {
            // Full Steam ForgeTax ft-2 / ft-5 World-Space Probability Board behind the anvil
            GameObject canvasObj = CreateWorldCanvas("WallProbBoard_Canvas", parent, new Vector3(-0.62f, 2.18f, 4.02f), Vector3.zero, new Vector2(920, 480), 0.00235f);
            AddPanelBg(canvasObj.transform, new Color(0.11f, 0.09f, 0.08f, 0.94f));

            DiegeticWallProbBoard board = canvasObj.AddComponent<DiegeticWallProbBoard>();

            // Row 1: Sword form name (left) + "+Level" (right) — verticalOverflow = Overflow so CJK line-height never truncates!
            board.swordNameText = AddText(canvasObj.transform, "SwordName", "粗铁剑胚", font, 40, TextAnchor.MiddleLeft, new Color(0.98f, 0.96f, 0.92f), new Vector2(-130, 186), new Vector2(580, 72));
            board.swordNameText.verticalOverflow = VerticalWrapMode.Overflow;
            board.swordLevelText = AddText(canvasObj.transform, "SwordLevel", "+0", font, 40, TextAnchor.MiddleRight, new Color(0.98f, 0.89f, 0.62f), new Vector2(315, 186), new Vector2(210, 72));
            board.swordLevelText.verticalOverflow = VerticalWrapMode.Overflow;
            board.headerText = AddText(canvasObj.transform, "HeaderSummary", "", font, 16, TextAnchor.MiddleCenter, new Color(0.75f, 0.72f, 0.68f, 0.0f), new Vector2(0, 224), new Vector2(840, 26));

            // Row 2: TRIBUTE VALUE + GREAT +2 / +X G · 2.5x (left)  |  Large Gold Value (right)
            board.tributeHeaderText = AddText(canvasObj.transform, "TributeHeader", "纳贡价值", font, 22, TextAnchor.MiddleLeft, new Color(0.70f, 0.66f, 0.60f), new Vector2(-240, 132), new Vector2(360, 36));
            board.tributeHeaderText.verticalOverflow = VerticalWrapMode.Overflow;
            board.tributeValueText = AddText(canvasObj.transform, "TributeValue", "320 G", font, 52, TextAnchor.MiddleRight, Color.white, new Vector2(180, 114), new Vector2(480, 86));
            board.tributeValueText.verticalOverflow = VerticalWrapMode.Overflow;

            board.greatBadgeText = AddText(canvasObj.transform, "GreatBadge", "大成功 +2", font, 26, TextAnchor.MiddleLeft, new Color(0.82f, 0.66f, 1.00f), new Vector2(-240, 92), new Vector2(360, 44));
            board.greatBadgeText.verticalOverflow = VerticalWrapMode.Overflow;
            board.greatBonusText = AddText(canvasObj.transform, "GreatBonus", "+192 G  ·  2.5x", font, 21, TextAnchor.MiddleLeft, new Color(0.92f, 0.89f, 0.84f), new Vector2(-240, 54), new Vector2(420, 40));
            board.greatBonusText.verticalOverflow = VerticalWrapMode.Overflow;

            // Row 3: Glowing green FRENZY label + timer/charge readout + 10-pip Frenzy bar (right)
            board.frenzyBannerText = AddText(canvasObj.transform, "FrenzyBanner", "入神", font, 28, TextAnchor.MiddleCenter, new Color(0.50f, 0.96f, 0.66f), new Vector2(10, 56), new Vector2(180, 36));
            board.frenzyBannerText.gameObject.SetActive(false);
            board.frenzyLabelText = AddText(canvasObj.transform, "FrenzyLabel", "0 / 10", font, 24, TextAnchor.MiddleRight, new Color(1.0f, 0.88f, 0.56f), new Vector2(280, 62), new Vector2(280, 30));

            board.frenzyPipImages = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                // Warm amber/gold bordered pip: outer border image + inner slot (larger & brighter than v16)
                GameObject border = new GameObject("FrenzyPipBorder_" + i);
                border.transform.SetParent(canvasObj.transform, false);
                RectTransform brt = border.AddComponent<RectTransform>();
                brt.sizeDelta = new Vector2(29, 23);
                brt.anchoredPosition = new Vector2(140 + i * 31, 30);
                Image bimg = border.AddComponent<Image>();
                bimg.color = new Color(0.82f, 0.62f, 0.28f, 0.95f);
                bimg.raycastTarget = false;

                GameObject pip = new GameObject("FrenzyPip_" + i);
                pip.transform.SetParent(border.transform, false);
                RectTransform rt = pip.AddComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(3, 3);
                rt.offsetMax = new Vector2(-3, -3);
                Image img = pip.AddComponent<Image>();
                img.color = new Color(0.50f, 0.37f, 0.17f, 0.96f);
                img.raycastTarget = false;
                board.frenzyPipImages[i] = img;
            }

            // Row 4: 5-column color-coded odds (破坏 / 损伤 / 维持 / 成功 / 大成功) — crisp big numbers, Overflow enabled!
            float colY = -44f;
            board.destroyPctText = AddText(canvasObj.transform, "Destroy", "破坏\n0.0%", font, 28, TextAnchor.MiddleCenter, new Color(1.00f, 0.42f, 0.36f), new Vector2(-340, colY), new Vector2(166, 92));
            board.damagePctText = AddText(canvasObj.transform, "Damage", "损伤\n0.0%", font, 28, TextAnchor.MiddleCenter, new Color(1.00f, 0.66f, 0.32f), new Vector2(-170, colY), new Vector2(166, 92));
            board.maintainPctText = AddText(canvasObj.transform, "Maintain", "维持\n0.0%", font, 28, TextAnchor.MiddleCenter, new Color(0.62f, 0.90f, 0.49f), new Vector2(0, colY), new Vector2(166, 92));
            board.successPctText = AddText(canvasObj.transform, "Success", "成功\n0.0%", font, 28, TextAnchor.MiddleCenter, new Color(0.48f, 0.83f, 1.00f), new Vector2(170, colY), new Vector2(166, 92));
            board.greatPctText = AddText(canvasObj.transform, "Great", "大成功\n0.0%", font, 28, TextAnchor.MiddleCenter, new Color(1.00f, 0.85f, 0.36f), new Vector2(340, colY), new Vector2(166, 92));
            board.destroyPctText.verticalOverflow = VerticalWrapMode.Overflow;
            board.damagePctText.verticalOverflow = VerticalWrapMode.Overflow;
            board.maintainPctText.verticalOverflow = VerticalWrapMode.Overflow;
            board.successPctText.verticalOverflow = VerticalWrapMode.Overflow;
            board.greatPctText.verticalOverflow = VerticalWrapMode.Overflow;

            // Row 5: Real 5-segment proportional horizontal color bar
            GameObject barContainer = CreateUiRect("ProbBar_Container", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -118), new Vector2(832, 26), new Vector2(0.5f, 0.5f));
            barContainer.AddComponent<Image>().color = new Color(0.06f, 0.05f, 0.05f, 0.95f);
            board.probBarContainer = barContainer.GetComponent<RectTransform>();
            board.probBarSegments = new Image[5];
            Color[] defaultSegColors = new Color[]
            {
                new Color(1.00f, 0.42f, 0.36f),
                new Color(1.00f, 0.66f, 0.32f),
                new Color(0.62f, 0.90f, 0.49f),
                new Color(0.48f, 0.83f, 1.00f),
                new Color(1.00f, 0.85f, 0.36f)
            };
            for (int i = 0; i < 5; i++)
            {
                GameObject seg = new GameObject("ProbSeg_" + i);
                seg.transform.SetParent(barContainer.transform, false);
                RectTransform srt = seg.AddComponent<RectTransform>();
                srt.anchorMin = new Vector2(i * 0.2f, 0f);
                srt.anchorMax = new Vector2((i + 1) * 0.2f, 1f);
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;
                Image simg = seg.AddComponent<Image>();
                simg.color = defaultSegColors[i];
                board.probBarSegments[i] = simg;
            }

            // Bottom status line (only used for frenzy / preheat shield states; idle text removed).
            board.statusBadgeText = AddText(canvasObj.transform, "StatusBadge", "", font, 20, TextAnchor.MiddleCenter, new Color(0.78f, 0.80f, 0.84f), new Vector2(0, -182), new Vector2(840, 38));
            return board;
        }

        private static DiegeticCalendarBoard BuildCalendarBoard(Transform parent, Font font)
        {
            // Full-month handwritten parchment page (matches docs/original_refs/ref_01_anvil.jpg & ugc_01.jpg)
            GameObject canvasObj = CreateWorldCanvas("Calendar_Canvas", parent, CalendarCanvasPosition, Vector3.zero, new Vector2(740, 580), CalendarCanvasScale);

            DiegeticCalendarBoard cal = canvasObj.AddComponent<DiegeticCalendarBoard>();
            PopulateCalendarBoardCanvas(canvasObj, cal, font);
            return cal;
        }

        // Paper placement matched to docs/original_refs/ref_01_anvil.jpg from the anvil viewpoint:
        // the sheet is larger and shifted up/left so its top and left edges run off-screen, as in the original.
        public const float DayNumberRectWidth = 71f;
        public const float DayNumberRectHeight = 49f;
        public const float CalendarColumnPitch = 98f;

        public static readonly Vector3 CalendarCanvasPosition = new Vector3(-3.23f, 2.47f, 4.02f);
        public const float CalendarCanvasScale = 0.00240f;

        public static void PopulateCalendarBoardCanvas(GameObject canvasObj, DiegeticCalendarBoard cal, Font font)
        {
            RectTransform canvasRt = canvasObj.GetComponent<RectTransform>();
            if (canvasRt != null)
            {
                canvasRt.sizeDelta = new Vector2(740, 580);
                canvasRt.localPosition = new Vector3(canvasRt.localPosition.x, canvasRt.localPosition.y, CalendarCanvasPosition.z);
                canvasRt.anchoredPosition = new Vector2(CalendarCanvasPosition.x, CalendarCanvasPosition.y);
                canvasRt.localScale = Vector3.one * CalendarCanvasScale;
                canvasRt.localRotation = Quaternion.identity;
            }

            // Single aged parchment paper sheet (NO grid cells, NO colored blocks, NO header bar, NO endless text)
            GameObject paperObj = new GameObject("PaperSheet");
            paperObj.transform.SetParent(canvasObj.transform, false);
            RectTransform paperRt = paperObj.AddComponent<RectTransform>();
            paperRt.anchorMin = Vector2.zero;
            paperRt.anchorMax = Vector2.one;
            paperRt.offsetMin = Vector2.zero;
            paperRt.offsetMax = Vector2.zero;
            Image paperImg = paperObj.AddComponent<Image>();
            paperImg.sprite = DiegeticCalendarBoard.GetPaperSheetSprite();
            paperImg.color = Color.white;
            paperImg.raycastTarget = false;
            cal.paperSheetImage = paperImg;

            int cols = DiegeticCalendarBoard.CalendarColumns;   // 7
            int rows = DiegeticCalendarBoard.CalendarRows;      // 5
            int maxDays = DiegeticCalendarBoard.MaxMonthDays;   // 31

            float startX = -294f;
            float startY = 216f;
            float stepX = 98f;
            float stepY = 108f;

            Sprite underlineSprite = DiegeticCalendarBoard.GetSlotUnderlineSprite();
            Sprite startCircleSprite = DiegeticCalendarBoard.GetStartCircleSprite();
            Sprite currentCircleSprite = DiegeticCalendarBoard.GetCurrentDayCircleSprite();
            Sprite crossSprite = DiegeticCalendarBoard.GetRedCrossSprite();
            Sprite scaleSprite = DiegeticCalendarBoard.GetMerchantVisitScaleSprite();

            // Faint dashed horizontal underline under all 5 rows x 7 columns (matches ref_01_anvil.jpg & ugc_01.jpg)
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    GameObject dashObj = new GameObject($"RowDash_{r}_{c}");
                    dashObj.transform.SetParent(canvasObj.transform, false);
                    RectTransform dashRt = dashObj.AddComponent<RectTransform>();
                    dashRt.sizeDelta = new Vector2(66, 6);
                    dashRt.anchoredPosition = new Vector2(startX + c * stepX, startY - r * stepY - 46f);
                    Image dashImg = dashObj.AddComponent<Image>();
                    dashImg.sprite = underlineSprite;
                    dashImg.color = Color.white;
                    dashImg.raycastTarget = false;
                }
            }

            cal.daySlotRoots = new GameObject[maxDays];
            cal.dayNumberImages = new Image[maxDays];
            cal.startCircleImages = new Image[maxDays];
            cal.currentDayCircleImages = new Image[maxDays];
            cal.pastDayCrossImages = new Image[maxDays];
            cal.merchantVisitIconImages = new Image[maxDays];

            for (int i = 0; i < maxDays; i++)
            {
                int col = i % cols;
                int row = i / cols;
                int dayNum = i + 1;

                // Pure RectTransform container (NO cell background Image / NO colored block)
                GameObject slot = new GameObject("Day_" + dayNum);
                slot.transform.SetParent(canvasObj.transform, false);
                RectTransform rt = slot.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(92, 98);
                rt.anchoredPosition = new Vector2(startX + col * stepX, startY - row * stepY);
                cal.daySlotRoots[i] = slot;

                // Handwritten ink number sprite (1..31, WeChat-safe)
                GameObject numObj = new GameObject("DayNumImg");
                numObj.transform.SetParent(slot.transform, false);
                RectTransform numRt = numObj.AddComponent<RectTransform>();
                numRt.sizeDelta = new Vector2(DayNumberRectWidth, DayNumberRectHeight);
                numRt.anchoredPosition = new Vector2(0, 8);
                float tilt = ((dayNum * 17) % 7 - 3) * 0.65f;
                numRt.localEulerAngles = new Vector3(0, 0, tilt);
                Image numImg = numObj.AddComponent<Image>();
                numImg.sprite = DiegeticCalendarBoard.GetHandwrittenDayNumberSprite(dayNum);
                numImg.color = Color.white;
                numImg.raycastTarget = false;
                cal.dayNumberImages[i] = numImg;

                // Hand-drawn red START circle (replaces number on run-start date)
                GameObject startObj = new GameObject("StartCircleImg");
                startObj.transform.SetParent(slot.transform, false);
                RectTransform startRt = startObj.AddComponent<RectTransform>();
                startRt.sizeDelta = new Vector2(92, 92);
                startRt.anchoredPosition = new Vector2(0, 4);
                startRt.localEulerAngles = new Vector3(0, 0, -4f);
                Image startImg = startObj.AddComponent<Image>();
                startImg.sprite = startCircleSprite;
                startImg.color = Color.white;
                startImg.raycastTarget = false;
                startObj.SetActive(dayNum == 1);
                cal.startCircleImages[i] = startImg;
                if (dayNum == 1) numObj.SetActive(false);

                // Hand-drawn red circle around current day (matches ugc_01.jpg cell 30)
                GameObject curObj = new GameObject("CurrentDayCircleImg");
                curObj.transform.SetParent(slot.transform, false);
                RectTransform curRt = curObj.AddComponent<RectTransform>();
                curRt.sizeDelta = new Vector2(84, 84);
                curRt.anchoredPosition = new Vector2(0, 6);
                float curTilt = ((dayNum * 11) % 7 - 3) * 1.2f;
                curRt.localEulerAngles = new Vector3(0, 0, curTilt);
                Image curImg = curObj.AddComponent<Image>();
                curImg.sprite = currentCircleSprite;
                curImg.color = Color.white;
                curImg.raycastTarget = false;
                curObj.SetActive(false);
                cal.currentDayCircleImages[i] = curImg;

                // Teal-blue balance-scale icon under merchant-visit days (contract days 3, 6, 9, ...)
                GameObject iconObj = new GameObject("MerchantScaleImg");
                iconObj.transform.SetParent(slot.transform, false);
                RectTransform iconRt = iconObj.AddComponent<RectTransform>();
                iconRt.sizeDelta = new Vector2(38, 38);
                iconRt.anchoredPosition = new Vector2(0, -24);
                Image iconImg = iconObj.AddComponent<Image>();
                iconImg.sprite = scaleSprite;
                iconImg.color = Color.white;
                iconImg.raycastTarget = false;
                iconObj.SetActive(DiegeticCalendarBoard.IsMerchantVisitContractDay(dayNum));
                cal.merchantVisitIconImages[i] = iconImg;

                // Hand-drawn red X over past days
                GameObject crossObj = new GameObject("PastCrossImg");
                crossObj.transform.SetParent(slot.transform, false);
                RectTransform crossRt = crossObj.AddComponent<RectTransform>();
                crossRt.sizeDelta = new Vector2(74, 82);
                crossRt.anchoredPosition = new Vector2(0, 6);
                float crossTilt = ((dayNum * 13) % 9 - 4) * 1.1f;
                crossRt.localEulerAngles = new Vector3(0, 0, crossTilt);
                Image crossImg = crossObj.AddComponent<Image>();
                crossImg.sprite = crossSprite;
                crossImg.color = Color.white;
                crossImg.raycastTarget = false;
                crossObj.SetActive(false);
                cal.pastDayCrossImages[i] = crossImg;
            }
        }

        private static DragonAltarStation BuildDragonAltarUi(GameObject stationRoot, Renderer eyeRenderer, Light eyeLight, Transform pupil, Renderer[] claws, Font font)
        {
            DragonAltarStation st = stationRoot.AddComponent<DragonAltarStation>();
            st.dragonEyeRenderer = eyeRenderer;
            st.dragonEyeLight = eyeLight;
            st.dragonPupilTransform = pupil;
            st.clawMarkRenderers = claws;

            GameObject canvasObj = CreateWorldCanvas("TributeSign_Canvas", stationRoot.transform, new Vector3(1.55f, 0.56f, -2.18f), new Vector3(24f, 180f, 0f), new Vector2(680, 260), 0.0022f);
            AddPanelBg(canvasObj.transform, new Color(0.16f, 0.10f, 0.07f, 0.95f));
            st.tributeSignText = AddText(canvasObj.transform, "TributeTarget", "今日巨龙贡额\n1,800 G", font, 28, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f), new Vector2(0, 62), new Vector2(640, 96));
            st.altarStatusText = AddText(canvasObj.transform, "AltarStatus", "贡台剑值：0 G", font, 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0, -56), new Vector2(640, 110));
            return st;
        }

        private static VendingMachineStation BuildVendingUi(GameObject stationRoot, Font font)
        {
            VendingMachineStation st = stationRoot.AddComponent<VendingMachineStation>();
            GameObject canvasObj = CreateWorldCanvas("VendingDisplay_Canvas", stationRoot.transform, new Vector3(-1.68f, 1.65f, -3.08f), new Vector3(0f, 180f, 0f), new Vector2(620, 560), 0.0026f);
            AddPanelBg(canvasObj.transform, new Color(0.10f, 0.15f, 0.13f, 0f));

            AddText(canvasObj.transform, "Header", "遗物售卖机（仅收实体剑 · 不收金币）", font, 22, TextAnchor.MiddleCenter, new Color(0.55f, 0.88f, 1f), new Vector2(0, 238), new Vector2(580, 42));
            st.swordCoinCounterText = AddText(canvasObj.transform, "CoinCounter", "00", font, 46, TextAnchor.MiddleCenter, new Color(0.32f, 1f, 0.45f), new Vector2(-190, 165), new Vector2(150, 74));
            st.rerollPriceText = AddText(canvasObj.transform, "RerollPrice", "金币刷新：150 G", font, 22, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f), new Vector2(95, 165), new Vector2(340, 56));

            int shopSlots = VendingMachineStation.MaxShopSlots;
            st.bayTitleTexts = new Text[shopSlots];
            st.bayDescTexts = new Text[shopSlots];
            st.bayRoots = new GameObject[shopSlots];
            st.shopSlotHitVolumes = new GameObject[shopSlots];
            st.shopSlotInteractables = new WorkshopInteractable[shopSlots];
            for (int i = 0; i < shopSlots; i++)
            {
                Vector2 c = ShopSlotCanvasCenter(i);
                Vector2 sz = ShopSlotCanvasSize(i);
                GameObject bay = CreateUiRect("ShopBay_" + i, canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), c, sz, new Vector2(0.5f, 0.5f));
                AddPanelBg(bay.transform, new Color(0.12f, 0.16f, 0.32f, 0f));
                Image bayBg = bay.GetComponent<Image>();
                if (bayBg != null) bayBg.raycastTarget = false;

                Text title = AddText(bay.transform, "BayTitle_" + i, $"[{i + 1}] 遗物", font, 19, TextAnchor.MiddleCenter, new Color(0.98f, 0.92f, 0.65f), new Vector2(0, sz.y * 0.5f - 30f), new Vector2(sz.x - 8f, 54f));
                title.horizontalOverflow = HorizontalWrapMode.Wrap;
                title.verticalOverflow = VerticalWrapMode.Truncate;
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 12;
                title.resizeTextMaxSize = 19;
                title.raycastTarget = false;

                Text desc = AddText(bay.transform, "BayDesc_" + i, "效果说明", font, 15, TextAnchor.UpperCenter, new Color(0.80f, 0.85f, 0.90f), new Vector2(0, -26f), new Vector2(sz.x - 10f, sz.y - 66f));
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.verticalOverflow = VerticalWrapMode.Truncate;
                desc.resizeTextForBestFit = true;
                desc.resizeTextMinSize = 10;
                desc.resizeTextMaxSize = 15;
                desc.raycastTarget = false;

                st.bayRoots[i] = bay;
                st.bayTitleTexts[i] = title;
                st.bayDescTexts[i] = desc;

                GameObject hit = GameObject.Find("ShopSlot_" + i);
                if (hit != null)
                {
                    st.shopSlotHitVolumes[i] = hit;
                    st.shopSlotInteractables[i] = hit.GetComponent<WorkshopInteractable>();
                }
            }

            GameObject ghostCanvas = CreateWorldCanvas("GhostSign_Canvas", stationRoot.transform, new Vector3(2.85f, 2.25f, -1.75f), new Vector3(0f, 90f, 0f), new Vector2(460, 160), 0.0026f);
            AddPanelBg(ghostCanvas.transform, new Color(0.06f, 0.08f, 0.14f, 0.90f));
            st.ghostCornerStatusText = AddText(ghostCanvas.transform, "GhostStatus", "幽灵商人（每3天到访）", font, 22, TextAnchor.MiddleCenter, new Color(0.55f, 0.82f, 1f), Vector2.zero, new Vector2(430, 130));
            return st;
        }

        /// <summary>Creates an always-active, renderer-less child with a BoxCollider + WorkshopInteractable under an anchor root.</summary>
        private static GameObject CreateInteractHitVolume(Transform anchorRoot, string name, Vector3 localCenter, Vector3 size, InteractableKind kind, int slotIndex, string displayName, string actionHint)
        {
            GameObject hit = new GameObject(name);
            hit.transform.SetParent(anchorRoot, false);
            hit.transform.localPosition = localCenter;
            BoxCollider bc = hit.AddComponent<BoxCollider>();
            bc.size = size;
            AddInteractable(hit, kind, slotIndex, displayName, actionHint);
            return hit;
        }

        // Vending display canvas local layout (620x560 units, scale 0.0026). Top row slots 0..3, bottom row slots 4..6.
        private static Vector2 ShopSlotCanvasCenter(int slot)
        {
            if (slot < 4) return new Vector2(-228f + slot * 152f, 62f);
            return new Vector2(-152f + (slot - 4) * 152f, -142f);
        }

        private static Vector2 ShopSlotCanvasSize(int slot)
        {
            return new Vector2(146f, slot < 4 ? 190f : 196f);
        }

        private static void AddInteractable(GameObject obj, InteractableKind kind, int slotIndex, string displayName, string actionHint)
        {
            if (obj == null) return;
            WorkshopInteractable wi = obj.GetComponent<WorkshopInteractable>();
            if (wi == null) wi = obj.AddComponent<WorkshopInteractable>();
            wi.kind = kind;
            wi.slotIndex = slotIndex;
            wi.displayName = displayName;
            wi.actionHint = actionHint;
        }

        private static StarterRelicTableStation BuildStarterRelicTable(Material matWood, Material matStone, Material matBrass, Font font)
        {
            // 1:1 Steam West Wall 2-Tier 8-Slot Wooden Relic Shelf + 抽签表 (NO fake pedestal beside Anvil's right hand!)
            GameObject root = new GameObject("Station_StarterRelicTable");
            root.transform.position = new Vector3(-3.72f, 0f, 1.35f);
            root.transform.eulerAngles = new Vector3(0f, -90f, 0f);

            StarterRelicTableStation st = root.AddComponent<StarterRelicTableStation>();
            st.tableVisualRoot = root;

            // 2-Tier Wooden 8-Slot Relic Shelf (4 slots top tier at y=1.34f, 4 slots bottom tier at y=0.72f)
            CreatePrimitive("RelicShelf_TopPlank", PrimitiveType.Cube, root.transform, new Vector3(0f, 1.30f, 0f), new Vector3(2.38f, 0.08f, 0.56f), matWood);
            CreatePrimitive("RelicShelf_BotPlank", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.68f, 0f), new Vector3(2.38f, 0.08f, 0.56f), matWood);
            CreatePrimitive("RelicShelf_PostL", PrimitiveType.Cube, root.transform, new Vector3(-1.08f, 0.70f, 0f), new Vector3(0.12f, 1.40f, 0.46f), matWood);
            CreatePrimitive("RelicShelf_PostR", PrimitiveType.Cube, root.transform, new Vector3(1.08f, 0.70f, 0f), new Vector3(0.12f, 1.40f, 0.46f), matWood);
            for (int tier = 0; tier < 2; tier++)
            {
                float py = tier == 0 ? 1.355f : 0.735f;
                for (int sl = 0; sl < 4; sl++)
                {
                    float px = -0.84f + sl * 0.56f;
                    if (tier == 0 && sl < 3) continue; // v19 P0: starter slots use their own flat StarterRelicPad
                    CreatePrimitive($"RelicPad_T{tier}_S{sl}", PrimitiveType.Cube, root.transform, new Vector3(px, py, 0f), new Vector3(0.46f, 0.025f, 0.42f), matStone);
                }
            }

            // Beige Paper 抽签表 (Draw-Lots Table) pinned to brick wall directly above the 8-slot Relic Shelf
            GameObject lotsCanvas = CreateWorldCanvas("DrawLotsChart_Canvas", root.transform, new Vector3(-0.18f, 2.40f, 0.28f), Vector3.zero, new Vector2(720, 440), 0.0022f, true);
            AddPanelBg(lotsCanvas.transform, new Color(0.84f, 0.80f, 0.72f, 0.96f));
            AddText(lotsCanvas.transform, "LotsHeader", "抽签表", font, 34, TextAnchor.MiddleLeft, new Color(0.16f, 0.14f, 0.12f), new Vector2(-240, 175), new Vector2(200, 50));
            AddText(lotsCanvas.transform, "LotsLegend", "× 移除   + 增加", font, 20, TextAnchor.MiddleRight, new Color(0.32f, 0.28f, 0.24f), new Vector2(180, 175), new Vector2(260, 40));
            string[] lotRows = new string[]
            {
                "破坏   □□□□□□□□□              9",
                "损伤   □□□                      3",
                "维持   □□□□□                  5",
                "成功   □□□□□□□□□□□         11",
                "大成功 □□                       2"
            };
            for (int r = 0; r < lotRows.Length; r++)
            {
                AddText(lotsCanvas.transform, "LotRow_" + r, lotRows[r], font, 24, TextAnchor.MiddleLeft, new Color(0.20f, 0.18f, 0.16f), new Vector2(0, 105 - r * 54), new Vector2(640, 44));
            }
            AddText(lotsCanvas.transform, "LotsFooter", "共 30 张 · 强化风险体现在铁砧概率板上", font, 18, TextAnchor.MiddleLeft, new Color(0.36f, 0.32f, 0.28f), new Vector2(0, -172), new Vector2(640, 36));

            // Warm shelf sign
            GameObject signCanvas = CreateWorldCanvas("StarterTableSign_Canvas", root.transform, new Vector3(0f, 0.44f, -0.30f), Vector3.zero, new Vector2(560, 82), 0.0020f, true);
            st.tableSignRoot = signCanvas;
            signCanvas.SetActive(false); // v19 P0: remove half-clipped wooden shelf front sign
            AddPanelBg(signCanvas.transform, new Color(0.12f, 0.09f, 0.06f, 0.92f));
            st.tableSignText = AddText(signCanvas.transform, "SignTitle", "第 1 天 · 遗物展示架（选 1 件）", font, 24, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.38f), Vector2.zero, new Vector2(540, 68));

            Color[] crystalColors = new Color[]
            {
                new Color(1.0f, 0.72f, 0.24f),
                new Color(0.36f, 0.86f, 1.0f),
                new Color(0.86f, 0.46f, 1.0f)
            };

            st.pedestalRoots = new GameObject[3];
            st.floatingCrystals = new Transform[3];
            st.crystalRenderers = new Renderer[3];
            st.pedestalLights = new Light[3];
            st.nameTexts = new Text[3];
            st.descTexts = new Text[3];
            st.interactables = new WorkshopInteractable[3];

            for (int i = 0; i < 3; i++)
            {
                float x = -0.84f + i * 0.56f;
                GameObject ped = new GameObject("StarterRelicPedestal_" + i);
                ped.transform.SetParent(root.transform, false);
                ped.transform.localPosition = new Vector3(x, 1.37f, 0f);

                // Generous collider for easy mobile tap & aim
                BoxCollider col = ped.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.42f, 0f);
                col.size = new Vector3(0.48f, 0.92f, 0.48f);
                AddInteractable(ped, InteractableKind.StarterRelic, i, $"初始遗物 {i + 1}", "点击拿取此初始遗物");

                // Ornate multi-tier dark-stone & aged-brass pedestal
                // v19 P0: thin flat dark-wood square pad (0.28 x 0.025 x 0.28) resting flush on the top shelf surface (y=1.34).
                // ped origin is at y=1.37 -> pad occupies local y -0.03..-0.005 (top = world 1.365).
                GameObject starterPad = CreatePrimitive("StarterRelicPad_" + i, PrimitiveType.Cube, ped.transform, new Vector3(0f, -0.0175f, 0f), new Vector3(0.28f, 0.025f, 0.28f), matWood);
                Collider starterPadCol = starterPad.GetComponent<Collider>();
                if (starterPadCol != null) UnityEngine.Object.DestroyImmediate(starterPadCol);

                // Crafted distinct 3D fantasy blacksmith relic artifact (NOT a crude octahedron on a grey can!)
                Material matCore = CreateUrpMaterial("Mat_StarterRelicCore_" + i, crystalColors[i], 0.25f, 0.45f, crystalColors[i] * 1.85f);
                Material matRelicIron = CreateUrpMaterial("Mat_StarterRelicIron_" + i, new Color(0.32f, 0.34f, 0.38f), 0.35f, 0.22f);
                BindPbrMaps(matRelicIron, "metal", 0.35f, 0.22f, new Vector2(2f, 2f), 0.28f);
                GameObject artifact = CreateCraftedRelicArtifact(i, ped.transform, new Vector3(0f, 0f, 0f), matRelicIron, matBrass, matStone, matCore, out Renderer coreRenderer);

                // Local-space point light illuminating this pedestal on Station_StarterRelicTable
                Light pedLight = CreateLocalLight("RelicLight_" + i, LightType.Point, new Vector3(0f, 0.50f, -0.26f), Color.Lerp(crystalColors[i], new Color(1f, 0.86f, 0.62f), 0.45f), 1.4f, 2.6f, ped.transform);

                // Crisp world-space Chinese plaque above artifact (pre-populated with real starter relic fallback; live-updated on Frame 1)
                RelicDef previewDef = i < ForgeData.Relics.Length ? ForgeData.Relics[i] : null;
                string defaultName = previewDef != null ? previewDef.Name : "工坊遗物";
                string defaultDesc = previewDef != null ? previewDef.ShortDesc : "点击底座拿取此遗物";

                // Name-only 3D plaque: big crisp relic name, BestFit, clean padding (full effect lives in the 2D inspect card)
                GameObject plaque = CreateWorldCanvas("RelicPlaque_" + i, ped.transform, new Vector3(0f, 0.74f, -0.02f), Vector3.zero, new Vector2(320, 92), 0.00175f, true);
                AddPanelBg(plaque.transform, new Color(0.08f, 0.07f, 0.09f, 0.92f));
                Text nameTxt = AddText(plaque.transform, "RelicName", defaultName, font, 44, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.40f), Vector2.zero, new Vector2(296f, 76f));
                nameTxt.resizeTextForBestFit = true;
                nameTxt.resizeTextMinSize = 26;
                nameTxt.resizeTextMaxSize = 46;
                nameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                nameTxt.verticalOverflow = VerticalWrapMode.Truncate;
                Text descTxt = null;
                plaque.SetActive(false); // v19 P0: no permanent floating name plaques (names live in the 2D inspect card)

                st.pedestalRoots[i] = ped;
                st.floatingCrystals[i] = artifact.transform;
                st.crystalRenderers[i] = coreRenderer;
                st.pedestalLights[i] = pedLight;
                st.nameTexts[i] = nameTxt;
                st.descTexts[i] = descTxt;
                st.interactables[i] = ped.GetComponent<WorkshopInteractable>();
            }

            return st;
        }

        private static GameObject Instantiate3DSword(
            Transform parent, string name,
            Material matBlade, Material matBrass, Material matLeather,
            Vector3 localPos, Vector3 localEuler, Vector3 localScale)
        {
            const string swordPath = "Assets/_Project/Models/Sword.obj";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(swordPath);
            GameObject inst;
            if (prefab != null)
            {
                inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
                inst.name = name;
                inst.transform.localPosition = localPos;
                inst.transform.localEulerAngles = localEuler;
                inst.transform.localScale = localScale;
                foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = mr.gameObject.name.ToLowerInvariant();
                    if (n.Contains("guard") || n.Contains("pommel")) mr.sharedMaterial = matBrass;
                    else if (n.Contains("grip") || n.Contains("handle")) mr.sharedMaterial = matLeather;
                    else mr.sharedMaterial = matBlade;
                }
            }
            else
            {
                inst = new GameObject(name);
                inst.transform.SetParent(parent, false);
                inst.transform.localPosition = localPos;
                inst.transform.localEulerAngles = localEuler;
                inst.transform.localScale = localScale;
                CreatePrimitive("Blade", PrimitiveType.Cube, inst.transform, new Vector3(0.32f, 0f, 0f), new Vector3(1.12f, 0.03f, 0.11f), matBlade);
                CreatePrimitive("Crossguard", PrimitiveType.Cube, inst.transform, new Vector3(-0.24f, 0f, 0f), new Vector3(0.06f, 0.05f, 0.34f), matBrass);
                CreatePrimitive("Grip", PrimitiveType.Cylinder, inst.transform, new Vector3(-0.44f, 0f, 0f), new Vector3(0.045f, 0.18f, 0.045f), matLeather, new Vector3(0f, 0f, 90f));
            }
            return inst;
        }

        private static void BuildDragonAltar3DSwordsAndClaw(
            Transform barsRoot,
            DragonAltarStation station,
            Transform bellTransform,
            Transform barsFallbackPivot,
            Material matBlade,
            Material matBrass,
            Material matLeather,
            Material matDarkIron,
            Material matBoneTalon)
        {
            if (barsRoot == null || station == null) return;

            // 1. Unscaled AltarSwordMount sibling of AltarTable (NOT parented to non-uniformly scaled AltarTable!)
            GameObject mountObj = new GameObject("AltarSwordMount");
            mountObj.transform.SetParent(barsRoot, false);
            mountObj.transform.localPosition = new Vector3(0.26f, 0.905f, -1.02f);
            mountObj.transform.localEulerAngles = Vector3.zero;
            mountObj.transform.localScale = Vector3.one;

            station.altarSwordMount = mountObj.transform;
            station.altarSwordObjects = new GameObject[3];
            // Place up to 3 physical 3D swords cleanly resting across the wooden altar counter,
            // angled gently toward the player at eye level so blade, crossguard & hilt silhouette are unmistakable.
            // v22 P1-3: rolled so the broad flat of the blade faces the standing player (-Z local = toward player),
            // lying diagonally across the counter with the blade angled slightly upward.
            Vector3[] swordOffsets = new Vector3[]
            {
                new Vector3(0.00f, 0.02f,  0.02f),
                new Vector3(0.06f, 0.02f, -0.24f),
                new Vector3(-0.06f, 0.02f, 0.26f)
            };
            Vector3[] swordEulers = new Vector3[]
            {
                new Vector3(-55f, 16f, 0f),
                new Vector3(-55f, 22f, 0f),
                new Vector3(-55f, 10f, 0f)
            };
            for (int i = 0; i < 3; i++)
            {
                GameObject sw = Instantiate3DSword(
                    mountObj.transform,
                    "AltarSword3D_" + i,
                    matBlade, matBrass, matLeather,
                    swordOffsets[i],
                    swordEulers[i],
                    Vector3.one * 1.0f);
                sw.SetActive(false);
                station.altarSwordObjects[i] = sw;
            }

            // 2. v22: DragonClaw.obj - continuous lofted, faceted dark slate-grey reptilian forepaw
            //    (tools/generate_dragon_claw.py): tapered forearm + arched palm + 4 continuous fingers + 4 curved talons.
            Material matDragonScale = EnsureDragonMaterial("Mat_DragonScale", DragonScaleColor, 0.08f, 0.18f, Color.black);
            if (matDragonScale.HasProperty("_AlbedoGain")) matDragonScale.SetFloat("_AlbedoGain", 1.0f);
            Material matDragonTalon = EnsureDragonMaterial("Mat_DragonTalon", DragonTalonColor, 0.12f, 0.25f, Color.black);

            GameObject clawRoot = new GameObject("DragonClawRig");
            clawRoot.transform.SetParent(barsRoot, false);
            clawRoot.transform.localPosition = new Vector3(0.14f, 1.38f, 0.78f);
            clawRoot.transform.localEulerAngles = Vector3.zero;
            clawRoot.transform.localScale = Vector3.one;

            GameObject clawPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/DragonClaw.obj");
            if (clawPrefab != null)
            {
                GameObject clawMesh = (GameObject)PrefabUtility.InstantiatePrefab(clawPrefab, clawRoot.transform);
                if (clawMesh == null) clawMesh = UnityEngine.Object.Instantiate(clawPrefab, clawRoot.transform);
                clawMesh.name = "DragonClaw_Model";
                clawMesh.transform.localPosition = Vector3.zero;
                clawMesh.transform.localRotation = Quaternion.identity;
                clawMesh.transform.localScale = Vector3.one;
                foreach (MeshRenderer mr in clawMesh.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = mr.gameObject.name.ToLowerInvariant().Contains("talon") ? matDragonTalon : matDragonScale;
                }
            }
            else
            {
                Debug.LogError("[WorkshopSceneBuilder] Assets/_Project/Models/DragonClaw.obj missing");
            }
            station.clawFingerPivots = new Transform[0];

            // Warm crimson-amber rim/backlight from inside the cage, aimed out through the bars at the claw & altar.
            GameObject rimObj = new GameObject("DragonCage_RimLight");
            rimObj.transform.SetParent(barsRoot, false);
            // Subtle warm-amber grazing rim from behind/above the bars (lights the back/top ridges, not the front of the hand).
            rimObj.transform.localPosition = new Vector3(0.05f, 2.45f, 1.15f);
            rimObj.transform.localRotation = Quaternion.LookRotation(new Vector3(0.12f, 1.25f, -0.55f) - new Vector3(0.05f, 2.45f, 1.15f), Vector3.up);
            Light rim = rimObj.AddComponent<Light>();
            rim.type = LightType.Spot;
            rim.color = new Color(1.0f, 0.62f, 0.32f);
            rim.intensity = 0f;
            rim.range = 4.6f;
            rim.spotAngle = 60f;
            rim.innerSpotAngle = 40f;
            rim.shadows = LightShadows.None;
            station.dragonCageRimLight = rim;

            // v22 P1-3: focused warm-amber accent on the altar sword so blade & brass guard pop off the dark wood.
            GameObject accentObj = new GameObject("AltarSword_AccentLight");
            accentObj.transform.SetParent(barsRoot, false);
            accentObj.transform.localPosition = new Vector3(0.55f, 2.35f, -1.95f);
            accentObj.transform.localRotation = Quaternion.LookRotation(new Vector3(0.26f, 0.98f, -1.02f) - new Vector3(0.55f, 2.35f, -1.95f), Vector3.up);
            Light accent = accentObj.AddComponent<Light>();
            accent.type = LightType.Spot;
            accent.color = new Color(1.0f, 0.80f, 0.55f);
            accent.intensity = 13.0f;
            accent.range = 3.2f;
            accent.spotAngle = 58f;
            accent.innerSpotAngle = 22f;
            accent.shadows = LightShadows.None;
            station.altarSwordAccentLight = accent;

            clawRoot.SetActive(false);
            station.dragonClawRig = clawRoot.transform;
            station.tributeBellTransform = bellTransform;
            station.ironBarsPivot = barsFallbackPivot;
        }

        private static SwordRackStation BuildSwordRack(
            Material matWood, Material matBlade, Material matBrass, Material matLeather,
            Material matIron, Material matPitchBlack)
        {
            GameObject rack = new GameObject("Station_SwordRack");
            rack.transform.position = new Vector3(-3.72f, 0f, -1.45f);
            rack.transform.eulerAngles = new Vector3(0f, -90f, 0f);

            // Base rack fallback collider (slotIndex = -1 so aiming at empty rack returns held sword cleanly)
            BoxCollider col = rack.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.45f, 0.04f);
            col.size = new Vector3(1.82f, 0.90f, 0.52f);
            AddInteractable(rack, InteractableKind.SwordRack, -1, "工坊剑架", "拿起或放回铁剑");

            // Matte dark wooden upright sword stand (back-mounted support frame at z=+0.18 so both sword rows sit cleanly in front)
            CreatePrimitive("Rack_Base", PrimitiveType.Cube, rack.transform, new Vector3(0f, 0.08f, 0f), new Vector3(1.82f, 0.16f, 0.52f), matWood);
            CreatePrimitive("Rack_PostL", PrimitiveType.Cube, rack.transform, new Vector3(-0.84f, 0.85f, 0.18f), new Vector3(0.10f, 1.56f, 0.12f), matWood);
            CreatePrimitive("Rack_PostR", PrimitiveType.Cube, rack.transform, new Vector3(0.84f, 0.85f, 0.18f), new Vector3(0.10f, 1.56f, 0.12f), matWood);
            CreatePrimitive("Rack_BarTop", PrimitiveType.Cube, rack.transform, new Vector3(0f, 1.24f, 0.18f), new Vector3(1.70f, 0.08f, 0.08f), matWood);
            CreatePrimitive("Rack_BarMid", PrimitiveType.Cube, rack.transform, new Vector3(0f, 0.56f, 0.18f), new Vector3(1.70f, 0.08f, 0.08f), matWood);

            // West-wall Daily Sword Delivery Chute / Hatch directly above the sword rack
            GameObject chute = new GameObject("Station_SwordChute");
            chute.transform.SetParent(rack.transform, false);
            chute.transform.localPosition = new Vector3(0f, 2.02f, 0.18f);
            CreatePrimitive("Chute_Opening", PrimitiveType.Cube, chute.transform, new Vector3(0f, 0f, 0.02f), new Vector3(1.06f, 0.42f, 0.12f), matPitchBlack);
            CreatePrimitive("Chute_FrameTop", PrimitiveType.Cube, chute.transform, new Vector3(0f, 0.25f, -0.04f), new Vector3(1.22f, 0.09f, 0.18f), matIron);
            CreatePrimitive("Chute_FrameBot", PrimitiveType.Cube, chute.transform, new Vector3(0f, -0.25f, -0.06f), new Vector3(1.22f, 0.09f, 0.24f), matIron);
            CreatePrimitive("Chute_FrameL", PrimitiveType.Cube, chute.transform, new Vector3(-0.57f, 0f, -0.04f), new Vector3(0.09f, 0.56f, 0.18f), matIron);
            CreatePrimitive("Chute_FrameR", PrimitiveType.Cube, chute.transform, new Vector3(0.57f, 0f, -0.04f), new Vector3(0.09f, 0.56f, 0.18f), matIron);
            CreatePrimitive("Chute_Lip", PrimitiveType.Cube, chute.transform, new Vector3(0f, -0.32f, -0.22f), new Vector3(1.12f, 0.05f, 0.28f), matIron, new Vector3(24f, 0f, 0f));

            GameObject hatchPivot = new GameObject("Chute_HatchDoor");
            hatchPivot.transform.SetParent(chute.transform, false);
            hatchPivot.transform.localPosition = new Vector3(0f, 0.20f, -0.10f);
            CreatePrimitive("Chute_HatchPlate", PrimitiveType.Cube, hatchPivot.transform, new Vector3(0f, -0.20f, 0f), new Vector3(1.02f, 0.38f, 0.05f), matIron);
            CreatePrimitive("Chute_HatchHandle", PrimitiveType.Cube, hatchPivot.transform, new Vector3(0f, -0.30f, -0.04f), new Vector3(0.28f, 0.04f, 0.05f), matBrass);

            GameObject chuteExit = new GameObject("ChuteExitPoint");
            chuteExit.transform.SetParent(chute.transform, false);
            chuteExit.transform.localPosition = new Vector3(0f, -0.14f, -0.12f);

            // 6 real 3D upright sword slots (0-2 primary front row matching DailyMorningSwords=3, 3-5 overflow back row)
            SwordRackStation rackStation = rack.AddComponent<SwordRackStation>();
            rackStation.chuteHatchDoor = hatchPivot.transform;
            rackStation.chuteExitPoint = chuteExit.transform;
            rackStation.slotRoots = new Transform[SwordRackStation.MaxRackSlots];
            rackStation.slotInteractables = new WorkshopInteractable[SwordRackStation.MaxRackSlots];

            float[] xs = new float[] { -0.52f, 0.00f, 0.52f };
            for (int i = 0; i < SwordRackStation.MaxRackSlots; i++)
            {
                bool front = i < 3;
                float x = xs[i % 3];
                float z = front ? -0.17f : 0.02f;
                GameObject slotObj = new GameObject("RackSwordSlot_" + i);
                slotObj.transform.SetParent(rack.transform, false);
                slotObj.transform.localPosition = new Vector3(x, 0.78f, z);
                slotObj.transform.localEulerAngles = Vector3.zero;

                BoxCollider slotCol = slotObj.AddComponent<BoxCollider>();
                slotCol.center = new Vector3(0f, 0.14f, 0f);
                slotCol.size = new Vector3(0.36f, 1.24f, 0.16f);
                AddInteractable(slotObj, InteractableKind.SwordRack, i, "剑架铁剑", "拿起铁剑");
                WorkshopInteractable wi = slotObj.GetComponent<WorkshopInteractable>();

                // Upright 3D Sword.obj: blade tip pointing UP (+Y), brass crossguard wide along X facing the room
                Instantiate3DSword(
                    slotObj.transform,
                    "RackSword3D_" + i,
                    matBlade, matBrass, matLeather,
                    Vector3.zero,
                    new Vector3(6f, 90f, -90f),
                    Vector3.one * 0.78f);

                slotObj.SetActive(i < ForgeData.DailyMorningSwords);
                rackStation.slotRoots[i] = slotObj.transform;
                rackStation.slotInteractables[i] = wi;
            }

            CreateLight("SwordRack_WarmKeyLight", LightType.Point, new Vector3(-2.55f, 1.95f, -1.45f), Vector3.zero, new Color(1.0f, 0.84f, 0.64f), 3.4f, 5.2f, rack.transform);
            // Same single-row wall layout as the existing scene receives at runtime.
            rackStation.EnsureWallLayout();

            return rackStation;
        }

        private static MinimalHudController BuildMinimalHud(Font font, out RelicTriggerPopupController relicPopups)
        {
            GameObject canvasObj = new GameObject("MinimalHUD_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            MinimalHudController hud = canvasObj.AddComponent<MinimalHudController>();

            // 0. Full-screen transparent TouchLookPad as FIRST child (behind all HUD buttons, joystick, and modals)
            GameObject lookPadObj = CreateUiRect("TouchLookPad", canvasObj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image lookPadImg = lookPadObj.AddComponent<Image>();
            lookPadImg.color = new Color(0f, 0f, 0f, 0f);
            lookPadImg.raycastTarget = true;
            hud.touchLookPad = lookPadObj.AddComponent<TouchLookPad>();

            // 0b. Left-side dynamic floating joystick capture zone (left 40%, lower 78%), above TouchLookPad, behind buttons
            GameObject floatZoneObj = CreateUiRect("JoystickFloatZone", canvasObj.transform, new Vector2(0f, 0f), new Vector2(0.40f, 0.78f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image floatZoneImg = floatZoneObj.AddComponent<Image>();
            floatZoneImg.color = new Color(0f, 0f, 0f, 0f);
            floatZoneImg.raycastTarget = true;
            FloatingJoystickZone floatZone = floatZoneObj.AddComponent<FloatingJoystickZone>();
            hud.floatingJoystickZone = floatZone;

            Sprite joyRingSprite = LoadUiSprite("Assets/_Project/Resources/UI/JoystickRing.png");
            Sprite joyKnobSprite = LoadUiSprite("Assets/_Project/Resources/UI/JoystickKnob.png");
            Sprite crosshairSprite = LoadUiSprite("Assets/_Project/Resources/UI/CrosshairDot.png");

            // 1. Subtle pale-yellow circular aim crosshair dot -> morphs into crisp bright-gold ring on hover
            GameObject crosshairObj = CreateUiRect("CenterCrosshair", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13, 13), new Vector2(0.5f, 0.5f));
            Image crosshairImg = crosshairObj.AddComponent<Image>();
            crosshairImg.sprite = crosshairSprite;
            crosshairImg.color = new Color(1f, 0.96f, 0.80f, 0.65f);
            crosshairImg.raycastTarget = false;
            hud.crosshairImage = crosshairImg;
            hud.crosshairRect = crosshairObj.GetComponent<RectTransform>();
            hud.crosshairDotSprite = crosshairSprite;
            hud.crosshairRingSprite = joyRingSprite;

            // 2. Compact 1-line hover tag right below center crosshair (non-raycast, zero overlap)
            GameObject aimPrompt = CreateUiRect("AimPromptPill", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(360, 34), new Vector2(0.5f, 0.5f));
            Image aimBg = aimPrompt.AddComponent<Image>();
            aimBg.color = new Color(0.05f, 0.06f, 0.09f, 0.78f);
            aimBg.raycastTarget = false;
            Outline aimOutline = aimPrompt.AddComponent<Outline>();
            aimOutline.effectColor = new Color(0.76f, 0.62f, 0.30f, 0.65f);
            aimOutline.effectDistance = new Vector2(1f, -1f);
            hud.aimPromptRoot = aimPrompt;
            hud.aimPromptText = AddText(aimPrompt.transform, "AimPromptText", "", font, 16, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.44f), Vector2.zero, new Vector2(340, 28));
            hud.aimPromptText.raycastTarget = false;
            hud.aimPromptText.resizeTextForBestFit = true;
            hud.aimPromptText.resizeTextMinSize = 12;
            hud.aimPromptText.resizeTextMaxSize = 16;
            aimPrompt.SetActive(false);

            // 2b. Lightweight semi-transparent Day-1 off-screen direction arrows (non-raycast)
            GameObject leftArrowObj = CreateUiRect("LeftTurnArrow", canvasObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 24f), new Vector2(44f, 56f), new Vector2(0.5f, 0.5f));
            Text leftArrowTxt = leftArrowObj.AddComponent<Text>();
            leftArrowTxt.font = font;
            leftArrowTxt.text = "◀";
            leftArrowTxt.fontSize = 30;
            leftArrowTxt.alignment = TextAnchor.MiddleCenter;
            leftArrowTxt.color = new Color(1f, 0.84f, 0.40f, 0.72f);
            leftArrowTxt.raycastTarget = false;
            leftArrowObj.SetActive(false);
            hud.leftTurnArrow = leftArrowObj;

            GameObject rightArrowObj = CreateUiRect("RightTurnArrow", canvasObj.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-34f, 24f), new Vector2(44f, 56f), new Vector2(0.5f, 0.5f));
            Text rightArrowTxt = rightArrowObj.AddComponent<Text>();
            rightArrowTxt.font = font;
            rightArrowTxt.text = "▶";
            rightArrowTxt.fontSize = 30;
            rightArrowTxt.alignment = TextAnchor.MiddleCenter;
            rightArrowTxt.color = new Color(1f, 0.84f, 0.40f, 0.72f);
            rightArrowTxt.raycastTarget = false;
            rightArrowObj.SetActive(false);
            hud.rightTurnArrow = rightArrowObj;

            // 2c. Top-Left Menu button (☰, 46x44px, 100% clear of WeChat top-right capsule)
            GameObject menuBtnObj = CreateUiRect("TopLeftMenuBtn", canvasObj.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -14), new Vector2(46, 44), new Vector2(0, 1));
            Image menuBtnImg = menuBtnObj.AddComponent<Image>();
            menuBtnImg.color = new Color(0.10f, 0.10f, 0.12f, 0.84f);
            Outline menuBtnOutline = menuBtnObj.AddComponent<Outline>();
            menuBtnOutline.effectColor = new Color(0.68f, 0.58f, 0.38f, 0.85f);
            menuBtnOutline.effectDistance = new Vector2(1.2f, -1.2f);
            Button menuBtn = menuBtnObj.AddComponent<Button>();
            menuBtn.targetGraphic = menuBtnImg;
            menuBtnObj.AddComponent<ButtonPressFeedback>();
            AddText(menuBtnObj.transform, "Label", "☰", font, 22, TextAnchor.MiddleCenter, new Color(0.98f, 0.90f, 0.70f), Vector2.zero, new Vector2(40, 36));
            hud.menuButton = menuBtn;
            hud.menuButtonRect = menuBtnObj.GetComponent<RectTransform>();

            // 3. Top-Left compact auto-sized status pill (merges Day + Station + Gold + Relics + Rage so Top-Right stays 100% empty for WeChat capsule!)
            GameObject topBar = CreateUiRect("TopCornerStrip", canvasObj.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(78, -18), new Vector2(420, 36), new Vector2(0, 1));
            Image topBarBg = topBar.AddComponent<Image>();
            topBarBg.color = new Color(0.07f, 0.07f, 0.08f, 0.78f);
            Outline topBarBorder = topBar.AddComponent<Outline>();
            topBarBorder.effectColor = new Color(0.62f, 0.56f, 0.44f, 0.85f);
            topBarBorder.effectDistance = new Vector2(1.2f, -1.2f);
            topBarBg.raycastTarget = false;
            HorizontalLayoutGroup topLayout = topBar.AddComponent<HorizontalLayoutGroup>();
            topLayout.padding = new RectOffset(14, 14, 4, 4);
            topLayout.childAlignment = TextAnchor.MiddleLeft;
            topLayout.childControlWidth = true;
            topLayout.childControlHeight = true;
            topLayout.childForceExpandWidth = false;
            topLayout.childForceExpandHeight = false;
            ContentSizeFitter topFitter = topBar.AddComponent<ContentSizeFitter>();
            topFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            topFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            hud.topCornerStripRect = topBar.GetComponent<RectTransform>();
            hud.cornerInfoText = AddText(topBar.transform, "CornerInfo", "第 1 天  |  0 G  ·  遗物 0/8  ·  怒气 0/3", font, 16, TextAnchor.MiddleLeft, new Color(0.98f, 0.91f, 0.74f), Vector2.zero, new Vector2(430, 28));
            hud.cornerInfoText.raycastTarget = false;

            // 4. Keep Top-Right 100% empty for WeChat landscape capsule (legacy StationLabel disabled)
            GameObject stationLbl = CreateUiRect("StationLabel", canvasObj.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-188, -14), new Vector2(180, 36), new Vector2(1, 1));
            hud.stationLabelRect = stationLbl.GetComponent<RectTransform>();
            hud.stationNameText = AddText(stationLbl.transform, "StationText", "", font, 16, TextAnchor.MiddleCenter, new Color(0.88f, 0.92f, 1f), Vector2.zero, new Vector2(160, 28));
            hud.stationNameText.raycastTarget = false;
            stationLbl.SetActive(false);

            // 5. Slim Top-Center 5-Step Onboarding & Objective Banner (high near top edge, NEVER overlaps WallProbBoard)
            GameObject bannerObj = CreateUiRect("StarterHintBanner", canvasObj.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(420, 36), new Vector2(0.5f, 1));
            Image bannerBg = bannerObj.AddComponent<Image>();
            bannerBg.color = new Color(0.07f, 0.07f, 0.08f, 0.82f);
            Outline bannerBorder = bannerObj.AddComponent<Outline>();
            bannerBorder.effectColor = new Color(0.70f, 0.60f, 0.40f, 0.88f);
            bannerBorder.effectDistance = new Vector2(1.2f, -1.2f);
            bannerBg.raycastTarget = false;
            hud.topBannerRect = bannerObj.GetComponent<RectTransform>();
            hud.starterHintBanner = bannerObj;
            hud.starterHintBannerText = AddText(bannerObj.transform, "StarterHintText", "[1/5] 选 1 件免费初始遗物", font, 16, TextAnchor.MiddleCenter, new Color(0.99f, 0.89f, 0.54f), Vector2.zero, new Vector2(400, 30));
            hud.starterHintBannerText.raycastTarget = false;
            hud.starterHintBannerText.resizeTextForBestFit = true;
            hud.starterHintBannerText.resizeTextMinSize = 12;
            hud.starterHintBannerText.resizeTextMaxSize = 16;

            // 6. Bottom-Left Low-Saturation Translucent Circular Joystick resting in the thumb zone at (210,175) + left-half dynamic floating touch
            GameObject joyBgObj = CreateUiRect("MobileVirtualJoystick", canvasObj.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(210, 175), new Vector2(140, 140), new Vector2(0.5f, 0.5f));
            Image joyBgImg = joyBgObj.AddComponent<Image>();
            joyBgImg.sprite = joyRingSprite;
            joyBgImg.color = new Color(0.84f, 0.78f, 0.68f, 0.34f);
            joyBgImg.raycastTarget = true;
            hud.virtualJoystickRect = joyBgObj.GetComponent<RectTransform>();

            GameObject joyKnobObj = CreateUiRect("JoystickKnob", joyBgObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56), new Vector2(0.5f, 0.5f));
            Image knobImg = joyKnobObj.AddComponent<Image>();
            knobImg.sprite = joyKnobSprite;
            knobImg.color = new Color(0.88f, 0.80f, 0.66f, 0.48f);
            knobImg.raycastTarget = false;

            MobileVirtualJoystick joy = joyBgObj.AddComponent<MobileVirtualJoystick>();
            joy.background = joyBgObj.GetComponent<RectTransform>();
            joy.handle = joyKnobObj.GetComponent<RectTransform>();
            joy.backgroundImage = joyBgImg;
            joy.handleImage = knobImg;
            joy.idleAlpha = 0.34f;
            joy.activeAlpha = 0.80f;
            joy.handleRange = 44f;
            joy.floatZone = floatZoneObj.GetComponent<RectTransform>();
            floatZone.joystick = joy;
            hud.virtualJoystick = joy;

            // 6b. Starter Relic 2D Contextual Inspect Card (lower-center/right; hidden unless aiming at / near a starter relic)
            GameObject card = CreateUiRect("RelicInspectCard", canvasObj.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(170f, 26f), new Vector2(600f, 150f), new Vector2(0.5f, 0f));
            Image cardBorder = card.AddComponent<Image>();
            cardBorder.color = new Color(0.72f, 0.55f, 0.26f, 0.92f);
            cardBorder.raycastTarget = false;
            GameObject cardInner = CreateUiRect("CardInner", card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform innerRt = cardInner.GetComponent<RectTransform>();
            innerRt.offsetMin = new Vector2(3f, 3f);
            innerRt.offsetMax = new Vector2(-3f, -3f);
            Image cardBg = cardInner.AddComponent<Image>();
            cardBg.color = new Color(0.07f, 0.07f, 0.09f, 0.90f);
            cardBg.raycastTarget = false;
            hud.relicInspectCard = card;
            hud.relicInspectCardRect = card.GetComponent<RectTransform>();
            hud.relicInspectNameText = AddText(card.transform, "InspectName", "遗物名称", font, 28, TextAnchor.MiddleLeft, new Color(1f, 0.84f, 0.40f), new Vector2(-88f, 44f), new Vector2(380f, 44f));
            hud.relicInspectNameText.verticalOverflow = VerticalWrapMode.Overflow;
            hud.relicInspectDescText = AddText(card.transform, "InspectDesc", "遗物效果说明", font, 21, TextAnchor.UpperLeft, new Color(0.97f, 0.95f, 0.90f), new Vector2(-88f, -24f), new Vector2(380f, 92f));
            hud.relicInspectDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
            hud.relicInspectDescText.verticalOverflow = VerticalWrapMode.Overflow;
            hud.relicInspectTakeButton = CreateButton(card.transform, "InspectTakeBtn", "拿取遗物", font, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-92f, 0f), new Vector2(150f, 84f), new Color(0.70f, 0.46f, 0.14f, 0.96f), out hud.relicInspectTakeLabel);
            hud.relicInspectTakeLabel.fontSize = 24;
            card.SetActive(false);

            // Attach WeChatTouchBridge directly on MinimalHUD_Canvas (Path B fallback + post-InitSDK WXTouchInputOverride refresh)
            WeChatTouchBridge wxBridge = canvasObj.AddComponent<WeChatTouchBridge>();
            wxBridge.virtualJoystick = hud.virtualJoystick;
            wxBridge.touchLookPad = hud.touchLookPad;

            // 7. Bottom-Right Contextual Proximity Action Bar (hidden while roaming; dark-brass pills shown only near/aiming at a station)
            GameObject bottomBar = CreateUiRect("BottomActionBar", canvasObj.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-54, 34), new Vector2(650, 74), new Vector2(1, 0));
            hud.bottomActionBarRect = bottomBar.GetComponent<RectTransform>();
            hud.cycleSwordButton = CreateButton(bottomBar.transform, "CycleSwordBtn", "选剑", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-558, 0), new Vector2(134, 56), new Color(0.14f, 0.16f, 0.22f, 0.86f), out hud.cycleSwordLabel);
            hud.tertiaryActionButton = CreateButton(bottomBar.transform, "TertiaryActionBtn", "发条回溯", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-406, 0), new Vector2(148, 58), new Color(0.18f, 0.20f, 0.26f, 0.88f), out hud.tertiaryActionLabel);
            hud.secondaryActionButton = CreateButton(bottomBar.transform, "SecondaryActionBtn", "拿起铁剑", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-248, 0), new Vector2(154, 58), new Color(0.42f, 0.26f, 0.12f, 0.90f), out hud.secondaryActionLabel);
            hud.primaryActionButton = CreateButton(bottomBar.transform, "PrimaryActionBtn", "挥锤锻造", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-84, 0), new Vector2(168, 64), new Color(0.68f, 0.44f, 0.12f, 0.94f), out hud.primaryActionLabel);
            bottomBar.SetActive(false);

            // 8. Dedicated Relic Active Row (above bottom-right bar, only visible when Crystal Ball or Two-Faced Altar is owned)
            GameObject relicActionBar = CreateUiRect("RelicActionBar", canvasObj.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-22, 108), new Vector2(490, 48), new Vector2(1, 0));
            hud.relicActionBarRect = relicActionBar.GetComponent<RectTransform>();
            hud.crystalBallActionButton = CreateButton(relicActionBar.transform, "CrystalBallActionBtn", "水晶球揭示", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-360, 0), new Vector2(236, 44), new Color(0.28f, 0.22f, 0.62f, 0.92f), out hud.crystalBallActionLabel);
            hud.discardAltarActionButton = CreateButton(relicActionBar.transform, "DiscardAltarActionBtn", "丢弃双面祭坛", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-116, 0), new Vector2(226, 44), new Color(0.56f, 0.18f, 0.30f, 0.92f), out hud.discardAltarActionLabel);
            hud.crystalBallActionButton.gameObject.SetActive(false);
            hud.discardAltarActionButton.gameObject.SetActive(false);

            // 9. Floating Toast (top-center below banner)
            GameObject toastObj = CreateUiRect("ToastText", canvasObj.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 118), new Vector2(780, 42), new Vector2(0.5f, 0));
            hud.toastText = toastObj.AddComponent<Text>();
            hud.toastText.font = font;
            hud.toastText.fontSize = 22;
            hud.toastText.alignment = TextAnchor.MiddleCenter;
            hud.toastText.color = new Color(1f, 0.92f, 0.45f);
            hud.toastText.raycastTarget = false;
            Outline toastOutline = toastObj.AddComponent<Outline>();
            toastOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            toastOutline.effectDistance = new Vector2(1.5f, -1.5f);
            toastObj.SetActive(false);

            // 10. Right-side Stacked Relic Trigger Icon + Value Popups
            relicPopups = BuildRelicTriggerPopups(canvasObj.transform, font);

            // 11. Secondary Modals (NEVER shown on Day 1 start; only when triggered during play)
            // Modal A: Shatter Rescue
            hud.shatterRescuePanel = CreateModalBox(canvasObj.transform, "ShatterRescueModal", "剑胚碎裂挽回", font, new Vector2(720, 290));
            hud.shatterRescueText = AddText(hud.shatterRescuePanel.transform, "RescueDesc", "", font, 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0, 30), new Vector2(650, 74));
            hud.rescueScaleButton = CreateButton(hud.shatterRescuePanel.transform, "RescueScaleBtn", "龙鳞护符 (免碎保级)", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-218, -74), new Vector2(204, 60), new Color(0.18f, 0.50f, 0.28f, 0.95f), out _);
            hud.rescueClockButton = CreateButton(hud.shatterRescuePanel.transform, "RescueClockBtn", "悔恨发条 (回溯)", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -74), new Vector2(204, 60), new Color(0.24f, 0.36f, 0.62f, 0.95f), out _);
            hud.acceptShatterButton = CreateButton(hud.shatterRescuePanel.transform, "AcceptShatterBtn", "接受碎裂", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(218, -74), new Vector2(180, 60), new Color(0.55f, 0.16f, 0.16f, 0.95f), out _);
            hud.shatterRescuePanel.SetActive(false);

            // Modal B: Ghost Merchant (compact)
            hud.ghostMerchantPanel = CreateModalBox(canvasObj.transform, "GhostMerchantModal", "幽灵商摊（仅收金币）", font, new Vector2(820, 320));
            hud.ghostItemButtons = new Button[3];
            hud.ghostItemButtonTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 258f;
                hud.ghostItemButtons[i] = CreateButton(hud.ghostMerchantPanel.transform, "GhostItem_" + i, "道具", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 12), new Vector2(236, 136), new Color(0.14f, 0.20f, 0.30f, 0.95f), out hud.ghostItemButtonTexts[i]);
            }
            hud.closeGhostButton = CreateButton(hud.ghostMerchantPanel.transform, "CloseGhostBtn", "关闭商摊", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -104), new Vector2(186, 52), new Color(0.32f, 0.20f, 0.20f, 0.95f), out _);
            hud.ghostMerchantPanel.SetActive(false);

            // Modal C: Day 24 Dragon Boss Fight
            hud.bossPanel = CreateModalBox(canvasObj.transform, "BossModal", "第24天 · 巨龙终局战", font, new Vector2(720, 310));
            hud.bossStatusText = AddText(hud.bossPanel.transform, "BossStatus", "", font, 22, TextAnchor.MiddleCenter, new Color(1f, 0.72f, 0.55f), new Vector2(0, 26), new Vector2(650, 88));
            hud.bossSlashButton = CreateButton(hud.bossPanel.transform, "BossSlashBtn", "锻剑斩击", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-156, -86), new Vector2(260, 64), new Color(0.75f, 0.22f, 0.14f, 0.96f), out _);
            hud.bossUltButton = CreateButton(hud.bossPanel.transform, "BossUltBtn", "+30 终极弑龙斩 (×3)", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(156, -86), new Vector2(276, 64), new Color(0.86f, 0.65f, 0.10f, 0.96f), out _);
            hud.bossPanel.SetActive(false);

            // Modal D: Victory / Game Over
            hud.endRunPanel = CreateModalBox(canvasObj.transform, "EndRunModal", "轮回结算", font, new Vector2(700, 290));
            hud.endRunTitleText = AddText(hud.endRunPanel.transform, "EndRunTitle", "", font, 24, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.35f), new Vector2(0, 28), new Vector2(630, 72));
            hud.endRunPrimaryButton = CreateButton(hud.endRunPanel.transform, "EndRunPrimaryBtn", "继续", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-148, -74), new Vector2(270, 62), new Color(0.20f, 0.52f, 0.26f, 0.96f), out hud.endRunPrimaryLabel);
            hud.endRunRestartButton = CreateButton(hud.endRunPanel.transform, "EndRunRestartBtn", "开启新轮回", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(156, -74), new Vector2(240, 62), new Color(0.32f, 0.22f, 0.22f, 0.96f), out _);
            hud.endRunPanel.SetActive(false);

            // Modal E: Compact In-Run Menu (Restart with 1-tap confirm + Audio/BGM toggle + Resume)
            hud.menuPanel = CreateModalBox(canvasObj.transform, "MenuModal", "工坊菜单", font, new Vector2(460, 310));
            hud.menuRestartButton = CreateButton(hud.menuPanel.transform, "MenuRestartBtn", "重新开始本局", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 42), new Vector2(320, 56), new Color(0.58f, 0.22f, 0.16f, 0.96f), out hud.menuRestartLabel);
            hud.menuAudioToggleButton = CreateButton(hud.menuPanel.transform, "MenuAudioToggleBtn", "音效 / BGM：开", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -28), new Vector2(320, 54), new Color(0.18f, 0.22f, 0.28f, 0.96f), out hud.menuAudioToggleLabel);
            hud.menuCloseButton = CreateButton(hud.menuPanel.transform, "MenuCloseBtn", "继续游戏", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -98), new Vector2(240, 50), new Color(0.24f, 0.36f, 0.24f, 0.96f), out _);
            hud.menuPanel.SetActive(false);

            // Full-screen black fade overlay for crisp 0.35s Restart transition (non-raycast)
            GameObject fadeObj = CreateUiRect("RestartFadeOverlay", canvasObj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image fadeImg = fadeObj.AddComponent<Image>();
            fadeImg.color = new Color(0f, 0f, 0f, 0f);
            fadeImg.raycastTarget = false;
            fadeObj.SetActive(false);
            hud.fadeOverlayImage = fadeImg;

            return hud;
        }

        private static RelicTriggerPopupController BuildRelicTriggerPopups(Transform hudCanvas, Font font)
        {
            // Right-side stacked relic trigger icons + outlined floating value popups (matches ft-5.jpg)
            GameObject root = CreateUiRect("RelicTriggerPopups_Root", hudCanvas, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 16f), new Vector2(340f, 360f), new Vector2(1f, 0.5f));
            RelicTriggerPopupController ctrl = root.AddComponent<RelicTriggerPopupController>();

            int slots = RelicTriggerPopupController.MaxSlots;
            ctrl.rowRoots = new RectTransform[slots];
            ctrl.badgeBackgrounds = new Image[slots];
            ctrl.badgeGlyphTexts = new Text[slots];
            ctrl.valueShadowTexts = new Text[slots];
            ctrl.valueTexts = new Text[slots];

            for (int i = 0; i < slots; i++)
            {
                GameObject row = CreateUiRect("RelicPopupRow_" + i, root.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 126f - i * 84f), new Vector2(330f, 68f), new Vector2(1f, 0.5f));
                ctrl.rowRoots[i] = row.GetComponent<RectTransform>();

                // Circular badge container on the left of the row
                GameObject badge = CreateUiRect("Badge", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(58f, 58f), new Vector2(0.5f, 0.5f));
                Image badgeBg = badge.AddComponent<Image>();
                badgeBg.color = new Color(0.08f, 0.07f, 0.06f, 0.82f);
                badgeBg.raycastTarget = false;
                ctrl.badgeBackgrounds[i] = badgeBg;
                ctrl.badgeGlyphTexts[i] = AddText(badge.transform, "Glyph", "◎", font, 28, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.47f), Vector2.zero, new Vector2(52f, 52f));

                // Outlined floating value text (shadow + bright foreground)
                ctrl.valueShadowTexts[i] = AddText(row.transform, "ValueShadow", "+638,468 G", font, 30, TextAnchor.MiddleLeft, new Color(0.04f, 0.03f, 0.02f, 0.90f), new Vector2(39f, -2f), new Vector2(246f, 54f));
                ctrl.valueTexts[i] = AddText(row.transform, "ValueText", "+638,468 G", font, 30, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.47f), new Vector2(37f, 0f), new Vector2(246f, 54f));
                row.SetActive(false);
            }

            return ctrl;
        }

        private static GameObject CreateAnchorRoot(string name, Vector3 pos, out GameObject placeholderRoot, Transform parent = null)
        {
            GameObject root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = pos;

            placeholderRoot = new GameObject(name + "_Placeholder");
            placeholderRoot.transform.SetParent(root.transform, false);

            AssetSwapAnchor anchor = root.AddComponent<AssetSwapAnchor>();
            anchor.placeholderRoot = placeholderRoot;
            return root;
        }

        private static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3? localEuler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (localEuler.HasValue) go.transform.localEulerAngles = localEuler.Value;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Sprite LoadUiSprite(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Light CreateLocalLight(string name, LightType type, Vector3 localPos, Color color, float intensity, float range, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            return l;
        }

        private static GameObject CreateSculptedCrystal(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            Mesh mesh = new Mesh { name = name + "_OctaCrystal" };
            // 8-sided bipyramid crystal for rich specular facets
            Vector3 top = new Vector3(0f, 1.0f, 0f);
            Vector3 bot = new Vector3(0f, -1.0f, 0f);
            const int sides = 6;
            Vector3[] ring = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float ang = k * Mathf.PI * 2f / sides;
                ring[k] = new Vector3(Mathf.Cos(ang) * 0.72f, 0.08f, Mathf.Sin(ang) * 0.72f);
            }
            var verts = new System.Collections.Generic.List<Vector3>(sides * 6);
            var tris = new System.Collections.Generic.List<int>(sides * 6);
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = ring[k];
                Vector3 b = ring[(k + 1) % sides];
                int baseIdx = verts.Count;
                verts.Add(top); verts.Add(b); verts.Add(a);
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                int botIdx = verts.Count;
                verts.Add(bot); verts.Add(a); verts.Add(b);
                tris.Add(botIdx); tris.Add(botIdx + 1); tris.Add(botIdx + 2);
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            return go;
        }

        private static readonly Color DragonScaleColor = new Color(0x22 / 255f, 0x25 / 255f, 0x29 / 255f);
        private static readonly Color DragonTalonColor = new Color(0x9A / 255f, 0x91 / 255f, 0x82 / 255f);

        private static Material EnsureDragonMaterial(string name, Color baseColor, float metallic, float smoothness, Color emission)
        {
            const string dir = "Assets/_Project/Materials";
            string path = dir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("ForgeTax/WorkshopLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            bool isNew = mat == null;
            if (isNew) mat = new Material(shader);
            else if (shader != null && mat.shader != shader) mat.shader = shader;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_SpecContrast")) mat.SetFloat("_SpecContrast", 1.0f);
            if (mat.HasProperty("_AlbedoGain")) mat.SetFloat("_AlbedoGain", 1.0f);
            if (mat.HasProperty("_EmissionColor"))
            {
                if (emission.maxColorComponent > 0f) mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            if (isNew) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateSculptedMesh(Transform parent, string name, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        /// <summary>Smooth elliptical tube swept along a polyline (path lies in local XY? no: along local Z), capped optionally.</summary>
        private static Mesh BuildTubeMesh(string name, Vector3[] pts, float[] rx, float[] ry, int sides, bool caps)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            int n = pts.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 tangent = (i == 0) ? pts[1] - pts[0] : (i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1]);
                tangent.Normalize();
                Vector3 up = Mathf.Abs(tangent.y) > 0.95f ? Vector3.forward : Vector3.up;
                Vector3 side = Vector3.Cross(up, tangent).normalized;
                Vector3 nrm = Vector3.Cross(tangent, side).normalized;
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    verts.Add(pts[i] + side * (Mathf.Cos(a) * rx[i]) + nrm * (Mathf.Sin(a) * ry[i]));
                }
            }
            for (int i = 0; i < n - 1; i++)
            {
                for (int k = 0; k < sides; k++)
                {
                    int k2 = (k + 1) % sides;
                    int a0 = i * sides + k, a1 = i * sides + k2, b0 = (i + 1) * sides + k, b1 = (i + 1) * sides + k2;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            }
            if (caps)
            {
                int c0 = verts.Count; verts.Add(pts[0]);
                for (int k = 0; k < sides; k++) { tris.Add(c0); tris.Add(k); tris.Add((k + 1) % sides); }
                int c1 = verts.Count; verts.Add(pts[n - 1]);
                int off = (n - 1) * sides;
                for (int k = 0; k < sides; k++) { tris.Add(c1); tris.Add(off + (k + 1) % sides); tris.Add(off + k); }
            }
            Mesh m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildEllipsoidMesh(string name, Vector3 radii, int lon, int lat)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float v = Mathf.PI * y / lat;
                for (int x = 0; x <= lon; x++)
                {
                    float u = 2f * Mathf.PI * x / lon;
                    verts.Add(new Vector3(radii.x * Mathf.Sin(v) * Mathf.Cos(u), radii.y * Mathf.Cos(v), radii.z * Mathf.Sin(v) * Mathf.Sin(u)));
                }
            }
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int a = y * (lon + 1) + x, b = a + lon + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            }
            Mesh m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Curved sickle talon: cone swept along an arc that starts along -Z and bends toward -Y, tapering to a sharp tip.</summary>
        private static Mesh BuildSickleTalonMesh(string name, float length, float baseRadius, float bendDeg, int sides)
        {
            const int rings = 9;
            var pts = new Vector3[rings + 1];
            var rx = new float[rings + 1];
            var ry = new float[rings + 1];
            float bend = bendDeg * Mathf.Deg2Rad;
            float radius = length / Mathf.Max(0.01f, bend);
            for (int i = 0; i <= rings; i++)
            {
                float t = (float)i / rings;
                float ang = bend * t;
                pts[i] = new Vector3(0f, -radius * (1f - Mathf.Cos(ang)), -radius * Mathf.Sin(ang));
                float r = baseRadius * Mathf.Pow(1f - t, 0.85f) + 0.0015f;
                rx[i] = r * 0.8f;
                ry[i] = r;
            }
            return BuildTubeMesh(name, pts, rx, ry, sides, true);
        }

        private static Light CreateLight(string name, LightType type, Vector3 pos, Vector3 euler, Color color, float intensity, float range, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.eulerAngles = euler;
            Light l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.Soft;
            return l;
        }

        private static GameObject CreateWorldCanvas(string name, Transform parent, Vector3 pos, Vector3 euler, Vector2 size, float scale, bool useLocal = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (useLocal)
            {
                go.transform.localPosition = pos;
                go.transform.localEulerAngles = euler;
            }
            else
            {
                go.transform.position = pos;
                go.transform.eulerAngles = euler;
            }
            Canvas c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * scale;
            return go;
        }

        private static void AddPanelBg(Transform parent, Color color)
        {
            GameObject bg = new GameObject("BG");
            bg.transform.SetParent(parent, false);
            RectTransform rt = bg.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image bgImg = bg.AddComponent<Image>();
            bgImg.color = color;
            bgImg.raycastTarget = false;
        }

        private static Text AddText(Transform parent, string name, string content, Font font, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.supportRichText = true;
            txt.raycastTarget = false;
            return txt;
        }

        private static GameObject CreateUiRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static Button CreateButton(Transform parent, string name, string label, Font font, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bgColor, out Text labelText)
        {
            GameObject go = CreateUiRect(name, parent, anchorMin, anchorMax, pos, size, new Vector2(0.5f, 0.5f));
            Image img = go.AddComponent<Image>();
            img.color = bgColor;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            go.AddComponent<ButtonPressFeedback>();
            labelText = AddText(go.transform, "Label", label, font, 18, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size - new Vector2(12, 8));
            return btn;
        }

        private static GameObject CreateModalBox(Transform parent, string name, string title, Font font, Vector2 size)
        {
            // Full-screen dimmed backdrop blocks stray taps to the 3D scene while this modal is active.
            GameObject backdrop = new GameObject(name);
            backdrop.transform.SetParent(parent, false);
            RectTransform bRt = backdrop.AddComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            Image bImg = backdrop.AddComponent<Image>();
            bImg.color = new Color(0.02f, 0.02f, 0.04f, 0.62f);
            bImg.raycastTarget = true;

            GameObject cardBg = CreateUiRect("ModalCardBg", backdrop.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            Image cardImg = cardBg.AddComponent<Image>();
            cardImg.color = new Color(0.07f, 0.08f, 0.12f, 0.97f);
            cardImg.raycastTarget = false;

            AddText(backdrop.transform, "ModalTitle", title, font, 26, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.32f), new Vector2(0, size.y * 0.5f - 38f), new Vector2(size.x - 36f, 48f));
            return backdrop;
        }

        private static Material CreateUrpMaterial(string name, Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = (mat == null);
            Shader shader = Shader.Find("ForgeTax/WorkshopLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (isNew)
            {
                mat = new Material(shader);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            if (isNew) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }


        [MenuItem("ForgeTax/3. 写入微信小游戏转换配置 (wx8e52128359dceac9)")]
        public static void ConfigureWeChatMiniGamePreset()
        {
            EnsureFolder(ConfigDir);
            PlayerSettings.companyName = "ForgeTax";
            PlayerSettings.productName = ForgeData.GameTitle;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
            if (string.IsNullOrEmpty(defines)) defines = "WEIXINMINIGAME";
            else if (!defines.Contains("WEIXINMINIGAME")) defines += ";WEIXINMINIGAME";
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, defines);

            string cfgJson = "{\n" +
                "  \"appId\": \"" + ForgeData.WeChatAppId + "\",\n" +
                "  \"projectName\": \"" + ForgeData.GameTitle + "\",\n" +
                "  \"orientation\": \"landscape\",\n" +
                "  \"resolution\": \"1280x720\",\n" +
                "  \"upmPackage\": \"com.qq.weixin.minigame\",\n" +
                "  \"upmUrl\": \"https://github.com/wechat-miniprogram/minigame-tuanjie-transform-sdk.git\",\n" +
                "  \"scriptingDefine\": \"WEIXINMINIGAME\"\n" +
                "}\n";
            File.WriteAllText(ConfigDir + "/WeChatMiniGameConfig.json", cfgJson);

            // If com.qq.weixin.minigame Editor assembly is loaded, pre-populate WXConvertCore.config via reflection
            try
            {
                var convType = System.Type.GetType("WeChatWASM.WXConvertCore, wx-editor")
                            ?? System.Type.GetType("WeChatWASM.WXConvertCore, Assembly-CSharp-Editor");
                if (convType != null)
                {
                    var cfgProp = convType.GetProperty("config", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    object cfg = cfgProp != null ? cfgProp.GetValue(null) : null;
                    if (cfg != null)
                    {
                        var projField = cfg.GetType().GetField("ProjectConf");
                        object proj = projField != null ? projField.GetValue(cfg) : null;
                        if (proj != null)
                        {
                            var appidF = proj.GetType().GetField("Appid");
                            if (appidF != null) appidF.SetValue(proj, ForgeData.WeChatAppId);
                            var nameF = proj.GetType().GetField("projectName");
                            if (nameF != null) nameF.SetValue(proj, ForgeData.GameTitle);
                            EditorUtility.SetDirty((UnityEngine.Object)cfg);
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.Log("[ForgeTax] WXConvertCore reflection note: " + ex.Message);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ForgeTax] 已写入微信小游戏转换预设: AppID=" + ForgeData.WeChatAppId + ", 横屏 1280x720, WEIXINMINIGAME 宏已启用。");
        }

        private static Texture2D LoadPbrTexture(string fileName, bool isNormalMap)
        {
            // Prefer Textures/Stylized/ (stone_block_*, dark_timber_*, …) then legacy Textures/
            string stylizedPath = WorkshopArtStylePreset.StylizedTexturesDir + "/" + fileName;
            string legacyPath = TexturesDir + "/" + fileName;
            string path = stylizedPath;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(stylizedPath) == null
                && !File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", stylizedPath))))
            {
                path = legacyPath;
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (isNormalMap && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    dirty = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    dirty = true;
                }
                // WeChat Mini Game package budget: keep workshop PBR maps ≤1024
                if (importer.maxTextureSize > 1024)
                {
                    importer.maxTextureSize = 1024;
                    dirty = true;
                }
                if (dirty) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void BindPbrMaps(Material mat, string prefix, float metallic, float smoothness, Vector2 tiling, float warmBounce = 0.24f)
        {
            if (mat == null) return;
            string resolved = WorkshopArtStylePreset.ResolveTexturePrefix(prefix);
            Texture2D albedo = LoadPbrTexture(resolved + "_albedo.jpg", false);
            Texture2D normal = LoadPbrTexture(resolved + "_normal.jpg", true);
            Texture2D rough = LoadPbrTexture(resolved + "_roughness.jpg", false);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", albedo); mat.SetTextureScale("_BaseMap", tiling); }
                // _MainTex is not sampled by ForgeTax/WorkshopLit: keep it empty so old textures are not bundled into the WeChat build.
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
                // _EmissionMap is not sampled by ForgeTax/WorkshopLit: keep it empty so legacy textures are not bundled.
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", null);
                if (false && warmBounce > 0.001f && mat.HasProperty("_EmissionMap") && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", albedo);
                    mat.SetTextureScale("_EmissionMap", tiling);
                    Color baseCol = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                    mat.SetColor("_EmissionColor", new Color(baseCol.r * warmBounce, baseCol.g * warmBounce * 0.92f, baseCol.b * warmBounce * 0.84f, 1f));
                }
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
            }
            if (rough != null && mat.HasProperty("_RoughnessMap"))
            {
                mat.SetTexture("_RoughnessMap", rough);
                if (mat.HasProperty("_RoughnessMapStrength")) mat.SetFloat("_RoughnessMapStrength", 0.55f);
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_AmbientFloor")) mat.SetFloat("_AmbientFloor", 0.012f);
            EditorUtility.SetDirty(mat);
        }

        private static GameObject TryAttachObjModel(Transform parent, string objFileName, Material fallbackMat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
        {
            string path = WorkshopArtStylePreset.ResolveModelAssetPath(objFileName);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (inst == null) inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.name = Path.GetFileNameWithoutExtension(objFileName) + "_Model";
            inst.transform.localPosition = localPos;
            inst.transform.localEulerAngles = localEuler;
            inst.transform.localScale = localScale;
            if (fallbackMat != null)
            {
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterial = fallbackMat;
                }
            }
            // Bind as pre-placed scene model on AssetSwapAnchor (NEVER set customModelPrefab here or ExecuteAlways will spawn a duplicate!)
            var anchor = parent.GetComponent<AssetSwapAnchor>();
            if (anchor != null)
            {
                anchor.boundSceneModel = inst;
                anchor.customModelPrefab = null;
            }
            return inst;
        }

        private static Sprite LoadStarterSwordSprite()
        {
            // v23: all 4 stations now render sculpted 3D models from Resources/Models/Swords/.
            // Keep graceful optional sprite load if a legacy 2D texture is ever added back.
            string assetPath = "Assets/_Project/Resources/Swords/worn_sword.png";
            if (!System.IO.File.Exists(assetPath)) return null;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 256f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp != null) return sp;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 256f);
            }
            return null;
        }

        private static void AssignPerPartMaterials(
            GameObject modelRoot,
            string stationName,
            Material matBrick,
            Material matCarvedStone,
            Material matAnvilIron,
            Material matHammerIron,
            Material matHammerWood,
            Material matAltarWood,
            Material matBrass,
            Material matMatteIron,
            Material matVendingBody,
            Material matFurnaceGlow,
            Material matGhost)
        {
            if (modelRoot == null) return;
            foreach (var mr in modelRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                string part = mr.gameObject.name.ToLowerInvariant();
                Material chosen = null;
                if (part.Contains("coal") || part.Contains("ember")) chosen = matFurnaceGlow;
                else if (part.Contains("brass") || part.Contains("grip_ring") || part.Contains("dome") || part.Contains("bay_frame") || part.Contains("pommel") || part.Contains("crossguard")) chosen = matBrass;
                else if (part.Contains("handle") || part.Contains("grip")) chosen = matHammerWood;
                else if (part.Contains("counter") || part.Contains("slot_trim") || part.Contains("wood")) chosen = matAltarWood;
                else if (part.Contains("hearth") || part.Contains("arch_stone")) chosen = matBrick;
                else if (part.Contains("stone_surround")) chosen = matCarvedStone;
                else if (part.Contains("cloak") || part.Contains("pack") || part.Contains("ghost")) chosen = matGhost;
                else if (part.Contains("anvil_body")) chosen = matAnvilIron;
                else if (part.Contains("head") && stationName == "Hammer") chosen = matHammerIron;
                else if (part.Contains("chassis")) chosen = matVendingBody;
                else if (part.Contains("iron_bar") || part.Contains("grate") || part.Contains("protruding") || part.Contains("base") || part.Contains("plunger")) chosen = matMatteIron;

                if (chosen != null)
                {
                    mr.sharedMaterial = chosen;
                }
            }
        }

        private static GameObject CreateCraftedRelicArtifact(
            int slotIndex,
            Transform parent,
            Vector3 localPos,
            Material matIron,
            Material matBrass,
            Material matStone,
            Material matCore,
            out Renderer coreRenderer)
        {
            GameObject root = new GameObject("RelicArtifact_" + slotIndex);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localScale = Vector3.one * 1.18f;
            coreRenderer = null;

            if (slotIndex == 0)
            {
                // Slot 0: Forged Runic Medallion Ring — 8-segment forged-iron ring + 4 brass clasps + warm amber ember core
                int segs = 8;
                float ringR = 0.145f;
                for (int s = 0; s < segs; s++)
                {
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    float deg = -s * (360f / segs);
                    Vector3 p = new Vector3(Mathf.Cos(ang) * ringR, Mathf.Sin(ang) * ringR, 0f);
                    CreatePrimitive("RingSeg_" + s, PrimitiveType.Cube, root.transform, p, new Vector3(0.036f, 0.125f, 0.036f), matIron, new Vector3(0f, 0f, deg));
                }
                for (int c = 0; c < 4; c++)
                {
                    float ang = c * Mathf.PI * 0.5f;
                    Vector3 p = new Vector3(Mathf.Cos(ang) * ringR, Mathf.Sin(ang) * ringR, 0f);
                    CreatePrimitive("RingClasp_" + c, PrimitiveType.Cube, root.transform, p, new Vector3(0.056f, 0.056f, 0.054f), matBrass, new Vector3(0f, 0f, 45f));
                }
                CreatePrimitive("MedallionLoop", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.185f, 0f), new Vector3(0.05f, 0.02f, 0.05f), matBrass, new Vector3(90f, 0f, 0f));
                GameObject core = CreateSculptedCrystal("EmberCore", root.transform, Vector3.zero, new Vector3(0.085f, 0.115f, 0.085f), matCore);
                coreRenderer = core.GetComponent<Renderer>();
            }
            else if (slotIndex == 1)
            {
                // Slot 1: Enchanted Forge Lantern — brass base & stepped dome roof + 4 wrought-iron pillars + bail handle + soul flame core
                CreatePrimitive("LanternBase", PrimitiveType.Cylinder, root.transform, new Vector3(0f, -0.115f, 0f), new Vector3(0.20f, 0.022f, 0.20f), matBrass);
                CreatePrimitive("LanternFoot", PrimitiveType.Cylinder, root.transform, new Vector3(0f, -0.145f, 0f), new Vector3(0.14f, 0.018f, 0.14f), matIron);
                CreatePrimitive("LanternRoof", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.115f, 0f), new Vector3(0.21f, 0.022f, 0.21f), matBrass);
                CreatePrimitive("LanternCap", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.155f, 0f), new Vector3(0.12f, 0.024f, 0.12f), matIron);
                CreatePrimitive("LanternFinial", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.195f, 0f), new Vector3(0.05f, 0.05f, 0.05f), matBrass);
                for (int p = 0; p < 4; p++)
                {
                    float ang = (p * 90f + 45f) * Mathf.Deg2Rad;
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * 0.085f, 0f, Mathf.Sin(ang) * 0.085f);
                    CreatePrimitive("LanternPillar_" + p, PrimitiveType.Cylinder, root.transform, pos, new Vector3(0.020f, 0.115f, 0.020f), matIron);
                }
                GameObject flame = CreateSculptedCrystal("LanternFlame", root.transform, new Vector3(0f, -0.005f, 0f), new Vector3(0.072f, 0.110f, 0.072f), matCore);
                coreRenderer = flame.GetComponent<Renderer>();
            }
            else
            {
                // Slot 2: Runic Forgemaster Chalice — stepped brass foot + stem + iron-trimmed cup + crowned amethyst crystal + twin filigree bands
                CreatePrimitive("ChaliceFoot", PrimitiveType.Cylinder, root.transform, new Vector3(0f, -0.145f, 0f), new Vector3(0.17f, 0.018f, 0.17f), matBrass);
                CreatePrimitive("ChaliceStem", PrimitiveType.Cylinder, root.transform, new Vector3(0f, -0.085f, 0f), new Vector3(0.045f, 0.065f, 0.045f), matBrass);
                CreatePrimitive("ChaliceNode", PrimitiveType.Sphere, root.transform, new Vector3(0f, -0.085f, 0f), new Vector3(0.075f, 0.055f, 0.075f), matIron);
                CreatePrimitive("ChaliceCup", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.005f, 0f), new Vector3(0.16f, 0.055f, 0.16f), matIron);
                CreatePrimitive("ChaliceRim", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.055f, 0f), new Vector3(0.185f, 0.014f, 0.185f), matBrass);
                CreatePrimitive("FiligreeBandA", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.115f, 0f), new Vector3(0.24f, 0.016f, 0.022f), matBrass, new Vector3(0f, 25f, 28f));
                CreatePrimitive("FiligreeBandB", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.115f, 0f), new Vector3(0.24f, 0.016f, 0.022f), matBrass, new Vector3(0f, -25f, -28f));
                GameObject gem = CreateSculptedCrystal("ChaliceGem", root.transform, new Vector3(0f, 0.125f, 0f), new Vector3(0.082f, 0.130f, 0.082f), matCore);
                coreRenderer = gem.GetComponent<Renderer>();
            }
            return root;
        }

        private static GameObject CreateProceduralLathePart(string name, Transform parent, Vector2[] profile, int radialSegments, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = CreateLatheMesh(name + "_Mesh", profile, radialSegments);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static Mesh CreateLatheMesh(string meshName, Vector2[] profile, int radialSegments)
        {
            int segs = Mathf.Max(8, radialSegments);
            int rings = profile.Length;
            int ringVerts = segs + 1;
            Vector3[] verts = new Vector3[rings * ringVerts];
            Vector2[] uvs = new Vector2[rings * ringVerts];
            int[] tris = new int[(rings - 1) * segs * 6];

            for (int r = 0; r < rings; r++)
            {
                float radius = profile[r].x;
                float y = profile[r].y;
                float v = rings > 1 ? (float)r / (rings - 1) : 0f;
                for (int s = 0; s <= segs; s++)
                {
                    float u = (float)s / segs;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * ringVerts + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * radius, y, Mathf.Sin(ang) * radius);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int t = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * ringVerts + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * ringVerts + s;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = meshName;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static GameObject CreateClawMarkCluster(string name, Transform parent, Vector3 localPos, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = CreateJaggedClawMarkMesh(name + "_Mesh");
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static Mesh CreateJaggedClawMarkMesh(string meshName)
        {
            // 4 fierce tapered diagonal jagged claw slashes per rage emblem (matches ft-1.jpg right stone pillar)
            Vector2[][] slashes = new Vector2[][]
            {
                new[] { new Vector2(-0.11f,  0.095f), new Vector2(-0.01f,  0.032f), new Vector2(0.11f, -0.025f) },
                new[] { new Vector2(-0.13f,  0.030f), new Vector2( 0.00f, -0.015f), new Vector2(0.13f, -0.072f) },
                new[] { new Vector2(-0.10f, -0.042f), new Vector2( 0.02f, -0.070f), new Vector2(0.10f, -0.118f) },
                new[] { new Vector2(-0.04f,  0.125f), new Vector2( 0.03f,  0.036f), new Vector2(0.08f, -0.082f) }
            };
            float[] halfWidths = new float[] { 0.014f, 0.017f, 0.013f, 0.011f };

            // Each slash is a tapered 4-vertex diamond/jagged ribbon (2 triangles, double-sided for crisp visibility)
            int count = slashes.Length;
            Vector3[] verts = new Vector3[count * 4];
            int[] tris = new int[count * 12];

            for (int i = 0; i < count; i++)
            {
                Vector2 p0 = slashes[i][0];
                Vector2 pm = slashes[i][1];
                Vector2 p1 = slashes[i][2];
                Vector2 dir = (p1 - p0).normalized;
                Vector2 perp = new Vector2(-dir.y, dir.x) * halfWidths[i];

                int v = i * 4;
                verts[v + 0] = new Vector3(p0.x, p0.y, 0f);
                verts[v + 1] = new Vector3(pm.x + perp.x, pm.y + perp.y, -0.008f);
                verts[v + 2] = new Vector3(p1.x, p1.y, 0f);
                verts[v + 3] = new Vector3(pm.x - perp.x, pm.y - perp.y, -0.008f);

                int t = i * 12;
                // Front face
                tris[t + 0] = v + 0; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v + 0; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
                // Back face
                tris[t + 6] = v + 0; tris[t + 7] = v + 2; tris[t + 8] = v + 1;
                tris[t + 9] = v + 0; tris[t + 10] = v + 3; tris[t + 11] = v + 2;
            }

            Mesh mesh = new Mesh();
            mesh.name = meshName;
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
            string leaf = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
