using System;
using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Audio;
using ForgeTax.Core;
using ForgeTax.VFX;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Bridges CoopSessionManager &lt;-&gt; ForgeGameController:
    /// - Keeps Engine.CoopPlayerCount synced (scales Dragon Tax cleanly for 2-4 players).
    /// - Broadcasts local pose at 10Hz and manages 3D RemoteBlacksmithAvatar pool.
    /// - Executes Host-authoritative co-op actions (with latency-compensated Sync Resonance!)
    ///   and pushes snapshots + FX events to all guests.
    /// </summary>
    public sealed class CoopWorkshopBridge : MonoBehaviour
    {
        public static CoopWorkshopBridge Instance { get; private set; }

        public bool IsInRoom => CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsInRoom;
        public bool IsActiveHost => IsInRoom && CoopSessionManager.Instance.IsHost;
        public bool IsActiveGuest => IsInRoom && !CoopSessionManager.Instance.IsHost;
        public bool IsApplyingSnapshot { get; private set; }

        public IReadOnlyDictionary<string, RemoteBlacksmithAvatar> Avatars => _avatars;

        private ForgeGameController _controller;
        private readonly Dictionary<string, RemoteBlacksmithAvatar> _avatars = new Dictionary<string, RemoteBlacksmithAvatar>();
        private float _poseTimer;
        private bool _localSwingPulse;
        private bool _snapshotDirty;
        private float _snapshotDebounce;
        private bool _subscribed;

        public static CoopWorkshopBridge EnsureOn(ForgeGameController controller)
        {
            if (controller == null) return null;
            CoopWorkshopBridge bridge = controller.GetComponent<CoopWorkshopBridge>();
            if (bridge == null) bridge = controller.gameObject.AddComponent<CoopWorkshopBridge>();
            bridge._controller = controller;
            bridge.SubscribeSession();
            return bridge;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (_controller == null) _controller = GetComponent<ForgeGameController>();
            SubscribeSession();
        }

        private void OnDestroy()
        {
            UnsubscribeSession();
            ClearAvatars();
            if (Instance == this) Instance = null;
        }

        private void SubscribeSession()
        {
            if (_subscribed) return;
            var s = CoopSessionManager.Ensure();
            if (s == null) return;
            s.OnStateChanged += OnSessionStateChanged;
            s.OnPoseReceived += OnPoseReceived;
            s.OnActionReceived += OnActionReceived;
            s.OnSnapshotReceived += OnSnapshotReceived;
            s.OnRequestSnapshot += OnRequestSnapshot;
            s.OnFxEventReceived += OnFxEventReceived;
            s.OnQuickEmoteReceived += OnQuickEmoteReceived;
            _subscribed = true;
            SyncPlayerCountAndAvatars();
        }

        private void UnsubscribeSession()
        {
            if (!_subscribed || CoopSessionManager.Instance == null) return;
            var s = CoopSessionManager.Instance;
            s.OnStateChanged -= OnSessionStateChanged;
            s.OnPoseReceived -= OnPoseReceived;
            s.OnActionReceived -= OnActionReceived;
            s.OnSnapshotReceived -= OnSnapshotReceived;
            s.OnRequestSnapshot -= OnRequestSnapshot;
            s.OnFxEventReceived -= OnFxEventReceived;
            s.OnQuickEmoteReceived -= OnQuickEmoteReceived;
            _subscribed = false;
        }

        private void Update()
        {
            if (_controller == null) return;
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom) return;

            if (_controller.Engine != null)
            {
                int targetCount = Mathf.Clamp(s.Players.Count, 1, CoopConstants.MaxPlayers);
                if (_controller.Engine.CoopPlayerCount != targetCount)
                {
                    _controller.Engine.CoopPlayerCount = targetCount;
                    _controller.RefreshAll();
                }
            }

            // 10Hz pose broadcast while in active workshop
            _poseTimer -= Time.unscaledDeltaTime;
            if (_poseTimer <= 0f)
            {
                _poseTimer = 0.10f;
                Camera cam = _controller.cameraRig != null ? _controller.cameraRig.GetComponentInChildren<Camera>(true) : Camera.main;
                if (cam != null)
                {
                    Vector3 p = cam.transform.position;
                    Sword sw = _controller.Engine != null ? _controller.Engine.GetSelectedSword() : null;
                    string formId = sw != null ? SwordModelLibrary.ResolveFormId(sw) : "worn_sword";
                    int level = sw != null ? sw.Level : 0;
                    s.SendPose(new Vector3(p.x, 0f, p.z), cam.transform.eulerAngles.y, cam.transform.eulerAngles.x,
                        _controller.SwordLocation == SwordCarryLocation.InPlayerHand, level, formId, _localSwingPulse);
                    _localSwingPulse = false;
                }
            }

            if (IsActiveHost && _snapshotDirty)
            {
                _snapshotDebounce -= Time.unscaledDeltaTime;
                if (_snapshotDebounce <= 0f)
                {
                    _snapshotDirty = false;
                    BroadcastSnapshotNow();
                }
            }
        }

        public void NotifyLocalSwing()
        {
            _localSwingPulse = true;
        }

        public bool EvaluateLocalHostSyncResonance()
        {
            if (!IsActiveHost) return false;
            var s = CoopSessionManager.Instance;
            bool res = s.RegisterAnvilStrike(s.LocalPlayerId, s.LocalNickname, 0f);
            return res;
        }

        public void MarkHostSnapshotDirty(bool immediate = false)
        {
            if (!IsActiveHost || IsApplyingSnapshot) return;
            if (immediate)
            {
                _snapshotDirty = false;
                BroadcastSnapshotNow();
            }
            else
            {
                _snapshotDirty = true;
                _snapshotDebounce = 0.08f;
            }
        }

        public void BroadcastStrikeFx(string actorId, string actorName, StrikeOutcome outcome, bool isSyncResonance, string message)
        {
            if (!IsActiveHost) return;
            var s = CoopSessionManager.Instance;
            Vector3 hitPos = ForgeVfxManager.Instance != null ? ForgeVfxManager.Instance.DefaultHitPosition : new Vector3(-0.74f, 1.0f, 2.48f);
            s.SendFxEvent("strike", actorId, actorName, outcome.ToString(), isSyncResonance ? Mathf.Max(1, s.SyncComboCount) : 0, message, hitPos);
            BroadcastSnapshotNow();
        }

        public void ForwardGuestAction(string action, int intArg = 0, string strArg = "")
        {
            if (!IsActiveGuest) return;
            CoopSessionManager.Instance.SendCoopAction(action, intArg, strArg);
        }

        private void BroadcastSnapshotNow()
        {
            if (!IsActiveHost || _controller == null || _controller.Engine == null) return;
            var s = CoopSessionManager.Instance;
            var snap = new CoopWorldSnapshot
            {
                engineJson = _controller.Engine.SaveToJson(),
                swordLocation = (int)_controller.SwordLocation,
                selectedSwordId = _controller.Engine.State != null ? _controller.Engine.State.SelectedSwordId : 0,
                syncCombo = s.SyncComboCount,
                lastStrikerId = s.LastStrikerId,
                lastStrikerName = s.LastStrikerName,
                resonanceLeftSec = s.ResonanceRemainingSec
            };
            s.SendRoomSnapshot(JsonUtility.ToJson(snap));
        }

        private void OnSessionStateChanged()
        {
            SyncPlayerCountAndAvatars();
        }

        private void SyncPlayerCountAndAvatars()
        {
            var s = CoopSessionManager.Instance;
            if (_controller != null && _controller.Engine != null)
            {
                _controller.Engine.CoopPlayerCount = (s != null && s.IsInRoom) ? Mathf.Clamp(s.Players.Count, 1, CoopConstants.MaxPlayers) : 1;
            }

            if (s == null || !s.IsInRoom)
            {
                ClearAvatars();
                return;
            }

            var alive = new HashSet<string>();
            for (int i = 0; i < s.Players.Count; i++)
            {
                var p = s.Players[i];
                if (p == null || p.playerId == s.LocalPlayerId) continue;
                alive.Add(p.playerId);
                if (!_avatars.TryGetValue(p.playerId, out var av) || av == null)
                {
                    var go = new GameObject($"CoopAvatar_{p.playerId}");
                    av = go.AddComponent<RemoteBlacksmithAvatar>();
                    Vector3 spawn = new Vector3(-0.35f + p.slot * 0.55f, 0f, 0.7f);
                    av.Initialize(p.playerId, p.nickname, p.slot, spawn);
                    _avatars[p.playerId] = av;
                }
                else
                {
                    av.UpdateMeta(p.nickname, p.slot);
                }
            }

            var toRemove = new List<string>();
            foreach (var kv in _avatars)
            {
                if (!alive.Contains(kv.Key)) toRemove.Add(kv.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_avatars[toRemove[i]] != null) Destroy(_avatars[toRemove[i]].gameObject);
                _avatars.Remove(toRemove[i]);
            }
        }

        private void ClearAvatars()
        {
            foreach (var kv in _avatars)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _avatars.Clear();
        }

        private void OnPoseReceived(CoopEnvelope env)
        {
            if (env == null || string.IsNullOrEmpty(env.playerId)) return;
            var s = CoopSessionManager.Instance;
            if (s == null || env.playerId == s.LocalPlayerId) return;
            if (!_avatars.TryGetValue(env.playerId, out var av) || av == null)
            {
                SyncPlayerCountAndAvatars();
                _avatars.TryGetValue(env.playerId, out av);
            }
            if (av != null)
            {
                av.ApplyPose(new Vector3(env.x, 0f, env.z), env.yaw, env.pitch, env.holding, env.swordLevel, env.swordForm, env.swinging);
            }
        }

        private void OnRequestSnapshot(CoopEnvelope env)
        {
            if (!IsActiveHost) return;
            BroadcastSnapshotNow();
        }

        private void OnSnapshotReceived(string raw)
        {
            if (!IsActiveGuest || _controller == null || string.IsNullOrEmpty(raw)) return;
            CoopWorldSnapshot snap;
            try
            {
                snap = JsonUtility.FromJson<CoopWorldSnapshot>(raw);
            }
            catch
            {
                return;
            }
            if (snap == null || string.IsNullOrEmpty(snap.engineJson)) return;

            IsApplyingSnapshot = true;
            try
            {
                CoopSessionManager.Instance.ApplyResonanceFromSnapshot(snap.syncCombo, snap.lastStrikerId, snap.lastStrikerName, snap.resonanceLeftSec);
                _controller.ApplyCoopSnapshot(snap.engineJson, snap.swordLocation, snap.selectedSwordId);
            }
            finally
            {
                IsApplyingSnapshot = false;
            }
        }

        private void OnFxEventReceived(CoopEnvelope env)
        {
            if (env == null || _controller == null) return;
            if (env.kind == "strike")
            {
                if (!string.IsNullOrEmpty(env.actorPlayerId) && _avatars.TryGetValue(env.actorPlayerId, out var av) && av != null)
                {
                    av.PlaySwingAnimation();
                }
                if (Enum.TryParse<StrikeOutcome>(env.outcome, true, out var outcome))
                {
                    if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayStrike(outcome);
                    if (ForgeVfxManager.Instance != null)
                    {
                        int lvl = _controller.Engine?.GetSelectedSword()?.Level ?? 0;
                        ForgeVfxManager.Instance.PlayHammerStrike(new Vector3(env.x, env.y, env.z), outcome, lvl);
                    }
                    if (_controller.anvilSwordVisual != null) _controller.anvilSwordVisual.PlayHammerStrike(outcome);
                }
                if (!string.IsNullOrEmpty(env.message))
                {
                    string prefix = env.syncCombo > 0 ? $"{env.actorName} · 合击 · " : $"{env.actorName}：";
                    _controller.ShowCoopToast(prefix + env.message);
                }
            }
        }

        private void OnQuickEmoteReceived(CoopEnvelope env)
        {
            if (env == null) return;
            string text = CoopConstants.GetEmoteText(env.emoteId);
            var s = CoopSessionManager.Instance;
            if (s != null && env.fromPlayerId != s.LocalPlayerId && _avatars.TryGetValue(env.fromPlayerId, out var av) && av != null)
            {
                av.ShowEmote(text, 3.2f);
            }
            if (_controller != null)
            {
                _controller.ShowCoopToast($"[信号] {env.fromName}：{text}");
            }
        }

        private void OnActionReceived(CoopEnvelope env)
        {
            if (!IsActiveHost || _controller == null || env == null) return;
            string act = env.action;
            var s = CoopSessionManager.Instance;

            IsApplyingSnapshot = true;
            try
            {
                switch (act)
                {
                    case "strike":
                    {
                        bool syncRes = s.RegisterAnvilStrike(env.fromPlayerId, env.fromName, env.clientRttMs);
                        IsApplyingSnapshot = false;
                        _controller.ExecuteCoopStrikeFromRemote(syncRes, env.fromPlayerId, env.fromName);
                        return;
                    }
                    case "preheat":
                        _controller.OnPreheatClicked();
                        break;
                    case "pick_rack":
                        _controller.OnPickUpSwordFromRack(env.intArg);
                        break;
                    case "place_anvil":
                        _controller.OnPlaceSwordOnAnvil();
                        break;
                    case "pick_anvil":
                        _controller.OnPickUpSwordFromAnvil();
                        break;
                    case "place_altar":
                        _controller.OnPlaceSwordOnAltar();
                        break;
                    case "pick_altar":
                        _controller.OnPickUpSwordFromAltar();
                        break;
                    case "drop_floor":
                        _controller.OnDropSwordToFloorClicked();
                        break;
                    case "pick_floor":
                        _controller.OnPickUpFloorSword(env.intArg);
                        break;
                    case "select_starter":
                        _controller.OnSelectStarterRelic(env.strArg);
                        break;
                    case "buy_relic":
                        _controller.OnBuyRelicClicked(env.intArg);
                        break;
                    case "buy_relic_replace":
                        _controller.OnBuyRelicWithReplaceClicked(env.intArg, env.strArg);
                        break;
                    case "reroll_shop":
                        _controller.OnRerollRelicsClicked();
                        break;
                    case "insert_vending":
                        _controller.OnInsertSwordToVendingClicked();
                        break;
                    case "ring_bell":
                        _controller.OnRingBellClicked();
                        break;
                    case "boss_attack":
                        _controller.OnAttackBossClicked(env.intArg != 0);
                        break;
                    case "rescue_scale":
                        _controller.OnRescueWithDragonScaleClicked();
                        break;
                    case "rescue_clock":
                        _controller.OnUseRegretClockClicked();
                        break;
                    case "confirm_shatter":
                        _controller.OnConfirmShatterClicked();
                        break;
                    case "buy_ghost":
                        _controller.OnBuyGhostItemClicked(env.intArg);
                        break;
                    case "crystal_ball":
                        _controller.OnUseCrystalBallClicked();
                        break;
                    case "discard_altar":
                        _controller.OnDiscardTwoFacedAltarClicked();
                        break;
                }
            }
            finally
            {
                IsApplyingSnapshot = false;
            }
            BroadcastSnapshotNow();
        }
    }
}
