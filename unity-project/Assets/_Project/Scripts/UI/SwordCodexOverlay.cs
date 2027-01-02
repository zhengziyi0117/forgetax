using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ForgeTax.Core;

namespace ForgeTax.UI
{
    /// <summary>
    /// 78-sword codex: 4-column grid + 3D turntable preview via Track A callbacks.
    /// Font-safe — lock/icons built from Image rectangles only.
    /// </summary>
    public sealed class SwordCodexOverlay : MonoBehaviour, IDragHandler
    {
        private static readonly Color PanelBg = new Color(0.078f, 0.067f, 0.059f, 0.96f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        private static readonly Color Iron = new Color(0.12f, 0.10f, 0.09f, 0.95f);
        private static readonly Color LockedFill = new Color(0.10f, 0.09f, 0.08f, 0.92f);

        private static readonly string[] FilterLabels =
        {
            "全部", "基础/分流", "城塞/圣光", "锯刃/龙牙", "符文/分岔", "商人系"
        };

        public static SwordCodexOverlay Instance { get; private set; }

        private GameObject _root;
        private Text _progressText;
        private Image _progressFill;
        private RectTransform _gridContent;
        private RawImage _previewImage;
        private Text _dossierTitle;
        private Text _dossierBody;
        private sealed class CardView
        {
            public GameObject Root;
            public Image Bg;
            public Outline Outline;
            public Button Btn;
            public Text Name;
            public Text Badge;
            public Text Value;
            public Text Hint;
            public GameObject LockIcon;
            public string BoundFormId;
        }

        private readonly List<Button> _filterTabs = new List<Button>();
        private readonly List<CardView> _cardPool = new List<CardView>(80);
        private int _filterIndex;
        private string _selectedFormId;
        private Font _font;

        private Func<SwordFormDef[]> _getAllForms;
        private Func<string, (bool unlocked, int bestLv, long bestVal, int count)> _getRecord;
        private Action<string, bool> _showPreviewForm;
        private Action<Vector2> _dragPreview;
        private Action _hidePreview;
        private Func<Texture> _getPreviewTexture;

        public Action OnClosed;
        public bool IsOpen => _root != null && _root.activeSelf;

        public static SwordCodexOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            SwordCodexOverlay overlay = Instance != null ? Instance : hud.GetComponent<SwordCodexOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<SwordCodexOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void BindCallbacks(
            Func<SwordFormDef[]> getAllForms,
            Func<string, (bool unlocked, int bestLv, long bestVal, int count)> getRecord,
            Action<string, bool> showPreviewForm,
            Action<Vector2> dragPreview,
            Action hidePreview,
            Func<Texture> getPreviewTexture)
        {
            _getAllForms = getAllForms;
            _getRecord = getRecord;
            _showPreviewForm = showPreviewForm;
            _dragPreview = dragPreview;
            _hidePreview = hidePreview;
            _getPreviewTexture = getPreviewTexture;
        }

        public void Show(int unlocked, int total)
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_root == null) return;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            SetProgress(unlocked, total);
            RebuildGrid();
            if (_cardPool.Count > 0)
                SelectFirstVisible();
            else
                ClearDossier();
        }

        public void Hide()
        {
            _hidePreview?.Invoke();
            if (_root != null) _root.SetActive(false);
            OnClosed?.Invoke();
        }

