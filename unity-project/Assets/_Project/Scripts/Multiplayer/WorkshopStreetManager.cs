using System;
using System.Collections.Generic;
using UnityEngine;
using ForgeTax.Workshop;

namespace ForgeTax.Multiplayer
{
    /// <summary>
    /// Builds and coordinates the physical 3D Blacksmith Street connecting up to 4 independent workshops:
    /// - Canonical Street Slot transforms:
    ///     Slot 0: (0, 0, 0),       yaw   0 deg  -> door at ( 1.78, 0, 4.02) facing +Z
    ///     Slot 1: (3.56, 0, 12.64), yaw 180 deg -> door at ( 1.78, 0, 8.62) facing -Z (directly across the street!)
    ///     Slot 2: (10.0, 0, 0),    yaw   0 deg  -> door at (11.78, 0, 4.02) facing +Z
    ///     Slot 3: (13.56, 0, 12.64), yaw 180 deg -> door at (11.78, 0, 8.62) facing -Z (directly across from Slot 2!)
    /// - Local player's workshop ALWAYS remains at Unity scene origin (0,0,0), yaw 0.
    /// - Remote workshops are placed via rigid-body relative transform Inv(T(localSlot)) * T(remoteSlot),
    ///   and poses convert cleanly between local Unity coordinates and canonical Street World coordinates.
    /// </summary>
    public sealed class WorkshopStreetManager : MonoBehaviour
    {
        public struct SlotTransform
        {
            public Vector3 Origin;
            public float YawDeg;

            public Vector3 TransformPoint(Vector3 localPt)
            {
                return Origin + Quaternion.Euler(0f, YawDeg, 0f) * localPt;
            }

            public Vector3 InverseTransformPoint(Vector3 worldPt)
            {
                return Quaternion.Euler(0f, -YawDeg, 0f) * (worldPt - Origin);
            }
        }

        private static readonly SlotTransform[] CanonicalSlots =
        {
            new SlotTransform { Origin = new Vector3(0.00f, 0f, 0.00f),  YawDeg = 0f   },
            new SlotTransform { Origin = new Vector3(3.56f, 0f, 12.64f), YawDeg = 180f },
            new SlotTransform { Origin = new Vector3(10.00f, 0f, 0.00f), YawDeg = 0f   },
            new SlotTransform { Origin = new Vector3(13.56f, 0f, 12.64f), YawDeg = 180f }
        };

        public static WorkshopStreetManager Instance { get; private set; }

        public bool IsStreetActive { get; private set; }
        public int LocalSlot { get; private set; }
        public WorkshopDoorController LocalDoor { get; private set; }
        public IReadOnlyDictionary<string, RemoteWorkshopInstance> RemoteWorkshops => _remoteWorkshops;

        private readonly Dictionary<string, RemoteWorkshopInstance> _remoteWorkshops = new Dictionary<string, RemoteWorkshopInstance>();
        private readonly Dictionary<string, string> _pendingSnapshots = new Dictionary<string, string>();
        private GameObject _streetRoot;
        private GameObject _streetArchitecture;
        private ForgeGameController _controller;

        public static WorkshopStreetManager EnsureOn(ForgeGameController controller)
        {
            if (controller == null) return null;
            WorkshopStreetManager mgr = controller.GetComponent<WorkshopStreetManager>();
            if (mgr == null) mgr = controller.gameObject.AddComponent<WorkshopStreetManager>();
            mgr._controller = controller;
            mgr.EnsureLocalDoorMounted();
            return mgr;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            DeactivateStreet();
            if (Instance == this) Instance = null;
        }

        public static SlotTransform GetCanonicalSlot(int slot)
        {
            int idx = Mathf.Clamp(slot, 0, CanonicalSlots.Length - 1);
            return CanonicalSlots[idx];
        }

