using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Controls the industrial Relic Vending Machine (v25 1:1 Steam ForgeTax showcase):
    /// - Instantiates real sculpted 3D relic models inside the 3 brass-framed sage-green bays
    ///   using RelicModelLibrary (zero material leaks), slowly rotating in PlayMode.
    /// - Hides the legacy misaligned 4x2 overlapping text canvas so models are never obscured,
    ///   and attaches clean dark-slate plaques under each bay (name + N 剑币 / 已售罄)
    ///   plus aligned lower-panel 00 counter & refresh price.
    /// - Re-aligns 3D hit volumes for slots 0..2 directly over the 3 physical brass windows,
    ///   and keeps slots 0..6 (MaxShopSlots=7) synced for late-game expanded shelves.
    /// </summary>
    public sealed class VendingMachineStation : MonoBehaviour
    {
        public const int MaxShopSlots = 7;
        public const int PhysicalBayCount = 3;

        public Text swordCoinCounterText;
        public Text rerollPriceText;
        public Text[] bayTitleTexts;
        public Text[] bayDescTexts;
        public GameObject[] bayRoots;
        public GameObject[] shopSlotHitVolumes;
        public WorkshopInteractable[] shopSlotInteractables;
        public Text ghostCornerStatusText;

        // v25 3D showcase runtime state (attached under VendingMachine without touching WorkshopMain.unity)
        private Transform _vendingMachineRoot;
        private GameObject _showcaseRoot;
        private readonly Transform[] _bayModelAnchors = new Transform[PhysicalBayCount];
        private readonly string[] _bayLoadedRelicIds = new string[PhysicalBayCount];
        private readonly Text[] _bayPlaqueNameTexts = new Text[PhysicalBayCount];
        private readonly Text[] _bayPlaquePriceTexts = new Text[PhysicalBayCount];
        private readonly GameObject[] _bayPlaqueRoots = new GameObject[PhysicalBayCount];
        private Text _lowerCoinCounterText;
        private Text _lowerRerollPriceText;
        private bool _showcaseBuilt;

        // Exact local coordinates inside VendingMachine.obj's 3 physical brass bays (facing +Z)
        private static readonly Vector3[] BayLocalFloorCenters = new Vector3[PhysicalBayCount]
        {
            new Vector3( 0.74f, 1.155f, 0.16f),
            new Vector3( 0.00f, 1.155f, 0.16f),
            new Vector3(-0.74f, 1.155f, 0.16f),
        };

        private static readonly Color PriceAffordableColor = new Color(0.40f, 0.96f, 0.52f, 1f);
        private static readonly Color PriceShortColor = new Color(0.95f, 0.42f, 0.36f, 1f);
        private static readonly Color SoldOutColor = new Color(0.58f, 0.58f, 0.60f, 1f);

        private static string FateOutcomeName(int outcome)
        {
            switch (outcome)
            {
                case 1: return "破坏";
                case 2: return "损伤";
                case 3: return "维持";
                case 4: return "成功";
                case 5: return "大成功";
                default: return null;
            }
        }

        private static void SetActiveSafe(GameObject[] arr, int i, bool active)
        {
            if (arr != null && i < arr.Length && arr[i] != null && arr[i].activeSelf != active)
            {
                arr[i].SetActive(active);
            }
        }

        private void OnEnable() { }
        private void OnDisable() { }

        private void Awake()
        {
            EnsureShowcaseBuilt();
        }


        // -------------------- v25 visual polish: runtime restyle (no scene edits) --------------------
        private static MaterialPropertyBlock _restyleMpb;
        private bool _restyled;
        private GameObject _insertGraphicRoot;
        private RectTransform _hoverPillRect;
        private Vector2 _hoverPillBasePos;
        private bool _hoverPillMoved;

        private static readonly System.Collections.Generic.Dictionary<string, Material> _darkMats = new System.Collections.Generic.Dictionary<string, Material>();
        private static Material DarkShared(string kind, Color c)
        {
            if (_darkMats.TryGetValue(kind, out Material m) && m != null) return m;
            // Shaded WorkshopLit washes dark tints into mustard under the warm vending lights, so the restyle
            // uses a cached unlit shared material per colour (one material per kind, never per instance).
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            m = new Material(sh) { name = "Mat_VendingRestyle_" + kind };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            _darkMats[kind] = m;
            return m;
        }

        private static void TintRenderer(Renderer r, Color c, Color? emission = null)
        {
            if (r == null) return;
            if (_restyleMpb == null) _restyleMpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_restyleMpb);
            _restyleMpb.SetColor("_BaseColor", c);
            _restyleMpb.SetColor("_Color", c);
            if (emission.HasValue) _restyleMpb.SetColor("_EmissionColor", emission.Value);
            r.SetPropertyBlock(_restyleMpb);
        }

        private static GameObject MakeBox(string name, Transform parent, Vector3 pos, Vector3 size, string matKind, Color tint)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            Collider col = go.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = DarkShared("box_" + matKind + "_" + ColorUtility.ToHtmlStringRGB(tint), tint);
            return go;
        }

        private void RestyleVendingAppearance()
        {
            if (_restyled || _vendingMachineRoot == null) return;
            _restyled = true;

            // Dark metal body, dark-green glass interior, dark wood lower panel.
            foreach (Renderer r in _vendingMachineRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string n = r.gameObject.name;
                Transform p = r.transform.parent;
                string pn = p != null ? p.name : "";
                if (n.StartsWith("BayRelic") || n.StartsWith("RelicObj") || pn.StartsWith("RelicObj")) continue;
                if (n == "Vending_SageBayBackWall") r.sharedMaterial = GetBayBackplateMaterial();
                else if (n.StartsWith("Vending_BaySideCheek")) r.sharedMaterial = DarkShared("cheek", new Color(0.09f, 0.09f, 0.10f, 1f));
                else if (n == "Vending_Body") TintRenderer(r, new Color(0.16f, 0.16f, 0.17f, 1f));
                else if (n == "VendingSlot_Insert") TintRenderer(r, new Color(0.55f, 0.43f, 0.20f, 1f));
            }
            Transform model = _vendingMachineRoot.Find("VendingMachine_Model");
            if (model != null)
            {
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    Material[] mats = r.sharedMaterials;
                    // Whole-renderer tint is fine: chassis dominates; per-submesh via sharedMaterials is not possible with one MPB,
                    // so tint by renderer name when the importer split submeshes into child renderers.
                    string key = (r.gameObject.name + " " + (mats != null && mats.Length > 0 && mats[0] != null ? mats[0].name : "")).ToLowerInvariant();
                    if (r.gameObject.name == "protruding_sword") { r.enabled = false; continue; }
                    if (key.Contains("brass")) { }
                    else if (key.Contains("altar") || r.gameObject.name == "slot_trim") r.sharedMaterial = DarkShared("lowerwood", new Color(0.20f, 0.12f, 0.07f, 1f));
                    else r.sharedMaterial = DarkShared("chassis", new Color(0.15f, 0.155f, 0.165f, 1f));
                }
            }

            Transform root = _showcaseRoot != null ? _showcaseRoot.transform : _vendingMachineRoot;
            // Dark wooden lower panel overlay across the lower front face
            MakeBox("VendingLowerWoodPanel_v25", root, new Vector3(0f, 0.56f, 0.592f), new Vector3(2.30f, 0.86f, 0.012f), "wood", new Color(0.23f, 0.15f, 0.09f, 1f));
            // Dark metal top band
            MakeBox("VendingTopBand_v25", root, new Vector3(0f, 2.13f, 0.584f), new Vector3(2.44f, 0.24f, 0.012f), "iron", new Color(0.10f, 0.10f, 0.11f, 1f));

            BuildInsertGraphic(root);
        }

        private static Vector3 FlipX(Vector3 p) { return new Vector3(-p.x, p.y, p.z); }

        // Local +X of the vending root points to the viewer's LEFT, so every x offset is mirrored.
        private void AddSwordIcon(Vector3 ic, float zz, string tag)
        {
            Color steel = new Color(0.88f, 0.86f, 0.80f, 1f);
            Color brass = new Color(0.80f, 0.62f, 0.30f, 1f);
            Color grip = new Color(0.55f, 0.22f, 0.16f, 1f);
            // Upright sword, tip up (as in ref_03_vending_front)
            MakeBox("InsertIconBlade" + tag, _insertGraphicRoot.transform, ic + new Vector3(0f, 0.030f, 0f), new Vector3(0.022f, 0.110f, zz), "icon", steel);
            GameObject tip = MakeBox("InsertIconTip" + tag, _insertGraphicRoot.transform, ic + new Vector3(0f, 0.090f, 0f), new Vector3(0.017f, 0.017f, zz), "icon", steel);
            tip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            MakeBox("InsertIconGuard" + tag, _insertGraphicRoot.transform, ic + new Vector3(0f, -0.030f, 0.001f), new Vector3(0.064f, 0.012f, zz), "icon", brass);
            MakeBox("InsertIconGrip" + tag, _insertGraphicRoot.transform, ic + new Vector3(0f, -0.056f, 0f), new Vector3(0.015f, 0.042f, zz), "icon", grip);
            MakeBox("InsertIconPommel" + tag, _insertGraphicRoot.transform, ic + new Vector3(0f, -0.082f, 0.001f), new Vector3(0.026f, 0.013f, zz), "icon", brass);
        }

        private void BuildInsertGraphic(Transform root)
        {
            // Lower-left sword insertion slot graphic: brass-framed slot + sword icon + ×1 (matches ref_03_vending_front).
            _insertGraphicRoot = new GameObject("VendingInsertGraphic_v25");
            _insertGraphicRoot.transform.SetParent(root, false);
            Vector3 c = new Vector3(0.62f, 0.60f, 0.600f);
            MakeBox("InsertFrame", _insertGraphicRoot.transform, c, new Vector3(0.78f, 0.62f, 0.010f), "brass", new Color(0.70f, 0.54f, 0.26f, 1f));
            MakeBox("InsertPlate", _insertGraphicRoot.transform, c + new Vector3(0f, 0f, 0.004f), new Vector3(0.72f, 0.56f, 0.010f), "iron", new Color(0.07f, 0.06f, 0.05f, 1f));
            // Slot opening
            MakeBox("InsertSlotMouth", _insertGraphicRoot.transform, c + new Vector3(0f, 0.13f, 0.010f), new Vector3(0.58f, 0.13f, 0.010f), "iron", new Color(0.02f, 0.02f, 0.02f, 1f));
            MakeBox("InsertSlotLip", _insertGraphicRoot.transform, c + new Vector3(0f, 0.205f, 0.012f), new Vector3(0.62f, 0.022f, 0.010f), "brass", new Color(0.78f, 0.62f, 0.30f, 1f));

            // Flat sword icons built from primitives: sword → sword ×1 (matches ref_03_vending_front).
            const float zz = 0.004f;
            AddSwordIcon(c + FlipX(new Vector3(-0.25f, -0.12f, 0.016f)), zz, "A");
            AddSwordIcon(c + FlipX(new Vector3(0.03f, -0.12f, 0.016f)), zz, "B");
            Font font = ForgeTax.UI.ForgeFontProvider.GetFont();
            GameObject label = CreateWorldPlaque("InsertLabel", _insertGraphicRoot.transform, c + FlipX(new Vector3(-0.11f, -0.12f, 0.016f)), new Vector2(60f, 60f), 0.0022f, new Color(0f, 0f, 0f, 0f));
            AddPlaqueText(label.transform, "Text", "→", font, 40, new Color(0.98f, 0.86f, 0.50f, 1f), Vector2.zero, new Vector2(60f, 60f));
            GameObject label2 = CreateWorldPlaque("InsertCount", _insertGraphicRoot.transform, c + FlipX(new Vector3(0.19f, -0.12f, 0.016f)), new Vector2(70f, 60f), 0.0022f, new Color(0f, 0f, 0f, 0f));
            AddPlaqueText(label2.transform, "Text", "×1", font, 34, new Color(0.98f, 0.86f, 0.50f, 1f), Vector2.zero, new Vector2(70f, 60f));

            // Red refresh button disc on the lower right
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "VendingRefreshButton_v25";
            disc.transform.SetParent(root, false);
            disc.transform.localPosition = new Vector3(-0.66f, 0.62f, 0.600f);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = new Vector3(0.40f, 0.006f, 0.40f);
            if (disc.GetComponent<Collider>() != null) disc.GetComponent<Collider>().enabled = false;
            Renderer dr = disc.GetComponent<Renderer>();
            dr.sharedMaterial = DarkShared("refresh_red_u15", new Color(0.58f, 0.07f, 0.07f, 1f));
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "VendingRefreshRing_v25";
            ring.transform.SetParent(root, false);
            ring.transform.localPosition = new Vector3(-0.66f, 0.62f, 0.597f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(0.47f, 0.005f, 0.47f);
            if (ring.GetComponent<Collider>() != null) ring.GetComponent<Collider>().enabled = false;
            Renderer rr = ring.GetComponent<Renderer>();
            rr.sharedMaterial = DarkShared("refresh_bezel_u15", new Color(0.08f, 0.07f, 0.07f, 1f));

            // U-15: crisp procedural white double-arrow circular loop icon on the red refresh button face (no Unicode glyphs)
            Transform oldRefIcon = root.Find("VendingRefreshIcon_U15");
            if (oldRefIcon != null) { if (Application.isPlaying) Destroy(oldRefIcon.gameObject); else DestroyImmediate(oldRefIcon.gameObject); }
            GameObject refIconCanvas = CreateWorldPlaque(
                "VendingRefreshIcon_U15",
                root,
                new Vector3(-0.66f, 0.62f, 0.609f),
                new Vector2(128f, 128f),
                0.0024f,
                new Color(0f, 0f, 0f, 0f));
            GameObject refIconGo = new GameObject("LoopIcon", typeof(RectTransform));
            refIconGo.transform.SetParent(refIconCanvas.transform, false);
            RectTransform rirt = refIconGo.GetComponent<RectTransform>();
            rirt.anchorMin = rirt.anchorMax = new Vector2(0.5f, 0.5f);
            rirt.pivot = new Vector2(0.5f, 0.5f);
            rirt.anchoredPosition = Vector2.zero;
            rirt.sizeDelta = new Vector2(104f, 104f);
            Image riImg = refIconGo.AddComponent<Image>();
            riImg.sprite = GetRefreshLoopSprite();
            riImg.color = Color.white;
            riImg.preserveAspect = true;
            riImg.raycastTarget = false;
            // Create dedicated clickable hit volume over the red refresh button so players can tap it directly.
            Transform oldRerollHit = root.Find("VendingReroll_InteractHit");
            if (oldRerollHit != null)
            {
                if (Application.isPlaying) Destroy(oldRerollHit.gameObject);
                else DestroyImmediate(oldRerollHit.gameObject);
            }
            GameObject rerollHit = new GameObject("VendingReroll_InteractHit");
            rerollHit.transform.SetParent(root, false);
            rerollHit.transform.localPosition = new Vector3(-0.66f, 0.62f, 0.58f);
            BoxCollider rbc = rerollHit.AddComponent<BoxCollider>();
            rbc.size = new Vector3(0.48f, 0.48f, 0.36f);
            WorkshopInteractable rwi = rerollHit.AddComponent<WorkshopInteractable>();
            rwi.kind = InteractableKind.VendingReroll;
            rwi.displayName = "刷新遗物";
            rwi.actionHint = "点击红色按钮刷新橱窗";
        }

        public void RepositionVendingHoverPill()
        {
            // v28: disabled — AimPromptPill placement is owned exclusively by MinimalHudController.
            return;
        }

        private void Update()
        {
            if (!Application.isPlaying || !_showcaseBuilt) return;
            float deltaYaw = 18f * Time.deltaTime;
            for (int i = 0; i < PhysicalBayCount; i++)
            {
                Transform anchor = _bayModelAnchors[i];
                if (anchor != null && anchor.gameObject.activeSelf && anchor.childCount > 0)
                {
                    anchor.Rotate(0f, deltaYaw, 0f, Space.Self);
                }
            }
        }

        public Vector3 GetBayWorldPosition(int slotIndex)
        {
            EnsureShowcaseBuilt();
            int idx = Mathf.Clamp(slotIndex % PhysicalBayCount, 0, PhysicalBayCount - 1);
            if (_vendingMachineRoot != null)
            {
                return _vendingMachineRoot.TransformPoint(BayLocalFloorCenters[idx] + new Vector3(0f, 0.18f, 0.06f));
            }
            return new Vector3(-1.68f + (idx - 1) * 0.74f, 1.38f, -3.50f);
        }

        public GameObject GetBayModelRoot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= PhysicalBayCount) return null;
            return _bayModelAnchors[slotIndex] != null ? _bayModelAnchors[slotIndex].gameObject : null;
        }

        private void EnsureShowcaseBuilt()
        {
            if (_showcaseBuilt && _showcaseRoot != null) return;

            _vendingMachineRoot = transform.Find("VendingMachine");
            if (_vendingMachineRoot == null)
            {
                GameObject found = GameObject.Find("VendingMachine");
                if (found != null) _vendingMachineRoot = found.transform;
            }
            if (_vendingMachineRoot == null) return;
            RestyleVendingAppearance();

            // Hide the legacy misaligned 4x2 overlapping text canvas so 3D bay models are completely unobstructed.
            Transform legacyCanvas = transform.Find("VendingDisplay_Canvas");
            if (legacyCanvas != null) legacyCanvas.gameObject.SetActive(false);

            Transform existing = _vendingMachineRoot.Find("VendingShowcase_v25");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            _showcaseRoot = new GameObject("VendingShowcase_v25");
            _showcaseRoot.transform.SetParent(_vendingMachineRoot, false);

            Font font = ForgeFontProvider.GetFont();

            for (int i = 0; i < PhysicalBayCount; i++)
            {
                // 3D relic model anchor centered inside the brass bay
                GameObject anchor = new GameObject("BayRelicAnchor_" + i);
                anchor.transform.SetParent(_showcaseRoot.transform, false);
                anchor.transform.localPosition = BayLocalFloorCenters[i];
                anchor.transform.localRotation = Quaternion.identity;
                _bayModelAnchors[i] = anchor.transform;

                // U-15: dark matte lower strip inside each brass window with [sword icon] N price tag (matches ref_03_vending.jpg)
                GameObject plaque = CreateWorldPlaque(
                    "BayPlaque_" + i,
                    _showcaseRoot.transform,
                    new Vector3(BayLocalFloorCenters[i].x, 1.07f, 0.415f),
                    new Vector2(236f, 64f),
                    0.0028f,
                    new Color(0.06f, 0.06f, 0.06f, 0.96f));

                _bayPlaqueRoots[i] = plaque;
                GameObject bayIconGo = new GameObject("SwordIcon", typeof(RectTransform));
                bayIconGo.transform.SetParent(plaque.transform, false);
                RectTransform birt = bayIconGo.GetComponent<RectTransform>();
                birt.anchorMin = birt.anchorMax = new Vector2(0.5f, 0.5f);
                birt.pivot = new Vector2(0.5f, 0.5f);
                birt.anchoredPosition = new Vector2(-56f, -9f);
                birt.sizeDelta = new Vector2(30f, 34f);
                Image biImg = bayIconGo.AddComponent<Image>();
                biImg.sprite = GetRedSwordCoinSprite();
                biImg.color = Color.white;
                biImg.preserveAspect = true;
                biImg.raycastTarget = false;

                _bayPlaqueNameTexts[i] = AddPlaqueText(plaque.transform, "Name", "", font, 17, new Color(0.95f, 0.90f, 0.78f), new Vector2(0f, 18f), new Vector2(224f, 24f));
                _bayPlaquePriceTexts[i] = AddPlaqueText(plaque.transform, "Price", "", font, 28, new Color(0.96f, 0.95f, 0.90f), new Vector2(12f, -10f), new Vector2(110f, 36f));

                // Re-align physical hit volumes 0..2 directly onto the 3 brass windows
                if (shopSlotHitVolumes != null && i < shopSlotHitVolumes.Length && shopSlotHitVolumes[i] != null)
                {
                    Transform hitTf = shopSlotHitVolumes[i].transform;
                    hitTf.position = _vendingMachineRoot.TransformPoint(new Vector3(BayLocalFloorCenters[i].x, 1.48f, 0.36f));
                    BoxCollider bc = hitTf.GetComponent<BoxCollider>();
                    if (bc != null) bc.size = new Vector3(0.68f, 0.84f, 0.32f);
                }
            }

            // Align sword-insert hit volume strictly onto the LEFT visual sword slot (x=+0.62, matching BuildInsertGraphic).
            Transform insertHit = _vendingMachineRoot.Find("VendingInsert_InteractHit");
            if (insertHit != null)
            {
                insertHit.localPosition = new Vector3(0.62f, 0.60f, 0.58f);
                BoxCollider ibc = insertHit.GetComponent<BoxCollider>();
                if (ibc != null) ibc.size = new Vector3(0.76f, 0.62f, 0.36f);
            }

            // U-15: brass-framed lower-panel 00 sword-coin counter with procedural sword icon to the left (matches ref_03_vending_front)
            MakeBox("VendingCounterFrame_U15", _showcaseRoot.transform, new Vector3(0.02f, 0.58f, 0.601f), new Vector3(0.62f, 0.27f, 0.008f), "brass", new Color(0.72f, 0.58f, 0.32f, 1f));
            GameObject coinPlaque = CreateWorldPlaque(
                "LowerCoinCounter_v25",
                _showcaseRoot.transform,
                new Vector3(0.02f, 0.58f, 0.608f),
                new Vector2(224f, 92f),
                0.0026f,
                new Color(0.03f, 0.03f, 0.03f, 0.98f));
            GameObject cIconGo = new GameObject("CounterSwordIcon", typeof(RectTransform));
            cIconGo.transform.SetParent(coinPlaque.transform, false);
            RectTransform cirt = cIconGo.GetComponent<RectTransform>();
            cirt.anchorMin = cirt.anchorMax = new Vector2(0.5f, 0.5f);
            cirt.pivot = new Vector2(0.5f, 0.5f);
            cirt.anchoredPosition = new Vector2(-64f, 0f);
            cirt.sizeDelta = new Vector2(44f, 54f);
            Image ciImg = cIconGo.AddComponent<Image>();
            ciImg.sprite = GetSwordCoinSprite();
            ciImg.color = Color.white;
            ciImg.preserveAspect = true;
            ciImg.raycastTarget = false;
            _lowerCoinCounterText = AddPlaqueText(coinPlaque.transform, "Counter", "00", font, 58, new Color(0.95f, 0.96f, 0.94f), new Vector2(26f, 0f), new Vector2(128f, 82f));

            GameObject rerollPlaque = CreateWorldPlaque(
                "LowerRerollPrice_v25",
                _showcaseRoot.transform,
                new Vector3(-0.66f, 0.34f, 0.608f),
                new Vector2(180f, 44f),
                0.0024f,
                new Color(0.08f, 0.06f, 0.05f, 0.90f));
            _lowerRerollPriceText = AddPlaqueText(rerollPlaque.transform, "RerollPrice", "150 G", font, 24, new Color(1.0f, 0.88f, 0.46f), Vector2.zero, new Vector2(170f, 38f));

            // U-15: 0 realtime Point lights (warm overhead glow is baked into GetBayBackplateMaterial gradient).
            // Add 3 light cyan-green semi-transparent glass panes across the 3 brass display windows (matches ref_03_vending_front).
            Material glassMat = GetBayGlassMaterial();
            for (int b = 0; b < PhysicalBayCount; b++)
            {
                GameObject pane = GameObject.CreatePrimitive(PrimitiveType.Quad);
                pane.name = $"VendingBayGlass_{b}";
                pane.transform.SetParent(_showcaseRoot.transform, false);
                pane.transform.localPosition = new Vector3(BayLocalFloorCenters[b].x, 1.56f, 0.405f);
                pane.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                pane.transform.localScale = new Vector3(0.68f, 0.84f, 1f);
                Collider gc = pane.GetComponent<Collider>();
                if (gc != null) gc.enabled = false;
                Renderer gr = pane.GetComponent<Renderer>();
                gr.sharedMaterial = glassMat;
                gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                gr.receiveShadows = false;
            }

            _showcaseBuilt = true;
        }

        private static GameObject CreateWorldPlaque(string name, Transform parent, Vector3 localPos, Vector2 size, float scale, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // Face +Z (toward workshop center; Unity UI faces -Z by default, so rotate 180° around Y)
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            go.transform.localScale = Vector3.one * scale;

            Canvas c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = false;
            return go;
        }

        private static Text AddPlaqueText(Transform parent, string name, string content, Font font, int fontSize, Color color, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Text t = go.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.raycastTarget = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = fontSize;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public void Refresh(ForgeEngine engine)
        {
            if (engine == null) return;
            EnsureShowcaseBuilt();

            string coinStr = engine.State.VendingSwordCoins.ToString("00");
            if (swordCoinCounterText != null) swordCoinCounterText.text = coinStr;
            if (_lowerCoinCounterText != null) _lowerCoinCounterText.text = coinStr;

            int rerollCost = engine.GetRerollCost();
            string rerollShort = rerollCost <= 0 ? "免费刷新" : $"{rerollCost} G";
            if (rerollPriceText != null) rerollPriceText.text = $"金币刷新：{rerollCost} G";
            if (_lowerRerollPriceText != null) _lowerRerollPriceText.text = rerollShort;

            int count = engine.State.ShopRelics != null ? engine.State.ShopRelics.Count : 0;
            int slots = Mathf.Max(
                bayTitleTexts != null ? bayTitleTexts.Length : 0,
                Mathf.Max(bayRoots != null ? bayRoots.Length : 0, shopSlotHitVolumes != null ? shopSlotHitVolumes.Length : 0));
            slots = Mathf.Min(slots, MaxShopSlots);

            for (int i = 0; i < slots; i++)
            {
                bool stocked = i < count;
                SetActiveSafe(bayRoots, i, stocked);
                SetActiveSafe(shopSlotHitVolumes, i, stocked && i < PhysicalBayCount);

                if (i < PhysicalBayCount)
                {
                    RefreshPhysicalBay(i, stocked ? engine.State.ShopRelics[i] : null, engine.State.VendingSwordCoins);
                }

                if (!stocked) continue;

                var slot = engine.State.ShopRelics[i];
                var def = ForgeData.GetRelic(slot.RelicId);
                if (def == null) continue;

                if (bayTitleTexts != null && i < bayTitleTexts.Length && bayTitleTexts[i] != null)
                {
                    bayTitleTexts[i].text = slot.Bought
                        ? $"[{i + 1}] {def.Name}\n(已售罄)"
                        : $"[{i + 1}] {def.Name}\n{def.CostSwords} 剑币";
                }

                if (bayDescTexts != null && i < bayDescTexts.Length && bayDescTexts[i] != null)
                {
                    if (slot.RelicId == "fate_carving_knife" && !slot.Bought)
                    {
                        string shown = FateOutcomeName(slot.DisplayedFateOutcome);
                        bayDescTexts[i].text = shown != null ? $"{def.ShortDesc}\n展示结果：{shown}" : def.ShortDesc;
                    }
                    else
                    {
                        bayDescTexts[i].text = def.ShortDesc;
                    }
                }

                if (shopSlotInteractables != null && i < shopSlotInteractables.Length && shopSlotInteractables[i] != null)
                {
                    WorkshopInteractable wi = shopSlotInteractables[i];
                    wi.kind = InteractableKind.VendingSlot;
                    wi.slotIndex = i;
                    wi.relicId = slot.RelicId;
                    wi.displayName = def.Name;
                    wi.actionHint = slot.Bought
                        ? $"{def.Name}（已售罄）"
                        : $"{def.Name} · {def.CostSwords} 剑币（{def.ShortDesc}）";
                }
            }

            // U-08: Original ForgeTax has no overhead arrival billboard above the Ghost Merchant.
            if (ghostCornerStatusText != null)
            {
                ghostCornerStatusText.text = string.Empty;
                Canvas signCanvas = ghostCornerStatusText.GetComponentInParent<Canvas>(true);
                if (signCanvas != null && signCanvas.name == "GhostSign_Canvas" && signCanvas.gameObject.activeSelf)
                {
                    signCanvas.gameObject.SetActive(false);
                }
            }
        }

        private void RefreshPhysicalBay(int bayIndex, ShopRelicSlot slot, int currentCoins)
        {
            if (!_showcaseBuilt || bayIndex < 0 || bayIndex >= PhysicalBayCount) return;

            Transform anchor = _bayModelAnchors[bayIndex];
            GameObject plaqueRoot = _bayPlaqueRoots[bayIndex];
            Transform bayIconTf = plaqueRoot != null ? plaqueRoot.transform.Find("SwordIcon") : null;
            if (slot == null)
            {
                _bayLoadedRelicIds[bayIndex] = null;
                ClearChildren(anchor);
                if (anchor != null) anchor.gameObject.SetActive(false);
                if (plaqueRoot != null) plaqueRoot.SetActive(true);
                if (bayIconTf != null) bayIconTf.gameObject.SetActive(false);
                if (_bayPlaqueNameTexts[bayIndex] != null) _bayPlaqueNameTexts[bayIndex].text = string.Empty;
                if (_bayPlaquePriceTexts[bayIndex] != null) _bayPlaquePriceTexts[bayIndex].text = string.Empty;
                return;
            }
            if (bayIconTf != null) bayIconTf.gameObject.SetActive(!slot.Bought);

            RelicDef def = ForgeData.GetRelic(slot.RelicId);
            if (def == null)
            {
                if (anchor != null) anchor.gameObject.SetActive(false);
                if (plaqueRoot != null) plaqueRoot.SetActive(false);
                return;
            }

            if (plaqueRoot != null) plaqueRoot.SetActive(true);
            if (_bayPlaqueNameTexts[bayIndex] != null) _bayPlaqueNameTexts[bayIndex].text = def.Name;

            if (slot.Bought)
            {
                if (anchor != null) anchor.gameObject.SetActive(false);
                if (_bayPlaquePriceTexts[bayIndex] != null)
                {
                    _bayPlaquePriceTexts[bayIndex].text = "已售罄";
                    _bayPlaquePriceTexts[bayIndex].color = SoldOutColor;
                }
                return;
            }

            if (_bayPlaquePriceTexts[bayIndex] != null)
            {
                _bayPlaquePriceTexts[bayIndex].text = def.CostSwords.ToString();
                _bayPlaquePriceTexts[bayIndex].color = new Color(0.97f, 0.97f, 0.96f, 1f);
            }

            if (anchor == null) return;
            anchor.gameObject.SetActive(true);
            if (_bayLoadedRelicIds[bayIndex] != slot.RelicId || anchor.childCount == 0)
            {
                _bayLoadedRelicIds[bayIndex] = slot.RelicId;
                ClearChildren(anchor);
                anchor.localRotation = Quaternion.identity;
                GameObject inst = RelicModelLibrary.InstantiateRelic(slot.RelicId, anchor, 0.36f);
                if (inst != null)
                {
                    float bayFloorY = _vendingMachineRoot != null
                        ? _vendingMachineRoot.TransformPoint(BayLocalFloorCenters[bayIndex]).y
                        : anchor.position.y;
                    RelicModelLibrary.NormalizeAndSeat(inst, bayFloorY, 0.36f);
                    // v25 review 29923c6: vending bays showed the iron_comb with the patterned shared iron
                    // albedo (speckle). Use the same plain dark-iron tint as the shelf; no-op for other relics.
                    RelicModelLibrary.ApplyIronCombShelfTint(inst, slot.RelicId);
                }
            }
        }

        private static Material _bayBackplateMat;
        private static Material _bayGlassMat;
        private static Sprite _redSwordCoinSprite;
        private static Sprite _swordCoinSprite;
        private static Sprite _refreshLoopSprite;

        private static Material GetBayBackplateMaterial()
        {
            if (_bayBackplateMat != null) return _bayBackplateMat;
            const int W = 384;
            const int H = 192;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.name = "VendingBayBackplate_U15_Tex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[W * H];
            Color deepGreen = new Color(0.13f, 0.22f, 0.20f, 1f);
            Color midGreen = new Color(0.24f, 0.37f, 0.33f, 1f);
            Color warmGlow = new Color(0.96f, 0.92f, 0.66f, 1f);
            Color panelRim = new Color(0.08f, 0.16f, 0.12f, 1f);
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)(W - 1);
                    float bayU = (u * 3f) % 1f;
                    float dx = bayU - 0.5f;
                    float dy = 1.02f - v;
                    float distTop = Mathf.Sqrt(dx * dx * 1.6f + dy * dy * 1.35f);
                    float spot = Mathf.Clamp01(1f - distTop * 1.25f);
                    spot = spot * spot;
                    float grad = Mathf.Lerp(0.15f, 0.85f, v);
                    Color c = Color.Lerp(deepGreen, midGreen, grad);
                    c = Color.Lerp(c, warmGlow, spot * 0.62f);
                    bool insetRim = (bayU > 0.08f && bayU < 0.105f && v > 0.12f && v < 0.88f)
                        || (bayU > 0.895f && bayU < 0.92f && v > 0.12f && v < 0.88f)
                        || (v > 0.86f && v < 0.885f && bayU > 0.08f && bayU < 0.92f);
                    if (insetRim) c = Color.Lerp(c, panelRim, 0.35f);
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default");
            _bayBackplateMat = new Material(sh) { name = "Mat_VendingBayBackplate_U15" };
            if (_bayBackplateMat.HasProperty("_BaseMap")) _bayBackplateMat.SetTexture("_BaseMap", tex);
            if (_bayBackplateMat.HasProperty("_MainTex")) _bayBackplateMat.SetTexture("_MainTex", tex);
            if (_bayBackplateMat.HasProperty("_BaseColor")) _bayBackplateMat.SetColor("_BaseColor", Color.white);
            if (_bayBackplateMat.HasProperty("_Color")) _bayBackplateMat.SetColor("_Color", Color.white);
            return _bayBackplateMat;
        }

        private static Material GetBayGlassMaterial()
        {
            if (_bayGlassMat != null) return _bayGlassMat;
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "VendingBayGlass_U15_Tex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float v = y / (float)(S - 1);
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)(S - 1);
                    // Light cyan-green semi-transparent glass with subtle top-edge warm glint & diagonal sheen
                    float diag = Mathf.Clamp01(1f - Mathf.Abs((u * 0.85f + v * 0.45f) - 0.72f) * 5.0f) * 0.09f;
                    float topRim = Mathf.Pow(v, 5f) * 0.14f;
                    float alpha = Mathf.Clamp01(0.14f + diag + topRim);
                    Color c = Color.Lerp(new Color(0.54f, 0.82f, 0.76f, alpha), new Color(0.98f, 0.95f, 0.78f, alpha), topRim * 4f);
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _bayGlassMat = new Material(sh) { name = "Mat_VendingBayGlass_U15" };
            if (_bayGlassMat.HasProperty("_MainTex")) _bayGlassMat.SetTexture("_MainTex", tex);
            if (_bayGlassMat.HasProperty("_BaseMap")) _bayGlassMat.SetTexture("_BaseMap", tex);
            Color tint = new Color(0.76f, 0.96f, 0.90f, 0.28f);
            if (_bayGlassMat.HasProperty("_BaseColor")) _bayGlassMat.SetColor("_BaseColor", tint);
            if (_bayGlassMat.HasProperty("_Color")) _bayGlassMat.SetColor("_Color", tint);
            return _bayGlassMat;
        }

        private static Sprite GetRedSwordCoinSprite()
        {
            if (_redSwordCoinSprite != null) return _redSwordCoinSprite;
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "VendingRedSwordIcon_U15_Tex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 blade = new Color32(236, 76, 56, 255);
            Color32 guard = new Color32(198, 52, 42, 255);
            Color32[] px = new Color32[S * S];
            float cx = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    Color32 col = clear;
                    if (y >= 48 && y <= 58)
                    {
                        float t = (y - 48f) / 10f;
                        if (dx <= Mathf.Lerp(4.2f, 0.6f, t)) col = blade;
                    }
                    else if (y >= 20 && y < 48)
                    {
                        if (dx <= 4.2f) col = blade;
                    }
                    else if (y >= 15 && y < 20)
                    {
                        if (dx <= 13.5f) col = guard;
                    }
                    else if (y >= 7 && y < 15)
                    {
                        if (dx <= 3.0f) col = guard;
                    }
                    else if (y >= 4 && y < 7)
                    {
                        if (dx <= 5.0f) col = guard;
                    }
                    px[y * S + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _redSwordCoinSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            return _redSwordCoinSprite;
        }

        private static Sprite GetSwordCoinSprite()
        {
            if (_swordCoinSprite != null) return _swordCoinSprite;
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "VendingSwordIcon_U15_Tex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 blade = new Color32(246, 240, 206, 255);
            Color32 guard = new Color32(236, 212, 134, 255);
            Color32[] px = new Color32[S * S];
            float cx = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    Color32 col = clear;
                    if (y >= 48 && y <= 58)
                    {
                        float t = (y - 48f) / 10f;
                        if (dx <= Mathf.Lerp(4.2f, 0.6f, t)) col = blade;
                    }
                    else if (y >= 20 && y < 48)
                    {
                        if (dx <= 4.2f) col = blade;
                    }
                    else if (y >= 15 && y < 20)
                    {
                        if (dx <= 13.5f) col = guard;
                    }
                    else if (y >= 7 && y < 15)
                    {
                        if (dx <= 3.0f) col = guard;
                    }
                    else if (y >= 4 && y < 7)
                    {
                        if (dx <= 5.0f) col = guard;
                    }
                    px[y * S + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _swordCoinSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            return _swordCoinSprite;
        }

        private static Sprite GetRefreshLoopSprite()
        {
            if (_refreshLoopSprite != null) return _refreshLoopSprite;
            const int S = 128;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = "VendingRefreshLoop_U15_Tex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 white = new Color32(242, 236, 214, 255);
            Color32[] px = new Color32[S * S];
            float cx = (S - 1) * 0.5f;
            float cy = (S - 1) * 0.5f;
            const float R = 38f;
            const float halfThick = 5.2f;
            Vector2 head1 = new Vector2(cx + R * Mathf.Cos(32f * Mathf.Deg2Rad), cy + R * Mathf.Sin(32f * Mathf.Deg2Rad));
            Vector2 dir1 = new Vector2(Mathf.Sin(32f * Mathf.Deg2Rad), -Mathf.Cos(32f * Mathf.Deg2Rad)).normalized;
            Vector2 head2 = new Vector2(cx + R * Mathf.Cos(212f * Mathf.Deg2Rad), cy + R * Mathf.Sin(212f * Mathf.Deg2Rad));
            Vector2 dir2 = new Vector2(Mathf.Sin(212f * Mathf.Deg2Rad), -Mathf.Cos(212f * Mathf.Deg2Rad)).normalized;

            bool InArrow(float x, float y, Vector2 tip, Vector2 dir)
            {
                Vector2 perp = new Vector2(-dir.y, dir.x);
                Vector2 rel = new Vector2(x - tip.x, y - tip.y);
                float along = Vector2.Dot(rel, dir);
                float across = Mathf.Abs(Vector2.Dot(rel, perp));
                if (along < -9f || along > 11f) return false;
                float t = (11f - along) / 20f;
                return across <= t * 13.5f;
            }

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    bool onRing = Mathf.Abs(r - R) <= halfThick;
                    bool inArc1 = onRing && ang >= 38f && ang <= 148f;
                    bool inArc2 = onRing && ang >= 218f && ang <= 328f;
                    bool hit = inArc1 || inArc2 || InArrow(x, y, head1, dir1) || InArrow(x, y, head2, dir2);
                    px[y * S + x] = hit ? white : clear;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            _refreshLoopSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            return _refreshLoopSprite;
        }

        private static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int c = t.childCount - 1; c >= 0; c--)
            {
                GameObject child = t.GetChild(c).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
    }
}
