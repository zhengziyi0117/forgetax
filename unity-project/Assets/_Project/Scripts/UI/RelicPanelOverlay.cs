using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// v25 Track B: equipped drawer, vending showcase (3–7), full-slot replace, ghost shop (3–5).
    /// Calls Track A §4.2 APIs; soft stubs in <see cref="V25TrackAContractStubs"/> keep Track B compiling alone.
    /// </summary>
    public sealed class RelicPanelOverlay : MonoBehaviour
    {
        public static readonly Color ForgedIron = new Color(0.082f, 0.075f, 0.067f, 0.96f);
        public static readonly Color CharcoalPlate = new Color(0.114f, 0.094f, 0.082f, 0.96f);
        public static readonly Color BrushedBrass = new Color(0.769f, 0.604f, 0.294f, 1f);
        public static readonly Color DarkSage = new Color(0.118f, 0.176f, 0.149f, 1f);
        public static readonly Color Parchment = new Color(0.957f, 0.914f, 0.839f, 1f);
        public static readonly Color CommonAccent = new Color(0.659f, 0.624f, 0.569f, 1f);
        public static readonly Color RareAccent = new Color(0.306f, 0.604f, 0.945f, 1f);
        public static readonly Color EpicAccent = new Color(0.690f, 0.400f, 0.941f, 1f);
        public static readonly Color LegendaryAccent = new Color(0.949f, 0.714f, 0.239f, 1f);
        public static readonly Color SwordCoinGreen = new Color(0.35f, 0.85f, 0.42f, 1f);
        public static readonly Color ShortfallRed = new Color(0.78f, 0.26f, 0.20f, 1f);
        public static readonly Color ReplaceAmber = new Color(0.91f, 0.57f, 0.17f, 1f);
        public static readonly Color GhostCyan = new Color(0.353f, 0.784f, 0.847f, 1f);
        public static readonly Color SoldOutDim = new Color(0.25f, 0.22f, 0.19f, 0.92f);

        public const int MaxVendingCards = 7;
        public const int MaxGhostCards = 6;
        public const int MaxEquippedCards = 9;

        public static RelicPanelOverlay Instance { get; private set; }

        private enum ViewMode { None, Equipped, Vending, Starter, ReplaceSelect, GhostShop }

        private GameObject _root;
        private GameObject _equippedRoot;
        private GameObject _vendingRoot;
        private GameObject _starterRoot;
        private GameObject _replaceRoot;
        private GameObject _ghostRoot;
        private GameObject _inspectRoot;
        private Text _inspectTitle;
        private Text _inspectBody;
        private Text _drawerTitle;
        private Text _vendingTitle;
        private Text _badgeCoins;
        private Text _badgeGold;
        private Text _badgeSlots;
        private Text _insertBtnLabel;
        private Text _refreshBtnLabel;
        private Text _adRefreshBtnLabel;
        private Button _insertBtn;
        private Button _refreshBtn;
        private Button _adRefreshBtn;
        private Text _replaceHeader;
        private Text _replaceConfirmLabel;
        private Button _replaceConfirmBtn;
        private Text _ghostTitle;
        private Text _ghostSubtitle;
        private readonly List<GameObject> _slotCards = new List<GameObject>();
        private readonly List<GameObject> _vendCards = new List<GameObject>();
        private readonly List<GameObject> _starterCards = new List<GameObject>();
        private readonly List<GameObject> _replaceCards = new List<GameObject>();
        private readonly List<GameObject> _ghostCards = new List<GameObject>();
        private GridLayoutGroup _vendGrid;
        private ViewMode _mode;
        private ForgeGameController _controller;
        private Font _font;
        private string _inspectRelicId;
        private string _focusRelicId;
        private int _pendingBuySlot = -1;
        private string _pendingDiscardId;
        private bool _pendingHighLevelConfirm;

        public bool IsOpen => _mode != ViewMode.None && _root != null && _root.activeSelf;
        public bool IsGhostShopView => _mode == ViewMode.GhostShop && IsOpen;
        public bool IsReplaceSelectView => _mode == ViewMode.ReplaceSelect && IsOpen;

        public static RelicPanelOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            RelicPanelOverlay overlay = Instance != null ? Instance : hud.GetComponent<RelicPanelOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<RelicPanelOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void Bind(ForgeGameController controller)
        {
            _controller = controller;
        }

        public void OpenEquippedDrawer()
        {
            OpenEquippedDrawer(null);
        }

        public void OpenEquippedDrawer(string focusRelicId)
        {
            EnsureBuilt(MinimalHudController.Instance);
            _mode = ViewMode.Equipped;
            _focusRelicId = focusRelicId;
            ShowRoot();
            SetActiveViews(equipped: true);
            HideInspect();
            RefreshEquipped();
            if (!string.IsNullOrEmpty(focusRelicId))
                ShowInspect(focusRelicId);
        }

        public void ShowVendingShowcase()
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_controller == null || _controller.Engine == null) return;
            _mode = ViewMode.Vending;
            _pendingBuySlot = -1;
            _pendingDiscardId = null;
            _pendingHighLevelConfirm = false;
            ShowRoot();
            SetActiveViews(vending: true);
            HideInspect();
            RefreshVending();
        }

        public void ShowReplaceSelect(int vendingSlotIndex)
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_controller == null || _controller.Engine == null) return;
            var st = _controller.Engine.State;
            if (vendingSlotIndex < 0 || st.ShopRelics == null || vendingSlotIndex >= st.ShopRelics.Count)
                return;
            ShopRelicSlot slot = st.ShopRelics[vendingSlotIndex];
            if (slot == null || slot.Bought) return;
            RelicDef def = ForgeData.GetRelic(slot.RelicId);
            if (def == null) return;
            if (def.Id == "fate_carving_knife")
            {
                _controller.OnBuyRelicClicked(vendingSlotIndex);
                RefreshFromEngine();
                return;
            }

            _mode = ViewMode.ReplaceSelect;
            _pendingBuySlot = vendingSlotIndex;
            _pendingDiscardId = null;
            ShowRoot();
            SetActiveViews(replace: true);
            HideInspect();
            if (_replaceHeader != null)
            {
                _replaceHeader.text =
                    $"{ForgeUiText.ReplaceSelectTitle}\n购入：{def.Name}（{def.CostSwords} {ForgeUiText.SwordCoin}）\n{TrimDesc(def)}";
            }
            RefreshReplace();
        }

        public void ShowGhostShop()
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_controller == null || _controller.Engine == null) return;
            if (!_controller.Engine.State.GhostMerchant.Active) return;
            _mode = ViewMode.GhostShop;
            ShowRoot();
            SetActiveViews(ghost: true);
            HideInspect();
            RefreshGhost();
        }

        public void ShowStarterPick()
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_controller == null || _controller.Engine == null) return;
            _mode = ViewMode.Starter;
            ShowRoot();
            SetActiveViews(starter: true);
            HideInspect();
            RefreshStarter();
        }

        public void Close()
        {
            _mode = ViewMode.None;
            _pendingBuySlot = -1;
            _pendingDiscardId = null;
            _pendingHighLevelConfirm = false;
            _focusRelicId = null;
            HideInspect();
            if (_root != null) _root.SetActive(false);
        }

        public void RefreshFromEngine()
        {
            if (!IsOpen || _controller == null || _controller.Engine == null) return;
            switch (_mode)
            {
                case ViewMode.Equipped: RefreshEquipped(); break;
                case ViewMode.Vending: RefreshVending(); break;
                case ViewMode.Starter: RefreshStarter(); break;
                case ViewMode.ReplaceSelect: RefreshReplace(); break;
                case ViewMode.GhostShop: RefreshGhost(); break;
            }
            if (!string.IsNullOrEmpty(_inspectRelicId))
                ShowInspect(_inspectRelicId);
        }

        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void ShowRoot()
        {
            if (_root == null) return;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        private void SetActiveViews(
            bool equipped = false,
            bool vending = false,
            bool starter = false,
            bool replace = false,
            bool ghost = false)
        {
            if (_equippedRoot != null) _equippedRoot.SetActive(equipped);
            if (_vendingRoot != null) _vendingRoot.SetActive(vending);
            if (_starterRoot != null) _starterRoot.SetActive(starter);
            if (_replaceRoot != null) _replaceRoot.SetActive(replace);
            if (_ghostRoot != null) _ghostRoot.SetActive(ghost);
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            Transform parent = hud != null ? hud.transform : transform;
            _font = ForgeFontProvider.GetFont();

            _root = CreateRect("RelicPanelOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.50f);
            dim.raycastTarget = true;

            BuildEquippedView();
            BuildVendingView();
            BuildStarterView();
            BuildReplaceView();
            BuildGhostView();
            BuildInspectCard();
            _root.SetActive(false);
        }

        private void BuildEquippedView()
        {
            _equippedRoot = CreateRect("EquippedDrawer", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 540f), new Vector2(0.5f, 0.5f));
            Image bg = _equippedRoot.AddComponent<Image>();
            bg.color = ForgedIron;
            Outline outline = _equippedRoot.AddComponent<Outline>();
            outline.effectColor = BrushedBrass;
            outline.effectDistance = new Vector2(2f, -2f);

            _drawerTitle = AddText(_equippedRoot.transform, "Title", ForgeUiText.EquippedRelicsTitle, _font, 26, TextAnchor.MiddleCenter, Parchment);
            RectTransform titleRt = _drawerTitle.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -14f);
            titleRt.sizeDelta = new Vector2(-40f, 48f);
            _drawerTitle.verticalOverflow = VerticalWrapMode.Overflow;

            Button close = CreateBtn(_equippedRoot.transform, "CloseBtn", ForgeUiText.Close, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -28f), new Vector2(88f, 36f), CharcoalPlate);
            close.onClick.AddListener(Close);

            GameObject gridHost = CreateRect("Grid", _equippedRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(700f, 420f), new Vector2(0.5f, 0.5f));
            GridLayoutGroup grid = gridHost.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(220f, 120f);
            grid.spacing = new Vector2(12f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.padding = new RectOffset(8, 8, 8, 8);

            for (int i = 0; i < MaxEquippedCards; i++)
            {
                GameObject card = CreateRect("Slot_" + i, gridHost.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(220f, 120f), new Vector2(0.5f, 0.5f));
                Image cardBg = card.AddComponent<Image>();
                cardBg.color = CharcoalPlate;
                Outline cardOutline = card.AddComponent<Outline>();
                cardOutline.effectColor = new Color(0.35f, 0.28f, 0.18f, 0.9f);
                cardOutline.effectDistance = new Vector2(1.5f, -1.5f);
                Button btn = card.AddComponent<Button>();
                btn.targetGraphic = cardBg;
                card.AddComponent<ButtonPressFeedback>().pressedScale = 0.96f;
                AddText(card.transform, "Name", "", _font, 18, TextAnchor.UpperLeft, Parchment);
                AddText(card.transform, "Effect", "", _font, 13, TextAnchor.LowerLeft, new Color(0.82f, 0.76f, 0.64f, 1f));
                AddText(card.transform, "Empty", ForgeUiText.EmptySlot, _font, 16, TextAnchor.MiddleCenter, new Color(0.45f, 0.40f, 0.34f, 0.9f));
                _slotCards.Add(card);
            }
        }

        private void BuildVendingView()
        {
            _vendingRoot = CreateRect("VendingShowcase", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(1180f, 560f), new Vector2(0.5f, 0.5f));
            Image bg = _vendingRoot.AddComponent<Image>();
            bg.color = ForgedIron;
            Outline outline = _vendingRoot.AddComponent<Outline>();
            outline.effectColor = BrushedBrass;
            outline.effectDistance = new Vector2(2f, -2f);

            _vendingTitle = AddText(_vendingRoot.transform, "Title", ForgeUiText.Shop, _font, 24, TextAnchor.MiddleLeft, Parchment);
            RectTransform tr = _vendingTitle.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(0.28f, 1f);
            tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(18f, -10f);
            tr.sizeDelta = new Vector2(0f, 40f);

            BuildVendingBadges();

            Button close = CreateBtn(_vendingRoot.transform, "CloseBtn", ForgeUiText.Close, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -26f), new Vector2(88f, 34f), CharcoalPlate);
            close.onClick.AddListener(Close);

            GameObject gridHost = CreateRect("CardGrid", _vendingRoot.transform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(1120f, 360f), new Vector2(0.5f, 0.5f));
            _vendGrid = gridHost.AddComponent<GridLayoutGroup>();
            _vendGrid.cellSize = new Vector2(260f, 168f);
            _vendGrid.spacing = new Vector2(12f, 10f);
            _vendGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _vendGrid.constraintCount = 4;
            _vendGrid.childAlignment = TextAnchor.UpperCenter;
            _vendGrid.padding = new RectOffset(8, 8, 4, 4);

            for (int i = 0; i < MaxVendingCards; i++)
            {
                int slot = i;
                GameObject card = new GameObject("VendCard_" + i, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
                card.transform.SetParent(gridHost.transform, false);
                Image cardBg = card.GetComponent<Image>();
                cardBg.color = CharcoalPlate;
                Outline cardOutline = card.GetComponent<Outline>();
                cardOutline.effectColor = CommonAccent;
                cardOutline.effectDistance = new Vector2(2f, -2f);
                Button btn = card.GetComponent<Button>();
                btn.targetGraphic = cardBg;
                card.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;

                Text name = AddText(card.transform, "Name", "", _font, 18, TextAnchor.UpperCenter, Parchment);
                Place(name.rectTransform, 0.05f, 0.72f, 0.95f, 0.96f);
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 13;
                name.resizeTextMaxSize = 20;

                Text rarity = AddText(card.transform, "Rarity", "", _font, 14, TextAnchor.MiddleCenter, BrushedBrass);
                Place(rarity.rectTransform, 0.05f, 0.60f, 0.95f, 0.74f);

                Text cost = AddText(card.transform, "Cost", "", _font, 15, TextAnchor.MiddleCenter, SwordCoinGreen);
                Place(cost.rectTransform, 0.05f, 0.48f, 0.95f, 0.62f);

                Text desc = AddText(card.transform, "Desc", "", _font, 13, TextAnchor.UpperLeft, new Color(0.88f, 0.82f, 0.70f, 1f));
                Place(desc.rectTransform, 0.06f, 0.20f, 0.94f, 0.50f);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.verticalOverflow = VerticalWrapMode.Truncate;
                desc.resizeTextForBestFit = true;
                desc.resizeTextMinSize = 11;
                desc.resizeTextMaxSize = 14;

                Text buyLabel = AddText(card.transform, "BuyLabel", "兑换", _font, 16, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.92f, 1f));
                Place(buyLabel.rectTransform, 0.12f, 0.03f, 0.88f, 0.18f);

                btn.onClick.AddListener(() => OnBuyVendingSlot(slot));
                _vendCards.Add(card);
            }

            _insertBtn = CreateBtn(_vendingRoot.transform, "InsertBtn", ForgeUiText.InsertSpareSword, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-280f, 30f), new Vector2(240f, 46f), DarkSage);
            _insertBtnLabel = _insertBtn.GetComponentInChildren<Text>();
            _insertBtn.onClick.AddListener(OnInsertSpareClicked);

            _refreshBtn = CreateBtn(_vendingRoot.transform, "RefreshBtn", ForgeUiText.GoldReroll, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(240f, 46f), new Color(0.72f, 0.48f, 0.16f, 0.96f));
            _refreshBtnLabel = _refreshBtn.GetComponentInChildren<Text>();
            _refreshBtn.onClick.AddListener(() =>
            {
                _controller?.OnRerollRelicsClicked();
                RefreshFromEngine();
            });

            _adRefreshBtn = CreateBtn(_vendingRoot.transform, "AdRefreshBtn", ForgeUiText.AdFreeReroll, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(280f, 30f), new Vector2(240f, 46f), new Color(0.20f, 0.32f, 0.38f, 0.96f));
            _adRefreshBtnLabel = _adRefreshBtn.GetComponentInChildren<Text>();
            _adRefreshBtn.onClick.AddListener(() =>
            {
                _controller?.OnFreeAdRerollClicked();
                RefreshFromEngine();
            });
        }

        private void BuildVendingBadges()
        {
            GameObject row = CreateRect("BadgeRow", _vendingRoot.transform, new Vector2(0.28f, 1f), new Vector2(0.92f, 1f), new Vector2(0f, -12f), new Vector2(0f, 40f), new Vector2(0.5f, 1f));
            HorizontalLayoutGroup h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.padding = new RectOffset(4, 4, 0, 0);

            _badgeCoins = CreateBadge(row.transform, "BadgeCoins", SwordCoinGreen);
            _badgeGold = CreateBadge(row.transform, "BadgeGold", BrushedBrass);
            _badgeSlots = CreateBadge(row.transform, "BadgeSlots", Parchment);
        }

        private Text CreateBadge(Transform parent, string name, Color accent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = CharcoalPlate;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = accent;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 210f;
            le.minHeight = 34f;
            Text t = AddText(go.transform, "Label", "", _font, 16, TextAnchor.MiddleCenter, accent);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = 17;
            return t;
        }

        private void BuildStarterView()
        {
            _starterRoot = CreateRect("StarterPick", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(980f, 400f), new Vector2(0.5f, 0.5f));
            Image bg = _starterRoot.AddComponent<Image>();
            bg.color = ForgedIron;
            Outline outline = _starterRoot.AddComponent<Outline>();
            outline.effectColor = BrushedBrass;
            outline.effectDistance = new Vector2(2f, -2f);

            Text title = AddText(_starterRoot.transform, "Title", "选择 1 件免费初始遗物", _font, 24, TextAnchor.MiddleCenter, Parchment);
            RectTransform tr = title.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -14f);
            tr.sizeDelta = new Vector2(-40f, 44f);

            Button close = CreateBtn(_starterRoot.transform, "CloseBtn", ForgeUiText.Close, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -28f), new Vector2(88f, 34f), CharcoalPlate);
            close.onClick.AddListener(Close);

            GameObject row = CreateRect("StarterRow", _starterRoot.transform, new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(920f, 280f), new Vector2(0.5f, 0.5f));
            HorizontalLayoutGroup h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.padding = new RectOffset(8, 8, 8, 8);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;

            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                GameObject card = new GameObject("StarterCard_" + i, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
                card.transform.SetParent(row.transform, false);
                Image cardBg = card.GetComponent<Image>();
                cardBg.color = CharcoalPlate;
                Outline cardOutline = card.GetComponent<Outline>();
                cardOutline.effectColor = BrushedBrass;
                cardOutline.effectDistance = new Vector2(2f, -2f);
                Button btn = card.GetComponent<Button>();
                btn.targetGraphic = cardBg;
                card.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;

                Text name = AddText(card.transform, "Name", "", _font, 22, TextAnchor.UpperCenter, Parchment);
                Place(name.rectTransform, 0.06f, 0.70f, 0.94f, 0.95f);
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 16;
                name.resizeTextMaxSize = 24;

                Text desc = AddText(card.transform, "Desc", "", _font, 16, TextAnchor.UpperLeft, new Color(0.90f, 0.84f, 0.72f, 1f));
                Place(desc.rectTransform, 0.06f, 0.22f, 0.94f, 0.70f);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.verticalOverflow = VerticalWrapMode.Truncate;
                desc.resizeTextForBestFit = true;
                desc.resizeTextMinSize = 14;
                desc.resizeTextMaxSize = 18;

                Text take = AddText(card.transform, "Take", "拿取遗物", _font, 18, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.92f, 1f));
                Place(take.rectTransform, 0.2f, 0.04f, 0.8f, 0.20f);

                btn.onClick.AddListener(() => OnPickStarter(slot));
                _starterCards.Add(card);
            }
        }

        private void BuildReplaceView()
        {
            _replaceRoot = CreateRect("ReplaceSelect", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 560f), new Vector2(0.5f, 0.5f));
            Image bg = _replaceRoot.AddComponent<Image>();
            bg.color = ForgedIron;
            Outline outline = _replaceRoot.AddComponent<Outline>();
            outline.effectColor = ReplaceAmber;
            outline.effectDistance = new Vector2(2f, -2f);

            _replaceHeader = AddText(_replaceRoot.transform, "Header", ForgeUiText.ReplaceSelectTitle, _font, 20, TextAnchor.UpperCenter, Parchment);
            RectTransform hr = _replaceHeader.rectTransform;
            hr.anchorMin = new Vector2(0.04f, 1f);
            hr.anchorMax = new Vector2(0.96f, 1f);
            hr.pivot = new Vector2(0.5f, 1f);
            hr.anchoredPosition = new Vector2(0f, -12f);
            hr.sizeDelta = new Vector2(0f, 88f);
            _replaceHeader.horizontalOverflow = HorizontalWrapMode.Wrap;
            _replaceHeader.verticalOverflow = VerticalWrapMode.Truncate;
            _replaceHeader.resizeTextForBestFit = true;
            _replaceHeader.resizeTextMinSize = 14;
            _replaceHeader.resizeTextMaxSize = 20;

            Button close = CreateBtn(_replaceRoot.transform, "CloseBtn", ForgeUiText.Close, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -28f), new Vector2(88f, 34f), CharcoalPlate);
            close.onClick.AddListener(() => ShowVendingShowcase());

            GameObject gridHost = CreateRect("ReplaceGrid", _replaceRoot.transform, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(900f, 320f), new Vector2(0.5f, 0.5f));
            GridLayoutGroup grid = gridHost.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(210f, 96f);
            grid.spacing = new Vector2(10f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.padding = new RectOffset(6, 6, 6, 6);

            for (int i = 0; i < MaxEquippedCards; i++)
            {
                int idx = i;
                GameObject card = CreateRect("ReplaceCard_" + i, gridHost.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(210f, 96f), new Vector2(0.5f, 0.5f));
                Image cardBg = card.AddComponent<Image>();
                cardBg.color = CharcoalPlate;
                Outline cardOutline = card.AddComponent<Outline>();
                cardOutline.effectColor = CommonAccent;
                cardOutline.effectDistance = new Vector2(1.5f, -1.5f);
                Button btn = card.AddComponent<Button>();
                btn.targetGraphic = cardBg;
                card.AddComponent<ButtonPressFeedback>().pressedScale = 0.96f;
                AddText(card.transform, "Name", "", _font, 16, TextAnchor.UpperLeft, Parchment);
                AddText(card.transform, "Mark", "", _font, 13, TextAnchor.LowerCenter, ShortfallRed);
                btn.onClick.AddListener(() => OnSelectDiscard(idx));
                _replaceCards.Add(card);
            }

            _replaceConfirmBtn = CreateBtn(_replaceRoot.transform, "ConfirmReplaceBtn", ForgeUiText.ConfirmReplace, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-120f, 28f), new Vector2(280f, 44f), ReplaceAmber);
            _replaceConfirmLabel = _replaceConfirmBtn.GetComponentInChildren<Text>();
            _replaceConfirmBtn.onClick.AddListener(OnConfirmReplace);

            Button cancel = CreateBtn(_replaceRoot.transform, "CancelReplaceBtn", ForgeUiText.Cancel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(160f, 28f), new Vector2(160f, 44f), CharcoalPlate);
            cancel.onClick.AddListener(() => ShowVendingShowcase());
        }

        private void BuildGhostView()
        {
            _ghostRoot = CreateRect("GhostShop", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(1080f, 500f), new Vector2(0.5f, 0.5f));
            Image bg = _ghostRoot.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.10f, 0.12f, 0.97f);
            Outline outline = _ghostRoot.AddComponent<Outline>();
            outline.effectColor = GhostCyan;
            outline.effectDistance = new Vector2(2f, -2f);

            _ghostTitle = AddText(_ghostRoot.transform, "Title", ForgeUiText.GhostShopTitle, _font, 26, TextAnchor.MiddleLeft, GhostCyan);
            RectTransform tr = _ghostTitle.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(0.5f, 1f);
            tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(20f, -12f);
            tr.sizeDelta = new Vector2(0f, 40f);

            _ghostSubtitle = AddText(_ghostRoot.transform, "Subtitle", ForgeUiText.GhostShopSubtitle, _font, 16, TextAnchor.MiddleLeft, Parchment);
            RectTransform sr = _ghostSubtitle.rectTransform;
            sr.anchorMin = new Vector2(0.35f, 1f);
            sr.anchorMax = new Vector2(0.92f, 1f);
            sr.pivot = new Vector2(0f, 1f);
            sr.anchoredPosition = new Vector2(0f, -16f);
            sr.sizeDelta = new Vector2(0f, 32f);

            Button close = CreateBtn(_ghostRoot.transform, "CloseBtn", ForgeUiText.Close, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -28f), new Vector2(88f, 34f), CharcoalPlate);
            close.onClick.AddListener(Close);

            GameObject gridHost = CreateRect("GhostGrid", _ghostRoot.transform, new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(1000f, 340f), new Vector2(0.5f, 0.5f));
            GridLayoutGroup grid = gridHost.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(188f, 150f);
            grid.spacing = new Vector2(10f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.padding = new RectOffset(6, 6, 6, 6);
            grid.childAlignment = TextAnchor.MiddleCenter;

            for (int i = 0; i < MaxGhostCards; i++)
            {
                int offerIndex = i;
                GameObject card = new GameObject("GhostCard_" + i, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
                card.transform.SetParent(gridHost.transform, false);
                Image cardBg = card.GetComponent<Image>();
                cardBg.color = CharcoalPlate;
                Outline cardOutline = card.GetComponent<Outline>();
                cardOutline.effectColor = GhostCyan;
                cardOutline.effectDistance = new Vector2(1.5f, -1.5f);
                Button btn = card.GetComponent<Button>();
                btn.targetGraphic = cardBg;
                card.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;

                Text name = AddText(card.transform, "Name", "", _font, 16, TextAnchor.UpperCenter, Parchment);
                Place(name.rectTransform, 0.06f, 0.62f, 0.94f, 0.96f);
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 12;
                name.resizeTextMaxSize = 17;

                Text price = AddText(card.transform, "Price", "", _font, 14, TextAnchor.MiddleCenter, GhostCyan);
                Place(price.rectTransform, 0.06f, 0.34f, 0.94f, 0.64f);
                price.horizontalOverflow = HorizontalWrapMode.Wrap;
                price.resizeTextForBestFit = true;
                price.resizeTextMinSize = 11;
                price.resizeTextMaxSize = 15;

                Text buy = AddText(card.transform, "Buy", "购买", _font, 15, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.92f, 1f));
                Place(buy.rectTransform, 0.14f, 0.04f, 0.86f, 0.28f);

                btn.onClick.AddListener(() => OnBuyGhost(offerIndex));
                _ghostCards.Add(card);
            }
        }

        private void BuildInspectCard()
        {
            _inspectRoot = CreateRect("InspectCard", _root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(560f, 200f), new Vector2(0.5f, 0f));
            Image bg = _inspectRoot.AddComponent<Image>();
            bg.color = CharcoalPlate;
            Outline outline = _inspectRoot.AddComponent<Outline>();
            outline.effectColor = BrushedBrass;
            outline.effectDistance = new Vector2(2f, -2f);

            _inspectTitle = AddText(_inspectRoot.transform, "Title", "", _font, 22, TextAnchor.UpperLeft, Parchment);
            RectTransform tr = _inspectTitle.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(18f, -12f);
            tr.sizeDelta = new Vector2(-100f, 32f);

            _inspectBody = AddText(_inspectRoot.transform, "Body", "", _font, 15, TextAnchor.UpperLeft, new Color(0.90f, 0.84f, 0.72f, 1f));
            RectTransform br = _inspectBody.rectTransform;
            br.anchorMin = new Vector2(0f, 0f);
            br.anchorMax = new Vector2(1f, 1f);
            br.offsetMin = new Vector2(18f, 16f);
            br.offsetMax = new Vector2(-18f, -48f);
            _inspectBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _inspectBody.verticalOverflow = VerticalWrapMode.Truncate;
            _inspectBody.resizeTextForBestFit = true;
            _inspectBody.resizeTextMinSize = 13;
            _inspectBody.resizeTextMaxSize = 17;

            Button close = CreateBtn(_inspectRoot.transform, "CloseInspect", "收起", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-48f, -22f), new Vector2(80f, 32f), ForgedIron);
            close.onClick.AddListener(HideInspect);
            _inspectRoot.SetActive(false);
        }

        private void RefreshEquipped()
        {
            var st = _controller?.Engine?.State;
            int max = ForgeData.MaxRelicSlots;
            if (st != null) max = ForgeData.GetMaxRelicSlots(st.ExtraRelicSlots);
            max = Mathf.Min(max, _slotCards.Count);
            if (_drawerTitle != null && st != null)
                _drawerTitle.text = $"{ForgeUiText.EquippedRelicsTitle}  {st.Relics.Count}/{max}";

            for (int i = 0; i < _slotCards.Count; i++)
            {
                GameObject card = _slotCards[i];
                if (card == null) continue;
                bool inRange = i < max;
                card.SetActive(inRange);
                if (!inRange) continue;

                string id = (st != null && i < st.Relics.Count) ? st.Relics[i] : null;
                RelicDef def = !string.IsNullOrEmpty(id) ? ForgeData.GetRelic(id) : null;
                Text name = card.transform.Find("Name")?.GetComponent<Text>();
                Text effect = card.transform.Find("Effect")?.GetComponent<Text>();
                Text empty = card.transform.Find("Empty")?.GetComponent<Text>();
                Image bg = card.GetComponent<Image>();
                Outline outline = card.GetComponent<Outline>();
                Button btn = card.GetComponent<Button>();

                bool focused = !string.IsNullOrEmpty(_focusRelicId) && id == _focusRelicId;

                if (def == null)
                {
                    if (name != null) name.text = "";
                    if (effect != null) effect.text = "";
                    if (empty != null) empty.gameObject.SetActive(true);
                    if (bg != null) bg.color = new Color(0.08f, 0.07f, 0.06f, 0.9f);
                    if (outline != null) outline.effectColor = new Color(0.25f, 0.22f, 0.18f, 0.85f);
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.interactable = false;
                    }
                }
                else
                {
                    if (empty != null) empty.gameObject.SetActive(false);
                    if (name != null)
                    {
                        name.text = def.Name;
                        Place(name.rectTransform, 0f, 0.48f, 1f, 1f, 10f, -8f, -10f, -6f);
                    }
                    if (effect != null)
                    {
                        effect.text = def.ShortDesc;
                        Place(effect.rectTransform, 0f, 0f, 1f, 0.52f, 10f, 8f, -10f, 0f);
                        effect.horizontalOverflow = HorizontalWrapMode.Wrap;
                        effect.resizeTextForBestFit = true;
                        effect.resizeTextMinSize = 11;
                        effect.resizeTextMaxSize = 14;
                    }
                    if (bg != null) bg.color = focused ? new Color(0.22f, 0.18f, 0.10f, 0.98f) : CharcoalPlate;
                    if (outline != null) outline.effectColor = focused ? BrushedBrass : RarityColor(def.Rarity);
                    if (btn != null)
                    {
                        btn.interactable = true;
                        btn.onClick.RemoveAllListeners();
                        string capture = def.Id;
                        btn.onClick.AddListener(() => ShowInspect(capture));
                    }
                }
            }
        }

        private void RefreshVending()
        {
            var engine = _controller?.Engine;
            var st = engine?.State;
            if (st == null) return;

            int maxSlots = ForgeData.GetMaxRelicSlots(st.ExtraRelicSlots);
            bool slotsFull = _controller.IsRelicSlotsFull();
            int shopCount = st.ShopRelics != null ? Mathf.Min(st.ShopRelics.Count, MaxVendingCards) : 0;

            if (_vendGrid != null)
            {
                if (shopCount <= 3)
                {
                    _vendGrid.constraintCount = Mathf.Max(1, shopCount);
                    _vendGrid.cellSize = new Vector2(320f, 200f);
                }
                else
                {
                    _vendGrid.constraintCount = 4;
                    _vendGrid.cellSize = new Vector2(260f, 168f);
                }
            }

            if (_badgeCoins != null)
                _badgeCoins.text = $"{ForgeUiText.SwordCoin} {ForgeUiText.FormatSwordCoins(st.VendingSwordCoins)}";
            if (_badgeGold != null)
                _badgeGold.text = $"{ForgeUiText.FormatGoldCompact(st.Gold)} G";
            if (_badgeSlots != null)
            {
                _badgeSlots.text = ForgeUiText.FormatRelicSlots(st.Relics.Count, maxSlots, slotsFull);
                _badgeSlots.color = slotsFull ? ReplaceAmber : Parchment;
            }

            for (int i = 0; i < _vendCards.Count; i++)
            {
                GameObject card = _vendCards[i];
                bool has = i < shopCount;
                card.SetActive(has);
                if (!has) continue;

                ShopRelicSlot slot = st.ShopRelics[i];
                RelicDef def = ForgeData.GetRelic(slot.RelicId);
                Text name = card.transform.Find("Name")?.GetComponent<Text>();
                Text rarity = card.transform.Find("Rarity")?.GetComponent<Text>();
                Text cost = card.transform.Find("Cost")?.GetComponent<Text>();
                Text desc = card.transform.Find("Desc")?.GetComponent<Text>();
                Text buy = card.transform.Find("BuyLabel")?.GetComponent<Text>();
                Image bg = card.GetComponent<Image>();
                Outline outline = card.GetComponent<Outline>();
                Button btn = card.GetComponent<Button>();

                if (def == null)
                {
                    if (name != null) name.text = "空";
                    if (rarity != null) rarity.text = "";
                    if (cost != null) cost.text = "";
                    if (desc != null) desc.text = "";
                    if (buy != null) buy.text = "—";
                    if (btn != null) btn.interactable = false;
                    continue;
                }

                if (name != null) name.text = def.Name;
                if (rarity != null)
                {
                    rarity.text = RarityLabel(def.Rarity);
                    rarity.color = RarityColor(def.Rarity);
                }

                bool bought = slot.Bought;
                int need = def.CostSwords;
                int have = st.VendingSwordCoins;
                bool canAfford = have >= need;
                bool occupiesSlot = def.Id != "fate_carving_knife";
                bool needReplace = !bought && canAfford && occupiesSlot && slotsFull;

                if (cost != null)
                {
                    if (bought) cost.text = ForgeUiText.SoldOut;
                    else
                    {
                        cost.text = $"{need} {ForgeUiText.SwordCoin}";
                        cost.color = canAfford ? SwordCoinGreen : ShortfallRed;
                    }
                }
                if (desc != null) desc.text = TrimDesc(def);

                if (buy != null)
                {
                    if (bought) buy.text = ForgeUiText.SoldOut;
                    else if (!canAfford) buy.text = ForgeUiText.FormatBuyShort(need - have);
                    else if (needReplace) buy.text = ForgeUiText.FormatBuyReplace(need);
                    else buy.text = ForgeUiText.FormatBuyAffordable(need);
                    buy.color = bought || !canAfford
                        ? new Color(0.70f, 0.66f, 0.60f, 0.85f)
                        : new Color(1f, 0.97f, 0.92f, 1f);
                }

                if (bg != null) bg.color = bought ? SoldOutDim : CharcoalPlate;
                if (outline != null) outline.effectColor = bought ? new Color(0.35f, 0.32f, 0.28f, 0.8f) : RarityColor(def.Rarity);
                if (btn != null) btn.interactable = !bought;
            }

            RefreshVendingFooter(engine, st);
        }

        private void RefreshVendingFooter(ForgeEngine engine, RunState st)
        {
            bool hasSpare = _controller.HasSpareSwordForVending(out int spareCount, out int lowestLevel, out bool needsConfirm);
            if (_insertBtn != null)
            {
                _insertBtn.interactable = hasSpare;
                if (_insertBtnLabel != null)
                {
                    if (!hasSpare)
                        _insertBtnLabel.text = "无闲置剑可投";
                    else if (_pendingHighLevelConfirm && needsConfirm)
                        _insertBtnLabel.text = ForgeUiText.ConfirmHighLevelInsert;
                    else
                        _insertBtnLabel.text = ForgeUiText.FormatInsertSpare(spareCount, lowestLevel);
                }
            }

            bool freeVoucher = st.WornVoucherRerollsLeft > 0;
            int rerollCost = engine.GetRerollCost();
            if (_refreshBtn != null)
            {
                bool canGold = freeVoucher || st.Gold >= rerollCost;
                _refreshBtn.interactable = canGold;
                if (_refreshBtnLabel != null)
                {
                    _refreshBtnLabel.text = freeVoucher
                        ? $"{ForgeUiText.FreeRerollVoucher}（兑换券）"
                        : ForgeUiText.FormatGoldReroll(rerollCost);
                }
            }

            if (_adRefreshBtn != null)
            {
                bool adAvail = !st.AdRerollUsedToday;
                _adRefreshBtn.gameObject.SetActive(adAvail);
                _adRefreshBtn.interactable = adAvail;
                if (_adRefreshBtnLabel != null)
                    _adRefreshBtnLabel.text = ForgeUiText.AdFreeReroll;
            }
        }

        private void RefreshReplace()
        {
            var st = _controller?.Engine?.State;
            if (st == null) return;
            int max = ForgeData.GetMaxRelicSlots(st.ExtraRelicSlots);
            max = Mathf.Min(max, _replaceCards.Count);

            for (int i = 0; i < _replaceCards.Count; i++)
            {
                GameObject card = _replaceCards[i];
                bool inRange = i < max && i < st.Relics.Count;
                card.SetActive(inRange);
                if (!inRange) continue;

                string id = st.Relics[i];
                RelicDef def = ForgeData.GetRelic(id);
                Text name = card.transform.Find("Name")?.GetComponent<Text>();
                Text mark = card.transform.Find("Mark")?.GetComponent<Text>();
                Outline outline = card.GetComponent<Outline>();
                Image bg = card.GetComponent<Image>();
                bool selected = id == _pendingDiscardId;

                if (name != null)
                {
                    name.text = def != null ? $"{def.Name}\n{def.ShortDesc}" : id;
                    name.horizontalOverflow = HorizontalWrapMode.Wrap;
                    name.verticalOverflow = VerticalWrapMode.Truncate;
                    name.resizeTextForBestFit = true;
                    name.resizeTextMinSize = 11;
                    name.resizeTextMaxSize = 15;
                    Place(name.rectTransform, 0.05f, 0.22f, 0.95f, 0.95f);
                }
                if (mark != null)
                    mark.text = selected ? ForgeUiText.WillBeReplaced : "";
                if (outline != null)
                    outline.effectColor = selected ? ShortfallRed : (def != null ? RarityColor(def.Rarity) : CommonAccent);
                if (bg != null)
                    bg.color = selected ? new Color(0.28f, 0.12f, 0.10f, 0.96f) : CharcoalPlate;
            }

            RelicDef discardDef = !string.IsNullOrEmpty(_pendingDiscardId) ? ForgeData.GetRelic(_pendingDiscardId) : null;
            if (_replaceConfirmBtn != null)
            {
                _replaceConfirmBtn.interactable = discardDef != null;
                if (_replaceConfirmLabel != null)
                {
                    _replaceConfirmLabel.text = discardDef != null
                        ? ForgeUiText.FormatConfirmDiscard(discardDef.Name)
                        : ForgeUiText.ConfirmReplace;
                }
            }
        }

        private void RefreshGhost()
        {
            var engine = _controller?.Engine;
            var st = engine?.State;
            if (st == null || !st.GhostMerchant.Active) return;

            bool discounted = st.Relics != null && st.Relics.Contains("underworld_regular_pass");
            if (_ghostSubtitle != null)
            {
                string gold = ForgeUiText.FormatGoldCompact(st.Gold) + " G";
                _ghostSubtitle.text = discounted
                    ? $"{ForgeUiText.GhostShopSubtitle} · {gold} · {ForgeUiText.UnderworldDiscount}"
                    : $"{ForgeUiText.GhostShopSubtitle} · {gold}";
            }

            int displaySlots = engine.GetGhostMerchantDisplaySlots();
            var offers = st.GhostMerchant.Offers;
            int showCount = offers != null ? Mathf.Min(offers.Count, Mathf.Min(displaySlots, MaxGhostCards)) : 0;

            for (int i = 0; i < _ghostCards.Count; i++)
            {
                GameObject card = _ghostCards[i];
                bool visible = i < showCount;
                card.SetActive(visible);
                if (!visible) continue;

                string offerId = offers[i];
                GhostItemDef item = ForgeData.GetGhostItem(offerId);
                Text name = card.transform.Find("Name")?.GetComponent<Text>();
                Text price = card.transform.Find("Price")?.GetComponent<Text>();
                Text buy = card.transform.Find("Buy")?.GetComponent<Text>();
                Button btn = card.GetComponent<Button>();
                Outline outline = card.GetComponent<Outline>();

                if (item == null)
                {
                    if (name != null) name.text = offerId;
                    if (price != null) price.text = "";
                    if (buy != null) buy.text = "—";
                    if (btn != null) btn.interactable = false;
                    continue;
                }

                long listPrice = ForgeData.GetGhostItemPrice(item, st.Day);
                long payPrice = discounted ? (long)Math.Round(listPrice * 0.65) : listPrice;
                int stock = st.GhostMerchant.Stock.TryGetValue(item.Id, out int c) ? c : 0;

                if (name != null) name.text = item.Name;
                if (price != null) price.text = ForgeUiText.FormatGhostOffer(listPrice, payPrice, stock, discounted);
                if (buy != null) buy.text = stock <= 0 ? ForgeUiText.SoldOut : (st.Gold >= payPrice ? "购买" : "金币不足");
                if (outline != null) outline.effectColor = stock > 0 ? GhostCyan : new Color(0.35f, 0.40f, 0.42f, 0.8f);
                if (btn != null) btn.interactable = stock > 0 && st.Gold >= payPrice;
            }
        }

        private void RefreshStarter()
        {
            var st = _controller?.Engine?.State;
            if (st == null || st.StarterRelicChoices == null) return;
            for (int i = 0; i < _starterCards.Count; i++)
            {
                GameObject card = _starterCards[i];
                bool has = i < st.StarterRelicChoices.Count;
                card.SetActive(has);
                if (!has) continue;
                RelicDef def = ForgeData.GetRelic(st.StarterRelicChoices[i]);
                Text name = card.transform.Find("Name")?.GetComponent<Text>();
                Text desc = card.transform.Find("Desc")?.GetComponent<Text>();
                Outline outline = card.GetComponent<Outline>();
                if (def == null)
                {
                    if (name != null) name.text = "???";
                    if (desc != null) desc.text = "";
                    continue;
                }
                if (name != null) name.text = def.Name;
                if (desc != null) desc.text = TrimDesc(def);
                if (outline != null) outline.effectColor = RarityColor(def.Rarity);
            }
        }

        private void ShowInspect(string relicId)
        {
            RelicDef def = ForgeData.GetRelic(relicId);
            if (def == null || _inspectRoot == null) return;
            _inspectRelicId = relicId;
            if (_inspectTitle != null) _inspectTitle.text = $"{def.Name}  ·  {RarityLabel(def.Rarity)}";
            if (_inspectBody != null)
                _inspectBody.text = $"效果：\n{TrimDesc(def)}";
            _inspectRoot.SetActive(true);
            _inspectRoot.transform.SetAsLastSibling();
        }

        private void HideInspect()
        {
            _inspectRelicId = null;
            if (_inspectRoot != null) _inspectRoot.SetActive(false);
        }

        private void OnBuyVendingSlot(int slotIndex)
        {
            if (_controller == null || _controller.Engine == null) return;
            var st = _controller.Engine.State;
            if (st.ShopRelics == null || slotIndex < 0 || slotIndex >= st.ShopRelics.Count) return;
            ShopRelicSlot slot = st.ShopRelics[slotIndex];
            if (slot == null || slot.Bought) return;
            RelicDef def = ForgeData.GetRelic(slot.RelicId);
            if (def == null) return;
            if (st.VendingSwordCoins < def.CostSwords)
            {
                MinimalHudController.Instance?.ShowToast(ForgeUiText.FormatBuyShort(def.CostSwords - st.VendingSwordCoins));
                return;
            }

            bool occupiesSlot = def.Id != "fate_carving_knife";
            if (occupiesSlot && _controller.IsRelicSlotsFull())
            {
                ShowReplaceSelect(slotIndex);
                return;
            }

            _controller.OnBuyRelicClicked(slotIndex);
            RefreshFromEngine();
        }

        private void OnSelectDiscard(int equippedIndex)
        {
            var st = _controller?.Engine?.State;
            if (st == null || equippedIndex < 0 || equippedIndex >= st.Relics.Count) return;
            _pendingDiscardId = st.Relics[equippedIndex];
            RefreshReplace();
        }

        private void OnConfirmReplace()
        {
            if (_controller == null || _pendingBuySlot < 0 || string.IsNullOrEmpty(_pendingDiscardId)) return;
            int slot = _pendingBuySlot;
            string discard = _pendingDiscardId;
            _controller.OnBuyRelicWithReplaceClicked(slot, discard);
            _pendingBuySlot = -1;
            _pendingDiscardId = null;
            ShowVendingShowcase();
        }

        private void OnInsertSpareClicked()
        {
            if (_controller == null) return;
            bool hasSpare = _controller.HasSpareSwordForVending(out _, out _, out bool needsConfirm);
            if (!hasSpare)
            {
                MinimalHudController.Instance?.ShowToast("没有可投入的闲置剑");
                return;
            }

            if (needsConfirm && !_pendingHighLevelConfirm)
            {
                _pendingHighLevelConfirm = true;
                RefreshFromEngine();
                MinimalHudController.Instance?.ShowToast(ForgeUiText.ConfirmHighLevelInsert);
                return;
            }

            bool ok = _controller.TryQuickInsertSpareSword(_pendingHighLevelConfirm, out string failReason);
            _pendingHighLevelConfirm = false;
            if (!ok && !string.IsNullOrEmpty(failReason))
                MinimalHudController.Instance?.ShowToast(failReason);
            RefreshFromEngine();
        }

        private void OnBuyGhost(int offerIndex)
        {
            _controller?.OnBuyGhostItemClicked(offerIndex);
            RefreshFromEngine();
        }

        private void OnPickStarter(int slotIndex)
        {
            var st = _controller?.Engine?.State;
            if (st == null || st.StarterRelicChoices == null || slotIndex < 0 || slotIndex >= st.StarterRelicChoices.Count)
                return;
            string id = st.StarterRelicChoices[slotIndex];
            _controller?.OnSelectStarterRelic(id);
            Close();
        }

        private static string TrimDesc(RelicDef def)
        {
            if (def == null) return "";
            return string.IsNullOrEmpty(def.Description) ? def.ShortDesc : def.Description;
        }

        private static Color RarityColor(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Rare: return RareAccent;
                case RelicRarity.Legendary: return LegendaryAccent;
                default: return CommonAccent;
            }
        }

        private static string RarityLabel(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Rare: return "稀有";
                case RelicRarity.Legendary: return "传说";
                default: return "普通";
            }
        }

        private Button CreateBtn(Transform parent, string name, string label, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size, Color fill)
        {
            GameObject go = CreateRect(name, parent, amin, amax, pos, size, new Vector2(0.5f, 0.5f));
            Image bg = go.AddComponent<Image>();
            bg.color = fill;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = BrushedBrass;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
            Text t = AddText(go.transform, "Label", label, _font, 15, TextAnchor.MiddleCenter, Parchment);
            t.raycastTarget = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 11;
            t.resizeTextMaxSize = 16;
            return btn;
        }

        private static void Place(RectTransform rt, float xmin, float ymin, float xmax, float ymax,
            float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(xmin, ymin);
            rt.anchorMax = new Vector2(xmax, ymax);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = amin;
            rt.anchorMax = amax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static Text AddText(Transform parent, string name, string content, Font font, int size, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Text t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.text = content ?? "";
            t.raycastTarget = false;
            return t;
        }
    }
}

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Soft stubs for v25 §4.2 Track A APIs. When Track A adds matching instance methods,
    /// those take precedence over these extensions and Track B keeps calling the same names.
    /// </summary>
    public static class V25TrackAContractStubs
    {
        public static void OnBuyRelicWithReplaceClicked(this ForgeGameController ctrl, int slotIndex, string discardRelicId)
        {
            if (ctrl == null || ctrl.Engine == null) return;
            if (ctrl.IsInputLocked) return;
            var res = ctrl.Engine.BuyRelic(slotIndex, discardRelicId);
            if (ctrl.minimalHud != null)
                ctrl.minimalHud.ShowToast(res.Ok ? res.Message : res.Reason);
            try
            {
                SaveService.SaveJson(ctrl.Engine.SaveToJson());
            }
            catch
            {
                // Save best-effort before Track A wires SaveAndRefresh.
            }
            ctrl.RefreshAll();
        }

        public static bool TryQuickInsertSpareSword(this ForgeGameController ctrl, bool confirmedHighLevel, out string failReason)
        {
            failReason = null;
            if (ctrl == null || ctrl.Engine == null)
            {
                failReason = "工坊未就绪";
                return false;
            }
            if (ctrl.IsInputLocked)
            {
                failReason = "请稍候";
                return false;
            }

            if (ctrl.SwordLocation == SwordCarryLocation.InPlayerHand && ctrl.Engine.GetSelectedSword() != null)
            {
                ctrl.OnInsertSwordToVendingClicked();
                return true;
            }

            if (!ctrl.HasSpareSwordForVending(out _, out int lowestLevel, out bool needsConfirm))
            {
                failReason = "没有可投入的闲置剑";
                return false;
            }
            if (needsConfirm && !confirmedHighLevel)
            {
                failReason = ForgeTax.UI.ForgeUiText.ConfirmHighLevelInsert;
                return false;
            }

            Sword pick = null;
            var swords = ctrl.Engine.State.Swords;
            for (int i = 0; i < swords.Count; i++)
            {
                Sword sw = swords[i];
                if (sw == null || sw.OnAltar) continue;
                if (pick == null || sw.Level < pick.Level || (sw.Level == pick.Level && sw.Id < pick.Id))
                    pick = sw;
            }
            if (pick == null)
            {
                failReason = "没有可投入的闲置剑";
                return false;
            }

            ctrl.Engine.State.SelectedSwordId = pick.Id;
            var res = ctrl.Engine.InsertSwordToVendingMachine(pick.Id);
            if (ctrl.minimalHud != null)
                ctrl.minimalHud.ShowToast(res.Ok ? res.Message : res.Reason);
            if (res.Ok)
            {
                try { SaveService.SaveJson(ctrl.Engine.SaveToJson()); } catch { /* best-effort */ }
            }
            ctrl.RefreshAll();
            if (!res.Ok)
            {
                failReason = res.Reason;
                return false;
            }
            return true;
        }

        public static bool HasSpareSwordForVending(this ForgeGameController ctrl, out int spareCount, out int lowestLevel, out bool needsConfirm)
        {
            spareCount = 0;
            lowestLevel = 0;
            needsConfirm = false;
            if (ctrl?.Engine?.State?.Swords == null) return false;

            int minLv = int.MaxValue;
            var swords = ctrl.Engine.State.Swords;
            for (int i = 0; i < swords.Count; i++)
            {
                Sword sw = swords[i];
                if (sw == null || sw.OnAltar) continue;
                spareCount++;
                if (sw.Level < minLv) minLv = sw.Level;
            }

            if (ctrl.SwordLocation == SwordCarryLocation.InPlayerHand && ctrl.Engine.GetSelectedSword() != null)
            {
                // Held sword is already counted in State.Swords; ensure at least 1.
                if (spareCount <= 0)
                {
                    spareCount = 1;
                    minLv = ctrl.Engine.GetSelectedSword().Level;
                }
            }

            if (spareCount <= 0)
            {
                lowestLevel = 0;
                return false;
            }

            lowestLevel = minLv == int.MaxValue ? 0 : minLv;
            needsConfirm = lowestLevel >= 3 && spareCount <= 2;
            return true;
        }

        public static bool IsRelicSlotsFull(this ForgeGameController ctrl)
        {
            var st = ctrl?.Engine?.State;
            if (st?.Relics == null) return false;
            int max = ForgeData.GetMaxRelicSlots(st.ExtraRelicSlots);
            return st.Relics.Count >= max;
        }

        public static string GetEquippedRelicIdAtSlot(this ForgeGameController ctrl, int slotIndex)
        {
            var st = ctrl?.Engine?.State;
            if (st?.Relics == null || slotIndex < 0 || slotIndex >= st.Relics.Count) return null;
            return st.Relics[slotIndex];
        }
    }
}
