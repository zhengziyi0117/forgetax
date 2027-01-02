using System;
using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Audio;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Seamless 3D Blacksmith Street Co-op Bridge:
    /// - Every player owns an independent 3D workshop along a shared cobblestone Blacksmith Street.
    /// - Local player's ForgeEngine &amp; SaveService are ALWAYS their own workshop (never overwritten or stashed).
    /// - Push open any wooden arched door to physically walk out onto the street and straight into teammates' live 3D workshops.
    /// - Remote avatars move in unified canonical Street World coordinates across all rooms and the street.
    /// - Supports authoritative zero-duplication sword stealing, dropping/gifting swords onto a neighbor's floor,
    ///   3D overhead sword showcasing with ForgedBy credit, and all-player Tribute Bell synchronized day advance.
    /// </summary>
    public sealed class CoopWorkshopBridge : MonoBehaviour
    {
        public static CoopWorkshopBridge Instance { get; private set; }

        public bool IsInRoom => CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsInRoom;
        public WorkshopStreetManager Street { get; private set; }
        public IReadOnlyDictionary<string, RemoteBlacksmithAvatar> Avatars => _avatars;

        public bool RequiresMultiBellSync =>
            IsInRoom
            && CoopSessionManager.Instance != null
            && CoopSessionManager.Instance.Players.Count >= 2;

        public bool LocalBellReady =>
            IsInRoom
            && CoopSessionManager.Instance != null
            && CoopSessionManager.Instance.LocalBellReady;

        private ForgeGameController _controller;
        private readonly Dictionary<string, RemoteBlacksmithAvatar> _avatars = new Dictionary<string, RemoteBlacksmithAvatar>();
        private float _poseTimer;
        private float _ownSnapshotHeartbeat;
        private bool _localSwingPulse;
        private bool _ownSnapshotDirty;
        private float _ownSnapshotDebounce;
        private bool _subscribed;
        private bool _wasInRoom;

        public static CoopWorkshopBridge EnsureOn(ForgeGameController controller)
        {
            if (controller == null) return null;
            CoopWorkshopBridge bridge = controller.GetComponent<CoopWorkshopBridge>();
            if (bridge == null) bridge = controller.gameObject.AddComponent<CoopWorkshopBridge>();
            bridge._controller = controller;
            bridge.Street = WorkshopStreetManager.EnsureOn(controller);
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
            if (Street == null && _controller != null) Street = WorkshopStreetManager.EnsureOn(_controller);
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
            s.OnQuickEmoteReceived += OnQuickEmoteReceived;
            s.OnWorkshopSnapshotReceived += OnWorkshopSnapshotReceived;
            s.OnRequestWorkshopSnapshot += OnRequestWorkshopSnapshot;
            s.OnDoorStateReceived += OnDoorStateReceived;
            s.OnAdvanceDayReceived += OnAdvanceDayReceived;
            s.OnStealSwordRequest += OnStealSwordRequest;
            s.OnSwordTransferResult += OnSwordTransferResult;
            s.OnGiftSwordReceived += OnGiftSwordReceived;
            s.OnShowcaseSwordReceived += OnShowcaseSwordReceived;
            s.OnCoopNoticeReceived += OnCoopNoticeReceived;
            _subscribed = true;
            SyncStreetAndAvatars();
        }

        private void UnsubscribeSession()
        {
            if (!_subscribed || CoopSessionManager.Instance == null) return;
            var s = CoopSessionManager.Instance;
            s.OnStateChanged -= OnSessionStateChanged;
            s.OnPoseReceived -= OnPoseReceived;
            s.OnQuickEmoteReceived -= OnQuickEmoteReceived;
            s.OnWorkshopSnapshotReceived -= OnWorkshopSnapshotReceived;
            s.OnRequestWorkshopSnapshot -= OnRequestWorkshopSnapshot;
            s.OnDoorStateReceived -= OnDoorStateReceived;
            s.OnAdvanceDayReceived -= OnAdvanceDayReceived;
            s.OnStealSwordRequest -= OnStealSwordRequest;
            s.OnSwordTransferResult -= OnSwordTransferResult;
            s.OnGiftSwordReceived -= OnGiftSwordReceived;
            s.OnShowcaseSwordReceived -= OnShowcaseSwordReceived;
            s.OnCoopNoticeReceived -= OnCoopNoticeReceived;
            _subscribed = false;
        }

        private void Update()
        {
            if (_controller == null) return;
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom)
            {
                if (_wasInRoom)
                {
                    _wasInRoom = false;
                    Street?.DeactivateStreet();
                    ClearAvatars();
                }
                return;
            }

            if (!_wasInRoom)
            {
                _wasInRoom = true;
                SyncStreetAndAvatars();
                _ownSnapshotDirty = true;
                _ownSnapshotDebounce = 0.05f;
            }

            // Independent workshops always use solo tribute scaling (CoopPlayerCount = 1).
            if (_controller.Engine != null)
            {
                if (_controller.Engine.CoopPlayerCount != 1) _controller.Engine.CoopPlayerCount = 1;
                _controller.Engine.LocalBlacksmithName = s.LocalNickname;
            }

            // 10Hz unified canonical Street-World pose broadcast
            _poseTimer -= Time.unscaledDeltaTime;
            if (_poseTimer <= 0f)
            {
                _poseTimer = 0.10f;
                Camera cam = _controller.cameraRig != null ? _controller.cameraRig.GetComponentInChildren<Camera>(true) : Camera.main;
                if (cam != null && Street != null)
                {
                    Vector3 localPos = new Vector3(cam.transform.position.x, 0f, cam.transform.position.z);
                    Vector3 canonPos = Street.LocalToCanonicalPos(localPos);
                    float canonYaw = Street.LocalToCanonicalYaw(cam.transform.eulerAngles.y);

                    Sword held = GetLocalHeldSword();
                    bool holding = held != null;
                    string formId = held != null ? SwordModelLibrary.ResolveFormId(held) : "worn_sword";
                    int level = held != null ? held.Level : 0;
                    string forgedBy = held != null ? (held.ForgedBy ?? "") : "";
                    s.SendPose(canonPos, canonYaw, cam.transform.eulerAngles.x, holding, level, formId, _localSwingPulse, forgedBy);
                    _localSwingPulse = false;
                }
            }

            if (_ownSnapshotDirty)
            {
                _ownSnapshotDebounce -= Time.unscaledDeltaTime;
                if (_ownSnapshotDebounce <= 0f)
                {
                    _ownSnapshotDirty = false;
                    PublishOwnWorkshopSnapshotNow();
                }
            }
            else
            {
                _ownSnapshotHeartbeat -= Time.unscaledDeltaTime;
                if (_ownSnapshotHeartbeat <= 0f)
                {
                    _ownSnapshotHeartbeat = 5.0f;
                    PublishOwnWorkshopSnapshotNow();
                }
            }
        }

        public Sword GetLocalHeldSword()
        {
            if (_controller == null || _controller.Engine == null) return null;
            if (_controller.SwordLocation != SwordCarryLocation.InPlayerHand) return null;
            Sword sw = _controller.Engine.GetSelectedSword();
            return (sw != null && !sw.OnAltar) ? sw : null;
        }

        public void NotifyLocalSwing()
        {
            _localSwingPulse = true;
            MarkOwnWorkshopDirty(immediate: false);
        }

        public void MarkOwnWorkshopDirty(bool immediate = false)
        {
            if (!IsInRoom) return;
            if (immediate)
            {
                _ownSnapshotDirty = false;
                PublishOwnWorkshopSnapshotNow();
            }
            else
            {
                _ownSnapshotDirty = true;
                _ownSnapshotDebounce = 0.20f;
            }
        }

        // -------------------- 3D Physical Doors --------------------

        public void ToggleDoor(WorkshopDoorController door)
        {
            if (door == null) return;
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom)
            {
                _controller?.minimalHud?.OpenCoopLobbyOverlay();
                return;
            }
            bool nextOpen = !door.IsOpen;
            door.SetOpen(nextOpen, immediate: false);
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            s.SendDoorState(door.OwnerPlayerId, nextOpen);
        }

        // -------------------- All-Bell Synchronized Day Advance --------------------

        public bool TryHandleMultiBellRing()
        {
            if (!RequiresMultiBellSync) return false;
            var s = CoopSessionManager.Instance;
            if (s == null) return false;

            bool nextReady = !s.LocalBellReady;
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayBell();
            s.SendBellReady(nextReady);
            if (nextReady)
            {
                int readyNow = s.ReadyPlayerCount + 1;
                if (readyNow < s.Players.Count)
                {
                    _controller?.ShowCoopToast($"已敲响金钟就绪（{readyNow}/{s.Players.Count}），等队友敲钟期间可推门上街串门！");
                }
            }
            else
            {
                _controller?.ShowCoopToast("已取消敲钟等待，可继续锻造");
            }
            return true;
        }

        // -------------------- Stealing, Physical Floor Gifting & 3D Showcasing --------------------

        public void RequestStealSword(string ownerPlayerId, int swordId)
        {
            var s = CoopSessionManager.Instance;
            if (!IsInRoom || s == null || string.IsNullOrEmpty(ownerPlayerId) || swordId < 0) return;
            if (GetLocalHeldSword() != null)
            {
                _controller?.ShowCoopToast("你手里已经拿着一把剑了，先放下或带回自家剑架再顺！");
                return;
            }
            var ownerDto = s.GetPlayerById(ownerPlayerId);
            string ownerName = ownerDto != null ? ownerDto.nickname : "队友";
            s.SendStealSword(ownerPlayerId, swordId);
            _controller?.ShowCoopToast($"伸手顺走 {ownerName} 的剑...");
        }

        public bool IsStandingInsideRemoteWorkshop(out RemoteWorkshopInstance workshop, out Vector3 localRoomPos)
        {
            workshop = null;
            localRoomPos = Vector3.zero;
            if (!IsInRoom || Street == null || _controller == null || _controller.cameraRig == null) return false;
            return Street.TryGetOccupiedRemoteWorkshop(_controller.cameraRig.transform.position, out workshop, out localRoomPos);
        }

        /// <summary>
        /// If the player is physically standing inside a teammate's 3D workshop and drops their held sword,
        /// transfers it directly onto that teammate's workshop floor at the exact local (x, z) spot in front of the player.
        /// </summary>
        public bool TryGiftHeldSwordToOccupiedRemoteWorkshop()
        {
            var s = CoopSessionManager.Instance;
            if (!IsInRoom || s == null || _controller == null || _controller.Engine == null) return false;
            if (!IsStandingInsideRemoteWorkshop(out RemoteWorkshopInstance targetWorkshop, out _)) return false;

            Sword held = GetLocalHeldSword();
            if (held == null) return false;

            Camera cam = _controller.cameraRig != null
                ? _controller.cameraRig.GetComponentInChildren<Camera>(true)
                : Camera.main;
            Vector3 worldDrop = _controller.cameraRig != null ? _controller.cameraRig.transform.position : Vector3.zero;
            if (cam != null)
            {
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.001f) fwd.Normalize();
                worldDrop = new Vector3(cam.transform.position.x + fwd.x * 1.15f, 0f, cam.transform.position.z + fwd.z * 1.15f);
            }
            Vector3 localDrop = targetWorkshop.transform.InverseTransformPoint(worldDrop);
            float dx = Mathf.Clamp(localDrop.x, -2.75f, 2.75f);
            float dz = Mathf.Clamp(localDrop.z, -2.55f, 2.55f);

            Sword removed = _controller.Engine.RemoveSwordById(held.Id);
            if (removed == null) return false;

            _controller.SetSwordLocationForCoop(SwordCarryLocation.OnSwordRack);
            _controller.SaveAndRefreshFromCoop();

            SwordFormDef form = removed.GetCurrentForm();
            string swName = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "剑";
            string forgedBy = string.IsNullOrEmpty(removed.ForgedBy) ? s.LocalNickname : removed.ForgedBy;
            string swJson = ForgeEngine.SerializeSingleSwordJson(removed);

            s.SendGiftSword(targetWorkshop.OwnerPlayerId, swJson, swName, removed.Level, forgedBy, dx, dz);
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            _controller.ShowCoopToast($"已把 +{removed.Level} {swName} 留在 {targetWorkshop.OwnerNickname} 工坊地上！");
            return true;
        }

        public void ShowcaseHeldSword()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom) return;
            Sword sw = GetLocalHeldSword();
            if (sw == null)
            {
                _controller?.ShowCoopToast("请先手里拿一把剑，再亮剑炫耀！");
                return;
            }
            SwordFormDef form = sw.GetCurrentForm();
            string swName = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "宝剑";
            string formId = SwordModelLibrary.ResolveFormId(sw);
            long val = _controller != null && _controller.Engine != null
                ? _controller.Engine.GetSwordValue(sw)
                : Math.Max(sw.PeakValue, sw.BaseValue);
            string forgedBy = string.IsNullOrEmpty(sw.ForgedBy) ? s.LocalNickname : sw.ForgedBy;

            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            s.SendShowcaseSword(swName, sw.Level, val, formId, forgedBy);
        }

        // -------------------- Snapshot Publishing --------------------

        private void PublishOwnWorkshopSnapshotNow()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom || _controller == null || _controller.Engine == null) return;

            var st = _controller.Engine.State;
            var snap = new CoopWorldSnapshot
            {
                engineJson = _controller.Engine.SaveToJson(),
                swordLocation = (int)_controller.SwordLocation,
                selectedSwordId = st != null ? st.SelectedSwordId : 0,
                floorSwordsData = _controller.FloorSwords != null ? _controller.FloorSwords.ExportPositionsString() : ""
            };
            int day = st != null ? st.Day : 1;
            int count = st != null && st.Swords != null ? st.Swords.Count : 0;
            s.SendWorkshopSnapshot(JsonUtility.ToJson(snap), day, count);
        }

        // -------------------- Incoming Event Handlers --------------------

        private void OnSessionStateChanged()
        {
            SyncStreetAndAvatars();
        }

        private void SyncStreetAndAvatars()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom)
            {
                Street?.DeactivateStreet();
                ClearAvatars();
                return;
            }

            Street?.SyncStreetWithSession(s);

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
                    Vector3 spawnPos = Vector3.zero;
                    if (Street != null)
                    {
                        Street.GetRelativeTransformForSlot(p.slot, out Vector3 relOrigin, out _);
                        spawnPos = relOrigin;
                    }
                    av.Initialize(p.playerId, p.nickname, p.slot, spawnPos);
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
            if (env == null || string.IsNullOrEmpty(env.playerId) || Street == null) return;
            if (!_avatars.TryGetValue(env.playerId, out var av) || av == null)
            {
                SyncStreetAndAvatars();
                _avatars.TryGetValue(env.playerId, out av);
            }
            if (av != null)
            {
                Vector3 localPos = Street.CanonicalToLocalPos(new Vector3(env.x, 0f, env.z));
                float localYaw = Street.CanonicalToLocalYaw(env.yaw);
                av.ApplyPose(localPos, localYaw, env.pitch, env.holding, env.swordLevel, env.swordForm, env.swinging);
            }
        }

        private void OnWorkshopSnapshotReceived(CoopEnvelope env)
        {
            if (env == null || string.IsNullOrEmpty(env.ownerPlayerId) || string.IsNullOrEmpty(env.snapshot)) return;
            Street?.ApplyRemoteSnapshot(env.ownerPlayerId, env.snapshot);
        }

        private void OnRequestWorkshopSnapshot(CoopEnvelope env)
        {
            PublishOwnWorkshopSnapshotNow();
        }

        private void OnDoorStateReceived(CoopEnvelope env)
        {
            if (env == null || string.IsNullOrEmpty(env.ownerPlayerId)) return;
            Street?.ApplyDoorState(env.ownerPlayerId, env.open);
            var s = CoopSessionManager.Instance;
            if (s != null && env.fromPlayerId != s.LocalPlayerId && env.ownerPlayerId == s.LocalPlayerId && env.open)
            {
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                _controller?.ShowCoopToast($"{env.fromName} 推开了你的工坊大门！");
            }
        }

        private void OnAdvanceDayReceived(CoopEnvelope env)
        {
            if (_controller == null) return;
            if (!string.IsNullOrEmpty(env.message)) _controller.ShowCoopToast(env.message);
            _controller.ExecuteAuthorizedBellSettlement();
        }

        private void OnStealSwordRequest(CoopEnvelope env)
        {
            var s = CoopSessionManager.Instance;
            if (env == null || s == null || _controller == null || _controller.Engine == null) return;

            if (_controller.IsInputLocked)
            {
                s.SendSwordTransferResult(env.fromPlayerId, false, "", "", 0, "", "对方正在结算纳贡，暂时顺不走！");
                return;
            }

            int selId = _controller.Engine.State != null ? _controller.Engine.State.SelectedSwordId : -1;
            Sword stolen = _controller.Engine.RemoveSwordById(env.swordId);
            if (stolen == null)
            {
                s.SendSwordTransferResult(env.fromPlayerId, false, "", "", 0, "", "慢了一步，那把剑已经被拿走了！");
                return;
            }

            if (_controller.FloorSwords != null && _controller.FloorSwords.IsSwordOnFloor(stolen.Id))
            {
                _controller.FloorSwords.PickUpFloorSword(stolen.Id);
            }
            if (selId == stolen.Id)
            {
                _controller.SetSwordLocationForCoop(SwordCarryLocation.OnSwordRack);
            }
            _controller.SaveAndRefreshFromCoop();

            SwordFormDef form = stolen.GetCurrentForm();
            string swName = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "剑";
            string forgedBy = string.IsNullOrEmpty(stolen.ForgedBy) ? s.LocalNickname : stolen.ForgedBy;
            string swJson = ForgeEngine.SerializeSingleSwordJson(stolen);
            string msg = $"{env.fromName} 顺走了 {s.LocalNickname} 工坊的 +{stolen.Level} {swName}（锻造：{forgedBy}）！";
            s.SendSwordTransferResult(env.fromPlayerId, true, swJson, swName, stolen.Level, forgedBy, msg);
        }

        private void OnSwordTransferResult(CoopEnvelope env)
        {
            if (env == null || _controller == null || _controller.Engine == null) return;
            if (!env.ok || string.IsNullOrEmpty(env.swordJson))
            {
                _controller.ShowCoopToast(string.IsNullOrEmpty(env.message) ? "顺剑失败" : env.message);
                return;
            }

            Sword incoming = ForgeEngine.DeserializeSingleSwordJson(env.swordJson);
            if (incoming == null) return;
            if (string.IsNullOrEmpty(incoming.ForgedBy) && !string.IsNullOrEmpty(env.forgedBy))
            {
                incoming.ForgedBy = env.forgedBy;
            }

            Sword added = _controller.Engine.AddExternalSword(incoming);
            if (added != null)
            {
                _controller.Engine.SelectSword(added.Id);
                _controller.SetSwordLocationForCoop(SwordCarryLocation.InPlayerHand);
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPickup();
                _controller.SaveAndRefreshFromCoop();
                _controller.ShowCoopToast($"得手！顺走 +{added.Level} {env.swordName}（锻造：{added.ForgedBy}），快扛回自家工坊！");
            }
        }

        private void OnGiftSwordReceived(CoopEnvelope env)
        {
            if (env == null || string.IsNullOrEmpty(env.swordJson) || _controller == null || _controller.Engine == null) return;
            Sword incoming = ForgeEngine.DeserializeSingleSwordJson(env.swordJson);
            if (incoming == null) return;
            if (string.IsNullOrEmpty(incoming.ForgedBy) && !string.IsNullOrEmpty(env.forgedBy))
            {
                incoming.ForgedBy = env.forgedBy;
            }

            Sword added = _controller.Engine.AddExternalSword(incoming);
            if (added != null && _controller.FloorSwords != null)
            {
                _controller.FloorSwords.DropSword(added, _controller.Engine, null, new Vector3(env.x, 0f, env.z), animate: true);
            }
            _controller.SaveAndRefreshFromCoop();
        }

        private void OnShowcaseSwordReceived(CoopEnvelope env)
        {
            if (env == null || _controller == null) return;
            string forgedText = string.IsNullOrEmpty(env.forgedBy) ? env.fromName : env.forgedBy;
            string banner = $"亮剑 +{env.swordLevel} {env.swordName}（锻造：{forgedText}）";
            if (_avatars.TryGetValue(env.fromPlayerId, out var av) && av != null)
            {
                av.PlayShowcase(env.swordForm, env.swordLevel, banner);
            }
            string valStr = env.swordValue > 0 ? $" · {ForgeData.FormatGold(env.swordValue)} G" : "";
            _controller.ShowCoopToast($"【亮剑炫耀】{env.fromName} 展示 +{env.swordLevel} {env.swordName}{valStr}（锻造：{forgedText}）");
        }

        private void OnQuickEmoteReceived(CoopEnvelope env)
        {
            if (env == null) return;
            string text = CoopConstants.GetEmoteText(env.emoteId);
            if (_avatars.TryGetValue(env.fromPlayerId, out var av) && av != null)
            {
                av.ShowEmote(text, 3.2f);
            }
            _controller?.ShowCoopToast($"{env.fromName}：{text}");
        }

        private void OnCoopNoticeReceived(string msg)
        {
            if (!string.IsNullOrEmpty(msg)) _controller?.ShowCoopToast(msg);
        }
    }
}
