using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using ForgeTax.Multiplayer;

namespace ForgeTax.Editor
{
    public static class CoopLoopbackProbe
    {
        private static int _passed;
        private static int _failed;

        private static void Check(string name, bool ok, string detail = "")
        {
            if (ok)
            {
                _passed++;
                Debug.Log($"[CoopLoopbackProbe] PASS: {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
            }
            else
            {
                _failed++;
                Debug.LogError($"[CoopLoopbackProbe] FAIL: {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
            }
        }

        public static void Run()
        {
            _passed = 0;
            _failed = 0;

            EmbeddedCoopHostServer host = null;
            CoopSessionManager sess = null;
            CoopLanDiscovery lan = null;
            GameObject hostGo = null;
            GameObject sessGo = null;
            GameObject lanGo = null;

            try
            {
                // 1. RFC 6455 SHA-1 test vector
                string accept = EmbeddedCoopHostServer.ComputeWebSocketAcceptKey("dGhlIHNhbXBsZSBub25jZQ==");
                Check("RFC6455_SHA1_AcceptKey", accept == "s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", $"got={accept}");

                // 2. URL normalization & invite parsing (IPv4 + IPv6)
                Check("Normalize_RawIpv6",
                    CoopSessionManager.NormalizeServerUrl("240e:390::1") == "ws://[240e:390::1]:8787/ws");
                Check("Normalize_BracketedIpv6",
                    CoopSessionManager.NormalizeServerUrl("[::1]:18787") == "ws://[::1]:18787/ws");
                Check("ParseInvite_FtIpv6",
                    CoopSessionManager.TryParseInviteLink("ft://[::1]:18787/ABCDEF", out string u1, out string c1)
                    && u1 == "ws://[::1]:18787/ws" && c1 == "ABCDEF",
                    $"url={u1}, code={c1}");
                Check("ParseInvite_BareIpv6",
                    CoopSessionManager.TryParseInviteLink("[240e:390::1]:8787/XYZ234", out string u2, out string c2)
                    && u2 == "ws://[240e:390::1]:8787/ws" && c2 == "XYZ234",
                    $"url={u2}, code={c2}");

                // 3. Start EmbeddedCoopHostServer on port 18787 (dual-stack IPv6+IPv4)
                hostGo = new GameObject("[ProbeHost]");
                host = hostGo.AddComponent<EmbeddedCoopHostServer>();
                bool started = host.StartServer(18787);
                Check("Host_StartServer", started && host.IsRunning, $"port={host.Port}, dualStack={host.IsDualStackIpv6}, bind={host.BindDiagnostic}, err={host.LastError}");
                Check("Host_DualStackIPv6", host.IsDualStackIpv6, $"bind={host.BindDiagnostic}");

                MethodInfo hostUpdate = typeof(EmbeddedCoopHostServer).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                Action pumpHost = () => { hostUpdate?.Invoke(host, null); };

                // 4. Host connects over IPv4 loopback (127.0.0.1) and creates a room
                string roomCode = "";
                using (var hostWs = new ClientWebSocket())
                using (var guestWs = new ClientWebSocket())
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                {
                    var hostConnTask = hostWs.ConnectAsync(new Uri($"ws://127.0.0.1:{host.Port}/ws"), cts.Token);
                    WaitPump(hostConnTask, pumpHost, 5000);
                    Check("IPv4_Loopback_Connect", hostWs.State == WebSocketState.Open, $"state={hostWs.State}");

                    string createJson = JsonUtility.ToJson(new CoopEnvelope
                    {
                        type = "create_room",
                        playerId = "p_host_test",
                        nickname = "HostSmith"
                    });
                    SendText(hostWs, createJson, cts.Token);
                    string joinedRaw = RecvTextPumping(hostWs, pumpHost, cts.Token, 5000);
                    CoopEnvelope joined = !string.IsNullOrEmpty(joinedRaw) ? JsonUtility.FromJson<CoopEnvelope>(joinedRaw) : null;
                    roomCode = joined != null ? joined.roomCode : "";
                    Check("IPv4_CreateRoom",
                        joined != null && joined.type == "room_joined" && joined.hostId == "p_host_test" && joined.slot == 0 && !string.IsNullOrEmpty(roomCode) && roomCode.Length == 6,
                        $"code={roomCode}, raw={joinedRaw}");

                    // 5. Guest connects over IPv6 loopback ([::1]) and joins the room
                    if (host.IsDualStackIpv6 && !string.IsNullOrEmpty(roomCode))
                    {
                        var guestConnTask = guestWs.ConnectAsync(new Uri($"ws://[::1]:{host.Port}/ws"), cts.Token);
                        WaitPump(guestConnTask, pumpHost, 5000);
                        Check("IPv6_Loopback_Connect", guestWs.State == WebSocketState.Open, $"state={guestWs.State}");

                        string joinJson = JsonUtility.ToJson(new CoopEnvelope
                        {
                            type = "join_room",
                            roomCode = roomCode,
                            playerId = "p_guest_v6",
                            nickname = "GuestV6"
                        });
                        SendText(guestWs, joinJson, cts.Token);
                        string guestJoinedRaw = RecvTextPumping(guestWs, pumpHost, cts.Token, 5000);
                        CoopEnvelope guestJoined = !string.IsNullOrEmpty(guestJoinedRaw) ? JsonUtility.FromJson<CoopEnvelope>(guestJoinedRaw) : null;
                        Check("IPv6_JoinRoom",
                            guestJoined != null && guestJoined.type == "room_joined" && guestJoined.roomCode == roomCode
                            && guestJoined.slot == 1 && guestJoined.players != null && guestJoined.players.Length == 2,
                            $"players={(guestJoined?.players?.Length ?? 0)}, slot={(guestJoined?.slot ?? -1)}, code={guestJoined?.roomCode}");

                        // 6. Ping/Pong roundtrip over IPv6
                        SendText(guestWs, JsonUtility.ToJson(new CoopEnvelope { type = "ping", t = 123456 }), cts.Token);
                        bool gotPong = false;
                        for (int tries = 0; tries < 4 && !gotPong; tries++)
                        {
                            string r = RecvTextPumping(guestWs, pumpHost, cts.Token, 3000);
                            if (string.IsNullOrEmpty(r)) break;
                            var e = JsonUtility.FromJson<CoopEnvelope>(r);
                            if (e != null && e.type == "pong" && e.t == 123456) gotPong = true;
                        }
                        Check("IPv6_PingPong", gotPong);
                    }
                    else
                    {
                        Check("IPv6_Loopback_Connect", false, "Skipped because dual-stack IPv6 or room creation failed");
                    }
                }

                // 7. CoopSessionManager error preservation (must NOT overwrite Error with Disconnected)
                sessGo = new GameObject("[ProbeSession]");
                sess = sessGo.AddComponent<CoopSessionManager>();
                MethodInfo sessUpdate = typeof(CoopSessionManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                sess.Connect("ws://127.0.0.1:18799/ws", persistUrl: false);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 4000 && sess.ConnectionState == CoopConnectionState.Connecting)
                {
                    sessUpdate?.Invoke(sess, null);
                    Thread.Sleep(25);
                }
                // Pump a few more frames to verify HandleSocketClosed does not clobber Error
                for (int i = 0; i < 5; i++)
                {
                    sessUpdate?.Invoke(sess, null);
                    Thread.Sleep(10);
                }
                Check("Session_PreservesErrorOnFailedConnect",
                    sess.ConnectionState == CoopConnectionState.Error && sess.StatusMessage.Contains("连接异常"),
                    $"state={sess.ConnectionState}, msg={sess.StatusMessage}");

                // 8. CoopLanDiscovery main-thread beacon parsing
                lanGo = new GameObject("[ProbeLan]");
                lan = lanGo.AddComponent<CoopLanDiscovery>();
                MethodInfo lanUpdate = typeof(CoopLanDiscovery).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                lan.StartListening();
                string beaconJson = "{\"app\":\"forgetax\",\"v\":1,\"roomCode\":\"TST123\",\"hostName\":\"TestHost\",\"port\":18787,\"players\":1,\"maxPlayers\":4}";
                byte[] bBytes = Encoding.UTF8.GetBytes(beaconJson);
                using (var udp = new UdpClient())
                {
                    udp.Send(bBytes, bBytes.Length, new IPEndPoint(IPAddress.Loopback, CoopLanDiscovery.DiscoveryPort));
                }
                var swLan = System.Diagnostics.Stopwatch.StartNew();
                while (swLan.ElapsedMilliseconds < 2000 && lan.DiscoveredRooms.Count == 0)
                {
                    lanUpdate?.Invoke(lan, null);
                    Thread.Sleep(25);
                }
                Check("LanDiscovery_MainThreadParse",
                    lan.DiscoveredRooms.Count > 0 && lan.DiscoveredRooms[0].roomCode == "TST123",
                    $"count={lan.DiscoveredRooms.Count}, err={lan.LastError}");
            }
            catch (Exception ex)
            {
                _failed++;
                Debug.LogError("[CoopLoopbackProbe] Unhandled exception: " + ex);
            }
            finally
            {
                if (lan != null) lan.StopListening();
                if (host != null) host.StopServer();
                if (sess != null) sess.Disconnect();
                if (lanGo != null) UnityEngine.Object.DestroyImmediate(lanGo);
                if (sessGo != null) UnityEngine.Object.DestroyImmediate(sessGo);
                if (hostGo != null) UnityEngine.Object.DestroyImmediate(hostGo);
            }

            Debug.Log($"[CoopLoopbackProbe] SUMMARY: {_passed} PASS, {_failed} FAIL");
            EditorApplication.Exit(_failed == 0 ? 0 : 1);
        }

        private static void WaitPump(Task t, Action pump, int timeoutMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!t.IsCompleted && sw.ElapsedMilliseconds < timeoutMs)
            {
                pump();
                Thread.Sleep(15);
            }
            if (!t.IsCompleted) throw new TimeoutException("Task timed out");
            t.GetAwaiter().GetResult();
        }

        private static void SendText(ClientWebSocket ws, string text, CancellationToken ct)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            ws.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, ct).GetAwaiter().GetResult();
        }

        private static string RecvTextPumping(ClientWebSocket ws, Action pump, CancellationToken ct, int timeoutMs)
        {
            byte[] buf = new byte[16384];
            var sb = new StringBuilder();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                var recvTask = ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                while (!recvTask.IsCompleted && sw.ElapsedMilliseconds < timeoutMs)
                {
                    pump();
                    Thread.Sleep(15);
                }
                if (!recvTask.IsCompleted) return null;
                var res = recvTask.GetAwaiter().GetResult();
                if (res.MessageType == WebSocketMessageType.Close) return null;
                sb.Append(Encoding.UTF8.GetString(buf, 0, res.Count));
                if (res.EndOfMessage) return sb.ToString();
            }
            return null;
        }
    }
}
