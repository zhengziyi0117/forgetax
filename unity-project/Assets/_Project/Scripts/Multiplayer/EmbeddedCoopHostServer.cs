using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Zero-deployment in-app WebSocket room server (Dual-Stack IPv6 + IPv4).
    /// Runs inside Android / Standalone / Editor so players can host directly from a phone or PC
    /// with zero cloud deployment: LAN Wi-Fi/hotspot (&lt;5ms) or global IPv6 (4G/5G/broadband).
    /// Speaks the exact same JSON v1 protocol as server/node/index.js &amp; server/cloudflare/src/index.js.
    /// Automatically compiled as a clean no-op stub on WebGL / WeChat MiniGame.
    /// </summary>
    public sealed class EmbeddedCoopHostServer : MonoBehaviour
    {
        public static bool IsSupportedOnCurrentPlatform => ForgeTax.Platform.PlatformFeatureFlags.SupportsLocalHostAndIpv6;

        public static EmbeddedCoopHostServer Instance { get; private set; }

        public static EmbeddedCoopHostServer Ensure()
        {
            if (Instance != null) return Instance;
            var existing = FindObjectOfType<EmbeddedCoopHostServer>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("[EmbeddedCoopHostServer]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<EmbeddedCoopHostServer>();
            return Instance;
        }

        public bool IsRunning { get; private set; }
        public bool IsProbingIpv6 { get; private set; }
        public int Port { get; private set; } = 8787;
        public bool IsDualStackIpv6 { get; private set; }
        public string LanIpv4 { get; private set; } = "";
        public string PublicIpv6 { get; private set; } = "";
        public string LastError { get; private set; } = "";
        public string BindDiagnostic { get; private set; } = "";

        public event Action OnAddressesUpdated;

        private Coroutine _ipv6ProbeRoutine;

        public string GetLanWsUrl() => string.IsNullOrEmpty(LanIpv4) ? $"ws://127.0.0.1:{Port}/ws" : $"ws://{LanIpv4}:{Port}/ws";
        public string GetIpv6WsUrl() => string.IsNullOrEmpty(PublicIpv6) ? "" : $"ws://[{PublicIpv6}]:{Port}/ws";
        public string BuildLanInvite(string roomCode) => string.IsNullOrEmpty(LanIpv4) || string.IsNullOrEmpty(roomCode) ? "" : $"ft://{LanIpv4}:{Port}/{roomCode}";
        public string BuildIpv6Invite(string roomCode) => string.IsNullOrEmpty(PublicIpv6) || string.IsNullOrEmpty(roomCode) ? "" : $"ft://[{PublicIpv6}]:{Port}/{roomCode}";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            RefreshLocalAddresses();
        }

        private void OnDestroy()
        {
            StopServer();
            if (Instance == this) Instance = null;
        }

        public void RefreshLocalAddresses()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            LanIpv4 = "";
            PublicIpv6 = "";

            // Layer 1: Instant UDP kernel route probe (works on Android 11-17 without SELinux RTM_GETLINK limits; sends zero packets).
            TryProbeRouteAddress(AddressFamily.InterNetworkV6, new[] { "2400:3200::1", "240c::6666", "2606:4700:4700::1111" }, out string routeV6);
            if (!string.IsNullOrEmpty(routeV6)) PublicIpv6 = routeV6;

#if UNITY_ANDROID && !UNITY_EDITOR
            // Layer 2: Android native java.net.NetworkInterface enumeration FIRST for LanIpv4 so Wi-Fi/hotspot (wlan*/ap*)
            // is preferred over cellular (rmnet*) CGNAT addresses when both are active.
            TryEnumerateAndroidNativeAddresses();
#endif

            if (string.IsNullOrEmpty(LanIpv4))
            {
                TryProbeRouteAddress(AddressFamily.InterNetwork, new[] { "223.5.5.5", "114.114.114.114", "1.1.1.1" }, out string routeV4);
                if (!string.IsNullOrEmpty(routeV4)) LanIpv4 = routeV4;
            }

            // Layer 3: Relaxed .NET NetworkInterface fallback (do NOT filter out OperationalStatus.Unknown on Android!).
            try
            {
                string fallbackV4 = "";
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Down) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation uni in props.UnicastAddresses)
                    {
                        IPAddress addr = uni.Address;
                        if (IPAddress.IsLoopback(addr)) continue;

                        if (addr.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string s = addr.ToString();
                            if (IsPrivateIpv4(s))
                            {
                                if (string.IsNullOrEmpty(LanIpv4)) LanIpv4 = s;
                            }
                            else if (string.IsNullOrEmpty(fallbackV4))
                            {
                                fallbackV4 = s;
                            }
                        }
                        else if (addr.AddressFamily == AddressFamily.InterNetworkV6 && string.IsNullOrEmpty(PublicIpv6))
                        {
                            if (TryExtractGlobalIpv6(addr, out string v6))
                            {
                                PublicIpv6 = v6;
                            }
                        }
                    }
                }
                if (string.IsNullOrEmpty(LanIpv4)) LanIpv4 = fallbackV4;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[EmbeddedCoopHostServer] .NET address scan failed: " + ex.Message);
            }

            OnAddressesUpdated?.Invoke();

            // Layer 4: Async IPv6-only HTTPS echo fallback if Layers 1-3 did not discover a global IPv6.
            if (string.IsNullOrEmpty(PublicIpv6) && gameObject.activeInHierarchy && isActiveAndEnabled)
            {
                if (_ipv6ProbeRoutine != null) StopCoroutine(_ipv6ProbeRoutine);
                _ipv6ProbeRoutine = StartCoroutine(ProbePublicIpv6Coroutine());
            }
