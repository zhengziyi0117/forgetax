using System;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeTax.UI
{
    /// <summary>
    /// Forge-themed compliance modal displaying:
    /// - Tab 0: CADPA 8+ Age Rating notice (适龄提示)
    /// - Tab 1: Privacy Policy summary (用户隐私保护指引)
    /// Scrollable via ScrollRect + RectMask2D so text never clips on any aspect ratio.
    /// </summary>
    public sealed class ComplianceOverlay : MonoBehaviour
    {
        private static readonly Color DimBg = new Color(0.03f, 0.025f, 0.022f, 0.80f);
        private static readonly Color PanelBg = new Color(0.088f, 0.074f, 0.066f, 0.98f);
        private static readonly Color RailBg = new Color(0.066f, 0.056f, 0.050f, 0.98f);
        private static readonly Color CardBg = new Color(0.125f, 0.106f, 0.094f, 0.95f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Ember = new Color(0.91f, 0.72f, 0.38f, 1f);
        private static readonly Color PrimaryFill = new Color(0.722f, 0.478f, 0.157f, 1f);
        private static readonly Color Crimson = new Color(0.725f, 0.11f, 0.11f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        private static readonly Color Muted = new Color(0.70f, 0.64f, 0.56f, 1f);
        private static readonly Color AgeGreenFill = new Color(0.118f, 0.518f, 0.286f, 0.98f);
        private static readonly Color AgeGreenBorder = new Color(0.322f, 0.745f, 0.502f, 1f);

        public static ComplianceOverlay Instance { get; private set; }

        public Action OnClosed;
        public bool IsOpen => _root != null && _root.activeSelf;

        private GameObject _root;
        private Font _font;
        private int _activeTab;
        private Button _tabAgeBtn;
        private Button _tabPrivacyBtn;
        private GameObject _agePage;
        private GameObject _privacyPage;
        private ScrollRect _ageScroll;
        private ScrollRect _privacyScroll;

        public static ComplianceOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            ComplianceOverlay overlay = Instance != null ? Instance : hud.GetComponent<ComplianceOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<ComplianceOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void ShowAgeRating()
        {
            ShowTab(0);
        }

        public void ShowPrivacyPolicy()
        {
            ShowTab(1);
        }

        public void ShowTab(int tabIndex)
        {
            EnsureBuilt(MinimalHudController.Instance);
            if (_root == null) return;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            SwitchTab(Mathf.Clamp(tabIndex, 0, 1));
        }

        public void Hide()
        {
            if (_root == null || !_root.activeSelf) return;
            _root.SetActive(false);
            OnClosed?.Invoke();
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            Transform parent = hud != null ? hud.transform : transform;
            _font = ForgeFontProvider.GetFont();

            _root = CreateRect("ComplianceOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = _root.AddComponent<Image>();
            dim.color = DimBg;
            dim.raycastTarget = true;

            // Main forged dialog card (860 x 540)
            GameObject card = CreateRect("ComplianceCard", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 540f), new Vector2(0.5f, 0.5f));
            card.AddComponent<Image>().color = PanelBg;
            Outline ol = card.AddComponent<Outline>();
            ol.effectColor = Brass;
            ol.effectDistance = new Vector2(2f, -2f);

            // Top crimson accent bar (4px)
            GameObject topAccent = CreateRect("TopAccent", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 4f), new Vector2(0.5f, 1f));
            Image accentImg = topAccent.AddComponent<Image>();
            accentImg.color = Crimson;
            accentImg.raycastTarget = false;

            // Header bar (64px)
            GameObject header = CreateRect("Header", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(0f, 64f), new Vector2(0.5f, 1f));
            header.AddComponent<Image>().color = RailBg;

            Text title = AddText(header.transform, "Title", "适龄提示与合规说明", _font, 26, TextAnchor.MiddleLeft, Parchment);
            title.fontStyle = FontStyle.Bold;
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(26f, 0f);
            titleRt.offsetMax = new Vector2(-150f, 0f);

            Button closeBtn = CreateTabOrActionButton(header.transform, "CloseBtn", ForgeUiText.Close, CardBg, Brass, 18);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-20f, 0f);
            closeRt.sizeDelta = new Vector2(108f, 42f);
            closeBtn.onClick.AddListener(Hide);

            // Segmented tabs row (46px height)
            GameObject tabRow = CreateRect("TabRow", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -80f), new Vector2(-48f, 46f), new Vector2(0.5f, 1f));
            HorizontalLayoutGroup hlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _tabAgeBtn = CreateTabOrActionButton(tabRow.transform, "TabAgeRating", "适龄提示 (8+)", CardBg, Brass, 18);
            _tabAgeBtn.onClick.AddListener(() => SwitchTab(0));

            _tabPrivacyBtn = CreateTabOrActionButton(tabRow.transform, "TabPrivacyPolicy", "用户隐私保护指引", CardBg, Brass, 18);
            _tabPrivacyBtn.onClick.AddListener(() => SwitchTab(1));

            // Divider line
            GameObject div = CreateRect("TabDivider", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -138f), new Vector2(-48f, 1.5f), new Vector2(0.5f, 1f));
            Image divImg = div.AddComponent<Image>();
            divImg.color = new Color(Brass.r, Brass.g, Brass.b, 0.40f);
            divImg.raycastTarget = false;

            // Body container
            GameObject bodyRoot = CreateRect("BodyRoot", card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform brt = bodyRoot.GetComponent<RectTransform>();
            brt.offsetMin = new Vector2(24f, 20f);
            brt.offsetMax = new Vector2(-24f, -150f);

            _agePage = BuildAgeRatingPage(bodyRoot.transform, out _ageScroll);
            _privacyPage = BuildPrivacyPolicyPage(bodyRoot.transform, out _privacyScroll);

            _root.SetActive(false);
        }

        private GameObject BuildAgeRatingPage(Transform parent, out ScrollRect scrollRect)
        {
            GameObject content = CreateScrollablePage("AgeRatingPage", parent, out GameObject page, out scrollRect);

            // Header badge row with CADPA 8+ emblem
            GameObject emblemRow = new GameObject("EmblemRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            emblemRow.transform.SetParent(content.transform, false);
            LayoutElement rowLe = emblemRow.GetComponent<LayoutElement>();
            rowLe.preferredHeight = 96f;
            rowLe.minHeight = 96f;
            HorizontalLayoutGroup rh = emblemRow.GetComponent<HorizontalLayoutGroup>();
            rh.spacing = 20f;
            rh.childAlignment = TextAnchor.MiddleLeft;
            rh.childControlWidth = true;
            rh.childControlHeight = true;
            rh.childForceExpandWidth = false;
            rh.childForceExpandHeight = false;

            // CADPA 8+ green badge
            GameObject badge = new GameObject("CadpaBadge", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            badge.transform.SetParent(emblemRow.transform, false);
            LayoutElement bLe = badge.GetComponent<LayoutElement>();
            bLe.preferredWidth = 92f;
            bLe.minWidth = 92f;
            bLe.preferredHeight = 92f;
            bLe.minHeight = 92f;
            Image bImg = badge.GetComponent<Image>();
            bImg.color = AgeGreenFill;
            bImg.raycastTarget = false;
            Outline bOl = badge.GetComponent<Outline>();
            bOl.effectColor = AgeGreenBorder;
            bOl.effectDistance = new Vector2(2f, -2f);

            Text badgeTop = AddText(badge.transform, "BadgeAge", "8+", _font, 36, TextAnchor.MiddleCenter, Color.white);
            badgeTop.fontStyle = FontStyle.Bold;
            RectTransform btRt = badgeTop.rectTransform;
            btRt.anchorMin = new Vector2(0f, 0.28f);
            btRt.anchorMax = new Vector2(1f, 0.96f);
            btRt.offsetMin = Vector2.zero;
            btRt.offsetMax = Vector2.zero;

            Text badgeSub = AddText(badge.transform, "BadgeText", "适龄提示", _font, 14, TextAnchor.MiddleCenter, new Color(0.92f, 1f, 0.94f, 1f));
            badgeSub.fontStyle = FontStyle.Bold;
            RectTransform bsRt = badgeSub.rectTransform;
            bsRt.anchorMin = new Vector2(0f, 0.04f);
            bsRt.anchorMax = new Vector2(1f, 0.34f);
            bsRt.offsetMin = Vector2.zero;
            bsRt.offsetMax = Vector2.zero;

            // Heading text beside badge
            GameObject headingCol = new GameObject("HeadingCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            headingCol.transform.SetParent(emblemRow.transform, false);
            LayoutElement hcLe = headingCol.GetComponent<LayoutElement>();
            hcLe.flexibleWidth = 1f;
            hcLe.preferredHeight = 92f;
            VerticalLayoutGroup hcv = headingCol.GetComponent<VerticalLayoutGroup>();
            hcv.spacing = 6f;
            hcv.childAlignment = TextAnchor.MiddleLeft;
            hcv.childControlWidth = true;
            hcv.childControlHeight = true;
            hcv.childForceExpandWidth = true;
            hcv.childForceExpandHeight = false;

            Text hTitle = AddFlowText(headingCol.transform, "HeadingTitle", "《铁匠造剑铺》适龄提示", 24, FontStyle.Bold, Parchment, 34f);
            hTitle.alignment = TextAnchor.MiddleLeft;
            AddFlowText(headingCol.transform, "HeadingMeta", "推荐适用年龄：8周岁及以上（CADPA 8+）  ·  类型：奇幻锻造轻策略单机", 15, FontStyle.Normal, Ember, 24f);

            AddSectionCard(content.transform, "一、适用年龄与监护建议",
                "本游戏是一款以奇幻铁匠铺锻造为主题的轻度策略单机游戏，适用于年满 8 周岁及以上的用户，建议未成年人在家长监护下使用游戏产品。");

            AddSectionCard(content.transform, "二、美术风格与玩法内容",
                "本游戏采用风格化低多边形 3D 美术与模拟锻造玩法，围绕铸剑、遗物搭配与策略纳贡展开，画面明快，不含真实血腥暴力、恐怖惊悚或不良引导内容。");

            AddSectionCard(content.transform, "三、付费与社交说明",
                "本游戏为纯单机玩法，无陌生人聊天、语音或社交系统，不设真实货币充值消费与付费抽卡机制，仅在微信小游戏平台提供玩家主动触发的可选激励视频广告。");

            AddSectionCard(content.transform, "四、正向价值导向",
                "本游戏倡导对传统锻造工艺的审美体验、资源规划意识与风险权衡能力，有助于培养玩家的逻辑思考与决策习惯。");

            return page;
        }

        private GameObject BuildPrivacyPolicyPage(Transform parent, out ScrollRect scrollRect)
        {
            GameObject content = CreateScrollablePage("PrivacyPolicyPage", parent, out GameObject page, out scrollRect);

            AddFlowText(content.transform, "PrivacyTitle", "《铁匠造剑铺》用户隐私保护指引", 22, FontStyle.Bold, Parchment, 32f);
            AddFlowText(content.transform, "PrivacyUpdated", "更新日期：2026年12月  ·  适用范围：微信小游戏及安卓单机版", 14, FontStyle.Normal, Ember, 22f);

            AddSectionCard(content.transform, "一、我们如何收集和使用信息",
                "本游戏为离线单机体验，不收集您的姓名、手机号、身份证号、地理位置、相册、相机、麦克风、通讯录或剪贴板等任何个人隐私信息。游戏进度、剑图鉴、遗物图鉴及画面/操控设置仅保存在您当前设备的本地存储中（微信小游戏端通过 wx.setStorageSync，安卓端通过应用私有存储）。");

            AddSectionCard(content.transform, "二、广告与第三方服务说明",
                "微信小游戏版本中，仅当您主动点击观看激励视频广告以获取局内复活/刷新等权益时，会调用微信官方广告组件；相关广告展示与隐私处理遵循微信平台《微信小游戏隐私保护指引》。安卓单机版本仅在您开启自动检查更新或主动点击检查更新时访问公开的 GitHub Releases 接口以获取版本信息，不上传任何设备标识或用户数据。");

            AddSectionCard(content.transform, "三、您的权利与数据管理",
                "您可随时在游戏内选择「开始新局」重置局内进度，或通过微信清除小游戏缓存 / 卸载本应用来彻底删除全部本地存储数据。");

            AddSectionCard(content.transform, "四、未成年人保护",
                "我们严格遵守国家未成年人保护相关法规，游戏内无充值付费入口、无社交聊天功能，请未成年人在监护人指导下合理安排游戏时间。");

            return page;
        }

        private GameObject CreateScrollablePage(string name, Transform parent, out GameObject pageRoot, out ScrollRect scrollRect)
        {
            pageRoot = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));

            scrollRect = pageRoot.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.08f;
            scrollRect.scrollSensitivity = 28f;

            GameObject viewport = CreateRect("Viewport", pageRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.01f);
            vpImg.raycastTarget = true;
            viewport.AddComponent<RectMask2D>();
            scrollRect.viewport = viewport.GetComponent<RectTransform>();

            GameObject content = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));
            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 12, 8, 16);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = content.GetComponent<RectTransform>();
            return content;
        }

        private void AddSectionCard(Transform parent, string heading, string body)
        {
            GameObject box = new GameObject("Section", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            box.transform.SetParent(parent, false);
            Image bg = box.GetComponent<Image>();
            bg.color = CardBg;
            bg.raycastTarget = false;
            Outline ol = box.GetComponent<Outline>();
            ol.effectColor = new Color(Brass.r, Brass.g, Brass.b, 0.42f);
            ol.effectDistance = new Vector2(1f, -1f);

            VerticalLayoutGroup vlg = box.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(18, 18, 12, 14);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = box.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Text hText = AddWrappedParagraph(box.transform, "Heading", heading, 17, FontStyle.Bold, Ember);
            hText.lineSpacing = 1.15f;
            Text bText = AddWrappedParagraph(box.transform, "Body", body, 15, FontStyle.Normal, Parchment);
            bText.lineSpacing = 1.35f;
        }

        private Text AddWrappedParagraph(Transform parent, string name, string content, int size, FontStyle style, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            t.text = content;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Text AddFlowText(Transform parent, string name, string content, int size, FontStyle style, Color color, float preferredHeight)
        {
            Text t = AddWrappedParagraph(parent, name, content, size, style, color);
            LayoutElement le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            le.minHeight = preferredHeight;
            return t;
        }

        private void SwitchTab(int tabIndex)
        {
            _activeTab = tabIndex;
            if (_agePage != null) _agePage.SetActive(tabIndex == 0);
            if (_privacyPage != null) _privacyPage.SetActive(tabIndex == 1);
            if (tabIndex == 0 && _ageScroll != null) _ageScroll.verticalNormalizedPosition = 1f;
            if (tabIndex == 1 && _privacyScroll != null) _privacyScroll.verticalNormalizedPosition = 1f;

            StyleTabButton(_tabAgeBtn, tabIndex == 0);
            StyleTabButton(_tabPrivacyBtn, tabIndex == 1);
        }

        private static void StyleTabButton(Button btn, bool active)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            Outline ol = btn.GetComponent<Outline>();
            Text txt = btn.GetComponentInChildren<Text>(true);
            if (img != null) img.color = active ? PrimaryFill : CardBg;
            if (ol != null) ol.effectColor = active ? Ember : new Color(Brass.r, Brass.g, Brass.b, 0.65f);
            if (txt != null)
            {
                txt.color = active ? Color.white : Muted;
                txt.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        private Button CreateTabOrActionButton(Transform parent, string name, string label, Color fill, Color border, int maxFontSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(parent, false);
            Image bg = go.GetComponent<Image>();
            bg.color = fill;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;

            Text t = AddText(go.transform, "Label", label, _font, maxFontSize, TextAnchor.MiddleCenter, Parchment);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(10f, 3f);
            rt.offsetMax = new Vector2(-10f, -3f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 13;
            t.resizeTextMaxSize = maxFontSize;
            return btn;
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            if (anchorMin != anchorMax)
            {
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            return go;
        }

        private static Text AddText(Transform parent, string name, string content, Font font, int size, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.text = content;
            t.raycastTarget = false;
            return t;
        }
    }
}
