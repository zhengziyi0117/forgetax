using System;
using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Audio;
using ForgeTax.Core;
using ForgeTax.Platform;
using ForgeTax.VFX;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Independent-Workshop Co-op Bridge ("串门铁匠街"):
    /// - Every player owns an independent workshop (own saves, gold, relics, swords, quota).
    /// - Walk up to NorthWall_ArchedDoor to visit any teammate's workshop or return home.
    /// - Avatars are only shown for players currently standing inside the same workshop.
    /// - Visiting players can steal swords (authoritatively removed from owner's workshop, zero duplication),
    ///   drop/gift a carried sword onto a friend's floor, and showcase their held sword with ForgedBy credit.
    /// - Visiting players CANNOT modify the host's relics, vending machine, starter relics, or bell.
    /// - All players in the room must ring their Tribute Bell before everyone advances to the next day together.
    /// </summary>
    public sealed class CoopWorkshopBridge : MonoBehaviour
    {
        public static CoopWorkshopBridge Instance { get; private set; }

        public bool IsInRoom => CoopSessionManager.Instance != null && CoopSessionManager.Instance.IsInRoom;
        // Independent-workshop mode: every player is authoritative over their own workshop at home.
        public bool IsActiveHost => false;
        public bool IsActiveGuest => false;
        public bool IsApplyingSnapshot { get; private set; }

        public string LocalPlayerId => CoopSessionManager.Instance != null ? CoopSessionManager.Instance.LocalPlayerId : ForgeSettingsStore.LocalPlayerId;
        public string CurrentWorkshopOwnerId { get; private set; } = "";
        public string CurrentWorkshopOwnerName { get; private set; } = "";
        public bool IsVisitingTeammate =>
            IsInRoom
            && !string.IsNullOrEmpty(CurrentWorkshopOwnerId)
            && !string.Equals(CurrentWorkshopOwnerId, LocalPlayerId, StringComparison.Ordinal);

        public bool RequiresMultiBellSync =>
            IsInRoom
            && CoopSessionManager.Instance != null
            && CoopSessionManager.Instance.Players.Count >= 2;

        public bool LocalBellReady =>
            IsInRoom
            && CoopSessionManager.Instance != null
            && CoopSessionManager.Instance.LocalBellReady;

        /// <summary>Sword currently carried in hand while visiting a teammate (brought from home or stolen).</summary>
        public Sword CarriedVisitingSword { get; private set; }
        public bool HasCarriedVisitingSword => CarriedVisitingSword != null;

        public IReadOnlyDictionary<string, RemoteBlacksmithAvatar> Avatars => _avatars;

        public event Action OnWorkshopLocationChanged;

        private ForgeGameController _controller;
        private readonly Dictionary<string, RemoteBlacksmithAvatar> _avatars = new Dictionary<string, RemoteBlacksmithAvatar>();
        private float _poseTimer;
        private float _ownSnapshotHeartbeat;
        private bool _localSwingPulse;
        private bool _ownSnapshotDirty;
        private float _ownSnapshotDebounce;
        private bool _subscribed;
        private bool _wasInRoom;

        // Stashed home workshop state while visiting another player's workshop
        private string _stashedHomeEngineJson = "";
        private SwordCarryLocation _stashedHomeSwordLocation = SwordCarryLocation.OnSwordRack;
        private string _stashedHomeFloorSwordsData = "";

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
            if (IsVisitingTeammate) ReturnHomeImmediate(notifyServer: false);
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
            s.OnAdvanceDayReceived += OnAdvanceDayReceived;
            s.OnStealSwordRequest += OnStealSwordRequest;
            s.OnSwordTransferResult += OnSwordTransferResult;
            s.OnGiftSwordReceived += OnGiftSwordReceived;
            s.OnShowcaseSwordReceived += OnShowcaseSwordReceived;
            s.OnCoopNoticeReceived += OnCoopNoticeReceived;
            s.OnForceReturnHomeReceived += OnForceReturnHomeReceived;
            _subscribed = true;
            SyncAvatarsAndLocation();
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
            s.OnAdvanceDayReceived -= OnAdvanceDayReceived;
            s.OnStealSwordRequest -= OnStealSwordRequest;
            s.OnSwordTransferResult -= OnSwordTransferResult;
            s.OnGiftSwordReceived -= OnGiftSwordReceived;
            s.OnShowcaseSwordReceived -= OnShowcaseSwordReceived;
            s.OnCoopNoticeReceived -= OnCoopNoticeReceived;
            s.OnForceReturnHomeReceived -= OnForceReturnHomeReceived;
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
                    if (IsVisitingTeammate) ReturnHomeImmediate(notifyServer: false);
                    CurrentWorkshopOwnerId = "";
                    CurrentWorkshopOwnerName = "";
                    ClearAvatars();
                }
                return;
            }

            if (!_wasInRoom)
            {
                _wasInRoom = true;
                CurrentWorkshopOwnerId = s.LocalPlayerId;
                CurrentWorkshopOwnerName = s.LocalNickname;
                _ownSnapshotDirty = true;
                _ownSnapshotDebounce = 0.05f;
            }

            // Independent workshops always keep solo dragon tribute scaling (CoopPlayerCount = 1).
            if (_controller.Engine != null)
            {
                if (_controller.Engine.CoopPlayerCount != 1)
                {
                    _controller.Engine.CoopPlayerCount = 1;
                }
                if (!IsVisitingTeammate)
                {
                    _controller.Engine.LocalBlacksmithName = s.LocalNickname;
                }
            }

            // 10Hz pose broadcast (shows carried sword when visiting or held sword when at home)
            _poseTimer -= Time.unscaledDeltaTime;
            if (_poseTimer <= 0f)
            {
                _poseTimer = 0.10f;
                Camera cam = _controller.cameraRig != null ? _controller.cameraRig.GetComponentInChildren<Camera>(true) : Camera.main;
                if (cam != null)
                {
                    Vector3 p = cam.transform.position;
                    Sword held = GetLocalHeldSwordForDisplay();
                    bool holding = held != null;
                    string formId = held != null ? SwordModelLibrary.ResolveFormId(held) : "worn_sword";
                    int level = held != null ? held.Level : 0;
                    string forgedBy = held != null ? (held.ForgedBy ?? "") : "";
                    s.SendPose(new Vector3(p.x, 0f, p.z), cam.transform.eulerAngles.y, cam.transform.eulerAngles.x,
                        holding, level, formId, _localSwingPulse, forgedBy);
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
            else if (!IsVisitingTeammate)
            {
                _ownSnapshotHeartbeat -= Time.unscaledDeltaTime;
                if (_ownSnapshotHeartbeat <= 0f)
                {
                    _ownSnapshotHeartbeat = 6.0f;
                    PublishOwnWorkshopSnapshotNow();
                }
            }
        }

        public Sword GetLocalHeldSwordForDisplay()
        {
            if (IsVisitingTeammate) return CarriedVisitingSword;
            if (_controller == null || _controller.Engine == null) return null;
            if (_controller.SwordLocation != SwordCarryLocation.InPlayerHand) return null;
            Sword sw = _controller.Engine.GetSelectedSword();
            return (sw != null && !sw.OnAltar) ? sw : null;
        }

        public void NotifyLocalSwing()
        {
            _localSwingPulse = true;
        }

        public bool EvaluateLocalHostSyncResonance() => false;

        public void MarkHostSnapshotDirty(bool immediate = false)
        {
            MarkOwnWorkshopDirty(immediate);
        }

        public void MarkOwnWorkshopDirty(bool immediate = false)
        {
            if (!IsInRoom || IsApplyingSnapshot || IsVisitingTeammate) return;
            if (immediate)
            {
                _ownSnapshotDirty = false;
                PublishOwnWorkshopSnapshotNow();
            }
            else
            {
                _ownSnapshotDirty = true;
                _ownSnapshotDebounce = 0.22f;
            }
        }

        public void BroadcastStrikeFx(string actorId, string actorName, StrikeOutcome outcome, bool isSyncResonance, string message)
        {
            MarkOwnWorkshopDirty(immediate: false);
        }

        public void ForwardGuestAction(string action, int intArg = 0, string strArg = "")
        {
            // Unused in independent-workshop mode.
        }

        // -------------------- Door Visit & Home Return --------------------

        public void VisitWorkshop(string targetPlayerId)
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom || _controller == null || _controller.Engine == null) return;

            if (string.IsNullOrEmpty(targetPlayerId) || targetPlayerId == s.LocalPlayerId)
            {
                ReturnHome("已推门回到自己的工坊");
                return;
            }

            if (targetPlayerId == CurrentWorkshopOwnerId)
            {
                _controller.ShowCoopToast($"你已经在 {CurrentWorkshopOwnerName} 的工坊里了");
                return;
            }

            CoopPlayerDto targetPlayer = s.GetPlayerById(targetPlayerId);
            if (targetPlayer == null)
            {
                _controller.ShowCoopToast("该队友已离开房间");
                return;
            }

            // First time leaving our own home workshop: stash home state & detach any sword currently held in hand.
            if (!IsVisitingTeammate)
            {
                StashHomeWorkshopAndCarryHeldSword();
            }

            CurrentWorkshopOwnerId = targetPlayer.playerId;
            CurrentWorkshopOwnerName = string.IsNullOrEmpty(targetPlayer.nickname) ? "队友" : targetPlayer.nickname;

            // Place player inside the North Arched Door facing into the visited workshop
            MovePlayerToDoorEntry();
            PlayDoorTransitionFx();

            s.SendVisitWorkshop(targetPlayer.playerId);
            SyncAvatarsAndLocation();
            _controller.RefreshAll();
            _controller.ShowCoopToast($"推门进入 {CurrentWorkshopOwnerName} 的工坊（遗物不可动，可顺走剑或亮剑炫耀）");
            OnWorkshopLocationChanged?.Invoke();
        }

        public void ReturnHome(string reasonToast = null)
        {
            if (!IsVisitingTeammate)
            {
                if (!string.IsNullOrEmpty(reasonToast)) _controller?.ShowCoopToast(reasonToast);
                return;
            }
            ReturnHomeImmediate(notifyServer: true);
            PlayDoorTransitionFx();
            if (!string.IsNullOrEmpty(reasonToast)) _controller?.ShowCoopToast(reasonToast);
        }

        private void StashHomeWorkshopAndCarryHeldSword()
        {
            if (_controller == null || _controller.Engine == null) return;
            _controller.FlushPendingSave();

            CarriedVisitingSword = null;
            if (_controller.SwordLocation == SwordCarryLocation.InPlayerHand)
            {
                Sword held = _controller.Engine.GetSelectedSword();
                if (held != null && !held.OnAltar)
                {
                    Sword removed = _controller.Engine.RemoveSwordById(held.Id);
                    if (removed != null)
                    {
                        CarriedVisitingSword = removed;
                        _controller.SetSwordLocationForCoop(SwordCarryLocation.OnSwordRack);
                    }
                }
            }

            _stashedHomeEngineJson = _controller.Engine.SaveToJson();
            _stashedHomeSwordLocation = _controller.SwordLocation;
            _stashedHomeFloorSwordsData = _controller.FloorSwords != null ? _controller.FloorSwords.ExportPositionsString() : "";

            // Publish our updated home snapshot immediately (without the carried sword so nobody can duplicate it!)
            PublishStashedHomeSnapshot();
        }

        private void ReturnHomeImmediate(bool notifyServer)
        {
            if (!IsVisitingTeammate) return;
            var s = CoopSessionManager.Instance;
            CurrentWorkshopOwnerId = s != null ? s.LocalPlayerId : LocalPlayerId;
            CurrentWorkshopOwnerName = s != null ? s.LocalNickname : ForgeSettingsStore.PlayerNickname;

            IsApplyingSnapshot = true;
            try
            {
                if (_controller != null && _controller.Engine != null && !string.IsNullOrEmpty(_stashedHomeEngineJson))
                {
                    _controller.Engine.LoadFromJson(_stashedHomeEngineJson);
                    _controller.Engine.LocalBlacksmithName = ForgeSettingsStore.PlayerNickname;
                    if (_controller.FloorSwords != null)
                    {
                        _controller.FloorSwords.ImportPositionsString(_stashedHomeFloorSwordsData, _controller.Engine, savePrefs: true);
                    }
                    if (CarriedVisitingSword != null)
                    {
                        Sword added = _controller.Engine.AddExternalSword(CarriedVisitingSword);
                        CarriedVisitingSword = null;
                        if (added != null)
                        {
                            _controller.Engine.SelectSword(added.Id);
                            _controller.SetSwordLocationForCoop(SwordCarryLocation.InPlayerHand);
                        }
                    }
                    else
                    {
                        _controller.SetSwordLocationForCoop(_stashedHomeSwordLocation);
                    }
                }
            }
            finally
            {
                IsApplyingSnapshot = false;
            }

            _stashedHomeEngineJson = "";
            _stashedHomeFloorSwordsData = "";

            MovePlayerToDoorEntry();
            if (notifyServer && s != null && s.IsInRoom)
            {
                s.SendVisitWorkshop(s.LocalPlayerId);
            }
            SyncAvatarsAndLocation();
            _controller?.SaveAndRefreshFromCoop();
            PublishOwnWorkshopSnapshotNow();
            OnWorkshopLocationChanged?.Invoke();
        }

        private void MovePlayerToDoorEntry()
        {
            if (_controller != null && _controller.cameraRig != null)
            {
                _controller.cameraRig.TeleportToPosition(new Vector3(1.65f, 0f, 1.72f), 200f, 5f);
            }
        }

        private void PlayDoorTransitionFx()
        {
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            if (_controller != null && _controller.minimalHud != null)
            {
                _controller.minimalHud.PlayRestartFadeTransition(0.28f);
            }
        }

        // -------------------- All-Bell Day Sync --------------------

        /// <summary>
        /// In a multi-player room (>= 2 players), toggles bell-ready state and waits for everyone to ring.
        /// Returns true if handled via multi-bell sync; returns false if solo (caller should settle immediately).
        /// </summary>
        public bool TryHandleMultiBellRing()
        {
            if (!RequiresMultiBellSync) return false;
            var s = CoopSessionManager.Instance;
            if (s == null) return false;
            if (IsVisitingTeammate)
            {
                _controller?.ShowCoopToast($"不能敲 {CurrentWorkshopOwnerName} 家的钟，请推门回自己工坊敲钟！");
                return true;
            }

            bool nextReady = !s.LocalBellReady;
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlayBell();
            s.SendBellReady(nextReady);
            if (nextReady)
            {
                int readyNow = s.ReadyPlayerCount + 1;
                if (readyNow < s.Players.Count)
                {
                    _controller?.ShowCoopToast($"已敲钟就绪（{readyNow}/{s.Players.Count}），等待其他队友敲钟，可先推门去串门！");
                }
            }
            else
            {
                _controller?.ShowCoopToast("已取消敲钟等待，可继续锻造");
            }
            return true;
        }

        // -------------------- Steal, Gift & Showcase Swords --------------------

        public void RequestStealSword(int swordId)
        {
            var s = CoopSessionManager.Instance;
            if (!IsVisitingTeammate || s == null || swordId < 0) return;
            if (CarriedVisitingSword != null)
            {
                _controller?.ShowCoopToast("你手里已经拿着一把剑了，先放下或推门带回家再顺！");
                return;
            }
            s.SendStealSword(CurrentWorkshopOwnerId, swordId);
            _controller?.ShowCoopToast($"伸手顺走 {CurrentWorkshopOwnerName} 的剑...");
        }

        public bool DropCarriedSwordInVisitedWorkshop()
        {
            var s = CoopSessionManager.Instance;
            if (!IsVisitingTeammate || s == null || CarriedVisitingSword == null) return false;

            Sword sw = CarriedVisitingSword;
            CarriedVisitingSword = null;

            Camera cam = _controller != null && _controller.cameraRig != null
                ? _controller.cameraRig.GetComponentInChildren<Camera>(true)
                : Camera.main;
            Vector3 dropPos = new Vector3(0f, 0f, 0.5f);
            if (cam != null)
            {
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.back;
                fwd.Normalize();
                dropPos = new Vector3(
                    Mathf.Clamp(cam.transform.position.x + fwd.x * 1.25f, -2.8f, 2.8f),
                    0f,
                    Mathf.Clamp(cam.transform.position.z + fwd.z * 1.25f, -2.6f, 2.6f));
            }

            SwordFormDef form = sw.GetCurrentForm();
            string swName = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "剑";
            string forgedBy = string.IsNullOrEmpty(sw.ForgedBy) ? s.LocalNickname : sw.ForgedBy;
            string swJson = ForgeEngine.SerializeSingleSwordJson(sw);

            s.SendGiftSword(CurrentWorkshopOwnerId, swJson, swName, sw.Level, forgedBy, dropPos.x, dropPos.z);
            if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
            _controller?.RefreshAll();
            _controller?.ShowCoopToast($"已把 +{sw.Level} {swName} 留在 {CurrentWorkshopOwnerName} 工坊地上！");
            return true;
        }

        public void ShowcaseHeldSword()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom) return;
            Sword sw = GetLocalHeldSwordForDisplay();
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
            if (IsVisitingTeammate)
            {
                PublishStashedHomeSnapshot();
                return;
            }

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

        private void PublishStashedHomeSnapshot()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom || string.IsNullOrEmpty(_stashedHomeEngineJson)) return;
            var tmp = new ForgeEngine();
            int day = 1;
            int count = 0;
            int selId = 0;
            if (tmp.LoadFromJson(_stashedHomeEngineJson) && tmp.State != null)
            {
                day = tmp.State.Day;
                count = tmp.State.Swords != null ? tmp.State.Swords.Count : 0;
                selId = tmp.State.SelectedSwordId;
            }
            var snap = new CoopWorldSnapshot
            {
                engineJson = _stashedHomeEngineJson,
                swordLocation = (int)_stashedHomeSwordLocation,
                selectedSwordId = selId,
                floorSwordsData = _stashedHomeFloorSwordsData ?? ""
            };
            s.SendWorkshopSnapshot(JsonUtility.ToJson(snap), day, count);
        }

        // -------------------- Incoming Event Handlers --------------------

        private void OnSessionStateChanged()
        {
            SyncAvatarsAndLocation();
        }

        private void SyncAvatarsAndLocation()
        {
            var s = CoopSessionManager.Instance;
            if (s == null || !s.IsInRoom)
            {
                ClearAvatars();
                return;
            }

            if (string.IsNullOrEmpty(CurrentWorkshopOwnerId))
            {
                CurrentWorkshopOwnerId = s.LocalPlayerId;
                CurrentWorkshopOwnerName = s.LocalNickname;
            }

            var alive = new HashSet<string>();
            for (int i = 0; i < s.Players.Count; i++)
            {
                var p = s.Players[i];
                if (p == null || p.playerId == s.LocalPlayerId) continue;

                string pOwner = string.IsNullOrEmpty(p.workshopOwnerId) ? p.playerId : p.workshopOwnerId;
                bool inSameWorkshop = string.Equals(pOwner, CurrentWorkshopOwnerId, StringComparison.Ordinal);
                if (!inSameWorkshop) continue;

                alive.Add(p.playerId);
                if (!_avatars.TryGetValue(p.playerId, out var av) || av == null)
                {
                    var go = new GameObject($"CoopAvatar_{p.playerId}");
                    av = go.AddComponent<RemoteBlacksmithAvatar>();
                    Vector3 spawn = new Vector3(1.55f + (p.slot % 2) * 0.45f, 0f, 2.75f);
                    av.Initialize(p.playerId, p.nickname, p.slot, spawn);
                    av.WorkshopOwnerId = pOwner;
                    _avatars[p.playerId] = av;
                }
                else
                {
                    av.UpdateMeta(p.nickname, p.slot);
                    av.WorkshopOwnerId = pOwner;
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
            string poseOwner = string.IsNullOrEmpty(env.workshopOwnerId) ? env.playerId : env.workshopOwnerId;
            if (!string.Equals(poseOwner, CurrentWorkshopOwnerId, StringComparison.Ordinal))
            {
                if (_avatars.TryGetValue(env.playerId, out var hidden) && hidden != null)
                {
                    Destroy(hidden.gameObject);
                    _avatars.Remove(env.playerId);
                }
                return;
            }
            if (!_avatars.TryGetValue(env.playerId, out var av) || av == null)
            {
                SyncAvatarsAndLocation();
                _avatars.TryGetValue(env.playerId, out av);
            }
            if (av != null)
            {
                av.ApplyPose(new Vector3(env.x, 0f, env.z), env.yaw, env.pitch, env.holding, env.swordLevel, env.swordForm, env.swinging);
            }
        }

        private void OnWorkshopSnapshotReceived(CoopEnvelope env)
        {
            if (env == null || !IsVisitingTeammate || _controller == null) return;
            if (!string.Equals(env.ownerPlayerId, CurrentWorkshopOwnerId, StringComparison.Ordinal)) return;
            if (string.IsNullOrEmpty(env.snapshot)) return;

            CoopWorldSnapshot snap;
            try { snap = JsonUtility.FromJson<CoopWorldSnapshot>(env.snapshot); }
            catch { return; }
            if (snap == null || string.IsNullOrEmpty(snap.engineJson)) return;

            IsApplyingSnapshot = true;
            try
            {
                _controller.ApplyVisitedWorkshopSnapshot(snap.engineJson, snap.swordLocation, snap.selectedSwordId, snap.floorSwordsData);
            }
            finally
            {
                IsApplyingSnapshot = false;
            }
        }

        private void OnRequestWorkshopSnapshot(CoopEnvelope env)
        {
            PublishOwnWorkshopSnapshotNow();
        }

        private void OnAdvanceDayReceived(CoopEnvelope env)
        {
            if (_controller == null) return;
            if (IsVisitingTeammate)
            {
                ReturnHomeImmediate(notifyServer: true);
            }
            if (!string.IsNullOrEmpty(env.message))
            {
                _controller.ShowCoopToast(env.message);
            }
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

            Sword stolen = null;
            if (!IsVisitingTeammate)
            {
                // Authoritatively remove from our live home Engine
                int selId = _controller.Engine.State != null ? _controller.Engine.State.SelectedSwordId : -1;
                stolen = _controller.Engine.RemoveSwordById(env.swordId);
                if (stolen != null)
                {
                    if (_controller.FloorSwords != null && _controller.FloorSwords.IsSwordOnFloor(stolen.Id))
                    {
                        _controller.FloorSwords.PickUpFloorSword(stolen.Id);
                    }
                    if (selId == stolen.Id)
                    {
                        _controller.SetSwordLocationForCoop(SwordCarryLocation.OnSwordRack);
                    }
                    _controller.SaveAndRefreshFromCoop();
                    PublishOwnWorkshopSnapshotNow();
                }
            }
            else if (!string.IsNullOrEmpty(_stashedHomeEngineJson))
            {
                // We are currently away visiting someone else; remove cleanly from our stashed home Engine!
                var tmp = new ForgeEngine();
                if (tmp.LoadFromJson(_stashedHomeEngineJson))
                {
                    stolen = tmp.RemoveSwordById(env.swordId);
                    if (stolen != null)
                    {
                        _stashedHomeEngineJson = tmp.SaveToJson();
                        SaveService.SaveJson(_stashedHomeEngineJson);
                        PublishStashedHomeSnapshot();
                    }
                }
            }

            if (stolen == null)
            {
                s.SendSwordTransferResult(env.fromPlayerId, false, "", "", 0, "", "慢了一步，那把剑已经被拿走了！");
                return;
            }

            SwordFormDef form = stolen.GetCurrentForm();
            string swName = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "剑";
            string forgedBy = string.IsNullOrEmpty(stolen.ForgedBy) ? s.LocalNickname : stolen.ForgedBy;
            string swJson = ForgeEngine.SerializeSingleSwordJson(stolen);
            string msg = $"{env.fromName} 顺走了 {s.LocalNickname} 工坊的 +{stolen.Level} {swName}（锻造：{forgedBy}）！";
            s.SendSwordTransferResult(env.fromPlayerId, true, swJson, swName, stolen.Level, forgedBy, msg);
        }

        private void OnSwordTransferResult(CoopEnvelope env)
        {
            if (env == null || _controller == null) return;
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

            if (IsVisitingTeammate)
            {
                CarriedVisitingSword = incoming;
                if (WorkshopAudioManager.Instance != null) WorkshopAudioManager.Instance.PlaySwordPlace();
                _controller.RefreshAll();
                _controller.ShowCoopToast($"得手！已顺走 +{incoming.Level} {env.swordName}（锻造：{incoming.ForgedBy}），推门带回自己工坊！");
            }
            else if (_controller.Engine != null)
            {
                Sword added = _controller.Engine.AddExternalSword(incoming);
                if (added != null)
                {
                    _controller.Engine.SelectSword(added.Id);
                    _controller.SetSwordLocationForCoop(SwordCarryLocation.InPlayerHand);
                    _controller.SaveAndRefreshFromCoop();
                }
            }
        }

        private void OnGiftSwordReceived(CoopEnvelope env)
        {
            if (env == null || string.IsNullOrEmpty(env.swordJson) || _controller == null) return;
            Sword incoming = ForgeEngine.DeserializeSingleSwordJson(env.swordJson);
            if (incoming == null) return;
            if (string.IsNullOrEmpty(incoming.ForgedBy) && !string.IsNullOrEmpty(env.forgedBy))
            {
                incoming.ForgedBy = env.forgedBy;
            }

            if (!IsVisitingTeammate && _controller.Engine != null)
            {
                Sword added = _controller.Engine.AddExternalSword(incoming);
                if (added != null && _controller.FloorSwords != null)
                {
                    _controller.FloorSwords.DropSword(added, _controller.Engine, null, new Vector3(env.x, 0f, env.z), animate: true);
                }
                _controller.SaveAndRefreshFromCoop();
                PublishOwnWorkshopSnapshotNow();
            }
            else if (!string.IsNullOrEmpty(_stashedHomeEngineJson))
            {
                var tmp = new ForgeEngine();
                if (tmp.LoadFromJson(_stashedHomeEngineJson))
                {
                    Sword added = tmp.AddExternalSword(incoming);
                    if (added != null)
                    {
                        _stashedHomeEngineJson = tmp.SaveToJson();
                        string posSeg = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}:{1:F2}:{2:F2}", added.Id, env.x, env.z);
                        _stashedHomeFloorSwordsData = string.IsNullOrEmpty(_stashedHomeFloorSwordsData)
                            ? posSeg
                            : _stashedHomeFloorSwordsData + ";" + posSeg;
                        SaveService.SaveJson(_stashedHomeEngineJson);
                        PublishStashedHomeSnapshot();
                    }
                }
            }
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

        private void OnForceReturnHomeReceived(string msg)
        {
            ReturnHome(msg);
        }
    }
}
