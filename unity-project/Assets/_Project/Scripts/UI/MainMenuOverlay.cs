using System;
using UnityEngine;
using UnityEngine.UI;

namespace ForgeTax.UI
{
    /// <summary>
    /// Full-screen title overlay: left vignette column over the live 3D workshop camera.
    /// Track B — runtime Canvas only, zero scene edits.
    /// </summary>
    public sealed class MainMenuOverlay : MonoBehaviour
    {
        public static readonly Color ScrimDark = new Color(0.06f, 0.045f, 0.03f, 0.88f);
        public static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        public static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        public static readonly Color PrimaryFill = new Color(0.72f, 0.48f, 0.16f, 0.96f);
        public static readonly Color SecondaryFill = new Color(0.14f, 0.12f, 0.10f, 0.92f);

        public static MainMenuOverlay Instance { get; private set; }

        private GameObject _root;
        private CanvasGroup _group;
        private Text _continueSubLabel;
        private Button _continueBtn;
        private GameObject _confirmRoot;
        private Text _codexBadge;
        private Text _relicCodexBadge;
        private Text _settingsBadge;
        private bool _hasSave;
        private int _codexUnlocked;
        private int _codexTotal = 78;

        public Action OnContinue;
        public Action OnNewGame;
        public Action OnOpenCodex;
        public Action OnOpenRelicCodex;
        public Action OnOpenSettings;
        public Action OnOpenCoopLobby;
        public Action OnOpenAgeRating;
        public Action OnOpenPrivacyPolicy;

        public bool IsOpen => _root != null && _root.activeSelf;

        public static MainMenuOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            MainMenuOverlay overlay = Instance != null ? Instance : hud.GetComponent<MainMenuOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<MainMenuOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void Show(bool hasSave, int savedDay, long savedGold, int savedRelics, int codexUnlocked, int codexTotal)
        {
            EnsureBuilt(MinimalHudController.Instance);
            _hasSave = hasSave;
            _codexUnlocked = Mathf.Max(0, codexUnlocked);
            _codexTotal = Mathf.Max(1, codexTotal);
            if (_root == null) return;

            if (_continueBtn != null)
            {
                _continueBtn.gameObject.SetActive(hasSave);
                _continueBtn.interactable = hasSave;
            }
            if (_continueSubLabel != null)
            {
                _continueSubLabel.gameObject.SetActive(hasSave);
                if (hasSave)
                {
                    _continueSubLabel.text =
                        $"第 {savedDay} 天 · {ForgeUiText.FormatGoldCompact(savedGold)} G · 遗物 {savedRelics}/8";
                }
            }
            RefreshCodexBadge(_codexUnlocked, _codexTotal);
            RefreshRelicCodexBadge(RelicCodexOverlay.GetDiscoveredCount(), RelicCodexOverlay.TotalRelicCount);
            if (ForgeTax.Platform.AppUpdateManager.IsSupportedOnCurrentPlatform)
            {
                var upd = ForgeTax.Platform.AppUpdateManager.Instance;
                RefreshUpdateBadge(upd != null && upd.HasUpdateAvailable, upd?.LatestInfo?.TagName);
            }
            else
            {
                RefreshUpdateBadge(false, null);
            }
            HideConfirm();
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            if (_group != null) _group.alpha = 1f;
        }

        public void Hide()
        {
            HideConfirm();
            if (_root != null) _root.SetActive(false);
        }

        public void RefreshCodexBadge(int unlocked, int total)
        {
            _codexUnlocked = Mathf.Max(0, unlocked);
            _codexTotal = Mathf.Max(1, total);
            if (_codexBadge != null)
                _codexBadge.text = $"{_codexUnlocked} / {_codexTotal}";
        }

        public void RefreshRelicCodexBadge(int unlocked, int total)
        {
            if (_relicCodexBadge != null)
                _relicCodexBadge.text = $"{Mathf.Max(0, unlocked)} / {Mathf.Max(1, total)}";
        }

