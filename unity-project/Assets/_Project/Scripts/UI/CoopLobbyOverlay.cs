using System;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Multiplayer;
using ForgeTax.Platform;

namespace ForgeTax.UI
{
    /// <summary>
    /// Forge-themed 2-4 player Co-op Forge Lobby modal matching SettingsOverlay &amp; ComplianceOverlay.
    /// Zero free-text chat (WeChat MiniGame compliant), live Ping/RTT display, room code copy,
    /// and one-click LAN / custom WSS endpoint configuration.
    /// </summary>
    public sealed class CoopLobbyOverlay : MonoBehaviour
    {
        private static readonly Color DimBg = new Color(0.03f, 0.025f, 0.022f, 0.80f);
        private static readonly Color PanelBg = new Color(0.088f, 0.074f, 0.066f, 0.98f);
        private static readonly Color RailBg = new Color(0.066f, 0.056f, 0.050f, 0.98f);
        private static readonly Color CardBg = new Color(0.125f, 0.106f, 0.094f, 0.95f);
        private static readonly Color Brass = new Color(0.77f, 0.60f, 0.29f, 1f);
        private static readonly Color Ember = new Color(0.91f, 0.72f, 0.38f, 1f);
        private static readonly Color PrimaryFill = new Color(0.722f, 0.478f, 0.157f, 1f);
        private static readonly Color DangerFill = new Color(0.28f, 0.10f, 0.09f, 0.96f);
        private static readonly Color DangerBorder = new Color(0.72f, 0.28f, 0.24f, 1f);
        private static readonly Color Crimson = new Color(0.725f, 0.11f, 0.11f, 1f);
        private static readonly Color Parchment = new Color(0.96f, 0.91f, 0.84f, 1f);
        private static readonly Color Muted = new Color(0.70f, 0.64f, 0.56f, 1f);
        private static readonly Color OkGreen = new Color(0.32f, 0.84f, 0.54f, 1f);

        public static CoopLobbyOverlay Instance { get; private set; }

        public Action OnClosed;
        public Action OnEnterWorkshop;
        public bool IsOpen => _root != null && _root.activeSelf;

        private GameObject _root;
        private Font _font;
        private bool _subscribed;

        private Text _statusPillText;
        private Image _statusPillBorderImg;
        private InputField _nickInput;
        private InputField _urlInput;
        private InputField _joinCodeInput;
        private Text _roomCodeText;
        private Text _statusFooterText;
        private Transform _rosterContainer;
        private Button _enterBtn;
        private Button _leaveBtn;
        private Button _connectBtn;
        private Text _connectBtnLabel;

        public static CoopLobbyOverlay EnsureOn(MinimalHudController hud)
        {
            if (hud == null) return null;
            CoopLobbyOverlay overlay = Instance != null ? Instance : hud.GetComponent<CoopLobbyOverlay>();
            if (overlay == null) overlay = hud.gameObject.AddComponent<CoopLobbyOverlay>();
            overlay.EnsureBuilt(hud);
            return overlay;
        }

        public void Show()
        {
            ForgeSettingsStore.EnsureLoaded();
            CoopSessionManager.Ensure();
            EnsureBuilt(MinimalHudController.Instance);
            if (_root == null) return;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            if (_nickInput != null) _nickInput.text = ForgeSettingsStore.PlayerNickname;
            if (_urlInput != null) _urlInput.text = ForgeSettingsStore.CoopServerUrl;
            Subscribe(true);
            RefreshUi();
        }

        public void Hide()
        {
            Subscribe(false);
            if (_root == null || !_root.activeSelf) return;
            _root.SetActive(false);
            OnClosed?.Invoke();
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            Subscribe(false);
            if (Instance == this) Instance = null;
        }

        private void Subscribe(bool sub)
        {
            if (sub == _subscribed) return;
            _subscribed = sub;
            var s = CoopSessionManager.Instance;
            if (s == null) return;
            if (sub)
            {
                s.OnStateChanged += RefreshUi;
                s.OnErrorReceived += OnSessionError;
            }
            else
            {
                s.OnStateChanged -= RefreshUi;
                s.OnErrorReceived -= OnSessionError;
            }
        }