        public void GetRelativeTransformForSlot(int remoteSlot, out Vector3 relPos, out float relYawDeg)
        {
            SlotTransform mine = GetCanonicalSlot(LocalSlot);
            SlotTransform theirs = GetCanonicalSlot(remoteSlot);
            relPos = mine.InverseTransformPoint(theirs.Origin);
            relYawDeg = Mathf.Repeat(theirs.YawDeg - mine.YawDeg, 360f);
        }

        public Vector3 LocalToCanonicalPos(Vector3 localPos)
        {
            return GetCanonicalSlot(LocalSlot).TransformPoint(localPos);
        }

        public float LocalToCanonicalYaw(float localYaw)
        {
            return Mathf.Repeat(localYaw + GetCanonicalSlot(LocalSlot).YawDeg, 360f);
        }

        public Vector3 CanonicalToLocalPos(Vector3 canonPos)
        {
            return GetCanonicalSlot(LocalSlot).InverseTransformPoint(canonPos);
        }

        public float CanonicalToLocalYaw(float canonYaw)
        {
            return Mathf.Repeat(canonYaw - GetCanonicalSlot(LocalSlot).YawDeg, 360f);
        }

        public void EnsureLocalDoorMounted()
        {
            if (LocalDoor != null) return;
            GameObject roomPh = GameObject.Find("WorkshopRoom_Placeholder");
            GameObject doorGo = GameObject.Find("NorthWall_ArchedDoor");
            if (doorGo == null) return;

            LocalDoor = doorGo.GetComponent<WorkshopDoorController>();
            if (LocalDoor == null) LocalDoor = doorGo.AddComponent<WorkshopDoorController>();
            string localId = ForgeTax.Platform.ForgeSettingsStore.LocalPlayerId;
            string localName = ForgeTax.Platform.ForgeSettingsStore.PlayerNickname;
            LocalDoor.Initialize(roomPh != null ? roomPh.transform : null, doorGo.transform, localId, localName);
        }

        public void SyncStreetWithSession(CoopSessionManager session)
        {
            EnsureLocalDoorMounted();
            if (session == null || !session.IsInRoom)
            {
                if (IsStreetActive) DeactivateStreet();
                return;
            }

            bool slotChanged = LocalSlot != session.LocalSlot;
            LocalSlot = session.LocalSlot;

            if (!IsStreetActive)
            {
                IsStreetActive = true;
                if (LocalDoor != null) LocalDoor.SetPortalActive(true);
                EnsureStreetArchitectureBuilt();
            }
            else if (slotChanged)
            {
                RebuildStreetArchitecture();
            }

            if (LocalDoor != null)
            {
                var me = session.GetPlayerById(session.LocalPlayerId);
                int myDay = _controller != null && _controller.Engine != null && _controller.Engine.State != null
                    ? _controller.Engine.State.Day
                    : 1;
                LocalDoor.SetOwnerInfo(session.LocalPlayerId, session.LocalNickname, myDay, me != null && me.bellReady);
                if (me != null) LocalDoor.SetOpen(me.doorOpen, immediate: false);
            }

            // Spawn or update RemoteWorkshopInstance for every connected teammate
            var alive = new HashSet<string>();
            bool topologyChanged = false;
            for (int i = 0; i < session.Players.Count; i++)
            {
                CoopPlayerDto p = session.Players[i];
                if (p == null || p.playerId == session.LocalPlayerId) continue;
                alive.Add(p.playerId);

                GetRelativeTransformForSlot(p.slot, out Vector3 relPos, out float relYaw);
                if (!_remoteWorkshops.TryGetValue(p.playerId, out RemoteWorkshopInstance inst) || inst == null)
                {
                    GameObject go = new GameObject($"RemoteWorkshop_{p.playerId}");
                    go.transform.SetParent(_streetRoot.transform, false);
                    inst = go.AddComponent<RemoteWorkshopInstance>();
                    inst.Build(relPos, relYaw, p.playerId, p.nickname, p.slot, p.day, p.bellReady, p.doorOpen);
                    _remoteWorkshops[p.playerId] = inst;
                    topologyChanged = true;

                    if (_pendingSnapshots.TryGetValue(p.playerId, out string cachedSnap) && !string.IsNullOrEmpty(cachedSnap))
                    {
                        inst.ApplySnapshot(cachedSnap);
                        _pendingSnapshots.Remove(p.playerId);
                    }
                }
                else
                {
                    inst.UpdateMeta(p.nickname, p.slot, p.day, p.bellReady, p.doorOpen, relPos, relYaw);
                }
            }

            var toRemove = new List<string>();
            foreach (var kv in _remoteWorkshops)
            {
                if (!alive.Contains(kv.Key)) toRemove.Add(kv.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_remoteWorkshops[toRemove[i]] != null) Destroy(_remoteWorkshops[toRemove[i]].gameObject);
                _remoteWorkshops.Remove(toRemove[i]);
                topologyChanged = true;
            }

            // Rebuild street bounds to span active bays (1 bay for slots 0-1, 2 bays when slot 2 or 3 is present)
            UpdateStreetCorridorExtent();

            if (topologyChanged)
            {
                _controller?.RefreshInteractableCacheFromStreet();
            }
        }

