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

            // Warm mobile-readable forge atmosphere (brightened for Linear WebGL mobile screens)
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.24f, 0.21f, 0.20f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.07f, 0.06f, 0.08f);
            RenderSettings.fogDensity = 0.028f;

            Font uiFont = ForgeFontProvider.GetFont();

            // Shared URP Lit materials (fallback to Standard if URP not yet bound)
            Material matDarkForgeStone = CreateUrpMaterial("Mat_DarkForgeStone", new Color(0.11f, 0.11f, 0.13f), 0.06f, 0.22f);
            Material matAnvilIron = CreateUrpMaterial("Mat_AnvilCastIron", new Color(0.15f, 0.16f, 0.18f), 0.78f, 0.36f);
            Material matHammerIron = CreateUrpMaterial("Mat_HammerCastIron", new Color(0.14f, 0.15f, 0.17f), 0.82f, 0.38f);
            Material matHammerLeather = CreateUrpMaterial("Mat_HammerLeather", new Color(0.16f, 0.11f, 0.08f), 0.05f, 0.24f);
            Material matCarvedStone = CreateUrpMaterial("Mat_CarvedGrayStone", new Color(0.56f, 0.55f, 0.53f), 0.04f, 0.20f);
            Material matMatteIronBar = CreateUrpMaterial("Mat_MatteForgedIron", new Color(0.14f, 0.15f, 0.17f), 0.62f, 0.24f);
            Material matAltarWood = CreateUrpMaterial("Mat_AltarDarkWood", new Color(0.15f, 0.11f, 0.09f), 0.04f, 0.26f);
            Material matBellBase = CreateUrpMaterial("Mat_BellDarkBase", new Color(0.10f, 0.10f, 0.12f), 0.25f, 0.28f);
            Material matBrass = CreateUrpMaterial("Mat_Brass", new Color(0.85f, 0.66f, 0.22f), 0.90f, 0.72f);
            Material matBlade = CreateUrpMaterial("Mat_SwordBlade", new Color(0.75f, 0.78f, 0.84f), 0.92f, 0.78f);
            Material matPitchBlack = CreateUrpMaterial("Mat_PitchBlack", new Color(0.01f, 0.01f, 0.01f), 0.0f, 0.0f);
            Material matFurnaceGlow = CreateUrpMaterial("Mat_FurnaceEmbers", new Color(0.95f, 0.30f, 0.05f), 0.0f, 0.1f, new Color(1f, 0.35f, 0.06f) * 2.5f);
            Material matDragonRed = CreateUrpMaterial("Mat_DragonRed", new Color(0.85f, 0.05f, 0.05f), 0.0f, 0.4f, new Color(1f, 0.08f, 0.05f) * 2.5f);
            Material matVendingBody = CreateUrpMaterial("Mat_VendingIndustrial", new Color(0.18f, 0.24f, 0.26f), 0.65f, 0.40f);
            Material matVendingGlass = CreateUrpMaterial("Mat_VendingGlassBay", new Color(0.88f, 0.78f, 0.56f), 0.10f, 0.65f, new Color(0.95f, 0.82f, 0.52f) * 0.65f);
            Material matGhost = CreateUrpMaterial("Mat_GhostMerchant", new Color(0.55f, 0.80f, 0.95f), 0.0f, 0.35f, new Color(0.35f, 0.65f, 0.85f) * 0.9f);

            // 1. Workshop Room Shell (Dark charcoal/slate forge stone, zero bright red brick)
            CreateAnchorRoot("WorkshopRoom", Vector3.zero, out GameObject roomPlaceholder);
            CreatePrimitive("Floor", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, -0.1f, 0), new Vector3(9f, 0.2f, 9f), matDarkForgeStone);
            CreatePrimitive("Ceiling", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 4.1f, 0), new Vector3(9f, 0.2f, 9f), matDarkForgeStone);
            CreatePrimitive("Wall_North_Anvil", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 2f, 4.4f), new Vector3(9f, 4.2f, 0.2f), matDarkForgeStone);
            CreatePrimitive("Wall_West_Furnace", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(-4.4f, 2f, 0), new Vector3(0.2f, 4.2f, 9f), matDarkForgeStone);
            CreatePrimitive("Wall_South_Dragon", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 2f, -4.4f), new Vector3(9f, 4.2f, 0.2f), matDarkForgeStone);
            CreatePrimitive("Wall_East_Vending", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(4.4f, 2f, 0), new Vector3(0.2f, 4.2f, 9f), matDarkForgeStone);

            // 2. First-Person Camera Rig (Tight Steam ft-2 / ft-5 framing: FOV 39, positioned so wall board + anvil + sword fill 16:9 without floor/stump)
            GameObject rigObj = new GameObject("WorkshopCameraRig");
            rigObj.transform.position = new Vector3(0.06f, 1.67f, -0.15f);
            rigObj.transform.eulerAngles = new Vector3(4.5f, 0f, 0f);
            WorkshopCameraRig cameraRig = rigObj.AddComponent<WorkshopCameraRig>();

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(rigObj.transform, false);
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 39f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f);
            camObj.AddComponent<AudioListener>();

            // 3. Station 0 (North +Z): Dark Cast-Iron Anvil (no wooden stump) + Sword + Grounded Cast-Iron Hammer + Wall Probability Board + 7x5 Calendar
            GameObject stationAnvil = new GameObject("Station0_AnvilAndProbBoard");
            CreateAnchorRoot("Anvil", new Vector3(0f, 0f, 2.0f), out GameObject anvilPh, stationAnvil.transform);
            // Dark weathered cast-iron anvil body, top working face (y=1.18), and horn — wooden stump Anvil_Base removed completely
            CreatePrimitive("Anvil_Waist", PrimitiveType.Cube, anvilPh.transform, new Vector3(0f, 0.68f, 0f), new Vector3(0.76f, 0.42f, 0.44f), matAnvilIron);
            CreatePrimitive("Anvil_Top", PrimitiveType.Cube, anvilPh.transform, new Vector3(0f, 1.03f, 0f), new Vector3(1.22f, 0.30f, 0.50f), matAnvilIron);
            CreatePrimitive("Anvil_Horn", PrimitiveType.Cylinder, anvilPh.transform, new Vector3(0.74f, 1.05f, 0f), new Vector3(0.22f, 0.24f, 0.22f), matAnvilIron, new Vector3(0f, 0f, 90f));

            // Sword centered on anvil face (anvil at z=2, top face y=1.18); placeholder until form sprite/mesh swap
            GameObject swordRoot = CreateAnchorRoot("Sword", new Vector3(0.04f, 1.24f, 2.0f), out GameObject swordPh, stationAnvil.transform);
            swordPh.transform.localEulerAngles = new Vector3(22f, 0f, 0f);
            GameObject bladeObj = CreatePrimitive("SwordBlade", PrimitiveType.Cube, swordPh.transform, new Vector3(0.15f, 0.03f, 0f), new Vector3(1.05f, 0.05f, 0.22f), matBlade);
            CreatePrimitive("SwordGuard", PrimitiveType.Cube, swordPh.transform, new Vector3(-0.38f, 0.03f, 0f), new Vector3(0.08f, 0.07f, 0.42f), matBrass);
            CreatePrimitive("SwordHandle", PrimitiveType.Cylinder, swordPh.transform, new Vector3(-0.55f, 0.03f, 0f), new Vector3(0.06f, 0.16f, 0.06f), matHammerLeather, new Vector3(0, 0, 90));

            // Dark cast-iron heavy forge hammer resting solidly grounded on the right horn/rear of the anvil (y=1.18, zero floating gap)
            GameObject hammerRoot = CreateAnchorRoot("Hammer", new Vector3(0.56f, 1.18f, 1.92f), out GameObject hammerPh, stationAnvil.transform);
            hammerPh.transform.localEulerAngles = new Vector3(0f, -24f, -14f);
            CreatePrimitive("HammerHead", PrimitiveType.Cube, hammerPh.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.30f, 0.16f, 0.17f), matHammerIron);
            CreatePrimitive("HammerCollar", PrimitiveType.Cube, hammerPh.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.10f, 0.05f, 0.10f), matHammerIron);
            CreatePrimitive("HammerHandle", PrimitiveType.Cylinder, hammerPh.transform, new Vector3(0f, 0.42f, 0f), new Vector3(0.048f, 0.24f, 0.048f), matHammerLeather);
            CreatePrimitive("HammerLeatherWrap", PrimitiveType.Cylinder, hammerPh.transform, new Vector3(0f, 0.56f, 0f), new Vector3(0.054f, 0.11f, 0.054f), matHammerLeather);

            // Spark particle system over anvil
            GameObject sparkObj = new GameObject("AnvilSparks");
            sparkObj.transform.SetParent(stationAnvil.transform, false);
            sparkObj.transform.position = new Vector3(0f, 1.24f, 2.0f);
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

            // Main directional fill + bright rim spotlight over anvil + cool steel rim + sword glow light
            CreateLight("Workshop_MainFillLight", LightType.Directional, new Vector3(0f, 4.5f, 0f), new Vector3(42f, -24f, 0f), new Color(0.98f, 0.93f, 0.86f), 0.95f, 30f, stationAnvil.transform);
            CreateLight("Anvil_RimSpotLight", LightType.Spot, new Vector3(-0.35f, 3.1f, 1.35f), new Vector3(68f, 8f, 0f), new Color(1f, 0.86f, 0.68f), 8.5f, 11f, stationAnvil.transform);
            CreateLight("Anvil_SteelRimLight", LightType.Point, new Vector3(1.15f, 2.18f, 1.45f), Vector3.zero, new Color(0.80f, 0.87f, 0.96f), 4.4f, 7.0f, stationAnvil.transform);
            Light swordLight = CreateLight("Sword_GlowLight", LightType.Point, new Vector3(0f, 1.38f, 2.0f), Vector3.zero, new Color(1f, 0.58f, 0.24f), 1.35f, 4.2f, stationAnvil.transform);

            AnvilSwordVisual anvilVisual = stationAnvil.AddComponent<AnvilSwordVisual>();
            anvilVisual.bladeRenderer = bladeObj.GetComponent<Renderer>();
            anvilVisual.formMeshFilter = bladeObj.GetComponent<MeshFilter>();
            anvilVisual.swordRoot = swordRoot.transform;
            anvilVisual.hammerPivot = hammerRoot.transform;
            anvilVisual.sparkParticles = sparks;
            anvilVisual.swordGlowLight = swordLight;

            // Diegetic Wall Probability Board (ft-2 / ft-5 layout) + 7x5 30-Day Paper Calendar behind Anvil
            DiegeticWallProbBoard wallProbBoard = BuildWallProbBoard(stationAnvil.transform, uiFont);
            DiegeticCalendarBoard calendarBoard = BuildCalendarBoard(stationAnvil.transform, uiFont);

            // 4. Station 1 (West -X): Furnace
            GameObject stationFurnace = new GameObject("Station1_Furnace");
            CreateAnchorRoot("Furnace", new Vector3(-3.3f, 0f, -0.7f), out GameObject furnacePh, stationFurnace.transform);
            CreatePrimitive("Furnace_Body", PrimitiveType.Cube, furnacePh.transform, new Vector3(0, 1.25f, 0), new Vector3(1.4f, 2.5f, 1.6f), matDarkForgeStone);
            CreatePrimitive("Furnace_MouthEmbers", PrimitiveType.Cube, furnacePh.transform, new Vector3(0.62f, 0.95f, 0), new Vector3(0.25f, 0.7f, 0.9f), matFurnaceGlow);
            CreateLight("Furnace_WarmLight", LightType.Point, new Vector3(-2.1f, 1.15f, -0.7f), Vector3.zero, new Color(1f, 0.48f, 0.16f), 6.0f, 8.5f, stationFurnace.transform);

            // 5. Station 2 (South -Z): Carved Gray-White Stone Window Frame + Matte Iron Bars + Angled (-7°) Slit Eye
            //    + Right Stone Pillar 3 Jagged Red Claw Marks + Clean Dark-Wood Altar (no extra sword) + Smooth Lathe Brass Bell + Right-Edge Shop Corner
            GameObject stationDragon = new GameObject("Station2_DragonAltarAndBell");
            GameObject barsRoot = CreateAnchorRoot("DragonBars", new Vector3(0f, 0f, -3.5f), out GameObject barsPh, stationDragon.transform);
            // Rotate barsRoot 180° around Y so local +X is player's RIGHT and local -X is player's LEFT when facing South (-Z)
            barsRoot.transform.eulerAngles = new Vector3(0f, 180f, 0f);

            // Pitch-black alcove void behind bars
            CreatePrimitive("DragonBackdrop_PitchBlack", PrimitiveType.Cube, barsPh.transform, new Vector3(0f, 1.85f, 0.58f), new Vector3(3.2f, 2.6f, 0.15f), matPitchBlack);

            // Carved gray-white stone window frame around the iron bars (matches ft-1.jpg, zero wood grain)
            CreatePrimitive("StoneFrame_TopLintel", PrimitiveType.Cube, barsPh.transform, new Vector3(0f, 2.72f, -0.10f), new Vector3(2.86f, 0.36f, 0.46f), matCarvedStone);
            CreatePrimitive("StoneFrame_BottomSill", PrimitiveType.Cube, barsPh.transform, new Vector3(0f, 0.90f, -0.10f), new Vector3(2.86f, 0.22f, 0.48f), matCarvedStone);
            CreatePrimitive("StoneFrame_LeftJamb", PrimitiveType.Cube, barsPh.transform, new Vector3(-1.38f, 1.80f, -0.10f), new Vector3(0.36f, 2.15f, 0.46f), matCarvedStone);
            CreatePrimitive("StoneFrame_RightPillar", PrimitiveType.Cube, barsPh.transform, new Vector3(1.42f, 1.48f, -0.10f), new Vector3(0.42f, 2.85f, 0.48f), matCarvedStone);

            // Dark matte forged iron bars (zero bright chrome glare)
            for (int i = -3; i <= 3; i++)
            {
                CreatePrimitive("IronBar_" + i, PrimitiveType.Cylinder, barsPh.transform, new Vector3(i * 0.36f, 1.82f, 0.04f), new Vector3(0.065f, 0.92f, 0.065f), matMatteIronBar);
            }

            // Single Angled (-7°) Glowing Red Vertical-Slit Dragon Eye
            GameObject eyeBall = CreatePrimitive("DragonEye_Glow", PrimitiveType.Sphere, barsPh.transform, new Vector3(0f, 2.02f, 0.40f), new Vector3(0.76f, 0.38f, 0.18f), matDragonRed, new Vector3(0f, 0f, -7f));
            GameObject pupil = CreatePrimitive("DragonEye_SlitPupil", PrimitiveType.Cube, eyeBall.transform, new Vector3(0f, 0f, -0.55f), new Vector3(0.20f, 0.88f, 0.25f), matPitchBlack);
            Light dragonEyeLight = CreateLight("DragonEye_RedLight", LightType.Point, new Vector3(0f, 2.02f, -3.05f), Vector3.zero, new Color(1f, 0.08f, 0.05f), 2.2f, 5.5f, stationDragon.transform);

            // 3 Fierce Jagged Red Dragon-Rage Claw Marks stacked on the RIGHT carved stone pillar (local x = +1.42f, matches ft-1.jpg)
            Renderer[] clawRenderers = new Renderer[3];
            float[] clawHeights = new float[] { 2.36f, 1.96f, 1.56f };
            for (int c = 0; c < 3; c++)
            {
                GameObject claw = CreateClawMarkCluster("DragonClaw_" + c, barsPh.transform, new Vector3(1.42f, clawHeights[c], -0.35f), matDragonRed);
                clawRenderers[c] = claw.GetComponent<Renderer>();
            }

            // Clean Dark-Wood Tribute Altar Counter (no extra small iron sword on the altar)
            CreatePrimitive("AltarTable", PrimitiveType.Cube, barsRoot.transform, new Vector3(0f, 0.45f, -1.25f), new Vector3(2.40f, 0.90f, 0.85f), matAltarWood);

            // Smooth Procedural 48-Segment Lathe Brass Desk Bell on the LEFT of the clean altar counter (matches ft-1.jpg)
            CreateAnchorRoot("TributeBell", new Vector3(0.72f, 0.90f, -2.40f), out GameObject bellPh, stationDragon.transform);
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

            // Vending Machine / Shop Cabinet corner peeking into the far RIGHT of the Dragon camera view (matches ft-1.jpg)
            GameObject shopCorner = new GameObject("DragonView_ShopCabinetCorner");
            shopCorner.transform.SetParent(barsRoot.transform, false);
            shopCorner.transform.localPosition = new Vector3(2.42f, 0f, -0.45f);
            CreatePrimitive("ShopCorner_Body", PrimitiveType.Cube, shopCorner.transform, new Vector3(0f, 1.35f, 0f), new Vector3(1.15f, 2.70f, 1.10f), matVendingBody);
            CreatePrimitive("ShopCorner_DisplayBay", PrimitiveType.Cube, shopCorner.transform, new Vector3(-0.08f, 1.65f, -0.56f), new Vector3(0.84f, 1.18f, 0.04f), matVendingGlass);
            CreateLight("ShopCorner_WarmBayLight", LightType.Point, new Vector3(-2.10f, 1.75f, -2.55f), Vector3.zero, new Color(1.0f, 0.90f, 0.66f), 2.4f, 4.2f, stationDragon.transform);

            DragonAltarStation dragonStation = BuildDragonAltarUi(stationDragon, eyeBall.GetComponent<Renderer>(), dragonEyeLight, pupil.transform, clawRenderers, uiFont);

            // 6. Station 3 (East +X): Industrial Relic Vending Machine + Ghost Merchant Corner
            GameObject stationVending = new GameObject("Station3_VendingAndGhost");
            CreateAnchorRoot("VendingMachine", new Vector3(3.2f, 0f, 0.55f), out GameObject vendingPh, stationVending.transform);
            CreatePrimitive("Vending_Body", PrimitiveType.Cube, vendingPh.transform, new Vector3(0, 1.35f, 0), new Vector3(1.1f, 2.7f, 1.7f), matVendingBody);
            CreatePrimitive("VendingSlot_Insert", PrimitiveType.Cube, vendingPh.transform, new Vector3(-0.56f, 1.15f, -0.5f), new Vector3(0.14f, 0.45f, 0.18f), matBrass);
            CreateLight("Vending_ColdLight", LightType.Point, new Vector3(2.1f, 2.1f, 0.55f), Vector3.zero, new Color(0.62f, 0.86f, 1f), 3.6f, 7.2f, stationVending.transform);

            CreateAnchorRoot("GhostMerchant", new Vector3(3.1f, 0f, -1.75f), out GameObject ghostPh, stationVending.transform);
            CreatePrimitive("GhostCorner_Cloak", PrimitiveType.Capsule, ghostPh.transform, new Vector3(0, 1.0f, 0), new Vector3(0.75f, 1.0f, 0.75f), matPitchBlack);
            CreateLight("Ghost_EerieLight", LightType.Point, new Vector3(2.4f, 1.8f, -1.75f), Vector3.zero, new Color(0.45f, 0.65f, 1f), 1.6f, 4.5f, stationVending.transform);

            VendingMachineStation vendingStation = BuildVendingUi(stationVending, uiFont);

            // 7. Minimal Screen-Space Overlay HUD + Right-Side Relic Trigger Popups + EventSystem
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            StandaloneInputModule inputMod = eventSystemObj.AddComponent<StandaloneInputModule>();
            inputMod.forceModuleActive = true;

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
            controller.minimalHud = hud;
            controller.relicTriggerPopups = relicPopups;
            controller.adService = adService;

            // Save scene & add to EditorBuildSettings

            // Auto-bind sculpted OBJ 3D models from Assets/_Project/Models/.
            // Anvil, Sword, Hammer, DragonBars, and TributeBell keep their v9 procedural meshes / 2D sprite anchors
            // so legacy OBJ files do not resurrect the wooden stump, clip the hammer, overlay 3D swords, or hide the dragon eye & carved stone frame.
            var stationBindings = new (string objName, string modelFile, Material mat)[]
            {
                ("Furnace", "Furnace.obj", matDarkForgeStone),
                ("VendingMachine", "VendingMachine.obj", matVendingBody),
                ("GhostMerchant", "GhostMerchant.obj", matGhost)
            };
            foreach (var b in stationBindings)
            {
                var go = GameObject.Find(b.objName);
                if (go != null)
                {
                var inst = TryAttachObjModel(go.transform, b.modelFile, b.mat, Vector3.zero, Vector3.zero, Vector3.one);
                    var anchor = go.GetComponent<AssetSwapAnchor>();
                    if (inst != null && anchor != null && anchor.placeholderRoot != null)
                    {
                        anchor.placeholderRoot.SetActive(false);
                    }
                }
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ForgeTax] 工坊主场景已生成并加入 Build Settings：" + ScenePath + " — 直接点击 Play 即可开玩！");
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
            GameObject canvasObj = CreateWorldCanvas("WallProbBoard_Canvas", parent, new Vector3(0.42f, 2.24f, 4.22f), Vector3.zero, new Vector2(920, 480), 0.0024f);
            AddPanelBg(canvasObj.transform, new Color(0.11f, 0.09f, 0.08f, 0.94f));

            DiegeticWallProbBoard board = canvasObj.AddComponent<DiegeticWallProbBoard>();

            // Row 1: Sword form name (left) + "+Level" (right)
            board.swordNameText = AddText(canvasObj.transform, "SwordName", "粗铁剑胚", font, 44, TextAnchor.MiddleLeft, new Color(0.96f, 0.95f, 0.92f), new Vector2(-130, 188), new Vector2(580, 62));
            board.swordLevelText = AddText(canvasObj.transform, "SwordLevel", "+0", font, 44, TextAnchor.MiddleRight, new Color(0.96f, 0.89f, 0.66f), new Vector2(315, 188), new Vector2(210, 62));
            board.headerText = AddText(canvasObj.transform, "HeaderSummary", "", font, 16, TextAnchor.MiddleCenter, new Color(0.75f, 0.72f, 0.68f, 0.0f), new Vector2(0, 224), new Vector2(840, 22));

            // Row 2: TRIBUTE VALUE + GREAT +2 / +X G · 2.5x (left)  |  Large Gold Value (right)
            board.tributeHeaderText = AddText(canvasObj.transform, "TributeHeader", "TRIBUTE VALUE", font, 20, TextAnchor.MiddleLeft, new Color(0.64f, 0.61f, 0.56f), new Vector2(-240, 132), new Vector2(360, 28));
            board.tributeValueText = AddText(canvasObj.transform, "TributeValue", "320 G", font, 58, TextAnchor.MiddleRight, Color.white, new Vector2(180, 114), new Vector2(480, 74));

            board.greatBadgeText = AddText(canvasObj.transform, "GreatBadge", "GREAT +2", font, 26, TextAnchor.MiddleLeft, new Color(0.78f, 0.62f, 1.00f), new Vector2(-240, 92), new Vector2(360, 36));
            board.greatBonusText = AddText(canvasObj.transform, "GreatBonus", "+192 G  ·  2.5x", font, 22, TextAnchor.MiddleLeft, new Color(0.91f, 0.88f, 0.83f), new Vector2(-240, 54), new Vector2(420, 34));

            // Row 3: Glowing green FRENZY label + timer/charge readout + 10-pip Frenzy bar (right)
            board.frenzyBannerText = AddText(canvasObj.transform, "FrenzyBanner", "FRENZY", font, 28, TextAnchor.MiddleCenter, new Color(0.50f, 0.96f, 0.66f), new Vector2(10, 56), new Vector2(180, 36));
            board.frenzyBannerText.gameObject.SetActive(false);
            board.frenzyLabelText = AddText(canvasObj.transform, "FrenzyLabel", "0 / 10", font, 21, TextAnchor.MiddleRight, new Color(0.78f, 0.75f, 0.71f), new Vector2(280, 62), new Vector2(280, 30));

            board.frenzyPipImages = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                GameObject pip = new GameObject("FrenzyPip_" + i);
                pip.transform.SetParent(canvasObj.transform, false);
                RectTransform rt = pip.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(24, 16);
                rt.anchoredPosition = new Vector2(146 + i * 30, 32);
                Image img = pip.AddComponent<Image>();
                img.color = new Color(0.23f, 0.20f, 0.17f);
                board.frenzyPipImages[i] = img;
            }

            // Row 4: 5-column color-coded odds (破坏 / 损伤 / 维持 / 成功 / 大成功)
            float colY = -44f;
            board.destroyPctText = AddText(canvasObj.transform, "Destroy", "破坏\n0.0%", font, 26, TextAnchor.MiddleCenter, new Color(1.00f, 0.42f, 0.36f), new Vector2(-340, colY), new Vector2(160, 74));
            board.damagePctText = AddText(canvasObj.transform, "Damage", "损伤\n14.3%", font, 26, TextAnchor.MiddleCenter, new Color(1.00f, 0.66f, 0.32f), new Vector2(-170, colY), new Vector2(160, 74));
            board.maintainPctText = AddText(canvasObj.transform, "Maintain", "维持\n23.8%", font, 26, TextAnchor.MiddleCenter, new Color(0.62f, 0.90f, 0.49f), new Vector2(0, colY), new Vector2(160, 74));
            board.successPctText = AddText(canvasObj.transform, "Success", "成功\n52.4%", font, 26, TextAnchor.MiddleCenter, new Color(0.48f, 0.83f, 1.00f), new Vector2(170, colY), new Vector2(160, 74));
            board.greatPctText = AddText(canvasObj.transform, "Great", "大成功\n9.5%", font, 26, TextAnchor.MiddleCenter, new Color(1.00f, 0.85f, 0.36f), new Vector2(340, colY), new Vector2(160, 74));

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

            // Bottom subtle status line
            board.statusBadgeText = AddText(canvasObj.transform, "StatusBadge", "点「熔炉预热」前3锤免碎  ·  点铁砧或「锻造」落锤", font, 20, TextAnchor.MiddleCenter, new Color(0.78f, 0.80f, 0.84f), new Vector2(0, -182), new Vector2(840, 38));
            return board;
        }

        private static DiegeticCalendarBoard BuildCalendarBoard(Transform parent, Font font)
        {
            // Full 7-column x 5-row (30-Day) Paper Calendar mounted left of the probability board (matches ft-2.jpg)
            GameObject canvasObj = CreateWorldCanvas("Calendar_Canvas", parent, new Vector3(-1.58f, 2.15f, 4.22f), Vector3.zero, new Vector2(760, 620), 0.0021f);
            AddPanelBg(canvasObj.transform, new Color(0.88f, 0.83f, 0.73f, 0.97f));

            DiegeticCalendarBoard cal = canvasObj.AddComponent<DiegeticCalendarBoard>();
            cal.titleText = AddText(canvasObj.transform, "Title", "巨龙契约日历 · 第 1 天", font, 24, TextAnchor.MiddleCenter, new Color(0.16f, 0.11f, 0.08f), new Vector2(0, 272), new Vector2(720, 44));

            int totalDays = DiegeticCalendarBoard.TotalCalendarDays; // 30
            int cols = DiegeticCalendarBoard.CalendarColumns;        // 7
            cal.dayCellBackgrounds = new Image[totalDays];
            cal.dayCellTexts = new Text[totalDays];
            cal.pastDayCrossTexts = new Text[totalDays];
            cal.currentDayCircleImages = new Image[totalDays];
            cal.tributeScaleTexts = new Text[totalDays];

            float startX = -306f;
            float startY = 188f;
            float stepX = 102f;
            float stepY = 98f;

            // Dedicated START label positioned cleanly above Day 1
            cal.startLabelText = AddText(canvasObj.transform, "StartLabel", "START", font, 16, TextAnchor.MiddleCenter, new Color(0.73f, 0.11f, 0.11f), new Vector2(startX, startY + 52f), new Vector2(94, 22));

            for (int i = 0; i < totalDays; i++)
            {
                int col = i % cols;
                int row = i / cols;
                int dayNum = i + 1;

                GameObject cell = new GameObject("Day_" + dayNum);
                cell.transform.SetParent(canvasObj.transform, false);
                RectTransform rt = cell.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(94, 88);
                rt.anchoredPosition = new Vector2(startX + col * stepX, startY - row * stepY);
                Image bg = cell.AddComponent<Image>();
                bg.color = new Color(0.90f, 0.85f, 0.76f, 0.95f);
                cal.dayCellBackgrounds[i] = bg;

                // Current-day circular highlight indicator
                GameObject ringObj = new GameObject("CurrentCircle");
                ringObj.transform.SetParent(cell.transform, false);
                RectTransform ringRt = ringObj.AddComponent<RectTransform>();
                ringRt.sizeDelta = new Vector2(60, 60);
                ringRt.anchoredPosition = new Vector2(0, 4);
                Image ringImg = ringObj.AddComponent<Image>();
                ringImg.color = new Color(0.86f, 0.22f, 0.18f, 0.26f);
                ringObj.SetActive(dayNum == 1);
                cal.currentDayCircleImages[i] = ringImg;

                // Day number
                Text txt = AddText(cell.transform, "DayNum", dayNum.ToString(), font, 28, TextAnchor.MiddleCenter, new Color(0.16f, 0.13f, 0.09f), new Vector2(0, 12), new Vector2(86, 44));
                cal.dayCellTexts[i] = txt;

                // Red X overlay for past days
                Text crossTxt = AddText(cell.transform, "PastX", "✕", font, 46, TextAnchor.MiddleCenter, new Color(0.86f, 0.15f, 0.15f, 0.82f), new Vector2(0, 4), new Vector2(84, 72));
                crossTxt.gameObject.SetActive(false);
                cal.pastDayCrossTexts[i] = crossTxt;

                // Blue balance/scale tribute icon on tribute days (3, 6, 9, ..., 30)
                Text scaleTxt = AddText(cell.transform, "TributeScale", "⚖", font, 22, TextAnchor.MiddleCenter, new Color(0.11f, 0.31f, 0.85f, 1f), new Vector2(0, -24), new Vector2(84, 28));
                scaleTxt.gameObject.SetActive(dayNum % 3 == 0);
                cal.tributeScaleTexts[i] = scaleTxt;
            }
            return cal;
        }

        private static DragonAltarStation BuildDragonAltarUi(GameObject stationRoot, Renderer eyeRenderer, Light eyeLight, Transform pupil, Renderer[] claws, Font font)
        {
            DragonAltarStation st = stationRoot.AddComponent<DragonAltarStation>();
            st.dragonEyeRenderer = eyeRenderer;
            st.dragonEyeLight = eyeLight;
            st.dragonPupilTransform = pupil;
            st.clawMarkRenderers = claws;

            GameObject canvasObj = CreateWorldCanvas("TributeSign_Canvas", stationRoot.transform, new Vector3(0f, 1.55f, -3.28f), new Vector3(0f, 180f, 0f), new Vector2(680, 260), 0.0028f);
            AddPanelBg(canvasObj.transform, new Color(0.16f, 0.10f, 0.07f, 0.95f));
            st.tributeSignText = AddText(canvasObj.transform, "TributeTarget", "今日巨龙贡额\n1,800 G", font, 28, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f), new Vector2(0, 62), new Vector2(640, 96));
            st.altarStatusText = AddText(canvasObj.transform, "AltarStatus", "贡台剑值：0 G", font, 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0, -56), new Vector2(640, 110));
            return st;
        }

        private static VendingMachineStation BuildVendingUi(GameObject stationRoot, Font font)
        {
            VendingMachineStation st = stationRoot.AddComponent<VendingMachineStation>();
            GameObject canvasObj = CreateWorldCanvas("VendingDisplay_Canvas", stationRoot.transform, new Vector3(2.62f, 1.65f, 0.55f), new Vector3(0f, 90f, 0f), new Vector2(620, 560), 0.0026f);
            AddPanelBg(canvasObj.transform, new Color(0.07f, 0.10f, 0.22f, 0.95f));

            AddText(canvasObj.transform, "Header", "遗物售卖机（仅收实体剑 · 不收金币）", font, 22, TextAnchor.MiddleCenter, new Color(0.55f, 0.88f, 1f), new Vector2(0, 238), new Vector2(580, 42));
            st.swordCoinCounterText = AddText(canvasObj.transform, "CoinCounter", "00", font, 46, TextAnchor.MiddleCenter, new Color(0.32f, 1f, 0.45f), new Vector2(-190, 165), new Vector2(150, 74));
            st.rerollPriceText = AddText(canvasObj.transform, "RerollPrice", "金币刷新：150 G", font, 22, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f), new Vector2(95, 165), new Vector2(340, 56));

            st.bayTitleTexts = new Text[3];
            st.bayDescTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float y = 65 - i * 110;
                st.bayTitleTexts[i] = AddText(canvasObj.transform, "BayTitle_" + i, $"[{i + 1}] 遗物", font, 23, TextAnchor.MiddleLeft, new Color(0.98f, 0.92f, 0.65f), new Vector2(0, y), new Vector2(560, 38));
                st.bayDescTexts[i] = AddText(canvasObj.transform, "BayDesc_" + i, "效果说明", font, 18, TextAnchor.MiddleLeft, new Color(0.80f, 0.85f, 0.90f), new Vector2(0, y - 34), new Vector2(560, 36));
            }

            GameObject ghostCanvas = CreateWorldCanvas("GhostSign_Canvas", stationRoot.transform, new Vector3(2.85f, 2.25f, -1.75f), new Vector3(0f, 90f, 0f), new Vector2(460, 160), 0.0026f);
            AddPanelBg(ghostCanvas.transform, new Color(0.06f, 0.08f, 0.14f, 0.90f));
            st.ghostCornerStatusText = AddText(ghostCanvas.transform, "GhostStatus", "幽灵商人（每3天到访）", font, 22, TextAnchor.MiddleCenter, new Color(0.55f, 0.82f, 1f), Vector2.zero, new Vector2(430, 130));
            return st;
        }

        private static MinimalHudController BuildMinimalHud(Font font, out RelicTriggerPopupController relicPopups)
        {
            GameObject canvasObj = new GameObject("MinimalHUD_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            GraphicRaycaster raycaster = canvasObj.AddComponent<GraphicRaycaster>();
            raycaster.ignoreReversedGraphics = true;
            raycaster.blockingObjects = GraphicRaycaster.BlockingObjects.None;

            MinimalHudController hud = canvasObj.AddComponent<MinimalHudController>();

            // Top-left corner status strip (safe-area aware, non-raycast-blocking)
            GameObject topBar = CreateUiRect("TopCornerStrip", canvasObj.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -14), new Vector2(650, 46), new Vector2(0, 1));
            Image topBarImg = topBar.AddComponent<Image>();
            topBarImg.color = new Color(0.05f, 0.05f, 0.07f, 0.76f);
            topBarImg.raycastTarget = false;
            hud.topCornerStripRect = topBar.GetComponent<RectTransform>();
            hud.cornerInfoText = AddText(topBar.transform, "CornerInfo", "第 1 天  ·  金币 0 G", font, 19, TextAnchor.MiddleLeft, new Color(0.95f, 0.90f, 0.78f), new Vector2(14, 0), new Vector2(624, 42));

            // Top-right current station label (shifted left by >=188px to clear WeChat top-right capsule)
            GameObject stBar = CreateUiRect("StationLabel", canvasObj.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-188, -14), new Vector2(276, 44), new Vector2(1, 1));
            Image stBarImg = stBar.AddComponent<Image>();
            stBarImg.color = new Color(0.05f, 0.05f, 0.07f, 0.76f);
            stBarImg.raycastTarget = false;
            hud.stationLabelRect = stBar.GetComponent<RectTransform>();
            hud.stationNameText = AddText(stBar.transform, "StationText", "工位 1/4 · 铁砧", font, 18, TextAnchor.MiddleCenter, new Color(0.88f, 0.91f, 0.97f), Vector2.zero, new Vector2(260, 40));

            // Left / Right screen-edge mobile turn arrows (clean touch targets, zero PC key hints)
            hud.turnLeftButton = CreateButton(canvasObj.transform, "TurnLeftBtn", "‹", font, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(74, 136), new Color(0.08f, 0.09f, 0.13f, 0.76f), out Text leftLbl);
            leftLbl.fontSize = 42;
            hud.turnLeftButtonRect = hud.turnLeftButton.GetComponent<RectTransform>();
            hud.turnRightButton = CreateButton(canvasObj.transform, "TurnRightBtn", "›", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-44, 0), new Vector2(74, 136), new Color(0.08f, 0.09f, 0.13f, 0.76f), out Text rightLbl);
            rightLbl.fontSize = 42;
            hud.turnRightButtonRect = hud.turnRightButton.GetComponent<RectTransform>();

            // Toast banner (non-blocking)
            hud.toastText = AddText(canvasObj.transform, "ToastText", "", font, 22, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.32f), new Vector2(0, 232), new Vector2(860, 48));
            hud.toastText.gameObject.SetActive(false);

            // Mobile-sized bottom action bar (68-74px tall touch targets on 1280x720)
            GameObject bottomBar = CreateUiRect("BottomActionBar", canvasObj.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1060, 74), new Vector2(0.5f, 0));
            hud.bottomActionBarRect = bottomBar.GetComponent<RectTransform>();
            hud.cycleSwordButton = CreateButton(bottomBar.transform, "CycleSwordBtn", "选剑", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-396, 0), new Vector2(224, 66), new Color(0.16f, 0.18f, 0.24f, 0.92f), out hud.cycleSwordLabel);
            hud.primaryActionButton = CreateButton(bottomBar.transform, "PrimaryBtn", "锻造 · 长按连打", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-128, 0), new Vector2(280, 72), new Color(0.80f, 0.34f, 0.08f, 0.96f), out hud.primaryActionLabel);
            hud.primaryActionLabel.fontSize = 21;
            hud.secondaryActionButton = CreateButton(bottomBar.transform, "SecondaryBtn", "熔炉预热", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150, 0), new Vector2(244, 66), new Color(0.14f, 0.38f, 0.56f, 0.92f), out hud.secondaryActionLabel);
            hud.tertiaryActionButton = CreateButton(bottomBar.transform, "TertiaryBtn", "发条回溯", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(408, 0), new Vector2(228, 66), new Color(0.24f, 0.18f, 0.36f, 0.92f), out hud.tertiaryActionLabel);

            // Dedicated non-conflicting relic action strip above bottom bar (Crystal Ball + Two-Faced Altar)
            GameObject relicBar = CreateUiRect("RelicActionBar", canvasObj.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 96), new Vector2(680, 56), new Vector2(0.5f, 0));
            hud.relicActionBarRect = relicBar.GetComponent<RectTransform>();
            hud.crystalBallActionButton = CreateButton(relicBar.transform, "CrystalBallBtn", "水晶球揭示", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-168, 0), new Vector2(316, 52), new Color(0.20f, 0.34f, 0.54f, 0.94f), out hud.crystalBallActionLabel);
            hud.discardAltarActionButton = CreateButton(relicBar.transform, "DiscardAltarBtn", "丢弃双面祭坛", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(168, 0), new Vector2(316, 52), new Color(0.46f, 0.18f, 0.32f, 0.94f), out hud.discardAltarActionLabel);
            hud.crystalBallActionButton.gameObject.SetActive(false);
            hud.discardAltarActionButton.gameObject.SetActive(false);

            // Floating relic popups placed BELOW modals in hierarchy so they never cover modal dialogs
            relicPopups = BuildRelicTriggerPopups(canvasObj.transform, font);

            // Modal 1: Day 1 Free 3-Choose-1 Starter Relic (spacious mobile landscape cards with wrapped text)
            hud.starterRelicPanel = CreateModalBox(canvasObj.transform, "StarterRelicModal", "第 1 天免费初始遗物（三选一）", font, new Vector2(960, 400));
            hud.starterRelicButtons = new Button[3];
            hud.starterRelicButtonTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                hud.starterRelicButtons[i] = CreateButton(hud.starterRelicPanel.transform, "StarterBtn_" + i, "遗物", font,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-304 + i * 304, -22), new Vector2(284, 248), new Color(0.16f, 0.21f, 0.31f, 0.98f), out hud.starterRelicButtonTexts[i]);
                Text cardTxt = hud.starterRelicButtonTexts[i];
                cardTxt.rectTransform.sizeDelta = new Vector2(252, 220);
                cardTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                cardTxt.verticalOverflow = VerticalWrapMode.Truncate;
                cardTxt.resizeTextForBestFit = true;
                cardTxt.resizeTextMinSize = 13;
                cardTxt.resizeTextMaxSize = 20;
                cardTxt.lineSpacing = 1.15f;
            }

            // Modal 2: Shatter Rescue
            hud.shatterRescuePanel = CreateModalBox(canvasObj.transform, "ShatterRescueModal", "碎剑危机！", font, new Vector2(720, 300));
            hud.shatterRescueText = AddText(hud.shatterRescuePanel.transform, "RescueDesc", "", font, 21, TextAnchor.MiddleCenter, Color.white, new Vector2(0, 26), new Vector2(640, 80));
            hud.rescueScaleButton = CreateButton(hud.shatterRescuePanel.transform, "ScaleBtn", "使用裂开的龙鳞", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-216, -78), new Vector2(204, 62), new Color(0.15f, 0.48f, 0.32f, 0.96f), out _);
            hud.rescueClockButton = CreateButton(hud.shatterRescuePanel.transform, "ClockBtn", "使用悔恨发条", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -78), new Vector2(204, 62), new Color(0.32f, 0.26f, 0.58f, 0.96f), out _);
            hud.acceptShatterButton = CreateButton(hud.shatterRescuePanel.transform, "AcceptBtn", "放弃（确认碎裂）", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(216, -78), new Vector2(204, 62), new Color(0.52f, 0.14f, 0.14f, 0.96f), out _);
            hud.shatterRescuePanel.SetActive(false);

            // Modal 3: Ghost Merchant
            hud.ghostMerchantPanel = CreateModalBox(canvasObj.transform, "GhostMerchantModal", "幽灵商人货摊（金币交易）", font, new Vector2(780, 560));
            // Up to 7 offers: 6 normal slots (流浪幽灵的账簿) + the credit stand's own slot from day 18 until bought.
            hud.ghostItemButtons = new Button[7];
            hud.ghostItemButtonTexts = new Text[7];
            for (int i = 0; i < 7; i++)
            {
                hud.ghostItemButtons[i] = CreateButton(hud.ghostMerchantPanel.transform, "GhostItem_" + i, "商品", font,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 174 - i * 54), new Vector2(704, 48), new Color(0.14f, 0.18f, 0.28f, 0.96f), out hud.ghostItemButtonTexts[i]);
                Text gTxt = hud.ghostItemButtonTexts[i];
                gTxt.resizeTextForBestFit = true;
                gTxt.resizeTextMinSize = 12;
                gTxt.resizeTextMaxSize = 17;
            }
            hud.closeGhostButton = CreateButton(hud.ghostMerchantPanel.transform, "CloseGhostBtn", "离开幽灵货摊", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -228), new Vector2(240, 52), new Color(0.32f, 0.18f, 0.18f, 0.96f), out _);
            hud.ghostMerchantPanel.SetActive(false);

            // Modal 4: Day 24 Dragon Boss
            hud.bossPanel = CreateModalBox(canvasObj.transform, "DragonBossModal", "第 24 天 · 巨龙终局战", font, new Vector2(720, 320));
            hud.bossStatusText = AddText(hud.bossPanel.transform, "BossStatus", "", font, 21, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.72f), new Vector2(0, 28), new Vector2(650, 102));
            hud.bossSlashButton = CreateButton(hud.bossPanel.transform, "BossSlashBtn", "挥剑斩龙", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-156, -86), new Vector2(276, 64), new Color(0.75f, 0.22f, 0.22f, 0.96f), out _);
            hud.bossUltButton = CreateButton(hud.bossPanel.transform, "BossUltBtn", "+30 终极弑龙斩 (×3)", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(156, -86), new Vector2(276, 64), new Color(0.86f, 0.65f, 0.10f, 0.96f), out _);
            hud.bossPanel.SetActive(false);

            // Modal 5: Victory / Game Over
            hud.endRunPanel = CreateModalBox(canvasObj.transform, "EndRunModal", "轮回结算", font, new Vector2(700, 290));
            hud.endRunTitleText = AddText(hud.endRunPanel.transform, "EndRunTitle", "", font, 24, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.35f), new Vector2(0, 28), new Vector2(630, 72));
            hud.endRunPrimaryButton = CreateButton(hud.endRunPanel.transform, "EndRunPrimaryBtn", "继续", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-148, -74), new Vector2(270, 62), new Color(0.20f, 0.52f, 0.26f, 0.96f), out hud.endRunPrimaryLabel);
            hud.endRunRestartButton = CreateButton(hud.endRunPanel.transform, "EndRunRestartBtn", "开启新轮回", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(156, -74), new Vector2(240, 62), new Color(0.32f, 0.22f, 0.22f, 0.96f), out _);
            hud.endRunPanel.SetActive(false);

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

        private static GameObject CreateWorldCanvas(string name, Transform parent, Vector3 pos, Vector3 euler, Vector2 size, float scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.eulerAngles = euler;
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
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            AssetDatabase.CreateAsset(mat, path);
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
            string path = TexturesDir + "/" + fileName;
            if (isNormalMap)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void BindPbrMaps(Material mat, string prefix, float metallic, float smoothness, Vector2 tiling)
        {
            if (mat == null) return;
            Texture2D albedo = LoadPbrTexture(prefix + "_albedo.jpg", false);
            Texture2D normal = LoadPbrTexture(prefix + "_normal.jpg", true);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", albedo); mat.SetTextureScale("_BaseMap", tiling); }
                if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", albedo); mat.SetTextureScale("_MainTex", tiling); }
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.15f);
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        private static GameObject TryAttachObjModel(Transform parent, string objFileName, Material fallbackMat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
        {
            string path = ModelsDir + "/" + objFileName;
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
            // Attach to AssetSwapAnchor on parent if present so user can still 1-click swap later
            var anchor = parent.GetComponent<AssetSwapAnchor>();
            if (anchor != null)
            {
                anchor.customModelPrefab = prefab;
            }
            return inst;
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
