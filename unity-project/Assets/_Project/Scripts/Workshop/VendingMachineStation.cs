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

        private void Awake()
        {
            EnsureShowcaseBuilt();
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

                // Clean dark-slate plaque right under each brass window (facing +Z, zero overlap with 3D model)
                GameObject plaque = CreateWorldPlaque(
                    "BayPlaque_" + i,
                    _showcaseRoot.transform,
                    new Vector3(BayLocalFloorCenters[i].x, 1.03f, 0.42f),
                    new Vector2(228f, 68f),
                    0.0028f,
                    new Color(0.06f, 0.06f, 0.07f, 0.94f));

                _bayPlaqueRoots[i] = plaque;
                _bayPlaqueNameTexts[i] = AddPlaqueText(plaque.transform, "Name", "", font, 20, new Color(0.97f, 0.93f, 0.82f), new Vector2(0f, 15f), new Vector2(214f, 32f));
                _bayPlaquePriceTexts[i] = AddPlaqueText(plaque.transform, "Price", "", font, 22, PriceAffordableColor, new Vector2(0f, -15f), new Vector2(214f, 32f));

                // Re-align physical hit volumes 0..2 directly onto the 3 brass windows
                if (shopSlotHitVolumes != null && i < shopSlotHitVolumes.Length && shopSlotHitVolumes[i] != null)
                {
                    Transform hitTf = shopSlotHitVolumes[i].transform;
                    hitTf.position = _vendingMachineRoot.TransformPoint(new Vector3(BayLocalFloorCenters[i].x, 1.48f, 0.36f));
                    BoxCollider bc = hitTf.GetComponent<BoxCollider>();
                    if (bc != null) bc.size = new Vector3(0.68f, 0.84f, 0.32f);
                }
            }

            // Enlarge the sword-insert hit volume slightly so mobile taps/crosshair aim feel effortless
            Transform insertHit = _vendingMachineRoot.Find("VendingInsert_InteractHit");
            if (insertHit != null)
            {
                insertHit.localPosition = new Vector3(-0.56f, 0.64f, 0.56f);
                BoxCollider ibc = insertHit.GetComponent<BoxCollider>();
                if (ibc != null) ibc.size = new Vector3(0.56f, 0.42f, 0.38f);
            }

            // Lower-panel aligned 00 sword-coin counter (center) & refresh price (right under red button)
            GameObject coinPlaque = CreateWorldPlaque(
                "LowerCoinCounter_v25",
                _showcaseRoot.transform,
                new Vector3(0.02f, 0.58f, 0.595f),
                new Vector2(180f, 82f),
                0.0026f,
                new Color(0.04f, 0.05f, 0.05f, 0.96f));
            _lowerCoinCounterText = AddPlaqueText(coinPlaque.transform, "Counter", "00", font, 54, new Color(0.92f, 0.98f, 0.94f), Vector2.zero, new Vector2(170f, 76f));

            GameObject rerollPlaque = CreateWorldPlaque(
                "LowerRerollPrice_v25",
                _showcaseRoot.transform,
                new Vector3(-0.66f, 0.34f, 0.595f),
                new Vector2(180f, 44f),
                0.0024f,
                new Color(0.08f, 0.06f, 0.05f, 0.90f));
            _lowerRerollPriceText = AddPlaqueText(rerollPlaque.transform, "RerollPrice", "150 G", font, 24, new Color(1.0f, 0.88f, 0.46f), Vector2.zero, new Vector2(170f, 38f));

            // Warm showcase fill light inside the bay header so all 3 relics pop clearly
            GameObject lightGo = new GameObject("VendingBayFillLight_v25");
            lightGo.transform.SetParent(_showcaseRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.88f, 0.35f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.94f, 0.80f);
            lt.intensity = 2.6f;
            lt.range = 3.2f;
            lt.shadows = LightShadows.None;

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
                SetActiveSafe(shopSlotHitVolumes, i, stocked);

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

            if (ghostCornerStatusText != null)
            {
                ghostCornerStatusText.text = engine.State.GhostMerchant.Active
                    ? "幽灵商人已到访！\n（仅收金币 · 悔恨的发条 / 裂开的龙鳞 / 冷却的星屑）"
                    : $"幽灵商人下次到访：第 {((engine.State.Day / 3) + 1) * 3} 天";
            }
        }

        private void RefreshPhysicalBay(int bayIndex, ShopRelicSlot slot, int currentCoins)
        {
            if (!_showcaseBuilt || bayIndex < 0 || bayIndex >= PhysicalBayCount) return;

            Transform anchor = _bayModelAnchors[bayIndex];
            GameObject plaqueRoot = _bayPlaqueRoots[bayIndex];
            if (slot == null)
            {
                _bayLoadedRelicIds[bayIndex] = null;
                ClearChildren(anchor);
                if (anchor != null) anchor.gameObject.SetActive(false);
                if (plaqueRoot != null) plaqueRoot.SetActive(false);
                return;
            }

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
                _bayPlaquePriceTexts[bayIndex].text = $"{def.CostSwords} 剑币";
                _bayPlaquePriceTexts[bayIndex].color = currentCoins >= def.CostSwords ? PriceAffordableColor : PriceShortColor;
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
                }
            }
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
