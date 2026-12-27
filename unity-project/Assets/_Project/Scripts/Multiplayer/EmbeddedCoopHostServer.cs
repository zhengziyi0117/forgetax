using System;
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
        public static bool IsSupportedOnCurrentPlatform
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return false;
#else
                return true;
#endif
            }
        }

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
        public int Port { get; private set; } = 8787;
        public bool IsDualStackIpv6 { get; private set; }
        public string LanIpv4 { get; private set; } = "";
        public string PublicIpv6 { get; private set; } = "";
        public string LastError { get; private set; } = "";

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
            try
            {
                string fallbackV4 = "";
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation uni in props.UnicastAddresses)
                    {
                        IPAddress addr = uni.Address;
                        if (IPAddress.IsLoopback(addr)) continue;

                        if (addr.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string s = addr.ToString();
                            if (s.StartsWith("192.168.") || s.StartsWith("10.") || IsPrivate172(s))
                            {
                                if (string.IsNullOrEmpty(LanIpv4)) LanIpv4 = s;
                            }
                            else if (string.IsNullOrEmpty(fallbackV4))
                            {
                                fallbackV4 = s;
                            }
                        }
                        else if (addr.AddressFamily == AddressFamily.InterNetworkV6)
                        {
                            if (addr.IsIPv6LinkLocal || addr.IsIPv6SiteLocal || addr.IsIPv6Multicast) continue;
                            byte[] bytes = addr.GetAddressBytes();
                            if (bytes.Length == 16 && (bytes[0] & 0xE0) == 0x20) // Global unicast 2000::/3
                            {
                                string s = addr.ToString();
                                int pct = s.IndexOf('%');
                                if (pct >= 0) s = s.Substring(0, pct);
                                if (string.IsNullOrEmpty(PublicIpv6)) PublicIpv6 = s;
                            }
                        }
                    }
                }
                if (string.IsNullOrEmpty(LanIpv4)) LanIpv4 = fallbackV4;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[EmbeddedCoopHostServer] Address scan failed: " + ex.Message);
            }
#endif
        }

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
        private const string WsGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B05";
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

        private readonly object _stateLock = new object();
        private readonly Dictionary<string, HostRoom> _rooms = new Dictionary<string, HostRoom>();
        private readonly HashSet<HostMember> _clients = new HashSet<HostMember>();
        private readonly System.Random _rng = new System.Random();
        private TcpListener _listener;
        private CancellationTokenSource _cts;

        public bool StartServer(int port = 8787)
        {
            if (IsRunning && Port == port) return true;
            StopServer();
            RefreshLocalAddresses();
            Port = port > 0 ? port : 8787;
            LastError = "";

            try
            {
                try
                {
                    var v6 = new TcpListener(IPAddress.IPv6Any, Port);
                    v6.Server.DualMode = true;
                    v6.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    v6.Start();
                    _listener = v6;
                    IsDualStackIpv6 = true;
                }
                catch (SocketException)
                {
                    var v4 = new TcpListener(IPAddress.Any, Port);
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
                Debug.Log($"[EmbeddedCoopHostServer] Started port={Port}, dualStackIPv6={IsDualStackIpv6}, LAN={LanIpv4}, IPv6={PublicIpv6}");
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                IsRunning = false;
                Debug.LogWarning("[EmbeddedCoopHostServer] Start failed: " + ex.Message);
                return false;
            }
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
                string requestHeader = ReadHttpHeader(stream);
                if (string.IsNullOrEmpty(requestHeader))
                {
                    client.Close();
                    return;
                }

                if (!requestHeader.Contains("Upgrade: websocket") && !requestHeader.Contains("upgrade: websocket"))
                {
                    string body = "{\"ok\":true,\"service\":\"forgetax-embedded-host\",\"protocol\":\"v1\"}";
                    string resp = $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}";
                    byte[] rb = Encoding.UTF8.GetBytes(resp);
                    stream.Write(rb, 0, rb.Length);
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
                string accept;
                using (SHA1 sha1 = SHA1.Create())
                {
                    accept = Convert.ToBase64String(sha1.ComputeHash(Encoding.UTF8.GetBytes(key + WsGuid)));
                }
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
                                if (opcode == 0x01) HandleProtocolMessage(member, Encoding.UTF8.GetString(payload));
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
                                if (wasText && fullText != null) HandleProtocolMessage(member, fullText);
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (member != null)
                {
                    lock (_stateLock)
                    {
                        _clients.Remove(member);
                        RemoveMemberLocked(member);
                    }
                    member.Close();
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
                            x = msg.x, y = msg.y, z = msg.z,
                            yaw = msg.yaw, pitch = msg.pitch,
                            holding = msg.holding,
                            swordLevel = msg.swordLevel,
                            swordForm = msg.swordForm,
                            swinging = msg.swinging
                        });
                        BroadcastLocked(room, json, member.PlayerId);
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

        private void RemoveMemberLocked(HostMember member)
        {
            if (string.IsNullOrEmpty(member.RoomCode)) return;
            string code = member.RoomCode;
            string pid = member.PlayerId;
            member.RoomCode = null;
            if (!_rooms.TryGetValue(code, out HostRoom room)) return;
            if (!room.Players.TryGetValue(pid, out HostMember cur) || cur != member) return;

            room.Players.Remove(pid);
            room.Order.Remove(pid);
            if (room.Players.Count == 0)
            {
                _rooms.Remove(code);
                return;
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
                    isHost = m.PlayerId == room.HostId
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

        private static string ReadHttpHeader(NetworkStream stream)
        {
            var sb = new StringBuilder();
            byte[] buf = new byte[1];
            int max = 8192;
            while (sb.Length < max)
            {
                int n = stream.Read(buf, 0, 1);
                if (n <= 0) return null;
                sb.Append((char)buf[0]);
                if (sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n")
                    return sb.ToString();
            }
            return null;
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
