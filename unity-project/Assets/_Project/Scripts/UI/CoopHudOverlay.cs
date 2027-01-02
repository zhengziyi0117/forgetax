using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Multiplayer;
using ForgeTax.Workshop;

namespace ForgeTax.UI
{
    /// <summary>
    /// In-workshop Co-op HUD overlay (visible ONLY while inside a room):
    /// - Top-center room &amp; visiting status pill (room code, players, bell-ready count, ping)
    /// - Left-edge LayoutGroup action stack: 信号 (quick emotes), 串门/回家 (door picker), 亮剑 (3D showcase)
    /// - VisitDoorModal: dark-iron/brass modal triggered from NorthWall_ArchedDoor or HUD button
    /// - Screen-space projected nameplates &amp; showcase/emote bubbles above 3D RemoteBlacksmithAvatars
    /// </summary>
    public sealed class CoopHudOverlay : MonoBehaviour
    {
        private static readonly Color ScrimBg = new Color(0.03f, 0.025f, 0.022f, 0.80f);
        private static readonly Color PanelBg = new Color(0.088f, 0.074f, 0.066f, 0.96f);
        private static readonly Color HeaderBg = new Color(0.066f, 0.056f, 0.050f, 0.98f);
        private static readonly Color RowBg = new Color(0.125f, 0.106f, 0.094f, 0.95f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Ember = new Color(0.91f, 0.72f, 0.38f, 1f);
        private static readonly Color PrimaryCta = new Color(0.722f, 0.478f, 0.157f, 1f);
        private static readonly Color PrimaryBorder = new Color(0.290f, 0.188f, 0.078f, 1f);
        private static readonly Color Crimson = new Color(0.725f, 0.11f, 0.11f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        private static readonly Color Muted = new Color(0.70f, 0.64f, 0.56f, 1f);
        private static readonly Color ReadyGreen = new Color(0.32f, 0.75f, 0.50f, 1f);

        public static CoopHudOverlay Instance { get; private set; }
        public bool IsVisitModalOpen => _visitModalRoot != null && _visitModalRoot.activeSelf;

        private MinimalHudController _hud;
        private GameObject _root;
        private Font _font;
        private Text _roomPillText;
        private Outline _roomPillOutline;
        private GameObject _emotePanel;
        private bool _emotesExpanded;

        private Button _doorBtn;
        private Image _doorBtnBg;
        private Text _doorBtnLabel;
        private Button _showcaseBtn;
        private Image _showcaseBtnBg;
        private Text _showcaseBtnLabel;

        // Visit Door Modal (VerticalLayoutGroup zero-overlap card)
        private GameObject _visitModalRoot;
        private Text _visitSubtitleText;
        private Transform _visitListContainer;
        private float _visitRefreshTimer;

        private readonly Dictionary<string, RectTransform> _nameplates = new Dictionary<string, RectTransform>();
        private RectTransform _canvasRect;

        public static CoopHudOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            CoopHudOverlay overlay = Instance != null ? Instance : hud.GetComponent<CoopHudOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<CoopHudOverlay>();
            overlay._hud = hud;
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenVisitDoorModal()
        {
            if (_hud != null) EnsureBuilt(_hud);
            if (_visitModalRoot == null) return;
            _emotesExpanded = false;
            if (_emotePanel != null) _emotePanel.SetActive(false);
            RebuildVisitList();
            _visitModalRoot.SetActive(true);
            _visitModalRoot.transform.SetAsLastSibling();
        }

        public void CloseVisitDoorModal()
        {
            if (_visitModalRoot != null && _visitModalRoot.activeSelf)
            {
                _visitModalRoot.SetActive(false);
            }
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            _font = ForgeFontProvider.GetFont();
            _canvasRect = hud.GetComponent<RectTransform>();

            _root = new GameObject("CoopHudOverlay", typeof(RectTransform));
            _root.transform.SetParent(hud.transform, false);
            RectTransform rt = _root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            _root.transform.SetSiblingIndex(Mathf.Max(0, hud.transform.childCount - 1));

            // Top-center Room / Visiting / Bell-Ready Pill (below HeldSwordCard & safe area)
            GameObject pillGo = new GameObject("CoopRoomPill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            pillGo.transform.SetParent(_root.transform, false);
            RectTransform prt = pillGo.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 1f); prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -66f);
            prt.sizeDelta = new Vector2(368f, 34f);
            pillGo.GetComponent<Image>().color = PanelBg;
            _roomPillOutline = pillGo.GetComponent<Outline>();
            _roomPillOutline.effectColor = Brass;
            _roomPillOutline.effectDistance = new Vector2(1.4f, -1.4f);
            pillGo.GetComponent<Button>().onClick.AddListener(() => _hud?.OpenCoopLobbyOverlay());
            _roomPillText = AddText(pillGo.transform, "Label", "共锻 · ------", _font, 14, TextAnchor.MiddleCenter, Ember);
            Stretch(_roomPillText.rectTransform, 10f, 3f, -10f, -3f);
            _roomPillText.resizeTextForBestFit = true;
            _roomPillText.resizeTextMinSize = 11;
            _roomPillText.resizeTextMaxSize = 15;

            // Left-edge VerticalLayoutGroup Co-op Action Stack (zero overlap, clear of joystick & right thumb column)
            GameObject stackGo = new GameObject("CoopLeftStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stackGo.transform.SetParent(_root.transform, false);
            RectTransform srt = stackGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0.5f); srt.anchorMax = new Vector2(0f, 0.5f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(20f, 10f);
            srt.sizeDelta = new Vector2(76f, 158f);
            VerticalLayoutGroup stackVlg = stackGo.GetComponent<VerticalLayoutGroup>();
            stackVlg.spacing = 8f;
            stackVlg.childControlWidth = true;
            stackVlg.childControlHeight = true;
            stackVlg.childForceExpandWidth = true;
            stackVlg.childForceExpandHeight = false;

            // 1. Quick Signals button
            CreateLeftStackButton(stackGo.transform, "CoopEmoteToggleBtn", "信号", PanelBg, Brass, Parchment, out _, out _, out _, () =>
            {
                _emotesExpanded = !_emotesExpanded;
                if (_emotePanel != null) _emotePanel.SetActive(_emotesExpanded);
            });

            // 2. Door Visit / Return Home button
            CreateLeftStackButton(stackGo.transform, "CoopDoorBtn", "串门", PanelBg, Brass, Ember, out _doorBtn, out _doorBtnBg, out _doorBtnLabel, () =>
            {
                OpenVisitDoorModal();
            });

            // 3. Showcase Held Sword button
            CreateLeftStackButton(stackGo.transform, "CoopShowcaseBtn", "亮剑", PanelBg, Brass, Parchment, out _showcaseBtn, out _showcaseBtnBg, out _showcaseBtnLabel, () =>
            {
                CoopWorkshopBridge.Instance?.ShowcaseHeldSword();
            });

            // Collapsible Quick Signals flyout panel next to left stack
            _emotePanel = new GameObject("CoopEmotePanel", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
            _emotePanel.transform.SetParent(_root.transform, false);
            RectTransform ert = _emotePanel.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(0f, 0.5f); ert.anchorMax = new Vector2(0f, 0.5f);
            ert.pivot = new Vector2(0f, 0.5f);
            ert.anchoredPosition = new Vector2(104f, 10f);
            ert.sizeDelta = new Vector2(152f, 256f);
            _emotePanel.GetComponent<Image>().color = PanelBg;
            Outline eOl = _emotePanel.GetComponent<Outline>();
            eOl.effectColor = Brass; eOl.effectDistance = new Vector2(1.5f, -1.5f);
            VerticalLayoutGroup vlg = _emotePanel.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            for (int i = 0; i < CoopConstants.QuickEmotes.Length; i++)
            {
                int eid = i;
                GameObject eb = new GameObject($"Emote_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                eb.transform.SetParent(_emotePanel.transform, false);
                eb.GetComponent<Image>().color = RowBg;
                eb.GetComponent<Button>().onClick.AddListener(() =>
                {
                    CoopSessionManager.Instance?.SendQuickEmote(eid);
                    _emotesExpanded = false;
                    _emotePanel.SetActive(false);
                });
                Text et = AddText(eb.transform, "Label", CoopConstants.QuickEmotes[i], _font, 14, TextAnchor.MiddleCenter, Parchment);
                Stretch(et.rectTransform, 8f, 3f, -8f, -3f);
                et.resizeTextForBestFit = true;
                et.resizeTextMinSize = 11;
                et.resizeTextMaxSize = 14;
            }
            _emotePanel.SetActive(false);

            BuildVisitDoorModal();
            _root.SetActive(false);
        }

        private void CreateLeftStackButton(
            Transform parent, string name, string label, Color bg, Color border, Color textColor,
            out Button btn, out Image img, out Text txt, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 46f;

            img = go.GetComponent<Image>();
            img.color = bg;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            btn = go.GetComponent<Button>();
            btn.onClick.AddListener(onClick);

            txt = AddText(go.transform, "Label", label, _font, 16, TextAnchor.MiddleCenter, textColor);
            txt.fontStyle = FontStyle.Bold;
            Stretch(txt.rectTransform, 6f, 3f, -6f, -3f);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 12;
            txt.resizeTextMaxSize = 16;
        }

        private void BuildVisitDoorModal()
        {
            _visitModalRoot = new GameObject("CoopVisitDoorModal", typeof(RectTransform), typeof(Image), typeof(Button));
            _visitModalRoot.transform.SetParent(_root.transform, false);
            RectTransform scRt = _visitModalRoot.GetComponent<RectTransform>();
            Stretch(scRt, 0f, 0f, 0f, 0f);
            Image scrimImg = _visitModalRoot.GetComponent<Image>();
            scrimImg.color = ScrimBg;
            scrimImg.raycastTarget = true;
            Button scrimBtn = _visitModalRoot.GetComponent<Button>();
            scrimBtn.transition = Selectable.Transition.None;
            scrimBtn.onClick.AddListener(CloseVisitDoorModal);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
            card.transform.SetParent(_visitModalRoot.transform, false);
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f); crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(560f, 456f);
            Image cardImg = card.GetComponent<Image>();
            cardImg.color = PanelBg;
            cardImg.raycastTarget = true;
            Outline cardOl = card.GetComponent<Outline>();
            cardOl.effectColor = Brass;
            cardOl.effectDistance = new Vector2(2f, -2f);

            VerticalLayoutGroup cardVlg = card.GetComponent<VerticalLayoutGroup>();
            cardVlg.padding = new RectOffset(0, 0, 0, 14);
            cardVlg.spacing = 10f;
            cardVlg.childControlWidth = true;
            cardVlg.childControlHeight = true;
            cardVlg.childForceExpandWidth = true;
            cardVlg.childForceExpandHeight = false;

            // 4px crimson top forge accent bar
            GameObject accent = new GameObject("TopAccent", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            accent.transform.SetParent(card.transform, false);
            accent.GetComponent<Image>().color = Crimson;
            accent.GetComponent<Image>().raycastTarget = false;
            LayoutElement ale = accent.GetComponent<LayoutElement>();
            ale.minHeight = 4f; ale.preferredHeight = 4f;

            // Header bar
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            header.transform.SetParent(card.transform, false);
            header.GetComponent<Image>().color = HeaderBg;
            header.GetComponent<Image>().raycastTarget = false;
            LayoutElement hle = header.GetComponent<LayoutElement>();
            hle.minHeight = 68f; hle.preferredHeight = 68f;
            VerticalLayoutGroup hvlg = header.GetComponent<VerticalLayoutGroup>();
            hvlg.padding = new RectOffset(18, 18, 8, 8);
            hvlg.spacing = 2f;
            hvlg.childControlWidth = true; hvlg.childControlHeight = true;
            hvlg.childForceExpandWidth = true; hvlg.childForceExpandHeight = false;

            Text title = AddText(header.transform, "Title", "铁匠街 · 推门串门", _font, 22, TextAnchor.MiddleLeft, Parchment);
            title.fontStyle = FontStyle.Bold;
            LayoutElement tle = title.gameObject.AddComponent<LayoutElement>();
            tle.minHeight = 28f; tle.preferredHeight = 28f;

            _visitSubtitleText = AddText(header.transform, "Subtitle", "各自独立工坊 · 全员敲钟同步进下一天 · 可顺剑/亮剑，遗物不可动", _font, 13, TextAnchor.MiddleLeft, Muted);
            _visitSubtitleText.resizeTextForBestFit = true;
            _visitSubtitleText.resizeTextMinSize = 11;
            _visitSubtitleText.resizeTextMaxSize = 13;
            LayoutElement sle = _visitSubtitleText.gameObject.AddComponent<LayoutElement>();
            sle.minHeight = 20f; sle.preferredHeight = 20f;

            // Player Workshop Rows Container
            GameObject listGo = new GameObject("WorkshopList", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            listGo.transform.SetParent(card.transform, false);
            LayoutElement lle = listGo.GetComponent<LayoutElement>();
            lle.flexibleHeight = 1f;
            lle.minHeight = 250f;
            VerticalLayoutGroup lvlg = listGo.GetComponent<VerticalLayoutGroup>();
            lvlg.padding = new RectOffset(16, 16, 4, 4);
            lvlg.spacing = 8f;
            lvlg.childControlWidth = true; lvlg.childControlHeight = true;
            lvlg.childForceExpandWidth = true; lvlg.childForceExpandHeight = false;
            _visitListContainer = listGo.transform;

            // Footer buttons row
            GameObject footer = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            footer.transform.SetParent(card.transform, false);
            LayoutElement fle = footer.GetComponent<LayoutElement>();
            fle.minHeight = 48f; fle.preferredHeight = 48f;
            HorizontalLayoutGroup fhlg = footer.GetComponent<HorizontalLayoutGroup>();
            fhlg.padding = new RectOffset(16, 16, 0, 0);
            fhlg.spacing = 12f;
            fhlg.childControlWidth = true; fhlg.childControlHeight = true;
            fhlg.childForceExpandWidth = true; fhlg.childForceExpandHeight = true;

            CreateModalButton(footer.transform, "LobbyBtn", "房间与联机设置", RowBg, Brass, Parchment, () =>
            {
                CloseVisitDoorModal();
                _hud?.OpenCoopLobbyOverlay();
            });
            CreateModalButton(footer.transform, "CloseBtn", "关闭", PrimaryCta, PrimaryBorder, Parchment, CloseVisitDoorModal);

            _visitModalRoot.SetActive(false);
        }

        private void RebuildVisitList()
        {
            if (_visitListContainer == null) return;
            for (int i = _visitListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_visitListContainer.GetChild(i).gameObject);
            }

            var s = CoopSessionManager.Instance;
            var bridge = CoopWorkshopBridge.Instance;
            if (s == null || !s.IsInRoom) return;

            string currentOwner = bridge != null ? bridge.CurrentWorkshopOwnerId : s.LocalPlayerId;
            if (string.IsNullOrEmpty(currentOwner)) currentOwner = s.LocalPlayerId;

            if (_visitSubtitleText != null)
            {
                string carryHint = bridge != null && bridge.HasCarriedVisitingSword
                    ? " · 手里正拿着剑（推门回家带走 / 丢地上送对方）"
                    : "";
                _visitSubtitleText.text = $"敲钟就绪 {s.ReadyPlayerCount}/{s.Players.Count}{carryHint}";
            }

            // Sort self first so "推门回家" is always immediately reachable at the top
            var ordered = new List<CoopPlayerDto>(s.Players);
            ordered.Sort((a, b) =>
            {
                bool aSelf = a != null && a.playerId == s.LocalPlayerId;
                bool bSelf = b != null && b.playerId == s.LocalPlayerId;
                if (aSelf != bSelf) return aSelf ? -1 : 1;
                return (a != null ? a.slot : 99).CompareTo(b != null ? b.slot : 99);
            });

            for (int i = 0; i < ordered.Count; i++)
            {
                var p = ordered[i];
                if (p == null) continue;
                bool isSelf = p.playerId == s.LocalPlayerId;
                bool isHere = p.playerId == currentOwner;

                GameObject row = new GameObject($"Row_{p.playerId}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                row.transform.SetParent(_visitListContainer, false);
                LayoutElement rle = row.GetComponent<LayoutElement>();
                rle.minHeight = 56f; rle.preferredHeight = 56f;
                Image rImg = row.GetComponent<Image>();
                rImg.color = isHere ? new Color(0.16f, 0.13f, 0.09f, 0.96f) : RowBg;
                rImg.raycastTarget = false;
                Outline rOl = row.GetComponent<Outline>();
                rOl.effectColor = isHere ? Ember : new Color(Brass.r, Brass.g, Brass.b, 0.55f);
                rOl.effectDistance = new Vector2(1.2f, -1.2f);

                HorizontalLayoutGroup rhlg = row.GetComponent<HorizontalLayoutGroup>();
                rhlg.padding = new RectOffset(14, 10, 6, 6);
                rhlg.spacing = 10f;
                rhlg.childControlWidth = true; rhlg.childControlHeight = true;
                rhlg.childForceExpandWidth = false; rhlg.childForceExpandHeight = true;

                // Left text column
                GameObject infoCol = new GameObject("Info", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
                infoCol.transform.SetParent(row.transform, false);
                LayoutElement icle = infoCol.GetComponent<LayoutElement>();
                icle.flexibleWidth = 1f;
                VerticalLayoutGroup icvlg = infoCol.GetComponent<VerticalLayoutGroup>();
                icvlg.spacing = 2f;
                icvlg.childControlWidth = true; icvlg.childControlHeight = true;
                icvlg.childForceExpandWidth = true; icvlg.childForceExpandHeight = false;

                string roleTag = isSelf ? "（自己工坊）" : (p.isHost ? "（房主）" : "");
                Text nameTxt = AddText(infoCol.transform, "Name", $"{p.nickname}{roleTag}", _font, 17, TextAnchor.MiddleLeft, Parchment);
                nameTxt.fontStyle = FontStyle.Bold;
                LayoutElement nle = nameTxt.gameObject.AddComponent<LayoutElement>();
                nle.minHeight = 23f; nle.preferredHeight = 23f;

                int day = p.day > 0 ? p.day : 1;
                string bellText = p.bellReady ? "已敲钟就绪" : "锻造中";
                string locText = "";
                if (!string.IsNullOrEmpty(p.workshopOwnerId) && p.workshopOwnerId != p.playerId)
                {
                    var hostDto = s.GetPlayerById(p.workshopOwnerId);
                    string where = hostDto != null ? hostDto.nickname : "别人";
                    locText = $" · 正在 {where} 家串门";
                }
                Text metaTxt = AddText(infoCol.transform, "Meta", $"第 {day} 天 · {p.swordCount} 把剑 · {bellText}{locText}", _font, 13, TextAnchor.MiddleLeft, p.bellReady ? ReadyGreen : Muted);
                metaTxt.resizeTextForBestFit = true;
                metaTxt.resizeTextMinSize = 10;
                metaTxt.resizeTextMaxSize = 13;
                LayoutElement mle = metaTxt.gameObject.AddComponent<LayoutElement>();
                mle.minHeight = 18f; mle.preferredHeight = 18f;

                // Right action button
                string targetId = p.playerId;
                string btnLabel = isHere ? "当前所在" : (isSelf ? "推门回家" : "推门串门");
                Color btnBg = isHere ? HeaderBg : (isSelf ? PrimaryCta : new Color(0.20f, 0.16f, 0.12f, 0.98f));
                Color btnBorder = isHere ? Muted : (isSelf ? PrimaryBorder : Brass);
                Button actBtn = CreateModalButton(row.transform, "GoBtn", btnLabel, btnBg, btnBorder, isHere ? Muted : Parchment, () =>
                {
                    CloseVisitDoorModal();
                    if (isSelf) CoopWorkshopBridge.Instance?.ReturnHome("已推门回到自己的工坊");
                    else CoopWorkshopBridge.Instance?.VisitWorkshop(targetId);
                });
                actBtn.interactable = !isHere;
                LayoutElement ble = actBtn.gameObject.AddComponent<LayoutElement>();
                ble.minWidth = 116f; ble.preferredWidth = 116f;
            }
        }

        private Button CreateModalButton(Transform parent, string name, string label, Color bg, Color border, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = border; ol.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            Text t = AddText(go.transform, "Label", label, _font, 16, TextAnchor.MiddleCenter, textColor);
            t.fontStyle = FontStyle.Bold;
            Stretch(t.rectTransform, 10f, 3f, -10f, -3f);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = 16;
            return btn;
        }

        private void LateUpdate()
        {
            if (_root == null) return;
            var s = CoopSessionManager.Instance;
            bool hideForMenu = _hud != null && _hud.IsMainMenuOrCodexOpen;
            bool active = s != null && s.IsInRoom && !hideForMenu;
            if (_root.activeSelf != active)
            {
                _root.SetActive(active);
                if (!active) CloseVisitDoorModal();
            }
            if (!active) return;

            var bridge = CoopWorkshopBridge.Instance;
            bool visiting = bridge != null && bridge.IsVisitingTeammate;
            bool hasHeldSword = bridge != null && bridge.GetLocalHeldSwordForDisplay() != null;

            if (_roomPillText != null)
            {
                string ping = s.HasPing ? $"{Mathf.RoundToInt(s.PingMs)}ms" : "...";
                int ready = s.ReadyPlayerCount;
                int total = Mathf.Max(1, s.Players.Count);
                if (visiting)
                {
                    _roomPillText.text = $"串门：{bridge.CurrentWorkshopOwnerName}工坊 · 敲钟 {ready}/{total}";
                    _roomPillText.color = Ember;
                    if (_roomPillOutline != null) _roomPillOutline.effectColor = Ember;
                }
                else
                {
                    _roomPillText.text = $"共锻 {s.RoomCode} · {total}/4 · 敲钟 {ready}/{total} · {ping}";
                    _roomPillText.color = ready > 0 ? ReadyGreen : Ember;
                    if (_roomPillOutline != null) _roomPillOutline.effectColor = Brass;
                }
            }

            if (_doorBtnLabel != null && _doorBtnBg != null)
            {
                _doorBtnLabel.text = visiting ? "回家" : "串门";
                _doorBtnBg.color = visiting ? PrimaryCta : PanelBg;
                _doorBtnLabel.color = visiting ? Parchment : Ember;
            }

            if (_showcaseBtn != null && _showcaseBtnBg != null && _showcaseBtnLabel != null)
            {
                _showcaseBtn.interactable = hasHeldSword;
                _showcaseBtnBg.color = hasHeldSword ? new Color(0.24f, 0.17f, 0.08f, 0.96f) : new Color(0.08f, 0.07f, 0.06f, 0.72f);
                _showcaseBtnLabel.color = hasHeldSword ? Ember : Muted;
            }

            if (IsVisitModalOpen)
            {
                _visitRefreshTimer -= Time.unscaledDeltaTime;
                if (_visitRefreshTimer <= 0f)
                {
                    _visitRefreshTimer = 0.75f;
                    RebuildVisitList();
                }
            }

            UpdateNameplates();
        }

        private void UpdateNameplates()
        {
            var bridge = CoopWorkshopBridge.Instance;
            Camera cam = Camera.main;
            if (bridge == null || cam == null || _canvasRect == null) return;

            var seen = new HashSet<string>();
            foreach (var kv in bridge.Avatars)
            {
                var av = kv.Value;
                if (av == null) continue;
                seen.Add(kv.Key);

                if (!_nameplates.TryGetValue(kv.Key, out RectTransform np) || np == null)
                {
                    GameObject go = new GameObject($"Nameplate_{kv.Key}", typeof(RectTransform), typeof(Image), typeof(Outline));
                    go.transform.SetParent(_root.transform, false);
                    go.transform.SetAsFirstSibling();
                    go.GetComponent<Image>().color = new Color(0.08f, 0.065f, 0.055f, 0.88f);
                    go.GetComponent<Image>().raycastTarget = false;
                    Outline ol = go.GetComponent<Outline>();
                    ol.effectColor = av.AccentColor; ol.effectDistance = new Vector2(1.2f, -1.2f);
                    np = go.GetComponent<RectTransform>();
                    np.sizeDelta = new Vector2(138f, 28f);
                    Text t = AddText(go.transform, "Label", av.Nickname, _font, 13, TextAnchor.MiddleCenter, Parchment);
                    Stretch(t.rectTransform, 6f, 0f, -6f, 0f);
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 10;
                    t.resizeTextMaxSize = 13;
                    _nameplates[kv.Key] = np;
                }

                Vector3 sp = cam.WorldToScreenPoint(av.HeadWorldPosition);
                bool visible = !IsVisitModalOpen && sp.z > 0.25f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
                np.gameObject.SetActive(visible);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, null, out Vector2 localPt))
                {
                    np.anchoredPosition = localPt;
                    Text lbl = np.GetComponentInChildren<Text>(true);
                    if (lbl != null)
                    {
                        bool hasEmote = !string.IsNullOrEmpty(av.ActiveEmoteText);
                        lbl.text = hasEmote ? av.ActiveEmoteText : av.Nickname;
                        lbl.color = hasEmote ? Ember : Parchment;
                        np.sizeDelta = new Vector2(hasEmote ? 236f : 124f, hasEmote ? 34f : 26f);
                    }
                }
            }

            var stale = new List<string>();
            foreach (var kv in _nameplates)
            {
                if (!seen.Contains(kv.Key)) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                if (_nameplates[stale[i]] != null) Destroy(_nameplates[stale[i]].gameObject);
                _nameplates.Remove(stale[i]);
            }
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, t);
        }

        private static Text AddText(Transform parent, string name, string content, Font font, int size, TextAnchor align, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = align;
            t.color = color; t.text = content; t.raycastTarget = false;
            return t;
        }
    }
}