        public void ApplyRemoteSnapshot(string ownerPlayerId, string snapshotJson)
        {
            if (string.IsNullOrEmpty(ownerPlayerId) || string.IsNullOrEmpty(snapshotJson)) return;
            if (_remoteWorkshops.TryGetValue(ownerPlayerId, out RemoteWorkshopInstance inst) && inst != null)
            {
                if (inst.ApplySnapshot(snapshotJson))
                {
                    _controller?.RefreshInteractableCacheFromStreet();
                }
            }
            else
            {
                _pendingSnapshots[ownerPlayerId] = snapshotJson;
            }
        }

        public void ApplyDoorState(string ownerPlayerId, bool open)
        {
            var s = CoopSessionManager.Instance;
            if (s != null && ownerPlayerId == s.LocalPlayerId)
            {
                if (LocalDoor != null) LocalDoor.SetOpen(open, immediate: false);
                return;
            }
            if (_remoteWorkshops.TryGetValue(ownerPlayerId, out RemoteWorkshopInstance inst) && inst != null)
            {
                inst.SetDoorOpen(open);
            }
        }

        public void DeactivateStreet()
        {
            IsStreetActive = false;
            LocalSlot = 0;
            if (LocalDoor != null) LocalDoor.SetPortalActive(false);

            foreach (var kv in _remoteWorkshops)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _remoteWorkshops.Clear();
            _pendingSnapshots.Clear();

            if (_streetRoot != null)
            {
                Destroy(_streetRoot);
                _streetRoot = null;
                _streetArchitecture = null;
            }

            // If player was standing outside in the street or a neighbor's workshop, bring them safely back inside home
            if (_controller != null && _controller.cameraRig != null)
            {
                Vector3 p = _controller.cameraRig.transform.position;
                if (p.z > 3.5f || Mathf.Abs(p.x) > 3.6f)
                {
                    _controller.cameraRig.TeleportToPosition(new Vector3(1.65f, 0f, 1.72f), 200f, 5f);
                }
            }
            _controller?.RefreshInteractableCacheFromStreet();
        }

        /// <summary>
        /// Checks if the player is physically standing inside a teammate's 3D workshop.
        /// </summary>
        public bool TryGetOccupiedRemoteWorkshop(Vector3 worldPos, out RemoteWorkshopInstance workshop, out Vector3 localRoomPos)
        {
            foreach (var kv in _remoteWorkshops)
            {
                RemoteWorkshopInstance inst = kv.Value;
                if (inst != null && inst.TryGetLocalRoomPosIfInside(worldPos, out localRoomPos))
                {
                    workshop = inst;
                    return true;
                }
            }
            workshop = null;
            localRoomPos = Vector3.zero;
            return false;
        }

