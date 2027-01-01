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

        public static bool IsSupportedOnCurrentPlatform => ForgeTax.Platform.PlatformFeatureFlags.SupportsLocalHostAndIpv6;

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
        public string LastError { get; private set; } = "";
        public event Action OnRoomsChanged;

        private float _beaconTimer;
        private float _pruneTimer;

#if !UNITY_WEBGL || UNITY_EDITOR
        private struct RawBeaconPacket
        {
            public string Json;
            public string RemoteIp;
        }

        private UdpClient _listenClient;
        private CancellationTokenSource _listenCts;
        private readonly ConcurrentQueue<RawBeaconPacket> _rawRxQueue = new ConcurrentQueue<RawBeaconPacket>();
#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _multicastLock;
#endif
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
            LastError = "";
            AcquireAndroidMulticastLock();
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
                            if (!string.IsNullOrEmpty(json))
                            {
                                // Enqueue raw JSON only — NEVER call UnityEngine.JsonUtility on a background thread!
                                _rawRxQueue.Enqueue(new RawBeaconPacket
                                {
                                    Json = json,
                                    RemoteIp = res.RemoteEndPoint.Address.ToString()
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
                LastError = ex.Message;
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
            ReleaseAndroidMulticastLock();
#endif
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private void AcquireAndroidMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (_multicastLock != null) return;
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) return;
                    using (var appContext = activity.Call<AndroidJavaObject>("getApplicationContext"))
                    using (var wifiManager = appContext.Call<AndroidJavaObject>("getSystemService", "wifi"))
                    {
                        if (wifiManager == null) return;
                        _multicastLock = wifiManager.Call<AndroidJavaObject>("createMulticastLock", "ForgetaxLanDiscovery");
                        if (_multicastLock != null)
                        {
                            _multicastLock.Call("setReferenceCounted", false);
                            _multicastLock.Call("acquire");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CoopLanDiscovery] MulticastLock acquire skipped: " + ex.Message);
            }
#endif
        }

        private void ReleaseAndroidMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var lockObj = _multicastLock;
            _multicastLock = null;
            if (lockObj == null) return;
            try
            {
                if (lockObj.Call<bool>("isHeld")) lockObj.Call("release");
            }
            catch { }
            try { lockObj.Dispose(); } catch { }
#endif
        }
#endif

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
            while (_rawRxQueue.TryDequeue(out RawBeaconPacket pkt))
            {
                LanBeaconDto dto;
                try { dto = JsonUtility.FromJson<LanBeaconDto>(pkt.Json); }
                catch { continue; }
                if (dto == null || dto.app != "forgetax" || string.IsNullOrEmpty(dto.roomCode)) continue;

                var rx = new DiscoveredLanRoom
                {
                    roomCode = dto.roomCode.Trim().ToUpperInvariant(),
                    hostName = string.IsNullOrEmpty(dto.hostName) ? "房主" : dto.hostName,
                    hostIp = pkt.RemoteIp,
                    port = dto.port > 0 ? dto.port : 8787,
                    players = Mathf.Max(1, dto.players),
                    maxPlayers = dto.maxPlayers > 0 ? dto.maxPlayers : 4,
                    lastSeenUnscaledTime = now
                };
                if (!string.IsNullOrEmpty(ownCode) && rx.roomCode == ownCode) continue;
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
                    try { udp.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort)); } catch { }
                    string lanIp = EmbeddedCoopHostServer.Instance != null ? EmbeddedCoopHostServer.Instance.LanIpv4 : "";
                    if (!string.IsNullOrEmpty(lanIp))
                    {
                        string[] octets = lanIp.Split('.');
                        if (octets.Length == 4 && IPAddress.TryParse($"{octets[0]}.{octets[1]}.{octets[2]}.255", out IPAddress subnetBcast))
                        {
                            try { udp.Send(bytes, bytes.Length, new IPEndPoint(subnetBcast, DiscoveryPort)); } catch { }
                        }
                    }
                }
            }
            catch { }
        }
#endif
    }
}
