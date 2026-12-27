using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ForgeTax.Multiplayer
{
    [Serializable]
    public sealed class DiscoveredLanRoom
    {
        public string roomCode;
        public string hostName;
        public string hostIp;
        public int port;
        public int players;
        public int maxPlayers;
        public float lastSeenUnscaledTime;

        public string WsUrl => $"ws://{hostIp}:{port}/ws";
    }

    [Serializable]
    internal sealed class LanBeaconDto
    {
        public string app;
        public int v;
        public string roomCode;
        public string hostName;
        public int port;
        public int players;
        public int maxPlayers;
    }

    /// <summary>
    /// Zero-config UDP LAN auto-discovery (port 8788):
    /// - Broadcasts when EmbeddedCoopHostServer is running and hosting a room.
    /// - Listens while CoopLobbyOverlay is open so friends on the same Wi-Fi/hotspot join with 1 tap.
    /// Automatically disabled as a clean no-op on WebGL / WeChat MiniGame.
    /// </summary>
    public sealed class CoopLanDiscovery : MonoBehaviour
    {
        public const int DiscoveryPort = 8788;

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

        public static CoopLanDiscovery Instance { get; private set; }

        public static CoopLanDiscovery Ensure()
        {
            if (Instance != null) return Instance;
            var existing = FindObjectOfType<CoopLanDiscovery>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("[CoopLanDiscovery]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CoopLanDiscovery>();
            return Instance;
        }

        public List<DiscoveredLanRoom> DiscoveredRooms { get; } = new List<DiscoveredLanRoom>();
        public event Action OnRoomsChanged;

        private float _beaconTimer;
        private float _pruneTimer;

#if !UNITY_WEBGL || UNITY_EDITOR
        private UdpClient _listenClient;
        private CancellationTokenSource _listenCts;
        private readonly ConcurrentQueue<DiscoveredLanRoom> _rxQueue = new ConcurrentQueue<DiscoveredLanRoom>();
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            StopListening();
            if (Instance == this) Instance = null;
        }

        public void StartListening()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_listenClient != null) return;
            try
            {
                _listenClient = new UdpClient();
                _listenClient.ExclusiveAddressUse = false;
                _listenClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listenClient.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                _listenCts = new CancellationTokenSource();
                var ct = _listenCts.Token;
                var client = _listenClient;
                Task.Run(async () =>
                {
                    while (!ct.IsCancellationRequested)
                    {
                        try
                        {
                            var res = await client.ReceiveAsync();
                            string json = Encoding.UTF8.GetString(res.Buffer);
                            LanBeaconDto dto = JsonUtility.FromJson<LanBeaconDto>(json);
                            if (dto != null && dto.app == "forgetax" && !string.IsNullOrEmpty(dto.roomCode))
                            {
                                _rxQueue.Enqueue(new DiscoveredLanRoom
                                {
                                    roomCode = dto.roomCode.Trim().ToUpperInvariant(),
                                    hostName = string.IsNullOrEmpty(dto.hostName) ? "房主" : dto.hostName,
                                    hostIp = res.RemoteEndPoint.Address.ToString(),
                                    port = dto.port > 0 ? dto.port : 8787,
                                    players = Mathf.Max(1, dto.players),
                                    maxPlayers = dto.maxPlayers > 0 ? dto.maxPlayers : 4
                                });
                            }
                        }
                        catch
                        {
                            if (ct.IsCancellationRequested) break;
                        }
                    }
                }, ct);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CoopLanDiscovery] Listen bind skipped: " + ex.Message);
                StopListening();
            }
#endif
        }

        public void StopListening()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var cts = _listenCts; _listenCts = null;
            var client = _listenClient; _listenClient = null;
            try { cts?.Cancel(); } catch { }
            try { client?.Close(); } catch { }
            try { client?.Dispose(); } catch { }
            try { cts?.Dispose(); } catch { }
#endif
        }

        private void Update()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            // Broadcast LAN beacon when hosting locally
            var host = EmbeddedCoopHostServer.Instance;
            var sess = CoopSessionManager.Instance;
            if (host != null && host.IsRunning && sess != null && sess.IsInRoom && sess.IsHost)
            {
                _beaconTimer -= Time.unscaledDeltaTime;
                if (_beaconTimer <= 0f)
                {
                    _beaconTimer = 1.5f;
                    SendBeacon(sess.RoomCode, sess.LocalNickname, host.Port, sess.Players.Count);
                }
            }

            bool changed = false;
            float now = Time.unscaledTime;
            string ownCode = (sess != null && sess.IsInRoom) ? sess.RoomCode : "";
            while (_rxQueue.TryDequeue(out DiscoveredLanRoom rx))
            {
                if (!string.IsNullOrEmpty(ownCode) && rx.roomCode == ownCode) continue;
                rx.lastSeenUnscaledTime = now;
                int idx = DiscoveredRooms.FindIndex(r => r.roomCode == rx.roomCode);
                if (idx >= 0)
                {
                    DiscoveredRooms[idx] = rx;
                }
                else
                {
                    DiscoveredRooms.Add(rx);
                }
                changed = true;
            }

            _pruneTimer -= Time.unscaledDeltaTime;
            if (_pruneTimer <= 0f)
            {
                _pruneTimer = 1.0f;
                int removed = DiscoveredRooms.RemoveAll(r => now - r.lastSeenUnscaledTime > 5.5f);
                if (removed > 0) changed = true;
            }

            if (changed) OnRoomsChanged?.Invoke();
#endif
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private static void SendBeacon(string roomCode, string hostName, int port, int players)
        {
            try
            {
                var dto = new LanBeaconDto
                {
                    app = "forgetax",
                    v = 1,
                    roomCode = roomCode,
                    hostName = string.IsNullOrEmpty(hostName) ? "房主" : hostName,
                    port = port,
                    players = Mathf.Clamp(players, 1, 4),
                    maxPlayers = 4
                };
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(dto));
                using (var udp = new UdpClient())
                {
                    udp.EnableBroadcast = true;
                    udp.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                }
            }
            catch { }
        }
#endif
    }
}