#endif
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private static void TryProbeRouteAddress(AddressFamily family, string[] targets, out string found)
        {
            found = "";
            for (int i = 0; i < targets.Length; i++)
            {
                try
                {
                    using (var sock = new Socket(family, SocketType.Dgram, ProtocolType.Udp))
                    {
                        sock.Connect(IPAddress.Parse(targets[i]), 53);
                        var ep = sock.LocalEndPoint as IPEndPoint;
                        if (ep == null) continue;
                        if (family == AddressFamily.InterNetworkV6)
                        {
                            if (TryExtractGlobalIpv6(ep.Address, out string v6))
                            {
                                found = v6;
                                return;
                            }
                        }
                        else if (!IPAddress.IsLoopback(ep.Address))
                        {
                            string s = ep.Address.ToString();
                            if (!s.StartsWith("0.") && !s.StartsWith("127."))
                            {
                                found = s;
                                return;
                            }
                        }
                    }
                }
                catch { }
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void TryEnumerateAndroidNativeAddresses()
        {
            try
            {
                string preferredWifiV4 = "";
                string otherPrivateV4 = "";
                using (var niClass = new AndroidJavaClass("java.net.NetworkInterface"))
                using (var en = niClass.CallStatic<AndroidJavaObject>("getNetworkInterfaces"))
                {
                    while (en != null && en.Call<bool>("hasMoreElements"))
                    {
                        using (var ni = en.Call<AndroidJavaObject>("nextElement"))
                        {
                            if (ni == null) continue;
                            bool isUp = ni.Call<bool>("isUp");
                            bool isLoop = ni.Call<bool>("isLoopback");
                            if (!isUp || isLoop) continue;

                            string ifName = (ni.Call<string>("getName") ?? "").ToLowerInvariant();
                            bool isWifiOrAp = ifName.StartsWith("wlan") || ifName.StartsWith("ap") || ifName.StartsWith("swlan") || ifName.StartsWith("softap") || ifName.StartsWith("eth");
                            bool isCellular = ifName.StartsWith("rmnet") || ifName.StartsWith("ccmni") || ifName.StartsWith("pdp");

                            using (var addrs = ni.Call<AndroidJavaObject>("getInetAddresses"))
                            {
                                while (addrs != null && addrs.Call<bool>("hasMoreElements"))
                                {
                                    using (var inet = addrs.Call<AndroidJavaObject>("nextElement"))
                                    {
                                        if (inet == null) continue;
                                        if (inet.Call<bool>("isLoopbackAddress") || inet.Call<bool>("isLinkLocalAddress")) continue;
                                        string hostAddr = inet.Call<string>("getHostAddress");
                                        if (string.IsNullOrEmpty(hostAddr)) continue;
                                        int pct = hostAddr.IndexOf('%');
                                        if (pct >= 0) hostAddr = hostAddr.Substring(0, pct);

                                        if (IPAddress.TryParse(hostAddr, out IPAddress parsed))
                                        {
                                            if (parsed.AddressFamily == AddressFamily.InterNetwork && IsPrivateIpv4(hostAddr))
                                            {
                                                if (isWifiOrAp && string.IsNullOrEmpty(preferredWifiV4))
                                                    preferredWifiV4 = hostAddr;
                                                else if (!isCellular && string.IsNullOrEmpty(otherPrivateV4))
                                                    otherPrivateV4 = hostAddr;
                                            }
                                            else if (parsed.AddressFamily == AddressFamily.InterNetworkV6 && string.IsNullOrEmpty(PublicIpv6))
                                            {
                                                if (TryExtractGlobalIpv6(parsed, out string v6))
                                                {
                                                    PublicIpv6 = v6;
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                if (!string.IsNullOrEmpty(preferredWifiV4)) LanIpv4 = preferredWifiV4;
                else if (string.IsNullOrEmpty(LanIpv4) && !string.IsNullOrEmpty(otherPrivateV4)) LanIpv4 = otherPrivateV4;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[EmbeddedCoopHostServer] Android native address scan failed: " + ex.Message);
            }
        }
#endif

        private static bool TryExtractGlobalIpv6(IPAddress addr, out string clean)
        {
            clean = "";
            if (addr == null || addr.AddressFamily != AddressFamily.InterNetworkV6) return false;
            if (IPAddress.IsLoopback(addr) || addr.IsIPv6LinkLocal || addr.IsIPv6SiteLocal || addr.IsIPv6Multicast) return false;
            byte[] bytes = addr.GetAddressBytes();
            if (bytes.Length != 16 || (bytes[0] & 0xE0) != 0x20) return false; // 2000::/3 global unicast
            string s = addr.ToString();
            int pct = s.IndexOf('%');
            if (pct >= 0) s = s.Substring(0, pct);
            clean = s;
            return true;
        }

        private static bool IsPrivateIpv4(string ip)
        {
            return ip.StartsWith("192.168.") || ip.StartsWith("10.") || IsPrivate172(ip);
        }

        private IEnumerator ProbePublicIpv6Coroutine()
        {
            IsProbingIpv6 = true;
            OnAddressesUpdated?.Invoke();
            string[] endpoints = { "https://6.ipw.cn", "https://api6.ipify.org" };
            for (int i = 0; i < endpoints.Length; i++)
            {
                using (var req = UnityWebRequest.Get(endpoints[i]))
                {
                    req.timeout = 3;
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        string text = (req.downloadHandler.text ?? "").Trim();
                        if (IPAddress.TryParse(text, out IPAddress parsed) && TryExtractGlobalIpv6(parsed, out string v6))
                        {
                            PublicIpv6 = v6;
                            Debug.Log($"[EmbeddedCoopHostServer] Discovered Public IPv6 via echo ({endpoints[i]}): {v6}");
                            break;
                        }
                    }
                }
            }
            IsProbingIpv6 = false;
            _ipv6ProbeRoutine = null;
            OnAddressesUpdated?.Invoke();
        }
#endif

        private static bool IsPrivate172(string ip)
        {
            if (!ip.StartsWith("172.")) return false;
            string[] parts = ip.Split('.');
            if (parts.Length < 2) return false;
            return int.TryParse(parts[1], out int second) && second >= 16 && second <= 31;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        public bool StartServer(int port = 8787)
        {
            LastError = "微信小游戏端不支持本机开服，请使用 WSS 联机服";
            return false;
        }
        public void StopServer() { IsRunning = false; }
#else
        private const string WsGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
        private const string RoomAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const int MaxPlayers = 4;
        private const int MaxEmoteId = 5;
        private const int MaxPayloadBytes = 512 * 1024;

        private sealed class HostMember
        {
            public TcpClient Client;
            public NetworkStream Stream;
            public readonly object SendLock = new object();
            public string PlayerId;
            public string Nickname = "无名铁匠";
            public string RoomCode;
            public string WorkshopOwnerId;
            public bool BellReady;
            public int Day = 1;
            public int SwordCount = 3;
            public string WorkshopSnapshot = "";
            public bool Closed;

            public void SendJson(string json)
            {
                if (Closed || Stream == null) return;
                byte[] frame = EncodeFrame(0x01, Encoding.UTF8.GetBytes(json));
                lock (SendLock)
                {
                    try
                    {
                        if (!Closed && Client.Connected)
                        {
                            Stream.Write(frame, 0, frame.Length);
                            Stream.Flush();
                        }
                    }
                    catch
                    {
                        Closed = true;
                    }
                }
            }

            public void Close()
            {
                if (Closed) return;
                Closed = true;
                try { Stream?.Close(); } catch { }
                try { Client?.Close(); } catch { }
            }
        }

        private sealed class HostRoom
        {
            public string Code;
            public string HostId;
            public string CachedSnapshot = "";
            public readonly Dictionary<string, HostMember> Players = new Dictionary<string, HostMember>();
            public readonly List<string> Order = new List<string>();
        }

        private struct IncomingFrame
        {
            public HostMember Member;
            public string RawJson;
        }

        private readonly object _stateLock = new object();
        private readonly Dictionary<string, HostRoom> _rooms = new Dictionary<string, HostRoom>();
        private readonly HashSet<HostMember> _clients = new HashSet<HostMember>();
        private readonly ConcurrentQueue<IncomingFrame> _incomingFrames = new ConcurrentQueue<IncomingFrame>();
        private readonly ConcurrentQueue<HostMember> _disconnectedMembers = new ConcurrentQueue<HostMember>();
        private readonly System.Random _rng = new System.Random();
        private TcpListener _listener;
        private CancellationTokenSource _cts;

        private void Update()
        {
            // Drain incoming WebSocket messages and disconnects strictly on the Unity main thread
            // so UnityEngine.JsonUtility is NEVER called from background Task.Run threads!
            while (_incomingFrames.TryDequeue(out IncomingFrame item))
            {
                if (item.Member != null && !item.Member.Closed)
                {
                    HandleProtocolMessage(item.Member, item.RawJson);
                }
            }
            while (_disconnectedMembers.TryDequeue(out HostMember dead))
            {
                if (dead == null) continue;
                lock (_stateLock)
                {
                    _clients.Remove(dead);
                    RemoveMemberLocked(dead);
                }
                dead.Close();
            }
        }

        public bool StartServer(int port = 8787)
        {
            if (IsRunning && Port == port) return true;
            StopServer();
            RefreshLocalAddresses();
            int basePort = port > 0 ? port : 8787;
            Port = basePort;
            LastError = "";
            BindDiagnostic = "";

            Exception lastBindEx = null;
            for (int attempt = 0; attempt < 9; attempt++)
            {
                int tryPort = basePort + attempt;
                try
                {
                    try
                    {
                        var v6 = new TcpListener(IPAddress.IPv6Any, tryPort);
                        v6.Server.DualMode = true;
                        v6.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        v6.Start();
                        _listener = v6;
                        IsDualStackIpv6 = true;
                        BindDiagnostic = "DualStack(IPv6+IPv4)";
                    }
                    catch (Exception v6Ex)
                    {
                        if (v6Ex is SocketException v6Sock && v6Sock.SocketErrorCode == SocketError.AddressAlreadyInUse)
                        {
                            throw;
                        }
                        BindDiagnostic = "IPv4Only(" + v6Ex.GetType().Name + ")";
                        var v4 = new TcpListener(IPAddress.Any, tryPort);
                        v4.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        v4.Start();
                        _listener = v4;
                        IsDualStackIpv6 = false;
                    }

                    Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                    _cts = new CancellationTokenSource();
                    IsRunning = true;
                    var ct = _cts.Token;
                    var listener = _listener;
                    Task.Run(() => AcceptLoopAsync(listener, ct), ct);
                    Debug.Log($"[EmbeddedCoopHostServer] Started port={Port}, dualStackIPv6={IsDualStackIpv6}, bind={BindDiagnostic}, LAN={LanIpv4}, IPv6={PublicIpv6}");
                    return true;
                }
                catch (SocketException sockEx) when (sockEx.SocketErrorCode == SocketError.AddressAlreadyInUse && attempt < 8)
                {
                    lastBindEx = sockEx;
                    Debug.LogWarning($"[EmbeddedCoopHostServer] Port {tryPort} busy, trying {tryPort + 1}...");
                }
                catch (Exception ex)
                {
                    lastBindEx = ex;
                    break;
                }
            }

            if (lastBindEx is SocketException se)
            {
                LastError = $"端口监听失败 ({se.SocketErrorCode}): {se.Message}";
            }
            else
            {
                LastError = lastBindEx != null ? lastBindEx.Message : "无法绑定本地监听端口";
            }
            IsRunning = false;
            Debug.LogWarning("[EmbeddedCoopHostServer] Start failed: " + LastError);
            return false;
        }

        public void StopServer()
        {
            IsRunning = false;
            var cts = _cts; _cts = null;
            var listener = _listener; _listener = null;
            try { cts?.Cancel(); } catch { }
            try { listener?.Stop(); } catch { }

            lock (_stateLock)
            {
                foreach (var c in _clients) c.Close();
                _clients.Clear();
                _rooms.Clear();
            }
            try { cts?.Dispose(); } catch { }
        }

        private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync();
                }
                catch
                {
                    break;
                }
                client.NoDelay = true;
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
        {
            HostMember member = null;
            try
            {
                NetworkStream stream = client.GetStream();
                string requestHeader = await ReadHttpHeaderAsync(stream, ct);
                if (string.IsNullOrEmpty(requestHeader))
                {
                    client.Close();
                    return;
                }

                if (requestHeader.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    string body = "{\"ok\":true,\"service\":\"forgetax-embedded-host\",\"protocol\":\"v1\"}";
                    string resp = $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}";
                    byte[] rb = Encoding.UTF8.GetBytes(resp);
                    await stream.WriteAsync(rb, 0, rb.Length, ct);
                    client.Close();
                    return;
                }

                Match keyMatch = Regex.Match(requestHeader, @"Sec-WebSocket-Key:\s*(.+)", RegexOptions.IgnoreCase);
                if (!keyMatch.Success)
                {
                    client.Close();
                    return;
                }
                string key = keyMatch.Groups[1].Value.Trim();
                string accept = ComputeWebSocketAcceptKey(key);
                string upgrade = "HTTP/1.1 101 Switching Protocols\r\n" +
                                 "Upgrade: websocket\r\n" +
                                 "Connection: Upgrade\r\n" +
                                 $"Sec-WebSocket-Accept: {accept}\r\n\r\n";
                byte[] ub = Encoding.UTF8.GetBytes(upgrade);
                stream.Write(ub, 0, ub.Length);
                stream.Flush();

                member = new HostMember
                {
                    Client = client,
                    Stream = stream,
                    PlayerId = "p_" + Guid.NewGuid().ToString("N").Substring(0, 10)
                };
                lock (_stateLock) _clients.Add(member);

                using (var fragMs = new MemoryStream())
                {
                    int fragOpcode = 0;
                    while (!ct.IsCancellationRequested && !member.Closed)
                    {
                        byte[] head = await ReadExactAsync(stream, 2, ct);
                        if (head == null) break;

                        bool fin = (head[0] & 0x80) != 0;
                        int opcode = head[0] & 0x0F;
                        bool masked = (head[1] & 0x80) != 0;
                        long len = head[1] & 0x7F;

                        if (len == 126)
                        {
                            byte[] ext = await ReadExactAsync(stream, 2, ct);
                            if (ext == null) break;
                            len = (ext[0] << 8) | ext[1];
                        }
                        else if (len == 127)
                        {
                            byte[] ext = await ReadExactAsync(stream, 8, ct);
                            if (ext == null) break;
                            len = 0;
                            for (int i = 0; i < 8; i++) len = (len << 8) | ext[i];
                        }

                        if (len < 0 || len > MaxPayloadBytes) break;

                        byte[] maskKey = null;
                        if (masked)
                        {
                            maskKey = await ReadExactAsync(stream, 4, ct);
                            if (maskKey == null) break;
                        }

                        byte[] payload = len > 0 ? await ReadExactAsync(stream, (int)len, ct) : Array.Empty<byte>();
                        if (payload == null) break;

                        if (masked && maskKey != null)
                        {
                            for (int i = 0; i < payload.Length; i++) payload[i] ^= maskKey[i & 3];
                        }

                        if (opcode == 0x08) // Close
                        {
                            byte[] closeFrame = EncodeFrame(0x08, Array.Empty<byte>());
                            lock (member.SendLock) { try { stream.Write(closeFrame, 0, closeFrame.Length); } catch { } }
                            break;
                        }
                        if (opcode == 0x09) // Ping
                        {
                            byte[] pongFrame = EncodeFrame(0x0A, payload);
                            lock (member.SendLock) { try { stream.Write(pongFrame, 0, pongFrame.Length); } catch { } }
                            continue;
                        }
                        if (opcode == 0x0A) continue; // Pong

                        if (opcode == 0x01 || opcode == 0x02)
                        {
                            if (fin)
                            {
                                if (opcode == 0x01)
                                {
                                    _incomingFrames.Enqueue(new IncomingFrame { Member = member, RawJson = Encoding.UTF8.GetString(payload) });
                                }
                            }
                            else
                            {
                                fragOpcode = opcode;
                                fragMs.SetLength(0);
                                fragMs.Write(payload, 0, payload.Length);
                            }
                        }
                        else if (opcode == 0x00 && fragOpcode != 0)
                        {
                            if (fragMs.Length + payload.Length > MaxPayloadBytes) break;
                            fragMs.Write(payload, 0, payload.Length);
                            if (fin)
                            {
                                bool wasText = fragOpcode == 0x01;
                                fragOpcode = 0;
                                string fullText = wasText ? Encoding.UTF8.GetString(fragMs.ToArray()) : null;
                                fragMs.SetLength(0);
                                if (wasText && fullText != null)
                                {
                                    _incomingFrames.Enqueue(new IncomingFrame { Member = member, RawJson = fullText });
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                {
                    LastError = ex.Message;
                    Debug.LogWarning("[EmbeddedCoopHostServer] Client error: " + ex.Message);
                }
            }
            finally
            {
                if (member != null)
                {
                    _disconnectedMembers.Enqueue(member);
                }
                else
                {
                    try { client.Close(); } catch { }
                }
            }
        }

        private void HandleProtocolMessage(HostMember member, string raw)
        {
            CoopEnvelope msg;
            try
            {
                msg = JsonUtility.FromJson<CoopEnvelope>(raw);
            }
            catch
            {
                return;
            }
            if (msg == null || string.IsNullOrEmpty(msg.type)) return;

            lock (_stateLock)
            {
                switch (msg.type)
                {
                    case "ping":
                        member.SendJson(JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "pong",
                            t = msg.t,
                            serverNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                        }));
                        break;

                    case "create_room":
                    {
                        RemoveMemberLocked(member);
                        if (!string.IsNullOrWhiteSpace(msg.playerId)) member.PlayerId = msg.playerId.Trim();
                        member.Nickname = SanitizeNick(msg.nickname);
                        string code = GenerateRoomCodeLocked();
                        var room = new HostRoom { Code = code, HostId = member.PlayerId };
                        room.Players[member.PlayerId] = member;
                        room.Order.Add(member.PlayerId);
                        _rooms[code] = room;
                        member.RoomCode = code;
                        member.WorkshopOwnerId = member.PlayerId;
                        member.BellReady = false;

                        member.SendJson(JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "room_joined",
                            roomCode = code,
                            playerId = member.PlayerId,
                            isHost = true,
                            hostId = room.HostId,
                            players = BuildPlayerDtos(room),
                            cachedSnapshot = ""
                        }));
                        break;
                    }

                    case "join_room":
                    {
                        string code = (msg.roomCode ?? "").Trim().ToUpperInvariant();
                        if (!_rooms.TryGetValue(code, out HostRoom room))
                        {
                            member.SendJson(JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "error",
                                code = "room_not_found",
                                message = "未找到该房间码，请确认后重试"
                            }));
                            return;
                        }
                        if (!string.IsNullOrEmpty(member.RoomCode) && member.RoomCode != code)
                        {
                            RemoveMemberLocked(member);
                        }
                        string pid = !string.IsNullOrWhiteSpace(msg.playerId) ? msg.playerId.Trim() : member.PlayerId;
                        bool exists = room.Players.TryGetValue(pid, out HostMember oldMember);
                        if (!exists && room.Players.Count >= MaxPlayers)
                        {
                            member.SendJson(JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "error",
                                code = "room_full",
                                message = "房间已满（最多4人）"
                            }));
                            return;
                        }

                        member.PlayerId = pid;
                        member.Nickname = SanitizeNick(msg.nickname);
                        member.RoomCode = code;
                        member.WorkshopOwnerId = pid;
                        member.BellReady = false;
                        if (exists && oldMember != member)
                        {
                            oldMember.RoomCode = null;
                            oldMember.Close();
                        }
                        room.Players[pid] = member;
                        if (!room.Order.Contains(pid)) room.Order.Add(pid);

                        bool isHost = room.HostId == pid;
                        member.SendJson(JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "room_joined",
                            roomCode = code,
                            playerId = pid,
                            isHost = isHost,
                            hostId = room.HostId,
                            players = BuildPlayerDtos(room),
                            cachedSnapshot = room.CachedSnapshot ?? ""
                        }));
                        BroadcastRoomStateLocked(room);
                        if (!isHost && room.Players.TryGetValue(room.HostId, out HostMember host))
                        {
                            host.SendJson(JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "request_snapshot",
                                forPlayerId = pid,
                                forName = member.Nickname
                            }));
                        }
                        break;
                    }

                    case "leave_room":
                        RemoveMemberLocked(member);
                        member.SendJson(JsonUtility.ToJson(new CoopEnvelope { type = "left_room" }));
                        break;

                    case "pose":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        string json = JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "pose",
                            playerId = member.PlayerId,
                            workshopOwnerId = string.IsNullOrEmpty(member.WorkshopOwnerId) ? member.PlayerId : member.WorkshopOwnerId,
                            x = msg.x, y = msg.y, z = msg.z,
                            yaw = msg.yaw, pitch = msg.pitch,
                            holding = msg.holding,
                            swordLevel = msg.swordLevel,
                            swordForm = msg.swordForm,
                            forgedBy = msg.forgedBy,
                            swinging = msg.swinging
                        });
                        BroadcastLocked(room, json, member.PlayerId);
                        break;
                    }

                    case "workshop_snapshot":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        if (string.IsNullOrEmpty(msg.snapshot)) return;
                        member.WorkshopSnapshot = msg.snapshot;
                        int newDay = Mathf.Max(1, msg.day > 0 ? msg.day : member.Day);
                        int newCount = Mathf.Max(0, msg.swordCount);
                        bool metaChanged = newDay != member.Day || newCount != member.SwordCount;
                        member.Day = newDay;
                        member.SwordCount = newCount;
                        string fwd = JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "workshop_snapshot",
                            ownerPlayerId = member.PlayerId,
                            ownerName = member.Nickname,
                            snapshot = msg.snapshot
                        });
                        foreach (var kv in room.Players)
                        {
                            if (kv.Key == member.PlayerId) continue;
                            if (kv.Value.WorkshopOwnerId == member.PlayerId) kv.Value.SendJson(fwd);
                        }
                        if (metaChanged) BroadcastRoomStateLocked(room);
                        break;
                    }

                    case "visit_workshop":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        string reqTarget = string.IsNullOrEmpty(msg.targetPlayerId) ? member.PlayerId : msg.targetPlayerId;
                        if (!room.Players.TryGetValue(reqTarget, out HostMember target)) target = member;
                        string prevOwner = member.WorkshopOwnerId;
                        member.WorkshopOwnerId = target.PlayerId;
                        BroadcastRoomStateLocked(room);
                        if (target.PlayerId != member.PlayerId)
                        {
                            if (!string.IsNullOrEmpty(target.WorkshopSnapshot))
                            {
                                member.SendJson(JsonUtility.ToJson(new CoopEnvelope
                                {
                                    type = "workshop_snapshot",
                                    ownerPlayerId = target.PlayerId,
                                    ownerName = target.Nickname,
                                    snapshot = target.WorkshopSnapshot
                                }));
                            }
                            target.SendJson(JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "request_workshop_snapshot",
                                forPlayerId = member.PlayerId,
                                forName = member.Nickname
                            }));
                            if (prevOwner != target.PlayerId)
                            {
                                BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                                {
                                    type = "coop_notice",
                                    message = $"{member.Nickname} 推门串门，进入了 {target.Nickname} 的工坊！"
                                }), null);
                            }
                        }
                        else if (!string.IsNullOrEmpty(prevOwner) && prevOwner != member.PlayerId)
                        {
                            BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "coop_notice",
                                message = $"{member.Nickname} 推门回到了自己的工坊"
                            }), null);
                        }
                        break;
                    }

                    case "bell_ready":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        member.BellReady = msg.ready;
                        int readyCount = 0;
                        foreach (var kv in room.Players) if (kv.Value.BellReady) readyCount++;
                        BroadcastRoomStateLocked(room);
                        if (readyCount < room.Players.Count)
                        {
                            BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "coop_notice",
                                message = member.BellReady
                                    ? $"{member.Nickname} 已敲钟等待进入下一天（{readyCount}/{room.Players.Count}）"
                                    : $"{member.Nickname} 取消了敲钟等待（{readyCount}/{room.Players.Count}）"
                            }), null);
                        }
                        CheckAndTriggerAllBellAdvanceLocked(room);
                        break;
                    }

                    case "steal_sword":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        if (string.IsNullOrEmpty(msg.targetPlayerId) || !room.Players.TryGetValue(msg.targetPlayerId, out HostMember target) || target == member)
                        {
                            member.SendJson(JsonUtility.ToJson(new CoopEnvelope { type = "sword_transfer_result", ok = false, message = "目标工坊已离线" }));
                            return;
                        }
                        target.SendJson(JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "steal_sword_request",
                            fromPlayerId = member.PlayerId,
                            fromName = member.Nickname,
                            swordId = msg.swordId
                        }));
                        break;
                    }

                    case "sword_transfer_result":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        HostMember thief = (!string.IsNullOrEmpty(msg.toPlayerId) && room.Players.TryGetValue(msg.toPlayerId, out var t)) ? t : null;
                        if (thief != null)
                        {
                            thief.SendJson(JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "sword_transfer_result",
                                ok = msg.ok,
                                fromPlayerId = member.PlayerId,
                                fromName = member.Nickname,
                                swordJson = msg.swordJson,
                                swordName = msg.swordName,
                                swordLevel = msg.swordLevel,
                                forgedBy = msg.forgedBy,
                                message = msg.message
                            }));
                        }
                        if (msg.ok)
                        {
                            string notice = !string.IsNullOrEmpty(msg.message)
                                ? msg.message
                                : $"{(thief != null ? thief.Nickname : "队友")} 顺走了 {member.Nickname} 的 +{msg.swordLevel} {msg.swordName}！";
                            BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope { type = "coop_notice", message = notice }), null);
                        }
                        break;
                    }

                    case "gift_sword":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        if (string.IsNullOrEmpty(msg.targetPlayerId) || !room.Players.TryGetValue(msg.targetPlayerId, out HostMember target) || target == member) return;
                        if (string.IsNullOrEmpty(msg.swordJson)) return;
                        target.SendJson(JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "gift_sword_receive",
                            fromPlayerId = member.PlayerId,
                            fromName = member.Nickname,
                            swordJson = msg.swordJson,
                            swordName = msg.swordName,
                            swordLevel = msg.swordLevel,
                            forgedBy = msg.forgedBy,
                            x = msg.x,
                            z = msg.z
                        }));
                        BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "coop_notice",
                            message = $"{member.Nickname} 把 +{msg.swordLevel} {msg.swordName} 留在了 {target.Nickname} 工坊地上！"
                        }), null);
                        break;
                    }

                    case "showcase_sword":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "showcase_sword",
                            fromPlayerId = member.PlayerId,
                            fromName = member.Nickname,
                            workshopOwnerId = string.IsNullOrEmpty(member.WorkshopOwnerId) ? member.PlayerId : member.WorkshopOwnerId,
                            swordName = msg.swordName,
                            swordLevel = msg.swordLevel,
                            swordValue = msg.swordValue,
                            swordForm = msg.swordForm,
                            forgedBy = string.IsNullOrEmpty(msg.forgedBy) ? member.Nickname : msg.forgedBy
                        }), null);
                        break;
                    }

                    case "coop_action":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        if (room.Players.TryGetValue(room.HostId, out HostMember host))
                        {
                            host.SendJson(JsonUtility.ToJson(new CoopEnvelope
                            {
                                type = "coop_action",
                                fromPlayerId = member.PlayerId,
                                fromName = member.Nickname,
                                action = msg.action,
                                intArg = msg.intArg,
                                strArg = msg.strArg,
                                clientRttMs = msg.clientRttMs
                            }));
                        }
                        break;
                    }

                    case "room_snapshot":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        if (room.HostId != member.PlayerId || string.IsNullOrEmpty(msg.snapshot)) return;
                        room.CachedSnapshot = msg.snapshot;
                        BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope { type = "room_snapshot", snapshot = msg.snapshot }), member.PlayerId);
                        break;
                    }

                    case "fx_event":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        if (room.HostId != member.PlayerId) return;
                        BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "fx_event",
                            kind = msg.kind,
                            actorPlayerId = string.IsNullOrEmpty(msg.actorPlayerId) ? member.PlayerId : msg.actorPlayerId,
                            actorName = string.IsNullOrEmpty(msg.actorName) ? member.Nickname : msg.actorName,
                            outcome = msg.outcome,
                            syncCombo = msg.syncCombo,
                            message = msg.message,
                            x = msg.x, y = msg.y, z = msg.z
                        }), member.PlayerId);
                        break;
                    }

                    case "quick_emote":
                    {
                        if (string.IsNullOrEmpty(member.RoomCode) || !_rooms.TryGetValue(member.RoomCode, out HostRoom room)) return;
                        if (msg.emoteId < 0 || msg.emoteId > MaxEmoteId) return;
                        BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "quick_emote",
                            fromPlayerId = member.PlayerId,
                            fromName = member.Nickname,
                            emoteId = msg.emoteId
                        }), null);
                        break;
                    }
                }
            }
        }

        private static void CheckAndTriggerAllBellAdvanceLocked(HostRoom room)
        {
            if (room == null || room.Players.Count == 0) return;
            foreach (var kv in room.Players)
            {
                if (!kv.Value.BellReady) return;
            }
            foreach (var kv in room.Players)
            {
                kv.Value.BellReady = false;
            }
            BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
            {
                type = "advance_day",
                roomCode = room.Code,
                message = "全员已敲钟！所有工坊同步进入下一天！"
            }), null);
            BroadcastRoomStateLocked(room);
        }

        private void RemoveMemberLocked(HostMember member)
        {
            if (string.IsNullOrEmpty(member.RoomCode)) return;
            string code = member.RoomCode;
            string pid = member.PlayerId;
            member.RoomCode = null;
            member.BellReady = false;
            member.WorkshopOwnerId = pid;
            if (!_rooms.TryGetValue(code, out HostRoom room)) return;
            if (!room.Players.TryGetValue(pid, out HostMember cur) || cur != member) return;

            room.Players.Remove(pid);
            room.Order.Remove(pid);
            if (room.Players.Count == 0)
            {
                _rooms.Remove(code);
                return;
            }
            foreach (var kv in room.Players)
            {
                if (kv.Value.WorkshopOwnerId == pid)
                {
                    kv.Value.WorkshopOwnerId = kv.Value.PlayerId;
                    kv.Value.SendJson(JsonUtility.ToJson(new CoopEnvelope
                    {
                        type = "force_return_home",
                        message = $"{member.Nickname} 离开了房间，已自动回到你的工坊"
                    }));
                }
            }
            if (room.HostId == pid)
            {
                room.HostId = room.Order[0];
                string nextName = room.Players.TryGetValue(room.HostId, out HostMember nh) ? nh.Nickname : "";
                BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
                {
                    type = "host_changed",
                    roomCode = code,
                    hostId = room.HostId,
                    hostName = nextName
                }), null);
            }
            BroadcastRoomStateLocked(room);
            CheckAndTriggerAllBellAdvanceLocked(room);
        }

        private static CoopPlayerDto[] BuildPlayerDtos(HostRoom room)
        {
            var list = new CoopPlayerDto[room.Order.Count];
            for (int i = 0; i < room.Order.Count; i++)
            {
                if (!room.Players.TryGetValue(room.Order[i], out HostMember m)) continue;
                list[i] = new CoopPlayerDto
                {
                    playerId = m.PlayerId,
                    nickname = m.Nickname,
                    slot = i,
                    isHost = m.PlayerId == room.HostId,
                    workshopOwnerId = string.IsNullOrEmpty(m.WorkshopOwnerId) ? m.PlayerId : m.WorkshopOwnerId,
                    bellReady = m.BellReady,
                    day = m.Day,
                    swordCount = m.SwordCount
                };
            }
            return list;
        }

        private static void BroadcastRoomStateLocked(HostRoom room)
        {
            BroadcastLocked(room, JsonUtility.ToJson(new CoopEnvelope
            {
                type = "room_state",
                roomCode = room.Code,
                hostId = room.HostId,
                players = BuildPlayerDtos(room)
            }), null);
        }

        private static void BroadcastLocked(HostRoom room, string json, string excludePlayerId)
        {
            foreach (var kv in room.Players)
            {
                if (excludePlayerId != null && kv.Key == excludePlayerId) continue;
                kv.Value.SendJson(json);
            }
        }

        private string GenerateRoomCodeLocked()
        {
            for (int a = 0; a < 100; a++)
            {
                char[] chars = new char[6];
                for (int i = 0; i < 6; i++) chars[i] = RoomAlphabet[_rng.Next(RoomAlphabet.Length)];
                string code = new string(chars);
                if (!_rooms.ContainsKey(code)) return code;
            }
            return Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
        }

        private static string SanitizeNick(string raw)
        {
            string s = (raw ?? "").Trim().Replace("\r", "").Replace("\n", "");
            if (s.Length > 16) s = s.Substring(0, 16);
            return string.IsNullOrEmpty(s) ? "无名铁匠" : s;
        }

        private static async Task<string> ReadHttpHeaderAsync(NetworkStream stream, CancellationToken ct)
        {
            using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeoutCts.CancelAfter(5000);
                var sb = new StringBuilder();
                byte[] buf = new byte[1];
                int max = 8192;
                while (sb.Length < max)
                {
                    int n = await stream.ReadAsync(buf, 0, 1, timeoutCts.Token);
                    if (n <= 0) return null;
                    sb.Append((char)buf[0]);
                    if (sb.Length >= 4 && sb[sb.Length - 4] == '\r' && sb[sb.Length - 3] == '\n' && sb[sb.Length - 2] == '\r' && sb[sb.Length - 1] == '\n')
                        return sb.ToString();
                }
                return null;
            }
        }

        /// <summary>
        /// Zero-reflection RFC 6455 / RFC 3174 SHA-1 WebSocket accept key computation.
        /// Immune to Android IL2CPP CryptoConfig stripping of SHA1.Create().
        /// </summary>
        public static string ComputeWebSocketAcceptKey(string secWebSocketKey)
        {
            byte[] input = Encoding.ASCII.GetBytes((secWebSocketKey ?? "").Trim() + WsGuid);
            return Convert.ToBase64String(ComputeSha1(input));
        }

        private static byte[] ComputeSha1(byte[] data)
        {
            ulong bitLen = (ulong)data.Length * 8UL;
            int padLen = (56 - ((data.Length + 1) % 64) + 64) % 64;
            byte[] msg = new byte[data.Length + 1 + padLen + 8];
            Buffer.BlockCopy(data, 0, msg, 0, data.Length);
            msg[data.Length] = 0x80;
            for (int i = 0; i < 8; i++)
            {
                msg[msg.Length - 1 - i] = (byte)((bitLen >> (8 * i)) & 0xFF);
            }

            uint h0 = 0x67452301u, h1 = 0xEFCDAB89u, h2 = 0x98BADCFEu, h3 = 0x10325476u, h4 = 0xC3D2E1F0u;
            uint[] w = new uint[80];

            for (int offset = 0; offset < msg.Length; offset += 64)
            {
                for (int i = 0; i < 16; i++)
                {
                    int j = offset + i * 4;
                    w[i] = ((uint)msg[j] << 24) | ((uint)msg[j + 1] << 16) | ((uint)msg[j + 2] << 8) | msg[j + 3];
                }
                for (int i = 16; i < 80; i++)
                {
                    uint v = w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16];
                    w[i] = (v << 1) | (v >> 31);
                }

                uint a = h0, b = h1, c = h2, d = h3, e = h4;
                for (int i = 0; i < 80; i++)
                {
                    uint f, k;
                    if (i < 20) { f = (b & c) | ((~b) & d); k = 0x5A827999u; }
                    else if (i < 40) { f = b ^ c ^ d; k = 0x6ED9EBA1u; }
                    else if (i < 60) { f = (b & c) | (b & d) | (c & d); k = 0x8F1BBCDCu; }
                    else { f = b ^ c ^ d; k = 0xCA62C1D6u; }

                    uint temp = ((a << 5) | (a >> 27)) + f + e + k + w[i];
                    e = d; d = c; c = (b << 30) | (b >> 2); b = a; a = temp;
                }
                h0 += a; h1 += b; h2 += c; h3 += d; h4 += e;
            }

            byte[] hash = new byte[20];
            uint[] hs = { h0, h1, h2, h3, h4 };
            for (int i = 0; i < 5; i++)
            {
                hash[i * 4] = (byte)((hs[i] >> 24) & 0xFF);
                hash[i * 4 + 1] = (byte)((hs[i] >> 16) & 0xFF);
                hash[i * 4 + 2] = (byte)((hs[i] >> 8) & 0xFF);
                hash[i * 4 + 3] = (byte)(hs[i] & 0xFF);
            }
            return hash;
        }

        private static async Task<byte[]> ReadExactAsync(NetworkStream stream, int count, CancellationToken ct)
        {
            byte[] buf = new byte[count];
            int read = 0;
            while (read < count)
            {
                int n = await stream.ReadAsync(buf, read, count - read, ct);
                if (n <= 0) return null;
                read += n;
            }
            return buf;
        }

        private static byte[] EncodeFrame(byte opcode, byte[] payload)
        {
            int len = payload.Length;
            byte[] header;
            if (len < 126)
            {
                header = new byte[2];
                header[0] = (byte)(0x80 | (opcode & 0x0F));
                header[1] = (byte)len;
            }
            else if (len < 65536)
            {
                header = new byte[4];
                header[0] = (byte)(0x80 | (opcode & 0x0F));
                header[1] = 126;
                header[2] = (byte)((len >> 8) & 0xFF);
                header[3] = (byte)(len & 0xFF);
            }
            else
            {
                header = new byte[10];
                header[0] = (byte)(0x80 | (opcode & 0x0F));
                header[1] = 127;
                long l = len;
                for (int i = 7; i >= 0; i--)
                {
                    header[2 + i] = (byte)(l & 0xFF);
                    l >>= 8;
                }
            }
            byte[] frame = new byte[header.Length + len];
            Buffer.BlockCopy(header, 0, frame, 0, header.Length);
            if (len > 0) Buffer.BlockCopy(payload, 0, frame, header.Length, len);
            return frame;
        }
#endif
    }
}
