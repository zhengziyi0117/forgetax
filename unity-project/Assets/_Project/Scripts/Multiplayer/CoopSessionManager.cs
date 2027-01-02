using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using ForgeTax.Platform;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Cross-platform WebSocket co-op session manager for ForgeTax (2-4 players).
    /// - Android / Standalone / Editor: System.Net.WebSockets.ClientWebSocket with background receive queue.
    /// - WebGL / WeChat MiniGame: ForgeCoopSocket.jslib (wx.connectSocket or browser WebSocket).
    /// Includes RTT heartbeat, exponential reconnect backoff, and latency-compensated Sync Resonance tracking.
    /// </summary>
    public sealed class CoopSessionManager : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void ForgeCoopSocket_Connect(string goName, string url);
        [DllImport("__Internal")] private static extern void ForgeCoopSocket_Send(string msg);
        [DllImport("__Internal")] private static extern void ForgeCoopSocket_Close();
#endif

        public static CoopSessionManager Instance { get; private set; }

        public static CoopSessionManager Ensure()
        {
            if (Instance != null) return Instance;
            // WeChat MiniGame is pure single-player — never spawn the WS session manager there.
            if (!PlatformFeatureFlags.SupportsCoopMultiplayer) return null;
            var existing = FindObjectOfType<CoopSessionManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("[CoopSessionManager]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CoopSessionManager>();
            return Instance;
        }

        public CoopConnectionState ConnectionState { get; private set; } = CoopConnectionState.Disconnected;
        public string ServerUrl { get; private set; } = "";
        public string StatusMessage { get; private set; } = "未连接联机服";
        public string RoomCode { get; private set; } = "";
        public string LocalPlayerId => ForgeSettingsStore.LocalPlayerId;
        public string LocalNickname => ForgeSettingsStore.PlayerNickname;
        public string HostId { get; private set; } = "";
        public bool IsHost => IsInRoom && HostId == LocalPlayerId;
        public bool IsInRoom => !string.IsNullOrEmpty(RoomCode);
        public bool IsConnected => ConnectionState == CoopConnectionState.Connected;
        public float PingMs { get; private set; }
        public bool HasPing { get; private set; }

        public List<CoopPlayerDto> Players { get; } = new List<CoopPlayerDto>(4);

        // Latency-compensated Sync Resonance state
        public int SyncComboCount { get; private set; }
        public string LastStrikerId { get; private set; } = "";
        public string LastStrikerName { get; private set; } = "";
        public float ResonanceExpiresAt { get; private set; }

        public bool IsResonanceActiveForLocalPlayer =>
            IsInRoom
            && !string.IsNullOrEmpty(LastStrikerId)
            && LastStrikerId != LocalPlayerId
            && Time.unscaledTime < ResonanceExpiresAt;

        public float ResonanceRemainingNormalized
        {
            get
            {
                float left = ResonanceExpiresAt - Time.unscaledTime;
                if (left <= 0f) return 0f;
                return Mathf.Clamp01(left / CoopConstants.ResonanceBaseWindowSec);
            }
        }

        public float ResonanceRemainingSec => Mathf.Max(0f, ResonanceExpiresAt - Time.unscaledTime);

        public event Action OnStateChanged;
        public event Action<CoopEnvelope> OnPoseReceived;
        public event Action<CoopEnvelope> OnActionReceived;
        public event Action<string> OnSnapshotReceived;
        public event Action<CoopEnvelope> OnRequestSnapshot;
        public event Action<CoopEnvelope> OnFxEventReceived;
        public event Action<CoopEnvelope> OnQuickEmoteReceived;
        public event Action<CoopEnvelope> OnWorkshopSnapshotReceived;
        public event Action<CoopEnvelope> OnRequestWorkshopSnapshot;
        public event Action<CoopEnvelope> OnAdvanceDayReceived;
        public event Action<CoopEnvelope> OnStealSwordRequest;
        public event Action<CoopEnvelope> OnSwordTransferResult;
        public event Action<CoopEnvelope> OnGiftSwordReceived;
        public event Action<CoopEnvelope> OnShowcaseSwordReceived;
        public event Action<string> OnCoopNoticeReceived;
        public event Action<string> OnForceReturnHomeReceived;
        public event Action<string> OnErrorReceived;

        private readonly ConcurrentQueue<string> _incomingQueue = new ConcurrentQueue<string>();
        private volatile bool _pendingSocketOpen;
        private volatile bool _pendingSocketClose;
        private volatile string _pendingSocketError;

#if !UNITY_WEBGL || UNITY_EDITOR
        private ClientWebSocket _ws;
        private CancellationTokenSource _wsCts;
        private SemaphoreSlim _wsSendLock;
#endif

        private float _pingTimer;
        private long _lastPingSentMs;
        private bool _manualDisconnect;
        private int _reconnectAttempts;
        private float _reconnectTimer;
        private string _pendingActionAfterConnect; // "create" or "join"
        private string _pendingJoinCode = "";
        private string _lastRoomCodeForReconnect = "";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            ServerUrl = ForgeSettingsStore.CoopServerUrl;
        }

        private void OnDestroy()
        {
            _manualDisconnect = true;
            CloseSocketInternal();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_pendingSocketOpen)
            {
                _pendingSocketOpen = false;
                HandleSocketOpened();
            }

            bool handledErrorThisFrame = false;
            if (!string.IsNullOrEmpty(_pendingSocketError))
            {
                string err = _pendingSocketError;
                _pendingSocketError = null;
                handledErrorThisFrame = true;
                HandleSocketError(err);
            }

            while (_incomingQueue.TryDequeue(out string raw))
            {
                HandleRawMessage(raw);
            }

            if (_pendingSocketClose)
            {
                _pendingSocketClose = false;
                if (!handledErrorThisFrame)
                {
                    HandleSocketClosed();
                }
            }

            if (ConnectionState == CoopConnectionState.Connected)
            {
                _pingTimer -= Time.unscaledDeltaTime;
                if (_pingTimer <= 0f)
                {
                    _pingTimer = 4.0f;
                    SendPing();
                }
            }
            else if (ConnectionState == CoopConnectionState.Reconnecting && !_manualDisconnect)
            {
                _reconnectTimer -= Time.unscaledDeltaTime;
                if (_reconnectTimer <= 0f)
                {
                    AttemptReconnect();
                }
            }
        }

        public void Connect(string url, bool persistUrl = true)
        {
            string cleanUrl = NormalizeServerUrl(url, 8787);
            if (persistUrl) ForgeSettingsStore.SetCoopServerUrl(cleanUrl);
            ServerUrl = cleanUrl;
            _manualDisconnect = false;
            _reconnectAttempts = 0;
            _pendingSocketOpen = false;
            _pendingSocketClose = false;
            _pendingSocketError = null;
            while (_incomingQueue.TryDequeue(out _)) { }

            CloseSocketInternal();
            SetState(CoopConnectionState.Connecting, "正在连接联机服...");

#if UNITY_WEBGL && !UNITY_EDITOR
            ForgeCoopSocket_Connect(gameObject.name, ServerUrl);
#else
            StartManagedWebSocket(ServerUrl);
#endif
        }

        private static bool IsDomainWithoutPort(string host)
        {
            if (string.IsNullOrEmpty(host) || host.Contains(":") || host.Contains("/")) return false;
            if (!host.Contains(".")) return false;
            for (int i = 0; i < host.Length; i++)
            {
                char c = host[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) return true;
            }
            return false;
        }

        /// <summary>
        /// Normalizes IPv4, raw IPv6, bracketed IPv6, cloud domains, https://, ws://, or wss:// inputs into a valid WebSocket URL.
        /// Examples:
        ///   "240e:390::1"                    -> "ws://[240e:390::1]:8787/ws"
        ///   "[240e:390::1]:8787"             -> "ws://[240e:390::1]:8787/ws"
        ///   "192.168.1.8"                    -> "ws://192.168.1.8:8787/ws"
        ///   "forgetax-coop.cloud.run"        -> "wss://forgetax-coop.cloud.run/ws"
        ///   "https://my.run.app/?room=ABC"   -> "wss://my.run.app/ws"
        ///   "wss://my.domain/ws"             -> "wss://my.domain/ws"
        /// </summary>
        public static string NormalizeServerUrl(string raw, int defaultPort = 8787)
        {
            string s = string.IsNullOrWhiteSpace(raw) ? ForgeSettingsStore.DefaultCoopServerUrl : raw.Trim();
            if (s.StartsWith("ws://", StringComparison.OrdinalIgnoreCase)
                || s.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }
            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                string rest = s.Substring(8);
                int q = rest.IndexOf('?');
                if (q >= 0) rest = rest.Substring(0, q);
                int slash = rest.IndexOf('/');
                string hostPart = slash >= 0 ? rest.Substring(0, slash) : rest;
                return $"wss://{hostPart}/ws";
            }
            if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                string rest = s.Substring(7);
                int q = rest.IndexOf('?');
                if (q >= 0) rest = rest.Substring(0, q);
                int slash = rest.IndexOf('/');
                string hostPart = slash >= 0 ? rest.Substring(0, slash) : rest;
                return $"ws://{hostPart}/ws";
            }
            if (s.StartsWith("ft://", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(5);
                int slashIdx = s.IndexOf('/');
                if (slashIdx >= 0) s = s.Substring(0, slashIdx);
            }

            if (s.StartsWith("["))
            {
                int close = s.IndexOf(']');
                if (close > 0)
                {
                    string hostPart = s.Substring(0, close + 1);
                    string rest = s.Substring(close + 1);
                    if (string.IsNullOrEmpty(rest)) return $"ws://{hostPart}:{defaultPort}/ws";
                    if (rest.StartsWith(":"))
                    {
                        if (!rest.Contains("/")) return $"ws://{hostPart}{rest}/ws";
                        return $"ws://{hostPart}{rest}";
                    }
                    return $"ws://{hostPart}:{defaultPort}{rest}";
                }
            }

            // Raw IPv6 without brackets contains multiple ':'
            int firstColon = s.IndexOf(':');
            if (firstColon >= 0 && s.IndexOf(':', firstColon + 1) >= 0)
            {
                string addr = s.Split('/')[0];
                return $"ws://[{addr}]:{defaultPort}/ws";
            }

            if (IsDomainWithoutPort(s))
            {
                return $"wss://{s}/ws";
            }

            if (s.Contains("/"))
            {
                int slash = s.IndexOf('/');
                string hostPart = s.Substring(0, slash);
                return IsDomainWithoutPort(hostPart) ? "wss://" + s : "ws://" + s;
            }
            if (firstColon >= 0)
            {
                return $"ws://{s}/ws";
            }
            return $"ws://{s}:{defaultPort}/ws";
        }

        /// <summary>
        /// Parses invite codes like:
        /// - "https://forgetax-coop.run.app/?room=HTRM59"
        /// - "ft://forgetax-coop.run.app/HTRM59"
        /// - "ft://192.168.1.8:8787/HTRM59"
        /// - "ft://[240e:...]:8787/HTRM59"
        /// </summary>
        public static bool TryParseInviteLink(string input, out string wsUrl, out string roomCode)
        {
            wsUrl = "";
            roomCode = "";
            string s = (input ?? "").Trim();
            if (string.IsNullOrEmpty(s)) return false;

            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || s.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                int qIdx = s.IndexOf("room=", StringComparison.OrdinalIgnoreCase);
                if (qIdx >= 0)
                {
                    string tail = s.Substring(qIdx + 5);
                    int amp = tail.IndexOf('&');
                    if (amp >= 0) tail = tail.Substring(0, amp);
                    string code = tail.Trim().ToUpperInvariant();
                    if (code.Length == 6)
                    {
                        wsUrl = NormalizeServerUrl(s, 8787);
                        roomCode = code;
                        return true;
                    }
                }
                int slash = s.LastIndexOf('/');
                if (slash > 8 && slash < s.Length - 1)
                {
                    string tail = s.Substring(slash + 1).Split('?')[0].Trim().ToUpperInvariant();
                    if (tail.Length == 6)
                    {
                        wsUrl = NormalizeServerUrl(s, 8787);
                        roomCode = tail;
                        return true;
                    }
                }
                return false;
            }

            if (s.StartsWith("ft://", StringComparison.OrdinalIgnoreCase))
            {
                string body = s.Substring(5);
                int slash = body.LastIndexOf('/');
                if (slash > 0 && slash < body.Length - 1)
                {
                    string hostPort = body.Substring(0, slash);
                    string code = body.Substring(slash + 1).Trim().ToUpperInvariant();
                    if (code.Length == 6)
                    {
                        wsUrl = NormalizeServerUrl(hostPort, 8787);
                        roomCode = code;
                        return true;
                    }
                }
            }
            else if (s.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
            {
                int slash = s.LastIndexOf('/');
                if (slash > 6 && slash < s.Length - 1)
                {
                    string tail = s.Substring(slash + 1).Trim().ToUpperInvariant();
                    if (tail.Length == 6 && tail != "SOCKET")
                    {
                        wsUrl = s.Substring(0, slash) + "/ws";
                        roomCode = tail;
                        return true;
                    }
                }
            }
            else
            {
                int slash = s.LastIndexOf('/');
                if (slash > 2 && slash < s.Length - 1)
                {
                    string hostPort = s.Substring(0, slash).Trim();
                    string code = s.Substring(slash + 1).Trim().ToUpperInvariant();
                    if (code.Length == 6 && (hostPort.Contains(".") || hostPort.Contains(":")))
                    {
                        wsUrl = NormalizeServerUrl(hostPort, 8787);
                        roomCode = code;
                        return true;
                    }
                }
            }
            return false;
        }

        public bool IsUsingCloudRelay =>
            !string.IsNullOrEmpty(ServerUrl)
            && ServerUrl.StartsWith("wss://", StringComparison.OrdinalIgnoreCase)
            && (EmbeddedCoopHostServer.Instance == null || !EmbeddedCoopHostServer.Instance.IsRunning);

        public string BuildCloudInviteUrl()
        {
            if (string.IsNullOrEmpty(RoomCode)) return "";
            string url = string.IsNullOrEmpty(ServerUrl) ? ForgeSettingsStore.DefaultCoopServerUrl : ServerUrl;
            if (url.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
            {
                string rest = url.Substring(6);
                int slash = rest.IndexOf('/');
                string host = slash >= 0 ? rest.Substring(0, slash) : rest;
                return $"https://{host}/?room={RoomCode}";
            }
            if (url.StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
            {
                string rest = url.Substring(5);
                int slash = rest.IndexOf('/');
                string host = slash >= 0 ? rest.Substring(0, slash) : rest;
                return $"ft://{host}/{RoomCode}";
            }
            return RoomCode;
        }

        public void ConnectAndJoinInvite(string input, string nickname = null)
        {
            if (!string.IsNullOrWhiteSpace(nickname)) ForgeSettingsStore.SetPlayerNickname(nickname);
            string s = (input ?? "").Trim();
            if (TryParseInviteLink(s, out string wsUrl, out string code))
            {
                _pendingActionAfterConnect = "join";
                _pendingJoinCode = code;
                Connect(wsUrl);
                return;
            }
            JoinRoom(s, nickname);
        }

        public void CreateCloudRoom(string nickname = null)
        {
            if (!string.IsNullOrWhiteSpace(nickname)) ForgeSettingsStore.SetPlayerNickname(nickname);
            if (EmbeddedCoopHostServer.Instance != null && EmbeddedCoopHostServer.Instance.IsRunning)
            {
                EmbeddedCoopHostServer.Instance.StopServer();
            }
            string target = ForgeSettingsStore.CoopServerUrl;
            if (string.IsNullOrWhiteSpace(target)
                || target.StartsWith("ws://127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || target.StartsWith("ws://localhost", StringComparison.OrdinalIgnoreCase))
            {
                target = ForgeSettingsStore.DefaultCoopServerUrl;
                ForgeSettingsStore.SetCoopServerUrl(target);
            }
            if (IsConnected && string.Equals(ServerUrl, NormalizeServerUrl(target), StringComparison.OrdinalIgnoreCase))
            {
                CreateRoom(nickname);
                return;
            }
            _pendingActionAfterConnect = "create";
            Connect(target, persistUrl: true);
        }

        public void HostLocallyAndCreateRoom(string nickname = null, int port = 8787)
        {
            if (!string.IsNullOrWhiteSpace(nickname)) ForgeSettingsStore.SetPlayerNickname(nickname);
            if (!EmbeddedCoopHostServer.IsSupportedOnCurrentPlatform)
            {
                CreateRoom(nickname);
                return;
            }
            var host = EmbeddedCoopHostServer.Ensure();
            if (!host.StartServer(port))
            {
                StatusMessage = "本机开服失败：" + host.LastError;
                OnErrorReceived?.Invoke(StatusMessage);
                OnStateChanged?.Invoke();
                return;
            }
            _pendingActionAfterConnect = "create";
            Connect($"ws://127.0.0.1:{host.Port}/ws", persistUrl: false);
        }

        public void StopLocalHost()
        {
            if (IsInRoom) LeaveRoom();
            Disconnect();
            if (EmbeddedCoopHostServer.Instance != null)
            {
                EmbeddedCoopHostServer.Instance.StopServer();
            }
            StatusMessage = "已停止本机开服";
            OnStateChanged?.Invoke();
        }

        public void Disconnect()
        {
            _manualDisconnect = true;
            _pendingActionAfterConnect = null;
            _pendingJoinCode = "";
            _lastRoomCodeForReconnect = "";
            if (IsInRoom)
            {
                SendJson(new CoopEnvelope { type = "leave_room" });
            }
            CloseSocketInternal();
            ClearRoomData();
            SetState(CoopConnectionState.Disconnected, "已断开连接");
        }

        public void CreateRoom(string nickname = null)
        {
            if (!string.IsNullOrWhiteSpace(nickname)) ForgeSettingsStore.SetPlayerNickname(nickname);
            if (!IsConnected)
            {
                _pendingActionAfterConnect = "create";
                Connect(ForgeSettingsStore.CoopServerUrl);
                return;
            }
            SendJson(new CoopEnvelope
            {
                type = "create_room",
                playerId = LocalPlayerId,
                nickname = LocalNickname
            });
            StatusMessage = "正在创建共锻房间...";
            OnStateChanged?.Invoke();
        }

        public void JoinRoom(string roomCode, string nickname = null)
        {
            if (!string.IsNullOrWhiteSpace(nickname)) ForgeSettingsStore.SetPlayerNickname(nickname);
            string code = (roomCode ?? "").Trim().ToUpperInvariant();
            if (code.Length != 6)
            {
                StatusMessage = "请输入 6 位房间码";
                OnErrorReceived?.Invoke(StatusMessage);
                OnStateChanged?.Invoke();
                return;
            }
            if (!IsConnected)
            {
                _pendingActionAfterConnect = "join";
                _pendingJoinCode = code;
                Connect(ForgeSettingsStore.CoopServerUrl);
                return;
            }
            SendJson(new CoopEnvelope
            {
                type = "join_room",
                roomCode = code,
                playerId = LocalPlayerId,
                nickname = LocalNickname
            });
            StatusMessage = $"正在加入房间 {code}...";
            OnStateChanged?.Invoke();
        }

        public void LeaveRoom()
        {
            _lastRoomCodeForReconnect = "";
            if (IsConnected && IsInRoom)
            {
                SendJson(new CoopEnvelope { type = "leave_room" });
            }
            ClearRoomData();
            StatusMessage = IsConnected ? "已离开房间" : "未连接联机服";
            OnStateChanged?.Invoke();
        }

        public void SendPose(Vector3 pos, float yaw, float pitch, bool holding, int swordLevel, string swordForm, bool swinging, string forgedBy = "")
        {
            if (!IsConnected || !IsInRoom) return;
            SendJson(new CoopEnvelope
            {
                type = "pose",
                x = pos.x,
                y = pos.y,
                z = pos.z,
                yaw = yaw,
                pitch = pitch,
                holding = holding,
                swordLevel = swordLevel,
                swordForm = swordForm ?? "worn_sword",
                forgedBy = forgedBy ?? "",
                swinging = swinging
            });
        }

        public void SendWorkshopSnapshot(string snapshotJson, int day, int swordCount)
        {
            if (!IsConnected || !IsInRoom || string.IsNullOrEmpty(snapshotJson)) return;
            SendJson(new CoopEnvelope
            {
                type = "workshop_snapshot",
                snapshot = snapshotJson,
                day = Mathf.Max(1, day),
                swordCount = Mathf.Max(0, swordCount)
            });
        }

        public void SendVisitWorkshop(string targetPlayerId)
        {
            if (!IsConnected || !IsInRoom) return;
            SendJson(new CoopEnvelope
            {
                type = "visit_workshop",
                targetPlayerId = string.IsNullOrEmpty(targetPlayerId) ? LocalPlayerId : targetPlayerId
            });
        }

        public void SendBellReady(bool ready)
        {
            if (!IsConnected || !IsInRoom) return;
            SendJson(new CoopEnvelope
            {
                type = "bell_ready",
                ready = ready
            });
        }

        public void SendStealSword(string targetPlayerId, int swordId)
        {
            if (!IsConnected || !IsInRoom || string.IsNullOrEmpty(targetPlayerId)) return;
            SendJson(new CoopEnvelope
            {
                type = "steal_sword",
                targetPlayerId = targetPlayerId,
                swordId = swordId
            });
        }

        public void SendSwordTransferResult(string toPlayerId, bool ok, string swordJson, string swordName, int swordLevel, string forgedBy, string message)
        {
            if (!IsConnected || !IsInRoom || string.IsNullOrEmpty(toPlayerId)) return;
            SendJson(new CoopEnvelope
            {
                type = "sword_transfer_result",
                toPlayerId = toPlayerId,
                ok = ok,
                swordJson = swordJson ?? "",
                swordName = swordName ?? "",
                swordLevel = swordLevel,
                forgedBy = forgedBy ?? "",
                message = message ?? ""
            });
        }

        public void SendGiftSword(string targetPlayerId, string swordJson, string swordName, int swordLevel, string forgedBy, float x, float z)
        {
            if (!IsConnected || !IsInRoom || string.IsNullOrEmpty(targetPlayerId) || string.IsNullOrEmpty(swordJson)) return;
            SendJson(new CoopEnvelope
            {
                type = "gift_sword",
                targetPlayerId = targetPlayerId,
                swordJson = swordJson,
                swordName = swordName ?? "",
                swordLevel = swordLevel,
                forgedBy = forgedBy ?? "",
                x = x,
                z = z
            });
        }

        public void SendShowcaseSword(string swordName, int swordLevel, long swordValue, string swordForm, string forgedBy)
        {
            if (!IsConnected || !IsInRoom) return;
            SendJson(new CoopEnvelope
            {
                type = "showcase_sword",
                swordName = swordName ?? "宝剑",
                swordLevel = swordLevel,
                swordValue = swordValue,
                swordForm = swordForm ?? "worn_sword",
                forgedBy = forgedBy ?? LocalNickname
            });
        }

        public CoopPlayerDto GetPlayerById(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return null;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i] != null && Players[i].playerId == playerId) return Players[i];
            }
            return null;
        }

        public int ReadyPlayerCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i] != null && Players[i].bellReady) c++;
                }
                return c;
            }
        }

        public bool LocalBellReady
        {
            get
            {
                var me = GetPlayerById(LocalPlayerId);
                return me != null && me.bellReady;
            }
        }

        public void SendCoopAction(string action, int intArg = 0, string strArg = "")
        {
            if (!IsConnected || !IsInRoom || IsHost) return;
            SendJson(new CoopEnvelope
            {
                type = "coop_action",
                action = action,
                intArg = intArg,
                strArg = strArg ?? "",
                clientRttMs = HasPing ? PingMs : 0f
            });
        }

        public void SendRoomSnapshot(string snapshotJson)
        {
            if (!IsConnected || !IsInRoom || !IsHost || string.IsNullOrEmpty(snapshotJson)) return;
            SendJson(new CoopEnvelope
            {
                type = "room_snapshot",
                snapshot = snapshotJson
            });
        }

        public void SendFxEvent(string kind, string actorPlayerId, string actorName, string outcome, int syncCombo, string message, Vector3 pos)
        {
            if (!IsConnected || !IsInRoom || !IsHost) return;
            SendJson(new CoopEnvelope
            {
                type = "fx_event",
                kind = kind,
                actorPlayerId = actorPlayerId,
                actorName = actorName,
                outcome = outcome ?? "",
                syncCombo = syncCombo,
                message = message ?? "",
                x = pos.x,
                y = pos.y,
                z = pos.z
            });
        }

        public void SendQuickEmote(int emoteId)
        {
            if (!IsConnected || !IsInRoom) return;
            if (emoteId < 0 || emoteId >= CoopConstants.QuickEmotes.Length) return;
            SendJson(new CoopEnvelope
            {
                type = "quick_emote",
                emoteId = emoteId
            });
        }

        /// <summary>
        /// Latency-compensated Sync Resonance evaluation (runs on Host).
        /// Alternating teammates striking within 1.8s (+ up to 0.35s RTT grace) trigger 双锤合鸣!
        /// </summary>
        public bool RegisterAnvilStrike(string strikerPlayerId, string strikerName, float remoteRttMs)
        {
            float now = Time.unscaledTime;
            float grace = Mathf.Clamp(remoteRttMs * 0.0005f, 0f, CoopConstants.MaxRttCompensationSec);
            bool triggered = !string.IsNullOrEmpty(LastStrikerId)
                && LastStrikerId != strikerPlayerId
                && now <= ResonanceExpiresAt + grace;

            if (triggered)
            {
                SyncComboCount++;
            }
            else if (string.IsNullOrEmpty(LastStrikerId) || now > ResonanceExpiresAt + grace)
            {
                SyncComboCount = 0;
            }

            LastStrikerId = strikerPlayerId ?? LocalPlayerId;
            LastStrikerName = string.IsNullOrEmpty(strikerName) ? "队友" : strikerName;
            ResonanceExpiresAt = now + CoopConstants.ResonanceBaseWindowSec;
            return triggered;
        }

        public void ApplyResonanceFromSnapshot(int syncCombo, string lastStrikerId, string lastStrikerName, float resonanceLeftSec)
        {
            SyncComboCount = Mathf.Max(0, syncCombo);
            LastStrikerId = lastStrikerId ?? "";
            LastStrikerName = lastStrikerName ?? "";
            ResonanceExpiresAt = resonanceLeftSec > 0f ? Time.unscaledTime + resonanceLeftSec : 0f;
        }

        public int GetPlayerSlot(string playerId)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].playerId == playerId) return Players[i].slot;
            }
            return 0;
        }

        private void SendPing()
        {
            _lastPingSentMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            SendJson(new CoopEnvelope { type = "ping", t = _lastPingSentMs });
        }

        private void SendJson(CoopEnvelope env)
        {
            string json = JsonUtility.ToJson(env);
#if UNITY_WEBGL && !UNITY_EDITOR
            ForgeCoopSocket_Send(json);
#else
            SendManagedWebSocket(json);
#endif
        }

        private void HandleSocketOpened()
        {
            _reconnectAttempts = 0;
            _pingTimer = 0.25f;
            SetState(CoopConnectionState.Connected, "已连接联机服");

            if (!string.IsNullOrEmpty(_lastRoomCodeForReconnect) && string.IsNullOrEmpty(_pendingActionAfterConnect))
            {
                string code = _lastRoomCodeForReconnect;
                SendJson(new CoopEnvelope
                {
                    type = "join_room",
                    roomCode = code,
                    playerId = LocalPlayerId,
                    nickname = LocalNickname
                });
            }
            else if (_pendingActionAfterConnect == "create")
            {
                _pendingActionAfterConnect = null;
                CreateRoom();
            }
            else if (_pendingActionAfterConnect == "join")
            {
                string code = _pendingJoinCode;
                _pendingActionAfterConnect = null;
                _pendingJoinCode = "";
                JoinRoom(code);
            }
        }

        private void HandleSocketError(string err)
        {
            StatusMessage = "连接异常：" + err;
            if (!_manualDisconnect && !string.IsNullOrEmpty(_lastRoomCodeForReconnect) && _reconnectAttempts < 5)
            {
                ScheduleReconnect();
            }
            else
            {
                SetState(CoopConnectionState.Error, StatusMessage);
                OnErrorReceived?.Invoke(StatusMessage);
            }
        }

        private void HandleSocketClosed()
        {
            if (_manualDisconnect)
            {
                ClearRoomData();
                SetState(CoopConnectionState.Disconnected, "已断开连接");
                return;
            }

            if (!string.IsNullOrEmpty(_lastRoomCodeForReconnect) && _reconnectAttempts < 5)
            {
                ScheduleReconnect();
            }
            else
            {
                ClearRoomData();
                SetState(CoopConnectionState.Disconnected, "与联机服断开");
            }
        }

        private void ScheduleReconnect()
        {
            _reconnectAttempts++;
            float delay = Mathf.Min(8f, 1.5f * Mathf.Pow(2f, _reconnectAttempts - 1));
            _reconnectTimer = delay;
            SetState(CoopConnectionState.Reconnecting, $"断线重连中 ({_reconnectAttempts}/5)...");
        }

        private void AttemptReconnect()
        {
            CloseSocketInternal();
            SetState(CoopConnectionState.Connecting, $"正在重连 ({_reconnectAttempts}/5)...");
#if UNITY_WEBGL && !UNITY_EDITOR
            ForgeCoopSocket_Connect(gameObject.name, ServerUrl);
#else
            StartManagedWebSocket(ServerUrl);
#endif
        }

        private void HandleRawMessage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            CoopEnvelope env;
            try
            {
                env = JsonUtility.FromJson<CoopEnvelope>(raw);
            }
            catch
            {
                return;
            }
            if (env == null || string.IsNullOrEmpty(env.type)) return;

            switch (env.type)
            {
                case "pong":
                    long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    if (env.t > 0)
                    {
                        float rtt = Mathf.Clamp(nowMs - env.t, 1f, 3000f);
                        PingMs = HasPing ? Mathf.Lerp(PingMs, rtt, 0.35f) : rtt;
                        HasPing = true;
                        OnStateChanged?.Invoke();
                    }
                    break;

                case "room_joined":
                    RoomCode = env.roomCode ?? "";
                    _lastRoomCodeForReconnect = RoomCode;
                    HostId = env.hostId ?? "";
                    UpdatePlayers(env.players);
                    StatusMessage = IsHost ? $"房间 {RoomCode} 已创建（房主）" : $"已加入房间 {RoomCode}";
                    OnStateChanged?.Invoke();
                    if (!string.IsNullOrEmpty(env.cachedSnapshot) && !IsHost)
                    {
                        OnSnapshotReceived?.Invoke(env.cachedSnapshot);
                    }
                    break;

                case "room_state":
                    HostId = env.hostId ?? HostId;
                    UpdatePlayers(env.players);
                    OnStateChanged?.Invoke();
                    break;

                case "host_changed":
                    HostId = env.hostId ?? HostId;
                    StatusMessage = IsHost ? "原房主离开，你已成为新房主" : $"房主变更为 {env.hostName}";
                    OnStateChanged?.Invoke();
                    break;

                case "left_room":
                    ClearRoomData();
                    OnStateChanged?.Invoke();
                    break;

                case "request_snapshot":
                    OnRequestSnapshot?.Invoke(env);
                    break;

                case "pose":
                    OnPoseReceived?.Invoke(env);
                    break;

                case "coop_action":
                    OnActionReceived?.Invoke(env);
                    break;

                case "room_snapshot":
                    if (!string.IsNullOrEmpty(env.snapshot))
                        OnSnapshotReceived?.Invoke(env.snapshot);
                    break;

                case "fx_event":
                    OnFxEventReceived?.Invoke(env);
                    break;

                case "quick_emote":
                    OnQuickEmoteReceived?.Invoke(env);
                    break;

                case "workshop_snapshot":
                    OnWorkshopSnapshotReceived?.Invoke(env);
                    break;

                case "request_workshop_snapshot":
                    OnRequestWorkshopSnapshot?.Invoke(env);
                    break;

                case "advance_day":
                    OnAdvanceDayReceived?.Invoke(env);
                    break;

                case "steal_sword_request":
                    OnStealSwordRequest?.Invoke(env);
                    break;

                case "sword_transfer_result":
                    OnSwordTransferResult?.Invoke(env);
                    break;

                case "gift_sword_receive":
                    OnGiftSwordReceived?.Invoke(env);
                    break;

                case "showcase_sword":
                    OnShowcaseSwordReceived?.Invoke(env);
                    break;

                case "coop_notice":
                    if (!string.IsNullOrEmpty(env.message))
                        OnCoopNoticeReceived?.Invoke(env.message);
                    break;

                case "force_return_home":
                    OnForceReturnHomeReceived?.Invoke(env.message ?? "对方已离开，已回到你的工坊");
                    break;

                case "error":
                    StatusMessage = string.IsNullOrEmpty(env.message) ? env.code : env.message;
                    OnErrorReceived?.Invoke(StatusMessage);
                    OnStateChanged?.Invoke();
                    break;
            }
        }

        private void UpdatePlayers(CoopPlayerDto[] arr)
        {
            Players.Clear();
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] != null) Players.Add(arr[i]);
            }
        }

        private void ClearRoomData()
        {
            RoomCode = "";
            HostId = "";
            Players.Clear();
            SyncComboCount = 0;
            LastStrikerId = "";
            LastStrikerName = "";
            ResonanceExpiresAt = 0f;
        }

        private void SetState(CoopConnectionState st, string msg)
        {
            ConnectionState = st;
            StatusMessage = msg;
            OnStateChanged?.Invoke();
        }

        // -------------------- WebGL / WeChat JS Callbacks --------------------
        public void OnJsSocketOpen(string _) => _pendingSocketOpen = true;
        public void OnJsSocketMessage(string payload) { if (!string.IsNullOrEmpty(payload)) _incomingQueue.Enqueue(payload); }
        public void OnJsSocketError(string err) => _pendingSocketError = string.IsNullOrEmpty(err) ? "socket_error" : err;
        public void OnJsSocketClose(string _) => _pendingSocketClose = true;

        // -------------------- Managed ClientWebSocket (Android / Editor / Standalone) --------------------
