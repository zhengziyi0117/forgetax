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

            // Dark forge atmosphere
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.08f, 0.07f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.04f, 0.03f, 0.05f);
            RenderSettings.fogDensity = 0.045f;

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Shared URP Lit materials (fallback to Standard if URP not yet bound)
            Material matStone = CreateUrpMaterial("Mat_DarkStone", new Color(0.14f, 0.14f, 0.16f), 0.1f, 0.25f);
            Material matIron = CreateUrpMaterial("Mat_DarkIron", new Color(0.18f, 0.19f, 0.22f), 0.85f, 0.45f);
            Material matWood = CreateUrpMaterial("Mat_DarkWood", new Color(0.26f, 0.16f, 0.10f), 0.05f, 0.30f);
            Material matBrass = CreateUrpMaterial("Mat_Brass", new Color(0.85f, 0.66f, 0.22f), 0.90f, 0.72f);
            Material matBlade = CreateUrpMaterial("Mat_SwordBlade", new Color(0.75f, 0.78f, 0.84f), 0.92f, 0.78f);
            Material matPitchBlack = CreateUrpMaterial("Mat_PitchBlack", new Color(0.01f, 0.01f, 0.01f), 0.0f, 0.0f);
            Material matFurnaceGlow = CreateUrpMaterial("Mat_FurnaceEmbers", new Color(0.95f, 0.30f, 0.05f), 0.0f, 0.1f, new Color(1f, 0.35f, 0.06f) * 2.5f);
            Material matDragonRed = CreateUrpMaterial("Mat_DragonRed", new Color(0.85f, 0.05f, 0.05f), 0.0f, 0.4f, new Color(1f, 0.08f, 0.05f) * 2.5f);
            Material matVendingBody = CreateUrpMaterial("Mat_VendingIndustrial", new Color(0.18f, 0.24f, 0.26f), 0.65f, 0.40f);
            Material matGhost = CreateUrpMaterial("Mat_GhostMerchant", new Color(0.55f, 0.80f, 0.95f), 0.0f, 0.35f, new Color(0.35f, 0.65f, 0.85f) * 0.9f);

            // 1. Workshop Room Shell
            GameObject roomRoot = CreateAnchorRoot("WorkshopRoom", Vector3.zero, out GameObject roomPlaceholder);
            CreatePrimitive("Floor", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, -0.1f, 0), new Vector3(9f, 0.2f, 9f), matStone);
            CreatePrimitive("Ceiling", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 4.1f, 0), new Vector3(9f, 0.2f, 9f), matStone);
            CreatePrimitive("Wall_North_Anvil", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 2f, 4.4f), new Vector3(9f, 4.2f, 0.2f), matStone);
            CreatePrimitive("Wall_West_Furnace", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(-4.4f, 2f, 0), new Vector3(0.2f, 4.2f, 9f), matStone);
            CreatePrimitive("Wall_South_Dragon", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(0, 2f, -4.4f), new Vector3(9f, 4.2f, 0.2f), matStone);
            CreatePrimitive("Wall_East_Vending", PrimitiveType.Cube, roomPlaceholder.transform, new Vector3(4.4f, 2f, 0), new Vector3(0.2f, 4.2f, 9f), matStone);

            // 2. First-Person Camera Rig (Center of Workshop)
            GameObject rigObj = new GameObject("WorkshopCameraRig");
            rigObj.transform.position = new Vector3(0f, 1.55f, 0f);
            WorkshopCameraRig cameraRig = rigObj.AddComponent<WorkshopCameraRig>();

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(rigObj.transform, false);
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.04f);
            camObj.AddComponent<AudioListener>();

            // 3. Station 0 (North +Z): Anvil + Sword + Hammer + Wall Probability Board
            GameObject stationAnvil = new GameObject("Station0_AnvilAndProbBoard");
            GameObject anvilRoot = CreateAnchorRoot("Anvil", new Vector3(0f, 0f, 2.0f), out GameObject anvilPh, stationAnvil.transform);
            CreatePrimitive("Anvil_Base", PrimitiveType.Cube, anvilPh.transform, new Vector3(0, 0.35f, 0), new Vector3(0.9f, 0.7f, 0.55f), matWood);
            CreatePrimitive("Anvil_Top", PrimitiveType.Cube, anvilPh.transform, new Vector3(0, 0.85f, 0), new Vector3(1.15f, 0.32f, 0.48f), matIron);

            // Sword centered on anvil face (anvil at z=2); placeholder until form mesh swap
            GameObject swordRoot = CreateAnchorRoot("Sword", new Vector3(0.22f, 1.22f, 2.0f), out GameObject swordPh, stationAnvil.transform);
            // Mild tip; OBJ meshes are flat Y-thick so workshop camera sees the broad face
            swordPh.transform.localEulerAngles = new Vector3(22f, 0f, 0f);
            GameObject bladeObj = CreatePrimitive("SwordBlade", PrimitiveType.Cube, swordPh.transform, new Vector3(0.15f, 0.03f, 0f), new Vector3(1.05f, 0.05f, 0.22f), matBlade);
            CreatePrimitive("SwordGuard", PrimitiveType.Cube, swordPh.transform, new Vector3(-0.38f, 0.03f, 0f), new Vector3(0.08f, 0.07f, 0.42f), matBrass);
            CreatePrimitive("SwordHandle", PrimitiveType.Cylinder, swordPh.transform, new Vector3(-0.55f, 0.03f, 0f), new Vector3(0.06f, 0.16f, 0.06f), matWood, new Vector3(0, 0, 90));

            // Hammer rests clear of blade tip (right/up, no intersection at rest)
            GameObject hammerRoot = CreateAnchorRoot("Hammer", new Vector3(1.05f, 1.55f, 1.70f), out GameObject hammerPh, stationAnvil.transform);
            CreatePrimitive("HammerHandle", PrimitiveType.Cylinder, hammerPh.transform, new Vector3(0, 0.25f, 0), new Vector3(0.05f, 0.28f, 0.05f), matWood);
            CreatePrimitive("HammerHead", PrimitiveType.Cube, hammerPh.transform, new Vector3(0, 0.52f, 0), new Vector3(0.28f, 0.16f, 0.16f), matIron);

            // Spark particle system over anvil
            GameObject sparkObj = new GameObject("AnvilSparks");
            sparkObj.transform.SetParent(stationAnvil.transform, false);
            sparkObj.transform.position = new Vector3(0f, 1.22f, 2.0f);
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

            // Rim spotlight over anvil + sword glow light
            CreateLight("Anvil_RimSpotLight", LightType.Spot, new Vector3(0f, 3.4f, 1.6f), new Vector3(72f, 0f, 0f), new Color(1f, 0.86f, 0.68f), 6.5f, 10f, stationAnvil.transform);
            Light swordLight = CreateLight("Sword_GlowLight", LightType.Point, new Vector3(0f, 1.35f, 2.0f), Vector3.zero, new Color(1f, 0.5f, 0.15f), 0.6f, 3.5f, stationAnvil.transform);

            AnvilSwordVisual anvilVisual = stationAnvil.AddComponent<AnvilSwordVisual>();
            anvilVisual.bladeRenderer = bladeObj.GetComponent<Renderer>();
            anvilVisual.formMeshFilter = bladeObj.GetComponent<MeshFilter>();
            anvilVisual.swordRoot = swordRoot.transform;
            anvilVisual.hammerPivot = hammerRoot.transform;
            anvilVisual.sparkParticles = sparks;
            anvilVisual.swordGlowLight = swordLight;

            // Diegetic Wall Probability Board behind Anvil
            // Probability board centered-right on north wall; calendar fully left so columns 6/12/18/24 stay readable (ft-2 framing).
            DiegeticWallProbBoard wallProbBoard = BuildWallProbBoard(stationAnvil.transform, uiFont);
            DiegeticCalendarBoard calendarBoard = BuildCalendarBoard(stationAnvil.transform, uiFont);

            // 4. Station 1 (West -X): Furnace
            GameObject stationFurnace = new GameObject("Station1_Furnace");
            GameObject furnaceRoot = CreateAnchorRoot("Furnace", new Vector3(-3.3f, 0f, -0.7f), out GameObject furnacePh, stationFurnace.transform);
            CreatePrimitive("Furnace_Body", PrimitiveType.Cube, furnacePh.transform, new Vector3(0, 1.25f, 0), new Vector3(1.4f, 2.5f, 1.6f), matStone);
            CreatePrimitive("Furnace_MouthEmbers", PrimitiveType.Cube, furnacePh.transform, new Vector3(0.62f, 0.95f, 0), new Vector3(0.25f, 0.7f, 0.9f), matFurnaceGlow);
            CreateLight("Furnace_WarmLight", LightType.Point, new Vector3(-2.1f, 1.15f, -0.7f), Vector3.zero, new Color(1f, 0.42f, 0.10f), 4.5f, 7.5f, stationFurnace.transform);

            // 5. Station 2 (South -Z): Pitch-Black Dragon Bars + Red Vertical-Slit Eye + 3 Claw Marks + Tribute Altar & Brass Bell
            GameObject stationDragon = new GameObject("Station2_DragonAltarAndBell");
            GameObject barsRoot = CreateAnchorRoot("DragonBars", new Vector3(0f, 0f, -3.5f), out GameObject barsPh, stationDragon.transform);
            CreatePrimitive("DragonBackdrop_PitchBlack", PrimitiveType.Cube, barsPh.transform, new Vector3(0, 2.0f, -0.65f), new Vector3(4.6f, 3.6f, 0.15f), matPitchBlack);
            for (int i = -4; i <= 4; i++)
            {
                CreatePrimitive("IronBar_" + i, PrimitiveType.Cylinder, barsPh.transform, new Vector3(i * 0.48f, 1.9f, 0f), new Vector3(0.08f, 1.85f, 0.08f), matIron);
            }

            // Single Glowing Red Vertical-Slit Dragon Eye
            GameObject eyeBall = CreatePrimitive("DragonEye_Glow", PrimitiveType.Sphere, barsPh.transform, new Vector3(0f, 2.25f, -0.42f), new Vector3(0.55f, 0.34f, 0.22f), matDragonRed);
            GameObject pupil = CreatePrimitive("DragonEye_SlitPupil", PrimitiveType.Cube, eyeBall.transform, new Vector3(0f, 0f, 0.55f), new Vector3(0.22f, 0.85f, 0.25f), matPitchBlack);
            Light dragonEyeLight = CreateLight("DragonEye_RedLight", LightType.Point, new Vector3(0f, 2.25f, -2.9f), Vector3.zero, new Color(1f, 0.08f, 0.05f), 2.5f, 6.5f, stationDragon.transform);

            // 3 Glowing Red Claw Marks (Dragon Rage 0-3)
            Renderer[] clawRenderers = new Renderer[3];
            for (int c = 0; c < 3; c++)
            {
                GameObject claw = CreatePrimitive("DragonClaw_" + c, PrimitiveType.Cube, barsPh.transform,
                    new Vector3(-1.85f + c * 0.22f, 2.55f, 0.18f), new Vector3(0.06f, 0.65f, 0.04f), matDragonRed, new Vector3(0, 0, -18f));
                clawRenderers[c] = claw.GetComponent<Renderer>();
            }

            // Tribute Altar Table + Brass Desk Bell
            CreatePrimitive("AltarTable", PrimitiveType.Cube, stationDragon.transform, new Vector3(0f, 0.45f, -2.1f), new Vector3(1.8f, 0.9f, 0.85f), matWood);
            GameObject bellRoot = CreateAnchorRoot("TributeBell", new Vector3(0.58f, 0.96f, -1.95f), out GameObject bellPh, stationDragon.transform);
            CreatePrimitive("TributeBell_Dome", PrimitiveType.Sphere, bellPh.transform, new Vector3(0, 0.06f, 0), new Vector3(0.24f, 0.16f, 0.24f), matBrass);
            CreatePrimitive("TributeBell_Button", PrimitiveType.Cylinder, bellPh.transform, new Vector3(0, 0.15f, 0), new Vector3(0.06f, 0.04f, 0.06f), matBrass);

            DragonAltarStation dragonStation = BuildDragonAltarUi(stationDragon, eyeBall.GetComponent<Renderer>(), dragonEyeLight, pupil.transform, clawRenderers, uiFont);

            // 6. Station 3 (East +X): Industrial Relic Vending Machine + Ghost Merchant Corner
            GameObject stationVending = new GameObject("Station3_VendingAndGhost");
            GameObject vendingRoot = CreateAnchorRoot("VendingMachine", new Vector3(3.2f, 0f, 0.55f), out GameObject vendingPh, stationVending.transform);
            CreatePrimitive("Vending_Body", PrimitiveType.Cube, vendingPh.transform, new Vector3(0, 1.35f, 0), new Vector3(1.1f, 2.7f, 1.7f), matVendingBody);
            CreatePrimitive("VendingSlot_Insert", PrimitiveType.Cube, vendingPh.transform, new Vector3(-0.56f, 1.15f, -0.5f), new Vector3(0.14f, 0.45f, 0.18f), matBrass);
            CreateLight("Vending_ColdLight", LightType.Point, new Vector3(2.1f, 2.1f, 0.55f), Vector3.zero, new Color(0.55f, 0.82f, 1f), 2.4f, 6f, stationVending.transform);

            GameObject ghostRoot = CreateAnchorRoot("GhostMerchant", new Vector3(3.1f, 0f, -1.75f), out GameObject ghostPh, stationVending.transform);
            CreatePrimitive("GhostCorner_Cloak", PrimitiveType.Capsule, ghostPh.transform, new Vector3(0, 1.0f, 0), new Vector3(0.75f, 1.0f, 0.75f), matPitchBlack);
            CreateLight("Ghost_EerieLight", LightType.Point, new Vector3(2.4f, 1.8f, -1.75f), Vector3.zero, new Color(0.45f, 0.65f, 1f), 1.6f, 4.5f, stationVending.transform);

            VendingMachineStation vendingStation = BuildVendingUi(stationVending, uiFont);

            // 7. Minimal Screen-Space Overlay HUD + EventSystem
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<StandaloneInputModule>();

            MinimalHudController hud = BuildMinimalHud(uiFont);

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
            controller.adService = adService;

            // Save scene & add to EditorBuildSettings

            // Auto-bind all 8 sculpted OBJ 3D models from Assets/_Project/Models/ (with AssetSwapAnchor preserved)
            var stationBindings = new (string objName, string modelFile, Material mat)[]
            {
                ("Anvil", "Anvil.obj", matIron),
                ("Sword", "Sword.obj", matBlade),
                ("Hammer", "Hammer.obj", matIron),
                ("Furnace", "Furnace.obj", matStone),
                ("DragonBars", "DragonBars.obj", matIron),
                ("TributeBell", "TributeBell.obj", matBrass),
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
            GameObject canvasObj = CreateWorldCanvas("WallProbBoard_Canvas", parent, new Vector3(0.55f, 2.28f, 4.22f), Vector3.zero, new Vector2(720, 420), 0.0032f);
            AddPanelBg(canvasObj.transform, new Color(0.06f, 0.06f, 0.08f, 0.94f));

            DiegeticWallProbBoard board = canvasObj.AddComponent<DiegeticWallProbBoard>();
            board.headerText = AddText(canvasObj.transform, "Header", "+0 粗铁剑胚 | 320 G", font, 30, TextAnchor.MiddleCenter, new Color(0.98f, 0.88f, 0.45f), new Vector2(0, 175), new Vector2(780, 56));
            board.destroyPctText = AddText(canvasObj.transform, "Destroy", "破坏 0.0%", font, 28, TextAnchor.MiddleLeft, new Color(0.97f, 0.32f, 0.32f), new Vector2(-210, 105), new Vector2(320, 44));
            board.damagePctText = AddText(canvasObj.transform, "Damage", "损伤 14.3%", font, 28, TextAnchor.MiddleLeft, new Color(0.98f, 0.58f, 0.24f), new Vector2(-210, 55), new Vector2(320, 44));
            board.maintainPctText = AddText(canvasObj.transform, "Maintain", "维持 23.8%", font, 28, TextAnchor.MiddleLeft, new Color(0.75f, 0.78f, 0.84f), new Vector2(-210, 5), new Vector2(320, 44));
            board.successPctText = AddText(canvasObj.transform, "Success", "成功 52.4%", font, 28, TextAnchor.MiddleLeft, new Color(0.35f, 0.80f, 0.98f), new Vector2(180, 80), new Vector2(320, 44));
            board.greatPctText = AddText(canvasObj.transform, "Great", "大成功 9.5%", font, 28, TextAnchor.MiddleLeft, new Color(0.99f, 0.86f, 0.24f), new Vector2(180, 25), new Vector2(320, 44));
            board.statusBadgeText = AddText(canvasObj.transform, "StatusBadge", "按 [F] 预热 | 按 [空格] 锻造", font, 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0, -68), new Vector2(760, 42));
            board.frenzyLabelText = AddText(canvasObj.transform, "FrenzyLabel", "入神充能：0 / 10", font, 22, TextAnchor.MiddleCenter, new Color(1f, 0.78f, 0.28f), new Vector2(0, -120), new Vector2(760, 36));

            board.frenzyPipImages = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                GameObject pip = new GameObject("FrenzyPip_" + i);
                pip.transform.SetParent(canvasObj.transform, false);
                RectTransform rt = pip.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(56, 28);
                rt.anchoredPosition = new Vector2(-297 + i * 66, -168);
                Image img = pip.AddComponent<Image>();
                img.color = new Color(0.18f, 0.18f, 0.22f);
                board.frenzyPipImages[i] = img;
            }
            return board;
        }

        private static DiegeticCalendarBoard BuildCalendarBoard(Transform parent, Font font)
        {
            GameObject canvasObj = CreateWorldCanvas("Calendar_Canvas", parent, new Vector3(-1.85f, 2.15f, 4.22f), Vector3.zero, new Vector2(620, 780), 0.0024f);
            AddPanelBg(canvasObj.transform, new Color(0.86f, 0.80f, 0.68f, 0.96f));

            DiegeticCalendarBoard cal = canvasObj.AddComponent<DiegeticCalendarBoard>();
            cal.titleText = AddText(canvasObj.transform, "Title", "巨龙契约日历 · 24天", font, 24, TextAnchor.MiddleCenter, new Color(0.16f, 0.10f, 0.08f), new Vector2(0, 215), new Vector2(720, 48));
            cal.dayCellBackgrounds = new Image[24];
            cal.dayCellTexts = new Text[24];

            for (int i = 0; i < 24; i++)
            {
                int col = i % 6;
                int row = i / 6;
                GameObject cell = new GameObject("Day_" + (i + 1));
                cell.transform.SetParent(canvasObj.transform, false);
                RectTransform rt = cell.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(106, 86);
                rt.anchoredPosition = new Vector2(-285 + col * 114, 128 - row * 98);
                Image bg = cell.AddComponent<Image>();
                bg.color = new Color(0.92f, 0.88f, 0.80f);
                cal.dayCellBackgrounds[i] = bg;

                Text txt = AddText(cell.transform, "Label", (i + 1).ToString(), font, 22, TextAnchor.MiddleCenter, new Color(0.14f, 0.22f, 0.10f), Vector2.zero, new Vector2(98, 78));
                cal.dayCellTexts[i] = txt;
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

        private static MinimalHudController BuildMinimalHud(Font font)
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

            // Top-left minimal corner strip
            GameObject topBar = CreateUiRect("TopCornerStrip", canvasObj.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -18), new Vector2(680, 44), new Vector2(0, 1));
            topBar.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.07f, 0.72f);
            hud.cornerInfoText = AddText(topBar.transform, "CornerInfo", "第 1 天 | 金币 0 G", font, 19, TextAnchor.MiddleLeft, new Color(0.95f, 0.90f, 0.78f), new Vector2(12, 0), new Vector2(656, 40));

            // Top-right current station label
            GameObject stBar = CreateUiRect("StationLabel", canvasObj.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -18), new Vector2(320, 40), new Vector2(1, 1));
            stBar.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.07f, 0.72f);
            hud.stationNameText = AddText(stBar.transform, "StationText", "工位 1/4 · 铁砧", font, 18, TextAnchor.MiddleCenter, new Color(0.85f, 0.88f, 0.95f), Vector2.zero, new Vector2(300, 36));

            // Left / Right screen-edge turn arrows
            hud.turnLeftButton = CreateButton(canvasObj.transform, "TurnLeftBtn", "◀\n[A]", font, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(68, 120), new Color(0.08f, 0.08f, 0.11f, 0.68f), out _);
            hud.turnRightButton = CreateButton(canvasObj.transform, "TurnRightBtn", "▶\n[D]", font, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-46, 0), new Vector2(68, 120), new Color(0.08f, 0.08f, 0.11f, 0.68f), out _);

            // Toast banner
            hud.toastText = AddText(canvasObj.transform, "ToastText", "", font, 22, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.32f), new Vector2(0, 245), new Vector2(820, 44));
            hud.toastText.gameObject.SetActive(false);

            // Compact bottom action bar
            GameObject bottomBar = CreateUiRect("BottomActionBar", canvasObj.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(980, 62), new Vector2(0.5f, 0));
            hud.cycleSwordButton = CreateButton(bottomBar.transform, "CycleSwordBtn", "换剑", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-370, 0), new Vector2(210, 52), new Color(0.16f, 0.18f, 0.24f, 0.88f), out hud.cycleSwordLabel);
            hud.primaryActionButton = CreateButton(bottomBar.transform, "PrimaryBtn", "落锤锻造", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120, 0), new Vector2(250, 54), new Color(0.76f, 0.32f, 0.08f, 0.94f), out hud.primaryActionLabel);
            hud.secondaryActionButton = CreateButton(bottomBar.transform, "SecondaryBtn", "熔炉预热", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(140, 0), new Vector2(230, 52), new Color(0.14f, 0.36f, 0.52f, 0.90f), out hud.secondaryActionLabel);
            hud.tertiaryActionButton = CreateButton(bottomBar.transform, "TertiaryBtn", "发条回溯", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(380, 0), new Vector2(210, 52), new Color(0.24f, 0.18f, 0.34f, 0.88f), out hud.tertiaryActionLabel);

            // Dedicated non-conflicting relic action strip above bottom bar (Crystal Ball + Two-Faced Altar)
            GameObject relicBar = CreateUiRect("RelicActionBar", canvasObj.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 86), new Vector2(660, 48), new Vector2(0.5f, 0));
            hud.crystalBallActionButton = CreateButton(relicBar.transform, "CrystalBallBtn", "水晶球揭示", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-160, 0), new Vector2(300, 44), new Color(0.20f, 0.34f, 0.54f, 0.92f), out hud.crystalBallActionLabel);
            hud.discardAltarActionButton = CreateButton(relicBar.transform, "DiscardAltarBtn", "丢弃双面祭坛", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(160, 0), new Vector2(300, 44), new Color(0.46f, 0.18f, 0.32f, 0.92f), out hud.discardAltarActionLabel);
            hud.crystalBallActionButton.gameObject.SetActive(false);
            hud.discardAltarActionButton.gameObject.SetActive(false);

            // Modal 1: Day 1 Free 3-Choose-1 Starter Relic
            hud.starterRelicPanel = CreateModalBox(canvasObj.transform, "StarterRelicModal", "第 1 天免费初始遗物（三选一）", font, new Vector2(780, 320));
            hud.starterRelicButtons = new Button[3];
            hud.starterRelicButtonTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                hud.starterRelicButtons[i] = CreateButton(hud.starterRelicPanel.transform, "StarterBtn_" + i, "遗物", font,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240 + i * 240, -20), new Vector2(220, 170), new Color(0.16f, 0.20f, 0.28f, 0.96f), out hud.starterRelicButtonTexts[i]);
            }

            // Modal 2: Shatter Rescue
            hud.shatterRescuePanel = CreateModalBox(canvasObj.transform, "ShatterRescueModal", "碎剑危机！", font, new Vector2(620, 260));
            hud.shatterRescueText = AddText(hud.shatterRescuePanel.transform, "RescueDesc", "", font, 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0, 24), new Vector2(560, 70));
            hud.rescueScaleButton = CreateButton(hud.shatterRescuePanel.transform, "ScaleBtn", "使用裂开的龙鳞", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-190, -68), new Vector2(180, 52), new Color(0.15f, 0.48f, 0.32f, 0.95f), out _);
            hud.rescueClockButton = CreateButton(hud.shatterRescuePanel.transform, "ClockBtn", "使用悔恨发条", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -68), new Vector2(180, 52), new Color(0.32f, 0.26f, 0.58f, 0.95f), out _);
            hud.acceptShatterButton = CreateButton(hud.shatterRescuePanel.transform, "AcceptBtn", "放弃（确认碎裂）", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190, -68), new Vector2(180, 52), new Color(0.52f, 0.14f, 0.14f, 0.95f), out _);
            hud.shatterRescuePanel.SetActive(false);

            // Modal 3: Ghost Merchant
            hud.ghostMerchantPanel = CreateModalBox(canvasObj.transform, "GhostMerchantModal", "幽灵商人货摊（金币交易）", font, new Vector2(720, 520));
            // Up to 7 offers: 6 normal slots (流浪幽灵的账簿) + the credit stand's own slot from day 18 until bought.
            hud.ghostItemButtons = new Button[7];
            hud.ghostItemButtonTexts = new Text[7];
            for (int i = 0; i < 7; i++)
            {
                hud.ghostItemButtons[i] = CreateButton(hud.ghostMerchantPanel.transform, "GhostItem_" + i, "商品", font,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 160 - i * 48), new Vector2(650, 44), new Color(0.14f, 0.18f, 0.28f, 0.95f), out hud.ghostItemButtonTexts[i]);
            }
            hud.closeGhostButton = CreateButton(hud.ghostMerchantPanel.transform, "CloseGhostBtn", "离开幽灵货摊", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -210), new Vector2(220, 44), new Color(0.32f, 0.18f, 0.18f, 0.95f), out _);
            hud.ghostMerchantPanel.SetActive(false);

            // Modal 4: Day 24 Dragon Boss
            hud.bossPanel = CreateModalBox(canvasObj.transform, "DragonBossModal", "第 24 天 · 巨龙终局战", font, new Vector2(680, 290));
            hud.bossStatusText = AddText(hud.bossPanel.transform, "BossStatus", "", font, 21, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.72f), new Vector2(0, 25), new Vector2(620, 96));
            hud.bossSlashButton = CreateButton(hud.bossPanel.transform, "BossSlashBtn", "挥剑斩龙 [Space]", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-145, -78), new Vector2(250, 56), new Color(0.75f, 0.22f, 0.22f, 0.96f), out _);
            hud.bossUltButton = CreateButton(hud.bossPanel.transform, "BossUltBtn", "+30 终极弑龙斩 (×3)", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(145, -78), new Vector2(250, 56), new Color(0.86f, 0.65f, 0.10f, 0.96f), out _);
            hud.bossPanel.SetActive(false);

            // Modal 5: Victory / Game Over
            hud.endRunPanel = CreateModalBox(canvasObj.transform, "EndRunModal", "轮回结算", font, new Vector2(640, 260));
            hud.endRunTitleText = AddText(hud.endRunPanel.transform, "EndRunTitle", "", font, 24, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.35f), new Vector2(0, 26), new Vector2(580, 66));
            hud.endRunPrimaryButton = CreateButton(hud.endRunPanel.transform, "EndRunPrimaryBtn", "继续", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-135, -66), new Vector2(250, 54), new Color(0.20f, 0.52f, 0.26f, 0.96f), out hud.endRunPrimaryLabel);
            hud.endRunRestartButton = CreateButton(hud.endRunPanel.transform, "EndRunRestartBtn", "开启新轮回", font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150, -66), new Vector2(220, 54), new Color(0.32f, 0.22f, 0.22f, 0.96f), out _);
            hud.endRunPanel.SetActive(false);

            return hud;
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
            bg.AddComponent<Image>().color = color;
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
            GameObject panel = CreateUiRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            panel.AddComponent<Image>().color = new Color(0.06f, 0.06f, 0.09f, 0.96f);
            AddText(panel.transform, "ModalTitle", title, font, 24, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.32f), new Vector2(0, size.y * 0.5f - 36f), new Vector2(size.x - 32f, 44f));
            return panel;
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