        private void OnSessionError(string msg)
        {
            if (_statusFooterText != null) _statusFooterText.text = msg;
            MinimalHudController.Instance?.ShowToast(msg);
        }

        private void EnsureBuilt(MinimalHudController hud)
        {
            if (_root != null) return;
            Transform parent = hud != null ? hud.transform : transform;
            _font = ForgeFontProvider.GetFont();

            _root = CreateRect("CoopLobbyOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image dim = _root.AddComponent<Image>();
            dim.color = DimBg;
            dim.raycastTarget = true;

            GameObject card = CreateRect("CoopLobbyCard", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 570f), new Vector2(0.5f, 0.5f));
            card.AddComponent<Image>().color = PanelBg;
            Outline ol = card.AddComponent<Outline>();
            ol.effectColor = Brass;
            ol.effectDistance = new Vector2(2f, -2f);

            // Top crimson accent bar
            GameObject topAccent = CreateRect("TopAccent", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 4f), new Vector2(0.5f, 1f));
            Image taImg = topAccent.AddComponent<Image>();
            taImg.color = Crimson;
            taImg.raycastTarget = false;

            // Header bar (64px)
            GameObject header = CreateRect("Header", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(0f, 64f), new Vector2(0.5f, 1f));
            header.AddComponent<Image>().color = RailBg;

            Text title = AddText(header.transform, "Title", "多人共锻工坊", _font, 26, TextAnchor.MiddleLeft, Parchment);
            title.fontStyle = FontStyle.Bold;
            SetStretch(title.rectTransform, 26f, 0f, -340f, 0f);

            // Status / Ping pill
            GameObject pill = CreateRect("StatusPill", header.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-148f, 0f), new Vector2(180f, 32f), new Vector2(1f, 0.5f));
            pill.AddComponent<Image>().color = new Color(0.14f, 0.11f, 0.09f, 0.96f);
            _statusPillBorderImg = pill.GetComponent<Image>();
            Outline pOl = pill.AddComponent<Outline>();
            pOl.effectColor = Brass;
            pOl.effectDistance = new Vector2(1f, -1f);
            _statusPillText = AddText(pill.transform, "Label", "未连接", _font, 14, TextAnchor.MiddleCenter, Muted);
            SetStretch(_statusPillText.rectTransform, 6f, 0f, -6f, 0f);
            _statusPillText.resizeTextForBestFit = true;
            _statusPillText.resizeTextMinSize = 11;
            _statusPillText.resizeTextMaxSize = 14;