        /// <summary>
        /// Returns the active street corridor world-space X span [minX, maxX] relative to localSlot.
        /// </summary>
        public void GetStreetWalkableXBounds(out float minX, out float maxX)
        {
            float lo = -2.2f;
            float hi = 4.6f;
            foreach (var kv in _remoteWorkshops)
            {
                RemoteWorkshopInstance inst = kv.Value;
                if (inst == null) continue;
                Vector3 doorLocal = inst.transform.TransformPoint(new Vector3(1.78f, 0f, 4.02f));
                lo = Mathf.Min(lo, doorLocal.x - 2.6f);
                hi = Mathf.Max(hi, doorLocal.x + 2.6f);
            }
            minX = lo;
            maxX = hi;
        }

        /// <summary>
        /// Seamless multi-zone walkable position solver called by WorkshopCameraRig every frame while on Blacksmith Street.
        /// Allows continuous walking through open doorways between home workshop, cobblestone street, and all teammates' workshops.
        /// </summary>
        public Vector3 ClampWalkableWorldPosition(Vector3 pos, Vector3 previousPos)
        {
            if (!IsStreetActive) return pos;

            // Collect all currently traversable axis-aligned local-space rectangles (with optional room transform)
            // 1. Home workshop interior
            Vector3 best = pos;
            float bestDistSq = float.MaxValue;
            bool insideAny = false;

            // Helper: evaluate an axis-aligned rectangle in a given local frame (home frame = identity)
            void EvalRect(Transform frame, float minX, float maxX, float minZ, float maxZ, bool pushAnvil)
            {
                Vector3 lp = frame != null ? frame.InverseTransformPoint(pos) : pos;
                if (pushAnvil) lp = PushOutAnvilLocal(lp);
                float cx = Mathf.Clamp(lp.x, minX, maxX);
                float cz = Mathf.Clamp(lp.z, minZ, maxZ);
                Vector3 clampedWorld = frame != null ? frame.TransformPoint(new Vector3(cx, lp.y, cz)) : new Vector3(cx, lp.y, cz);
                clampedWorld.y = pos.y;
                float dSq = (clampedWorld.x - pos.x) * (clampedWorld.x - pos.x) + (clampedWorld.z - pos.z) * (clampedWorld.z - pos.z);
                if (dSq < 0.00001f) insideAny = true;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = clampedWorld;
                }
            }

            // Zone A: Home workshop interior (extended slightly north toward the arched door so player can walk right up to it)
            EvalRect(null, -3.15f, 3.15f, -3.05f, 3.55f, pushAnvil: true);

            // Zone B: Home doorway threshold passage (ONLY open when LocalDoor is open!)
            if (LocalDoor != null && LocalDoor.IsTraversable)
            {
                EvalRect(null, 1.38f, 2.18f, 3.20f, 4.85f, pushAnvil: false);
            }

            // Zone C: Cobblestone Blacksmith Street corridor (Z in [4.68 .. 7.96])
            GetStreetWalkableXBounds(out float streetMinX, out float streetMaxX);
            EvalRect(null, streetMinX, streetMaxX, 4.68f, 7.96f, pushAnvil: false);

            // Zone D: Every connected teammate's workshop doorway + interior
            foreach (var kv in _remoteWorkshops)
            {
                RemoteWorkshopInstance inst = kv.Value;
                if (inst == null) continue;
                Transform tf = inst.transform;
                EvalRect(tf, -3.15f, 3.15f, -3.05f, 3.55f, pushAnvil: true);
                if (inst.DoorController != null && inst.DoorController.IsTraversable)
                {
                    EvalRect(tf, 1.38f, 2.18f, 3.20f, 4.85f, pushAnvil: false);
                }
            }

            if (insideAny) return best;

            // Prevent jumping across closed doors: if clamping wants to teleport > 0.65m across a solid wall, stay clamped to previous zone
            float jumpSq = (best.x - previousPos.x) * (best.x - previousPos.x) + (best.z - previousPos.z) * (best.z - previousPos.z);
            if (jumpSq > 0.45f)
            {
                return previousPos;
            }
            return best;
        }