        public void RefreshProgress(int unlocked, int total)
        {
            SetProgress(unlocked, total);
            if (IsOpen) RebuildGrid();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData == null) return;
            _dragPreview?.Invoke(eventData.delta);
        }

        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen || _previewImage == null || _previewImage.texture != null) return;
            Texture tex = _getPreviewTexture?.Invoke();
            if (tex != null) _previewImage.texture = tex;
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            Transform parent = hud != null ? hud.transform : transform;
            _font = ForgeFontProvider.GetFont();

            _root = CreateRect("SwordCodexOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image rootBg = _root.AddComponent<Image>();
            rootBg.color = PanelBg;
            rootBg.raycastTarget = true;

            // Top bar
            GameObject top = CreateRect("TopBar", _root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, 64f), new Vector2(0.5f, 1f));
            Image topBg = top.AddComponent<Image>();
            topBg.color = Iron;
            topBg.raycastTarget = false;

            Button back = CreateStyledButton(top.transform, "BackBtn", ForgeUiText.CodexBack, _font, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(120f, 42f), Iron, Brass);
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

            Text title = AddText(top.transform, "Title", ForgeUiText.CodexTitle, _font, 26, TextAnchor.MiddleCenter, Parchment);
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 0.5f);
            titleRt.anchorMax = new Vector2(0.5f, 0.5f);
            titleRt.anchoredPosition = Vector2.zero;
            titleRt.sizeDelta = new Vector2(280f, 40f);

            GameObject progressHost = CreateRect("ProgressHost", top.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-210f, 0f), new Vector2(320f, 36f), new Vector2(1f, 0.5f));
            Image track = progressHost.AddComponent<Image>();
            track.color = new Color(0.18f, 0.15f, 0.12f, 1f);
            GameObject fillGo = CreateRect("Fill", progressHost.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0.15f);
            fillRt.anchorMax = new Vector2(0f, 0.85f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.sizeDelta = new Vector2(40f, 0f);
            _progressFill = fillGo.AddComponent<Image>();
            _progressFill.color = Brass;
            _progressFill.raycastTarget = false;
            _progressText = AddText(progressHost.transform, "ProgressLabel", "已收集 0 / 78 (0%)", _font, 15, TextAnchor.MiddleCenter, Parchment);

            // Filter tabs
            GameObject filters = CreateRect("Filters", _root.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), new Vector2(0f, 44f), new Vector2(0.5f, 1f));
            HorizontalLayoutGroup h = filters.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(16, 16, 4, 4);
            h.spacing = 8f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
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
            RefreshFilterVisuals();

            // Left grid 58%
            GameObject left = CreateRect("LeftGrid", _root.transform, new Vector2(0f, 0f), new Vector2(0.58f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            RectTransform leftRt = left.GetComponent<RectTransform>();
            leftRt.offsetMin = new Vector2(12f, 12f);
            leftRt.offsetMax = new Vector2(-6f, -116f);

            ScrollRect scroll = left.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            left.AddComponent<RectMask2D>();

            GameObject content = CreateRect("Content", left.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 0f), new Vector2(0.5f, 1f));
            _gridContent = content.GetComponent<RectTransform>();
            GridLayoutGroup grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(168f, 110f);
            grid.spacing = new Vector2(10f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.childAlignment = TextAnchor.UpperLeft;
            ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = _gridContent;
            scroll.viewport = leftRt;

            // Right 42%
            GameObject right = CreateRect("RightPane", _root.transform, new Vector2(0.58f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(1f, 0.5f));
            RectTransform rightRt = right.GetComponent<RectTransform>();
            rightRt.offsetMin = new Vector2(6f, 12f);
            rightRt.offsetMax = new Vector2(-16f, -116f);

            GameObject previewHost = CreateRect("PreviewHost", right.transform, new Vector2(0f, 0.38f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));
            Image previewBg = previewHost.AddComponent<Image>();
            previewBg.color = new Color(0.05f, 0.04f, 0.035f, 1f);
            Outline previewOutline = previewHost.AddComponent<Outline>();
            previewOutline.effectColor = Brass;
            previewOutline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject rawGo = CreateRect("PreviewRaw", previewHost.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform rawRt = rawGo.GetComponent<RectTransform>();
            rawRt.offsetMin = new Vector2(10f, 28f);
            rawRt.offsetMax = new Vector2(-10f, -10f);
            _previewImage = rawGo.AddComponent<RawImage>();
            _previewImage.color = Color.white;
            _previewImage.raycastTarget = false;

            GameObject dragLayer = CreateRect("DragLayer", previewHost.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dragImg = dragLayer.AddComponent<Image>();
            dragImg.color = new Color(0f, 0f, 0f, 0.01f);
            dragImg.raycastTarget = true;
            dragLayer.AddComponent<CodexDragForwarder>().Owner = this;

            Text dragHint = AddText(previewHost.transform, "DragHint", ForgeUiText.CodexDragHint, _font, 14, TextAnchor.LowerCenter, new Color(0.78f, 0.70f, 0.55f, 0.85f));
            RectTransform hintRt = dragHint.rectTransform;
            hintRt.anchorMin = new Vector2(0f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(0.5f, 0f);
            hintRt.anchoredPosition = new Vector2(0f, 4f);
            hintRt.sizeDelta = new Vector2(0f, 24f);

            GameObject dossier = CreateRect("Dossier", right.transform, new Vector2(0f, 0f), new Vector2(1f, 0.38f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
            Image dossierBg = dossier.AddComponent<Image>();
            dossierBg.color = Iron;
            Outline dossierOutline = dossier.AddComponent<Outline>();
            dossierOutline.effectColor = Brass;
            dossierOutline.effectDistance = new Vector2(1.5f, -1.5f);

            _dossierTitle = AddText(dossier.transform, "DossierTitle", "", _font, 24, TextAnchor.UpperLeft, Parchment);
            RectTransform dtRt = _dossierTitle.rectTransform;
            dtRt.anchorMin = new Vector2(0f, 1f);
            dtRt.anchorMax = new Vector2(1f, 1f);
            dtRt.pivot = new Vector2(0.5f, 1f);
            dtRt.anchoredPosition = new Vector2(0f, -10f);
            dtRt.sizeDelta = new Vector2(-24f, 36f);

            _dossierBody = AddText(dossier.transform, "DossierBody", "", _font, 16, TextAnchor.UpperLeft, new Color(0.90f, 0.84f, 0.72f, 1f));
            RectTransform dbRt = _dossierBody.rectTransform;
            dbRt.anchorMin = new Vector2(0f, 0f);
            dbRt.anchorMax = new Vector2(1f, 1f);
            dbRt.offsetMin = new Vector2(14f, 12f);
            dbRt.offsetMax = new Vector2(-14f, -48f);
            _dossierBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _dossierBody.verticalOverflow = VerticalWrapMode.Truncate;
            _dossierBody.resizeTextForBestFit = true;
            _dossierBody.resizeTextMinSize = 13;
            _dossierBody.resizeTextMaxSize = 18;

            _root.SetActive(false);
        }

        private void SetProgress(int unlocked, int total)
        {
            total = Mathf.Max(1, total);
            unlocked = Mathf.Clamp(unlocked, 0, total);
            float pct = unlocked * 100f / total;
            if (_progressText != null)
                _progressText.text = $"已收集 {unlocked} / {total} ({pct:0}%)";
            if (_progressFill != null)
            {
                RectTransform rt = _progressFill.rectTransform;
                float ratio = unlocked / (float)total;
                rt.anchorMin = new Vector2(0f, 0.15f);
                rt.anchorMax = new Vector2(ratio, 0.85f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        private void RebuildGrid()
        {
            SwordFormDef[] forms = _getAllForms != null ? _getAllForms() : SwordForms.All;
            if (forms == null) forms = Array.Empty<SwordFormDef>();

            for (int i = 0; i < _cardPool.Count; i++)
            {
                if (_cardPool[i] != null && _cardPool[i].Root != null) _cardPool[i].Root.SetActive(false);
            }

            int cardIndex = 0;
            for (int i = 0; i < forms.Length; i++)
            {
                SwordFormDef form = forms[i];
                if (form == null || !PassesFilter(form)) continue;
                CardView view = EnsureCard(cardIndex++);
                BindCard(view, form);
                view.Root.SetActive(true);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_gridContent);
        }

        private bool PassesFilter(SwordFormDef form)
        {
            switch (_filterIndex)
            {
                case 1: return form.Family == SwordFamily.Basic
                    || form.Family == SwordFamily.LaneCitadelHoly
                    || form.Family == SwordFamily.LaneSawDragon
                    || form.Family == SwordFamily.LaneRuneSplit;
                case 2: return form.Family == SwordFamily.Citadel || form.Family == SwordFamily.Holy;
                case 3: return form.Family == SwordFamily.Sawblade || form.Family == SwordFamily.Dragonfang;
                case 4: return form.Family == SwordFamily.Runeblade || form.Family == SwordFamily.Splitblade;
                case 5: return form.Source == SwordSource.Merchant
                    || form.Family == SwordFamily.WorldTree
                    || form.Family == SwordFamily.Fishblade
                    || form.Family == SwordFamily.Funerary;
                default: return true;
            }
        }

        private CardView EnsureCard(int index)
        {
            while (_cardPool.Count <= index)
            {
                GameObject card = CreateRect("CodexCard_" + _cardPool.Count, _gridContent, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(168f, 110f), new Vector2(0.5f, 0.5f));
                Image bg = card.AddComponent<Image>();
                bg.color = Iron;
                Outline outline = card.AddComponent<Outline>();
                outline.effectColor = Brass;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
                Button btn = card.AddComponent<Button>();
                btn.targetGraphic = bg;
                card.AddComponent<ButtonPressFeedback>().pressedScale = 0.96f;

                Text name = AddText(card.transform, "Name", "", _font, 16, TextAnchor.UpperLeft, Parchment);
                RectTransform nrt = name.rectTransform;
                // U-14: Add a forged mini sword emblem on the left of unlocked cards so cards are not pure-text boxes
                GameObject emblem = CreateRect("SwordEmblem", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 2f), new Vector2(22f, 54f), new Vector2(0.5f, 0.5f));
                GameObject blade = CreateRect("Blade", emblem.transform, new Vector2(0.5f, 0.34f), new Vector2(0.5f, 0.96f), Vector2.zero, new Vector2(5f, 0f), new Vector2(0.5f, 0.5f));
                Image bladeImg = blade.AddComponent<Image>();
                bladeImg.color = new Color(0.84f, 0.80f, 0.72f, 0.90f);
                bladeImg.raycastTarget = false;
                GameObject guard = CreateRect("Guard", emblem.transform, new Vector2(0.5f, 0.30f), new Vector2(0.5f, 0.30f), Vector2.zero, new Vector2(18f, 4f), new Vector2(0.5f, 0.5f));
                Image guardImg = guard.AddComponent<Image>();
                guardImg.color = Brass;
                guardImg.raycastTarget = false;
                GameObject hilt = CreateRect("Hilt", emblem.transform, new Vector2(0.5f, 0.06f), new Vector2(0.5f, 0.28f), Vector2.zero, new Vector2(4f, 0f), new Vector2(0.5f, 0.5f));
                Image hiltImg = hilt.AddComponent<Image>();
                hiltImg.color = new Color(0.52f, 0.32f, 0.18f, 0.95f);
                hiltImg.raycastTarget = false;

                nrt.anchorMin = new Vector2(0f, 0.40f);
                nrt.anchorMax = new Vector2(0.76f, 0.96f);
                nrt.offsetMin = new Vector2(34f, 0f);
                nrt.offsetMax = new Vector2(-4f, -4f);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.verticalOverflow = VerticalWrapMode.Truncate;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 13;
                name.resizeTextMaxSize = 17;

                Text badge = AddText(card.transform, "Badge", "", _font, 14, TextAnchor.UpperRight, Brass);
                RectTransform brt = badge.rectTransform;
                brt.anchorMin = new Vector2(0.72f, 0.62f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.offsetMin = Vector2.zero;
                brt.offsetMax = new Vector2(-8f, -8f);

                Text value = AddText(card.transform, "Value", "", _font, 13, TextAnchor.LowerLeft, new Color(0.88f, 0.80f, 0.62f, 1f));
                RectTransform vrt = value.rectTransform;
                vrt.anchorMin = new Vector2(0f, 0f);
                vrt.anchorMax = new Vector2(1f, 0.38f);
                vrt.offsetMin = new Vector2(34f, 6f);
                vrt.offsetMax = new Vector2(-8f, 0f);

                Text hint = AddText(card.transform, "Hint", "", _font, 12, TextAnchor.LowerCenter, new Color(0.70f, 0.65f, 0.55f, 1f));
                RectTransform hrt = hint.rectTransform;
                hrt.anchorMin = new Vector2(0f, 0f);
                hrt.anchorMax = new Vector2(1f, 0.42f);
                hrt.offsetMin = new Vector2(8f, 6f);
                hrt.offsetMax = new Vector2(-8f, 0f);

                GameObject lockIcon = BuildLockIcon(card.transform);

                var view = new CardView
                {
                    Root = card,
                    Bg = bg,
                    Outline = outline,
                    Btn = btn,
                    Name = name,
                    Badge = badge,
                    Value = value,
                    Hint = hint,
                    LockIcon = lockIcon
                };
                btn.onClick.AddListener(() =>
                {
                    if (!string.IsNullOrEmpty(view.BoundFormId)) SelectForm(view.BoundFormId);
                });

                _cardPool.Add(view);
            }
            return _cardPool[index];
        }

        private void BindCard(CardView view, SwordFormDef form)
        {
            (bool unlocked, int bestLv, long bestVal, int count) record = _getRecord != null ? _getRecord(form.Id) : (false, 0, 0L, 0);
            bool unlocked = record.unlocked;
            view.BoundFormId = form.Id;

            bool selected = view.BoundFormId == _selectedFormId;
            if (view.Bg != null) view.Bg.color = selected ? new Color(0.24f, 0.19f, 0.13f, 0.98f) : (unlocked ? new Color(0.16f, 0.13f, 0.10f, 0.96f) : LockedFill);
            if (view.Outline != null) view.Outline.effectColor = selected ? new Color(1.0f, 0.82f, 0.36f, 1f) : (unlocked ? Brass : new Color(0.35f, 0.30f, 0.24f, 0.8f));
            if (view.Name != null) view.Name.text = unlocked ? form.NameZh : "???";
            if (view.Badge != null) view.Badge.text = unlocked && record.bestLv > 0 ? $"+{record.bestLv}" : "";
            if (view.Value != null) view.Value.text = unlocked ? $"{ForgeUiText.FormatGoldCompact(record.bestVal)} G" : "";
            if (view.Hint != null) view.Hint.text = unlocked ? "" : UnlockHint(form);
            if (view.LockIcon != null) view.LockIcon.SetActive(!unlocked);
            Transform embTf = view.Root != null ? view.Root.transform.Find("SwordEmblem") : null;
            if (embTf != null) embTf.gameObject.SetActive(unlocked);
        }

        private void SelectFirstVisible()
        {
            for (int i = 0; i < _cardPool.Count; i++)
            {
                if (_cardPool[i] != null && _cardPool[i].Root != null && _cardPool[i].Root.activeSelf)
                {
                    if (!string.IsNullOrEmpty(_cardPool[i].BoundFormId))
                    {
                        SelectForm(_cardPool[i].BoundFormId);
                    }
                    return;
                }
            }
        }

        private void SelectForm(string formId)
        {
            _selectedFormId = formId;
            for (int i = 0; i < _cardPool.Count; i++)
            {
                CardView cv = _cardPool[i];
                if (cv == null || cv.Root == null || !cv.Root.activeSelf) continue;
                bool sel = cv.BoundFormId == _selectedFormId;
                var rec = _getRecord != null && !string.IsNullOrEmpty(cv.BoundFormId) ? _getRecord(cv.BoundFormId) : (unlocked: false, bestLv: 0, bestVal: 0L, count: 0);
                if (cv.Bg != null) cv.Bg.color = sel ? new Color(0.24f, 0.19f, 0.13f, 0.98f) : (rec.unlocked ? new Color(0.16f, 0.13f, 0.10f, 0.96f) : LockedFill);
                if (cv.Outline != null) cv.Outline.effectColor = sel ? new Color(1.0f, 0.82f, 0.36f, 1f) : (rec.unlocked ? Brass : new Color(0.35f, 0.30f, 0.24f, 0.8f));
            }
            SwordFormDef form = SwordForms.Get(formId);
            (bool unlocked, int bestLv, long bestVal, int count) record = _getRecord != null ? _getRecord(formId) : (false, 0, 0L, 0);
            bool unlocked = record.unlocked;

            if (_dossierTitle != null)
                _dossierTitle.text = unlocked && form != null ? form.NameZh : "???";

            if (_dossierBody != null)
            {
                if (form == null)
                {
                    _dossierBody.text = "";
                }
                else if (!unlocked)
                {
                    _dossierBody.text =
                        $"{FamilyLabel(form.Family)} · {SourceLabel(form.Source)}\n未解锁\n{UnlockHint(form)}";
                }
                else
                {
                    _dossierBody.text =
                        $"{FamilyLabel(form.Family)} · {SourceLabel(form.Source)}\n已解锁\n峰值等级 +{record.bestLv}\n峰值价值 {ForgeUiText.FormatGoldCompact(record.bestVal)} G\n锻造/目击 {record.count} 次\n形态区间 +{form.GradeMin}~+{form.GradeMax}";
                }
            }

            _showPreviewForm?.Invoke(formId, unlocked);
            Texture tex = _getPreviewTexture?.Invoke();
            if (_previewImage != null)
            {
                _previewImage.texture = tex;
                _previewImage.color = unlocked ? Color.white : new Color(0.35f, 0.35f, 0.35f, 0.85f);
            }
        }

        private void ClearDossier()
        {
            if (_dossierTitle != null) _dossierTitle.text = "";
            if (_dossierBody != null) _dossierBody.text = "选择一把剑查看详情";
            _hidePreview?.Invoke();
        }

        private static string UnlockHint(SwordFormDef form)
        {
            if (form == null) return "";
            if (form.Source == SwordSource.Merchant) return "商人限定";
            if (form.Source == SwordSource.Dragon) return "巨龙发放";
            if (form.Source == SwordSource.Chrysalis) return "蛹孵化";
            if (form.GradeMin <= 2 && form.Family == SwordFamily.Basic) return "铁匠起始";
            if (form.GradeMin >= 15) return $"+{form.GradeMin} 进化";
            if (form.GradeMin >= 9) return $"+{form.GradeMin} 分流";
            return $"+{form.GradeMin} 锻造";
        }

        private static string FamilyLabel(SwordFamily family)
        {
            switch (family)
            {
                case SwordFamily.Basic: return "基础";
                case SwordFamily.LaneCitadelHoly: return "城塞/圣光分流";
                case SwordFamily.LaneSawDragon: return "锯刃/龙牙分流";
                case SwordFamily.LaneRuneSplit: return "符文/分岔分流";
                case SwordFamily.Citadel: return "城塞";
                case SwordFamily.Holy: return "圣光";
                case SwordFamily.Sawblade: return "锯刃";
                case SwordFamily.Dragonfang: return "龙牙";
                case SwordFamily.Runeblade: return "符文";
                case SwordFamily.Splitblade: return "分岔";
                case SwordFamily.WorldTree: return "世界树";
                case SwordFamily.Fishblade: return "鱼刃";
                case SwordFamily.Funerary: return "葬仪";
                default: return family.ToString();
            }
        }

        private static string SourceLabel(SwordSource source)
        {
            switch (source)
            {
                case SwordSource.Delivered: return "晨间供货";
                case SwordSource.Merchant: return "幽灵商人";
                case SwordSource.Dragon: return "巨龙";
                case SwordSource.Chrysalis: return "蛹";
                default: return source.ToString();
            }
        }

        private void RefreshFilterVisuals()
        {
            for (int i = 0; i < _filterTabs.Count; i++)
            {
                Button tab = _filterTabs[i];
                if (tab == null) continue;
                Image img = tab.GetComponent<Image>();
                if (img != null)
                    img.color = i == _filterIndex ? new Color(0.55f, 0.38f, 0.14f, 0.95f) : Iron;
            }
        }

        private static GameObject BuildLockIcon(Transform parent)
        {
            GameObject root = CreateRect("LockIcon", parent, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(28f, 32f), new Vector2(0.5f, 0.5f));
            GameObject body = CreateRect("Body", root.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(20f, 14f), new Vector2(0.5f, 0f));
            Image bodyImg = body.AddComponent<Image>();
            bodyImg.color = new Color(0.55f, 0.50f, 0.40f, 0.9f);
            bodyImg.raycastTarget = false;
            GameObject shackle = CreateRect("Shackle", root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(14f, 12f), new Vector2(0.5f, 1f));
            Image shackleImg = shackle.AddComponent<Image>();
            shackleImg.color = new Color(0.55f, 0.50f, 0.40f, 0.9f);
            shackleImg.raycastTarget = false;
            root.SetActive(false);
            return root;
        }

        private Button CreateFilterTab(Transform parent, string label, Font font)
        {
            GameObject go = new GameObject("Filter_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 36f;
            Image bg = go.GetComponent<Image>();
            bg.color = Iron;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            Text t = AddText(go.transform, "Label", label, font, 14, TextAnchor.MiddleCenter, Parchment);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = 15;
            return btn;
        }

        private static Button CreateStyledButton(Transform parent, string name, string label, Font font, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size, Color fill, Color border)
        {
            GameObject go = CreateRect(name, parent, amin, amax, pos, size, new Vector2(0.5f, 0.5f));
            Image bg = go.AddComponent<Image>();
            bg.color = fill;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = border;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
            AddText(go.transform, "Label", label, font, 18, TextAnchor.MiddleCenter, Parchment);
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

        /// <summary>Forwards drag to the overlay without requiring the overlay root to own the drag layer.</summary>
        private sealed class CodexDragForwarder : MonoBehaviour, IDragHandler
        {
            public SwordCodexOverlay Owner;
            public void OnDrag(PointerEventData eventData) => Owner?.OnDrag(eventData);
        }
    }
}