            Button closeBtn = CreateButton(header.transform, "CloseBtn", ForgeUiText.CodexBack, CardBg, Brass, Parchment, 18);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f); cRt.anchorMax = new Vector2(1f, 0.5f); cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-20f, 0f); cRt.sizeDelta = new Vector2(108f, 42f);
            closeBtn.onClick.AddListener(Hide);

            // Body vertical layout stack
            GameObject stack = CreateRect("BodyStack", card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            SetStretch(stack.GetComponent<RectTransform>(), 24f, 18f, -24f, -80f);
            VerticalLayoutGroup vlg = stack.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Row 1: Config bar (Nickname + Server URL + Connect)
            GameObject cfgRow = CreateHRow("ConfigRow", stack.transform, 48f, 10f);
            _nickInput = CreateInputField(cfgRow.transform, "NickInput", "昵称", ForgeSettingsStore.PlayerNickname, 170f, false);
            _nickInput.onEndEdit.AddListener(v => ForgeSettingsStore.SetPlayerNickname(v));

            _urlInput = CreateInputField(cfgRow.transform, "UrlInput", "wss://... 或 ws://IP:8787/ws", ForgeSettingsStore.CoopServerUrl, 0f, true);
            _urlInput.onEndEdit.AddListener(v => ForgeSettingsStore.SetCoopServerUrl(v));

            _connectBtn = CreateButton(cfgRow.transform, "ConnectBtn", "连接", PrimaryFill, Ember, Color.white, 17);
            LayoutElement cbLe = _connectBtn.gameObject.AddComponent<LayoutElement>();
            cbLe.preferredWidth = 104f; cbLe.minWidth = 96f;
            _connectBtnLabel = _connectBtn.GetComponentInChildren<Text>(true);
            _connectBtn.onClick.AddListener(OnConnectToggleClicked);

            // Row 2: Two-column Create / Join cards
            GameObject cols = CreateHRow("PanelsRow", stack.transform, 212f, 16f);

            // Left card: Create room
            GameObject createCard = CreatePanelCard("CreateCard", cols.transform);
            AddFlowText(createCard.transform, "CHead", "创建共锻房间（最多 4 人）", 20, FontStyle.Bold, Ember, 28f);
            AddFlowText(createCard.transform, "CDesc", "支持 2–4 人同屏 3D 挥锤协作、1.8 秒延迟补偿【双锤合鸣】（+8% 成功/大成率 & 双倍入神充能）与合斩终局巨龙。", 14, FontStyle.Normal, Muted, 46f);

            GameObject codeBox = CreateHRow("RoomCodeRow", createCard.transform, 48f, 10f);
            _roomCodeText = AddText(codeBox.transform, "RoomCode", "房间码：------", _font, 24, TextAnchor.MiddleLeft, Parchment);
            _roomCodeText.fontStyle = FontStyle.Bold;
            LayoutElement rcLe = _roomCodeText.gameObject.AddComponent<LayoutElement>();
            rcLe.flexibleWidth = 1f;
            Button copyBtn = CreateButton(codeBox.transform, "CopyCodeBtn", "复制", CardBg, Brass, Parchment, 16);
            LayoutElement cpLe = copyBtn.gameObject.AddComponent<LayoutElement>();
            cpLe.preferredWidth = 84f;
            copyBtn.onClick.AddListener(OnCopyCodeClicked);

            Button createBtn = CreateButton(createCard.transform, "CreateRoomBtn", "创建房间", PrimaryFill, Ember, Color.white, 20);
            LayoutElement crLe = createBtn.gameObject.AddComponent<LayoutElement>();
            crLe.preferredHeight = 48f; crLe.minHeight = 48f;
            createBtn.onClick.AddListener(() =>
            {
                SaveInputs();
                CoopSessionManager.Ensure().CreateRoom(_nickInput.text);
            });

            // Right card: Join room
            GameObject joinCard = CreatePanelCard("JoinCard", cols.transform);
            AddFlowText(joinCard.transform, "JHead", "加入好友房间", 20, FontStyle.Bold, Ember, 28f);
            AddFlowText(joinCard.transform, "JDesc", "输入房主提供的 6 位房间码；若使用 Cloudflare 节点延迟较高，游戏内会自动启用延迟补偿。", 14, FontStyle.Normal, Muted, 46f);

            _joinCodeInput = CreateInputField(joinCard.transform, "JoinCodeInput", "输入 6 位房间码（如 HTRM59）", "", 0f, false);
            _joinCodeInput.characterLimit = 6;
            _joinCodeInput.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;

            Button joinBtn = CreateButton(joinCard.transform, "JoinRoomBtn", "加入房间", CardBg, Brass, Parchment, 20);
            LayoutElement jrLe = joinBtn.gameObject.AddComponent<LayoutElement>();
            jrLe.preferredHeight = 48f; jrLe.minHeight = 48f;
            joinBtn.onClick.AddListener(() =>
            {
                SaveInputs();
                CoopSessionManager.Ensure().JoinRoom(_joinCodeInput.text, _nickInput.text);
            });

            // Row 3: Roster panel (110px)
            GameObject rosterBox = CreatePanelCard("RosterCard", stack.transform);
            rosterBox.GetComponent<LayoutElement>().preferredHeight = 110f;
            rosterBox.GetComponent<LayoutElement>().minHeight = 104f;
            AddFlowText(rosterBox.transform, "RHead", "工坊队友（1–4 人）", 16, FontStyle.Bold, Parchment, 24f);
            GameObject rRow = CreateHRow("RosterRow", rosterBox.transform, 52f, 10f);
            _rosterContainer = rRow.transform;

            // Row 4: Footer status + action buttons
            GameObject footRow = CreateHRow("FooterRow", stack.transform, 48f, 12f);
            _statusFooterText = AddText(footRow.transform, "StatusText", "提示：局域网可填 ws://电脑IP:8787/ws；正式服推荐微信云托管", _font, 14, TextAnchor.MiddleLeft, Muted);
            _statusFooterText.resizeTextForBestFit = true;
            _statusFooterText.resizeTextMinSize = 11;
            _statusFooterText.resizeTextMaxSize = 14;
            _statusFooterText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _leaveBtn = CreateButton(footRow.transform, "LeaveRoomBtn", "离开房间", DangerFill, DangerBorder, new Color(1f, 0.88f, 0.86f, 1f), 17);
            _leaveBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 124f;
            _leaveBtn.onClick.AddListener(() => CoopSessionManager.Ensure().LeaveRoom());

            _enterBtn = CreateButton(footRow.transform, "EnterWorkshopBtn", "进入工坊共锻", PrimaryFill, Ember, Color.white, 19);
            _enterBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 176f;
            _enterBtn.onClick.AddListener(() =>
            {
                Hide();
                OnEnterWorkshop?.Invoke();
            });

            _root.SetActive(false);
        }

        private void SaveInputs()
        {
            if (_nickInput != null) ForgeSettingsStore.SetPlayerNickname(_nickInput.text);
            if (_urlInput != null) ForgeSettingsStore.SetCoopServerUrl(_urlInput.text);
        }

        private void OnConnectToggleClicked()
        {
            var s = CoopSessionManager.Ensure();
            if (s.IsConnected)
            {
                s.Disconnect();
            }
            else
            {
                SaveInputs();
                s.Connect(_urlInput.text);
            }
        }

        private void OnCopyCodeClicked()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom)
            {
                MinimalHudController.Instance?.ShowToast("请先创建或加入一个房间");
                return;
            }
            GUIUtility.systemCopyBuffer = s.RoomCode;
            MinimalHudController.Instance?.ShowToast($"已复制房间码：{s.RoomCode}");
        }

        private void RefreshUi()
        {
            var s = CoopSessionManager.Instance;
            if (s == null) return;

            if (_statusPillText != null)
            {
                if (s.IsConnected)
                {
                    _statusPillText.text = s.HasPing ? $"在线 · {Mathf.RoundToInt(s.PingMs)}ms" : "在线 · 测速中";
                    _statusPillText.color = OkGreen;
                }
                else if (s.ConnectionState == CoopConnectionState.Connecting || s.ConnectionState == CoopConnectionState.Reconnecting)
                {
                    _statusPillText.text = "连接中...";
                    _statusPillText.color = Ember;
                }
                else
                {
                    _statusPillText.text = "未连接";
                    _statusPillText.color = Muted;
                }
            }

            if (_connectBtnLabel != null)
                _connectBtnLabel.text = s.IsConnected ? "断开" : "连接";

            if (_roomCodeText != null)
                _roomCodeText.text = s.IsInRoom ? $"房间码：{s.RoomCode}" : "房间码：------";

            if (_statusFooterText != null && !string.IsNullOrEmpty(s.StatusMessage))
                _statusFooterText.text = s.StatusMessage;

            if (_leaveBtn != null) _leaveBtn.gameObject.SetActive(s.IsInRoom);
            if (_enterBtn != null) _enterBtn.gameObject.SetActive(s.IsInRoom);

            if (_rosterContainer != null)
            {
                for (int i = _rosterContainer.childCount - 1; i >= 0; i--)
                    Destroy(_rosterContainer.GetChild(i).gameObject);

                for (int slot = 0; slot < CoopConstants.MaxPlayers; slot++)
                {
                    CoopPlayerDto p = slot < s.Players.Count ? s.Players[slot] : null;
                    GameObject chip = new GameObject($"Slot_{slot}", typeof(RectTransform), typeof(Image), typeof(Outline));
                    chip.transform.SetParent(_rosterContainer, false);
                    chip.GetComponent<Image>().color = p != null ? new Color(0.16f, 0.13f, 0.11f, 0.96f) : new Color(0.10f, 0.085f, 0.075f, 0.55f);
                    Color accent = p != null ? CoopConstants.GetSlotColor(p.slot) : new Color(Brass.r, Brass.g, Brass.b, 0.25f);
                    Outline cOl = chip.GetComponent<Outline>();
                    cOl.effectColor = accent;
                    cOl.effectDistance = new Vector2(1.5f, -1.5f);

                    string label = p != null
                        ? $"{p.nickname}{(p.isHost ? " [房主]" : "")}{(p.playerId == s.LocalPlayerId ? " (你)" : "")}"
                        : "空位等待加入";
                    Text t = AddText(chip.transform, "Label", label, _font, 14, TextAnchor.MiddleCenter, p != null ? Parchment : Muted);
                    SetStretch(t.rectTransform, 8f, 2f, -8f, -2f);
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 11;
                    t.resizeTextMaxSize = 14;
                }
            }
        }

        private GameObject CreatePanelCard(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = CardBg;
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(Brass.r, Brass.g, Brass.b, 0.55f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            VerticalLayoutGroup v = go.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(16, 16, 12, 12);
            v.spacing = 10f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return go;
        }

        private InputField CreateInputField(Transform parent, string name, string placeholder, string initial, float fixedWidth, bool flex)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(InputField), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            Image bg = go.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.05f, 0.045f, 0.98f);
            Outline ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(Brass.r, Brass.g, Brass.b, 0.65f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (fixedWidth > 0f) { le.preferredWidth = fixedWidth; le.minWidth = fixedWidth; }
            if (flex) le.flexibleWidth = 1f;

            Text txt = AddText(go.transform, "Text", initial ?? "", _font, 16, TextAnchor.MiddleLeft, Parchment);
            SetStretch(txt.rectTransform, 12f, 4f, -12f, -4f);
            txt.supportRichText = false;
            txt.raycastTarget = true;

            Text ph = AddText(go.transform, "Placeholder", placeholder, _font, 15, TextAnchor.MiddleLeft, Muted);
            SetStretch(ph.rectTransform, 12f, 4f, -12f, -4f);

            InputField field = go.GetComponent<InputField>();
            field.textComponent = txt;
            field.placeholder = ph;
            field.text = initial ?? "";
            field.targetGraphic = bg;
            return field;
        }

        private Button CreateButton(Transform parent, string name, string label, Color fill, Color border, Color textColor, int maxFontSize)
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

            Text t = AddText(go.transform, "Label", label, _font, maxFontSize, TextAnchor.MiddleCenter, textColor);
            t.fontStyle = maxFontSize >= 19 ? FontStyle.Bold : FontStyle.Normal;
            SetStretch(t.rectTransform, 8f, 3f, -8f, -3f);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = maxFontSize;
            return btn;
        }

        private void AddFlowText(Transform parent, string name, string content, int size, FontStyle style, Color color, float h)
        {
            Text t = AddText(parent, name, content, _font, size, TextAnchor.MiddleLeft, color);
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            LayoutElement le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h; le.minHeight = h;
        }

        private static GameObject CreateHRow(string name, Transform parent, float height, float spacing)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            HorizontalLayoutGroup h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            return row;
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            if (aMin != aMax) { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
            return go;
        }

        private static void SetStretch(RectTransform rt, float l, float b, float r, float t)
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
