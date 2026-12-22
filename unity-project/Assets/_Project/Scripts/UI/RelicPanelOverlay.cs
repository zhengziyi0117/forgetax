using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Equipped relic drawer (2x4), vending 3-card showcase, and starter 3-pick panel.
    /// Runtime Canvas only — preserves existing 3D sword-insert / table interactions via controller callbacks.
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
        public static readonly Color EpicAccent = new Color(0.690f, 0.400f, 0.941f, 1f); // reserved palette
        public static readonly Color LegendaryAccent = new Color(0.949f, 0.714f, 0.239f, 1f);

        public static RelicPanelOverlay Instance { get; private set; }

        private enum ViewMode { None, Equipped, Vending, Starter }

        private GameObject _root;
        private GameObject _equippedRoot;
        private GameObject _vendingRoot;
        private GameObject _starterRoot;
        private GameObject _inspectRoot;
        private Text _inspectTitle;
        private Text _inspectBody;
        private Text _drawerTitle;
        private readonly List<GameObject> _slotCards = new List<GameObject>();
        private readonly List<GameObject> _vendCards = new List<GameObject>();
        private readonly List<GameObject> _starterCards = new List<GameObject>();
        private ViewMode _mode;
        private ForgeGameController _controller;
        private Font _font;
        private string _inspectRelicId;

        public bool IsOpen => _mode != ViewMode.None && _root != null && _root.activeSelf;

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
            EnsureBuilt(MinimalHudController.Instance);
            _mode = ViewMode.Equipped;
            ShowRoot();
            if (_equippedRoot != null) _equippedRoot.SetActive(true);
            if (_vendingRoot != null) _vendingRoot.SetActive(false);
            if (_starterRoot != null) _starterRoot.SetActive(false);
            HideInspect();
            RefreshEquipped();
        }

        public void ShowVendingShowcase()
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_controller == null || _controller.Engine == null) return;
            _mode = ViewMode.Vending;
            ShowRoot();
            if (_equippedRoot != null) _equippedRoot.SetActive(false);
            if (_vendingRoot != null) _vendingRoot.SetActive(true);
            if (_starterRoot != null) _starterRoot.SetActive(false);
            HideInspect();
            RefreshVending();
        }

        public void ShowStarterPick()
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_controller == null || _controller.Engine == null) return;
            _mode = ViewMode.Starter;
            ShowRoot();
            if (_equippedRoot != null) _equippedRoot.SetActive(false);
            if (_vendingRoot != null) _vendingRoot.SetActive(false);
            if (_starterRoot != null) _starterRoot.SetActive(true);
            HideInspect();
            RefreshStarter();
        }

        public void Close()
        {
            _mode = ViewMode.None;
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

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            Transform parent = hud != null ? hud.transform : transform;
            _font = ForgeFontProvider.GetFont();

            _root = CreateRect("RelicPanelOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.45f);
            dim.raycastTarget = true;

            BuildEquippedView();
            BuildVendingView();
            BuildStarterView();
            BuildInspectCard();
            _root.SetActive(false);
        }

        private void BuildEquippedView()
        {
            _equippedRoot = CreateRect("EquippedDrawer", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 520f), new Vector2(0.5f, 0.5f));
            Image bg = _equippedRoot.AddComponent<Image>();
            bg.color = ForgedIron;
            Outline outline = _equippedRoot.AddComponent<Outline>();
            outline.effectColor = BrushedBrass;
            outline.effectDistance = new Vector2(2f, -2f);

            _drawerTitle = AddText(_equippedRoot.transform, "Title", "已装备遗物", _font, 26, TextAnchor.MiddleCenter, Parchment);
            RectTransform titleRt = _drawerTitle.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -14f);
            titleRt.sizeDelta = new Vector2(-40f, 48f);
            _drawerTitle.verticalOverflow = VerticalWrapMode.Overflow;

            Button close = CreateBtn(_equippedRoot.transform, "CloseBtn", "关闭", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -28f), new Vector2(88f, 36f), CharcoalPlate);
            close.onClick.AddListener(Close);

            GameObject gridHost = CreateRect("Grid", _equippedRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(660f, 400f), new Vector2(0.5f, 0.5f));
            GridLayoutGroup grid = gridHost.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(310f, 88f);
            grid.spacing = new Vector2(16f, 12f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.padding = new RectOffset(8, 8, 8, 8);

            for (int i = 0; i < ForgeData.MaxRelicSlots; i++)
            {
                GameObject card = CreateRect("Slot_" + i, gridHost.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(310f, 88f), new Vector2(0.5f, 0.5f));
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
                AddText(card.transform, "Empty", "空槽", _font, 16, TextAnchor.MiddleCenter, new Color(0.45f, 0.40f, 0.34f, 0.9f));
                _slotCards.Add(card);
            }
        }

        private void BuildVendingView()
        {
            _vendingRoot = CreateRect("VendingShowcase", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(980f, 420f), new Vector2(0.5f, 0.5f));
            Image bg = _vendingRoot.AddComponent<Image>();
            bg.color = ForgedIron;
            Outline outline = _vendingRoot.AddComponent<Outline>();
            outline.effectColor = BrushedBrass;
            outline.effectDistance = new Vector2(2f, -2f);

            Text title = AddText(_vendingRoot.transform, "Title", ForgeUiText.Shop, _font, 24, TextAnchor.MiddleCenter, Parchment);
            RectTransform tr = title.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -12f);
            tr.sizeDelta = new Vector2(-120f, 44f);

            Button close = CreateBtn(_vendingRoot.transform, "CloseBtn", "关闭", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -26f), new Vector2(88f, 34f), CharcoalPlate);
            close.onClick.AddListener(Close);

            GameObject row = CreateRect("CardRow", _vendingRoot.transform, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(920f, 260f), new Vector2(0.5f, 0.5f));
            HorizontalLayoutGroup h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16f;
            h.padding = new RectOffset(8, 8, 8, 8);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;

            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                GameObject card = new GameObject("VendCard_" + i, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
                card.transform.SetParent(row.transform, false);
                card.GetComponent<LayoutElement>().preferredWidth = 280f;
                Image cardBg = card.GetComponent<Image>();
                cardBg.color = CharcoalPlate;
                Outline cardOutline = card.GetComponent<Outline>();
                cardOutline.effectColor = CommonAccent;
                cardOutline.effectDistance = new Vector2(2f, -2f);
                Button btn = card.GetComponent<Button>();
                btn.targetGraphic = cardBg;
                card.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;

                Text name = AddText(card.transform, "Name", "", _font, 20, TextAnchor.UpperCenter, Parchment);
                RectTransform nrt = name.rectTransform;
                nrt.anchorMin = new Vector2(0.06f, 0.72f);
                nrt.anchorMax = new Vector2(0.94f, 0.96f);
                nrt.offsetMin = Vector2.zero;
                nrt.offsetMax = Vector2.zero;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 14;
                name.resizeTextMaxSize = 22;

                Text cost = AddText(card.transform, "Cost", "", _font, 16, TextAnchor.MiddleCenter, BrushedBrass);
                RectTransform crt = cost.rectTransform;
                crt.anchorMin = new Vector2(0.06f, 0.58f);
                crt.anchorMax = new Vector2(0.94f, 0.72f);
                crt.offsetMin = Vector2.zero;
                crt.offsetMax = Vector2.zero;

                Text desc = AddText(card.transform, "Desc", "", _font, 14, TextAnchor.UpperLeft, new Color(0.88f, 0.82f, 0.70f, 1f));
                RectTransform drt = desc.rectTransform;
                drt.anchorMin = new Vector2(0.06f, 0.18f);
                drt.anchorMax = new Vector2(0.94f, 0.58f);
                drt.offsetMin = Vector2.zero;
                drt.offsetMax = Vector2.zero;
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.verticalOverflow = VerticalWrapMode.Truncate;
                desc.resizeTextForBestFit = true;
                desc.resizeTextMinSize = 12;
                desc.resizeTextMaxSize = 16;

                Text buyLabel = AddText(card.transform, "BuyLabel", "兑换", _font, 18, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.92f, 1f));
                RectTransform brt = buyLabel.rectTransform;
                brt.anchorMin = new Vector2(0.18f, 0.04f);
                brt.anchorMax = new Vector2(0.82f, 0.18f);
                brt.offsetMin = Vector2.zero;
                brt.offsetMax = Vector2.zero;

                btn.onClick.AddListener(() => OnBuyVendingSlot(slot));
                _vendCards.Add(card);
            }

            Button refresh = CreateBtn(_vendingRoot.transform, "RefreshBtn", "刷新货架", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-110f, 28f), new Vector2(180f, 44f), new Color(0.72f, 0.48f, 0.16f, 0.96f));
            refresh.onClick.AddListener(() => _controller?.OnRerollRelicsClicked());
            Button insert = CreateBtn(_vendingRoot.transform, "InsertBtn", "投入剑", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(110f, 28f), new Vector2(180f, 44f), DarkSage);
            insert.onClick.AddListener(() => _controller?.OnInsertSwordToVendingClicked());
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

            Button close = CreateBtn(_starterRoot.transform, "CloseBtn", "关闭", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -28f), new Vector2(88f, 34f), CharcoalPlate);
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
                RectTransform nrt = name.rectTransform;
                nrt.anchorMin = new Vector2(0.06f, 0.70f);
                nrt.anchorMax = new Vector2(0.94f, 0.95f);
                nrt.offsetMin = Vector2.zero;
                nrt.offsetMax = Vector2.zero;
                name.fontSize = 22;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 16;
                name.resizeTextMaxSize = 24;

                Text desc = AddText(card.transform, "Desc", "", _font, 16, TextAnchor.UpperLeft, new Color(0.90f, 0.84f, 0.72f, 1f));
                RectTransform drt = desc.rectTransform;
                drt.anchorMin = new Vector2(0.06f, 0.22f);
                drt.anchorMax = new Vector2(0.94f, 0.70f);
                drt.offsetMin = Vector2.zero;
                drt.offsetMax = Vector2.zero;
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.verticalOverflow = VerticalWrapMode.Truncate;
                desc.resizeTextForBestFit = true;
                desc.resizeTextMinSize = 14;
                desc.resizeTextMaxSize = 18;

                Text take = AddText(card.transform, "Take", "拿取遗物", _font, 18, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.92f, 1f));
                RectTransform trt = take.rectTransform;
                trt.anchorMin = new Vector2(0.2f, 0.04f);
                trt.anchorMax = new Vector2(0.8f, 0.20f);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;

                btn.onClick.AddListener(() => OnPickStarter(slot));
                _starterCards.Add(card);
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
                _drawerTitle.text = $"已装备遗物  {st.Relics.Count}/{max}";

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
                        RectTransform nrt = name.rectTransform;
                        nrt.anchorMin = new Vector2(0f, 0.5f);
                        nrt.anchorMax = new Vector2(1f, 1f);
                        nrt.offsetMin = new Vector2(12f, 0f);
                        nrt.offsetMax = new Vector2(-12f, -8f);
                    }
                    if (effect != null)
                    {
                        effect.text = def.ShortDesc;
                        RectTransform ert = effect.rectTransform;
                        ert.anchorMin = new Vector2(0f, 0f);
                        ert.anchorMax = new Vector2(1f, 0.55f);
                        ert.offsetMin = new Vector2(12f, 8f);
                        ert.offsetMax = new Vector2(-12f, 0f);
                        effect.horizontalOverflow = HorizontalWrapMode.Wrap;
                        effect.resizeTextForBestFit = true;
                        effect.resizeTextMinSize = 11;
                        effect.resizeTextMaxSize = 14;
                    }
                    if (bg != null) bg.color = CharcoalPlate;
                    if (outline != null) outline.effectColor = RarityColor(def.Rarity);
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
            var st = _controller?.Engine?.State;
            if (st == null) return;
            for (int i = 0; i < _vendCards.Count; i++)
            {
                GameObject card = _vendCards[i];
                bool has = i < st.ShopRelics.Count;
                card.SetActive(has);
                if (!has) continue;

                ShopRelicSlot slot = st.ShopRelics[i];
                RelicDef def = ForgeData.GetRelic(slot.RelicId);
                Text name = card.transform.Find("Name")?.GetComponent<Text>();
                Text cost = card.transform.Find("Cost")?.GetComponent<Text>();
                Text desc = card.transform.Find("Desc")?.GetComponent<Text>();
                Text buy = card.transform.Find("BuyLabel")?.GetComponent<Text>();
                Outline outline = card.GetComponent<Outline>();
                Button btn = card.GetComponent<Button>();

                if (def == null)
                {
                    if (name != null) name.text = "空";
                    if (cost != null) cost.text = "";
                    if (desc != null) desc.text = "";
                    if (buy != null) buy.text = "—";
                    if (btn != null) btn.interactable = false;
                    continue;
                }

                if (name != null) name.text = def.Name;
                if (cost != null)
                    cost.text = slot.Bought ? "已售罄" : $"{def.CostSwords} {ForgeUiText.SwordCoin}";
                if (desc != null)
                    desc.text = string.IsNullOrEmpty(def.Description) ? def.ShortDesc : def.Description;
                if (buy != null) buy.text = slot.Bought ? "已售罄" : "兑换遗物";
                if (outline != null) outline.effectColor = RarityColor(def.Rarity);
                if (btn != null) btn.interactable = !slot.Bought;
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
                if (desc != null)
                    desc.text = string.IsNullOrEmpty(def.Description) ? def.ShortDesc : def.Description;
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
            {
                string body = def.Description;
                if (string.IsNullOrEmpty(body)) body = def.ShortDesc;
                _inspectBody.text = $"触发/效果：\n{body}";
            }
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
            // Keep 3D insert/buy path intact — controller owns animation + toast + save.
            _controller?.OnBuyRelicClicked(slotIndex);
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
            Text t = AddText(go.transform, "Label", label, _font, 16, TextAnchor.MiddleCenter, Parchment);
            t.raycastTarget = false;
            return btn;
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