        private static Vector3 PushOutAnvilLocal(Vector3 lp)
        {
            const float ax = -0.74f, az = 2.48f, hx = 0.92f, hz = 0.70f;
            float dx = lp.x - ax;
            float dz = lp.z - az;
            float ox = hx - Mathf.Abs(dx);
            float oz = hz - Mathf.Abs(dz);
            if (ox > 0f && oz > 0f)
            {
                if (ox < oz) lp.x += dx >= 0f ? ox : -ox;
                else lp.z += dz >= 0f ? oz : -oz;
            }
            return lp;
        }

        // -------------------- 3D Cobblestone Blacksmith Street Construction --------------------

        private void EnsureStreetArchitectureBuilt()
        {
            if (_streetRoot == null)
            {
                _streetRoot = new GameObject("[BlacksmithStreet]");
            }
            if (_streetArchitecture == null)
            {
                RebuildStreetArchitecture();
            }
        }

        private void UpdateStreetCorridorExtent()
        {
            if (_streetRoot == null) return;
            if (_streetArchitecture == null)
            {
                RebuildStreetArchitecture();
                return;
            }
            // Rebuild if street width expanded (e.g., 3rd/4th player joined)
            GetStreetWalkableXBounds(out float minX, out float maxX);
            float expectedWidth = (maxX - minX) + 3.2f;
            Transform floor = _streetArchitecture.transform.Find("Street_CobblestoneFloor");
            if (floor != null && Mathf.Abs(floor.localScale.x - expectedWidth) > 0.5f)
            {
                RebuildStreetArchitecture();
                return;
            }
            Transform northBackdrop = _streetArchitecture.transform.Find("Street_NorthFacadeBackdrop");
            if (northBackdrop != null)
            {
                bool hasOppositeWorkshop = false;
                foreach (var kv in _remoteWorkshops)
                {
                    if (kv.Value != null && kv.Value.transform.localPosition.z > 7f)
                    {
                        hasOppositeWorkshop = true;
                        break;
                    }
                }
                northBackdrop.gameObject.SetActive(!hasOppositeWorkshop);
            }
        }