        public void RefreshUpdateBadge(bool hasUpdate, string latestTag)
        {
            if (_settingsBadge == null) return;
            _settingsBadge.supportRichText = true;
            _settingsBadge.text = hasUpdate && !string.IsNullOrEmpty(latestTag)
                ? $"<color=#fbbf24>新版本 {latestTag}</color>"
                : $"v{Application.version}";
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
            Font font = ForgeFontProvider.GetFont();

            _root = CreateRect("MainMenuOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            _group = _root.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = true;
            _group.interactable = true;

            // Full transparent hit-catcher so look/move don't leak through.
            Image fullCatch = _root.AddComponent<Image>();
            fullCatch.color = new Color(0f, 0f, 0f, 0.01f);
            fullCatch.raycastTarget = true;

            // U-07: Soft horizontal gradient vignette (no hard black web-sidebar edge) so the glowing 3D forge breathes through.
            GameObject scrim = CreateRect("LeftScrim", _root.transform, new Vector2(0f, 0f), new Vector2(0.60f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            Image scrimImg = scrim.AddComponent<Image>();
            scrimImg.sprite = CreateHorizontalGradientSprite();
            scrimImg.color = Color.white;
            scrimImg.raycastTarget = false;

            // Subtle forged crimson-brass left accent strip
            GameObject leftAccent = CreateRect("LeftForgeEdge", _root.transform, new Vector2(0f, 0.08f), new Vector2(0f, 0.92f), new Vector2(20f, 0f), new Vector2(3f, 0f), new Vector2(0f, 0.5f));
            Image leftAccentImg = leftAccent.AddComponent<Image>();
            leftAccentImg.color = new Color(0.77f, 0.55f, 0.24f, 0.65f);
            leftAccentImg.raycastTarget = false;

            GameObject col = CreateRect("LeftColumn", _root.transform, new Vector2(0f, 0f), new Vector2(0.45f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            VerticalLayoutGroup v = col.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(44, 28, 32, 28);
            v.spacing = 12f;
            v.childAlignment = TextAnchor.MiddleLeft;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            Text title = AddText(col.transform, "Title", ForgeUiText.GameTitle, font, 52, TextAnchor.MiddleLeft, Parchment);
            title.fontStyle = FontStyle.Bold;
            Outline titleShadow = title.gameObject.AddComponent<Outline>();
            titleShadow.effectColor = new Color(0.05f, 0.03f, 0.02f, 0.85f);
            titleShadow.effectDistance = new Vector2(2f, -2f);
            LayoutElement titleLe = title.gameObject.AddComponent<LayoutElement>();
            titleLe.preferredHeight = 60f;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 32;
            title.resizeTextMaxSize = 54;
            title.verticalOverflow = VerticalWrapMode.Overflow;

            GameObject divider = CreateRect("BrassDivider", col.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(240f, 3f), new Vector2(0f, 0.5f));
            Image divImg = divider.AddComponent<Image>();
            divImg.color = Brass;
            divImg.raycastTarget = false;
            LayoutElement divLe = divider.AddComponent<LayoutElement>();
            divLe.preferredHeight = 3f;
            divLe.preferredWidth = 240f;

            Text subtitle = AddText(col.transform, "Subtitle", ForgeUiText.GameSubtitle, font, 20, TextAnchor.MiddleLeft, new Color(0.90f, 0.80f, 0.58f, 1f));
            LayoutElement subLe = subtitle.gameObject.AddComponent<LayoutElement>();
            subLe.preferredHeight = 26f;
            subtitle.verticalOverflow = VerticalWrapMode.Overflow;

            GameObject spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(col.transform, false);
            spacer.GetComponent<LayoutElement>().preferredHeight = 14f;

            // Primary CTA buttons (>= 88px height, crisp forged brass top highlight, zero text overlap)
            _continueBtn = CreateMenuButton(col.transform, "ContinueBtn", ForgeUiText.ContinueGame, font, PrimaryFill, 88f, true, out Text continueLabel, out _continueSubLabel);
            continueLabel.fontSize = 26;
            _continueSubLabel.fontSize = 14;
            _continueSubLabel.color = new Color(0.98f, 0.92f, 0.78f, 0.95f);
            _continueBtn.onClick.AddListener(() => OnContinue?.Invoke());

            Button newGameBtn = CreateMenuButton(col.transform, "NewGameBtn", ForgeUiText.NewGame, font, PrimaryFill, 88f, true, out Text newGameLabel, out Text newGameSub);
            newGameLabel.fontSize = 26;
            newGameSub.fontSize = 14;
            newGameSub.color = new Color(0.98f, 0.92f, 0.78f, 0.90f);
            newGameSub.text = "踏入地下锻造坊 · 24 日契约";
            newGameBtn.onClick.AddListener(OnNewGameClicked);

            // 2-column forged-iron secondary grid (every tile >= 88px height, clean vertical separation between title & badge)
            GameObject gridHost = new GameObject("SecondaryGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
            gridHost.transform.SetParent(col.transform, false);
            GridLayoutGroup grid = gridHost.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(292f, 88f);
            grid.spacing = new Vector2(12f, 12f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperLeft;
            LayoutElement gridLe = gridHost.GetComponent<LayoutElement>();
            gridLe.preferredHeight = 188f;
            gridLe.minHeight = 188f;

            Button codexBtn = CreateMenuButton(gridHost.transform, "CodexBtn", ForgeUiText.SwordCodex, font, SecondaryFill, 88f, false, out _, out Text codexSub);
            _codexBadge = codexSub;
            _codexBadge.fontSize = 15;
            _codexBadge.color = Brass;
            codexBtn.onClick.AddListener(() => OnOpenCodex?.Invoke());

            Button relicCodexBtn = CreateMenuButton(gridHost.transform, "RelicCodexBtn", ForgeUiText.RelicCodex, font, SecondaryFill, 88f, false, out _, out Text relicCodexSub);
            _relicCodexBadge = relicCodexSub;
            _relicCodexBadge.fontSize = 15;
            _relicCodexBadge.color = Brass;
            relicCodexBtn.onClick.AddListener(() => OnOpenRelicCodex?.Invoke());

            Button settingsBtn = CreateMenuButton(gridHost.transform, "SettingsBtn", ForgeUiText.Settings, font, SecondaryFill, 88f, false, out _, out Text settingsSub);
            _settingsBadge = settingsSub;
            _settingsBadge.fontSize = 14;
            _settingsBadge.color = new Color(0.80f, 0.74f, 0.62f, 0.95f);
            _settingsBadge.text = $"v{Application.version}";
            settingsBtn.onClick.AddListener(() => OnOpenSettings?.Invoke());

            if (ForgeTax.Platform.PlatformFeatureFlags.SupportsCoopMultiplayer)
            {
                Button coopBtn = CreateMenuButton(gridHost.transform, "CoopBtn", "多人共锻", font, new Color(0.22f, 0.15f, 0.10f, 0.94f), 88f, false, out _, out Text coopSub);
                coopSub.fontSize = 13;
                coopSub.color = Brass;
                coopSub.text = "2–4人实时协作 · 本机开服 / IPv6";
                coopBtn.onClick.AddListener(() => OnOpenCoopLobby?.Invoke());
            }

            BuildComplianceCorner(font);
            BuildConfirmDialog(font);
            _root.SetActive(false);
        }

        private void BuildComplianceCorner(Font font)
        {
            GameObject cluster = CreateRect("ComplianceCorner", _root.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-32f, 24f), new Vector2(224f, 76f), new Vector2(1f, 0f));
            HorizontalLayoutGroup hlg = cluster.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.LowerRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Privacy policy pill button
            GameObject privGo = new GameObject("PrivacyPolicyBtn", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
            privGo.transform.SetParent(cluster.transform, false);
            LayoutElement pLe = privGo.GetComponent<LayoutElement>();
            pLe.preferredWidth = 134f;
            pLe.minWidth = 120f;
            pLe.preferredHeight = 42f;
            pLe.minHeight = 42f;
            Image pBg = privGo.GetComponent<Image>();
            pBg.color = new Color(0.10f, 0.085f, 0.072f, 0.88f);
            Outline pOl = privGo.GetComponent<Outline>();
            pOl.effectColor = new Color(Brass.r, Brass.g, Brass.b, 0.72f);
            pOl.effectDistance = new Vector2(1.5f, -1.5f);
            Button pBtn = privGo.GetComponent<Button>();
            pBtn.targetGraphic = pBg;
            privGo.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
            pBtn.onClick.AddListener(() => OnOpenPrivacyPolicy?.Invoke());
            Text pTxt = AddText(privGo.transform, "Label", "隐私保护指引", font, 14, TextAnchor.MiddleCenter, Parchment);
            RectTransform pRt = pTxt.rectTransform;
            pRt.offsetMin = new Vector2(8f, 2f);
            pRt.offsetMax = new Vector2(-8f, -2f);
            pTxt.resizeTextForBestFit = true;
            pTxt.resizeTextMinSize = 12;
            pTxt.resizeTextMaxSize = 14;

            // CADPA 8+ emerald badge button
            GameObject ageGo = new GameObject("CadpaAgeBadgeBtn", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
            ageGo.transform.SetParent(cluster.transform, false);
            LayoutElement aLe = ageGo.GetComponent<LayoutElement>();
            aLe.preferredWidth = 76f;
            aLe.minWidth = 76f;
            aLe.preferredHeight = 72f;
            aLe.minHeight = 72f;
            Image aBg = ageGo.GetComponent<Image>();
            aBg.color = new Color(0.118f, 0.518f, 0.286f, 0.96f);
            Outline aOl = ageGo.GetComponent<Outline>();
            aOl.effectColor = new Color(0.322f, 0.745f, 0.502f, 1f);
            aOl.effectDistance = new Vector2(2f, -2f);
            Button aBtn = ageGo.GetComponent<Button>();
            aBtn.targetGraphic = aBg;
            ageGo.AddComponent<ButtonPressFeedback>().pressedScale = 0.94f;
            aBtn.onClick.AddListener(() => OnOpenAgeRating?.Invoke());

            Text aTop = AddText(ageGo.transform, "AgeText", "8+", font, 28, TextAnchor.MiddleCenter, Color.white);
            aTop.fontStyle = FontStyle.Bold;
            RectTransform atRt = aTop.rectTransform;
            atRt.anchorMin = new Vector2(0f, 0.30f);
            atRt.anchorMax = new Vector2(1f, 0.95f);
            atRt.offsetMin = Vector2.zero;
            atRt.offsetMax = Vector2.zero;

            Text aSub = AddText(ageGo.transform, "AgeSub", "适龄提示", font, 12, TextAnchor.MiddleCenter, new Color(0.92f, 1f, 0.94f, 1f));
            aSub.fontStyle = FontStyle.Bold;
            RectTransform asRt = aSub.rectTransform;
            asRt.anchorMin = new Vector2(0f, 0.05f);
            asRt.anchorMax = new Vector2(1f, 0.34f);
            asRt.offsetMin = Vector2.zero;
            asRt.offsetMax = Vector2.zero;
        }

        private void BuildConfirmDialog(Font font)
        {
            _confirmRoot = CreateRect("NewGameConfirm", _root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = _confirmRoot.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            dim.raycastTarget = true;

            GameObject box = CreateRect("ConfirmBox", _confirmRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 240f), new Vector2(0.5f, 0.5f));
            Image boxBg = box.AddComponent<Image>();
            boxBg.color = new Color(0.09f, 0.07f, 0.05f, 0.96f);
            Outline boxOutline = box.AddComponent<Outline>();
            boxOutline.effectColor = Brass;
            boxOutline.effectDistance = new Vector2(2f, -2f);

            Text msg = AddText(box.transform, "ConfirmMsg", ForgeUiText.NewGameConfirm, font, 20, TextAnchor.MiddleCenter, Parchment);
            RectTransform msgRt = msg.rectTransform;
            msgRt.anchorMin = new Vector2(0.06f, 0.38f);
            msgRt.anchorMax = new Vector2(0.94f, 0.92f);
            msgRt.offsetMin = Vector2.zero;
            msgRt.offsetMax = Vector2.zero;
            msg.horizontalOverflow = HorizontalWrapMode.Wrap;
            msg.verticalOverflow = VerticalWrapMode.Truncate;
            msg.resizeTextForBestFit = true;
            msg.resizeTextMinSize = 14;
            msg.resizeTextMaxSize = 22;

            Button ok = CreateFlatButton(box.transform, "ConfirmOk", "继续", font, PrimaryFill, new Vector2(-110f, -78f), new Vector2(180f, 48f));
            ok.onClick.AddListener(() =>
            {
                HideConfirm();
                OnNewGame?.Invoke();
            });
            Button cancel = CreateFlatButton(box.transform, "ConfirmCancel", "取消", font, SecondaryFill, new Vector2(110f, -78f), new Vector2(180f, 48f));
            cancel.onClick.AddListener(HideConfirm);

            _confirmRoot.SetActive(false);
        }

        private void OnNewGameClicked()
        {
            if (_hasSave)
            {
                if (_confirmRoot != null) _confirmRoot.SetActive(true);
                return;
            }
            OnNewGame?.Invoke();
        }

        private void HideConfirm()
        {
            if (_confirmRoot != null) _confirmRoot.SetActive(false);
        }

        private static Sprite _cachedGradientSprite;

        private static Sprite CreateHorizontalGradientSprite()
        {
            if (_cachedGradientSprite != null) return _cachedGradientSprite;
            const int w = 64;
            Texture2D tex = new Texture2D(w, 1, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                // Smooth cubic falloff from warm dark forge shadow to full transparency
                float alpha = Mathf.Pow(1f - t, 1.85f) * 0.88f;
                tex.SetPixel(x, 0, new Color(0.055f, 0.040f, 0.030f, alpha));
            }
            tex.Apply();
            _cachedGradientSprite = Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f));
            return _cachedGradientSprite;
        }

        private static Button CreateMenuButton(Transform parent, string name, string label, Font font, Color fill, float height, bool isPrimary, out Text mainLabel, out Text subLabel)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            Image bg = go.GetComponent<Image>();
            bg.color = fill;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = isPrimary ? new Color(0.95f, 0.76f, 0.40f, 0.95f) : new Color(0.52f, 0.39f, 0.21f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);

            // Forged top metallic highlight line
            GameObject hi = CreateRect("TopHighlight", go.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, isPrimary ? 3f : 2f), new Vector2(0.5f, 1f));
            Image hiImg = hi.AddComponent<Image>();
            hiImg.color = isPrimary ? new Color(0.98f, 0.84f, 0.52f, 0.90f) : new Color(0.77f, 0.60f, 0.29f, 0.40f);
            hiImg.raycastTarget = false;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            ButtonPressFeedback feedback = go.AddComponent<ButtonPressFeedback>();
            feedback.pressedScale = 0.95f;

            // Main label strictly occupies upper half (y: 44%..92%) -> guaranteed zero overlap with SubLabel
            mainLabel = AddText(go.transform, "Label", label, font, isPrimary ? 25 : 22, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.92f, 1f));
            mainLabel.fontStyle = FontStyle.Bold;
            RectTransform mainRt = mainLabel.rectTransform;
            mainRt.anchorMin = new Vector2(0f, 0.44f);
            mainRt.anchorMax = new Vector2(1f, 0.94f);
            mainRt.offsetMin = new Vector2(14f, 0f);
            mainRt.offsetMax = new Vector2(-14f, 0f);
            mainLabel.resizeTextForBestFit = true;
            mainLabel.resizeTextMinSize = 16;
            mainLabel.resizeTextMaxSize = isPrimary ? 26 : 22;
            mainLabel.verticalOverflow = VerticalWrapMode.Overflow;
            Outline shadow = mainLabel.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.60f);
            shadow.effectDistance = new Vector2(1f, -1f);

            // SubLabel strictly occupies lower band (y: 8%..42%) -> clean gap below MainLabel
            subLabel = AddText(go.transform, "SubLabel", "", font, 14, TextAnchor.MiddleCenter, new Color(0.90f, 0.82f, 0.66f, 0.95f));
            RectTransform subRt = subLabel.rectTransform;
            subRt.anchorMin = new Vector2(0f, 0.08f);
            subRt.anchorMax = new Vector2(1f, 0.42f);
            subRt.offsetMin = new Vector2(12f, 0f);
            subRt.offsetMax = new Vector2(-12f, 0f);
            subLabel.resizeTextForBestFit = true;
            subLabel.resizeTextMinSize = 11;
            subLabel.resizeTextMaxSize = 15;
            subLabel.verticalOverflow = VerticalWrapMode.Overflow;
            return btn;
        }

        private static Button CreateFlatButton(Transform parent, string name, string label, Font font, Color fill, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size, new Vector2(0.5f, 0.5f));
            Image bg = go.AddComponent<Image>();
            bg.color = fill;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = Brass;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.95f;
            Text t = AddText(go.transform, "Label", label, font, 20, TextAnchor.MiddleCenter, Parchment);
            t.raycastTarget = false;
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
            t.text = content;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }
    }
}