#if !UNITY_WEBGL || UNITY_EDITOR
        private void StartManagedWebSocket(string url)
        {
            _wsCts = new CancellationTokenSource();
            var ct = _wsCts.Token;
            var ws = new ClientWebSocket();
            var sendLock = new SemaphoreSlim(1, 1);
            _ws = ws;
            _wsSendLock = sendLock;

            Task.Run(async () =>
            {
                try
                {
                    using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        connectCts.CancelAfter(TimeSpan.FromSeconds(10));
                        try
                        {
                            await ws.ConnectAsync(new Uri(url), connectCts.Token);
                        }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                        {
                            _pendingSocketError = "连接超时（10秒），请确认双方网络可达（异地 IPv6 可能被路由器/运营商防火墙拦截）";
                            return;
                        }
                    }
                    _pendingSocketOpen = true;

                    var buf = new byte[16 * 1024];
                    var sb = new StringBuilder();
                    while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
                    {
                        var res = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                        if (res.MessageType == WebSocketMessageType.Close)
                        {
                            break;
                        }
                        if (res.MessageType == WebSocketMessageType.Text)
                        {
                            sb.Append(Encoding.UTF8.GetString(buf, 0, res.Count));
                            if (res.EndOfMessage)
                            {
                                _incomingQueue.Enqueue(sb.ToString());
                                sb.Clear();
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested)
                    {
                        _pendingSocketError = FormatSocketException(ex);
                        Debug.LogWarning($"[CoopSessionManager] WebSocket error ({url}): {ex}");
                    }
                }
                finally
                {
                    if (!ct.IsCancellationRequested)
                    {
                        _pendingSocketClose = true;
                    }
                }
            }, ct);
        }

        private static string FormatSocketException(Exception ex)
        {
            if (ex == null) return "未知网络错误";
            Exception cur = ex;
            while (cur != null)
            {
                if (cur is System.Net.Sockets.SocketException se)
                {
                    switch (se.SocketErrorCode)
                    {
                        case System.Net.Sockets.SocketError.ConnectionRefused:
                            return $"连接被拒绝 ({se.SocketErrorCode})，请确认房主已开服且端口可达";
                        case System.Net.Sockets.SocketError.TimedOut:
                            return $"连接超时 ({se.SocketErrorCode})，可能是路由器或运营商防火墙拦截了入站连接";
                        case System.Net.Sockets.SocketError.NetworkUnreachable:
                        case System.Net.Sockets.SocketError.HostUnreachable:
                            return $"网络不可达 ({se.SocketErrorCode})，请检查 Wi-Fi 或 IPv6 网络";
                        case System.Net.Sockets.SocketError.AccessDenied:
                            return $"网络权限受限 ({se.SocketErrorCode})";
                        default:
                            return $"{se.SocketErrorCode}: {se.Message}";
                    }
                }
                cur = cur.InnerException;
            }
            return ex.InnerException != null ? $"{ex.Message} ({ex.InnerException.Message})" : ex.Message;
        }

        private void SendManagedWebSocket(string json)
        {
            var ws = _ws;
            var cts = _wsCts;
            var sendLock = _wsSendLock;
            if (ws == null || cts == null || sendLock == null || ws.State != WebSocketState.Open) return;
            var bytes = Encoding.UTF8.GetBytes(json);
            var ct = cts.Token;
            Task.Run(async () =>
            {
                bool acquired = false;
                try
                {
                    await sendLock.WaitAsync(ct);
                    acquired = true;
                    if (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
                    {
                        await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
                    }
                }
                catch (OperationCanceledException) { }
                catch (ObjectDisposedException) { }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested)
                    {
                        Debug.LogWarning("[CoopSessionManager] SendAsync error: " + ex.Message);
                        _pendingSocketError = FormatSocketException(ex);
                    }
                }
                finally
                {
                    if (acquired)
                    {
                        try { sendLock.Release(); } catch { }
                    }
                }
            }, ct);
        }
#endif

        private void CloseSocketInternal()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ForgeCoopSocket_Close();
#else
            var cts = _wsCts;
            var ws = _ws;
            var sendLock = _wsSendLock;
            _wsCts = null;
            _ws = null;
            _wsSendLock = null;
            try { cts?.Cancel(); } catch { }
            try { ws?.Abort(); } catch { }
            try { ws?.Dispose(); } catch { }
            try { cts?.Dispose(); } catch { }
            try { sendLock?.Dispose(); } catch { }
#endif
        }
    }
}