        private void RebuildStreetArchitecture()
        {
            if (_streetRoot == null) _streetRoot = new GameObject("[BlacksmithStreet]");
            if (_streetArchitecture != null) Destroy(_streetArchitecture);

            _streetArchitecture = new GameObject("Street_Architecture");
            _streetArchitecture.transform.SetParent(_streetRoot.transform, false);

            // Reuse authentic workshop materials for visual cohesion
            Material floorMat = FindMaterialOn("Floor");
            Material wallMat = FindMaterialOn("Wall_South_DragonVending") ?? FindMaterialOn("Wall_North_Anvil");
            Material beamMat = FindMaterialOn("CeilingBeam_0");

            Shader lit = Shader.Find("ForgeTax/WorkshopLit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material lanternMat = new Material(lit);
            if (lanternMat.HasProperty("_BaseColor")) lanternMat.SetColor("_BaseColor", new Color(1f, 0.80f, 0.36f, 1f));
            if (lanternMat.HasProperty("_EmissionColor"))
            {
                lanternMat.EnableKeyword("_EMISSION");
                lanternMat.SetColor("_EmissionColor", new Color(1.8f, 1.25f, 0.45f, 1f));
            }
            Material ironMat = new Material(lit);
            if (ironMat.HasProperty("_BaseColor")) ironMat.SetColor("_BaseColor", new Color(0.14f, 0.13f, 0.13f, 1f));

            GetStreetWalkableXBounds(out float minX, out float maxX);
            float centerX = (minX + maxX) * 0.5f;
            float width = (maxX - minX) + 3.2f;
            const float streetCenterZ = 6.32f;
            const float streetDepth = 4.65f;

            // Cobblestone floor spanning the whole street
            CreateBlock("Street_CobblestoneFloor", new Vector3(centerX, -0.10f, streetCenterZ), new Vector3(width, 0.20f, streetDepth), floorMat);

            // Medieval covered timber gallery ceiling & dark eaves overhead (keeps night atmosphere cohesive)
            CreateBlock("Street_CanopyRoof", new Vector3(centerX, 4.18f, streetCenterZ), new Vector3(width, 0.20f, streetDepth + 0.6f), wallMat);

            // Repeating overhead timber crossbeams & warm hanging lanterns along the street
            int beamCount = Mathf.Max(3, Mathf.RoundToInt(width / 3.4f));
            int lightBudget = 0;
            for (int i = 0; i < beamCount; i++)
            {
                float t = beamCount > 1 ? (float)i / (beamCount - 1) : 0.5f;
                float bx = Mathf.Lerp(minX - 0.4f, maxX + 0.4f, t);
                CreateBlock($"Street_Beam_{i}", new Vector3(bx, 3.88f, streetCenterZ), new Vector3(0.24f, 0.24f, streetDepth), beamMat ?? wallMat);

                // Hanging wrought-iron lantern at center of every second beam (or doorway bays)
                if (i == 0 || i == beamCount - 1 || i % 2 == 1)
                {
                    CreateBlock($"Street_Chain_{i}", new Vector3(bx, 3.48f, streetCenterZ), new Vector3(0.04f, 0.60f, 0.04f), ironMat);
                    CreateBlock($"Street_LanternCap_{i}", new Vector3(bx, 3.16f, streetCenterZ), new Vector3(0.26f, 0.08f, 0.26f), ironMat);
                    CreateBlock($"Street_LanternGlow_{i}", new Vector3(bx, 2.98f, streetCenterZ), new Vector3(0.18f, 0.28f, 0.18f), lanternMat);

                    if (lightBudget < 3)
                    {
                        lightBudget++;
                        GameObject lgo = new GameObject($"Street_LanternLight_{i}");
                        lgo.transform.SetParent(_streetArchitecture.transform, false);
                        lgo.transform.localPosition = new Vector3(bx, 2.80f, streetCenterZ);
                        Light l = lgo.AddComponent<Light>();
                        l.type = LightType.Point;
                        l.color = new Color(1.0f, 0.72f, 0.36f);
                        l.intensity = 2.6f;
                        l.range = 9.5f;
                        l.shadows = LightShadows.None;
                    }
                }
            }

            // Stone archway end-walls with wrought-iron portcullis bars sealing the two ends of Blacksmith Street
            BuildStreetEndGate("WestEndGate", minX - 1.25f, streetCenterZ, streetDepth, wallMat, ironMat);
            BuildStreetEndGate("EastEndGate", maxX + 1.25f, streetCenterZ, streetDepth, wallMat, ironMat);

            // Solid backdrop walls opposite any unoccupied bay so players never see void outside the street
            CreateBlock("Street_NorthFacadeBackdrop", new Vector3(centerX, 2.05f, 8.66f), new Vector3(width, 4.30f, 0.16f), wallMat)
                .SetActive(_remoteWorkshops.Count == 0);
        }

        private void BuildStreetEndGate(string namePrefix, float x, float centerZ, float depth, Material stoneMat, Material ironMat)
        {
            CreateBlock($"{namePrefix}_Wall", new Vector3(x, 2.05f, centerZ), new Vector3(0.26f, 4.30f, depth + 0.4f), stoneMat);
            // Decorative vertical iron gate bars inside the end-wall
            for (int b = -2; b <= 2; b++)
            {
                float bz = centerZ + b * 0.65f;
                CreateBlock($"{namePrefix}_Bar_{b}", new Vector3(x + (x < 0 ? 0.18f : -0.18f), 1.65f, bz), new Vector3(0.06f, 3.1f, 0.06f), ironMat);
            }
        }

        private GameObject CreateBlock(string objName, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            go.transform.SetParent(_streetArchitecture.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c); // Collision handled cleanly by analytical ClampWalkableWorldPosition
            return go;
        }

        private static Material FindMaterialOn(string objName)
        {
            GameObject go = GameObject.Find(objName);
            if (go == null) return null;
            Renderer r = go.GetComponent<Renderer>();
            return r != null ? r.sharedMaterial : null;
        }
    }
}
