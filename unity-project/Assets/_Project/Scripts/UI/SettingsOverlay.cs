using System;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Audio;
using ForgeTax.Platform;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// Forge-themed Settings overlay matching SwordCodex / RelicCodex (dark iron + burnished brass + crimson accent).
    /// Provides 3 tabs: 操控与视角 (Sensitivity / FOV / Invert Y / Head-bob),
    /// 画面与音频 (BGM / SFX sliders / Mute / Quality profile),
    /// and 版本与更新 (auto-check toggle, GitHub release check, streaming APK download &amp; install).
    /// </summary>
    public sealed class SettingsOverlay : MonoBehaviour
    {
        private static readonly Color DimBg = new Color(0.03f, 0.025f, 0.022f, 0.78f);
        private static readonly Color PanelBg = new Color(0.088f, 0.074f, 0.066f, 0.98f);
        private static readonly Color RailBg = new Color(0.066f, 0.056f, 0.050f, 0.98f);
        private static readonly Color CardBg = new Color(0.125f, 0.106f, 0.094f, 0.95f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Ember = new Color(0.92f, 0.56f, 0.22f, 1f);
        private static readonly Color Crimson = new Color(0.725f, 0.11f, 0.11f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        private static readonly Color Muted = new Color(0.70f, 0.64f, 0.56f, 1f);

        private static readonly string[] TabNames = { "操控与视角", "画面与音频", "版本与更新" };
        private static bool ShowUpdateTab => AppUpdateManager.IsSupportedOnCurrentPlatform;
        private static int ActiveTabCount => ShowUpdateTab ? 3 : 2;

        public static SettingsOverlay Instance { get; private set; }

        public Action OnClosed;
        public bool IsOpen => _root != null && _root.activeSelf;

        private GameObject _root;
        private Font _font;
        private int _activeTab;
        private readonly Button[] _tabBtns = new Button[3];
        private readonly GameObject[] _tabPages = new GameObject[3];
        private GameObject _updateTabDot;

        // Tab 0 controls
        private Slider _sensSlider;
        private Text _sensValue;
        private Slider _fovSlider;
        private Text _fovValue;
        private Text _invertLabel;
        private Image _invertBg;
        private Text _bobLabel;
        private Image _bobBg;

        // Tab 1 controls
        private Slider _bgmSlider;
        private Text _bgmValue;
        private Slider _sfxSlider;
        private Text _sfxValue;
        private Text _muteLabel;
        private Image _muteBg;
        private Button _qualHighBtn;
        private Button _qualLiteBtn;
        private float _lastSfxPreviewTime = -10f;

        // Tab 2 update controls
        private Text _autoUpdateLabel;
        private Image _autoUpdateBg;
        private Text _updateStatusText;
        private Text _updateNotesText;
        private GameObject _progressRow;
        private Image _progressFill;
        private Text _progressLabel;
        private Button _primaryUpdateBtn;
        private Text _primaryUpdateLabel;

        public static SettingsOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            SettingsOverlay overlay = Instance != null ? Instance : hud.GetComponent<SettingsOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<SettingsOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void Show(int initialTab = 0)
        {
            ForgeSettingsStore.EnsureLoaded();
            EnsureBuilt(MinimalHudController.Instance);
            if (_root == null) return;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            SubscribeUpdateEvents(true);
            RefreshAllControls();
            SwitchTab(Mathf.Clamp(initialTab, 0, ActiveTabCount - 1));
        }

        public void Hide()
        {
            SubscribeUpdateEvents(false);
            if (_root != null) _root.SetActive(false);
            OnClosed?.Invoke();
        }

        private void Awake() => Instance = this;

        private void OnDisable()
        {
            SubscribeUpdateEvents(false);
        }

        private void OnDestroy()
        {
            SubscribeUpdateEvents(false);
            if (Instance == this) Instance = null;
        }

        private bool _updateSubscribed;

        private void SubscribeUpdateEvents(bool sub)
        {
            if (!ShowUpdateTab) return;
            if (sub == _updateSubscribed) return;
            _updateSubscribed = sub;
            if (AppUpdateManager.Instance != null)
            {
                if (sub) AppUpdateManager.Instance.OnStateChanged += RefreshUpdateTab;
                else AppUpdateManager.Instance.OnStateChanged -= RefreshUpdateTab;
            }
        }

        private void Update()
        {
            if (!IsOpen || !ShowUpdateTab) return;
            if (_activeTab == 2 && AppUpdateManager.Instance != null && AppUpdateManager.Instance.State == UpdateState.Downloading)
            {
                RefreshUpdateTab();
            }
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            Transform parent = hud != null ? hud.transform : transform;
            _font = ForgeFontProvider.GetFont();

            _root = CreateRect("SettingsOverlay_v31", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = _root.AddComponent<Image>();
            dim.color = DimBg;
            dim.raycastTarget = true;

            // Main forged dialog card (1080 x 590)
            GameObject card = CreateRect("SettingsCard", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 590f), new Vector2(0.5f, 0.5f));
            card.AddComponent<Image>().color = PanelBg;
            Outline ol = card.AddComponent<Outline>();
            ol.effectColor = Brass;
            ol.effectDistance = new Vector2(2f, -2f);

            // Crimson forge accent line along top edge
            GameObject topAccent = CreateRect("TopAccent", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 4f), new Vector2(0.5f, 1f));
            topAccent.AddComponent<Image>().color = Crimson;

            // Header bar (64px)
            GameObject header = CreateRect("Header", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(0f, 64f), new Vector2(0.5f, 1f));
            header.AddComponent<Image>().color = RailBg;

            Text title = AddText(header.transform, "Title", ForgeUiText.SettingsTitle, _font, 28, TextAnchor.MiddleLeft, Parchment);
            title.fontStyle = FontStyle.Bold;
            SetAnchored(title.rectTransform, 0f, 0.5f, 0f, 0.5f, 28f, 0f, 220f, 44f);

            GameObject verPill = CreateRect("VerPill", header.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(236f, 0f), new Vector2(96f, 26f), new Vector2(0f, 0.5f));
            verPill.AddComponent<Image>().color = new Color(0.20f, 0.14f, 0.08f, 0.95f);
            Outline vOl = verPill.AddComponent<Outline>();
            vOl.effectColor = Brass;
            vOl.effectDistance = new Vector2(1f, -1f);
            Text verTxt = AddText(verPill.transform, "VerText", "v" + Application.version, _font, 14, TextAnchor.MiddleCenter, Ember);
            Stretch(verTxt.rectTransform, 2f, 0f, -2f, 0f);

            Button closeBtn = CreateBrassButton(header.transform, "CloseBtn", ForgeUiText.CodexBack,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-80f, 0f), new Vector2(116f, 44f), CardBg, Brass);
            AddExpandedHitArea(closeBtn, 128f, 88f);
            closeBtn.onClick.AddListener(Hide);

            // Left tab rail (220px)
            GameObject rail = CreateRect("TabRail", card.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            RectTransform railRt = rail.GetComponent<RectTransform>();
            railRt.offsetMin = new Vector2(0f, 0f);
            railRt.offsetMax = new Vector2(220f, -68f);
            rail.AddComponent<Image>().color = RailBg;

            for (int i = 0; i < ActiveTabCount; i++)
            {
                int idx = i;
                Button tb = CreateBrassButton(rail.transform, "Tab_" + i, TabNames[i],
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f - i * 68f), new Vector2(188f, 52f), CardBg, Brass);
                tb.onClick.AddListener(() => SwitchTab(idx));
                _tabBtns[i] = tb;

                if (i == 2)
                {
                    _updateTabDot = CreateRect("UpdateDot", tb.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(12f, 12f), new Vector2(0.5f, 0.5f));
                    _updateTabDot.AddComponent<Image>().color = new Color(1.0f, 0.72f, 0.22f, 1f);
                    _updateTabDot.SetActive(false);
                }
            }

            // Compliance footer buttons anchored at the bottom of the left TabRail
            Button ageBtn = CreateBrassButton(rail.transform, "RailAgeRatingBtn", "适龄提示 (8+)",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(188f, 36f), CardBg, new Color(Brass.r, Brass.g, Brass.b, 0.55f));
            ageBtn.onClick.AddListener(() =>
            {
                Hide();
                if (MinimalHudController.Instance != null) MinimalHudController.Instance.OpenAgeRatingOverlay();
            });

            Button privacyBtn = CreateBrassButton(rail.transform, "RailPrivacyBtn", "隐私保护指引",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(188f, 36f), CardBg, new Color(Brass.r, Brass.g, Brass.b, 0.55f));
            privacyBtn.onClick.AddListener(() =>
            {
                Hide();
                if (MinimalHudController.Instance != null) MinimalHudController.Instance.OpenPrivacyPolicyOverlay();
            });

            // Right content root
            GameObject content = CreateRect("ContentRoot", card.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.offsetMin = new Vector2(244f, 22f);
            cRt.offsetMax = new Vector2(-24f, -86f);

            _tabPages[0] = BuildControlsPage(content.transform);
            _tabPages[1] = BuildAudioQualityPage(content.transform);
            if (ShowUpdateTab)
            {
                _tabPages[2] = BuildUpdatePage(content.transform);
            }

            _root.SetActive(false);
        }

        private GameObject BuildControlsPage(Transform parent)
        {
            GameObject page = CreatePageRoot("ControlsPage", parent);

            (_sensSlider, _sensValue) = CreateSliderRow(page.transform, "视角灵敏度", "控制滑动旋转镜头的速度",
                -10f, ForgeSettingsStore.MinLookSensitivity, ForgeSettingsStore.MaxLookSensitivity, false,
                v =>
                {
                    ForgeSettingsStore.SetLookSensitivity(v);
                    if (_sensValue != null) _sensValue.text = $"{v:0.00}x";
                });

            (_fovSlider, _fovValue) = CreateSliderRow(page.transform, "视角广角 (FOV)", "视野开阔度（入神时自动 +4°）",
                -106f, ForgeSettingsStore.MinFieldOfView, ForgeSettingsStore.MaxFieldOfView, true,
                v =>
                {
                    ForgeSettingsStore.SetFieldOfView(v);
                    if (_fovValue != null) _fovValue.text = $"{Mathf.RoundToInt(v)}°";
                });

            (_invertBg, _invertLabel) = CreateToggleRow(page.transform, "反转垂直视角 (Y轴)", "上下拖动屏幕时反向抬头/低头",
                -202f, () =>
                {
                    ForgeSettingsStore.SetInvertLookY(!ForgeSettingsStore.InvertLookY);
                    RefreshAllControls();
                });

            (_bobBg, _bobLabel) = CreateToggleRow(page.transform, "行走视角晃动", "移动时的轻微脚步呼吸起伏感",
                -288f, () =>
                {
                    ForgeSettingsStore.SetHeadBobEnabled(!ForgeSettingsStore.HeadBobEnabled);
                    RefreshAllControls();
                });

            Button resetBtn = CreateBrassButton(page.transform, "ResetControlsBtn", "恢复操控默认",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-106f, 26f), new Vector2(204f, 46f), CardBg, Brass);
            resetBtn.onClick.AddListener(() =>
            {
                ForgeSettingsStore.ResetControlDefaults();
                RefreshAllControls();
                WorkshopAudioManager.Instance?.PlayUiClick();
                MinimalHudController.Instance?.ShowToast("已恢复操控与视角默认设置");
            });

            return page;
        }

        private GameObject BuildAudioQualityPage(Transform parent)
        {
            GameObject page = CreatePageRoot("AudioQualityPage", parent);

            (_bgmSlider, _bgmValue) = CreateSliderRow(page.transform, "背景音乐与炉火音量", "工坊环境 BGM 与熔炉底噪",
                -10f, 0f, 1f, false,
                v =>
                {
                    ForgeSettingsStore.SetBgmVolume(v);
                    if (_bgmValue != null) _bgmValue.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });

            (_sfxSlider, _sfxValue) = CreateSliderRow(page.transform, "锻造与界面音效", "锤击、入神提示、金钟、幽灵音效",
                -106f, 0f, 1f, false,
                v =>
                {
                    ForgeSettingsStore.SetSfxVolume(v);
                    if (_sfxValue != null) _sfxValue.text = $"{Mathf.RoundToInt(v * 100f)}%";
                    if (Time.unscaledTime - _lastSfxPreviewTime >= 0.16f)
                    {
                        _lastSfxPreviewTime = Time.unscaledTime;
                        WorkshopAudioManager.Instance?.PlayUiClick();
                    }
                });

            (_muteBg, _muteLabel) = CreateToggleRow(page.transform, "全局静音", "快速关闭全部音乐与音效",
                -202f, () =>
                {
                    bool next = !MinimalHudController.AudioMuted;
                    MinimalHudController.Instance?.SetAudioMuted(next);
                    RefreshAllControls();
                });

            // Segmented Quality row (Android AppHigh switcher; read-only LDR status on WeChat MiniGame)
            GameObject qRow = CreateRowCard(page.transform, -290f, 92f);
            Text qt = AddText(qRow.transform, "Title", "材质与画质模式", _font, 19, TextAnchor.UpperLeft, Parchment);
            qt.fontStyle = FontStyle.Bold;
            SetAnchored(qt.rectTransform, 0f, 1f, 0f, 1f, 20f, -38f, 360f, 26f);

            if (PlatformFeatureFlags.SupportsHighFidelityProfile)
            {
                Text qsub = AddText(qRow.transform, "Sub", "高精版：HDR + 4xMSAA + 各向异性过滤", _font, 13, TextAnchor.LowerLeft, Muted);
                SetAnchored(qsub.rectTransform, 0f, 0f, 0f, 0f, 20f, 14f, 360f, 22f);

                _qualHighBtn = CreateBrassButton(qRow.transform, "QualHighBtn", "高精版 (60fps)",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-268f, 0f), new Vector2(198f, 46f), CardBg, Brass);
                _qualHighBtn.onClick.AddListener(() =>
                {
                    ForgeQualityProfile.ApplyProfile(ForgeVisualProfile.AppHigh, savePref: true);
                    RefreshAllControls();
                    MinimalHudController.Instance?.ShowToast("已切换：高精材质（60fps · HDR + 4xMSAA）");
                });

                _qualLiteBtn = CreateBrassButton(qRow.transform, "QualLiteBtn", "轻量版 (60fps)",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-58f, 0f), new Vector2(198f, 46f), CardBg, Brass);
                _qualLiteBtn.onClick.AddListener(() =>
                {
                    ForgeQualityProfile.ApplyProfile(ForgeVisualProfile.WeChatLite, savePref: true);
                    RefreshAllControls();
                    MinimalHudController.Instance?.ShowToast("已切换：轻量材质（60fps · 流畅省电）");
                });
            }
            else
            {
                Text qsub = AddText(qRow.transform, "Sub", "微信小游戏轻量版（60fps · LDR 稳定渲染）", _font, 14, TextAnchor.LowerLeft, Ember);
                SetAnchored(qsub.rectTransform, 0f, 0f, 0f, 0f, 20f, 16f, 520f, 24f);
            }

            return page;
        }

        private GameObject BuildUpdatePage(Transform parent)
        {
            GameObject page = CreatePageRoot("UpdatePage", parent);

            // Current version card
            GameObject vRow = CreateRowCard(page.transform, -10f, 76f);
            Text vt = AddText(vRow.transform, "VerTitle", $"铁匠造剑铺 · 当前版本 v{Application.version}", _font, 20, TextAnchor.MiddleLeft, Parchment);
            vt.fontStyle = FontStyle.Bold;
            SetAnchored(vt.rectTransform, 0f, 0.5f, 0f, 0.5f, 20f, -14f, 520f, 28f);

            (_autoUpdateBg, _autoUpdateLabel) = CreateToggleRow(page.transform, "启动时自动检查更新", "Android 启动后后台静默检测 GitHub Releases",
                -98f, () =>
                {
                    ForgeSettingsStore.SetAutoCheckUpdate(!ForgeSettingsStore.AutoCheckUpdate);
                    RefreshAllControls();
                });

            // Status + release notes box
            GameObject box = CreateRowCard(page.transform, -186f, 204f);
            _updateStatusText = AddText(box.transform, "Status", "尚未检查更新", _font, 17, TextAnchor.UpperLeft, Ember);
            _updateStatusText.fontStyle = FontStyle.Bold;
            SetAnchored(_updateStatusText.rectTransform, 0f, 1f, 1f, 1f, 20f, -42f, -40f, 28f);
            _updateStatusText.rectTransform.offsetMin = new Vector2(20f, -44f);
            _updateStatusText.rectTransform.offsetMax = new Vector2(-20f, -12f);

            _updateNotesText = AddText(box.transform, "Notes", "点击下方「检查更新」即可拉取最新测试版安装包与更新日志。", _font, 14, TextAnchor.UpperLeft, Parchment);
            _updateNotesText.lineSpacing = 1.24f;
            _updateNotesText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _updateNotesText.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform nRt = _updateNotesText.rectTransform;
            nRt.anchorMin = Vector2.zero;
            nRt.anchorMax = Vector2.one;
            nRt.offsetMin = new Vector2(20f, 44f);
            nRt.offsetMax = new Vector2(-20f, -48f);

            // Download progress bar inside status box
            _progressRow = CreateRect("ProgressRow", box.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 12f), new Vector2(-40f, 24f), new Vector2(0.5f, 0f));
            _progressRow.AddComponent<Image>().color = new Color(0.06f, 0.05f, 0.045f, 0.95f);
            GameObject pFill = CreateRect("Fill", _progressRow.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            _progressFill = pFill.AddComponent<Image>();
            _progressFill.color = Ember;
            _progressLabel = AddText(_progressRow.transform, "Label", "0%", _font, 13, TextAnchor.MiddleCenter, Parchment);
            Stretch(_progressLabel.rectTransform, 4f, 0f, -4f, 0f);
            _progressRow.SetActive(false);

            // Action buttons row
            _primaryUpdateBtn = CreateBrassButton(page.transform, "PrimaryUpdateBtn", "检查更新",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(140f, 34f), new Vector2(260f, 52f), new Color(0.64f, 0.41f, 0.14f, 0.98f), Ember);
            _primaryUpdateLabel = _primaryUpdateBtn.GetComponentInChildren<Text>();
            _primaryUpdateBtn.onClick.AddListener(OnPrimaryUpdateClicked);

            Button browserBtn = CreateBrassButton(page.transform, "BrowserDownloadBtn", "浏览器下载",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-116f, 34f), new Vector2(210f, 52f), CardBg, Brass);
            browserBtn.onClick.AddListener(() => AppUpdateManager.Instance?.OpenDownloadInBrowser());

            return page;
        }

        private void OnPrimaryUpdateClicked()
        {
            var mgr = AppUpdateManager.Instance;
            if (mgr == null) return;
            switch (mgr.State)
            {
                case UpdateState.Downloading:
                    mgr.CancelDownload();
                    break;
                case UpdateState.UpdateAvailable:
                    mgr.StartDownload();
                    break;
                case UpdateState.ReadyToInstall:
                    mgr.InstallDownloadedApk();
                    break;
                case UpdateState.Checking:
                    break;
                default:
                    mgr.CheckForUpdate(silent: false);
                    break;
            }
        }

        private void SwitchTab(int index)
        {
            index = Mathf.Clamp(index, 0, ActiveTabCount - 1);
            _activeTab = index;
            for (int i = 0; i < ActiveTabCount; i++)
            {
                if (_tabPages[i] != null) _tabPages[i].SetActive(i == index);
                if (_tabBtns[i] != null)
                {
                    Image img = _tabBtns[i].GetComponent<Image>();
                    Outline ol = _tabBtns[i].GetComponent<Outline>();
                    bool active = i == index;
                    if (img != null) img.color = active ? new Color(0.55f, 0.37f, 0.14f, 0.98f) : CardBg;
                    if (ol != null) ol.effectColor = active ? Ember : new Color(0.45f, 0.38f, 0.28f, 0.72f);
                }
            }
            if (ShowUpdateTab && index == 2) RefreshUpdateTab();
        }

        private void RefreshAllControls()
        {
            ForgeSettingsStore.EnsureLoaded();
            if (_sensSlider != null) _sensSlider.SetValueWithoutNotify(ForgeSettingsStore.LookSensitivity);
            if (_sensValue != null) _sensValue.text = $"{ForgeSettingsStore.LookSensitivity:0.00}x";

            if (_fovSlider != null) _fovSlider.SetValueWithoutNotify(ForgeSettingsStore.FieldOfView);
            if (_fovValue != null) _fovValue.text = $"{Mathf.RoundToInt(ForgeSettingsStore.FieldOfView)}°";

            ApplyToggleVisual(_invertBg, _invertLabel, ForgeSettingsStore.InvertLookY);
            ApplyToggleVisual(_bobBg, _bobLabel, ForgeSettingsStore.HeadBobEnabled);

            if (_bgmSlider != null) _bgmSlider.SetValueWithoutNotify(ForgeSettingsStore.BgmVolume);
            if (_bgmValue != null) _bgmValue.text = $"{Mathf.RoundToInt(ForgeSettingsStore.BgmVolume * 100f)}%";

            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(ForgeSettingsStore.SfxVolume);
            if (_sfxValue != null) _sfxValue.text = $"{Mathf.RoundToInt(ForgeSettingsStore.SfxVolume * 100f)}%";

            ApplyToggleVisual(_muteBg, _muteLabel, MinimalHudController.AudioMuted);
            if (_autoUpdateBg != null && _autoUpdateLabel != null)
            {
                ApplyToggleVisual(_autoUpdateBg, _autoUpdateLabel, ForgeSettingsStore.AutoCheckUpdate);
            }

            bool isHigh = ForgeQualityProfile.IsHighQuality;
            if (_qualHighBtn != null)
            {
                _qualHighBtn.GetComponent<Image>().color = isHigh ? new Color(0.56f, 0.38f, 0.15f, 0.98f) : CardBg;
                _qualHighBtn.GetComponent<Outline>().effectColor = isHigh ? Ember : new Color(0.45f, 0.38f, 0.28f, 0.7f);
            }
            if (_qualLiteBtn != null)
            {
                _qualLiteBtn.GetComponent<Image>().color = !isHigh ? new Color(0.56f, 0.38f, 0.15f, 0.98f) : CardBg;
                _qualLiteBtn.GetComponent<Outline>().effectColor = !isHigh ? Ember : new Color(0.45f, 0.38f, 0.28f, 0.7f);
            }

            if (ShowUpdateTab) RefreshUpdateTab();
        }

        private void RefreshUpdateTab()
        {
            if (!ShowUpdateTab) return;
            var mgr = AppUpdateManager.Instance;
            if (_updateTabDot != null)
            {
                _updateTabDot.SetActive(mgr != null && mgr.HasUpdateAvailable);
            }
            if (mgr == null || _updateStatusText == null) return;

            _updateStatusText.text = mgr.StatusMessage;
            if (mgr.LatestInfo != null)
            {
                _updateNotesText.text = $"{mgr.LatestInfo.Title}\n{mgr.LatestInfo.ReleaseNotes}";
            }

            bool showProgress = mgr.State == UpdateState.Downloading || mgr.State == UpdateState.ReadyToInstall;
            if (_progressRow != null) _progressRow.SetActive(showProgress);
            if (showProgress && _progressFill != null && _progressLabel != null)
            {
                float frac = mgr.State == UpdateState.ReadyToInstall ? 1f : mgr.DownloadProgress;
                RectTransform frt = _progressFill.rectTransform;
                frt.anchorMin = new Vector2(0f, 0f);
                frt.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
                frt.offsetMin = Vector2.zero;
                frt.offsetMax = Vector2.zero;
                float mbDone = mgr.DownloadedBytes / (1024f * 1024f);
                float mbTotal = mgr.TotalBytes / (1024f * 1024f);
                _progressLabel.text = mbTotal > 0.1f
                    ? $"{Mathf.RoundToInt(frac * 100f)}%  ·  {mbDone:0.0} / {mbTotal:0.0} MB"
                    : $"{Mathf.RoundToInt(frac * 100f)}%";
            }

            if (_primaryUpdateBtn != null && _primaryUpdateLabel != null)
            {
                switch (mgr.State)
                {
                    case UpdateState.Checking:
                        _primaryUpdateBtn.interactable = false;
                        _primaryUpdateLabel.text = "检查中…";
                        break;
                    case UpdateState.UpdateAvailable:
                        _primaryUpdateBtn.interactable = true;
                        _primaryUpdateLabel.text = "立即下载更新";
                        break;
                    case UpdateState.Downloading:
                        _primaryUpdateBtn.interactable = true;
                        _primaryUpdateLabel.text = "取消下载";
                        break;
                    case UpdateState.ReadyToInstall:
                        _primaryUpdateBtn.interactable = true;
                        _primaryUpdateLabel.text = "安装更新";
                        break;
                    default:
                        _primaryUpdateBtn.interactable = true;
                        _primaryUpdateLabel.text = "检查更新";
                        break;
                }
            }
        }

        private static void ApplyToggleVisual(Image bg, Text label, bool isOn)
        {
            if (bg != null) bg.color = isOn ? new Color(0.24f, 0.52f, 0.34f, 0.96f) : new Color(0.22f, 0.19f, 0.17f, 0.95f);
            if (label != null) label.text = isOn ? "已开启" : "已关闭";
        }

        private GameObject CreatePageRoot(string name, Transform parent)
        {
            var go = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            return go;
        }

        private GameObject CreateRowCard(Transform parent, float topY, float height)
        {
            var row = CreateRect("Row", parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, topY), new Vector2(0f, height), new Vector2(0.5f, 1f));
            row.AddComponent<Image>().color = CardBg;
            Outline ol = row.AddComponent<Outline>();
            ol.effectColor = new Color(0.45f, 0.37f, 0.27f, 0.55f);
            ol.effectDistance = new Vector2(1f, -1f);
            return row;
        }

        private (Slider, Text) CreateSliderRow(Transform parent, string title, string subtitle, float topY, float min, float max, bool whole, Action<float> onChanged)
        {
            GameObject row = CreateRowCard(parent, topY, 82f);

            Text t = AddText(row.transform, "Title", title, _font, 19, TextAnchor.UpperLeft, Parchment);
            t.fontStyle = FontStyle.Bold;
            SetAnchored(t.rectTransform, 0f, 1f, 0f, 1f, 20f, -12f, 340f, 32f);

            Text sub = AddText(row.transform, "Sub", subtitle, _font, 13, TextAnchor.LowerLeft, Muted);
            SetAnchored(sub.rectTransform, 0f, 0f, 0f, 0f, 20f, 10f, 360f, 24f);

            // Value readout pill on far right
            GameObject valPill = CreateRect("ValPill", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-56f, 0f), new Vector2(84f, 34f), new Vector2(0.5f, 0.5f));
            valPill.AddComponent<Image>().color = RailBg;
            Text valTxt = AddText(valPill.transform, "Val", "", _font, 16, TextAnchor.MiddleCenter, Ember);
            Stretch(valTxt.rectTransform, 2f, 0f, -2f, 0f);

            // Forge Slider
            GameObject sGo = CreateRect("Slider", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-262f, 0f), new Vector2(300f, 32f), new Vector2(0.5f, 0.5f));
            Slider slider = sGo.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;

            GameObject track = CreateRect("Track", sGo.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 10f), new Vector2(0.5f, 0.5f));
            track.AddComponent<Image>().color = new Color(0.06f, 0.05f, 0.045f, 1f);

            GameObject fillArea = CreateRect("FillArea", sGo.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(-10f, 10f), new Vector2(0.5f, 0.5f));
            GameObject fill = CreateRect("Fill", fillArea.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image fillImg = fill.AddComponent<Image>();
            fillImg.color = Ember;

            GameObject handleArea = CreateRect("HandleArea", sGo.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-18f, 0f), new Vector2(0.5f, 0.5f));
            GameObject handle = CreateRect("Handle", handleArea.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(22f, 30f), new Vector2(0.5f, 0.5f));
            Image hImg = handle.AddComponent<Image>();
            hImg.color = Brass;
            Outline hOl = handle.AddComponent<Outline>();
            hOl.effectColor = Parchment;
            hOl.effectDistance = new Vector2(1f, -1f);

            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = hImg;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));

            return (slider, valTxt);
        }

        private (Image, Text) CreateToggleRow(Transform parent, string title, string subtitle, float topY, Action onToggle)
        {
            GameObject row = CreateRowCard(parent, topY, 74f);

            Text t = AddText(row.transform, "Title", title, _font, 19, TextAnchor.UpperLeft, Parchment);
            t.fontStyle = FontStyle.Bold;
            SetAnchored(t.rectTransform, 0f, 1f, 0f, 1f, 20f, -10f, 440f, 32f);

            Text sub = AddText(row.transform, "Sub", subtitle, _font, 13, TextAnchor.LowerLeft, Muted);
            SetAnchored(sub.rectTransform, 0f, 0f, 0f, 0f, 20f, 10f, 480f, 24f);

            Button btn = CreateBrassButton(row.transform, "ToggleBtn", "已开启",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, 0f), new Vector2(132f, 42f), CardBg, Brass);
            btn.onClick.AddListener(() =>
            {
                WorkshopAudioManager.Instance?.PlayUiClick();
                onToggle?.Invoke();
            });
            return (btn.GetComponent<Image>(), btn.GetComponentInChildren<Text>());
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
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
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = align;
            txt.color = color;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void AddExpandedHitArea(Button btn, float minW, float minH)
        {
            if (btn == null) return;
            GameObject hit = new GameObject("TouchHitArea", typeof(RectTransform), typeof(Image));
            hit.transform.SetParent(btn.transform, false);
            RectTransform rt = hit.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(minW, minH);
            Image img = hit.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.001f);
            img.raycastTarget = true;
        }

        private Button CreateBrassButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color bgCol, Color borderCol)
        {
            var go = CreateRect(name, parent, aMin, aMax, pos, size, new Vector2(0.5f, 0.5f));
            Image bg = go.AddComponent<Image>();
            bg.color = bgCol;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = borderCol;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            go.AddComponent<ButtonPressFeedback>().pressedScale = 0.96f;
            Text txt = AddText(go.transform, "Label", label, _font, 17, TextAnchor.MiddleCenter, Parchment);
            Stretch(txt.rectTransform, 6f, 0f, -6f, 0f);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 13;
            txt.resizeTextMaxSize = 18;
            return btn;
        }
    }
}
