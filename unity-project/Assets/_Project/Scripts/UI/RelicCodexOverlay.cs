using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ForgeTax.Core;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Persistent full-screen Relic &amp; Ghost Merchant Codex (81 relics + 10 ghost goods).
    /// Features 9 filter tabs, scrollable 3-column card grid, interactive 3D turntable preview
    /// powered by RelicPreviewRig, and rich-text mechanic dossier explaining ticket weights,
    /// unlock rules, fusion synergies, and active-use instructions.
    /// </summary>
    public sealed class RelicCodexOverlay : MonoBehaviour, IDragHandler
    {
        public const string DiscoveredPrefsKey = "forgetax_relic_codex_v1";

        private static readonly Color PanelBg = new Color(0.078f, 0.067f, 0.059f, 0.96f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        private static readonly Color Iron = new Color(0.12f, 0.10f, 0.09f, 0.95f);
        private static readonly Color CardFill = new Color(0.125f, 0.108f, 0.094f, 0.96f);
        private static readonly Color GhostColor = new Color(0.45f, 0.86f, 1.0f, 1f);
        private static readonly Color CommonColor = new Color(0.89f, 0.91f, 0.92f, 1f);
        private static readonly Color RareColor = new Color(0.38f, 0.65f, 0.98f, 1f);
        private static readonly Color LegendColor = new Color(0.98f, 0.75f, 0.14f, 1f);
        private static readonly Color DiscoveredColor = new Color(0.42f, 0.90f, 0.60f, 1f);
        private static readonly Color UndiscoveredColor = new Color(0.58f, 0.56f, 0.52f, 1f);

        private static readonly string[] FilterLabels =
        {
            "全部", "普通", "稀有", "传说", "概率牌库", "护盾保底", "入神狂热", "损伤反制", "幽灵商品"
        };

        private static HashSet<string> _discovered;
        private static bool _discoveredLoaded;

        public static RelicCodexOverlay Instance { get; private set; }

        public static int TotalRelicCount => ForgeData.Relics != null ? ForgeData.Relics.Length : 0;

        public static void EnsureDiscoveredLoaded()
        {
            if (_discoveredLoaded && _discovered != null) return;
            _discoveredLoaded = true;
            _discovered = new HashSet<string>();
            try
            {
                string raw = ForgeTax.Platform.SaveService.GetString(DiscoveredPrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] parts = raw.Split(',');
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string s = parts[i].Trim();
                        if (!string.IsNullOrEmpty(s)) _discovered.Add(s);
                    }
                }
            }
            catch { /* ignore PlayerPrefs error */ }
        }

        public static bool IsDiscovered(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            EnsureDiscoveredLoaded();
            return _discovered.Contains(id);
        }

        public static int GetDiscoveredCount()
        {
            EnsureDiscoveredLoaded();
            int n = 0;
            if (ForgeData.Relics == null) return 0;
            for (int i = 0; i < ForgeData.Relics.Length; i++)
            {
                if (_discovered.Contains(ForgeData.Relics[i].Id)) n++;
            }
            return n;
        }

        public static bool RecordDiscovered(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            EnsureDiscoveredLoaded();
            if (!_discovered.Add(id)) return false;
            SaveDiscovered();
            return true;
        }

        public static void SyncFromEngine(ForgeEngine engine)
        {
            if (engine == null || engine.State == null) return;
            EnsureDiscoveredLoaded();
            bool changed = false;
            if (engine.State.Relics != null)
            {
                for (int i = 0; i < engine.State.Relics.Count; i++)
                {
                    string id = engine.State.Relics[i];
                    if (!string.IsNullOrEmpty(id) && _discovered.Add(id)) changed = true;
                }
            }
            if (engine.State.UnlockedRelics != null)
            {
                foreach (string id in engine.State.UnlockedRelics)
                {
                    if (!string.IsNullOrEmpty(id) && _discovered.Add(id)) changed = true;
                }
            }
            if (changed) SaveDiscovered();
        }

        private static void SaveDiscovered()
        {
            try
            {
                var list = new List<string>(_discovered);
                ForgeTax.Platform.SaveService.SetString(DiscoveredPrefsKey, string.Join(",", list));
            }
            catch { /* ignore PlayerPrefs error */ }
        }

        private sealed class CardView
        {
            public GameObject Root;
            public Image Bg;
            public Outline Outline;
            public Button Btn;
            public Text RarityBadge;
            public Text Name;
            public Text ShortDesc;
            public Text Footer;
            public string BoundId;
            public bool IsGhost;
        }

        private GameObject _root;
        private Text _progressText;
        private Image _progressFill;
        private RectTransform _gridContent;
        private RawImage _previewImage;
        private RectTransform _previewRect;
        private Text _dossierTitle;
        private Text _dossierBody;
        private readonly List<Button> _filterTabs = new List<Button>(10);
        private readonly List<CardView> _cardPool = new List<CardView>(96);
        private int _filterIndex;
        private string _selectedId;
        private bool _selectedIsGhost;
        private bool _isDraggingPreview;
        private float _autoRotateResumeAt;
        private Font _font;

        public Action OnClosed;
        public bool IsOpen => _root != null && _root.activeSelf;

        public static RelicCodexOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            RelicCodexOverlay overlay = Instance != null ? Instance : hud.GetComponent<RelicCodexOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<RelicCodexOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void Show()
        {
            EnsureDiscoveredLoaded();
            EnsureBuilt(MinimalHudController.Instance);
            if (_root == null) return;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            UpdateProgressBar();
            RebuildGrid();
            RefreshFilterVisuals();
            SelectFirstVisible();
        }

        public void Hide()
        {
            _isDraggingPreview = false;
            RelicPreviewRig.Instance?.HideLive();
            if (_root != null) _root.SetActive(false);
            OnClosed?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen || _isDraggingPreview || Time.unscaledTime < _autoRotateResumeAt || string.IsNullOrEmpty(_selectedId))
                return;
            RelicPreviewRig rig = RelicPreviewRig.Instance;
            if (rig != null)
            {
                rig.RotateLivePreview(18f * Time.unscaledDeltaTime);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsOpen || eventData == null || _previewRect == null) return;
            if (!RectTransformUtility.RectangleContainsScreenPoint(_previewRect, eventData.position, eventData.pressEventCamera))
                return;
            RelicPreviewRig rig = RelicPreviewRig.EnsureInstance();
            if (rig != null)
            {
                rig.RotateLivePreview(-eventData.delta.x * 0.55f);
            }
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void UpdateProgressBar()
        {
            int unlocked = GetDiscoveredCount();
            int total = Mathf.Max(1, TotalRelicCount);
            float frac = Mathf.Clamp01(unlocked / (float)total);
            if (_progressText != null)
                _progressText.text = $"已收集 {unlocked} / {total} ({Mathf.RoundToInt(frac * 100f)}%)";
            if (_progressFill != null)
            {
                RectTransform rt = _progressFill.rectTransform;
                rt.anchorMin = new Vector2(0f, 0.14f);
                rt.anchorMax = new Vector2(Mathf.Max(0.02f, frac), 0.86f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            Transform parent = hud != null ? hud.transform : transform;
            _font = ForgeFontProvider.GetFont();

            _root = CreateRect("RelicCodexOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image rootBg = _root.AddComponent<Image>();
            rootBg.color = PanelBg;
            rootBg.raycastTarget = true;

            // Top bar
            GameObject top = CreateRect("TopBar", _root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 64f), new Vector2(0.5f, 1f));
            top.AddComponent<Image>().color = Iron;

            Button back = CreateStyledButton(top.transform, "BackBtn", ForgeUiText.CodexBack, _font,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(118f, 44f), Iron, Brass);
            back.onClick.AddListener(Hide);
            {
                GameObject hit = new GameObject("TouchHitArea", typeof(RectTransform), typeof(Image));
                hit.transform.SetParent(back.transform, false);
                RectTransform hrt = hit.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0.5f, 0.5f);
                hrt.anchorMax = new Vector2(0.5f, 0.5f);
                hrt.pivot = new Vector2(0.5f, 0.5f);
                hrt.sizeDelta = new Vector2(128f, 88f);
                Image himg = hit.GetComponent<Image>();
                himg.color = new Color(1f, 1f, 1f, 0.001f);
                himg.raycastTarget = true;
            }

            Text title = AddText(top.transform, "Title", ForgeUiText.RelicCodexTitle, _font, 26, TextAnchor.MiddleCenter, Parchment);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 0.5f);
            titleRt.anchorMax = new Vector2(0.5f, 0.5f);
            titleRt.anchoredPosition = Vector2.zero;
            titleRt.sizeDelta = new Vector2(360f, 40f);
            title.fontStyle = FontStyle.Bold;

            GameObject progressHost = CreateRect("ProgressHost", top.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(280f, 34f), new Vector2(1f, 0.5f));
            progressHost.AddComponent<Image>().color = new Color(0.18f, 0.15f, 0.12f, 1f);
            GameObject fillGo = CreateRect("Fill", progressHost.transform, new Vector2(0f, 0.14f), new Vector2(0.05f, 0.86f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            _progressFill = fillGo.AddComponent<Image>();
            _progressFill.color = Brass;
            _progressFill.raycastTarget = false;
            _progressText = AddText(progressHost.transform, "ProgressLabel", "已收集 0 / 81", _font, 14, TextAnchor.MiddleCenter, Parchment);
            Stretch(_progressText.rectTransform, 6f, 0f, -6f, 0f);

            // 9 Filter tabs
            GameObject filters = CreateRect("Filters", _root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), new Vector2(0f, 46f), new Vector2(0.5f, 1f));
            HorizontalLayoutGroup h = filters.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(14, 14, 5, 5);
            h.spacing = 6f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            _filterTabs.Clear();
            for (int i = 0; i < FilterLabels.Length; i++)
            {
                int idx = i;
                Button tab = CreateFilterTab(filters.transform, FilterLabels[i], _font);
                tab.onClick.AddListener(() =>
                {
                    _filterIndex = idx;
                    RebuildGrid();
                    RefreshFilterVisuals();
                    SelectFirstVisible();
                });
                _filterTabs.Add(tab);
            }

            // Left scrollable 3-column grid (62% width)
            GameObject leftPane = CreateRect("GridPane", _root.transform, new Vector2(0f, 0f), new Vector2(0.62f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            RectTransform leftRt = leftPane.GetComponent<RectTransform>();
            leftRt.offsetMin = new Vector2(14f, 14f);
            leftRt.offsetMax = new Vector2(-8f, -118f);
            leftPane.AddComponent<Image>().color = new Color(0.06f, 0.05f, 0.045f, 0.72f);

            GameObject viewport = CreateRect("Viewport", leftPane.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            viewport.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;

            GameObject content = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));
            _gridContent = content.GetComponent<RectTransform>();
            GridLayoutGroup grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(288f, 128f);
            grid.spacing = new Vector2(10f, 10f);
            grid.padding = new RectOffset(10, 10, 10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.UpperLeft;
            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = leftPane.AddComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = _gridContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 32f;
            scroll.movementType = ScrollRect.MovementType.Elastic;

            // Right interactive 3D preview & dossier panel (38% width)
            GameObject rightPane = CreateRect("DossierPane", _root.transform, new Vector2(0.62f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(1f, 0.5f));
            RectTransform rightRt = rightPane.GetComponent<RectTransform>();
            rightRt.offsetMin = new Vector2(8f, 14f);
            rightRt.offsetMax = new Vector2(-14f, -118f);
            rightPane.AddComponent<Image>().color = Iron;
            Outline rightOl = rightPane.AddComponent<Outline>();
            rightOl.effectColor = Brass;
            rightOl.effectDistance = new Vector2(1.5f, -1.5f);

            // 3D Live Preview stage
            GameObject previewHost = CreateRect("PreviewHost", rightPane.transform, new Vector2(0.05f, 0.54f), new Vector2(0.95f, 0.96f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            previewHost.AddComponent<Image>().color = new Color(0.07f, 0.06f, 0.055f, 1f);
            _previewRect = previewHost.GetComponent<RectTransform>();

            GameObject rawGo = CreateRect("PreviewRaw", previewHost.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            _previewImage = rawGo.AddComponent<RawImage>();
            _previewImage.raycastTarget = false;
            _previewImage.color = Color.white;

            GameObject dragLayer = CreateRect("DragLayer", previewHost.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dragImg = dragLayer.AddComponent<Image>();
            dragImg.color = new Color(0f, 0f, 0f, 0.01f);
            dragImg.raycastTarget = true;
            dragLayer.AddComponent<RelicDragForwarder>().Owner = this;

            Text dragHint = AddText(previewHost.transform, "DragHint", ForgeUiText.CodexDragHint, _font, 13, TextAnchor.LowerCenter, new Color(0.86f, 0.78f, 0.62f, 0.8f));
            Stretch(dragHint.rectTransform, 6f, 4f, -6f, -4f);

            // Dossier header + scrollable body
            _dossierTitle = AddText(rightPane.transform, "DossierTitle", "", _font, 21, TextAnchor.MiddleLeft, Parchment);
            RectTransform dtRt = _dossierTitle.rectTransform;
            dtRt.anchorMin = new Vector2(0.05f, 0.44f);
            dtRt.anchorMax = new Vector2(0.95f, 0.52f);
            dtRt.offsetMin = Vector2.zero;
            dtRt.offsetMax = Vector2.zero;
            _dossierTitle.supportRichText = true;
            _dossierTitle.fontStyle = FontStyle.Bold;
            _dossierTitle.resizeTextForBestFit = true;
            _dossierTitle.resizeTextMinSize = 15;
            _dossierTitle.resizeTextMaxSize = 22;

            GameObject div = CreateRect("Divider", rightPane.transform, new Vector2(0.05f, 0.432f), new Vector2(0.95f, 0.436f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            div.AddComponent<Image>().color = new Color(0.77f, 0.60f, 0.29f, 0.6f);

            _dossierBody = AddText(rightPane.transform, "DossierBody", "", _font, 15, TextAnchor.UpperLeft, Parchment);
            RectTransform dbRt = _dossierBody.rectTransform;
            dbRt.anchorMin = new Vector2(0.05f, 0.03f);
            dbRt.anchorMax = new Vector2(0.95f, 0.42f);
            dbRt.offsetMin = Vector2.zero;
            dbRt.offsetMax = Vector2.zero;
            _dossierBody.supportRichText = true;
            _dossierBody.lineSpacing = 1.28f;
            _dossierBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _dossierBody.verticalOverflow = VerticalWrapMode.Truncate;
            _dossierBody.resizeTextForBestFit = true;
            _dossierBody.resizeTextMinSize = 12;
            _dossierBody.resizeTextMaxSize = 16;

            _root.SetActive(false);
        }

        private void RebuildGrid()
        {
            if (_gridContent == null) return;
            int idx = 0;

            if (_filterIndex == 8)
            {
                // Ghost Merchant items
                if (ForgeData.GhostItems != null)
                {
                    for (int i = 0; i < ForgeData.GhostItems.Length; i++)
                    {
                        GhostItemDef g = ForgeData.GhostItems[i];
                        if (g == null) continue;
                        CardView cv = GetOrCreateCard(idx++);
                        BindGhostCard(cv, g);
                    }
                }
            }
            else if (ForgeData.Relics != null)
            {
                for (int i = 0; i < ForgeData.Relics.Length; i++)
                {
                    RelicDef r = ForgeData.Relics[i];
                    if (r == null || !MatchesFilter(r)) continue;
                    CardView cv = GetOrCreateCard(idx++);
                    BindRelicCard(cv, r);
                }
            }

            for (int i = idx; i < _cardPool.Count; i++)
            {
                if (_cardPool[i].Root != null) _cardPool[i].Root.SetActive(false);
            }
        }

        private bool MatchesFilter(RelicDef r)
        {
            switch (_filterIndex)
            {
                case 0: return true;
                case 1: return r.Rarity == RelicRarity.Common;
                case 2: return r.Rarity == RelicRarity.Rare;
                case 3: return r.Rarity == RelicRarity.Legendary;
                case 4: return r.Archetype == RelicArchetype.Deck;
                case 5: return r.Archetype == RelicArchetype.Shield;
                case 6: return r.Archetype == RelicArchetype.Frenzy;
                case 7: return r.Archetype == RelicArchetype.Damage;
                default: return true;
            }
        }

        private CardView GetOrCreateCard(int index)
        {
            if (index < _cardPool.Count)
            {
                CardView existing = _cardPool[index];
                existing.Root.SetActive(true);
                return existing;
            }

            GameObject go = new GameObject("RelicCard_" + index, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(_gridContent, false);
            Image bg = go.GetComponent<Image>();
            bg.color = CardFill;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0.42f, 0.36f, 0.28f, 0.85f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;

            Text badge = AddText(go.transform, "Rarity", "", _font, 12, TextAnchor.UpperLeft, CommonColor);
            badge.fontStyle = FontStyle.Bold;
            badge.verticalOverflow = VerticalWrapMode.Overflow;
            SetAnchored(badge.rectTransform, 0f, 1f, 0f, 1f, 10f, -8f, 266f, 20f);

            Text name = AddText(go.transform, "Name", "", _font, 16, TextAnchor.UpperLeft, Parchment);
            name.fontStyle = FontStyle.Bold;
            name.verticalOverflow = VerticalWrapMode.Overflow;
            SetAnchored(name.rectTransform, 0f, 1f, 0f, 1f, 10f, -31f, 266f, 26f);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 13;
            name.resizeTextMaxSize = 17;

            Text shortDesc = AddText(go.transform, "ShortDesc", "", _font, 12, TextAnchor.UpperLeft, new Color(0.86f, 0.82f, 0.75f, 0.92f));
            shortDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            shortDesc.verticalOverflow = VerticalWrapMode.Truncate;
            shortDesc.resizeTextForBestFit = true;
            shortDesc.resizeTextMinSize = 10;
            shortDesc.resizeTextMaxSize = 13;
            SetAnchored(shortDesc.rectTransform, 0f, 1f, 0f, 1f, 10f, -60f, 266f, 38f);

            Text footer = AddText(go.transform, "Footer", "", _font, 12, TextAnchor.LowerLeft, Brass);
            footer.supportRichText = true;
            footer.verticalOverflow = VerticalWrapMode.Truncate;
            footer.resizeTextForBestFit = true;
            footer.resizeTextMinSize = 10;
            footer.resizeTextMaxSize = 12;
            SetAnchored(footer.rectTransform, 0f, 0f, 0f, 0f, 10f, 7f, 266f, 22f);

            var cv = new CardView
            {
                Root = go,
                Bg = bg,
                Outline = ol,
                Btn = btn,
                RarityBadge = badge,
                Name = name,
                ShortDesc = shortDesc,
                Footer = footer
            };
            btn.onClick.AddListener(() => SelectCard(cv.BoundId, cv.IsGhost));
            _cardPool.Add(cv);
            return cv;
        }

        private void BindRelicCard(CardView cv, RelicDef r)
        {
            cv.BoundId = r.Id;
            cv.IsGhost = false;
            bool discovered = IsDiscovered(r.Id);
            Color rc = GetRarityColor(r.Rarity);
            cv.RarityBadge.text = GetRarityLabel(r.Rarity) + " · " + GetArchetypeLabel(r.Archetype);
            cv.RarityBadge.color = rc;
            cv.RarityBadge.rectTransform.sizeDelta = new Vector2(266f, 20f);
            cv.Name.text = r.Name;
            cv.ShortDesc.text = string.IsNullOrEmpty(r.ShortDesc) ? r.Description : r.ShortDesc;
            string cost = r.CostSwords > 0 ? $"{r.CostSwords} 剑币" : "融合获得";
            string state = discovered ? "<color=#6be699>已收集</color>" : "<color=#94908a>未收集</color>";
            cv.Footer.text = $"{cost}  ·  第{r.UnlockDay}天起  ·  {state}";
            bool selected = !_selectedIsGhost && _selectedId == r.Id;
            cv.Outline.effectColor = selected ? Brass : new Color(rc.r, rc.g, rc.b, discovered ? 0.65f : 0.30f);
            cv.Bg.color = selected ? new Color(0.20f, 0.16f, 0.11f, 0.98f) : CardFill;
        }

        private void BindGhostCard(CardView cv, GhostItemDef g)
        {
            cv.BoundId = g.Id;
            cv.IsGhost = true;
            cv.RarityBadge.text = "幽灵商品 · 仅收金币";
            cv.RarityBadge.color = GhostColor;
            cv.RarityBadge.rectTransform.sizeDelta = new Vector2(266f, 20f);
            cv.Name.text = g.Name;
            cv.ShortDesc.text = g.Description;
            cv.Footer.text = $"第{g.UnlockDay}天起每3日到访 · 基础库存 {g.BaseStock}";
            bool selected = _selectedIsGhost && _selectedId == g.Id;
            cv.Outline.effectColor = selected ? GhostColor : new Color(GhostColor.r, GhostColor.g, GhostColor.b, 0.45f);
            cv.Bg.color = selected ? new Color(0.09f, 0.15f, 0.20f, 0.98f) : new Color(0.08f, 0.11f, 0.14f, 0.95f);
        }

        private void SelectFirstVisible()
        {
            for (int i = 0; i < _cardPool.Count; i++)
            {
                if (_cardPool[i].Root != null && _cardPool[i].Root.activeSelf)
                {
                    SelectCard(_cardPool[i].BoundId, _cardPool[i].IsGhost);
                    return;
                }
            }
        }

        private void SelectCard(string id, bool isGhost)
        {
            if (string.IsNullOrEmpty(id)) return;
            _selectedId = id;
            _selectedIsGhost = isGhost;

            // Update card highlight borders without rebuilding whole grid
            for (int i = 0; i < _cardPool.Count; i++)
            {
                CardView cv = _cardPool[i];
                if (cv.Root == null || !cv.Root.activeSelf) continue;
                bool sel = cv.IsGhost == isGhost && cv.BoundId == id;
                if (cv.IsGhost)
                {
                    cv.Outline.effectColor = sel ? GhostColor : new Color(GhostColor.r, GhostColor.g, GhostColor.b, 0.45f);
                    cv.Bg.color = sel ? new Color(0.09f, 0.15f, 0.20f, 0.98f) : new Color(0.08f, 0.11f, 0.14f, 0.95f);
                }
                else
                {
                    RelicDef r = ForgeData.GetRelic(cv.BoundId);
                    Color rc = r != null ? GetRarityColor(r.Rarity) : Brass;
                    bool disc = IsDiscovered(cv.BoundId);
                    cv.Outline.effectColor = sel ? Brass : new Color(rc.r, rc.g, rc.b, disc ? 0.65f : 0.30f);
                    cv.Bg.color = sel ? new Color(0.20f, 0.16f, 0.11f, 0.98f) : CardFill;
                }
            }

            RelicPreviewRig rig = RelicPreviewRig.EnsureInstance();
            if (rig != null)
            {
                if (isGhost) rig.ShowGhostItemLive(id);
                else rig.ShowRelicLive(id);
                if (_previewImage != null) _previewImage.texture = rig.GetLivePreviewTexture();
            }

            if (isGhost)
            {
                GhostItemDef g = ForgeData.GetGhostItem(id);
                if (g == null) return;
                _dossierTitle.text = $"<color=#73dcff>【幽灵商品】</color> {g.Name}";
                _dossierBody.text =
                    $"<color=#c4994a>来源：</color>东墙幽灵商人（第 {g.UnlockDay} 天起每 3 日现身，仅收金币）\n" +
                    $"<color=#c4994a>库存：</color>每次来访基础库存 {g.BaseStock} 件\n\n" +
                    $"<color=#c4994a>完整效果：</color>\n{g.Description}\n\n" +
                    $"<color=#c4994a>说明提示：</color>\n{BuildGhostTip(g)}";
            }
            else
            {
                RelicDef r = ForgeData.GetRelic(id);
                if (r == null) return;
                string rHex = ColorUtility.ToHtmlStringRGB(GetRarityColor(r.Rarity));
                string discTag = IsDiscovered(r.Id) ? "<color=#6be699>已收集</color>" : "<color=#94908a>未收集</color>";
                _dossierTitle.text = $"<color=#{rHex}>【{GetRarityLabel(r.Rarity)}】</color> {r.Name}  {discTag}";
                _dossierBody.text =
                    $"<color=#c4994a>流派定位：</color>{GetArchetypeLabel(r.Archetype)}\n" +
                    $"<color=#c4994a>获取条件：</color>{BuildUnlockText(r)}\n\n" +
                    $"<color=#c4994a>完整效果：</color>\n{r.Description}\n\n" +
                    $"<color=#c4994a>机制说明：</color>\n{BuildMechanicTip(r)}";
            }
        }

        private static string BuildUnlockText(RelicDef r)
        {
            switch (r.UnlockKind)
            {
                case RelicUnlockKind.Fusion:
                    return "双遗物融合：同时持有「折断的圣剑」+「黎明之鞘」自动合成";
                case RelicUnlockKind.Masterwork:
                    return $"售卖机 {r.CostSwords} 剑币（第 {r.UnlockDay} 天起）· 需达成名剑强化解锁";
                case RelicUnlockKind.Achievement:
                    return $"售卖机 {r.CostSwords} 剑币（第 {r.UnlockDay} 天起）· 需达成局内成就解锁";
                default:
                    return $"遗物售卖机 {r.CostSwords} 剑币 · 第 {r.UnlockDay} 天起出现";
            }
        }

        private static string BuildMechanicTip(RelicDef r)
        {
            string desc = r.Description ?? string.Empty;
            var tips = new List<string>(2);
            if (desc.Contains("票"))
                tips.Add("“票”= 抽签牌库权重。非破坏基础比例为 3伤 : 5维 : 11成 : 2大成（共 21 票）。");
            if (desc.Contains("入神"))
                tips.Add("入神槽满 10 格后触发 4 秒免碎高速锻造，结束时会自动停锤防敲过头。");
            if (desc.Contains("碎裂") || desc.Contains("破坏"))
                tips.Add("保底类遗物会在破坏判定生效时自动触发保护，避免高强化剑直接归零。");
            if (r.Id == "ownerless_crystal_ball")
                tips.Add("将剑放上铁砧后，可在右下角快捷栏点击主动揭示下一锤结果。");
            if (r.Id == "two_faced_altar")
                tips.Add("靠近铁砧或贡台时可主动丢弃以强制触发当日展示结果（破坏/大成功每日交替）。");
            if (r.Id == "broken_holy_sword" || r.Id == "dawn_scabbard")
                tips.Add("同时持有另一件圣剑组件时会自动融合为传说遗物「重获黎明的圣剑」。");
            if (tips.Count == 0)
                tips.Add("可搭配同流派遗物叠加强化与纳贡收益。面向遗物架或售卖机准星即可查看完整说明。");
            return string.Join("\n", tips);
        }

        private static string BuildGhostTip(GhostItemDef g)
        {
            if (g.Id.StartsWith("ticket_"))
                return "签牌不占遗物槽位，本局永久改变基础抽签权重。每次商人来访最多购买 1 张签牌。";
            if (g.Id == "dragon_scale")
                return "遇到高风险强化时提前使用，下一次敲击必定免除破坏。";
            if (g.Id == "regret_clock")
                return "在铁砧锻打界面可随时回溯上一锤结果，连碎剑都能挽回！";
            if (g.Id == "credit_stand")
                return "第 18 天起独占额外展位，购入后遗物架右侧会扩展出第 9 个遗物槽。";
            return "面向东墙幽灵商人周围的悬浮商品，瞄准即可直接用金币购买。";
        }

        private void RefreshFilterVisuals()
        {
            for (int i = 0; i < _filterTabs.Count; i++)
            {
                Image img = _filterTabs[i].GetComponent<Image>();
                Outline ol = _filterTabs[i].GetComponent<Outline>();
                bool active = i == _filterIndex;
                if (img != null) img.color = active ? new Color(0.55f, 0.39f, 0.16f, 0.96f) : Iron;
                if (ol != null) ol.effectColor = active ? Brass : new Color(0.35f, 0.30f, 0.24f, 0.7f);
            }
        }

        private static Color GetRarityColor(RelicRarity r)
        {
            switch (r)
            {
                case RelicRarity.Legendary: return LegendColor;
                case RelicRarity.Rare: return RareColor;
                default: return CommonColor;
            }
        }

        private static string GetRarityLabel(RelicRarity r)
        {
            switch (r)
            {
                case RelicRarity.Legendary: return "传说";
                case RelicRarity.Rare: return "稀有";
                default: return "普通";
            }
        }

        private static string GetArchetypeLabel(RelicArchetype a)
        {
            switch (a)
            {
                case RelicArchetype.Deck: return "概率牌库";
                case RelicArchetype.Shield: return "护盾保底";
                case RelicArchetype.Frenzy: return "入神狂热";
                case RelicArchetype.Damage: return "损伤反制";
                case RelicArchetype.Duplicate: return "复制特化";
                default: return "特殊辅助";
            }
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static void SetAnchored(RectTransform rt, float axMin, float ayMin, float axMax, float ayMax, float px, float py, float w, float h)
        {
            rt.anchorMin = new Vector2(axMin, ayMin);
            rt.anchorMax = new Vector2(axMax, ayMax);
            rt.pivot = new Vector2(axMin, ayMin);
            rt.anchoredPosition = new Vector2(px, py);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(r, t);
        }

        private static Text AddText(Transform parent, string name, string content, Font font, int size, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static Button CreateStyledButton(Transform parent, string name, string label, Font font,
            Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color bgCol, Color borderCol)
        {
            GameObject go = CreateRect(name, parent, aMin, aMax, pos, size, new Vector2(0.5f, 0.5f));
            Image bg = go.AddComponent<Image>();
            bg.color = bgCol;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = borderCol;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            Text txt = AddText(go.transform, "Label", label, font, 18, TextAnchor.MiddleCenter, Parchment);
            Stretch(txt.rectTransform, 4f, 0f, -4f, 0f);
            return btn;
        }

        private static Button CreateFilterTab(Transform parent, string label, Font font)
        {
            GameObject go = new GameObject("Tab_" + label, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(parent, false);
            Image bg = go.GetComponent<Image>();
            bg.color = Iron;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = Brass;
            ol.effectDistance = new Vector2(1f, -1f);
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            Text txt = AddText(go.transform, "Label", label, font, 14, TextAnchor.MiddleCenter, Parchment);
            Stretch(txt.rectTransform, 2f, 0f, -2f, 0f);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 11;
            txt.resizeTextMaxSize = 15;
            return btn;
        }

        private sealed class RelicDragForwarder : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
        {
            public RelicCodexOverlay Owner;

            public void OnBeginDrag(PointerEventData eventData)
            {
                if (Owner == null) return;
                Owner._isDraggingPreview = true;
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (Owner == null || eventData == null) return;
                Owner._isDraggingPreview = true;
                RelicPreviewRig rig = RelicPreviewRig.EnsureInstance();
                if (rig != null)
                {
                    rig.RotateLivePreview(-eventData.delta.x * 0.55f);
                }
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                if (Owner == null) return;
                Owner._isDraggingPreview = false;
                Owner._autoRotateResumeAt = Time.unscaledTime + 1.25f;
            }
        }
    }
}
