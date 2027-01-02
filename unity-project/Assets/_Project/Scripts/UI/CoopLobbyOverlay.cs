using System;
using UnityEngine;
using UnityEngine.UI;
using ForgeTax.Multiplayer;
using ForgeTax.Platform;

namespace ForgeTax.UI
{
    /// <summary>
    /// Zero-deployment Co-op Forge Lobby modal (940 x 590, dark-iron / burnished-brass / crimson theme):
    /// - Android/Desktop: 1-tap in-app Dual-Stack (IPv6 + IPv4) local host + UDP LAN auto-discovery + ft:// invite codes.
    /// - WeChat MiniGame: seamlessly falls back to WSS cloud relay room creation/join.
    /// - Zero free-text chat (WeChat MiniGame compliant).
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
        private InputField _nickInput;
        private InputField _urlInput;
        private InputField _joinInput;
        private Text _hostInfoText;
        private Button _hostPrimaryBtn;
        private Text _hostPrimaryLabel;
        private Button _hostLocalBtn;
        private Text _hostLocalLabel;
        private Button _copyLanBtn;
        private Text _copyLanLabel;
        private Button _copyV6Btn;
        private Text _copyV6Label;
        private Transform _lanListContainer;
        private Text _statusFooterText;
        private Transform _rosterContainer;
        private Button _enterBtn;
        private Button _leaveBtn;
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
            if (EmbeddedCoopHostServer.IsSupportedOnCurrentPlatform)
            {
                EmbeddedCoopHostServer.Ensure().RefreshLocalAddresses();
            }
            if (CoopLanDiscovery.IsSupportedOnCurrentPlatform)
            {
                CoopLanDiscovery.Ensure().StartListening();
            }
            EnsureBuilt(MinimalHudController.Instance);
            if (_root == null) return;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            if (_nickInput != null) _nickInput.text = ForgeSettingsStore.PlayerNickname;
            if (_urlInput != null) _urlInput.text = ForgeSettingsStore.CoopServerUrl;
            Subscribe(true);
            RefreshUi();
            RefreshLanList();
        }

        public void Hide()
        {
            Subscribe(false);
            if (CoopLanDiscovery.IsSupportedOnCurrentPlatform && CoopLanDiscovery.Instance != null)
            {
                CoopLanDiscovery.Instance.StopListening();
            }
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
            if (s != null)
            {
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
            var d = CoopLanDiscovery.Instance;
            if (d != null)
            {
                if (sub) d.OnRoomsChanged += RefreshLanList;
                else d.OnRoomsChanged -= RefreshLanList;
            }
            var h = EmbeddedCoopHostServer.Instance;
            if (h != null)
            {
                if (sub) h.OnAddressesUpdated += RefreshUi;
                else h.OnAddressesUpdated -= RefreshUi;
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

            GameObject card = CreateRect("CoopLobbyCard", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940f, 590f), new Vector2(0.5f, 0.5f));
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
            SetStretch(title.rectTransform, 26f, 0f, -380f, 0f);

            // Status / Ping pill
            GameObject pill = CreateRect("StatusPill", header.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-148f, 0f), new Vector2(214f, 32f), new Vector2(1f, 0.5f));
            pill.AddComponent<Image>().color = new Color(0.14f, 0.11f, 0.09f, 0.96f);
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

            // Main vertical layout stack
            GameObject stack = CreateRect("BodyStack", card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            SetStretch(stack.GetComponent<RectTransform>(), 24f, 16f, -24f, -80f);
            VerticalLayoutGroup vlg = stack.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Row 1: Nickname + optional custom server URL (supports IPv4 / [IPv6] / wss)
            GameObject cfgRow = CreateHRow("ConfigRow", stack.transform, 46f, 10f);
            _nickInput = CreateInputField(cfgRow.transform, "NickInput", "昵称", ForgeSettingsStore.PlayerNickname, 160f, false);
            _nickInput.onEndEdit.AddListener(v => ForgeSettingsStore.SetPlayerNickname(v));

            _urlInput = CreateInputField(cfgRow.transform, "UrlInput", "可选自建服：IPv4 / [IPv6] / wss://...", ForgeSettingsStore.CoopServerUrl, 0f, true);
            _urlInput.onEndEdit.AddListener(v => ForgeSettingsStore.SetCoopServerUrl(CoopSessionManager.NormalizeServerUrl(v)));

            Button connectBtn = CreateButton(cfgRow.transform, "ConnectBtn", "连接", CardBg, Brass, Parchment, 16);
            LayoutElement cbLe = connectBtn.gameObject.AddComponent<LayoutElement>();
            cbLe.preferredWidth = 96f; cbLe.minWidth = 90f;
            _connectBtnLabel = connectBtn.GetComponentInChildren<Text>(true);
            connectBtn.onClick.AddListener(OnConnectToggleClicked);

            // Row 2: Two-column primary flow (256px)
            GameObject cols = CreateHRow("PanelsRow", stack.transform, 256f, 16f);

            // Left Card: Cloud Relay Room (443 WSS, works without IPv6) + Local Direct Host (LAN / IPv6)
            GameObject hostCard = CreatePanelCard("HostCard", cols.transform);
            bool canHostLocal = EmbeddedCoopHostServer.IsSupportedOnCurrentPlatform;
            AddFlowText(hostCard.transform, "CHead",
                canHostLocal ? "创建共锻工坊（云端免 IPv6 / 本机直连）" : "创建共锻房间（最多 4 人）",
                18, FontStyle.Bold, Ember, 28f);

            if (canHostLocal)
            {
                GameObject hostBtnRow = CreateHRow("HostBtnRow", hostCard.transform, 48f, 8f);
                _hostPrimaryBtn = CreateButton(hostBtnRow.transform, "HostPrimaryBtn",
                    "云端建房（免 IPv6）", PrimaryFill, Ember, Color.white, 16);
                _hostPrimaryLabel = _hostPrimaryBtn.GetComponentInChildren<Text>(true);
                _hostPrimaryBtn.onClick.AddListener(OnHostPrimaryClicked);

                _hostLocalBtn = CreateButton(hostBtnRow.transform, "HostLocalBtn",
                    "本机直连开服", CardBg, Brass, Parchment, 15);
                _hostLocalLabel = _hostLocalBtn.GetComponentInChildren<Text>(true);
                _hostLocalBtn.onClick.AddListener(OnHostLocalClicked);
            }
            else
            {
                _hostPrimaryBtn = CreateButton(hostCard.transform, "HostPrimaryBtn",
                    "创建房间", PrimaryFill, Ember, Color.white, 19);
                LayoutElement hpLe = _hostPrimaryBtn.gameObject.AddComponent<LayoutElement>();
                hpLe.preferredHeight = 48f; hpLe.minHeight = 48f;
                _hostPrimaryLabel = _hostPrimaryBtn.GetComponentInChildren<Text>(true);
                _hostPrimaryBtn.onClick.AddListener(OnHostPrimaryClicked);
            }

            // Detected addresses box
            GameObject infoBox = new GameObject("HostInfoBox", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            infoBox.transform.SetParent(hostCard.transform, false);
            infoBox.GetComponent<Image>().color = new Color(0.068f, 0.056f, 0.048f, 0.96f);
            infoBox.GetComponent<Image>().raycastTarget = false;
            Outline iOl = infoBox.GetComponent<Outline>();
            iOl.effectColor = new Color(Brass.r, Brass.g, Brass.b, 0.35f);
            iOl.effectDistance = new Vector2(1f, -1f);
            LayoutElement ibLe = infoBox.GetComponent<LayoutElement>();
            ibLe.preferredHeight = 82f; ibLe.minHeight = 76f;
            _hostInfoText = AddText(infoBox.transform, "Info", "", _font, 13, TextAnchor.MiddleLeft, Parchment);
            SetStretch(_hostInfoText.rectTransform, 12f, 6f, -12f, -6f);
            _hostInfoText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hostInfoText.verticalOverflow = VerticalWrapMode.Truncate;
            _hostInfoText.lineSpacing = 1.25f;

            // One-tap invite copy + network refresh buttons
            GameObject copyRow = CreateHRow("CopyInviteRow", hostCard.transform, 42f, 8f);
            _copyLanBtn = CreateButton(copyRow.transform, "CopyLanBtn", "复制邀请链接", CardBg, Brass, Parchment, 14);
            _copyLanLabel = _copyLanBtn.GetComponentInChildren<Text>(true);
            _copyLanBtn.onClick.AddListener(OnCopyLanInvite);
            _copyV6Btn = CreateButton(copyRow.transform, "CopyV6Btn", "复制房号", CardBg, Brass, Ember, 14);
            _copyV6Label = _copyV6Btn.GetComponentInChildren<Text>(true);
            _copyV6Btn.onClick.AddListener(OnCopyIpv6Invite);
            if (canHostLocal)
            {
                Button refreshNetBtn = CreateButton(copyRow.transform, "RefreshNetBtn", "刷新网络", CardBg, Brass, Muted, 14);
                refreshNetBtn.onClick.AddListener(() =>
                {
                    var h = EmbeddedCoopHostServer.Ensure();
                    h.RefreshLocalAddresses();
                    RefreshUi();
                    string tip = string.IsNullOrEmpty(h.PublicIpv6)
                        ? $"已刷新 · 局域网：{(string.IsNullOrEmpty(h.LanIpv4) ? "无" : h.LanIpv4)} · 无公网 IPv6（建议直接点云端建房）"
                        : $"已刷新 · 已发现公网 IPv6：{h.PublicIpv6}";
                    MinimalHudController.Instance?.ShowToast(tip);
                });
            }

            // Right Card: Join Friend (LAN Auto-Discovery + Paste Invite / Room Code)
            GameObject joinCard = CreatePanelCard("JoinCard", cols.transform);
            AddFlowText(joinCard.transform, "JHead", "加入好友工坊（云端房号 / 局域网）", 18, FontStyle.Bold, Ember, 28f);

            // LAN Auto-Discovery box
            GameObject lanBox = new GameObject("LanDiscoveryBox", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            lanBox.transform.SetParent(joinCard.transform, false);
            lanBox.GetComponent<Image>().color = new Color(0.068f, 0.056f, 0.048f, 0.96f);
            Outline lbOl = lanBox.GetComponent<Outline>();
            lbOl.effectColor = new Color(Brass.r, Brass.g, Brass.b, 0.35f);
            lbOl.effectDistance = new Vector2(1f, -1f);
            LayoutElement lanLe = lanBox.GetComponent<LayoutElement>();
            lanLe.preferredHeight = 96f; lanLe.minHeight = 92f;
            VerticalLayoutGroup lanV = lanBox.GetComponent<VerticalLayoutGroup>();
            lanV.padding = new RectOffset(8, 8, 6, 6);
            lanV.spacing = 4f;
            lanV.childControlWidth = true;
            lanV.childControlHeight = true;
            lanV.childForceExpandWidth = true;
            lanV.childForceExpandHeight = true;
            _lanListContainer = lanBox.transform;

            // Invite / Room code input row + Paste button
            GameObject inviteRow = CreateHRow("InviteInputRow", joinCard.transform, 44f, 8f);
            _joinInput = CreateInputField(inviteRow.transform, "JoinInput", "输入 6 位房号或粘贴邀请链接", "", 0f, true);
            _joinInput.characterLimit = 160;
            Button pasteBtn = CreateButton(inviteRow.transform, "PasteBtn", "粘贴", CardBg, Brass, Parchment, 15);
            LayoutElement pbLe = pasteBtn.gameObject.AddComponent<LayoutElement>();
            pbLe.preferredWidth = 74f; pbLe.minWidth = 68f;
            pasteBtn.onClick.AddListener(() =>
            {
                string clip = (GUIUtility.systemCopyBuffer ?? "").Trim();
                if (!string.IsNullOrEmpty(clip) && _joinInput != null) _joinInput.text = clip;
            });

            Button joinBtn = CreateButton(joinCard.transform, "JoinRoomBtn", "一键加入工坊", PrimaryFill, Ember, Color.white, 19);
            LayoutElement jrLe = joinBtn.gameObject.AddComponent<LayoutElement>();
            jrLe.preferredHeight = 46f; jrLe.minHeight = 46f;
            joinBtn.onClick.AddListener(() =>
            {
                SaveInputs();
                CoopSessionManager.Ensure().ConnectAndJoinInvite(_joinInput.text, _nickInput.text);
            });

            // Row 3: Roster panel (96px)
            GameObject rosterBox = CreatePanelCard("RosterCard", stack.transform);
            rosterBox.GetComponent<LayoutElement>().preferredHeight = 96f;
            rosterBox.GetComponent<LayoutElement>().minHeight = 92f;
            AddFlowText(rosterBox.transform, "RHead", "工坊队友（1–4 人）", 15, FontStyle.Bold, Parchment, 22f);
            GameObject rRow = CreateHRow("RosterRow", rosterBox.transform, 46f, 10f);
            _rosterContainer = rRow.transform;

            // Row 4: Footer status + actions (46px)
            GameObject footRow = CreateHRow("FooterRow", stack.transform, 46f, 12f);
            _statusFooterText = AddText(footRow.transform, "StatusText", "无 IPv6 推荐点「云端建房」发 6 位房号；同 Wi-Fi 可用「本机直连」自动发现", _font, 13, TextAnchor.MiddleLeft, Muted);
            _statusFooterText.resizeTextForBestFit = true;
            _statusFooterText.resizeTextMinSize = 11;
            _statusFooterText.resizeTextMaxSize = 13;
            _statusFooterText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _leaveBtn = CreateButton(footRow.transform, "LeaveRoomBtn", "离开房间", DangerFill, DangerBorder, new Color(1f, 0.88f, 0.86f, 1f), 16);
            _leaveBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;
            _leaveBtn.onClick.AddListener(() => CoopSessionManager.Ensure().LeaveRoom());

            _enterBtn = CreateButton(footRow.transform, "EnterWorkshopBtn", "进入工坊共锻", PrimaryFill, Ember, Color.white, 18);
            _enterBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 172f;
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
            if (_urlInput != null && !string.IsNullOrWhiteSpace(_urlInput.text))
            {
                ForgeSettingsStore.SetCoopServerUrl(CoopSessionManager.NormalizeServerUrl(_urlInput.text));
            }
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

        private void OnHostPrimaryClicked()
        {
            SaveInputs();
            var s = CoopSessionManager.Ensure();
            var host = EmbeddedCoopHostServer.Instance;
            bool localRunning = host != null && host.IsRunning;
            if (s.IsInRoom && !localRunning)
            {
                s.LeaveRoom();
                return;
            }
            s.CreateCloudRoom(_nickInput.text);
        }

        private void OnHostLocalClicked()
        {
            SaveInputs();
            var s = CoopSessionManager.Ensure();
            var host = EmbeddedCoopHostServer.Instance;
            bool localRunning = host != null && host.IsRunning;
            if (localRunning)
            {
                s.StopLocalHost();
            }
            else
            {
                s.HostLocallyAndCreateRoom(_nickInput.text, 8787);
            }
        }

        private void OnCopyLanInvite()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom)
            {
                MinimalHudController.Instance?.ShowToast("请先建房后再复制口令");
                return;
            }
            var host = EmbeddedCoopHostServer.Instance;
            if (host != null && host.IsRunning)
            {
                string code = host.BuildLanInvite(s.RoomCode);
                if (string.IsNullOrEmpty(code)) code = s.RoomCode;
                GUIUtility.systemCopyBuffer = code;
                MinimalHudController.Instance?.ShowToast($"已复制局域网口令：{code}");
            }
            else
            {
                string url = s.BuildCloudInviteUrl();
                GUIUtility.systemCopyBuffer = url;
                MinimalHudController.Instance?.ShowToast($"已复制邀请链接：{url}");
            }
        }

        private void OnCopyIpv6Invite()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom)
            {
                MinimalHudController.Instance?.ShowToast("请先建房后再复制口令");
                return;
            }
            var host = EmbeddedCoopHostServer.Instance;
            if (host != null && host.IsRunning)
            {
                if (string.IsNullOrEmpty(host.PublicIpv6))
                {
                    MinimalHudController.Instance?.ShowToast("当前网络无公网 IPv6，建议改点「云端建房」稳定联机");
                    return;
                }
                string invite = host.BuildIpv6Invite(s.RoomCode);
                GUIUtility.systemCopyBuffer = invite;
                MinimalHudController.Instance?.ShowToast($"已复制 IPv6 口令：{invite}");
            }
            else
            {
                GUIUtility.systemCopyBuffer = s.RoomCode;
                MinimalHudController.Instance?.ShowToast($"已复制 6 位房间码：{s.RoomCode}");
            }
        }

        private void RefreshLanList()
        {
            if (_lanListContainer == null) return;
            for (int i = _lanListContainer.childCount - 1; i >= 0; i--)
                Destroy(_lanListContainer.GetChild(i).gameObject);

            if (!CoopLanDiscovery.IsSupportedOnCurrentPlatform)
            {
                Text tip = AddText(_lanListContainer, "LanTip", "微信小游戏端请使用上方 WSS 联机服或直接输入房间码", _font, 13, TextAnchor.MiddleCenter, Muted);
                tip.horizontalOverflow = HorizontalWrapMode.Wrap;
                return;
            }

            var rooms = CoopLanDiscovery.Instance != null ? CoopLanDiscovery.Instance.DiscoveredRooms : null;
            if (rooms == null || rooms.Count == 0)
            {
                Text scanning = AddText(_lanListContainer, "Scanning", "附近局域网工坊：正在自动搜索同 Wi-Fi / 热点房间...", _font, 13, TextAnchor.MiddleCenter, Muted);
                scanning.horizontalOverflow = HorizontalWrapMode.Wrap;
                return;
            }

            int show = Mathf.Min(2, rooms.Count);
            for (int i = 0; i < show; i++)
            {
                var r = rooms[i];
                string wsUrl = r.WsUrl;
                string rCode = r.roomCode;
                Button b = CreateButton(_lanListContainer, $"LanRoom_{i}",
                    $"{r.hostName} · {r.roomCode} ({r.players}/{r.maxPlayers}) · 点此加入",
                    new Color(0.18f, 0.24f, 0.16f, 0.96f), OkGreen, Parchment, 14);
                b.onClick.AddListener(() =>
                {
                    SaveInputs();
                    CoopSessionManager.Ensure().ConnectAndJoinInvite($"ft://{r.hostIp}:{r.port}/{rCode}", _nickInput.text);
                });
            }
        }

        private void RefreshUi()
        {
            var s = CoopSessionManager.Instance;
            var host = EmbeddedCoopHostServer.Instance;
            bool localRunning = host != null && host.IsRunning;
            if (s == null) return;

            if (_statusPillText != null)
            {
                if (localRunning && s.IsInRoom)
                {
                    _statusPillText.text = $"本机直连 · {s.RoomCode}";
                    _statusPillText.color = OkGreen;
                }
                else if (s.IsInRoom && s.IsUsingCloudRelay)
                {
                    _statusPillText.text = s.HasPing
                        ? $"云端房间 · {s.RoomCode} ({Mathf.RoundToInt(s.PingMs)}ms)"
                        : $"云端房间 · {s.RoomCode}";
                    _statusPillText.color = OkGreen;
                }
                else if (s.IsConnected)
                {
                    _statusPillText.text = s.HasPing ? $"在线 · {Mathf.RoundToInt(s.PingMs)}ms" : "在线 · 测速中";
                    _statusPillText.color = OkGreen;
                }
                else if (s.ConnectionState == CoopConnectionState.Connecting || s.ConnectionState == CoopConnectionState.Reconnecting)
                {
                    _statusPillText.text = "连接中...";
                    _statusPillText.color = Ember;
                }
                else if (s.ConnectionState == CoopConnectionState.Error)
                {
                    _statusPillText.text = "连接失败";
                    _statusPillText.color = DangerBorder;
                }
                else
                {
                    _statusPillText.text = "未连接";
                    _statusPillText.color = Muted;
                }
            }

            if (_connectBtnLabel != null)
                _connectBtnLabel.text = s.IsConnected ? "断开" : "连接";

            if (_hostPrimaryLabel != null)
            {
                if (s.IsInRoom && !localRunning) _hostPrimaryLabel.text = $"离开云端房 ({s.RoomCode})";
                else _hostPrimaryLabel.text = EmbeddedCoopHostServer.IsSupportedOnCurrentPlatform ? "云端建房（免 IPv6）" : "创建房间";
            }

            if (_hostLocalLabel != null)
            {
                _hostLocalLabel.text = localRunning ? "停止本机开服" : "本机直连开服";
            }

            if (_copyLanLabel != null)
            {
                _copyLanLabel.text = localRunning ? "复制局域网" : "复制邀请链接";
            }

            if (_copyV6Label != null)
            {
                _copyV6Label.text = localRunning ? "复制 IPv6" : "复制 6 位房号";
            }

            if (_hostInfoText != null)
            {
                string codeLine;
                if (s.IsInRoom && !localRunning)
                    codeLine = $"云端房间码：{s.RoomCode}（443 WSS 稳连，好友输房号即进）\n";
                else if (s.IsInRoom)
                    codeLine = $"本机直连房间码：{s.RoomCode}\n";
                else if (host != null && !host.IsRunning && !string.IsNullOrEmpty(host.LastError))
                    codeLine = $"本机开服失败：{host.LastError}（可改用云端建房）\n";
                else
                    codeLine = "无 IPv6 推荐点「云端建房」，同 Wi-Fi 可选「本机直连」\n";

                if (EmbeddedCoopHostServer.IsSupportedOnCurrentPlatform && host != null)
                {
                    string lanLine = string.IsNullOrEmpty(host.LanIpv4) ? "局域网：未连接 Wi-Fi/热点" : $"局域网：{host.LanIpv4}:{host.Port}";
                    string v6Line;
                    if (!string.IsNullOrEmpty(host.PublicIpv6))
                        v6Line = $"公网 IPv6：[{host.PublicIpv6}]:{host.Port}";
                    else if (host.IsProbingIpv6)
                        v6Line = "IPv6：正在探测公网 IPv6 地址...";
                    else
                        v6Line = "IPv6：未检测到公网 IPv6（已默认接入 Cloud Run 稳连站点）";
                    _hostInfoText.text = codeLine + lanLine + "\n" + v6Line;
                }
                else
                {
                    _hostInfoText.text = codeLine + "每人独立 3D 工坊 · 推开北墙木门直接走上铁匠街串门\n可顺剑/地上留剑/3D 亮剑（刻锻造署名），遗物不可动，全员敲钟进下一天";
                }
            }

            if (_copyLanBtn != null) _copyLanBtn.interactable = s.IsInRoom;
            if (_copyV6Btn != null)
                _copyV6Btn.interactable = s.IsInRoom && (!localRunning || (host != null && !string.IsNullOrEmpty(host.PublicIpv6)));

            if (_statusFooterText != null && !string.IsNullOrEmpty(s.StatusMessage))
            {
                _statusFooterText.text = s.StatusMessage;
                _statusFooterText.color = s.ConnectionState == CoopConnectionState.Error
                    ? new Color(1f, 0.56f, 0.50f, 1f)
                    : Muted;
            }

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

                    string archTitle = p != null ? $" · {BlacksmithModelLibrary.GetArchetype(p.slot).DisplayName}" : "";
                    string label = p != null
                        ? $"{p.nickname}{archTitle}{(p.isHost ? " [房主]" : "")}{(p.playerId == s.LocalPlayerId ? " (你)" : "")}"
                        : $"空位 · {BlacksmithModelLibrary.GetArchetype(slot).DisplayName}";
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
            v.padding = new RectOffset(14, 14, 10, 10);
            v.spacing = 8f;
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

            Text txt = AddText(go.transform, "Text", initial ?? "", _font, 15, TextAnchor.MiddleLeft, Parchment);
            SetStretch(txt.rectTransform, 10f, 4f, -10f, -4f);
            txt.supportRichText = false;
            txt.raycastTarget = true;

            Text ph = AddText(go.transform, "Placeholder", placeholder, _font, 14, TextAnchor.MiddleLeft, Muted);
            SetStretch(ph.rectTransform, 10f, 4f, -10f, -4f);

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
            t.fontStyle = maxFontSize >= 18 ? FontStyle.Bold : FontStyle.Normal;
            SetStretch(t.rectTransform, 8f, 3f, -8f, -3f);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 11;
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
